"""I-05.04 / step69: real Windows Edge/HTTP/PG on immutable source49.

New tests for existing behavior, no artificial red phase or product changes.
Fixture SQL is synthetic; all five inventory edits under test use the GUI.
Raw logs, new passwords and browser evidence stay in the supplied private path.
"""
import argparse
import base64
import csv
import hashlib
import io
import json
import platform
import sys
import time
import traceback
import uuid
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / 'development/server/tests'))
sys.path.insert(0, str(ROOT / 'tools/windows'))
import pg_support as pg
from windows_job import run_isolated
from test_i03_faces_gui import configure
from test_i03_group_role_matrix import MatrixLab
from test_inventory_movement_gui import fixture as seed, durable, project_by_id
from test_inventory_printable_reports_gui import PassiveHtml

SERVER_PIN = '92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d'
FRONTEND_PIN = '5294fd87a263ec700a4901466535070f270b0db943f69997a62985cb128f4c0e'
NOTE = 'Nota literal <img src=x onerror=globalThis.i05Pwned=1> Ω 😀\nSegunda línea 日本語'
LABEL_A = '=SUM(1,2) <img src=x onerror=globalThis.i05Pwned=1> Ω 東京'
LABEL_B = "'literal <svg onload=globalThis.i05Pwned=1> Ä 😀"


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def canon(value):
    return {key: sorted(json.dumps(row, sort_keys=True, ensure_ascii=True) for row in rows)
            for key, rows in value.items()}


def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, ensure_ascii=True).encode()).hexdigest()


def inputs():
    names = [Path(__file__), ROOT / 'development/frontend/tests/browser-i05-cable-literal.mjs',
             ROOT / 'development/frontend/tests/browser-quince-support.mjs',
             *[ROOT / 'development/server/tests' / n for n in ['pg_support.py',
               'test_i03_faces_gui.py', 'test_i03_group_role_matrix.py',
               'test_inventory_movement_gui.py', 'test_inventory_printable_reports_gui.py']],
             ROOT / 'tools/windows/windows_job.py']
    return {p.relative_to(ROOT).as_posix(): sha(p) for p in names}


def fixture(lab, db, dll):
    ids, password = seed(lab, db, dll)
    ids.update({key: str(uuid.uuid4()) for key in ['pa3', 'pb3']})
    house = lab.sql(db, 'SELECT id FROM systemhaus')
    # All uncolored ports exercise cable/personal-palette precedence; pa alone
    # retains its explicit color. Existing generic devices remain generic.
    queries = [f"UPDATE inventory_port SET color=NULL WHERE id<>'{ids['pa']}';"]
    for port, device, group in [('pa3', 'a', 'ga'), ('pb3', 'b', 'gb')]:
        queries.append(f"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,watts,color,face,properties) "
                       f"VALUES('{ids[port]}','{house}','{ids['customer']}','{ids[device]}','{ids[group]}','rj45',3,2,'I05 literal peer','free',false,NULL,NULL,'front','{{\"sentinel\":\"{port}\"}}');")
    lab.sql(db, 'BEGIN;\n' + '\n'.join(queries) + '\nCOMMIT;', sensitive=True)
    ids.update(literalNote=NOTE, literalLabelA=LABEL_A, literalLabelB=LABEL_B)
    return ids, password


def public_rows(lab, db):
    tables = ['customer', 'operation', 'audit_event', *durable(lab, db)]
    return {table: lab.sql(db, f"SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]') FROM {table} t")
            for table in tables}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--workspace', type=Path, required=True)
    parser.add_argument('--candidate', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    workspace, candidate, output = args.workspace.resolve(strict=True), args.candidate.resolve(strict=True), args.output.resolve()
    output.relative_to(ROOT / '.local/i05-6671-20261201')
    manifest = json.loads((candidate / 'CANDIDATE.json').read_text('utf-8-sig'))
    assert manifest['schema'] == 49 and manifest['serverSha256'] == SERVER_PIN and manifest['frontendSha256'] == FRONTEND_PIN
    assert len(manifest['files']) == 77
    assert all(sha(candidate / r['path']) == r['sha256'] for r in manifest['files'])
    output.mkdir(parents=True, exist_ok=False)
    pg.protect_directory(output)
    dll, frontend = candidate / 'server/RackClick.Server.dll', candidate / 'frontend'
    tools = configure(workspace, output, dll)
    started, initial_inputs = time.monotonic(), inputs()
    record = dict(result='FAIL', step=69, criterion='I-05.04', utc=datetime.now(timezone.utc).isoformat(),
                  platform=platform.platform(), candidateServer=SERVER_PIN, candidateFrontend=FRONTEND_PIN,
                  candidateFileCount=77, schema=49, tests=1, buildExecuted=False, productModified=False,
                  dAccessed=False, vmAccessed=False, realQaAccessed=False, fixtureCreatedBy='SQL synthetic; not GUI creation',
                  reportScope=['connections CSV (technical English columns)', 'client HTML en', 'client HTML de', 'client HTML es'],
                  limits=['No PDF/SVG/Excel or all report families/languages.', 'Process restart is ASP.NET only; no Windows reboot.',
                          'No Wascar manual QA, adoption or physical hardware certification.', 'MFA explicitly disabled only in this source lab.'])
    lab = MatrixLab('i05-literal69')
    try:
        with lab:
            db = lab.create_database('literal69')
            ids, password = fixture(lab, db, dll)
            lab.grant_runtime(db)
            assert lab.sql(db, 'SELECT max(version) FROM schema_migration') == '49'
            assert lab.sql(db, f"SELECT rolsuper,rolcreatedb,rolcreaterole,rolreplication,rolbypassrls FROM pg_roles WHERE rolname={pg.literal(db.runtime)}") == 'f|f|f|f|f'
            assert lab.sql(db, f"SELECT has_schema_privilege({pg.literal(db.runtime)},'public','CREATE'),EXISTS(SELECT FROM pg_tables WHERE schemaname='public' AND tableowner={pg.literal(db.runtime)})") == 'f|f'
            before = durable(lab, db)
            server = lab.start_server(db, dll=dll, frontend=frontend)
            fixture_file = output / 'fixture.private.json'
            fixture_file.write_text(json.dumps(ids, ensure_ascii=True), 'utf-8')
            env = lab.environment()
            env.update(RACKCLICK_TEST_ORIGIN=server.origin, RACKCLICK_TEST_USERNAME='move-admin',
                       RACKCLICK_TEST_PASSWORD=password, RACKCLICK_TEST_OUTPUT=str(output), RACKCLICK_FIXTURE_PATH=str(fixture_file))
            with (output / 'browser.private.log').open('wb') as log:
                result = run_isolated([str(tools['node']), str(ROOT / 'development/frontend/tests/browser-i05-cable-literal.mjs')],
                                      env=env, cwd=ROOT / 'development/frontend', stdout=log, stderr=log, timeout=360)
            record['browserExitCode'] = result.returncode
            assert result.returncode == 0, 'Browser failed; private evidence retained'
            expected = json.loads((output / 'expected-project.json').read_text('utf-8'))
            after = durable(lab, db)
            wanted = json.loads(json.dumps(before))
            for row in wanted['inventory_port']:
                if row['id'] == ids['pa']: row['label'] = LABEL_A
                if row['id'] == ids['pb']: row['label'] = LABEL_B
            for row in wanted['inventory_connection']:
                if row['id'] == ids['cable']: row.update(note=NOTE, color='#12ab34', patch='tested')
            for first, second, color in [('pa2', 'pb2', '#10b981'), ('pa3', 'pb3', '#60a5fa')]:
                cable = next(c for c in expected['connections'] if c['fromPortId'] == ids[first])
                assert datetime.fromisoformat(cable['createdAt']).tzinfo is not None
                assert {k:v for k,v in cable.items() if k != 'createdAt'} == dict(id=cable['id'], fromPortId=ids[first], toPortId=ids[second], note='', color=color, patch='none', properties={})
                wanted['inventory_connection'].append(dict(id=cable['id'], systemhaus_id=before['inventory_connection'][0]['systemhaus_id'],
                                                          customer_id=ids['customer'], note='', color=color, patch='none', properties={}, created_at=cable['createdAt']))
                for ordinal, port in enumerate([ids[first], ids[second]]):
                    wanted['inventory_connection_endpoint'].append(dict(systemhaus_id=before['inventory_connection'][0]['systemhaus_id'],
                        customer_id=ids['customer'], connection_id=cable['id'], ordinal=ordinal, port_id=port))
            assert canon(after) == canon(wanted), 'Nine SQL tables exact except two labels, one cable attributes and two declared new pairs'
            record.update(sqlNineTablesExact=True, sqlRowCounts={k: len(v) for k,v in after.items()},
                          sqlBeforeSha256=digest(canon(before)), sqlAfterSha256=digest(canon(after)))
            reports = json.loads((output / 'downloaded-reports.json').read_text('utf-8'))
            assert len(reports) == 4
            receipts = []
            for result in reports:
                report = result['report']
                raw = (output / 'downloads' / report['filename']).read_bytes()
                assert raw == base64.b64decode(report['contentBase64'])
                assert len(raw) == report['byteLength'] and sha(output / 'downloads' / report['filename']) == report['sha256']
                if report['filename'].endswith('.csv'):
                    assert raw.startswith(b'\xef\xbb\xbf')
                    rows = list(csv.reader(io.StringIO(raw.decode('utf-8-sig'), newline='')))
                    assert len(rows) == report['rowCount'] + 1 and report['rowCount'] == 3
                    mapped = [dict(zip(rows[0], row)) for row in rows[1:]]
                    cable = next(r for r in mapped if r['connection_id'] == ids['cable'])
                    assert cable['note'] == NOTE and cable['color'] == '#12ab34'
                    assert cable['from_label'] == "'" + LABEL_A and cable['to_label'] == "'" + LABEL_B
                    assert cable['from_port_id'] == ids['pa'] and cable['to_port_id'] == ids['pb']
                else:
                    parser = PassiveHtml(); parser.feed(raw.decode('utf-8'))
                    assert not parser.active and parser.rows == report['rowCount']
                receipts.append({k: report[k] for k in ['filename', 'sha256', 'byteLength', 'rowCount']} |
                                dict(reportKind=report['reportKind'], language=report.get('language'),
                                     requestId=result['requestId'], operationId=result['operationId'], revision=result['revision']))
            assert lab.sql(db, "SELECT count(*) FROM audit_event WHERE action='reports.csv.generate'") == '1'
            assert lab.sql(db, "SELECT count(*) FROM audit_event WHERE action='reports.printable.generate'") == '3'
            assert lab.sql(db, "SELECT count(*) FROM operation WHERE result_json->>'kind'='report'") == '4'
            admin = pg.Client(server); assert admin.login('move-admin', password).status == 200
            actor = lab.sql(db, "SELECT id FROM app_user WHERE username='move-admin'")
            baseline = public_rows(lab, db)
            rejected = admin.request('POST', f"/api/v1/customers/{ids['customer']}/commands",
                dict(type='connections.update', payload=dict(connectionId=ids['cable'], color='not-a-color', note='Must not commit')),
                {'If-Match': f'"{expected["revision"]}"', 'Idempotency-Key': str(uuid.uuid4()), 'X-RackClick-Actor': actor})
            assert rejected.status == 422 and public_rows(lab, db) == baseline
            record['invalidColorNegative'] = dict(http=rejected.status, error=rejected.json()['error'], inventoryRevisionOperationAuditUnchanged=True)
            server.close()
            restarted = lab.start_server(db, dll=dll, frontend=frontend)
            for username in ['move-admin', 'move-second']:
                reader = pg.Client(restarted); assert reader.login(username, password).status == 200
                response = reader.request('GET', f"/api/v1/customers/{ids['customer']}/project")
                assert response.status == 200 and project_by_id(response.json()) == project_by_id(expected)
            reader = pg.Client(restarted); assert reader.login('move-admin', password).status == 200
            for result in reports:
                family = 'printable/operations' if result['report']['filename'].endswith('.html') else 'operations'
                status = reader.request('GET', f"/api/v1/customers/{ids['customer']}/reports/{family}/{result['requestId']}")
                assert status.status == 200 and status.json()['operation'] == result
            assert canon(durable(lab, db)) == canon(after)
            browser = json.loads((output / 'browser.json').read_text('utf-8'))
            measurements = json.loads((output / 'measurements.json').read_text('utf-8'))
            record.update(result='PASS', postgres=lab.sql('postgres', 'SHOW server_version'), browser=browser['browser'],
                          guiCommands=5, inventoryCommits=5, browserChecks=len(browser['checks']), checks=browser['checks'],
                          reportCount=4, reportReceipts=receipts, measurements=measurements,
                          processRestartPersistence=True, restartReaders=2, committedReportRecoveryAfterRestart=4,
                          candidateUnchanged=True, restrictedRuntime=True)
    except Exception as error:
        (output / 'failure.private.log').write_text(traceback.format_exc(), 'utf-8')
        record.update(failureType=type(error).__name__, failure=str(error))
    finally:
        record.update(seconds=round(time.monotonic()-started, 3), labStopped=not lab.running,
                      serversStopped=all(s.process.poll() is not None for s in lab.servers),
                      candidateUnchanged=all(sha(candidate/r['path']) == r['sha256'] for r in manifest['files']),
                      testInputsUnchanged=inputs() == initial_inputs, inputs=initial_inputs)
        if not record['candidateUnchanged'] or not record['testInputsUnchanged']: record['result'] = 'FAIL_INPUTS_CHANGED'
        (output / 'result.json').write_text(json.dumps(record, indent=2, ensure_ascii=True)+'\n', 'utf-8')
        print(json.dumps({k:v for k,v in record.items() if k != 'inputs'}, ensure_ascii=True))
    return 0 if record['result'] == 'PASS' and record['labStopped'] and record['serversStopped'] else 1


if __name__ == '__main__':
    raise SystemExit(main())
