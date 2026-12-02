"""Independent, read-only I05 checks; writes only this review directory.

No PostgreSQL, browser, build, installed QA or account access. Comparators are
extracted from their real sources with AST, avoiding harness import side effects.
"""
import ast
import copy
import hashlib
import json
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
R = ROOT / '.local/github-installable-20261112/worktree'
OUT = Path(__file__).resolve().parent
checks = []


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def check(label, condition, **detail):
    assert condition, label
    checks.append(dict(label=label, result='PASS', **detail))


def extract(path, name):
    tree = ast.parse(path.read_text('utf-8-sig'))
    node = next(n for n in tree.body if isinstance(n, ast.FunctionDef) and n.name == name)
    namespace = {'json': json}
    exec(compile(ast.Module(body=[node], type_ignores=[]), str(path), 'exec'), namespace)
    return namespace[name]


baseline = json.loads((ROOT / '.local/i05-6671-20261201/baseline.private.json').read_text('utf-8-sig'))
original = ROOT / '.local/i03-5963-20261130/candidate49'
candidate = R / '.local/i05-6671-20261201/candidate49'
reference = ROOT / 'evidence/s1-20261130/i04-064-065/CANDIDATA-LAB49.json'
manifest = json.loads((original / 'CANDIDATE.json').read_text('utf-8-sig'))
check('Frozen I04 manifest is byte-exact', sha(reference) == sha(original / 'CANDIDATE.json'))
check('Baseline manifest identity preserved', sha(original / 'CANDIDATE.json') == baseline['candidate49']['manifestSha256'])
for label, directory in [('original49', original), ('copy49', candidate)]:
    current = json.loads((directory / 'CANDIDATE.json').read_text('utf-8-sig'))
    check(label + ' manifest equality', current == manifest)
    files = {f['path']: f['sha256'] for f in current['files']}
    check(label + ' exactly 77 unique manifest files', len(files) == len(current['files']) == 77)
    check(label + ' all file hashes exact', all(sha(directory / path) == digest for path, digest in files.items()), fileCount=len(files))
    actual = {p.relative_to(directory).as_posix() for p in directory.rglob('*') if p.is_file()}
    check(label + ' closed inventory', actual == set(files) | {'CANDIDATE.json'})
    check(label + ' explicit server/frontend/schema pins', current['schema'] == 49
          and sha(directory / 'server/RackClick.Server.dll') == baseline['candidate49']['serverSha256']
          and sha(directory / 'frontend/app.js') == baseline['candidate49']['frontendSha256'])

for label, directory in [('ROOT', ROOT), ('R', R)]:
    files = {p: d for p, d in baseline['trees'][label]['files'].items()
             if p.startswith('development/') and '/tests/' not in p and '/evidence/' not in p}
    mismatches = [p for p, digest in files.items() if not (directory / p).is_file() or sha(directory / p) != digest]
    check(label + ' development product unchanged from private baseline', not mismatches, filesCompared=len(files), mismatches=mismatches)

ledger = json.loads((ROOT / '.local/i05-6671-20261201/ledger-before-ROOT.json').read_text('utf-8-sig'))
task = next(t for t in ledger['tasks'] if t['id'] == 'I-05')
check('Six fixed I05 credits pending at baseline', [c['id'] for c in task['checkpoints']] == [f'I-05.0{n}' for n in range(1, 7)]
      and all(c['status'] == 'pending' and c['weight_points'] == '5/12' for c in task['checkpoints']))

source = R / 'development/server/tests/test_inventory_movement_gui.py'
compare = extract(source, 'project_by_id')
sample = {'revision': 7}
for key in ['sites', 'buildings', 'rooms', 'racks', 'devices', 'portGroups', 'ports', 'connections']:
    sample[key] = [dict(id='b', sortOrder=2), dict(id='a', sortOrder=1)]
sample['connections'][0].update(fromPortId='p1', toPortId='p2', note='<img> Ω\n東京', color='#12ab34', patch='tested', properties={'sentinel': 'value'})
sample['ports'][0].update(status='reserved', face='rear', groupId='g1', gn=1)
saved = copy.deepcopy(sample)
reordered = copy.deepcopy(sample)
for key in ['sites', 'buildings', 'rooms', 'racks', 'devices', 'portGroups', 'ports', 'connections']:
    reordered[key].reverse()
check('Real project comparator ignores only transport collection ordering', compare(sample) == compare(reordered))
check('Real project comparator leaves inputs intact', sample == saved)
for collection, field, value in [
    ('connections', 'id', 'new-id'), ('connections', 'fromPortId', 'p3'),
    ('connections', 'toPortId', 'p4'), ('connections', 'note', '<img> translated'),
    ('connections', 'color', '#ffffff'), ('connections', 'patch', 'none'),
    ('connections', 'properties', {'sentinel': 'lost'}), ('ports', 'status', 'free'),
    ('ports', 'face', 'front'), ('ports', 'groupId', 'g2'), ('ports', 'gn', 99),
    ('devices', 'sortOrder', 0),
]:
    changed = copy.deepcopy(sample)
    changed[collection][0][field] = value
    check('Real project comparator detects ' + collection + '.' + field, compare(sample) != compare(changed))
changed = copy.deepcopy(sample)
changed['revision'] += 1
check('Real project comparator detects revision mutation', compare(sample) != compare(changed))

literal = R / 'development/server/tests/test_i05_cable_literal_gui.py'
canon = extract(literal, 'canon')
rows = {'inventory_connection': [dict(id='b', note='<img> Ω\n東京', color='#12ab34'), dict(id='a', note='a', color=None)]}
check('Real SQL comparator permits row transport order only', canon(rows) == canon({'inventory_connection': list(reversed(rows['inventory_connection']))}))
for field, value in [('id', 'other'), ('note', 'translated'), ('color', '#ffffff')]:
    changed = copy.deepcopy(rows)
    changed['inventory_connection'][0][field] = value
    check('Real SQL comparator detects ' + field, canon(rows) != canon(changed))

pins = {str(p.relative_to(R)).replace('\\', '/'): sha(p) for p in [source, literal,
        R / 'development/server/tests/test_i05_connections_gui.py',
        R / 'development/frontend/tests/browser-i05-connections.mjs',
        R / 'development/frontend/tests/browser-i05-cable-literal.mjs']}
result = dict(result='PASS', utc=datetime.now(timezone.utc).isoformat(), checks=len(checks),
              executedBy='independent reviewer i05_review_20261201',
              postgresExecuted=False, browserExecuted=False, buildExecuted=False,
              installedQaAccessed=False, vmAccessed=False, checksDetail=checks, sourcePins=pins)
(OUT / 'CONTROLES-PROPIOS.json').write_text(json.dumps(result, indent=2, ensure_ascii=False) + '\n', 'utf-8')
print(json.dumps({k: v for k, v in result.items() if k not in ['checksDetail', 'sourcePins']}, ensure_ascii=False))
