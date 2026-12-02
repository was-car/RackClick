"""I-03.03: focused real PostgreSQL/HTTP groups and role regression, schema49.

Reuses InventoryPostgres helpers without discovering/rerunning its historical
tests. Each selected case gets a fresh database and restricted runtime identity.
No build, installation, GUI, existing QA/VM or product modification is performed.
Raw unittest failures, SQL rows, credentials and server logs stay under .local.
The public report contains only pins, synthetic identities and measured results.
"""
from __future__ import annotations

import argparse
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import platform
import re
import secrets
import subprocess
import sys
import unittest
import uuid

import pg_support
from pg_support import Client, NO_WINDOW, literal, protect_directory
from test_inventory_postgres import InventoryPostgres
from test_postgres import EvidenceResult


PIN = '92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d'
CASES = (
    'test_i03_repeated_gn_id_ranges_and_invalid_batches',
    'test_i03_growth_reorder_preserves_identity_attributes_and_cables',
    'test_i03_compatible_roles_persist_and_incompatible_batch_rolls_back',
    'test_i03_group_type_edit_revalidates_existing_power_link',
    'test_i03_fixed_hardware_roles_and_structure_remain_bound',
    'test_i03_customer_scope_and_read_only_capability',
)


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, ensure_ascii=True,
                                     separators=(',', ':')).encode()).hexdigest()


class MatrixLab(pg_support.Lab):
    """Keep the shared fixture; pin root toolchain and redirect new lab files."""
    def create_database(self, label='fixture'):
        # Native schema49 CLI requires the approved matching 32-hex names. Keep
        # pg_support's isolation/connection model, adapting only these identities.
        suffix = uuid.uuid4().hex
        directory = self.directory / ('db-' + suffix)
        directory.mkdir()
        database = pg_support.Database('rc_db_' + suffix, 'rc_owner_' + suffix, secrets.token_urlsafe(32),
                                       'rc_runtime_' + suffix, secrets.token_urlsafe(32), directory)
        self.sql('postgres', f'CREATE ROLE {database.owner} LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE '
                 f'NOREPLICATION NOBYPASSRLS PASSWORD {literal(database.owner_password)};'
                 f'CREATE ROLE {database.runtime} LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE '
                 f'NOREPLICATION NOBYPASSRLS PASSWORD {literal(database.runtime_password)};', sensitive=True)
        self.sql('postgres', f'CREATE DATABASE {database.name} OWNER {database.owner} '
                 "TEMPLATE template0 ENCODING 'UTF8';")
        self.sql(database.name, f'REVOKE ALL ON DATABASE {database.name} FROM PUBLIC; '
                 f'GRANT CONNECT ON DATABASE {database.name} TO {database.runtime};', admin=True)
        (directory/'owner.pgpass').write_text(
            f'127.0.0.1:{self.port}:{database.name}:{database.owner}:{database.owner_password}\n', encoding='utf-8')
        (directory/'credentials.private.json').write_text(json.dumps({
            'ownerConnection': database.connection(self.port, False),
            'runtimeConnection': database.connection(self.port, True)}), encoding='utf-8')
        self.metadata['databases'].append({'name': database.name, 'label': label,
                                          'owner': database.owner, 'runtime': database.runtime})
        (self.directory/'lab.json').write_text(json.dumps(self.metadata, indent=2), encoding='utf-8')
        return database

    def grant_runtime(self, database):
        super().grant_runtime(database)
        prepared = subprocess.run([str(self.dotnet), str(pg_support.DEFAULT_DLL), '--compensation-schema'],
            input=json.dumps({'operation': 'prepare-runtime', 'connectionString': database.connection(self.port, False),
                              'runtimeRole': database.runtime}), env=self.environment(), cwd=pg_support.SERVER_ROOT,
            capture_output=True, text=True, encoding='utf-8', timeout=180, creationflags=NO_WINDOW)
        (database.directory/'prepare-runtime.stdout.private.txt').write_text(prepared.stdout, encoding='utf-8')
        (database.directory/'prepare-runtime.stderr.private.txt').write_text(prepared.stderr, encoding='utf-8')
        if prepared.returncode or prepared.stderr:
            raise RuntimeError('Schema49 runtime preparation failed; see private output')
        value = json.loads(prepared.stdout)
        if value.get('code') != 'compensation_runtime_prepared':
            raise RuntimeError('Schema49 CLI did not confirm restricted runtime preparation')
        self.runtime_preparations = getattr(self, 'runtime_preparations', {}) | {database.name: value}

    def environment(self):
        value = super().environment()
        value['MfaKeyStore__Enabled'] = 'false'
        return value


class GroupRoleMatrix(InventoryPostgres):
    observations = []

    def setUp(self):
        self.details = []
        super().setUp()
        self.assertEqual(self.lab.sql(self.db, 'SELECT max(version) FROM schema_migration'), '49')
        names = self.lab.sql(self.db, "SELECT tablename FROM pg_tables WHERE schemaname='public' "
                             "AND (tablename LIKE 'inventory\\_%' ESCAPE '\\' "
                             "OR tablename IN ('customer','operation','audit_event')) ORDER BY tablename")
        self.tables = names.splitlines()
        self.assertTrue({'customer', 'inventory_port', 'inventory_port_group', 'operation', 'audit_event'}
                        .issubset(self.tables))
        self.assertTrue(all(re.fullmatch(r'[a-z][a-z0-9_]*', name) for name in self.tables))
        flags = self.lab.sql(self.db, f"SELECT rolsuper,rolcreatedb,rolcreaterole,rolreplication,rolbypassrls "
                             f"FROM pg_roles WHERE rolname={literal(self.db.runtime)}")
        self.assertEqual(flags, 'f|f|f|f|f')
        rights = self.lab.sql(self.db, f"SELECT has_schema_privilege({literal(self.db.runtime)},'public','CREATE'),"
                              f"has_database_privilege({literal(self.db.runtime)},{literal(self.db.name)},'CREATE'),"
                              f"EXISTS(SELECT FROM pg_tables WHERE schemaname='public' AND tableowner={literal(self.db.runtime)})")
        self.assertEqual(rights, 'f|f|f')
        evidence_acl = json.loads(self.lab.sql(self.db, f"SELECT jsonb_build_object('tables',count(*),"
            f"'selectInsertOnly',bool_and(has_table_privilege({literal(self.db.runtime)},oid,'SELECT') "
            f"AND has_table_privilege({literal(self.db.runtime)},oid,'INSERT') "
            f"AND NOT has_table_privilege({literal(self.db.runtime)},oid,'UPDATE') "
            f"AND NOT has_table_privilege({literal(self.db.runtime)},oid,'DELETE'))) "
            "FROM pg_class WHERE relnamespace='public'::regnamespace AND relkind='r' "
            "AND relname LIKE 'inventory\\_compensation\\_%' ESCAPE '\\'"))
        self.assertEqual(evidence_acl, {'tables': 21, 'selectInsertOnly': True})
        # Connect as the actual runtime identity and prove DDL denial, then rollback.
        environment = self.lab.environment()
        environment['PGPASSFILE'] = str(self.db.directory / 'runtime.pgpass')
        Path(environment['PGPASSFILE']).write_text(
            f'127.0.0.1:{self.lab.port}:{self.db.name}:{self.db.runtime}:{self.db.runtime_password}\n', encoding='utf-8')
        denied = subprocess.run([str(self.lab.pg_bin/'psql.exe'), '-X', '-w', '-v', 'ON_ERROR_STOP=1',
                                 '-h', '127.0.0.1', '-p', str(self.lab.port), '-U', self.db.runtime,
                                 '-d', self.db.name, '-At'],
                                input='BEGIN; CREATE TABLE public.i03_runtime_ddl_forbidden(id integer); ROLLBACK;',
                                env=environment, capture_output=True, text=True, encoding='utf-8',
                                timeout=30, creationflags=NO_WINDOW)
        self.assertNotEqual(denied.returncode, 0)
        self.assertIn('permission denied for schema public', denied.stderr)
        self.details.append({'check': 'runtime_restricted', 'roleFlags': flags, 'ddlRights': rights,
                             'actualRuntimeDdlDenied': True, 'schemaVersion': 49,
                             'schema49EvidencePrivileges': evidence_acl,
                             'prepareRuntime': self.lab.runtime_preparations[self.db.name]})

    def tearDown(self):
        try:
            if self.server and hasattr(self, 'tables'):
                final = self.rows()
                self.details.append({'check': 'final_rows', 'sha256': digest(final),
                                     'counts': {name: len(rows) for name, rows in final.items()},
                                     'customerRevision': self.snapshot()['revision']})
        finally:
            type(self).observations.append({'case': self._testMethodName, 'database': self.db.name,
                                            'checks': self.details})
            super().tearDown()

    def rows(self):
        # Identifiers come from this newly bootstrapped database's internal schema,
        # validated against a closed identifier alphabet above, never from input.
        queries = [f"SELECT {literal(name)} AS name, (SELECT COALESCE(jsonb_agg(to_jsonb(t) "
                   f"ORDER BY to_jsonb(t)::text),'[]'::jsonb) FROM public.{name} t) AS rows"
                   for name in self.tables]
        return json.loads(self.lab.sql(self.db, 'SELECT jsonb_object_agg(name,rows) FROM (' +
                                      ' UNION ALL '.join(queries) + ') observed'))

    def checked(self, kind, payload, *, expected=200, error=None, client=None, customer=None,
                label=None, key=None, revision=None):
        client = client or self.admin
        customer = customer or self.customer_id
        before_project, before_rows = self.snapshot(), self.rows()
        key = key or str(uuid.uuid4())
        current_revision = (self.snapshot(customer)['revision'] if revision is None else revision)
        response = client.request('POST', f'/api/v1/customers/{customer}/commands',
                                  {'type': kind, 'payload': payload},
                                  {'If-Match': f'"{current_revision}"', 'Idempotency-Key': key,
                                   'X-RackClick-Actor': client.actor_id})
        self.expect(response, expected, error)
        after_project, after_rows = self.snapshot(), self.rows()
        if expected >= 400:
            self.assertEqual(after_project, before_project, 'Rejected command altered the project/revision')
            self.assertEqual(after_rows, before_rows, 'Rejected command altered exact persisted rows')
            result = {'unchangedRows': True, 'rowSha256': digest(before_rows)}
        else:
            value = response.json()
            self.assertEqual(value['requestId'], key)
            self.assertEqual(value['customerId'], customer)
            self.assertEqual(value['revision'], current_revision + 1)
            self.assertEqual(len(after_rows['operation']), len(before_rows['operation']) + 1)
            self.assertEqual(len(after_rows['audit_event']), len(before_rows['audit_event']) + 1)
            operation = next(row for row in after_rows['operation'] if row['request_id'] == key)
            audit = next(row for row in after_rows['audit_event'] if row['request_id'] == key)
            self.assertEqual(operation['actor_id'], client.actor_id)
            self.assertEqual(operation['result_json'], value)
            self.assertEqual(audit['id'], value['operationId'])
            self.assertEqual(audit['actor_id'], client.actor_id)
            self.assertEqual(audit['action'], 'inventory.' + kind)
            self.assertEqual(audit['before_json']['revision'], current_revision)
            self.assertEqual(audit['after_json']['revision'], current_revision + 1)
            self.assertEqual(audit['after_json']['customerId'], customer)
            result = {'revisionBefore': current_revision, 'revisionAfter': value['revision'],
                      'requestId': key, 'operationId': value['operationId'],
                      'auditId': audit['id'], 'operationDelta': 1, 'auditDelta': 1,
                      'rowSha256Before': digest(before_rows), 'rowSha256After': digest(after_rows)}
        self.details.append({'check': label or kind, 'httpStatus': response.status,
                             'error': response.json().get('error') if response.status >= 400 else None,
                             **result})
        return response

    @staticmethod
    def patch(device, group, ports, changes):
        return dict(deviceId=device['id'], groupId=group['id'], groupType=group['type'],
                    portIds=[p['id'] for p in ports], changes=changes)

    def pair_groups(self, name='Same type and repeated gn'):
        _, _, _, rack = self.hierarchy()
        device, groups, ports = self.device(name, rack=rack['id'], groups=[
            {'name': 'A', 'prefix': 'A-', 'type': 'rj45', 'count': 4},
            {'name': 'B', 'prefix': 'B-', 'type': 'rj45', 'count': 4}])
        groups.sort(key=lambda g: g['name'])
        divided = [sorted((p for p in ports if p['groupId'] == g['id']), key=lambda p: p['gn'])
                   for g in groups]
        self.assertEqual([p['gn'] for p in divided[0]], [1, 2, 3, 4])
        self.assertEqual([p['gn'] for p in divided[1]], [1, 2, 3, 4])
        return rack, device, groups, divided

    def test_i03_repeated_gn_id_ranges_and_invalid_batches(self):
        _, device, (a, b), (ap, bp) = self.pair_groups()
        before = {p['id']: p for p in self.snapshot()['ports']}
        changes = {'status': 'reserved', 'label': 'Rango 2–3 Ñ <dato>', 'face': 'rear',
                   'color': '#13579b', 'properties': {'technicianNote': 'Literal 日本語'}}
        payload = self.patch(device, a, ap[1:3], changes)
        self.checked('ports.update', payload, label='UUID range A/2..3 with B/2..3 untouched')
        after = {p['id']: p for p in self.snapshot()['ports']}
        selected = {p['id'] for p in ap[1:3]}
        for port_id, row in before.items():
            expected = row | changes if port_id in selected else row
            self.assertEqual(after[port_id], expected)
        base = self.patch(device, a, [ap[0]], {'label': 'Must not commit'})
        invalid = [
            ('mixed-same-type-groups', base | {'portIds': [ap[0]['id'], bp[0]['id']]}, 'port_scope_invalid'),
            ('duplicate-UUID', base | {'portIds': [ap[0]['id'], ap[0]['id']]}, 'duplicate_ids'),
            ('empty-UUID-range', base | {'portIds': []}, 'port_ids_required'),
            ('explicit-wrong-type', base | {'groupType': 'sfp'}, 'port_scope_invalid'),
            ('group-B-with-A-UUID', base | {'groupId': b['id']}, 'port_scope_invalid'),
            ('missing-UUID-second', base | {'portIds': [ap[0]['id'], str(uuid.uuid4())]}, 'not_found'),
            ('gn-range-without-UUID', {k: v for k, v in base.items() if k != 'portIds'} |
             {'gnFrom': 1, 'gnTo': 2}, 'array_invalid'),
        ]
        for label, bad, error in invalid:
            with self.subTest(label=label):
                self.checked('ports.update', bad, expected=404 if error == 'not_found' else 422,
                             error=error, label=label)

    def test_i03_growth_reorder_preserves_identity_attributes_and_cables(self):
        rack, device, groups, (ap, bp) = self.pair_groups('Grow and reorder')
        _, _, peers = self.device('Cable peers', rack=rack['id'])
        for index, (group, ports) in enumerate(zip(groups, (ap, bp))):
            self.port_changes(device, group, [ports[0]], {
                'poe': True, 'watts': 18.5 + index, 'color': '#a1b2c3', 'label': f'Puerto Ñ {index}',
                'face': 'rear', 'properties': {'serial': f'SYNTHETIC-{index}', 'nested': {'keep': True}}})
        on = next(p for p in self.snapshot()['ports'] if p['id'] == ap[0]['id'])
        self.checked('ports.update', self.patch(device, groups[0], [ap[0]], {'poe': False}),
                     label='PoE off keeps watts, face and identity before group edit')
        off = next(p for p in self.snapshot()['ports'] if p['id'] == ap[0]['id'])
        self.assertEqual(off, on | {'poe': False, 'type': 'rj45'})
        cables = [self.connect(ap[0], peers[0], note='Cable A literal', color='#123abc', patch='progress'),
                  self.connect(bp[0], peers[1], note='Cable B literal', color='#456def', patch='tested')]
        before = self.snapshot()
        desired = self.desired_groups(device['id'])
        desired = list(reversed(desired))
        for index, group in enumerate(desired):
            group.update(retainedPortIds=list(reversed(group['retainedPortIds'])),
                         addCount=index + 1, name='Grupo renombrado Ñ ' + str(index), prefix=f'R{index}-')
        payload = dict(deviceId=device['id'], groups=desired, removedPortIds=[])
        self.checked('device.editPortGroups', payload, label='grow both and reverse group/port order')
        after = self.snapshot()
        old_ports = {p['id']: p for p in before['ports'] if p['deviceId'] == device['id']}
        new_ports = {p['id']: p for p in after['ports'] if p['deviceId'] == device['id']}
        self.assertEqual(len(new_ports), 11)
        self.assertTrue(set(old_ports).issubset(new_ports))
        new_groups = {g['id']: g for g in after['portGroups'] if g['deviceId'] == device['id']}
        for order, group in enumerate(desired):
            self.assertEqual(new_groups[group['id']]['sortOrder'], order)
            self.assertEqual((new_groups[group['id']]['name'], new_groups[group['id']]['prefix']),
                             (group['name'], group['prefix']))
            for position, port_id in enumerate(group['retainedPortIds']):
                self.assertEqual(new_ports[port_id], old_ports[port_id] | {'sortOrder': position})
            added = [p for p in new_ports.values() if p['groupId'] == group['id'] and p['id'] not in old_ports]
            self.assertEqual(sorted(p['gn'] for p in added), list(range(5, 5 + group['addCount'])))
            self.assertEqual(sorted(p['sortOrder'] for p in added), list(range(4, 4 + group['addCount'])))
            self.assertTrue(all(p['type'] == 'rj45' and p['status'] == 'free' for p in added))
        self.assertEqual(after['connections'], before['connections'])
        self.assertEqual({c['id'] for c in after['connections']}, {c['id'] for c in cables})
        exact = self.rows()
        reader, _, _ = self.add_user('i03-reader-restart', ['inventory.read'], self.customer_id)
        self.server.close()
        self.server = self.lab.start_server(self.db)
        self.admin = Client(self.server)
        self.admin.actor_id = self.admin_id
        self.expect(self.admin.login('qa-inventory-admin', self.password), 200)
        second = Client(self.server)
        self.expect(second.login('i03-reader-restart', self.password), 200)
        self.assertEqual(self.snapshot(client=second), after)
        self.assertEqual(self.rows(), exact)
        self.details.append({'check': 'restart_and_second_scoped_reader', 'exactRows': True,
                             'retainedPortIds': sorted(old_ports), 'newPorts': 3,
                             'groupIds': [g['id'] for g in desired], 'cableIds': [c['id'] for c in cables]})

    def test_i03_compatible_roles_persist_and_incompatible_batch_rolls_back(self):
        _, _, _, rack = self.hierarchy()
        device, groups, ports = self.device('Generic roles', rack=rack['id'],
                                            groups=[{'type': 'power', 'count': 4}])
        ports.sort(key=lambda p: p['gn'])
        cable = self.connect(ports[1], ports[2], note='Keep role link', color='#aabbcc', patch='done')
        group = groups[0]
        for name, selected, role in [('set-peer-outlet', [ports[2]], 'outlet'),
                                     ('compatible-inlet-batch', ports[:2], 'inlet'),
                                     ('compatible-unspecified-batch', ports[:2], 'unspecified'),
                                     ('compatible-inlet-again', ports[:2], 'inlet')]:
            self.checked('ports.update', self.patch(device, group, selected, {'powerRole': role}), label=name)
            current = {p['id']: p for p in self.snapshot()['ports']}
            self.assertTrue(all(current[p['id']]['powerRole'] == role for p in selected))
            self.assertEqual(self.snapshot()['connections'], [cable])
        # First UUID is unconnected and would accept outlet. Second UUID is wired
        # to an outlet. Both UPDATEs precede ValidateExistingPower: require rollback.
        bad = self.patch(device, group, ports[:2], {'powerRole': 'outlet', 'label': 'No partial label'})
        self.checked('ports.update', bad, expected=409, error='connection_incompatible',
                     label='incompatible second UUID rolls back full role/label batch')
        self.checked('ports.update', self.patch(device, group, [ports[0]], {'powerRole': 'input'}),
                     expected=422, error='power_role_invalid', label='invalid role enum')
        self.checked('ports.update', self.patch(device, group, [ports[0]], {'poe': True}),
                     expected=422, error='poe_not_supported', label='AC is not PoE')
        persisted, persisted_rows = self.snapshot(), self.rows()
        self.server.close()
        self.server = self.lab.start_server(self.db)
        self.admin = Client(self.server)
        self.admin.actor_id = self.admin_id
        self.expect(self.admin.login('qa-inventory-admin', self.password), 200)
        self.assertEqual(self.snapshot(), persisted)
        self.assertEqual(self.rows(), persisted_rows)
        self.details.append({'check': 'compatible_roles_after_server_restart', 'exactProject': True,
                             'exactRows': True})

    def test_i03_group_type_edit_revalidates_existing_power_link(self):
        _, _, _, rack = self.hierarchy()
        device, groups, ports = self.device('Edit power type', rack=rack['id'], groups=[
            {'name': 'Data', 'type': 'rj45', 'count': 2}, {'name': 'AC', 'type': 'power', 'count': 2}])
        power = sorted((p for p in ports if p['type'] == 'power'), key=lambda p: p['gn'])
        _, _, other_ports = self.device('Power peer', rack=rack['id'],
                                             groups=[{'type': 'power', 'count': 1}])
        self.connect(power[0], other_ports[0], note='External AC remains power')
        desired = self.desired_groups(device['id'])
        for group in desired:
            group['name'] += ' must rollback'
            if group['type'] == 'power':
                group['type'] = 'rj45'
        payload = dict(deviceId=device['id'], groups=desired, removedPortIds=[])
        self.checked('device.editPortGroups', payload, expected=409, error='connection_incompatible',
                     label='group type change revalidates existing external AC link atomically')
        payload['groups'] = self.desired_groups(device['id'])
        self.checked('device.editPortGroups', payload, label='same type group edit keeps compatible link')

    def test_i03_fixed_hardware_roles_and_structure_remain_bound(self):
        _, _, _, rack = self.hierarchy()
        before_ids = {d['id'] for d in self.snapshot()['devices']}
        self.checked('device.createHardware', {'profileKey': 'aruba-jl682a',
                     'profileVersion': 'aruba-20261030-v1', 'rackId': rack['id'], 'name': 'Sealed inlet'})
        hardware = next(d for d in self.snapshot()['devices'] if d['id'] not in before_ids)
        project = self.snapshot()
        inlet = next(p for p in project['ports'] if p['deviceId'] == hardware['id'] and p['type'] == 'power')
        group = next(g for g in project['portGroups'] if g['id'] == inlet['groupId'])
        self.assertEqual(inlet['powerRole'], 'inlet')
        self.checked('ports.update', self.patch(hardware, group, [inlet], {'powerRole': 'outlet'}),
                     expected=422, error='hardware_metadata_immutable', label='fixed inlet role is sealed')
        self.checked('ports.update', self.patch(hardware, group, [inlet], {'powerRole': 'inlet', 'label': 'Known inlet Ñ'}),
                     label='same sealed role permits descriptive metadata')
        self.checked('device.editPortGroups', {'deviceId': hardware['id'],
                     'groups': self.desired_groups(hardware['id']), 'removedPortIds': []},
                     expected=422, error='hardware_operation_unsupported', label='fixed group structure is sealed')
        generic, generic_groups, generic_ports = self.device('Editable generic AC', rack=rack['id'],
                                                           groups=[{'type': 'power', 'count': 1}])
        self.checked('ports.update', self.patch(generic, generic_groups[0], generic_ports, {'powerRole': 'outlet'}),
                     label='generic role remains editable')
        self.connect(inlet, generic_ports[0], note='Sealed inlet and generic outlet')
        self.checked('ports.update', self.patch(generic, generic_groups[0], generic_ports, {'powerRole': 'inlet'}),
                     expected=409, error='connection_incompatible', label='generic change respects fixed peer')

    def test_i03_customer_scope_and_read_only_capability(self):
        _, device, groups, divided = self.pair_groups('Scoped editing')
        other_customer = self.customer('Other customer synthetic')['id']
        _, _, _, other_rack = self.hierarchy(' foreign', customer=other_customer)
        foreign, foreign_groups, foreign_ports = self.device('Foreign same gn and type', rack=other_rack['id'],
                                                            customer=other_customer)
        editor, _, _ = self.add_user('i03-scoped-editor', ['inventory.read', 'inventory.edit'], self.customer_id)
        reader, _, _ = self.add_user('i03-scoped-reader', ['inventory.read'], self.customer_id)
        payload = self.patch(device, groups[0], [divided[0][0]], {'label': 'Scoped own write'})
        self.checked('ports.update', payload, client=editor, label='scoped editor own customer')
        self.checked('ports.update', payload | {'changes': {'label': 'Reader cannot write'}},
                     client=reader, expected=403, error='forbidden', label='reader lacks edit capability')
        self.checked('ports.update', self.patch(foreign, foreign_groups[0], [foreign_ports[0]], {'label': 'Forbidden'}),
                     client=editor, customer=other_customer, expected=404, error='not_found',
                     label='editor cannot write foreign customer')
        self.checked('ports.update', payload | {'portIds': [divided[0][0]['id'], foreign_ports[0]['id']]},
                     client=editor, expected=404, error='not_found', label='foreign UUID second rolls back first')
        desired = self.desired_groups(device['id'])
        desired[0]['retainedPortIds'][0] = foreign_ports[0]['id']
        self.checked('device.editPortGroups', dict(deviceId=device['id'], groups=desired, removedPortIds=[]),
                     client=editor, expected=404, error='not_found', label='group edit cannot retain foreign UUID')
        self.expect(editor.request('GET', f'/api/v1/customers/{other_customer}/project'), 404, 'not_found')
        self.details.append({'check': 'foreign_customer_read_denied', 'httpStatus': 404})


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--workspace', type=Path, required=True, help='Root with the existing .local toolchain')
    parser.add_argument('--dll', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True, help='New private output directory under root .local')
    parser.add_argument('--report', type=Path, required=True, help='New sanitized JSON report, not a raw log')
    parser.add_argument('--dll-sha256', default=PIN)
    parser.add_argument('--filter', default='')
    args = parser.parse_args()
    root, dll, private = args.workspace.resolve(strict=True), args.dll.resolve(strict=True), args.output.resolve()
    if not private.is_relative_to((root/'.local').resolve()) or private.exists():
        parser.error('Output must be a NEW private directory under the root .local')
    if args.report.exists():
        parser.error('Report path must be new; never overwrite another run')
    if sha(dll) != args.dll_sha256.lower():
        parser.error('Server DLL pin mismatch; no laboratory created')
    cases = [name for name in CASES if args.filter in name]
    if not cases:
        parser.error('No focal case selected; no laboratory created')
    private.mkdir(parents=True, exist_ok=False)
    protect_directory(private)
    args.report.parent.mkdir(parents=True, exist_ok=True)
    # Redirect the reused fixture without modifying its file or shared settings.
    pg_support.WORKSPACE = root
    fixed_tools = pg_support.toolchain()
    pg_support.toolchain = lambda: fixed_tools
    pg_support.WORKSPACE = private
    pg_support.DEFAULT_DLL = dll
    pg_support.SERVER_ROOT = Path(__file__).resolve().parents[1]
    started = datetime.now(timezone.utc)
    source = Path(__file__).resolve()
    pin_paths = [source, source.parent/'pg_support.py', source.parent/'test_inventory_postgres.py',
                 source.parent/'test_hardware_fixed_power_role.py']
    pin_paths += [source.parents[1]/f'src/RackClick.Server/{name}' for name in (
        'InventoryImpact.cs', 'InventoryDevices.cs', 'InventoryConnections.cs',
        'InventoryInversePhysicalValidation.cs', 'InventoryStore.cs')]
    pin_paths += [source.parents[1]/'src/RackClick.Domain/InventoryRules.cs',
                  source.parents[1]/'src/RackClick.Domain/FamilyLRules.cs']
    report = {'schema': 'rackclick-i03.03-groups-roles-v1', 'userDate': '2026-11-30',
              'startedUtcMeasured': started.isoformat(), 'platform': platform.platform(),
              'python': platform.python_version(), 'serverSha256': sha(dll),
              'sourcePins': {str(p.relative_to(source.parents[3])).replace('\\', '/'): sha(p) for p in pin_paths},
              'binaryPins': {p.name: sha(p) for p in sorted(dll.parent.glob('RackClick.*.dll'))},
              'configurationPins': {p.name: sha(p) for p in sorted(dll.parent.glob('appsettings*.json'))},
              'toolchainLockSha256': sha(root/'development/toolchain.lock.json'),
              'globalJsonSha256': sha(source.parents[1]/'global.json'),
              'historicalResultsReusedAsNew': False, 'buildExecuted': False,
              'transport': 'Development loopback HTTP; no production HTTPS claim',
              'mfa': 'MfaKeyStore__Enabled=false only for each new laboratory process',
              'fixture': 'InventoryPostgres helpers plus original pg_support; new cluster/database/roles per run/case',
              'excluded': ['GUI', 'Windows installer/QA', 'VM', 'D', 'existing databases', 'MFA acceptance']}
    lab = MatrixLab('i03-groups-roles')
    result = None
    try:
        with lab:
            report['postgresVersion'] = lab.sql('postgres', 'SHOW server_version')
            if report['postgresVersion'] != '17.11':
                raise RuntimeError('Expected PostgreSQL17.11; no cases executed')
            report['sdkVersion'] = subprocess.run([str(lab.dotnet), '--version'], cwd=pg_support.SERVER_ROOT,
                env=lab.environment(), capture_output=True, text=True, check=True, creationflags=NO_WINDOW).stdout.strip()
            GroupRoleMatrix.lab = lab
            GroupRoleMatrix.observations = []
            suite = unittest.TestSuite(GroupRoleMatrix(name) for name in cases)
            with (private/'unittest-private.log').open('w', encoding='utf-8') as log:
                result = unittest.TextTestRunner(stream=log, verbosity=2, resultclass=EvidenceResult).run(suite)
            report.update(testsRun=result.testsRun, failures=len(result.failures), errors=len(result.errors),
                          successful=result.wasSuccessful(), cases=result.records,
                          observations=GroupRoleMatrix.observations,
                          databaseCount=len(lab.metadata['databases']))
    finally:
        report.update(finishedUtcMeasured=datetime.now(timezone.utc).isoformat(), labStopped=not lab.running,
                      serversStopped=all(s.process.poll() is not None for s in lab.servers),
                      serverPinUnchanged=sha(dll) == args.dll_sha256.lower())
        args.report.write_text(json.dumps(report, indent=2, ensure_ascii=False)+'\n', encoding='utf-8')
    print(json.dumps({k: report.get(k) for k in ('testsRun', 'failures', 'errors', 'successful',
        'postgresVersion', 'serverSha256', 'labStopped', 'serversStopped', 'serverPinUnchanged')}))
    return 0 if result is not None and result.wasSuccessful() and report['serverPinUnchanged'] else 1


if __name__ == '__main__':
    raise SystemExit(main())
