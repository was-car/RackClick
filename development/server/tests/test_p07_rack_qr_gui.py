"""Exercise a final GUI candidate against fresh synthetic credentials and rack data."""
import argparse,json,subprocess,uuid
from pathlib import Path
from pg_support import Lab,NO_WINDOW,protect_directory,toolchain
from test_hardware_mounting_gui import fixture
from test_p05_global_restore_gui import COMPENSATION_TABLES

ROOT=Path(__file__).resolve().parents[3]


def run(candidate,output):
    assert output.resolve().is_relative_to((ROOT/'.local').resolve())
    output.mkdir(parents=True,exist_ok=False)
    protect_directory(output)
    with Lab('p07-qr') as lab:
        db=lab.create_database()
        dll=candidate/'server/RackClick.Server.dll'
        ids,password=fixture(lab,db,dll)
        lab.sql(db,f"""INSERT INTO app_user(id,systemhaus_id,username,password_hash)
                    SELECT '{uuid.uuid4()}',systemhaus_id,'hardware-qr-outsider',password_hash FROM app_user WHERE username='hardware-admin'""")
        lab.grant_runtime(db)
        lab.sql(db,f'REVOKE CREATE,TEMPORARY ON DATABASE {db.name} FROM PUBLIC,{db.runtime}; '
                   f'GRANT USAGE,SELECT ON ALL SEQUENCES IN SCHEMA public TO {db.runtime}; '
                   f'GRANT EXECUTE ON FUNCTION rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) TO {db.runtime}')
        for table in COMPENSATION_TABLES:
            lab.sql(db,f'REVOKE ALL ON TABLE {table} FROM {db.runtime}; GRANT SELECT,INSERT ON TABLE {table} TO {db.runtime}')
        server=lab.start_server(db,dll=dll,frontend=candidate/'frontend')
        env=lab.environment()
        env.update(RACKCLICK_TEST_ORIGIN=server.origin,RACKCLICK_TEST_USERNAME='hardware-admin',RACKCLICK_TEST_PASSWORD=password,
                   RACKCLICK_TEST_OUTPUT=str(output),RACKCLICK_FIXTURE=json.dumps(ids))
        with (output/'edge.private.log').open('wb') as log:
            run_result=subprocess.run([str(toolchain()['node']),'tests/browser-rack-inventory-qr.mjs'],cwd=ROOT/'development/frontend',
                                      env=env,stdout=log,stderr=subprocess.STDOUT,timeout=240,creationflags=NO_WINDOW)
    return run_result.returncode


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--candidate',type=Path,required=True)
    parser.add_argument('--output',type=Path,required=True)
    args=parser.parse_args()
    raise SystemExit(run(args.candidate.resolve(strict=True),args.output.resolve()))
