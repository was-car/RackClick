"""Verify both classic CSV downloads on synthetic inventory and a frozen build."""
import argparse
import hashlib
import json
import subprocess
import uuid
from pathlib import Path
from pg_support import Lab, NO_WINDOW, protect_directory, toolchain
from test_inventory_reports_gui import fixture

ROOT=Path(__file__).resolve().parents[3]


def main():
    parser=argparse.ArgumentParser()
    for argument in ('dll','frontend','output'):
        parser.add_argument('--'+argument, required=True,type=Path)
    args=parser.parse_args()
    dll=args.dll.resolve(strict=True)
    frontend=args.frontend.resolve(strict=True)
    out=args.output.resolve()
    if not out.is_relative_to(ROOT/'.local'):
        raise ValueError('Private output must be under .local')
    out.mkdir(parents=True,exist_ok=False)
    protect_directory(out)
    lab=Lab('classic-connections')
    result=dict(result='FAIL',serverSha256=hashlib.sha256(dll.read_bytes()).hexdigest(),
                frontendSha256=hashlib.sha256((frontend/'app.js').read_bytes()).hexdigest())
    try:
        with lab:
            db=lab.create_database('classic-connections')
            ids,password=fixture(lab,db,dll)
            house=lab.sql(db,'SELECT id FROM systemhaus')
            customer=ids['customer']
            ids.update(local=str(uuid.uuid4()),roomEdge=str(uuid.uuid4()),third=str(uuid.uuid4()))
            # The existing room-only and cross-rack cables remain in the fixture.
            lab.sql(db,f"""BEGIN;
              UPDATE inventory_rack SET name='Rack A' WHERE id='{ids['rackA']}';
              UPDATE inventory_rack SET name='Rack B' WHERE id='{ids['rackB']}';
              INSERT INTO inventory_connection(id,systemhaus_id,customer_id,note,patch,created_at)
              VALUES('{ids['local']}','{house}','{customer}','=1+1','planned','2026-03-01T04:05:06.789Z'),
                    ('{ids['roomEdge']}','{house}','{customer}','Room to A','done','2026-03-01T06:00:00Z');
              INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order)
              SELECT '{ids['third']}',systemhaus_id,customer_id,device_id,group_id,type,2,1 FROM inventory_port WHERE id='{ids['dosePort']}';
              INSERT INTO inventory_connection_endpoint
              SELECT '{house}'::uuid,'{customer}'::uuid,'{ids['local']}'::uuid,gn-3,id FROM inventory_port WHERE group_id='{ids['ga']}' AND gn IN (3,4);
              INSERT INTO inventory_connection_endpoint VALUES('{house}','{customer}','{ids['roomEdge']}',0,'{ids['third']}'),
                        ('{house}','{customer}','{ids['roomEdge']}',1,'{ids['pa2']}');
              COMMIT;""")
            lab.grant_runtime(db)
            server=lab.start_server(db,dll=dll,frontend=frontend)
            env=lab.environment()
            env.update(RACKCLICK_TEST_ORIGIN=server.origin,RACKCLICK_TEST_USERNAME='move-admin',RACKCLICK_TEST_PASSWORD=password,
                       RACKCLICK_TEST_OUTPUT=str(out),RACKCLICK_FIXTURE=json.dumps(ids))
            with (out/'edge.private.log').open('wb') as log:
                run=subprocess.run([str(toolchain()['node']),'tests/browser-classic-connections-csv.mjs'],cwd=ROOT/'development/frontend',
                                   env=env,stdout=log,stderr=subprocess.STDOUT,timeout=240,creationflags=NO_WINDOW)
            if run.returncode:
                raise RuntimeError('Edge failed; see private browser-failure.json')
            browser=json.loads((out/'browser.json').read_text('utf-8'))
            result.update(result='PASS',browser=browser['browser'],pgVersion=lab.sql('postgres','SHOW server_version'),
                          checks=browser['checks'],jsExceptions=browser['jsExceptions'])
    finally:
        result.update(clusterStopped=not lab.running,hostsStopped=all(s.process.poll() is not None for s in lab.servers))
        (out/'result.json').write_text(json.dumps(result,indent=2)+'\n','utf-8')


if __name__=='__main__':
    main()
