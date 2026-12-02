"""Independent P02 Edge GUI on an externally pinned candidate and fresh PG17.

No build, installation, existing QA/VM/D or real backup. Original files, SQL,
credentials, headers and diagnostics remain under a NEW private output directory.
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
from test_p01_import_gui import project, security
from windows_job import run_isolated

SCENARIO = ROOT/'development/frontend/tests/browser-p02-import-inspection.mjs'
SOURCES = [Path(__file__), SCENARIO,
           ROOT/'development/frontend/tests/browser-client-changes-support.mjs',
           *[ROOT/'development/server/tests'/name for name in (
               'pg_support.py', 'test_i03_faces_gui.py',
               'test_i03_group_role_matrix.py', 'test_i07_topology_api.py',
               'test_inventory_postgres.py', 'test_postgres.py', 'test_p01_import_gui.py')],
           ROOT/'tools/windows/windows_job.py']


def sha(file):
    return hashlib.sha256(Path(file).read_bytes()).hexdigest()


def fixture(lab, db, dll, output):
    password = secrets.token_urlsafe(32)
    if lab.bootstrap(db, 'p02-admin', password, dll=dll).returncode:
        raise RuntimeError('Synthetic bootstrap failed')
    house, admin = lab.sql(db, 'SELECT id FROM systemhaus; SELECT id FROM app_user').splitlines()
    user, group = [str(uuid.uuid4()) for _ in range(2)]
    lab.sql(db, f"""
        INSERT INTO app_user(id,systemhaus_id,username,password_hash)
        SELECT '{user}',systemhaus_id,'p02-no-transfer',password_hash
        FROM app_user WHERE id='{admin}';
        INSERT INTO user_group VALUES('{group}','{house}','P02 limited own synthetic');
        INSERT INTO user_group_member VALUES('{house}','{user}','{group}');
        INSERT INTO permission_grant VALUES
        ('{uuid.uuid4()}','{house}','{group}','systemhaus.read',NULL,NULL),
        ('{uuid.uuid4()}','{house}','{group}','security.manage',NULL,NULL);
        """, sensitive=True)
    malicious = 'literal </script><img src=x onerror="globalThis.__p02Xss=1"> & Ω'
    ports = [dict(id='dup-port', type='rj45', gn=1, groupId='ambiguous', label=malicious),
             dict(id='dup-port', type='rj45', gn=1, groupId='ambiguous', label='second owner'),
             dict(id='other-port', type='rj45', gn=2, label='other literal')]
    cables = [dict(id='same-cable', fp='dup-port', tp='other-port', note='first literal '+malicious),
              dict(id='same-cable', fp='dup-port', tp='missing', note='second literal '+malicious)]
    cables += [dict(id=f'filler-{i}', fp=f'free-a-{i}', tp=f'free-b-{i}', note=f'keep filler {i}') for i in range(27)]
    source = dict(version='0.8', racks=[dict(id='rack', size=24,
                  devs=[dict(id='device', name='Literal device', ports=ports)],
                  conns=cables, unknownExtension='§🌍'*5000)],
                  crossConns=[dict(id='cross-cable', fp='dup-port', tp='remote', note='cross literal')])
    corrected = project()
    corrected['racks'] = corrected['racks'][:2]
    originals = {
        'invalidFile': b'\xef\xbb\xbf'+json.dumps(source, ensure_ascii=False, separators=(',', ':')).encode()+b'\r\n  ',
        'malformedFile': b'{"version":"0.8","extension":"'+('§🌍'*5000).encode()+b'",\r\n"racks":[{',
        'nonUtf8File': bytes([0xff, 0xfe, 0xc3, 0x28, 0]),
        'correctedFile': json.dumps(corrected, ensure_ascii=False, separators=(',', ':')).encode(),
    }
    data = dict(admin=admin, house=house)
    for key, raw in originals.items():
        file = output/(key+'.private.json')
        file.write_bytes(raw)
        data[key] = str(file)
    return data, password, originals


def verify(lab, db, browser, originals):
    assert len(browser['stages']) == 4
    for stage, raw in zip(browser['stages'], originals.values()):
        stage_id = str(uuid.UUID(stage['stageId']))
        stored = json.loads(lab.sql(db, f"SELECT result_json FROM operation WHERE request_id='{stage_id}'"))
        assert stored['kind'] == 'inventoryImportStage'
        assert base64.b64decode(stored['originalBase64']) == raw
        assert stage['originalSha256'] == hashlib.sha256(raw).hexdigest()
        assert stage['byteLength'] == len(raw)
    assert lab.sql(db, "SELECT count(*) FROM operation WHERE result_json->>'kind'='inventoryImport'") == '0'
    assert lab.sql(db, "SELECT count(*) FROM audit_event WHERE action='inventory.import.commit'") == '0'
    assert lab.sql(db, "SELECT count(*) FROM operation WHERE result_json->>'kind'='inventoryImportStage'") == '4'
    assert lab.sql(db, "SELECT count(*) FROM operation WHERE result_json->>'kind'='inventoryImportPlan'") == '1'
    assert lab.sql(db, 'SELECT revision FROM systemhaus') == str(browser['revisionAfter'])
    assert lab.sql(db, 'SELECT count(*) FROM customer') == '50'
    assert browser['staleStatuses'] == [412, 412]
    assert len(browser['records']) == 35 and len(browser['connections']) == 30
    assert len(browser['groups']) == 58
    assert len({r['index'] for r in browser['records']}) == 35
    assert len({c['index'] for c in browser['connections']}) == 30
    return dict(storedOriginalsExact=4, inventoryImportCommits=0,
                importCommitAudits=0, stageReceipts=4, planReceipts=1,
                onlyActualDemo50ChangedInventory=True, realStaleApiStatuses=[412, 412])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('workspace', 'candidate', 'output'):
        parser.add_argument('--'+name, type=Path, required=True)
    parser.add_argument('--expected-manifest-sha256', required=True)
    args = parser.parse_args()
    output = args.output.resolve()
    candidate = args.candidate.resolve()
    if output.exists() or not output.is_relative_to((ROOT/'.local').resolve()):
        parser.error('NEW private output under checkout/.local required')
    manifest = candidate_inputs(candidate, args.expected_manifest_sha256)
    assert manifest['schema'] == 51
    output.mkdir(parents=True)
    pg.protect_directory(output)
    dll, frontend = candidate/'server/RackClick.Server.dll', candidate/'frontend'
    tools = configure(args.workspace.resolve(strict=True), output, dll)
    tools['node'] = args.workspace.resolve()/'.local/node-v24.21.0-win-x64/node.exe'
    pins = {p.relative_to(ROOT).as_posix(): sha(p) for p in SOURCES}
    for file in SOURCES:
        target = output/'sources'/file.relative_to(ROOT)
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(file.read_bytes())
    report = dict(result='FAIL', startedUtc=datetime.now(timezone.utc).isoformat(),
                  platform=platform.platform(), candidateManifestSha256=args.expected_manifest_sha256.lower(),
                  serverSha256=sha(dll), frontendSha256=sha(frontend/'app.js'), sourcePins=pins,
                  schema=51, buildExecuted=False, installed=False, vmAccessed=False, dAccessed=False,
                  manualWascarAcceptance=False, developerGuiTest=True,
                  limits=['Synthetic fixtures on a new developer PG17 lab; no installed QA, VM, D, real backup or adoption.',
                          'Preferences, logins, four stages and a preview are intentional writes. Real Demo50 load intentionally invalidates the plan.',
                          'HTTP matrix covers independent rollback/locking/current-authority cases; this GUI run does not re-credit them.'])
    lab = ApiLab('p02-independent-gui')
    try:
        with lab:
            assert int(lab.sql('postgres', 'SHOW server_version_num'))//10000 == 17
            db = lab.create_database('p02-inspection')
            data, password, originals = fixture(lab, db, dll, output)
            lab.grant_runtime(db)
            assert lab.sql(db, 'SELECT count(*),max(version) FROM schema_migration') == '51|51'
            role = pg.literal(db.runtime)
            assert db.runtime != db.owner
            assert lab.sql(db, f'SELECT rolsuper,rolcreatedb,rolcreaterole,rolreplication,rolbypassrls FROM pg_roles WHERE rolname={role}') == 'f|f|f|f|f'
            assert lab.sql(db, f"SELECT has_schema_privilege({role},'public','CREATE'),EXISTS(SELECT FROM pg_tables WHERE schemaname='public' AND tableowner={role})") == 'f|f'
            before, house_name = security(lab, db), lab.sql(db, 'SELECT name FROM systemhaus')
            server = lab.start_server(db, dll=dll, frontend=frontend)
            edge = output/'edge'
            edge.mkdir()
            env = lab.environment()
            env.update(RACKCLICK_TEST_ORIGIN=server.origin, RACKCLICK_TEST_USERNAME='p02-admin',
                       RACKCLICK_TEST_PASSWORD=password, RACKCLICK_TEST_OUTPUT=str(edge),
                       RACKCLICK_FIXTURE=json.dumps(data, ensure_ascii=True))
            with (output/'edge.private.log').open('wb') as log:
                completed = run_isolated([str(tools['node']), str(SCENARIO)], env=env,
                                         cwd=ROOT/'development/frontend', stdout=log, stderr=log, timeout=420)
            report['browserExitCode'] = completed.returncode
            assert completed.returncode == 0, 'Edge failed; private diagnostics retained'
            browser = json.loads((edge/'browser.json').read_text('utf-8'))
            measured = json.loads((edge/'p02-sanitized.json').read_text('utf-8'))
            private = json.loads((edge/'p02-private.json').read_text('utf-8'))
            assert browser['result'] == measured['result'] == 'PASS'
            assert security(lab, db) == before
            assert lab.sql(db, 'SELECT name FROM systemhaus') == house_name
            measured.update(verify(lab, db, private, originals))
            report.update(result='PASS', browser=browser['browser'], measured=measured,
                          securityConfigurationUnchanged=True, houseNameUnchanged=True,
                          restrictedRuntimeVerified=True, postgresql=lab.sql('postgres', 'SHOW server_version'))
    except Exception as error:
        report['failureType'] = type(error).__name__
        (output/'failure.private.log').write_text(traceback.format_exc(), 'utf-8')
    finally:
        lab.close()
        report.update(labStopped=not lab.running,
                      serversStopped=all(s.process.poll() is not None for s in lab.servers),
                      candidateUnchanged=candidate_inputs(candidate, args.expected_manifest_sha256) == manifest,
                      sourcesUnchanged=all(sha(ROOT/key) == value for key, value in pins.items()))
        if not all(report[key] for key in ('labStopped', 'serversStopped', 'candidateUnchanged', 'sourcesUnchanged')):
            report['result'] = 'FAIL'
        (output/'result.json').write_text(json.dumps(report, ensure_ascii=False, indent=2)+'\n', 'utf-8')
    print(json.dumps({key: value for key, value in report.items() if key not in ('sourcePins', 'measured')}, ensure_ascii=False))
    return 0 if report['result'] == 'PASS' else 1


if __name__ == '__main__':
    raise SystemExit(main())
