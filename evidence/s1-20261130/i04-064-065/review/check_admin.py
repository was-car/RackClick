"""Post-application read-only ledger/generator/preservation audit."""
import ast
import hashlib
import json
import re
from datetime import datetime, timezone
from fractions import Fraction
from pathlib import Path

ROOT = Path(r'C:\RackClick_SVR')
R = ROOT / '.local/github-installable-20261112/worktree'
W = ROOT / '.local/i04-6465-20261130'
E = ROOT / 'evidence/s1-20261130/i04-064-065'
OUT = E / 'review'
FROZEN = 'e7a85f3f5f95421bed4b4aecd190a2190910634be52f2208d3d8f59b101ae9ee'
checks, files = [], {}


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def load(path):
    files[str(path.relative_to(ROOT))] = sha(path)
    return json.loads(path.read_text(encoding='utf-8-sig'))


def check(name, passed, detail=None):
    checks.append(dict(name=name, passed=bool(passed), detail=detail))


def score(data):
    return sum((Fraction(step['weight_points']) for task in data['tasks']
                for step in task['checkpoints'] if step['status'] == 'done'), Fraction(0))


parsed = ast.parse((ROOT / 'tools/progress_report.py').read_text(encoding='utf-8-sig'))
functions = [node for node in parsed.body if isinstance(node, ast.FunctionDef)
             and node.name in {'scope_fingerprint', 'validate'}]
ns = dict(ROOT=ROOT, hashlib=hashlib, json=json, Fraction=Fraction, re=re)
exec(compile(ast.Module(body=functions, type_ignores=[]), '<pure-ledger-validation>', 'exec'), ns)
for label, tree in [('ROOT', ROOT), ('R', R)]:
    before = load(W / ('ledger-before-' + label + '.json'))
    after = load(tree / 'docs/PLAN-CIERRE-RACKCLICK.json')
    old = next(task for task in before['tasks'] if task['id'] == 'I-04')
    new = next(task for task in after['tasks'] if task['id'] == 'I-04')
    check(label + ': other 52 results unchanged', [task for task in before['tasks'] if task['id'] != 'I-04']
          == [task for task in after['tasks'] if task['id'] != 'I-04'])
    check(label + ': first five I04 checkpoints unchanged', old['checkpoints'][:5] == new['checkpoints'][:5])
    changed = [left['id'] for task_before, task_after in zip(before['tasks'], after['tasks'])
               for left, right in zip(task_before['checkpoints'], task_after['checkpoints'])
               if left['status'] != right['status']]
    check(label + ': only I04.06/07 changed pending to done', changed == ['I-04.06', 'I-04.07']
          and all(left['status'] == 'pending' and right['status'] == 'done'
                  for left, right in zip(old['checkpoints'][5:], new['checkpoints'][5:])), changed)
    check(label + ': frozen promises/criteria/weights unchanged and computed',
          ns['scope_fingerprint'](before) == ns['scope_fingerprint'](after)
          == before['frozen_structure_sha256'] == after['frozen_structure_sha256'] == FROZEN)
    check(label + ': installed integration/manual acceptance not promoted',
          old['milestones']['integracion_candidata_actual'] == new['milestones']['integracion_candidata_actual'] == 'unknown'
          and old['milestones']['aceptacion_objetivo'] == new['milestones']['aceptacion_objetivo'] == 'pending')
    validated = ns['validate'](after, tree)
    done = sum(step['status'] == 'done' for task in after['tasks'] for step in task['checkpoints'])
    pending = sum(step['status'] != 'done' for task in after['tasks'] for step in task['checkpoints'])
    check(label + ': evidence references validate; 467/12, 88done/192pending, 15results',
          validated['total'] == score(after) == Fraction(467, 12) and done == 88 and pending == 192
          and validated['completed_tasks'] == 15 and validated['steps'] == 280 and validated['tasks'] == 53,
          dict(points=str(score(after)), done=done, pending=pending, results=validated['completed_tasks']))
    check(label + ': exact fixed delta 5/7', score(before) == Fraction(3209, 84)
          and score(after) - score(before) == Fraction(5, 7))
generators = load(E / 'GENERADORES.json')
expected = {(tree, script) for tree in ['ROOT', 'R'] for script in [
    'tools/progress_report.py', 'tools/build_master_roadmap.py', 'tools/build_remaining_work_plan.py',
    'tools/windows/qa_guide.py', 'tools/build_i04_qa_guide.py']}
check('Ten distinct write/check receipt pairs, exit0 and actual generator bytes', generators['result'] == 'PASS'
      and len(generators['checks']) == 10 and {(row['tree'], row['script']) for row in generators['checks']} == expected
      and all(row['writeExitCode'] == row['checkExitCode'] == 0
              and sha((ROOT if row['tree'] == 'ROOT' else R) / row['script']) == row['scriptSha256']
              for row in generators['checks']))
check('Generator accounting consistent without global percentage/personal result writes',
      generators['remainingClosure'] == '467/12' and generators['closedCheckpoints'] == 88
      and generators['pending'] == 192 and generators['globalProductPercentage'] is None
      and generators['personalResultsWritten'] is False)
baseline = load(W / 'baseline.private.json')
preserved = load(E / 'PRESERVACION.json')
allowed = {'CHANGELOG.md', 'docs/CIERRE-METRICA.json', 'docs/CONTINUIDAD-CODEX.md',
           'docs/HOJA-DE-RUTA-MAESTRA.md', 'docs/MAPA-ENTREGA.json', 'docs/PLAN-CIERRE-RACKCLICK.json',
           'docs/PLAN-CIERRE-RACKCLICK.md', 'docs/PLAN-PENDIENTES-NUMERADO.json', 'docs/PLAN-PENDIENTES-NUMERADO.md',
           'docs/PROGRESO-GLOBAL.md', 'docs/QA-CASOS-WASCAR.json', 'docs/REGISTRO-MAESTRO-CONFIG.json',
           'docs/REGISTRO-REQUISITOS-MAESTRO.json', 'GUIA-QA-WASCAR.html', 'VER-PENDIENTES-RACKCLICK.html'}
for label, tree in [('ROOT', ROOT), ('R', R)]:
    changed = [path for path, digest in baseline['trees'][label]['files'].items()
               if not (tree / path).is_file() or sha(tree / path) != digest]
    claim = preserved['trees'][label]
    check(label + ': independently rehashed previous files; no unexpected changes',
          set(changed) == set(claim['previousFilesChangedOnlyAllowed']) == allowed
          and len(baseline['trees'][label]['files']) == claim['oldFilesVerified'],
          dict(checked=len(baseline['trees'][label]['files']), changes=changed))
    check(label + ': previous builds exact', all(sha(tree / path) == digest
          for path, digest in baseline['trees'][label]['buildPins'].items())
          and claim['buildPins'] == baseline['trees'][label]['buildPins'])
check('Preservation receipt PASS; original RC9 hashes match independently', preserved['result'] == 'PASS'
      and not preserved['dAccessed'] and not preserved['vmAccessed'] and not preserved['priorQaPointerChanged']
      and not preserved['productSqlDependenciesAndOldHarnessesChanged']
      and all(sha(ROOT / path) == digest for path, digest in baseline['reference'].items()))
report = dict(utc=datetime.now(timezone.utc).isoformat(), passed=all(row['passed'] for row in checks),
    checks=checks, inputs=files, writesOnlyReview=True, ledgerEditedByReviewer=False,
    generatorReceiptsReviewedNotRerun=True, pgGuiBuildInstallationExecuted=False,
    privateCredentialsRead=False, conclusion='Both applied ledgers verified; administrative pending section in original opinion superseded.')
(OUT / 'ADENDA-APLICACION.json').write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(json.dumps({'pass': report['passed'], 'checks': len(checks), 'failures': [row for row in checks if not row['passed']]}))
raise SystemExit(0 if report['passed'] else 1)
