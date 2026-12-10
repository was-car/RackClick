"""Verify the rack controls and literal device name in a disposable Edge/PostgreSQL lab."""
import argparse
import json
import subprocess
from pathlib import Path

from pg_support import Lab, NO_WINDOW, literal, protect_directory, toolchain
from test_inventory_movement_gui import fixture
from test_p08_personal_settings import prepare_runtime

ROOT = Path(__file__).resolve().parents[3]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--candidate', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    candidate = args.candidate.resolve(strict=True)
    output = args.output.resolve()
    if not output.is_relative_to(ROOT/'.local'):
        parser.error('Choose a new private directory under .local')
    output.mkdir(parents=True, exist_ok=False)
    protect_directory(output)
    dll = candidate / 'server/RackClick.Server.dll'
    with Lab('p10-inventory-labels') as lab:
        db = lab.create_database('labels')
        ids, password = fixture(lab, db, dll)
        ids['literalName'] = 'Switch ¿À? · 東京'
        lab.sql(db, f"UPDATE inventory_device SET name={literal(ids['literalName'])} WHERE id='{ids['a']}'")
        prepare_runtime(lab, db)
        server = lab.start_server(db, dll=dll, frontend=candidate/'frontend')
        env = lab.environment()
        env.update(RACKCLICK_TEST_ORIGIN=server.origin, RACKCLICK_TEST_USERNAME='move-admin',
                   RACKCLICK_TEST_PASSWORD=password, RACKCLICK_TEST_OUTPUT=str(output), RACKCLICK_FIXTURE=json.dumps(ids))
        with (output/'edge.private.log').open('wb') as log:
            subprocess.run([toolchain()['node'], 'tests/browser-p10-inventory-labels.mjs'], check=True,
                           cwd=ROOT/'development/frontend', env=env, stdout=log, stderr=subprocess.STDOUT,
                           creationflags=NO_WINDOW, timeout=100)
        assert lab.sql(db, f"SELECT name FROM inventory_device WHERE id='{ids['a']}'") == ids['literalName']
    print('PASS: ES/DE/EN rack controls and exact PostgreSQL device name')


if __name__ == '__main__':
    main()
