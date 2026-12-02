"""Read-only sensitivity checks of the route oracle; no imports from product/tests.

Consumes synthetic author receipts. It does not execute PostgreSQL, a browser or
the application, and cannot establish runtime product correctness by itself.
"""
import argparse
import ast
import copy
import hashlib
import json
from pathlib import Path


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--checkout', type=Path, required=True)
    parser.add_argument('--receipts', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--expected-files', type=int, choices=[77, 78], default=77)
    args = parser.parse_args()
    root = args.checkout.resolve(strict=True)
    receipts = args.receipts.resolve(strict=True)
    output = args.output.resolve()
    own = Path(__file__).resolve().parent
    output.relative_to(own)
    assert not output.exists(), 'Preserve every previous reviewer output'
    test = root/'development/server/tests/test_i06_room_routes_gui.py'
    tree = ast.parse(test.read_text('utf-8-sig'))
    function = next(x for x in tree.body if isinstance(x, ast.FunctionDef) and x.name == 'endpoint_checks')
    namespace = {}
    exec(compile(ast.Module(body=[function], type_ignores=[]), str(test), 'exec'), namespace)
    check = namespace['endpoint_checks']
    project = json.loads((receipts/'expected-project.json').read_text('utf-8'))
    views = json.loads((receipts/'views-current.json').read_text('utf-8'))
    result = json.loads((receipts/'result.json').read_text('utf-8'))
    # Identify the literal fixture, independently of the expected paths in views.
    dose = next(d for d in project['devices'] if d['name'] == 'Objeto dose literal <img> Ω')
    end = next(d for d in project['devices'] if d['name'] == 'Objeto end literal <img> Ω')
    rack = next(d for d in project['devices'] if d['name'] == 'Equipo móvil Ä')
    room_b = next(r for r in project['rooms'] if r['id'] == dose['roomId'])
    building_b = next(b for b in project['buildings'] if b['id'] == room_b['buildingId'])
    site_b = next(s for s in project['sites'] if s['id'] == building_b['siteId'])
    rack_a = next(r for r in project['racks'] if r['id'] == rack['rackId'])
    dose_ports = sorted([p for p in project['ports'] if p['deviceId'] == dose['id']], key=lambda p: p['gn'])
    end_port = next(p for p in project['ports'] if p['deviceId'] == end['id'])
    rack_port = next(p for p in project['ports'] if p['deviceId'] == rack['id'] and p['gn'] == 1)
    cable = next(c for c in project['connections'] if dose_ports[0]['id'] in [c['fromPortId'], c['toPortId']])
    room_cable = next(c for c in project['connections'] if dose_ports[1]['id'] in [c['fromPortId'], c['toPortId']])
    ids = dict(dose=dose['id'], end=end['id'], gdose=dose_ports[0]['groupId'], gend=end_port['groupId'],
               pdose=dose_ports[0]['id'], pdose2=dose_ports[1]['id'], pdose3=dose_ports[2]['id'],
               pend=end_port['id'], pa=rack_port['id'], roomB=room_b['id'], roomA=rack_a['roomId'],
               siteB=site_b['id'], buildingB=building_b['id'], rackA=rack_a['id'],
               cable=cable['id'], roomCable=room_cable['id'])
    checks = []
    check(project, views, ids)
    checks.append(dict(name='unmodified author receipt accepted', result='PASS'))

    def port(view, key):
        return next(p for p in view['ports']['items'] if p['id'] == ids[key])

    mutations = [
        ('stale direct room', lambda p, v: port(v, 'pdose').update(roomId=ids['roomA'])),
        ('wrong device owner', lambda p, v: port(v, 'pdose').update(deviceId=ids['end'])),
        ('wrong port group owner', lambda p, v: port(v, 'pdose').update(groupId=ids['gend'])),
        ('wrong peer UUID', lambda p, v: port(v, 'pdose').update(peerPortIds=[ids['pend']])),
        ('wrong cable UUID', lambda p, v: port(v, 'pdose').update(connectionIds=[ids['roomCable']])),
        ('stale room path UUID', lambda p, v: port(v, 'pdose')['path'][2].update(id=ids['roomA'])),
        ('altered literal path name', lambda p, v: port(v, 'pdose')['path'][0].update(name='Sede equivocada')),
        ('fictitious rack for room port', lambda p, v: port(v, 'pdose').update(rackId=ids['rackA'])),
        ('unexpected free-port occupation', lambda p, v: port(v, 'pdose3').update(connected=True)),
        ('invented crossRack boolean', lambda p, v: v['connections']['items'][0].update(crossRack=False)),
        ('wrong cable endpoint', lambda p, v: v['connections']['items'][0].update(to=copy.deepcopy(port(v, 'pdose3')))),
        ('stale search room', lambda p, v: next(x for x in v['search']['items'] if x['id'] == ids['dose']).update(roomId=ids['roomA'])),
        ('stale project device room', lambda p, v: next(x for x in p['devices'] if x['id'] == ids['dose']).update(roomId=ids['roomA'])),
    ]
    for name, mutate in mutations:
        changed_project, changed_views = copy.deepcopy(project), copy.deepcopy(views)
        mutate(changed_project, changed_views)
        try:
            check(changed_project, changed_views, ids)
        except AssertionError:
            checks.append(dict(name=name, result='PASS', mutationRejected=True))
        else:
            checks.append(dict(name=name, result='FAIL', mutationRejected=False))
    for name, passed in [
        ('author receipt PASS', result['result'] == 'PASS'),
        ('author complete files frozen', result['candidateFileCount'] == args.expected_files and result['inputsUnchanged']),
        ('author stopped processes', result['labStopped'] and result['serversStopped']),
        ('author exact denial SQL 14 tables', result['negativeSql']['tablesCompared'] == 14 and result['negativeSql']['exactRowsUnchanged']),
        ('author negative SQL hashes equal', result['negativeSql']['beforeSha256'] == result['negativeSql']['afterSha256']),
        ('author restart denial statuses', set(result['restartDeniedStatuses'].values()) == {404}),
    ]:
        checks.append(dict(name=name, result='PASS' if passed else 'FAIL'))
    report = dict(result='PASS' if all(c['result'] == 'PASS' for c in checks) else 'FAIL',
                  runtimeProductTestExecuted=False, postgresqlExecuted=False, browserExecuted=False,
                  oracleTestSourceSha256=sha(test), authorResultSha256=sha(receipts/'result.json'),
                  checks=checks, checksRun=len(checks))
    output.write_text(json.dumps(report, ensure_ascii=False, indent=2)+'\n', 'utf-8')
    print(json.dumps(dict(result=report['result'], checksRun=len(checks),
                         mutationNegatives=len(mutations), postgresqlExecuted=False, browserExecuted=False)))
    return 0 if report['result'] == 'PASS' else 1


if __name__ == '__main__':
    raise SystemExit(main())
