"""Functional delivery of customer notices to ten independent loopback sessions."""
import argparse
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
from pathlib import Path
import subprocess
from threading import Barrier
import time
import uuid

from pg_support import Client, Lab, NO_WINDOW, literal, protect_directory, toolchain
from test_inventory_movement_gui import fixture
from test_p08_personal_settings import prepare_runtime

ROOT = Path(__file__).resolve().parents[3]


def notice_wave(lab, db, server, ids, password):
    customer = ids['customer']
    resource = ids['rackA']
    route = f'/api/v1/customers/{customer}'
    names = ['move-admin', 'move-second', 'move-reader']
    for i in range(7):
        name = f'p09-reader-{i}'
        user = str(uuid.uuid4())
        lab.sql(db, f"""BEGIN;
            INSERT INTO app_user(id,systemhaus_id,username,password_hash)
              SELECT '{user}',systemhaus_id,'{name}',password_hash FROM app_user WHERE id='{ids["reader"]}';
            INSERT INTO user_group_member SELECT systemhaus_id,'{user}',group_id
              FROM user_group_member WHERE user_id='{ids["reader"]}';
            COMMIT;""", sensitive=True)
        names.append(name)
    clients = [Client(server) for name in names]
    for name, client in zip(names, clients, strict=True):
        assert client.login(name, password).status == 200
        me = client.request('GET', '/api/v1/me')
        assert me.status == 200
        client.actor_id = me.json()['user']['id']
    assert len({c.actor_id for c in clients}) == len({c.cookie for c in clients}) == 10
    revision = clients[0].request('GET', route + '/project').json()['revision']

    def update(index, previous):
        client = clients[index]
        return client.request('POST', route + '/commands', {'type': 'rack.update', 'payload':
                              {'id': resource, 'name': f'P09 rack {index}', 'sizeU': 12}},
                              {'If-Match': f'"{previous}"', 'Idempotency-Key': str(uuid.uuid4()),
                               'X-RackClick-Actor': client.actor_id})

    def poll(index, previous):
        response = clients[index].request('GET', route + f'/changes/details?afterRevision={previous}&limit=50')
        assert response.status == 200
        page = response.json()
        assert not page['refreshRequired'] and not page['hasMore']
        return page

    def together(action):
        ready = Barrier(len(clients), timeout=15)
        def run(index):
            ready.wait()
            return action(index)
        with ThreadPoolExecutor(max_workers=len(clients)) as executor:
            return list(executor.map(run, range(len(clients))))

    concurrent = together(lambda i: update(i, revision) if i < 2 else poll(i, revision))
    assert sorted(result.status for result in concurrent[:2]) == [200, 412]
    winner = next(i for i in range(2) if concurrent[i].status == 200)
    first = concurrent[winner].json()['operationId']
    for page in concurrent[2:]:
        assert [event['id'] for event in page['events']] in ([], [first])
    second = update(1 - winner, revision + 1)
    assert second.status == 200 and update(2, revision + 2).status == 403
    expected = [first, second.json()['operationId']]
    pages = together(lambda i: poll(i, revision))
    for page in pages:
        assert page['nextRevision'] == revision + 2
        assert [event['id'] for event in page['events']] == expected
        assert [event['actor']['id'] for event in page['events']] == [clients[winner].actor_id, clients[1-winner].actor_id]
        assert all(event['resourceId'] == resource and event['action'] == 'inventory.rack.update' for event in page['events'])
    assert all(not page['events'] for page in together(lambda i: poll(i, revision + 2)))
    assert lab.sql(db, "SELECT count(*) FROM audit_event WHERE action='inventory.rack.update'") == '2'
    assert clients[2].request('GET', f'/api/v1/customers/{ids["other"]}/changes/details').status == 404
    return {'distinctUsersAndSessions': 10, 'editors': 2, 'readers': 8, 'concurrentWrites': [200, 412],
            'readerWrite': 403, 'outsideCustomerRead': 404, 'persistedChanges': 2,
            'sessionsWithExactBothEvents': len(pages), 'duplicateEventsOnNextPoll': 0}


def historic_rows(lab, db, ids):
    # Deliberately seeded legacy action names for exercising the reader and its translations.
    customer = ids['customer']
    revision = int(lab.sql(db, f"SELECT revision FROM customer WHERE id='{customer}'"))
    sql = ['BEGIN;']
    for action, resource in [('inventory.connections.importCsv', ids['cable']),
                             ('inventory.client.import.commit', customer), ('inventory.operations.compensate', ids['a'])]:
        before = literal(json.dumps({'customerId': customer, 'revision': revision, 'data': None}))
        revision += 1
        after = literal(json.dumps({'customerId': customer, 'revision': revision, 'data': None}))
        sql.append(f"""INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
                   SELECT gen_random_uuid(),systemhaus_id,'{ids["second"]}',gen_random_uuid(),'{action}','{resource}',
                          {before}::jsonb,{after}::jsonb FROM customer WHERE id='{customer}';""")
    sql.extend([f"UPDATE customer SET revision={revision} WHERE id='{customer}';", 'COMMIT;'])
    lab.sql(db, '\n'.join(sql))


def browser_labels(lab, db, server, ids, password, output):
    env = lab.environment()
    env.update(RACKCLICK_TEST_ORIGIN=server.origin, RACKCLICK_TEST_USERNAME='move-admin', RACKCLICK_TEST_PASSWORD=password,
               RACKCLICK_TEST_OUTPUT=str(output), RACKCLICK_FIXTURE=json.dumps(ids))
    with (output / 'edge.private.log').open('wb') as log:
        process = subprocess.Popen([toolchain()['node'], 'tests/browser-p09-notice-labels.mjs'],
                                   cwd=ROOT / 'development/frontend', env=env, stdout=log,
                                   stderr=subprocess.STDOUT, creationflags=NO_WINDOW)
        try:
            for language in ('es', 'de', 'en'):
                limit = time.monotonic() + 55
                while not (output / ('ready-' + language)).exists():
                    if process.poll() is not None or time.monotonic() >= limit:
                        raise RuntimeError('Browser did not open customer for ' + language)
                    time.sleep(.15)
                historic_rows(lab, db, ids)
            if process.wait(timeout=45) != 0:
                raise RuntimeError('Label assertions failed in Edge')
        finally:
            if process.poll() is None:
                process.terminate()
                process.wait(timeout=10)
    report = json.loads((output / 'browser.json').read_bytes())
    assert report['result'] == 'PASS' and not report['jsExceptions']
    return {'checks': report['checks'], 'browser': report['browser'], 'fixture': 'three historical notices per language'}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('scenario', choices=['sessions', 'labels'])
    parser.add_argument('--candidate', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    output = args.output.resolve()
    if not output.is_relative_to(ROOT / '.local'):
        parser.error('Choose a new private output under .local')
    output.mkdir(parents=True, exist_ok=False)
    protect_directory(output)
    candidate = args.candidate.resolve(strict=True)
    dll = candidate / 'server/RackClick.Server.dll'
    lab = Lab('p09-' + args.scenario)
    with lab:
        db = lab.create_database('notices')
        ids, password = fixture(lab, db, dll)
        prepare_runtime(lab, db)
        server = lab.start_server(db, dll=dll, frontend=candidate/'frontend')
        if args.scenario == 'sessions':
            outcome = notice_wave(lab, db, server, ids, password)
        else:
            outcome = browser_labels(lab, db, server, ids, password, output)
        pg = lab.sql('postgres', 'SHOW server_version')
        schema = int(lab.sql(db, 'SELECT max(version) FROM schema_migration'))
    report = dict(result='PASS', schema=schema, postgresql=pg, clusterStopped=not lab.running, **outcome)
    report['serverSha256'] = hashlib.sha256(dll.read_bytes()).hexdigest()
    report['frontendSha256'] = hashlib.sha256((candidate/'frontend/app.js').read_bytes()).hexdigest()
    (output/'result.json').write_text(json.dumps(report, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
    print(args.scenario, report['result'])


if __name__ == '__main__':
    main()
