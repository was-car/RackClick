"""Independent P03 Edge/current/original export on a pinned candidate and fresh PG17.

No product changes, build, installed service, VM/D, Wascar lab or real backup.
Fixture writes use normal P01 import; raw bytes/credentials/logs stay private.
"""
from __future__ import annotations

import argparse
import base64
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import platform
import secrets
import sys
import traceback
import uuid

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT/'development/server/tests'))
sys.path.insert(0, str(ROOT/'tools/windows'))
import pg_support as pg
from test_i03_faces_gui import configure
from test_i07_topology_api import ApiLab, candidate_inputs
from test_p01_import_gui import security
from windows_job import run_isolated

SCENARIO = ROOT/'development/frontend/tests/browser-p03-export.mjs'
COLLECTIONS = ['sites', 'buildings', 'rooms', 'racks', 'devices', 'portGroups', 'ports', 'connections']
SOURCES = [Path(__file__), SCENARIO,
           ROOT/'development/frontend/tests/browser-client-changes-support.mjs',
           *[ROOT/'development/server/tests'/name for name in (
               'pg_support.py', 'test_i03_faces_gui.py', 'test_i03_group_role_matrix.py',
               'test_i07_topology_api.py', 'test_inventory_postgres.py', 'test_postgres.py', 'test_p01_import_gui.py')],
           ROOT/'tools/windows/windows_job.py']


def sha(file):
    return hashlib.sha256(Path(file).read_bytes()).hexdigest()


def fixture(lab, db, dll, output):
    password = secrets.token_urlsafe(32)
    if lab.bootstrap(db, 'p03-admin', password, dll=dll).returncode:
        raise RuntimeError('Synthetic bootstrap failed')
    admin, house = lab.sql(db, 'SELECT id FROM app_user; SELECT id FROM systemhaus').splitlines()
    uid = lambda: str(uuid.uuid4())
    site, building, room = uid(), uid(), uid()
    racks = [uid() for _ in range(4)]
    devices = [uid() for _ in range(4)]
    groups = [uid() for _ in range(4)]
    ports = [uid() for _ in range(8)]
    cables = [uid(), uid()]
    customer = uid()
    literal = 'literal </script><img src=x onerror="globalThis.__p03Xss=1"> & Ω'
    inventory = {name: [] for name in COLLECTIONS}
    inventory['sites'] = [dict(id=site, name='Synthetic site Ω', properties={})]
    inventory['buildings'] = [dict(id=building, siteId=site, name='Building', properties={})]
    inventory['rooms'] = [dict(id=room, buildingId=building, name='Room', properties={})]
    inventory['racks'] = [dict(id=rack, roomId=room, name=name, location='Aisle Ω', sizeU=24,
                               properties=dict(untrusted=literal))
                          for rack, name in zip(racks, ['Root rack', 'Connected rack', 'Separate rack', 'Empty rack'])]
    for d, device in enumerate(devices):
        inventory['devices'].append(dict(id=device, kind='dose' if d == 2 else 'rackEquipment',
            rackId=None if d == 2 else racks[0 if d == 0 else 1 if d == 1 else 2],
            roomId=room if d == 2 else None, name='Device '+str(d), sizeU=None if d == 2 else 1,
            sortOrder=0, poeBudget=None, hardwareProfileKey=None, mountParentId=None, mountSlotKey=None,
            properties=dict(unknown=dict(literalId=ports[0], value=literal))))
        inventory['portGroups'].append(dict(id=groups[d], deviceId=device, type='rj45', name='Copper', prefix='P', sortOrder=0))
        for n in range(2):
            inventory['ports'].append(dict(id=ports[2*d+n], deviceId=device, groupId=groups[d], type='rj45', gn=n+1,
                sortOrder=n, label='Port Ω '+str(n), status='free', poe=False, watts=None, color=None,
                face='front' if n == 0 else 'rear', powerRole='unspecified', properties={}))
    inventory['connections'] = [dict(id=key, fromPortId=a, toPortId=b, note=literal, color='#123456', patch='tested',
                                     createdAt='2026-12-01T10:00:00Z', properties=dict(unknownCable=True))
                                for key, a, b in [(cables[0], ports[0], ports[2]), (cables[1], ports[3], ports[4])]]
    source = dict(formatVersion=1, kind='RackClickInventoryBackup', schemaVersion=48,
                  createdAt='2026-12-01T10:00:00Z', customers=[dict(id=customer,
                  name='Original synthetic company', revision=1, inventory=inventory)])
    raw = b'\xef\xbb\xbf'+json.dumps(source, ensure_ascii=False, indent=2).encode()+b'\r\n  '
    file = output/'original.private.json'; file.write_bytes(raw)
    lab.grant_runtime(db)
    server = lab.start_server(db, dll=dll)
    try:
        client = pg.Client(server)
        assert client.login('p03-admin', password).status == 200
        def revision():
            response = client.request('GET', '/api/v1/admin/inventory-data')
            assert response.status == 200
            return response.json()['systemhausRevision']
        def post(path, body, rev):
            response = client.request('POST', path, body,
                {'X-RackClick-Actor': admin, 'If-Match': f'"{rev}"', 'Idempotency-Key': uid()})
            if response.status != 200:
                raise RuntimeError(f'Synthetic import failed: {response.status} at closed fixture step')
            return response.json()
        rev = revision()
        stage = post('/api/v1/imports/stage', dict(contentBase64=base64.b64encode(raw).decode()), rev)
        assert not stage['blockingCodes']
        mapping = dict(customers=[dict(key='new', name='P03 company '+literal)], assignments=[dict(sourceKey=stage['sources'][0]['sourceKey'], customerKey='new')])
        plan = post('/api/v1/imports/'+stage['stageId']+'/preview', dict(mapping=mapping), rev)
        imported = post('/api/v1/imports/'+plan['planId']+'/commit', dict(planSha256=plan['planSha256'],
                        originalSha256=stage['originalSha256'], confirmation='IMPORT NEW CUSTOMERS'), rev)
    finally:
        server.close()
    identity = {row['sourceId']: row['targetId'] for row in plan['identityMap']}
    limited, limited_group = uid(), uid()
    current_customer = plan['customers'][0]['id']
    lab.sql(db, f"""
        INSERT INTO app_user(id,systemhaus_id,username,password_hash)
        SELECT '{limited}',systemhaus_id,'p03-reader',password_hash FROM app_user WHERE id='{admin}';
        INSERT INTO user_group VALUES('{limited_group}','{house}','P03 own read-only fixture');
        INSERT INTO user_group_member VALUES('{house}','{limited}','{limited_group}');
        INSERT INTO permission_grant VALUES
        ('{uid()}','{house}','{limited_group}','systemhaus.read',NULL,NULL),
        ('{uid()}','{house}','{limited_group}','customer.read','{current_customer}',NULL),
        ('{uid()}','{house}','{limited_group}','inventory.read','{current_customer}',NULL);
        """, sensitive=True)
    selected = dict(sites=[identity[site]], buildings=[identity[building]], rooms=[identity[room]],
                    racks=[identity[racks[0]], identity[racks[1]]], devices=[identity[d] for d in devices[:3]],
                    portGroups=[identity[g] for g in groups[:3]], ports=[identity[p] for p in ports[:6]],
                    connections=[identity[c] for c in cables])
    return dict(admin=admin, house=house, customer=current_customer, rack=identity[racks[0]],
                otherRack=identity[racks[1]], separateRack=identity[racks[2]], emptyRack=identity[racks[3]],
                sourceFile=str(file), originalSha256=sha(file), originalStage=stage,
                primaryImportRequest=imported['requestId'], expectedIds=selected,
                changedName='Changed rack Ω <img src=x onerror="globalThis.__p03Xss=1">'), password, raw


def verify(lab, db, data, raw, browser):
    for stage in [data['originalStage'], browser['stage']]:
        stage_id = str(uuid.UUID(stage['stageId']))
        stored = json.loads(lab.sql(db, f"SELECT result_json FROM operation WHERE request_id='{stage_id}'"))
        assert base64.b64decode(stored['originalBase64']) == raw
        assert stage['originalSha256'] == hashlib.sha256(raw).hexdigest()
    for receipt in [browser['firstRack'], browser['latestRack'], browser['customer'], browser['backup'], browser['deletedRack']]:
        key = str(uuid.UUID(receipt['requestId']))
        stored = json.loads(lab.sql(db, f"SELECT result_json FROM operation WHERE request_id='{key}'"))
        assert stored == receipt
        assert lab.sql(db, f"SELECT count(*) FROM audit_event WHERE request_id='{key}'") == '1'
    assert browser['firstRack']['archive']['sha256'] != browser['latestRack']['archive']['sha256']
    assert lab.sql(db, f"SELECT name FROM inventory_rack WHERE id='{data['rack']}'") == data['changedName']
    assert lab.sql(db, f"SELECT count(*) FROM inventory_rack WHERE id='{data['emptyRack']}'") == '0'
    return dict(originalsStoredExact=2, receiptsAndAuditsExact=5,
                actualChangedAfterCommittedWrite=True, originalShaUnchanged=True,
                noGuessedConnections=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('workspace', 'candidate', 'output'):
        parser.add_argument('--'+name, type=Path, required=True)
    parser.add_argument('--expected-manifest-sha256', required=True)
    args = parser.parse_args()
    output = args.output.resolve(); candidate = args.candidate.resolve()
    if output.exists() or not output.is_relative_to((ROOT/'.local').resolve()):
        parser.error('NEW private output under checkout/.local required')
    manifest = candidate_inputs(candidate, args.expected_manifest_sha256)
    assert manifest['schema'] == 51
    output.mkdir(parents=True); pg.protect_directory(output)
    dll, frontend = candidate/'server/RackClick.Server.dll', candidate/'frontend'
    tools = configure(args.workspace.resolve(strict=True), output, dll)
    tools['node'] = args.workspace.resolve()/'.local/node-v24.21.0-win-x64/node.exe'
    pins = {p.relative_to(ROOT).as_posix(): sha(p) for p in SOURCES}
    for file in SOURCES:
        target = output/'sources'/file.relative_to(ROOT); target.parent.mkdir(parents=True, exist_ok=True); target.write_bytes(file.read_bytes())
    report = dict(result='FAIL', startedUtc=datetime.now(timezone.utc).isoformat(), platform=platform.platform(),
        candidateManifestSha256=args.expected_manifest_sha256.lower(), serverSha256=sha(dll), frontendSha256=sha(frontend/'app.js'),
        sourcePins=pins, schema=51, buildExecuted=False, installed=False, vmAccessed=False, dAccessed=False,
        manualWascarAcceptance=False, developerGuiTest=True,
        limits=['Fresh synthetic PostgreSQL17/loopback HTTP and real Edge; no installed QA, VM, D, TLS/service/MFA or adoption.',
                'P01 import, staging, export receipts, edit, logins and language preferences intentionally write only this fresh lab.',
                'The rack mutation is an authenticated HTTP command; export/download/reload/language/permission paths are actual GUI actions.'])
    lab = ApiLab('p03-independent-gui')
    try:
        with lab:
            db = lab.create_database('p03-current-original')
            data, password, raw = fixture(lab, db, dll, output)
            assert lab.sql(db, 'SELECT count(*),max(version) FROM schema_migration') == '51|51'
            role = pg.literal(db.runtime); assert db.runtime != db.owner
            assert lab.sql(db, f'SELECT rolsuper,rolcreatedb,rolcreaterole,rolreplication,rolbypassrls FROM pg_roles WHERE rolname={role}') == 'f|f|f|f|f'
            assert lab.sql(db, f"SELECT has_schema_privilege({role},'public','CREATE'),EXISTS(SELECT FROM pg_tables WHERE schemaname='public' AND tableowner={role})") == 'f|f'
            before, house_name = security(lab, db), lab.sql(db, 'SELECT name FROM systemhaus')
            server = lab.start_server(db, dll=dll, frontend=frontend)
            edge = output/'edge'; edge.mkdir()
            env = lab.environment(); env.update(RACKCLICK_TEST_ORIGIN=server.origin, RACKCLICK_TEST_USERNAME='p03-admin',
                RACKCLICK_TEST_PASSWORD=password, RACKCLICK_TEST_OUTPUT=str(edge), RACKCLICK_FIXTURE=json.dumps(data, ensure_ascii=True))
            with (output/'edge.private.log').open('wb') as log:
                completed = run_isolated([str(tools['node']), str(SCENARIO)], env=env, cwd=ROOT/'development/frontend', stdout=log, stderr=log, timeout=420)
            report['browserExitCode'] = completed.returncode
            assert completed.returncode == 0, 'Edge failed; private diagnostics retained'
            browser = json.loads((edge/'browser.json').read_text('utf-8'))
            measured = json.loads((edge/'p03-sanitized.json').read_text('utf-8'))
            private = json.loads((edge/'p03-private.json').read_text('utf-8'))
            assert browser['result'] == measured['result'] == 'PASS'
            measured.update(verify(lab, db, data, raw, private))
            assert security(lab, db) == before; assert lab.sql(db, 'SELECT name FROM systemhaus') == house_name
            # A real ASP.NET process restart over the same isolated PostgreSQL DB.
            first_pid = server.process.pid; server.close(); server = lab.start_server(db, dll=dll, frontend=frontend)
            assert server.process.pid != first_pid
            client = pg.Client(server); assert client.login('p03-admin', password).status == 200
            for receipt in [private['firstRack'], private['latestRack'], private['deletedRack']]:
                route = f"/api/v1/customers/{data['customer']}/racks/{receipt['rackId']}/exports/inventory-json/operations/{receipt['requestId']}"
                response = client.request('GET', route); assert response.status == 200 and response.json()['operation'] == receipt
            customer_status = client.request('GET', f"/api/v1/customers/{data['customer']}/exports/inventory-json/operations/{private['customer']['requestId']}")
            assert customer_status.status == 200 and customer_status.json()['operation'] == private['customer']
            for stage in [data['originalStage'], private['stage']]:
                original = client.request('GET', '/api/v1/imports/'+stage['stageId']+'/original')
                assert original.status == 200 and original.body == raw
            assert security(lab, db) == before
            measured.update(realHostRestart=True, newHostPidVerified=True, historicalReceiptsAfterRestartExact=4,
                            originalsAfterRestartExact=2, originalAndCurrentDistinct=True)
            report.update(result='PASS', browser=browser['browser'], measured=measured, securityConfigurationUnchanged=True,
                          houseNameUnchanged=True, restrictedRuntimeVerified=True, postgresql=lab.sql('postgres', 'SHOW server_version'))
    except Exception as error:
        report['failureType'] = type(error).__name__; (output/'failure.private.log').write_text(traceback.format_exc(), 'utf-8')
    finally:
        lab.close()
        report.update(labStopped=not lab.running, serversStopped=all(s.process.poll() is not None for s in lab.servers),
                      candidateUnchanged=candidate_inputs(candidate, args.expected_manifest_sha256) == manifest,
                      sourcesUnchanged=all(sha(ROOT/key) == value for key, value in pins.items()))
        if not all(report[key] for key in ('labStopped', 'serversStopped', 'candidateUnchanged', 'sourcesUnchanged')):
            report['result'] = 'FAIL'
        (output/'result.json').write_text(json.dumps(report, ensure_ascii=False, indent=2)+'\n', 'utf-8')
    print(json.dumps({key: value for key, value in report.items() if key not in ('sourcePins', 'measured')}, ensure_ascii=False))
    return 0 if report['result'] == 'PASS' else 1


if __name__ == '__main__':
    raise SystemExit(main())
