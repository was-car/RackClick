"""Delegated A02-86 only: new MatrixLab, frozen candidate, real native Edge input.

Does not invoke the four previous regressions or modify product/manual QA state.
"""
from __future__ import annotations

import argparse
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import platform
import shutil
import subprocess
import sys
import time
import traceback

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / 'development/server/tests'))
sys.path.insert(0, str(ROOT / 'tools/windows'))
import pg_support as pg
from test_a02_admin_gui import candidate_inputs, configure
from test_admin_group_relations_gui import fixture, relational
from test_i03_group_role_matrix import MatrixLab
from windows_job import run_isolated

MANIFEST = 'cb7ba29a212a77fed45b4a8c6a74cd07f446e3f5e9ec15bacf30474796c6f618'
DLL = '7e5fab714915a74a972dfd94bb938706e8f18e074aea07a6da902abc1a0d1b80'
FRONTEND = 'edbf01df528315d56f91a9318d90f60c71e46124f6ea58aa81952fa939c3191f'


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def restricted_runtime(lab, db):
    flags = lab.sql(db, f"SELECT rolsuper,rolcreatedb,rolcreaterole,rolreplication,rolbypassrls FROM pg_roles WHERE rolname={pg.literal(db.runtime)}")
    rights = lab.sql(db, f"SELECT has_schema_privilege({pg.literal(db.runtime)},'public','CREATE'),has_database_privilege({pg.literal(db.runtime)},{pg.literal(db.name)},'CREATE'),EXISTS(SELECT FROM pg_tables WHERE schemaname='public' AND tableowner={pg.literal(db.runtime)})")
    assert flags == 'f|f|f|f|f' and rights == 'f|f|f'
    environment = lab.environment()
    passfile = db.directory / 'runtime.pgpass'
    passfile.write_text(f'127.0.0.1:{lab.port}:{db.name}:{db.runtime}:{db.runtime_password}\n', encoding='utf-8')
    environment['PGPASSFILE'] = str(passfile)
    denied = subprocess.run([str(lab.pg_bin / 'psql.exe'), '-X', '-w', '-v', 'ON_ERROR_STOP=1', '-h', '127.0.0.1', '-p', str(lab.port), '-U', db.runtime, '-d', db.name, '-At'],
        input='BEGIN; CREATE TABLE public.a02_delegated_ddl_forbidden(id integer); ROLLBACK;', env=environment,
        capture_output=True, text=True, encoding='utf-8', timeout=30, creationflags=pg.NO_WINDOW)
    (db.directory / 'runtime-ddl-denied.private.txt').write_text(denied.stderr, encoding='utf-8')
    assert denied.returncode != 0 and 'permission denied for schema public' in denied.stderr
    return {'roleFlags': flags, 'ddlRights': rights, 'actualRuntimeDdlDenied': True, 'runtimePrepared': db.name in lab.runtime_preparations}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('workspace', 'candidate', 'private-output', 'evidence'):
        parser.add_argument('--' + name, type=Path, required=True)
    args = parser.parse_args()
    candidate = args.candidate.resolve(strict=True)
    private = args.private_output.resolve()
    evidence = args.evidence.resolve()
    if private.exists() or not private.is_relative_to((ROOT / '.local').resolve()):
        parser.error('A NEW private output directory under checkout/.local is required')
    expected_evidence = ROOT / 'evidence/s1-20261201/a02-delegado-086/browser'
    if evidence != expected_evidence.resolve() or evidence.exists():
        parser.error('Only the NEW assigned evidence directory is permitted')
    manifest = candidate_inputs(candidate, MANIFEST)
    dll, frontend = candidate / 'server/RackClick.Server.dll', candidate / 'frontend'
    assert manifest['schema'] == 51 and sha(dll) == DLL and sha(frontend / 'app.js') == FRONTEND
    private.mkdir(parents=True)
    pg.protect_directory(private)
    tools = configure(args.workspace.resolve(strict=True), private, dll)
    browser = ROOT / 'development/frontend/tests/browser-a02-delegated-relations.mjs'
    sources = [Path(__file__), browser, ROOT / 'development/frontend/tests/browser-client-changes-support.mjs', ROOT / 'development/toolchain.lock.json',
        *[ROOT / 'development/server/tests' / name for name in ('test_a02_admin_gui.py', 'test_admin_group_relations_gui.py', 'test_i03_faces_gui.py', 'test_i03_group_role_matrix.py', 'test_i07_topology_api.py', 'pg_support.py')], ROOT / 'tools/windows/windows_job.py']
    pins = {path.relative_to(ROOT).as_posix(): sha(path) for path in sources}
    (private / 'research.txt').write_text('A02-86 delegated route; reuse of test_a02_admin_gui configure/candidate_inputs, original relational fixture, MatrixLab and native Edge/CDP support. No library, install, dependency or version change.\nOfficial references consulted 01.12.2026: https://html.spec.whatwg.org/multipage/form-elements.html#the-select-element ; https://chromedevtools.github.io/devtools-protocol/tot/Input/#method-dispatchMouseEvent . Existing Vercel guidelines research is reused for labels/focus.\nDecision: trusted CDP pointer events after visibility/hit-test; native select keyboard actions; inspect actual target UUID and focus, never infer grants from AD-style inheritance. Login setup retains the original harness DOM setters and is identified separately.\n', encoding='utf-8')
    (private / 'source-pins.json').write_text(json.dumps(pins, indent=2) + '\n', encoding='utf-8')
    record = {'result': 'FAIL', 'scope': 'A02-86', 'executedBy': 'Codex delegated by Wascar', 'startedUtc': datetime.now(timezone.utc).isoformat(), 'platform': platform.platform(),
        'candidate': '51-A01-01', 'schema': 51, 'candidateManifestSha256': MANIFEST, 'candidateFiles': len(manifest['files']), 'dllSha256': DLL, 'frontendSha256': FRONTEND,
        'entrySha256': sha(Path(__file__)), 'sourcePins': pins, 'manualWascarAcceptance': False, 'previousRegressionsRepeated': False, 'productChanged': False, 'buildExecuted': False, 'vmAccessed': False, 'dAccessed': False, 'manualQaAccessed': False, 'mfaProviderEnabled': False}
    started = time.monotonic()
    lab = MatrixLab('a02-delegated-086')
    try:
        with lab:
            db = lab.create_database('a02-delegated-086')
            data, secret = fixture(lab, db, dll)
            lab.grant_runtime(db)
            assert lab.sql(db, 'SELECT count(*),max(version) FROM schema_migration') == '51|51'
            record['restrictedRuntime'] = restricted_runtime(lab, db)
            server = lab.start_server(db, dll=dll, frontend=frontend)
            before = relational(lab, db)
            private_browser = private / 'browser'
            environment = lab.environment()
            environment.update(RACKCLICK_TEST_ORIGIN=server.origin, RACKCLICK_TEST_USERNAME='relations-admin', RACKCLICK_TEST_PASSWORD=secret,
                RACKCLICK_TEST_OUTPUT=str(private_browser), RACKCLICK_FIXTURE=json.dumps(data, ensure_ascii=True))
            with (private / 'browser.private.log').open('wb') as log:
                done = run_isolated([str(tools['node']), str(browser)], env=environment, cwd=ROOT / 'development/frontend', stdout=log, stderr=log, timeout=240)
            record['browserExitCode'] = done.returncode
            assert done.returncode == 0, 'Delegated route failed; diagnostics are private'
            route = json.loads((private_browser / 'delegated-route.json').read_text('utf-8'))
            observed = json.loads((private_browser / 'browser.json').read_text('utf-8'))
            assert route['result'] == observed['result'] == 'PASS' and route['linkCount'] == 4
            assert route['manualWascarAcceptance'] is False
            assert before == relational(lab, db), 'Read-only route changed durable group tables'
            assert all(link['trustedPointerClick'] and link['focusedGroupSelector'] for link in route['links'])
            record.update(result='PASS', postgresql=lab.sql('postgres', 'SHOW server_version'), browser=observed['browser'], checkCount=len(observed['checks']),
                nativePointerCount=route['pointerCount'], nativeLinkCount=route['linkCount'], nativeSelectionCount=route['selectionCount'], readOnlyEightGroupTablesUnchanged=True,
                administrativeWrites=len([row for row in route['writes'] if row['path'].startswith('/api/v1/admin/')]), jsExceptions=observed['jsExceptions'])
            server.close()
    except Exception as error:
        record['failureType'] = type(error).__name__
        (private / 'failure.private.txt').write_text(traceback.format_exc(), encoding='utf-8')
    finally:
        lab.close()
        record.update(labStopped=not lab.running, serversStopped=all(server.process.poll() is not None for server in lab.servers), seconds=round(time.monotonic() - started, 3),
            sourcesUnchanged=all(sha(ROOT / name) == value for name, value in pins.items()), candidateUnchanged=candidate_inputs(candidate, MANIFEST) == manifest)
        if not all(record[key] for key in ('labStopped', 'serversStopped', 'sourcesUnchanged', 'candidateUnchanged')):
            record['result'] = 'FAIL'
        (private / 'result.json').write_text(json.dumps(record, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    if record['result'] == 'PASS':
        evidence.mkdir(parents=True)
        # Success-only, explicit public allowlist: raw logs/failures/credentials stay private.
        for name in ('browser.json', 'delegated-route.json', '01-user-memberships.png', '02-effective-sources.png', '03-user-group-u1-grants.png', '04-customer-group-two-sources.png', '05-user-group-u2.png', '06-customer-group-no-inheritance.png'):
            shutil.copyfile(private / 'browser' / name, evidence / name)
        (evidence / 'result.json').write_text(json.dumps(record, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(json.dumps({key: value for key, value in record.items() if key != 'sourcePins'}, ensure_ascii=False))
    return 0 if record['result'] == 'PASS' else 1


if __name__ == '__main__':
    raise SystemExit(main())
