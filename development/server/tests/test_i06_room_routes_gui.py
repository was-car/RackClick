"""73/I-06.03: current room endpoint routes, reports and revoked access.

New synthetic PG17/Edge laboratory; pinned schema49 or opt-in full schema50 artifacts. This is
coverage of existing behavior, not a feature change or a fabricated red phase.
Raw logs, cookies, credentials and downloaded artifacts stay in new .local output.
"""
from __future__ import annotations
import argparse
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import platform
import re
import sys
import time
import uuid

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT/'development/server/tests'))
sys.path.insert(0, str(ROOT/'tools/windows'))
import pg_support
from pg_support import Client, literal, protect_directory
from test_i03_group_role_matrix import MatrixLab, PIN
from test_room_device_move_gui import fixture as room_fixture
from test_inventory_movement_gui import durable, project_by_id, tree
from windows_job import run_isolated

FRONT_PIN = '5294fd87a263ec700a4901466535070f270b0db943f69997a62985cb128f4c0e'
SOURCES = [Path(__file__), ROOT/'development/frontend/tests/browser-i06-room-routes.mjs',
    ROOT/'development/frontend/tests/browser-client-changes-support.mjs',
    ROOT/'development/frontend/src/inventory-reports.ts', ROOT/'development/frontend/src/api.ts',
    ROOT/'development/frontend/src/hardware-connector-classification.mjs',
    *[Path(__file__).with_name(name) for name in ('pg_support.py', 'test_i03_group_role_matrix.py',
      'test_room_device_move_gui.py', 'test_client_changes_gui.py', 'test_inventory_movement_gui.py')],
    ROOT/'tools/windows/windows_job.py']
TABLES = ['customer', 'inventory_site', 'inventory_building', 'inventory_room', 'inventory_rack',
    'inventory_device', 'inventory_port_group', 'inventory_port', 'inventory_connection',
    'inventory_connection_endpoint', 'operation', 'audit_event', 'audit_context', 'audit_context_object']

def sha(path): return hashlib.sha256(Path(path).read_bytes()).hexdigest()
def digest(value): return hashlib.sha256(json.dumps(value, sort_keys=True, ensure_ascii=True).encode()).hexdigest()
def canonical(value):
    return {k: sorted(json.dumps(r, sort_keys=True, ensure_ascii=True) for r in rows) for k, rows in value.items()}
def rows(lab, db):
    return {table: json.loads(lab.sql(db, f"SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]') FROM {table} t")) for table in TABLES}
def inputs(dll, front, manifest=None):
    value = {'sources': {p.relative_to(ROOT).as_posix(): sha(p) for p in SOURCES},
             'server': tree(dll.parent), 'frontend': tree(front)}
    if manifest is not None: value['candidateManifestSha256'] = sha(manifest)
    return value

def candidate_inputs(candidate, external_sha):
    """Trust only an explicitly supplied external manifest digest, then all bytes.

    The historical schema49 mode below remains available with its original pins.
    This additional opt-in is the coordinated schema50 journal fix candidate.
    """
    candidate = candidate.resolve(strict=True)
    manifest_path = candidate/'CANDIDATE.json'
    if not re.fullmatch(r'[0-9a-fA-F]{64}', external_sha or '') or sha(manifest_path) != external_sha.lower():
        raise ValueError('External candidate manifest SHA256 mismatch')
    manifest = json.loads(manifest_path.read_text('utf-8'))
    records = manifest['files']; paths = [record['path'] for record in records]
    if manifest['schema'] != 50 or len(paths) != 78 or len(set(paths)) != 78:
        raise ValueError('Complete schema50 78-file candidate required')
    actual = {p.relative_to(candidate).as_posix() for p in candidate.rglob('*') if p.is_file()}
    if actual != set(paths) | {'CANDIDATE.json'}:
        raise ValueError('Candidate actual file set differs from externally pinned manifest')
    for record in records:
        relative = record['path']; target = (candidate/relative).resolve(strict=True)
        if (not relative.startswith(('server/', 'frontend/')) or '\\' in relative
                or not target.is_relative_to(candidate) or sha(target) != record['sha256']):
            raise ValueError('Candidate path or byte SHA256 mismatch')
    dll, front = candidate/'server/RackClick.Server.dll', candidate/'frontend'
    if 'server/RackClick.Server.dll' not in paths or 'frontend/app.js' not in paths:
        raise ValueError('Candidate entry artifacts missing from manifest')
    return dll, front, manifest['schema'], len(records), external_sha.lower()

def endpoint_checks(project, views, ids):
    """Independent expected physical identity/path from the literal SQL fixture."""
    by_id = {p['id']: p for p in views['ports']['items']}
    for key, device, group, peer, cable in [
        ('pdose', 'dose', 'gdose', 'pa', 'cable'),
        ('pdose2', 'dose', 'gdose', 'pend', 'roomCable'),
        ('pend', 'end', 'gend', 'pdose2', 'roomCable')]:
        port = by_id[ids[key]]
        assert port['deviceId'] == ids[device] and port['groupId'] == ids[group]
        assert port['roomId'] == ids['roomB'] and port['rackId'] is None
        assert [(p['kind'], p['id']) for p in port['path']] == [
            ('site', ids['siteB']), ('building', ids['buildingB']), ('room', ids['roomB']),
            ('device', ids[device]), ('port', ids[key])]
        assert [p['name'] for p in port['path']][:3] == [
            'Sede B literal <img> Ω', 'Edificio B 東京', 'Sala homónima Ω']
        assert port['connectionIds'] == [ids[cable]] and port['peerPortIds'] == [ids[peer]]
    assert not by_id[ids['pdose3']]['connected']
    assert by_id[ids['pdose3']]['connectionIds'] == []
    assert by_id[ids['pa']]['roomId'] == ids['roomA']
    assert by_id[ids['pa']]['rackId'] == ids['rackA']
    cables = {c['id']: c for c in views['connections']['items']}
    assert set(cables) == {ids['cable'], ids['roomCable']}
    for key, left, right in [('cable', 'pa', 'pdose'), ('roomCable', 'pdose2', 'pend')]:
        cable = cables[ids[key]]
        assert cable['from'] == by_id[ids[left]] and cable['to'] == by_id[ids[right]]
        assert cable['crossRack'] is None
    searches = {p['id']: p for p in views['search']['items']}
    for key in ['dose', 'end', 'pdose', 'pdose2', 'pdose3', 'pend']:
        assert searches[ids[key]]['roomId'] == ids['roomB']
        assert searches[ids[key]]['rackId'] is None
    assert all(d['roomId'] == ids['roomB'] for d in project['devices'] if d['id'] in [ids['dose'], ids['end']])

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--workspace', type=Path, required=True)
    p.add_argument('--dll', type=Path)
    p.add_argument('--frontend', type=Path)
    p.add_argument('--candidate', type=Path, help='Opt-in complete schema50 candidate; external manifest digest required')
    p.add_argument('--expected-manifest-sha256', help='Externally supplied trusted CANDIDATE.json SHA256, never self-selected')
    p.add_argument('--output', type=Path, required=True)
    a = p.parse_args()
    workspace = a.workspace.resolve(strict=True)
    if bool(a.candidate) != bool(a.expected_manifest_sha256):
        p.error('--candidate and --expected-manifest-sha256 must be supplied together')
    if a.candidate:
        if a.dll or a.frontend:
            p.error('Candidate mode derives DLL/frontend; do not combine explicit entry paths')
        try:
            dll, front, schema, file_count, manifest_sha = candidate_inputs(a.candidate, a.expected_manifest_sha256)
        except (ValueError, KeyError, TypeError, OSError) as error:
            p.error(str(error))
    else:
        if not a.dll or not a.frontend:
            p.error('Original schema49 mode requires explicit --dll and --frontend')
        dll, front = a.dll.resolve(strict=True), a.frontend.resolve(strict=True)
        schema, file_count, manifest_sha = 49, 77, None
        if sha(dll) != PIN or sha(front/'app.js') != FRONT_PIN:
            p.error('Frozen schema49 DLL/frontend pin mismatch; no laboratory created')
    output = a.output.resolve()
    if not output.is_relative_to((ROOT/'.local').resolve()) or output.exists():
        p.error('Output must be a NEW absolute private directory under this checkout .local')
    assert len(tree(dll.parent)) + len(tree(front)) == file_count, 'Complete frozen candidate required'
    output.mkdir(parents=True, exist_ok=False); protect_directory(output)
    manifest_path = a.candidate.resolve()/'CANDIDATE.json' if a.candidate else None
    pinned = inputs(dll, front, manifest_path)
    for source in SOURCES:
        target = output/'sources'/source.relative_to(ROOT)
        target.parent.mkdir(parents=True, exist_ok=True); target.write_bytes(source.read_bytes())
    (output/'inputs.json').write_text(json.dumps(pinned, indent=2)+'\n', encoding='utf-8')
    # Tool binaries live in ROOT. All newly generated lab files live in this run.
    pg_support.WORKSPACE = workspace
    fixed_tools = pg_support.toolchain(); pg_support.toolchain = lambda: fixed_tools
    pg_support.WORKSPACE = output; pg_support.SERVER_ROOT = ROOT/'development/server'; pg_support.DEFAULT_DLL = dll
    lab = MatrixLab('i06-routes73'); started = time.monotonic()
    report = {'schema': 'rackclick-i06.03-room-routes-v1', 'userDate': '2026-12-01',
        'startedUtcMeasured': datetime.now(timezone.utc).isoformat(), 'platform': platform.platform(),
        'result': 'FAIL', 'sourcePins': pinned['sources'], 'serverSha256': sha(dll),
        'frontendSha256': sha(front/'app.js'), 'candidateFileCount': file_count,
        'expectedSchemaVersion': schema, 'externalManifestSha256': manifest_sha,
        'buildExecuted': False, 'productModified': False, 'realQaAccessed': False,
        'mfa': 'Disabled only for this new loopback laboratory process',
        'fixture': 'SQL synthetic accounts/inventory, tested room moves GUI; subsequent cable note HTTP',
        'limits': ['No Wascar acceptance, installer, VM/D, Windows reboot or production HTTPS.',
                   'Two browser contexts; controlled order, not a kernel concurrency race.',
                   'Already downloaded files remain local; no claim of historical file revocation.',
                   'One complete customer HTML/es and two customer CSV kinds; not all formats/languages.']}
    try:
        with lab:
            db = lab.create_database('i06-routes73')
            ids, password = room_fixture(lab, db, dll)
            export_grant = str(uuid.uuid4())
            lab.sql(db, f"INSERT INTO permission_grant VALUES('{export_grant}','{ids['house']}','{ids['readerGroup']}','reports.export','{ids['customer']}',NULL);", sensitive=True)
            assert lab.sql(db, 'SELECT max(version) FROM schema_migration') == str(schema)
            lab.grant_runtime(db)
            flags = lab.sql(db, f"SELECT rolsuper,rolcreatedb,rolcreaterole,rolbypassrls FROM pg_roles WHERE rolname={literal(db.runtime)}")
            assert flags == 'f|f|f|f'
            assert lab.sql(db, f"SELECT has_schema_privilege({literal(db.runtime)},'public','CREATE'),EXISTS(SELECT FROM pg_tables WHERE schemaname='public' AND tableowner={literal(db.runtime)})") == 'f|f'
            before = durable(lab, db)
            server = lab.start_server(db, dll=dll, frontend=front)
            env = lab.environment(); env.update(RACKCLICK_TEST_ORIGIN=server.origin,
                RACKCLICK_TEST_USERNAME='move-admin', RACKCLICK_TEST_PASSWORD=password,
                RACKCLICK_TEST_OUTPUT=str(output), RACKCLICK_FIXTURE=json.dumps(ids))
            with (output/'browser.private.log').open('wb') as log, ThreadPoolExecutor(1) as pool:
                pending = pool.submit(run_isolated, [str(fixed_tools['node']), str(ROOT/'development/frontend/tests/browser-i06-room-routes.mjs')],
                    env=env, cwd=ROOT/'development/frontend', stdout=log, stderr=log, timeout=300)
                deadline = time.monotonic()+250
                while not (output/'before-denials.ready.json').exists():
                    if pending.done(): raise RuntimeError(f'Browser exited before SQL denial checkpoint ({pending.result().returncode}); private evidence retained')
                    if time.monotonic()>deadline: raise RuntimeError('Browser SQL denial checkpoint timed out')
                    time.sleep(.1)
                denied_before = rows(lab, db)
                (output/'before-denials.release').write_text('SQL checkpoint captured\n', encoding='utf-8')
                done = pending.result(timeout=90)
            report['browserExitCode'] = done.returncode
            if done.returncode: raise RuntimeError('Browser scenario failed; exact sources/private evidence retained')
            denied_after = rows(lab, db)
            assert denied_after == denied_before, 'Denied reads/exports/move and GUI reload altered inventory/customer/operation/audit/context'
            report['negativeSql'] = {'tablesCompared': len(TABLES), 'exactRowsUnchanged': True,
                                     'beforeSha256': digest(denied_before), 'afterSha256': digest(denied_after)}
            expected = json.loads((output/'expected-project.json').read_text('utf-8'))
            after = durable(lab, db); wanted = json.loads(json.dumps(before))
            for row in wanted['inventory_device']:
                if row['id'] == ids['dose']: row.update(room_id=ids['roomB'], sort_order=4)
                if row['id'] == ids['end']: row.update(room_id=ids['roomB'], sort_order=5)
            for row in wanted['inventory_connection']:
                if row['id'] == ids['roomCable']: row['note'] = 'Aviso posterior al traslado <img> Ω'
            assert canonical(after) == canonical(wanted), 'Only exact two placements/orders and explicit cable note changed'
            browser = json.loads((output/'browser.json').read_text('utf-8'))
            receipts = json.loads((output/'receipts.json').read_text('utf-8'))
            # Browser report includes only sanitized metadata, no CSRF/request headers.
            report.update(browser=browser['browser'], browserChecks=browser['checks'],
                          currentRouteReceipts=receipts)
            server.close(); restart = lab.start_server(db, dll=dll, frontend=front)
            admin = Client(restart); assert admin.login('move-admin', password).status == 200
            current = admin.request('GET', f"/api/v1/customers/{ids['customer']}/project")
            assert current.status == 200 and current.headers['etag'] == f'"{expected["revision"]}"'
            assert project_by_id(current.json()) == project_by_id(expected)
            views = {}
            for view in ['ports', 'connections', 'search']:
                response = admin.request('GET', f"/api/v1/customers/{ids['customer']}/inventory/{view}?limit=100", headers={'If-Match': f'"{expected["revision"]}"'})
                assert response.status == 200; views[view] = response.json()
            endpoint_checks(expected, views, ids)
            reader = Client(restart); assert reader.login('move-reader', password).status == 200
            statuses = {}
            for name, route in [('project','project'), ('ports','inventory/ports'), ('connections','inventory/connections'),
                ('search','inventory/search'), ('changes','changes?afterRevision=1'),
                ('csvReceipt','reports/operations/'+receipts['reports'][0]['requestId']),
                ('htmlReceipt','reports/printable/operations/'+receipts['reports'][2]['requestId'])]:
                response = reader.request('GET', f"/api/v1/customers/{ids['customer']}/{route}", headers={'If-Match':f'"{expected["revision"]}"'})
                assert response.status == 404, (name, response.status)
                statuses[name] = response.status
            assert canonical(durable(lab, db)) == canonical(after)
            report.update(result='PASS', postgresVersion=lab.sql('postgres','SHOW server_version'), schemaVersion=schema,
                restrictedRuntimeFlags=flags, schema49Prepared=schema==49, runtimePreparedSchema=schema, exactNineTableDeltaOnly=True,
                aspNetRestartPersistence=True, restartDeniedStatuses=statuses,
                sqlBeforeSha256=digest(canonical(before)), sqlAfterSha256=digest(canonical(after)),
                sqlRowCounts={name: len(value) for name,value in after.items()})
    except Exception as error:
        report.update(failureType=type(error).__name__, failure=str(error))
    finally:
        final_inputs = inputs(dll, front, manifest_path)
        report.update(seconds=round(time.monotonic()-started,3), labStopped=not lab.running,
            serversStopped=all(s.process.poll() is not None for s in lab.servers), inputsUnchanged=final_inputs==pinned)
        if final_inputs != pinned: report['result'] = 'FAIL_INPUTS_CHANGED'
        (output/'result.json').write_text(json.dumps(report,indent=2,ensure_ascii=True)+'\n',encoding='utf-8')
        print(json.dumps({k:v for k,v in report.items() if k not in ['sourcePins','currentRouteReceipts','browserChecks']},indent=2))
    return 0 if report['result']=='PASS' and report['labStopped'] and report['serversStopped'] else 1

if __name__ == '__main__': raise SystemExit(main())
