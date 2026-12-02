"""Independent pure guard checks; no startup, credential read or external writes."""
import ast
import copy
import hashlib
import json
import re
from pathlib import Path
from datetime import datetime, timezone

ROOT = Path(r'C:\RackClick_SVR')
R = ROOT / '.local/github-installable-20261112/worktree'
OUT = ROOT / 'evidence/s1-20261130/i04-064-065/review'
path = R / 'tools/windows/Qa-I04.py'
tree = ast.parse(path.read_text(encoding='utf-8-sig'))
names = {'sha', 'safe_directory', 'validate_config', 'verify_candidate'}
functions = [node for node in tree.body if isinstance(node, ast.FunctionDef) and node.name in names]
constants = {}
for node in tree.body:
    if isinstance(node, ast.Assign) and len(node.targets) == 1 and isinstance(node.targets[0], ast.Name):
        if node.targets[0].id in {'SCOPE', 'PROFILE', 'MANIFEST_SHA', 'DLL_SHA', 'FRONT_SHA'}:
            constants[node.targets[0].id] = ast.literal_eval(node.value)
ns = dict(Path=Path, ROOT=ROOT, hashlib=hashlib, json=json, re=re, **constants)
exec(compile(ast.Module(body=functions, type_ignores=[]), str(path), 'exec'), ns)
checks = []


def check(name, passed):
    checks.append(dict(name=name, passed=bool(passed)))


def rejects(function, *args):
    try:
        function(*args)
    except RuntimeError:
        return True
    return False


directory = ROOT / '.local/labs' / ('manual-qa-i04-' + 'e' * 32)
check('Accept exact isolated I04 directory syntax', ns['safe_directory'](directory) == directory.resolve())
for label, other in [
    ('previous QA', ROOT / '.local/labs/manual-qa-wascar'),
    ('nested path', directory / 'data'),
    ('foreign lab', ROOT / '.local/labs' / ('manual-qa-other-' + 'e' * 32)),
    ('different parent', ROOT / '.local' / directory.name),
]:
    check('Reject ' + label + ' before credential reads', rejects(ns['safe_directory'], other))
suffix = 'e' * 32
cfg = dict(i04Scope=ns['SCOPE'], profile=ns['PROFILE'], host='127.0.0.1', directory=str(directory),
    webPort=25000, pgPort=25001, database='rc_db_' + suffix,
    dllSha256=ns['DLL_SHA'], bundleSha256=ns['FRONT_SHA'], manifestSha256=ns['MANIFEST_SHA'],
    artifactDirectory=str(directory / 'versions/candidate49'),
    connection=f'Host=127.0.0.1;Port=25001;Database=rc_db_{suffix};Username=rc_runtime_{suffix};Password=synthetic-placeholder')
check('Accept synthetic scoped runtime configuration', ns['validate_config'](directory, cfg) is None)
variants = [
    ('wrong scope', {'i04Scope': 'foreign'}),
    ('old profile', {'profile': 'manual'}),
    ('non-loopback host', {'host': '0.0.0.0'}),
    ('boolean port', {'webPort': True}),
    ('out-of-range port', {'pgPort': 70000}),
    ('foreign database', {'database': 'production'}),
    ('changed entry pin', {'dllSha256': '0' * 64}),
    ('foreign artifact directory', {'artifactDirectory': str(ROOT / '.local/other')}),
    ('owner instead of runtime', {'connection': cfg['connection'].replace('rc_runtime_', 'rc_owner_')}),
    ('remote connection host', {'connection': cfg['connection'].replace('Host=127.0.0.1', 'Host=192.0.2.1')}),
    ('connection database mismatch', {'connection': cfg['connection'].replace('Database=rc_db_', 'Database=rc_other_')}),
]
for label, changes in variants:
    value = copy.deepcopy(cfg)
    value.update(changes)
    check('Reject ' + label, rejects(ns['validate_config'], directory, value))
candidate = R / '.local/i04-6465-20261130/candidate49'
check('Verify all 77 real frozen candidate files with entry guard', len(ns['verify_candidate'](candidate)) == 77)
report = dict(utc=datetime.now(timezone.utc).isoformat(), pass_=all(row['passed'] for row in checks),
    checks=checks, sourceSha256=hashlib.sha256(path.read_bytes()).hexdigest(),
    execution='Only pure guard functions extracted through AST and synthetic in-memory configs; real candidate read-only hashing.',
    notExecuted=['launcher', 'GUI', 'PostgreSQL', 'subprocess', 'installation'],
    credentialsRead=False, externalFilesWritten=False)
(OUT / 'GUARDAS-ENTRADA-QA.json').write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(json.dumps({'pass': report['pass_'], 'checks': len(checks), 'failures': [row for row in checks if not row['passed']]}))
raise SystemExit(0 if report['pass_'] else 1)
