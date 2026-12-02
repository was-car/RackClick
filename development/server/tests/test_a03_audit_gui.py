"""A03 external-event metadata in real Edge on an externally pinned candidate.

New synthetic PostgreSQL17 lab and restricted runtime only. SQL rows explicitly
exercise the reader, not the corresponding production writer. One real self
preference and one v1 Systemhaus rename are created over HTTP. No default DLL,
build, installed QA, VM, D:, installation or Wascar acceptance is used.
"""
from __future__ import annotations

import argparse
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import platform
import secrets
import sys
import threading
import time
import uuid

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT/'development/server/tests'))
sys.path.insert(0, str(ROOT/'tools/windows'))
import pg_support as pg
from test_i03_faces_gui import configure
from test_i07_topology_api import ApiLab, candidate_inputs
from windows_job import run_isolated

SCENARIO = ROOT/'development/frontend/tests/browser-a03-audit-external.mjs'
SOURCES = [Path(__file__), SCENARIO,
           ROOT/'development/frontend/tests/browser-client-changes-support.mjs',
           *[ROOT/'development/server/tests'/name for name in (
               'pg_support.py', 'test_i03_faces_gui.py',
               'test_i03_group_role_matrix.py', 'test_i07_topology_api.py',
               'test_admin_audit_gui.py', 'audit_administration_fixture.py',
               'test_admin_effective_permissions_gui.py')],
           *[ROOT/'development/frontend/src'/name for name in (
               'AdminAudit.jsx', 'AdminAuditContext.jsx', 'admin-audit.ts',
               'admin-audit-context.ts')]]


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def external_fixture(lab, db):
    # Import after configure: the legacy fixture's bootstrap resolves only the
    # externally pinned DLL, rather than its historical default build path.
    from test_admin_audit_gui import fixture
    data, password = fixture(lab, db, '5')
    house = lab.sql(db, 'SELECT id FROM systemhaus')
    # Match UserNames.Normalize's existing lowercase identity policy. Direct
    # SQL deliberately bypasses account creation, but must still seed a login.
    current_name = 'a03 cuenta actual ω <img> 😀'
    former_name = data['name']
    canaries = [secrets.token_urlsafe(34), secrets.token_urlsafe(34)]
    actions = ['user.preference.set.cancel', 'inventory.rack.update',
               'user.deviceTemplate.capture', 'auth.mfa.policy.require_all',
               'future.a03.<img>']
    rows = []
    commands = ['BEGIN;']
    for index, action in enumerate(actions):
        event, request, resource = [str(uuid.uuid4()) for _ in range(3)]
        before = dict(userName=former_name, name='A03 stored private before',
                      revision=7, password=canaries[0])
        after = dict(userName=former_name, name='A03 stored private after',
                     revision=8, token=canaries[1],
                     state='cancelled' if action.endswith('.cancel') else 'committed')
        commands.append(
            'INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,'
            'resource_id,before_json,after_json,occurred_at) VALUES('
            f"'{event}','{house}','{data['secondary']}','{request}',"
            f"{pg.literal(action)},'{resource}',{pg.literal(json.dumps(before))},"
            f"{pg.literal(json.dumps(after))},'2099-01-01T12:34:56.123456Z'::timestamptz"
            f" - interval '{index} milliseconds');")
        rows.append(dict(id=event, requestId=request, resourceId=resource,
                         action=action, actorId=data['secondary'],
                         provenance='synthetic SQL reader fixture; not a writer execution'))
    # Rename only the synthetic account after the rows were inserted. Its UUID
    # remains unchanged; no claim is made about a user-rename application API.
    commands.append(f"UPDATE app_user SET username={pg.literal(current_name)} "
                    f"WHERE id='{data['secondary']}'; COMMIT;")
    lab.sql(db, '\n'.join(commands), sensitive=True)
    assert lab.sql(db, 'SELECT count(*) FROM audit_context WHERE event_id IN ('+
                   ','.join(pg.literal(row['id']) for row in rows)+')') == '0'
    data.update(house=house, currentName=current_name, formerName=former_name,
                name=current_name, externalRows=rows)
    return data, password, canaries


def actual_events(lab, db, server, password, data):
    client = pg.Client(server)
    assert client.login('browser-admin', password).status == 200
    revision = client.request('GET', '/api/v1/systemhaus').json()['revision']
    request = str(uuid.uuid4())
    response = client.request('PUT', '/api/v1/systemhaus',
        {'name': 'A03 v1 recorded name Ω <b>literal</b>'},
        {'If-Match': f'"{revision}"', 'Idempotency-Key': request,
         'X-RackClick-Actor': data['admin']})
    assert response.status == 200, 'Synthetic HTTP Systemhaus rename failed'
    data['liveNameEvent'] = lab.sql(db, f"SELECT id FROM audit_event WHERE request_id='{request}'")
    preferences = client.request('GET', '/api/v1/me/preferences').json()
    request = str(uuid.uuid4())
    response = client.request('POST', '/api/v1/me/preferences',
        {'key': 'theme', 'value': 'light'},
        {'If-Match': f'"preferences-{preferences["revision"]}"',
         'Idempotency-Key': request, 'X-RackClick-Actor': data['admin']})
    assert response.status == 200 and response.json()['result']['changed'] is True
    data['livePreferenceEvent'] = lab.sql(db,
        f"SELECT id FROM audit_event WHERE request_id='{request}' AND action='user.preference.set'")
    assert str(uuid.UUID(data['liveNameEvent'])) == data['liveNameEvent']
    assert str(uuid.UUID(data['livePreferenceEvent'])) == data['livePreferenceEvent']
    data['actualWrites'] = ['PUT /api/v1/systemhaus', 'POST /api/v1/me/preferences (theme=light)']


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('workspace', 'candidate', 'output'):
        parser.add_argument('--'+name, type=Path, required=True)
    parser.add_argument('--expected-manifest-sha256', required=True)
    args = parser.parse_args()
    output = args.output.resolve()
    if output.exists() or not output.is_relative_to((ROOT/'.local').resolve()):
        parser.error('Choose a NEW private output directory under this checkout/.local')
    candidate = args.candidate.resolve()
    manifest = candidate_inputs(candidate, args.expected_manifest_sha256)
    if manifest['schema'] != 51:
        parser.error('A03 requires a complete externally pinned schema51 candidate')
    output.mkdir(parents=True)
    pg.protect_directory(output)
    dll, frontend = candidate/'server/RackClick.Server.dll', candidate/'frontend'
    tools = configure(args.workspace.resolve(strict=True), output, dll)
    pins = {p.relative_to(ROOT).as_posix(): sha(p) for p in SOURCES}
    for source in SOURCES:
        target = output/'sources'/source.relative_to(ROOT)
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(source.read_bytes())
    report = dict(result='FAIL', startedUtc=datetime.now(timezone.utc).isoformat(),
        platform=platform.platform(), candidateManifestSha256=args.expected_manifest_sha256.lower(),
        serverSha256=sha(dll), frontendSha256=sha(frontend/'app.js'), schema=51,
        sourcePins=pins, developerGuiTest=True, manualWascarAcceptance=False,
        installed=False, buildExecuted=False, vmAccessed=False, dAccessed=False,
        mfaProvider=False, sqlFixturesAreWriterEvidence=False,
        limits=['Synthetic SQL external rows test reader/UI, not those producer paths.',
                'One HTTP preference and one HTTP v1 rename; locale preferences and membership revocation are separate real writes.',
                'No arbitrary JSON publication, history reconstruction, full21-shape regression, Wascar QA or installation.'])
    stop = threading.Event()
    monitor_errors = []
    worker = None
    lab = ApiLab('a03-external-audit-gui')
    try:
        with lab:
            db = lab.create_database('a03-external-audit-gui')
            data, password, canaries = external_fixture(lab, db)
            lab.grant_runtime(db)
            assert lab.sql(db, 'SELECT count(*),max(version) FROM schema_migration') == '51|51'
            role = pg.literal(db.runtime)
            assert db.runtime != db.owner
            assert lab.sql(db, 'SELECT rolsuper,rolcreatedb,rolcreaterole,rolreplication,rolbypassrls '
                           f'FROM pg_roles WHERE rolname={role}') == 'f|f|f|f|f'
            assert lab.sql(db, f"SELECT has_schema_privilege({role},'public','CREATE'),"
                           f'EXISTS(SELECT FROM pg_tables WHERE schemaname=\'public\' AND tableowner={role})') == 'f|f'
            server = lab.start_server(db, dll=dll, frontend=frontend)
            actual_events(lab, db, server, password, data)

            def monitor():
                from test_admin_effective_permissions_gui import durable
                try:
                    while not stop.is_set() and not (db.directory/'readonly.begin').exists():
                        time.sleep(.02)
                    if stop.is_set(): return
                    before = durable(lab, db)
                    (db.directory/'readonly.ready').write_text('ready', 'utf-8')
                    while not stop.is_set() and not (db.directory/'readonly.end').exists():
                        time.sleep(.02)
                    if stop.is_set(): return
                    (db.directory/'readonly.result').write_text(
                        json.dumps({'unchanged': before == durable(lab, db)}), 'utf-8')
                except Exception as error:
                    monitor_errors.append(type(error).__name__)

            worker = threading.Thread(target=monitor, daemon=True)
            worker.start()
            browser_output = output/'edge'
            browser_output.mkdir()
            env = lab.environment()
            env.update(RACKCLICK_TEST_ORIGIN=server.origin,
                RACKCLICK_TEST_USERNAME='browser-admin', RACKCLICK_TEST_PASSWORD=password,
                RACKCLICK_TEST_OUTPUT=str(browser_output), RACKCLICK_SIGNALS=str(db.directory),
                RACKCLICK_FIXTURE=json.dumps(data, ensure_ascii=True),
                RACKCLICK_A03_SCOPE='a03-091-095-external-audit-schema51',
                RACKCLICK_A03_REDACTION_CANARIES_JSON=json.dumps(canaries+['synthetic-hidden-audit']))
            with (output/'edge.private.log').open('wb') as log:
                completed = run_isolated([str(tools['node']), str(SCENARIO)], env=env,
                    cwd=ROOT/'development/frontend', stdout=log, stderr=log, timeout=300)
            stop.set()
            worker.join(5)
            report.update(browserExitCode=completed.returncode, monitorErrors=monitor_errors,
                postgresql=lab.sql('postgres', 'SHOW server_version'),
                restrictedRuntimeVerified=True,
                runtimePrepared=db.name in lab.runtime_preparations,
                actualSetupWrites=data['actualWrites'],
                syntheticReaderActions=[r['action'] for r in data['externalRows']])
            assert completed.returncode == 0 and not monitor_errors, 'Edge focus failed; raw diagnostics remain private'
            browser = json.loads((browser_output/'browser.json').read_text('utf-8'))
            assertions = json.loads((browser_output/'a03-sanitized.json').read_text('utf-8'))
            assert browser['result'] == assertions['result'] == 'PASS'
            report.update(result='PASS', browser=browser['browser'],
                          measured=assertions, browserReportSha256=sha(browser_output/'browser.json'))
    except Exception as error:
        report['failureType'] = type(error).__name__
    finally:
        stop.set()
        if worker: worker.join(5)
        lab.close()
        report.update(labStopped=not lab.running,
            serversStopped=all(s.process.poll() is not None for s in lab.servers),
            candidateUnchanged=candidate_inputs(candidate, args.expected_manifest_sha256) == manifest,
            sourcesUnchanged=all(sha(ROOT/name) == value for name, value in pins.items()))
        if not all(report[k] for k in ('labStopped', 'serversStopped', 'candidateUnchanged', 'sourcesUnchanged')):
            report['result'] = 'FAIL'
        (output/'result.json').write_text(json.dumps(report, ensure_ascii=False, indent=2)+'\n', 'utf-8')
    print(json.dumps({k: v for k, v in report.items() if k not in ('sourcePins', 'measured')}, ensure_ascii=False))
    return 0 if report['result'] == 'PASS' else 1


if __name__ == '__main__':
    raise SystemExit(main())
