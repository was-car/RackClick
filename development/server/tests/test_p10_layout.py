"""Verify the language/theme/viewport matrix in Edge against a supplied candidate and a fresh PostgreSQL cluster."""
import argparse
import hashlib
import json
from pathlib import Path

from pg_support import Lab, literal, protect_directory, toolchain
from test_inventory_movement_gui import fixture
from test_p08_personal_settings import prepare_runtime
from windows_job import run_isolated

ROOT = Path(__file__).resolve().parents[3]
LONG_NAME = 'ÜbertragungsverteilerNordflügelReserverackEtageVier · Península / 東京 · Cafe\u0301 🧰'


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--candidate', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    candidate, output = args.candidate.resolve(strict=True), args.output.resolve()
    if not output.is_relative_to(ROOT / '.local'):
        parser.error('Choose an unused directory under .local')
    output.mkdir(parents=True, exist_ok=False)
    protect_directory(output)
    dll = candidate / 'server/RackClick.Server.dll'
    with Lab('p10-layout') as lab:
        db = lab.create_database('layout')
        ids, password = fixture(lab, db, dll)
        lab.sql(db, f"UPDATE customer SET name='Ährenwerk Mitte' WHERE id='{ids['customer']}';"
                    f"UPDATE customer SET name='Álamo Investigación' WHERE id='{ids['other']}';"
                    "INSERT INTO customer(id,systemhaus_id,name) SELECT gen_random_uuid(),id,'Zürich Technik' FROM systemhaus;")
        prepare_runtime(lab, db)
        # Compare actual card ordering to the database's declared sort; avoid imposing a test host's ICU.
        ids['expectedOrder'] = json.loads(lab.sql(db,
            "SELECT json_agg(json_build_object('id',id,'name',name) ORDER BY name,id) FROM customer"))
        ids['rackName'] = LONG_NAME
        server = lab.start_server(db, dll=dll, frontend=candidate/'frontend')
        env = lab.environment()
        env.update(RACKCLICK_TEST_ORIGIN=server.origin, RACKCLICK_TEST_USERNAME='move-admin',
                   RACKCLICK_TEST_PASSWORD=password, RACKCLICK_TEST_OUTPUT=str(output), RACKCLICK_FIXTURE=json.dumps(ids))
        with (output / 'edge.private.log').open('wb') as log:
            run = run_isolated([str(toolchain()['node']), 'tests/browser-p10-layout.mjs'],
                               cwd=ROOT/'development/frontend', env=env, stdout=log, stderr=log, timeout=220)
        if run.returncode:
            raise RuntimeError('Edge assertions failed. See the private browser-failure.json.')
        assert lab.sql(db, f"SELECT name={literal(LONG_NAME)} FROM inventory_rack WHERE id='{ids['rackA']}'") == 't'
        assert lab.sql(db, "SELECT count(*) FROM audit_event WHERE action='inventory.rack.update'") == '1'
        result = json.loads((output/'layout.json').read_bytes())
        assert len(result['matrix']) == 12
        result.update(postgresql=lab.sql('postgres','SHOW server_version'),
                      schema=int(lab.sql(db,'SELECT max(version) FROM schema_migration')),
                      databaseCollation=lab.sql(db,'SELECT datcollate FROM pg_database WHERE datname=current_database()'),
                      savedRack=LONG_NAME, exactDatabaseName=True, rackRenameCommits=1,
                      customerOrderInDatabase=[item['name'] for item in ids['expectedOrder']],
                      serverSha256=hashlib.sha256(dll.read_bytes()).hexdigest(),
                      frontendSha256=hashlib.sha256((candidate/'frontend/app.js').read_bytes()).hexdigest(),
                      cssSha256=hashlib.sha256((candidate/'frontend/app.css').read_bytes()).hexdigest())
    result.update(result='PASS', clusterStopped=not lab.running)
    (output/'result.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n', encoding='utf-8')
    print('PASS: 12 language/theme/viewport combinations and literal PostgreSQL rack name')


if __name__ == '__main__':
    main()
