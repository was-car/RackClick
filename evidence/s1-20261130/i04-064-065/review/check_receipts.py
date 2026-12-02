"""Independent read-only correspondence checks on published I04 receipts/QA."""
import ast
import hashlib
import html
import json
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(r'C:\RackClick_SVR')
R = ROOT / '.local/github-installable-20261112/worktree'
BASE = ROOT / 'evidence/s1-20261130/i04-064-065'
OUT = BASE / 'review'
checks, files = [], {}


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def read(path):
    files[str(path.relative_to(ROOT))] = sha(path)
    return path.read_text(encoding='utf-8-sig')


def data(path):
    return json.loads(read(path))


def check(name, passed, detail=None):
    checks.append(dict(name=name, passed=bool(passed), detail=detail))


manifest = data(BASE / 'CANDIDATA-LAB49.json')
summary = data(BASE / 'ESCENARIOS.json')
expected = {'hierarchy', 'rack', 'duplicate', 'order', 'delete-impact', 'delete-permission', 'delete-batch', 'customers', 'room-move'}
check('Nine distinct required focuses / summary PASS', summary['result'] == 'PASS' and summary['scenarioCount'] == 9
      and {row['scenario'] for row in summary['scenarios']} == expected)
for row in summary['scenarios']:
    receipt = data(BASE / row['receipt'])
    browser = data(BASE / row['browser'])
    restart = any(receipt.get(key) is True for key in ['processRestartPersistence', 'aspNetRestartPersistence',
        'serverRestartPersistence', 'persistenceAfterServerRestart'])
    check(row['scenario'] + ': receipt and browser correspondence', receipt['result'] == browser['result'] == row['result'] == 'PASS'
          and receipt['browserExitCode'] == 0 and not browser['jsExceptions'] and len(browser['checks']) > 0
          and receipt['postgresql'] == '17.11' and restart and receipt['labStopped'] and receipt['serversStopped'])
    for path, digest in receipt.get('originalHarnessSources', {}).items():
        check(row['scenario'] + ': original source ' + path, sha(R / path) == digest)
    invocation_path = BASE / 'scenarios' / (row['scenario'] + '-invocation.json')
    if invocation_path.is_file():
        invocation = data(invocation_path)
        check(row['scenario'] + ': same schema49 pair and invocation', invocation['candidateServer'] == manifest['serverSha256']
              and invocation['candidateFrontend'] == manifest['frontendSha256'] and invocation['schema'] == 49
              and invocation['result'] == 'PASS' and invocation['exitCode'] == 0 and invocation['candidateUnchanged'])
        check(row['scenario'] + ': actual wrapper/harness bytes',
              invocation['wrapperSha256'] == sha(R / 'development/server/tests/test_i04_final_candidate_gui.py')
              and invocation['harnessSha256'] == sha(R / 'development/server/tests' / (invocation['sourceHarness'] + '.py')))
    else:
        check(row['scenario'] + ': standalone current candidate pins', row['scenario'] == 'customers'
              and receipt['serverSha256'] == manifest['serverSha256'] and receipt['frontendSha256'] == manifest['frontendSha256']
              and receipt['candidateUnchanged'])
sources = data(BASE / 'FUENTES-EJECUTADAS.json')
check('Executed source manifest matches source worktree', all(sha(R / row['path']) == row['sha256'] for row in sources['files']),
      {'files': len(sources['files'])})
before = data(OUT / 'QA-ANTES.json')
for label, tree in [('ROOT', ROOT), ('R', R)]:
    qa = data(tree / 'docs/QA-CASOS-WASCAR.json')
    after = {row['id']: row for row in qa['cases']}
    digest = lambda value: hashlib.sha256(json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(',', ':')).encode()).hexdigest()
    changed = [key for key, value in before['cases'].items() if key in after and digest(after[key]) != value['sha256']]
    check(label + ': 185 original QA cases exact; four scripts and one planned addition only',
          len(after) == len(qa['cases']) == 190 and set(changed) == {'QA-118', 'QA-121', 'QA-122', 'QA-123'}
          and set(after) - set(before['cases']) == {'QA-190'} and set(before['cases']) <= set(after)
          and all(after[key].get('feature') == value['feature'] for key, value in before['cases'].items())
          and after['QA-190']['feature'] == 'planned', {'changed': changed})
    guide = data(tree / 'docs/QA-I04-LOCAL.json')
    source = ast.parse(read(tree / 'tools/build_i04_qa_guide.py'))
    functions = [node for node in source.body if isinstance(node, ast.FunctionDef) and node.name == 'render']
    ns = {'html': html}
    exec(compile(ast.Module(body=functions, type_ignores=[]), '<guide-render-only>', 'exec'), ns)
    check(label + ': eight-case guide exactly generated and available in isolated verified laboratory',
          ns['render'](guide) == read(tree / 'GUIA-QA-I04.html') and len(guide['cases']) == 8
          and guide['availability'] == 'prepared_reopenable_verified')
    check(label + ': launcher/manual/result links exist', all((tree / name).is_file() for name in
          ['ABRIR-QA-I04.cmd', 'DETENER-QA-I04.cmd', 'tools/windows/Qa-I04.py',
           'docs/PASOS-064-065-CIERRE-VARIANTES-INVENTARIO.md']))
entry = BASE / 'qa-entry'
pins = data(entry / 'source-pins.json')
check('QA entry source pins exact in ROOT and R', all(sha(tree / row['path']) == row['sha256']
      for row in pins['files'] for tree in [ROOT, R]))
life = data(entry / 'lifecycle.json')
check('QA real lifecycle retained data and stopped own processes', life['result'] == 'PASS' and not life['finalRunning']
      and life['dataDirectoryPreserved'] and life['sameScopeAndPort'] and life['sqlBeforeAndAfterIdentical']
      and not any(life['ownPortsListening'].values()) and life['ownPostgresqlStatusExitCode'] == 3)
sql_write, sql_resume = data(entry / 'write-sql.json'), data(entry / 'resume-sql.json')
check('QA published SQL snapshots/identities/77 pins correspond after restart', sql_write['sqlSha256'] == sql_resume['sqlSha256']
      and sql_write['rowCounts'] == sql_resume['rowCounts'] and sql_resume['unchangedSinceWrite']
      and sql_write['customers'] == sql_resume['customers'] and sql_write['accounts'] == sql_resume['accounts']
      and sql_resume['pins']['files'] == 77 and sql_resume['pins']['dll'] == manifest['serverSha256']
      and sql_resume['pins']['frontend'] == manifest['frontendSha256'])
for phase in ['write', 'resume']:
    browser = data(entry / (phase + '-browser.json'))
    roles = {row['account']: row for row in browser['roles']}
    check('QA ' + phase + ': four real distinct role logins/controls and current scope', len(roles) == 4
          and roles['move-admin']['editButton'] and roles['move-admin']['deleteButton']
          and roles['move-second']['editButton'] and not roles['move-second']['deleteButton']
          and not roles['move-reader']['editButton'] and not roles['move-reader']['deleteButton']
          and roles['move-technician']['deleteButton'] and not roles['move-technician']['editButton']
          and not roles['move-reader']['otherCustomerVisible'] and not roles['move-technician']['otherCustomerVisible']
          and browser['forbiddenStatuses'] == [403, 403, 403])
runtime = data(entry / 'runtime.json')
check('QA restricted runtime and schema49 readiness', runtime['result'] == 'PASS' and runtime['schema'] == 49
      and runtime['runtimeFlags'] == [False] * 5 and not runtime['runtimeCreate']
      and runtime['runtimeOwnedTables'] == 0 and runtime['runtimeActualDdlDenied'])
report = dict(utc=datetime.now(timezone.utc).isoformat(), passed=all(row['passed'] for row in checks),
    checks=checks, files=files, ownExecution='Read-only correspondence and pure render; functional evidence reviewed from author, not rerun.',
    limit='Visible native open uses mocks; actual four-role Edge access and entry start/stop/start are separate receipts. No manual Wascar acceptance.')
(OUT / 'CORRESPONDENCIA-FINAL.json').write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(json.dumps({'pass': report['passed'], 'checks': len(checks), 'failures': [row for row in checks if not row['passed']]}))
raise SystemExit(0 if report['passed'] else 1)
