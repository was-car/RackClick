"""Independent receipt binding and frozen-ledger proposal validation. No writes outside review/."""
import hashlib
import json
from datetime import datetime, timezone
from fractions import Fraction
from pathlib import Path

OUT = Path(__file__).resolve().parent
ROOT = OUT.parents[3]
R = ROOT / '.local/github-installable-20261112/worktree'
PUBLIC = OUT.parent
PRIVATE = ROOT / '.local/i05-6671-20261201'
checks = []


def read(path): return json.loads(path.read_text('utf-8-sig'))
def sha(path): return hashlib.sha256(path.read_bytes()).hexdigest()
def check(label, assertion, **detail):
    assert assertion, label
    checks.append(dict(label=label, result='PASS', **detail))


sources = read(PUBLIC / 'FUENTES.json')['files']
check('All final source pins exact in ROOT/R', all(sha(ROOT / row['path']) == row['sha256'] == sha(R / row['path']) for row in sources), files=len(sources))
baseline = read(PRIVATE / 'baseline.private.json')
legacy = ['development/server/tests/test_quince_frontend_gui.py',
          'development/frontend/tests/browser-connections-batch57.mjs',
          'development/frontend/tests/browser-connections-edit58.mjs']
check('Legacy harness assertions preserved in ROOT/R against pre-block baseline', all(
    sha(directory / path) == baseline['trees'][name]['files'][path]
    for name, directory in [('ROOT', ROOT), ('R', R)] for path in legacy))
scenarios = read(PUBLIC / 'ESCENARIOS.json')
check('Exactly six distinct final GUI foci, not intermediate attempts', len(scenarios['scenarios']) == scenarios['guiFoci'] == 6
      and {s['scenario'] for s in scenarios['scenarios']} == {'matrix', 'reconnect', 'race', 'batch', 'edit', 'literal69'})
for name in ['matrix', 'reconnect', 'race']:
    record = read(PUBLIC / f'scenarios/{name}-receipt.json')
    check('Final receipt and sources exact ' + name, record['result'] == 'PASS' and record['candidateUnchanged']
          and record['labStopped'] and record['serversStopped'] and record['nineInventoryTablesCompared']
          and record['operationAuditExactlyOnce'] and record['secondAccountRestartPersistence']
          and all(sha(R / p) == d for p, d in record['sourcePins'].items()))
    errors = {r['target']: (r['http'], r['error'], r['allPublicRowsExact']) for r in record['apiNegatives']}
    check('Client boundary and blocked target causes/atomicity exact ' + name,
          errors['foreignPort'] == (404, 'not_found', True) and errors['c3'] == errors['c4'] == (409, 'port_blocked', True))
    if name == 'matrix': check('Current disabled origin negative cause/atomicity exact', errors['disabled_origin'] == (409, 'port_blocked', True))
for name in ['batch', 'edit']:
    record = read(PUBLIC / f'scenarios/{name}-receipt.json')
    invocation = read(PUBLIC / f'scenarios/{name}-invocation.json')
    check('Legacy positive/negative/restart on candidate49 ' + name, record['result'] == invocation['result'] == 'PASS'
          and record['labStopped'] and record['serversStopped'] and record['inputsUnchanged'] and record['aspNetRestartPersistence']
          and record['atomicNegative']['allPublicRowsUnchanged'] and invocation['schema'] == 49
          and invocation['serverSha256'] == '92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d'
          and invocation['frontendSha256'] == '5294fd87a263ec700a4901466535070f270b0db943f69997a62985cb128f4c0e'
          and sha(R / invocation['harness']) == invocation['harnessSha256']
          and sha(R / 'development/server/tests/test_i05_existing_focus.py') == invocation['wrapperSha256'])
race = read(PUBLIC / 'API-CARRERA.json')
check('One actual current API race result source-pinned, not historical reuse', race['successful']
      and race['testsRun'] == 1 and race['errors'] == race['failures'] == 0 and race['labStopped']
      and not race['historicalResultsReused'] and race['suiteSha256'] == sha(R / 'development/server/tests/test_inventory_postgres.py')
      and race['dllSha256'] == '92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d')

before = read(PRIVATE / 'ledger-before-ROOT.json')
after = read(PRIVATE / 'ledger-proposed.json')
check('Both baseline ledgers identical', before == read(PRIVATE / 'ledger-before-R.json'))
old = {t['id']: t for t in before['tasks']}
new = {t['id']: t for t in after['tasks']}
check('Same53 task identities and all other52 tasks exact', len(old) == len(new) == 53 and set(old) == set(new)
      and all(old[k] == new[k] for k in old if k != 'I-05'))
check('Frozen fingerprint and all non-update top-level records unchanged', all(before[k] == after[k] for k in before if k not in {'tasks', 'checkpoint_updates'}))
allowed = {'status', 'current', 'available', 'evidence', 'milestones', 'note', 'checkpoints'}
check('I05 frozen task criteria, weights and all other fields unchanged', all(old['I-05'][k] == new['I-05'][k] for k in old['I-05'] if k not in allowed))
check('Installed integration and manual acceptance remain unknown/pending',
      new['I-05']['milestones']['integracion_candidata_actual'] == old['I-05']['milestones']['integracion_candidata_actual'] == 'unknown'
      and new['I-05']['milestones']['aceptacion_objetivo'] == old['I-05']['milestones']['aceptacion_objetivo'] == 'pending')
for previous, proposed in zip(old['I-05']['checkpoints'], new['I-05']['checkpoints'], strict=True):
    check('Checkpoint fixed criterion/status/weight ' + previous['id'], previous['status'] == 'pending' and proposed['status'] == 'done'
          and previous['weight_points'] == proposed['weight_points'] == '5/12'
          and all(previous[k] == proposed[k] for k in previous if k not in {'status', 'evidence', 'review_evidence'})
          and proposed.get('evidence') and proposed.get('review_evidence'))


def summary(doc):
    checkpoints = [c for t in doc['tasks'] for c in t['checkpoints']]
    scored = [c for t in doc['tasks'] if t.get('scored') for c in t['checkpoints']]
    return (sum((Fraction(c['weight_points']) for c in scored if c['status'] == 'done'), Fraction()),
            sum(c['status'] == 'done' for c in checkpoints), sum(c['status'] == 'pending' for c in checkpoints),
            sum(all(c['status'] == 'done' for c in t['checkpoints']) for t in doc['tasks'] if t.get('scored')))


check('Independent exact credit accounting 467/12 to497/12 only +5/2', summary(before)[0] == Fraction(467, 12)
      and summary(after) == (Fraction(497, 12), 94, 186, 16))
updates = after['checkpoint_updates'][len(before['checkpoint_updates']):]
check('Exactly six append-only checkpoint update records', after['checkpoint_updates'][:len(before['checkpoint_updates'])] == before['checkpoint_updates']
      and len(updates) == 6 and {x['checkpoint'] for x in updates} == {f'I-05.0{n}' for n in range(1, 7)}
      and all(x['from'] == 'pending' and x['to'] == 'done' and x['creditAdded'] == '5/12' and not x['scopeChanged'] for x in updates))
refs = set(new['I-05']['evidence'])
for checkpoint in new['I-05']['checkpoints']:
    refs.update(checkpoint['evidence'])
    refs.update(checkpoint.get('review_evidence', []))
deferred = 'evidence/s1-20261201/i05-066-071/review/DICTAMEN-FINAL.md'
check('All proposal evidence links present except this final review while being authored', all((ROOT / p).is_file() for p in refs if p != deferred), links=len(refs))
check('Live ledgers still unchanged; this is proposal verification only', read(ROOT / 'docs/PLAN-CIERRE-RACKCLICK.json') == before
      and read(R / 'docs/PLAN-CIERRE-RACKCLICK.json') == before)
result = dict(result='PASS', utc=datetime.now(timezone.utc).isoformat(), checks=len(checks),
              executedBy='independent reviewer; read-only proposal and author receipt binding',
              postgresExecuted=False, browserExecuted=False, ledgerApplied=False,
              proposedLedgerSha256=sha(PRIVATE / 'ledger-proposed.json'), beforeExact='467/12', proposedExact='497/12',
              checksDetail=checks)
(OUT / 'RECIBOS-Y-PROPUESTA-REVISOR.json').write_text(json.dumps(result, indent=2, ensure_ascii=False) + '\n', 'utf-8')
print(json.dumps({k:v for k,v in result.items() if k != 'checksDetail'}, ensure_ascii=False))
