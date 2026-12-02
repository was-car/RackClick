"""Focal I06 schema50 hardware room move: native preview/ACK, Undo and Redo.

New synthetic PG17 only. Explicit externally pinned complete candidate, no build,
installation, Edge, installed QA, VM/D or real credentials. Private runtime files
stay under this checkout's .local; successful old logs are never test inputs.
"""
from __future__ import annotations

import argparse
import copy
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path, PurePosixPath
import platform
import re
import subprocess
import sys
import time
import unittest
import uuid

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT/'development/server/tests'))
sys.path.insert(0, str(ROOT/'tools/windows'))
import pg_support as pg
from test_i03_faces_gui import configure
from test_i03_group_role_matrix import MatrixLab
from test_inventory_read_views import InventoryReadViewsPostgres
from test_postgres import EvidenceResult

NATIVE = ('inventory_site', 'inventory_building', 'inventory_room', 'inventory_rack',
          'inventory_device', 'inventory_port_group', 'inventory_port',
          'inventory_connection', 'inventory_connection_endpoint')
CASES = ('test_native_hardware_room_move_undo_redo_preserves_physical_identity_and_routes',
         'test_hardware_room_move_rejects_structural_payload_atomically')
SOURCES = (Path(__file__), *[Path(__file__).with_name(name) for name in (
    'test_i03_faces_gui.py', 'test_i03_group_role_matrix.py', 'pg_support.py',
    'test_inventory_postgres.py', 'test_inventory_read_views.py',
    'test_i06_room_support.py', 'test_compensation_v2_gui.py')])


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def candidate_inputs(candidate, external_sha):
    """The caller supplies manifest authority; no historical DLL pin/fallback."""
    candidate = candidate.resolve(strict=True)
    manifest_path = candidate/'CANDIDATE.json'
    if not re.fullmatch(r'[0-9a-fA-F]{64}', external_sha or '') or sha(manifest_path) != external_sha.lower():
        raise ValueError('External candidate manifest SHA256 mismatch')
    manifest = json.loads(manifest_path.read_text('utf-8-sig'))
    records = manifest['files']
    paths = [record['path'] for record in records]
    if manifest['schema'] != 50 or len(paths) != 78 or len(set(paths)) != 78:
        raise ValueError('Complete schema50 78-file candidate required')
    actual = {p.relative_to(candidate).as_posix() for p in candidate.rglob('*') if p.is_file()}
    if actual != set(paths) | {'CANDIDATE.json'}:
        raise ValueError('Candidate actual file set differs from externally pinned manifest')
    for record in records:
        relative = record['path']
        if (not relative.startswith(('server/', 'frontend/')) or '\\' in relative
                or ':' in relative or '..' in PurePosixPath(relative).parts):
            raise ValueError('Candidate path not permitted')
        target = (candidate/relative).resolve(strict=True)
        if not target.is_relative_to(candidate) or sha(target) != record['sha256']:
            raise ValueError('Candidate path or byte SHA256 mismatch')
    if not {'server/RackClick.Server.dll', 'frontend/app.js'}.issubset(paths):
        raise ValueError('Candidate entry artifacts missing from manifest')
    return candidate/'server/RackClick.Server.dll', candidate/'frontend', manifest


class HardwareMoveCompensation(InventoryReadViewsPostgres):
    observations = []

    def setUp(self):
        super().setUp()
        self.assertEqual(self.lab.sql(self.db, 'SELECT max(version) FROM schema_migration'), '50')
        role = pg.literal(self.db.runtime)
        self.assertEqual(self.lab.sql(self.db, f"SELECT rolsuper,rolcreatedb,rolcreaterole,rolreplication,rolbypassrls FROM pg_roles WHERE rolname={role}"), 'f|f|f|f|f')
        self.assertEqual(self.lab.sql(self.db, f"SELECT has_schema_privilege({role},'public','CREATE'),has_database_privilege({role},{pg.literal(self.db.name)},'CREATE'),EXISTS(SELECT FROM pg_tables WHERE schemaname='public' AND tableowner={role})"), 'f|f|f')
        # Execute as runtime, not owner: the denied DDL creates no fixture table.
        passfile = self.db.directory/'runtime-ddl.private.pgpass'
        passfile.write_text(f'127.0.0.1:{self.lab.port}:{self.db.name}:{self.db.runtime}:{self.db.runtime_password}\n', encoding='utf-8')
        env = self.lab.environment(); env['PGPASSFILE'] = str(passfile)
        denied = subprocess.run([str(self.lab.pg_bin/'psql.exe'), '-X', '-w', '-v', 'ON_ERROR_STOP=1',
            '-h', '127.0.0.1', '-p', str(self.lab.port), '-U', self.db.runtime, '-d', self.db.name, '-At'],
            input='BEGIN; CREATE TABLE public.i06_runtime_ddl_forbidden(id integer); ROLLBACK;',
            env=env, capture_output=True, text=True, encoding='utf-8', timeout=30, creationflags=pg.NO_WINDOW)
        self.assertNotEqual(denied.returncode, 0)
        self.assertIn('permission denied for schema public', denied.stderr)
        evidence = json.loads(self.lab.sql(self.db, f"SELECT jsonb_build_object('tables',count(*),'selectInsertOnly',bool_and(has_table_privilege({role},oid,'SELECT') AND has_table_privilege({role},oid,'INSERT') AND NOT has_table_privilege({role},oid,'UPDATE,DELETE,TRUNCATE'))) FROM pg_class WHERE relnamespace='public'::regnamespace AND relkind='r' AND relname LIKE 'inventory_compensation_%'"))
        self.assertEqual(evidence, {'tables': 21, 'selectInsertOnly': True})

    def native_rows(self):
        return {key: json.loads(value) for key, value in self.tables().items() if key in NATIVE}

    def complete_state(self):
        names = self.lab.sql(self.db, "SELECT tablename FROM pg_tables WHERE schemaname='public' AND (tablename LIKE 'inventory\\_%' ESCAPE '\\' OR tablename IN ('customer','operation','audit_event','audit_context','audit_context_object')) ORDER BY tablename").splitlines()
        self.assertTrue(all(re.fullmatch(r'[a-z][a-z0-9_]*', name) for name in names))
        queries = [f"SELECT jsonb_build_array('{name}',COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]')) FROM {name} t" for name in names]
        return dict(json.loads(line) for line in self.lab.sql(self.db, ';\n'.join(queries)+';').splitlines())

    def room_fixture(self):
        site, building, room, rack = self.hierarchy(' source Ω')
        other_site, other_building, other, _ = self.hierarchy(' target 東京')
        self.device('Destination existing final', room=other['id'], kind='endDevice')
        response = self.command('device.createHardware', {
            'profileKey': 'selected-nb-bd9d2291941ee640',
            'profileVersion': 'selected506l-20261101-v1',
            'roomId': room['id'], 'name': 'U7 Outdoor literal <img> Ω'}).json()
        project = self.snapshot(); identity = response['result']['resourceId']
        ap = next(d for d in project['devices'] if d['id'] == identity)
        ports = [p for p in project['ports'] if p['deviceId'] == identity]
        self.assertEqual((ap['kind'], ap['rackId'], ap['sizeU'], ap['roomId']), ('endDevice', None, None, room['id']))
        self.assertEqual(len(ports), 1); self.assertEqual(ports[0]['type'], 'rj45')
        self.assertEqual(ap['hardwareProfileKey'], 'selected-nb-bd9d2291941ee640')
        self.assertEqual(ap['properties']['hardwareProfileVersion'], 'selected506l-20261101-v1')
        peer, _, peer_ports = self.device('AP external peer', rack=rack['id'])
        cable = self.connect(ports[0], peer_ports[0], note='Keep cable literal <svg> Ω', color='#123abc', patch='tested')
        return dict(ap=ap, port=ports[0], peer=peer, peerPort=peer_ports[0], cable=cable,
                    source=(site, building, room), target=(other_site, other_building, other), rack=rack)

    def assert_routes(self, fixture, destination):
        site, building, room = fixture[destination]
        ap, port, cable = fixture['ap'], fixture['port'], fixture['cable']
        rows = {p['id']: p for p in self.view('ports')['items']}
        value = rows[port['id']]
        self.assertEqual((value['deviceId'], value['roomId'], value['rackId']), (ap['id'], room['id'], None))
        self.assertEqual([(p['kind'], p['id']) for p in value['path']], [
            ('site', site['id']), ('building', building['id']), ('room', room['id']),
            ('device', ap['id']), ('port', port['id'])])
        self.assertEqual([p['name'] for p in value['path']][:3], [site['name'], building['name'], room['name']])
        self.assertEqual(value['connectionIds'], [cable['id']])
        self.assertEqual(value['peerPortIds'], [fixture['peerPort']['id']])
        self.assertTrue(value['connected'])
        self.assertEqual(rows[fixture['peerPort']['id']]['rackId'], fixture['rack']['id'])
        cables = {c['id']: c for c in self.view('connections')['items']}
        self.assertEqual(set(cables), {cable['id']})
        self.assertEqual(cables[cable['id']]['from'], value)
        self.assertEqual(cables[cable['id']]['to'], rows[fixture['peerPort']['id']])
        self.assertIsNone(cables[cable['id']]['crossRack'])
        search = {p['id']: p for p in self.view('search')['items']}
        self.assertEqual((search[ap['id']]['roomId'], search[port['id']]['roomId']), (room['id'], room['id']))

    def inverse(self, operation, original, fixture, redo=False):
        kind = 'operations.redo' if redo else 'operations.compensate'
        before_project, before_rows = self.snapshot(), self.native_rows()
        revision = before_project['revision']
        headers = {'If-Match': f'"{revision}"', 'X-RackClick-Actor': self.admin_id}
        command = {'type': kind, 'payload': {'operationId': operation}}
        preview = self.expect(self.admin.request('POST', f'/api/v1/customers/{self.customer_id}/commands/preview', command, headers), 200).json()
        self.assertEqual((preview['formatVersion'], preview['revision'], preview['direction'], preview['evidenceKind'], preview['evidenceOrigin'], preview['reservedProfile']),
                         (2, revision, 'redoV2' if redo else 'undoV2', 'journal', 'original', 'native-uuid-stream-v1'))
        self.assertEqual((preview['originalOperationId'], preview['causalOperationId']), (original, operation))
        self.assertEqual((preview['reservedCount'], preview['impactCount']), (0, 1))
        path = f'/api/v1/customers/{self.customer_id}/compensation/previews/{preview["previewId"]}'
        reserved = self.expect(self.admin.request('GET', path+'/reserved-port-ids'), 200).json()
        self.assertEqual(reserved, [])
        impact = self.expect(self.admin.request('GET', path+'/impact'), 200).json()
        self.assertEqual(impact['impactCount'], 1)
        self.assertEqual([(v['table'], v['id'], v['effect']) for v in impact['changes']], [('inventory_device', fixture['ap']['id'], 'update')])
        consent = self.expect(self.admin.request('POST', path+'/ack', {
            'previewId': preview['previewId'], 'expectedRevision': revision,
            'acknowledgedImpact': True, 'reservedPortIds': reserved,
            'acknowledgedReserved': False}, headers), 200).json()
        self.assertEqual(self.snapshot(), before_project)
        self.assertEqual(self.native_rows(), before_rows)
        headers.update({'Idempotency-Key': str(uuid.uuid4()), 'X-RackClick-Consent-Id': consent['consentId']})
        receipt = self.expect(self.admin.request('POST', f'/api/v1/customers/{self.customer_id}/commands', command, headers), 200).json()
        self.assertEqual(receipt['revision'], revision+1)
        self.assertEqual(self.lab.sql(self.db, f"SELECT mode||'|'||source_command||'|'||evidence_kind||'|'||digest_profile FROM inventory_compensation_operation_metadata WHERE operation_id='{receipt['operationId']}' AND consent_id='{consent['consentId']}'"),
                         ('redo' if redo else 'undo')+'|device.move|journal|inventory-request-v2-consent')
        return receipt

    def test_native_hardware_room_move_undo_redo_preserves_physical_identity_and_routes(self):
        fixture = self.room_fixture(); before = self.snapshot(); before_rows = self.native_rows()
        self.assert_routes(fixture, 'source')
        made = self.command('device.move', {'id': fixture['ap']['id'], 'roomId': fixture['target'][2]['id']}).json()
        moved, moved_rows = self.snapshot(), self.native_rows()
        expected = copy.deepcopy(before_rows)
        row = next(d for d in expected['inventory_device'] if d['id'] == fixture['ap']['id'])
        row.update(room_id=fixture['target'][2]['id'], sort_order=1)
        self.assertEqual(moved_rows, expected)
        self.assertEqual(moved['revision'], before['revision']+1)
        # effect_valid50 includes capture-time scope validation; querying it in
        # a later xid is not historical eligibility. Verify the durable source
        # here, then let real preview/ACK enforce current inverse eligibility.
        self.assertEqual(self.lab.sql(self.db, f"SELECT rc_comp_journal_storage_valid('{made['operationId']}')"), 't')
        self.assert_routes(fixture, 'target')
        undo = self.inverse(made['operationId'], made['operationId'], fixture)
        self.assertEqual(self.native_rows(), before_rows)
        self.assertEqual({k:v for k,v in self.snapshot().items() if k != 'revision'}, {k:v for k,v in before.items() if k != 'revision'})
        self.assert_routes(fixture, 'source')
        redo = self.inverse(undo['operationId'], made['operationId'], fixture, redo=True)
        self.assertEqual(self.native_rows(), moved_rows)
        self.assertEqual({k:v for k,v in self.snapshot().items() if k != 'revision'}, {k:v for k,v in moved.items() if k != 'revision'})
        self.assert_routes(fixture, 'target')
        final = self.snapshot()
        self.server.close(); self.server = self.lab.start_server(self.db, dll=self.dll, frontend=self.frontend)
        self.admin.server = self.server
        self.expect(self.admin.login('qa-inventory-admin', self.password), 200)
        self.assertEqual(self.snapshot(), final); self.assertEqual(self.native_rows(), moved_rows)
        self.assert_routes(fixture, 'target')
        self.observations.append(dict(case=self._testMethodName, forwardRoomMoves=1, nativeV2Undo=1, nativeV2Redo=1,
            nativeTablesExact=len(NATIVE), sameProfileAndVersion=True, physicalRj45Ports=1, sameCableEndpointsAndAttributes=True,
            currentPathsCheckedAt=['source', 'forward', 'undo', 'redo', 'processRestart'],
            previewAndAckLeaveNativeRowsUnchanged=True, runtimeDdlDenied=True, finalRevision=redo['revision']))

    def test_hardware_room_move_rejects_structural_payload_atomically(self):
        fixture = self.room_fixture()
        patches = [{'name':'Unpermitted'}, {'properties':{'preset':'forged'}}, {'poeBudget':100}, {'sizeU':1},
                   {'rackId':fixture['rack']['id']}, {'mountParentId':fixture['peer']['id']},
                   {'mountSlotKey':'forged'}, {'profileKey':'other'}, {'profileVersion':'other'}]
        for patch in patches:
            with self.subTest(field=next(iter(patch))):
                before, project = self.complete_state(), self.snapshot()
                response = self.command('device.move', {'id':fixture['ap']['id'], 'roomId':fixture['target'][2]['id'], **patch}, status=422)
                self.assertEqual(response.json()['error'], 'hardware_operation_unsupported')
                self.assertEqual(self.complete_state(), before); self.assertEqual(self.snapshot(), project)
                self.assert_routes(fixture, 'source')
        self.observations.append(dict(case=self._testMethodName, structuralPayloadRejections=len(patches),
            error='hardware_operation_unsupported', nativeAndCompensationAndAuditRowsUnchanged=True,
            runtimeDdlDenied=True, sqlJournalStructuralGuard='Covered separately by migration50 component tests; not claimed here'))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('workspace', 'candidate', 'output'):
        parser.add_argument('--'+name, type=Path, required=True)
    parser.add_argument('--expected-manifest-sha256', required=True, help='External trusted CANDIDATE.json SHA256')
    args = parser.parse_args()
    workspace, candidate, output = args.workspace.resolve(strict=True), args.candidate.resolve(strict=True), args.output.resolve()
    if not output.is_relative_to((ROOT/'.local').resolve()) or output.exists():
        parser.error('Output must be a NEW private directory under this checkout .local')
    if not candidate.is_relative_to((ROOT/'.local').resolve()):
        parser.error('Candidate must reside under this checkout .local')
    try:
        dll, frontend, manifest = candidate_inputs(candidate, args.expected_manifest_sha256)
    except (ValueError, KeyError, TypeError, OSError) as error:
        parser.error(str(error))
    output.mkdir(parents=True, exist_ok=False); pg.protect_directory(output)
    source_pins = {path.relative_to(ROOT).as_posix(): sha(path) for path in SOURCES}
    for source in SOURCES:
        target = output/'sources'/source.relative_to(ROOT)
        target.parent.mkdir(parents=True, exist_ok=True); target.write_bytes(source.read_bytes())
    configure(workspace, output, dll)
    lab = MatrixLab('i06-hardware-inverse50')
    HardwareMoveCompensation.lab, HardwareMoveCompensation.dll, HardwareMoveCompensation.frontend = lab, dll, frontend
    started = time.monotonic()
    record = dict(result='FAIL', schemaVersion=50, startedUtcMeasured=datetime.now(timezone.utc).isoformat(),
        platform=platform.platform(), serverSha256=sha(dll), frontendSha256=sha(frontend/'app.js'),
        externalManifestSha256=args.expected_manifest_sha256.lower(), candidateFileCount=len(manifest['files']),
        sourcePins=source_pins, selectedCases=list(CASES), fixture='New synthetic bootstrap; original move, inverse preview/ACK/execute and route reads use HTTP',
        freshCluster=True, buildExecuted=False, productModified=False, edgeStarted=False, dAccessed=False, vmAccessed=False, realQaAccessed=False,
        limits=['One fixed U7 Outdoor profile, not all room hardware or rack assemblies.',
                'Loopback HTTP with lab MFA disabled; no installed HTTPS/MFA or Wascar acceptance.',
                'Focal sequential Undo/Redo, not a concurrency/reservation/legacy matrix.',
                'Structural negatives exercise the closed HTTP payload; SQL signature mutations belong to migration50 component tests.'])
    try:
        with lab, (output/'tests.private.log').open('w', encoding='utf-8') as log:
            suite = unittest.TestSuite(HardwareMoveCompensation(name) for name in CASES)
            result = unittest.TextTestRunner(stream=log, verbosity=2, resultclass=EvidenceResult).run(suite)
            record.update(result='PASS' if result.wasSuccessful() else 'FAIL', testsRun=result.testsRun,
                failures=len(result.failures), errors=len(result.errors), cases=result.records,
                observations=HardwareMoveCompensation.observations, postgresql=lab.sql('postgres','SHOW server_version'))
    except Exception as error:
        import traceback
        (output/'failure.private.log').write_text(traceback.format_exc(), encoding='utf-8')
        record['failureType'] = type(error).__name__
    finally:
        try:
            candidate_inputs(candidate, args.expected_manifest_sha256)
            record['candidateUnchanged'] = True
        except Exception:
            record.update(candidateUnchanged=False, result='FAIL')
        record.update(labStopped=not lab.running, serversStopped=all(s.process.poll() is not None for s in lab.servers),
                      seconds=round(time.monotonic()-started, 3), testSourceSha256=sha(Path(__file__)))
        (output/'result.json').write_text(json.dumps(record, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
    print(json.dumps({key:value for key,value in record.items() if key not in ('cases','observations','sourcePins')}, ensure_ascii=False))
    return 0 if record['result']=='PASS' and record['labStopped'] and record['serversStopped'] else 1


if __name__ == '__main__':
    raise SystemExit(main())
