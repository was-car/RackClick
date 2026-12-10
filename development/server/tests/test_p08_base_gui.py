"""Exercise BASE in the browser, then reopen PostgreSQL data with the same candidate."""
import argparse
import hashlib
import json
import subprocess
from pathlib import Path

from pg_support import Client, Lab, NO_WINDOW, protect_directory, toolchain
from test_inventory_catalog_gui import fixture
from test_p05_global_restore_gui import COMPENSATION_TABLES

ROOT = Path(__file__).resolve().parents[3]


def run(candidate, output):
    dll = candidate / 'server/RackClick.Server.dll'
    frontend = candidate / 'frontend'
    if not output.is_relative_to(ROOT / '.local'):
        raise ValueError('Use a new private laboratory directory')
    output.mkdir(parents=True, exist_ok=False)
    protect_directory(output)
    lab = Lab('p08-base')
    with lab:
        db = lab.create_database('base')
        ids, password = fixture(lab, db, dll)
        lab.grant_runtime(db)
        lab.sql(db, f'REVOKE CREATE,TEMPORARY ON DATABASE {db.name} FROM PUBLIC,{db.runtime}; '
                    f'GRANT USAGE,SELECT ON ALL SEQUENCES IN SCHEMA public TO {db.runtime}; '
                    f'GRANT EXECUTE ON FUNCTION rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) TO {db.runtime};')
        for table in COMPENSATION_TABLES:
            lab.sql(db, f'REVOKE ALL ON TABLE {table} FROM {db.runtime}; GRANT SELECT,INSERT ON TABLE {table} TO {db.runtime}')
        service = lab.start_server(db, dll=dll, frontend=frontend)
        env = lab.environment()
        env.update(RACKCLICK_TEST_ORIGIN=service.origin, RACKCLICK_TEST_USERNAME='move-admin',
                   RACKCLICK_TEST_PASSWORD=password, RACKCLICK_TEST_OUTPUT=str(output), RACKCLICK_FIXTURE=json.dumps(ids))
        with (output/'edge.private.log').open('wb') as log:
            subprocess.run([str(toolchain()['node']), 'tests/browser-p08-base.mjs'], cwd=ROOT/'development/frontend',
                           env=env, stdout=log, stderr=subprocess.STDOUT, timeout=220, check=True, creationflags=NO_WINDOW)
        service.close()
        client = Client(lab.start_server(db,dll=dll,frontend=frontend))
        assert client.login('move-reader',password).status == 200
        response = client.request('GET', '/api/v1/customers/'+ids['customer']+'/project')
        assert response.status == 200
        names = sorted(d['name'] for d in response.json()['devices'] if d['name'].startswith('P08 '))
        assert names == ['P08 AP sala','P08 PDU','P08 PDU 2','P08 UPS']
        commits=int(lab.sql(db,"SELECT count(*) FROM audit_event WHERE action='inventory.device.createFromCatalog'"))
        assert commits==4
        pg = lab.sql('postgres','SHOW server_version')
        schema=int(lab.sql(db,'SELECT max(version) FROM schema_migration'))
    browser=json.loads((output/'browser.json').read_bytes())
    return dict(result=browser['result'],checks=browser['checks'],browser=browser['browser'],pgVersion=pg,schema=schema,
                server=hashlib.sha256(dll.read_bytes()).hexdigest(),frontend=hashlib.sha256((frontend/'app.js').read_bytes()).hexdigest(),
                auditedCatalogCreations=commits,readAfterServerRestart=names,clusterStopped=not lab.running)


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--candidate',type=Path,required=True)
    parser.add_argument('--output',type=Path,required=True)
    args=parser.parse_args()
    result=run(args.candidate.resolve(strict=True),args.output.resolve())
    (args.output/'result.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n','utf-8')
