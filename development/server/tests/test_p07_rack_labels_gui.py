"""Isolated Windows/PostgreSQL test of rack label selection, receipts and the 64-rack limit."""
import argparse
import hashlib
import json
from pathlib import Path

from pg_support import Lab, toolchain
from test_inventory_spreadsheet_reports_gui import fixture
from test_p05_global_restore_gui import COMPENSATION_TABLES
from windows_job import run_isolated

ROOT = Path(__file__).resolve().parents[3]


def run(candidate, output):
    assert output.resolve().is_relative_to((ROOT / '.local').resolve())
    output.mkdir(parents=True, exist_ok=False)
    dll = candidate / 'server/RackClick.Server.dll'
    frontend = candidate / 'frontend'
    with Lab('p07-label-selection') as lab:
        db = lab.create_database('labels')
        ids, password = fixture(lab, db, dll)
        lab.grant_runtime(db)
        lab.sql(db, f'REVOKE CREATE,TEMPORARY ON DATABASE {db.name} FROM PUBLIC,{db.runtime}; '
                f'GRANT USAGE,SELECT ON ALL SEQUENCES IN SCHEMA public TO {db.runtime}; '
                f'GRANT EXECUTE ON FUNCTION rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) TO {db.runtime}')
        for table in COMPENSATION_TABLES:
            lab.sql(db, f'REVOKE ALL ON TABLE {table} FROM {db.runtime}; GRANT SELECT,INSERT ON TABLE {table} TO {db.runtime}')
        srv = lab.start_server(db,dll=dll,frontend=frontend)
        for count in (2,65):
            current=int(lab.sql(db,f"SELECT count(*) FROM inventory_rack WHERE customer_id='{ids['customer']}'"))
            if count>current:
                lab.sql(db,f"""INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,size_u)
                    SELECT gen_random_uuid(),c.systemhaus_id,c.id,'Rack de laboratorio '||i,24
                    FROM customer c CROSS JOIN generate_series(1,{count-current}) i WHERE c.id='{ids['customer']}'""")
            ids['labelRackCount']=count
            result=output/str(count)
            result.mkdir()
            env=lab.environment()
            env.update(RACKCLICK_TEST_ORIGIN=srv.origin,RACKCLICK_TEST_USERNAME='move-admin',RACKCLICK_TEST_PASSWORD=password,
                       RACKCLICK_TEST_OUTPUT=str(result),RACKCLICK_FIXTURE=json.dumps(ids))
            with (result/'browser.log').open('wb') as log:
                ret=run_isolated([str(toolchain()['node']),str(ROOT/'development/frontend/tests/browser-rack-label-selection.mjs')],
                                 env=env,cwd=ROOT/'development/frontend',stdout=log,stderr=log,timeout=180)
            if ret.returncode:
                raise RuntimeError(f'Edge scenario for {count} racks failed; inspect {result}')
        pg=lab.sql('postgres','SHOW server_version')
    return {'postgresql':pg,'appSha256':hashlib.sha256((frontend/'app.js').read_bytes()).hexdigest(),
            'serverSha256':hashlib.sha256(dll.read_bytes()).hexdigest(),'clusterStopped':not lab.running,
            'hostsStopped':all(s.process.poll() is not None for s in lab.servers)}


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--candidate',type=Path,required=True)
    parser.add_argument('--output',type=Path,required=True)
    args=parser.parse_args()
    result=run(args.candidate.resolve(strict=True),args.output.resolve())
    (args.output/'report.json').write_text(json.dumps(result,indent=2)+'\n','utf-8')
