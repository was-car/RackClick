"""Read-only I04 audit; writes reports only to this review directory.

No product imports, subprocesses, browser, network, database or build actions.
Only selected pure comparator functions are loaded through their AST.
"""
import ast
import copy
import hashlib
import json
import re
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(r'C:\RackClick_SVR')
R = ROOT / '.local/github-installable-20261112/worktree'
OUT = ROOT / 'evidence/s1-20261130/i04-064-065/review'
FROZEN = 'e7a85f3f5f95421bed4b4aecd190a2190910634be52f2208d3d8f59b101ae9ee'
REPORT = {'utc': datetime.now(timezone.utc).isoformat(), 'checks': [],
          'execution': 'Own read-only integrity/contract controls and pure in-memory comparator sensitivity.',
          'notExecuted': ['PostgreSQL', 'GUI/Edge', 'build', 'Windows reboot', 'installer', 'QA Wascar'],
          'filesConsulted': {}}


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def read(path):
    REPORT['filesConsulted'][str(path.relative_to(ROOT))] = sha(path)
    return path.read_text(encoding='utf-8-sig')


def check(name, passed, detail):
    REPORT['checks'].append({'name': name, 'pass': bool(passed), 'detail': detail})


def pure(path, names, namespace):
    source = ast.parse(read(path), filename=str(path))
    functions = [node for node in source.body if isinstance(node, ast.FunctionDef) and node.name in names]
    assert {node.name for node in functions} == set(names)
    exec(compile(ast.Module(body=functions, type_ignores=[]), str(path), 'exec'), namespace)
    return namespace


def rejects(function, *args):
    try:
        function(*args)
    except AssertionError:
        return True
    return False


baseline = json.loads((ROOT / '.local/i04-6465-20261130/baseline.private.json').read_text(encoding='utf-8-sig'))
ledger = json.loads(read(ROOT / 'docs/PLAN-CIERRE-RACKCLICK.json'))
ns = pure(ROOT / 'tools/progress_report.py', ['scope_fingerprint'], {'hashlib': hashlib, 'json': json})
fingerprint = ns['scope_fingerprint'](ledger)
check('Frozen v4 scope, weights, criteria and closure', fingerprint == FROZEN == ledger['frozen_structure_sha256'], fingerprint)
i04 = next(task for task in ledger['tasks'] if task['id'] == 'I-04')
check('Full I04 criteria and explicit final independent review', set(i04['criteria']) == {
    'S-08', 'S-09', 'S-10', 'S-11', 'S-12', 'S-24', 'S-25', 'S-27', 'S-28', 'S-29'}
    and i04['checkpoints'][-1]['closure_review_required'], {'closure': i04['closure'],
    'steps': [{key: row.get(key) for key in ['id', 'text', 'status', 'weight_points']} for row in i04['checkpoints']]})
for label, tree in [('ROOT', ROOT), ('R', R)]:
    protected = {p: h for p, h in baseline['trees'][label]['files'].items()
                 if p.startswith(('development/', 'database/', 'tools/'))}
    bad = [p for p, h in protected.items() if not (tree / p).is_file() or sha(tree / p) != h]
    check(label + ' original code/tests/tools unchanged', not bad, {'checked': len(protected), 'mismatches': bad})
    badpins = [p for p, h in baseline['trees'][label]['buildPins'].items()
               if not (tree / p).is_file() or sha(tree / p) != h]
    check(label + ' existing build pins unchanged', not badpins, {'checked': 3, 'mismatches': badpins})
badrefs = [p for p, h in baseline['reference'].items() if not (ROOT / p).is_file() or sha(ROOT / p) != h]
check('RC9 adopted reference unchanged', not badrefs, {'checked': len(baseline['reference']), 'mismatches': badrefs})
original = json.loads(read(ROOT / 'evidence/s1-20261130/i03-05-gui/CANDIDATA-LAB49.json'))
manifest = json.loads(read(ROOT / 'evidence/s1-20261130/i04-064-065/CANDIDATA-LAB49.json'))
check('I03 and I04 published full candidate manifest identical', original == manifest, {'files': len(manifest['files'])})
for label, candidate in [('original', Path(baseline['candidate49']['directory'])), ('I04 copy', R / '.local/i04-6465-20261130/candidate49')]:
    bad = [row['path'] for row in manifest['files']
           if not (candidate / row['path']).is_file() or sha(candidate / row['path']) != row['sha256']]
    check('All 77 candidate files exact: ' + label, len(manifest['files']) == 77 and not bad,
          {'checked': len(manifest['files']), 'mismatches': bad})
catalog = json.loads(read(ROOT / 'evidence/s1-20261025/c2-catalogue-codex/CATALOGO.json'))
commands = set()
for family in catalog['families']:
    commands.update(re.findall(r'`([a-z]+\.[A-Za-z]+)`', family['commandAndPermission'].split('·')[0]))
dispatch = read(R / 'development/server/src/RackClick.Server/InventoryStore.cs')
apply_text = dispatch[dispatch.index('private static Task<Change> Apply'):dispatch.index('private static async Task<Change> Hierarchy')]
current = set(re.findall(r'"([a-z]+\.[A-Za-z]+)"', apply_text))
check('19 historical families / 23 unique commands remain dispatched', len(catalog['families']) == 19 and len(commands) == 23 and commands <= current,
      {'historicalCommands': sorted(commands), 'missing': sorted(commands - current),
       'laterHardwareCommands': sorted(current & {'rack.createHardware', 'device.createHardware'}),
       'limit': 'Historical family list is not the whole later GUI49; hardware/ports/connections/compensation retain their owners.'})
antecedents = set(i04['evidence']) | {p for row in i04['checkpoints'][:5] for p in row['evidence']}
bad = [p for p in antecedents if not (ROOT / p).is_file()]
changed = [p for p in antecedents if p in baseline['trees']['ROOT']['files']
           and (ROOT / p).is_file() and sha(ROOT / p) != baseline['trees']['ROOT']['files'][p]]
check('Original I04.01-05 antecedents exist and retain bytes', not bad and not changed,
      {'checked': len(antecedents), 'missing': bad, 'changed': changed})

tests = R / 'development/server/tests'
ns = pure(tests / 'test_rack_variants_gui.py', ['canonical'], {'json': json})
ns = pure(tests / 'test_order_variants_gui.py', ['assert_order_sql'], ns)
ns = pure(tests / 'test_delete_impact_variants_gui.py', ['deleted_inventory'], ns)
tables = ['inventory_site', 'inventory_building', 'inventory_room', 'inventory_rack',
          'inventory_device', 'inventory_port_group', 'inventory_port', 'inventory_connection',
          'inventory_connection_endpoint']
before = {key: [] for key in tables}
before.update(inventory_rack=[{'id': 'r1'}, {'id': 'r2'}], inventory_device=[
    {'id': 'a', 'rack_id': 'r1', 'sort_order': 0, 'hardware_profile_key': None, 'properties': {'sentinel': 'a'}},
    {'id': 'b', 'rack_id': 'r1', 'sort_order': 1, 'hardware_profile_key': None, 'properties': {'sentinel': 'b'}},
    {'id': 'c', 'rack_id': 'r2', 'sort_order': 0, 'hardware_profile_key': None, 'properties': {'sentinel': 'c'}}],
    inventory_port_group=[{'id': 'ga', 'device_id': 'a'}, {'id': 'gb', 'device_id': 'b'}, {'id': 'gc', 'device_id': 'c'}],
    inventory_port=[{'id': 'pa', 'device_id': 'a'}, {'id': 'pb', 'device_id': 'b'}, {'id': 'pc', 'device_id': 'c'}],
    inventory_connection=[{'id': 'incident', 'properties': {'sentinel': 'incident'}}, {'id': 'protected', 'properties': {'sentinel': 'protected'}}],
    inventory_connection_endpoint=[{'connection_id': 'incident', 'port_id': 'pb'}, {'connection_id': 'incident', 'port_id': 'pa'},
        {'connection_id': 'protected', 'port_id': 'pa'}, {'connection_id': 'protected', 'port_id': 'pc'}])
saved = copy.deepcopy(before)
deleted, incident = ns['deleted_inventory'](before, ['b'])
check('Own deletion derivation: exact incident cable / protected neighbour retained', incident == {'incident'}
      and [row['id'] for row in deleted['inventory_device']] == ['a', 'c']
      and deleted['inventory_connection'] == [before['inventory_connection'][1]]
      and deleted['inventory_connection_endpoint'] == before['inventory_connection_endpoint'][2:]
      and deleted['inventory_port'] == [before['inventory_port'][0], before['inventory_port'][2]]
      and before == saved, 'Pure original-row derivation; no PG executed.')
ids = {'a': 'a', 'b': 'b', 'c': 'c', 'rackB': 'r2'}
after = copy.deepcopy(before)
for row in after['inventory_device']:
    row['sort_order'] = 1 if row['id'] in ['a', 'c'] else 0
    if row['id'] == 'b': row['rack_id'] = 'r2'
check('Own order comparator accepts only specified rack/order changes', ns['assert_order_sql'](before, after, ids), 'Nine-table synthetic fixture.')
for label, mutate in [
    ('neighbour metadata', lambda value: value['inventory_device'][2]['properties'].update(sentinel='wrong')),
    ('hardware column', lambda value: value['inventory_device'][1].update(hardware_profile_key='wrong')),
    ('protected cable', lambda value: value['inventory_connection'][1]['properties'].update(sentinel='wrong')),
    ('endpoint identity', lambda value: value['inventory_connection_endpoint'][3].update(port_id='wrong')),
    ('foreign UUID', lambda value: value['inventory_device'][0].update(id='wrong')),
]:
    changed = copy.deepcopy(after)
    mutate(changed)
    check('Own order comparator rejects ' + label, rejects(ns['assert_order_sql'], before, changed, ids), 'Injected in memory; no product mutation.')
REPORT['pass'] = all(row['pass'] for row in REPORT['checks'])
target = OUT / 'CONTROL-INDEPENDIENTE.json'
target.write_text(json.dumps(REPORT, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(json.dumps({'pass': REPORT['pass'], 'checks': len(REPORT['checks']),
    'failures': [row for row in REPORT['checks'] if not row['pass']],
    'report': str(target)}, ensure_ascii=False))
raise SystemExit(0 if REPORT['pass'] else 1)
