"""Compensation49 GUI against a fresh owned PostgreSQL17 database and Edge.
Uses explicit immutable artifacts; never accesses installed services or a VM.
"""
import argparse, hashlib, json, os, sys, time, uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / 'development/server/tests'))
sys.path.insert(0, str(ROOT / 'tools/windows'))
import pg_support as pg
from windows_job import run_isolated


def tree(path):
    return {p.relative_to(path).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in path.rglob('*') if p.is_file()}


def extend_fixture(lab, db, ids):
    """Synthetic counterpart of the frozen forward fixture, not fake receipts."""
    for name in ('site','emptySite','building','emptyBuilding','room','otherRoom','emptyRoom',
                 'powerGroup','power1','power2','privateTemplate','sharedTemplate','pa3','pa4','pb3','pb4'):
        ids[name] = str(uuid.uuid4())
    house, actor = lab.sql(db, "SELECT id FROM systemhaus; SELECT id FROM app_user WHERE username='move-admin'").splitlines()
    definition = dict(kind='rackEquipment', sizeU=1, poeBudget=None, icon='[]', color='#112233', visualFamily='switch',
                      portGroups=[dict(key='g1', type='rj45', name='Synthetic ports', prefix='LAN ', sortOrder=0,
                                       ports=[dict(gn=n, sortOrder=n-1, type='rj45', label=f'P{n}', poe=False, color=None, face='front', powerRole='unspecified') for n in (1,2)])])
    raw = json.dumps(definition, separators=(',', ':'))
    ids['templateHash'] = hashlib.sha256(raw.encode('utf-8')).hexdigest()
    q = [f"INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES('{ids[key]}','{house}','{ids['customer']}','Synthetic {key}');" for key in ('site','emptySite')]
    q += [f"INSERT INTO inventory_building(id,systemhaus_id,customer_id,site_id,name) VALUES('{ids[key]}','{house}','{ids['customer']}','{ids['site']}','Synthetic {key}');" for key in ('building','emptyBuilding')]
    q += [f"INSERT INTO inventory_room(id,systemhaus_id,customer_id,building_id,name) VALUES('{ids[key]}','{house}','{ids['customer']}','{ids['building']}','Synthetic {key}');" for key in ('room','otherRoom','emptyRoom')]
    for rack, room in (('rackA','room'),('rackB','otherRoom')):
        q.append(f"UPDATE inventory_rack SET room_id='{ids[room]}',size_u=42 WHERE id='{ids[rack]}';")
    q.append(f"INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,sort_order) VALUES('{ids['powerGroup']}','{house}','{ids['customer']}','{ids['a']}','power','Power',1);")
    for index, key in enumerate(('power1','power2')):
        q.append(f"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order) VALUES('{ids[key]}','{house}','{ids['customer']}','{ids['a']}','{ids['powerGroup']}','power',{index+1},{index});")
    for device in ('a','b'):
        for number in (3,4):
            q.append(f"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order) VALUES('{ids['p'+device+str(number)]}','{house}','{ids['customer']}','{ids[device]}','{ids['g'+device]}','rj45',{number},{number-1});")
    q.append(f"UPDATE inventory_port SET status='reserved' WHERE id='{ids['pa']}';")
    q.extend([f"INSERT INTO user_device_templates(systemhaus_id,owner_id) VALUES('{house}','{actor}');",
              f"INSERT INTO user_device_template(id,systemhaus_id,owner_id,name,definition_version,definition_sha256,definition_json) VALUES('{ids['privateTemplate']}','{house}','{actor}','Synthetic private',1,'{ids['templateHash']}',{pg.literal(raw)});",
              f"INSERT INTO customer_device_templates(systemhaus_id,customer_id) VALUES('{house}','{ids['customer']}');",
              f"INSERT INTO customer_device_template(id,systemhaus_id,customer_id,published_by_id,published_by_name,name,definition_version,definition_sha256,definition_json) VALUES('{ids['sharedTemplate']}','{house}','{ids['customer']}','{actor}','Synthetic publisher','Synthetic shared',1,'{ids['templateHash']}',{pg.literal(raw)});"])
    lab.sql(db, 'BEGIN;\n'+'\n'.join(q)+'\nCOMMIT;', sensitive=True)


def grant_compensation_runtime(lab, db):
    # Same closed21 evidence-table/sequence/function rights as the approved
    # schema49 administration. Lab.grant_runtime predates49; it grants no
    # function EXECUTE and must not be mistaken for the native owner CLI.
    tables = ('evidence_manifest','evidence_part','group_document','group_row','group_row_part','group_validation',
              'journal_document','journal_event','journal_validation','journal_rows_document','journal_rows_row',
              'journal_rows_part','journal_rows_validation','preview','consent','consent_use',
              'native_preview','native_reserved','native_ack','operation_metadata','operation_source')
    for name in tables:
        table = 'inventory_compensation_' + name
        lab.sql(db, f'REVOKE ALL ON {table} FROM {db.runtime}; GRANT SELECT,INSERT ON {table} TO {db.runtime};')
    lab.sql(db, f'GRANT USAGE,SELECT ON SEQUENCE inventory_compensation_journal_event_event_id_seq TO {db.runtime}; '
                f'GRANT EXECUTE ON FUNCTION rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) TO {db.runtime};')
    assert lab.sql(db, f"SELECT rolsuper OR has_schema_privilege('{db.runtime}','public','CREATE') FROM pg_roles WHERE rolname='{db.runtime}'") == 'f'
    assert lab.sql(db, f"SELECT count(*) FROM pg_class WHERE relnamespace='public'::regnamespace AND relname LIKE 'inventory_compensation_%' AND relkind='r' AND has_table_privilege('{db.runtime}',oid,'UPDATE,DELETE,TRUNCATE')") == '0'


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('dll', 'frontend', 'output'):
        parser.add_argument('--' + name, type=Path, required=True)
    parser.add_argument('--tool-root', type=Path, default=ROOT)
    parser.add_argument('--scenario', choices=('full', 'main', 'variants', 'large', 'preparation'), default='full')
    args = parser.parse_args()
    dll, front = args.dll.resolve(strict=True), args.frontend.resolve(strict=True)
    out = args.output.resolve()
    assert out.is_relative_to(ROOT / '.local'), 'Only a new private output directory'
    out.mkdir(parents=True, exist_ok=False)
    pg.protect_directory(out)
    lock = json.loads((ROOT / 'development/toolchain.lock.json').read_text('utf-8-sig'))
    tools = {x['id']: args.tool_root / '.local' / x['installDirectory'] / x['executable'] for x in lock['components']}
    assert all(tools[key].is_file() for key in ('node', 'dotnet', 'postgresql'))
    pg.toolchain = lambda: tools
    from test_inventory_movement_gui import fixture, durable, project_by_id
    baseline = {'dll': tree(dll.parent), 'frontend': tree(front)}
    report = {'result': 'FAIL', 'dAccessed': False, 'vmAccessed': False, 'freshCluster': True,
              'scenario': args.scenario,
              'fixture': 'synthetic SQL; original commands HTTP; inverse actions GUI',
              'serverSha256': hashlib.sha256(dll.read_bytes()).hexdigest()}
    lab = pg.Lab('compensation49-gui')
    started = time.monotonic()
    try:
        with lab:
            db = lab.create_database('compensation49-gui')
            ids, password = fixture(lab, db, dll)
            extend_fixture(lab, db, ids)
            lab.grant_runtime(db)
            grant_compensation_runtime(lab, db)
            report['runtimeEvidenceSelectInsertOnly'] = True
            assert lab.sql(db, 'SELECT max(version) FROM schema_migration') == '49'
            before = durable(lab, db)
            server = lab.start_server(db, dll=dll, frontend=front)
            env = lab.environment()
            env.update(RACKCLICK_TEST_ORIGIN=server.origin, RACKCLICK_TEST_USERNAME='move-admin',
                       RACKCLICK_TEST_PASSWORD=password, RACKCLICK_TEST_OUTPUT=str(out), RACKCLICK_FIXTURE=json.dumps(ids),
                       RACKCLICK_COMPENSATION_PART=args.scenario)
            browser_script = {'large':'browser-compensation-v2-large.mjs','preparation':'browser-compensation-v2-preparation.mjs'}.get(args.scenario,'browser-compensation-v2.mjs')
            script_path = ROOT / 'development/frontend/tests' / browser_script
            script_before = script_path.read_bytes()
            report['browserScriptSha256'] = hashlib.sha256(script_before).hexdigest()
            report['browserScript'] = browser_script
            with (out / 'browser.private.log').open('wb') as log:
                result = run_isolated([str(tools['node']), str(script_path)],
                                      cwd=ROOT / 'development/frontend', env=env, stdout=log, stderr=log, timeout=900)
            report['browserExitCode'] = result.returncode
            if result.returncode:
                raise RuntimeError('Browser scenario failed; private evidence preserved')
            browser = json.loads((out / 'browser.json').read_text('utf-8'))
            assert browser['result'] == 'PASS' and script_path.read_bytes() == script_before
            assert len(browser['checks']) == {'main': 31, 'variants': 15, 'large': 2, 'full': 46, 'preparation':1}[args.scenario], 'Scenario coverage does not match its selector'
            report['observedScenarioChecks'] = len(browser['checks'])
            expected = json.loads((out / 'expected-project.json').read_text('utf-8'))
            current = durable(lab, db)
            report['initialNativeRows'] = {k: len(v) for k, v in before.items()}
            server.close()
            restarted = lab.start_server(db, dll=dll, frontend=front)
            client = pg.Client(restarted)
            assert client.login('move-admin', password).status == 200
            persisted = client.request('GET', f"/api/v1/customers/{ids['customer']}/project")
            assert persisted.status == 200
            assert project_by_id(persisted.json()) == project_by_id(expected)
            assert durable(lab, db) == current
            report.update(result='PASS', persistenceAfterServerRestart=True, postgresql=lab.sql('postgres', 'SHOW server_version'))
    except Exception as error:
        report.update(errorType=type(error).__name__, error=str(error))
    finally:
        lab.close()
        report.update(ownClusterStopped=not lab.running, serversStopped=all(s.process.poll() is not None for s in lab.servers),
                      seconds=round(time.monotonic() - started, 3), inputsUnchanged=baseline == {'dll': tree(dll.parent), 'frontend': tree(front)})
        (out / 'result.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
    print(json.dumps(report))
    return 0 if report['result'] == 'PASS' and report['inputsUnchanged'] and report['ownClusterStopped'] and report['serversStopped'] else 1


if __name__ == '__main__':
    raise SystemExit(main())
