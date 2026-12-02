"""Bounded post-application audit. Read-only outside review/. No generator, PG or GUI execution."""
import hashlib
import json
from datetime import datetime, timezone
from fractions import Fraction
from pathlib import Path

OUT = Path(__file__).resolve().parent
ROOT = OUT.parents[3]
R = ROOT / '.local/github-installable-20261112/worktree'
PRIVATE = ROOT / '.local/i05-6671-20261201'
PUBLIC = OUT.parent
checks = []


def sha_bytes(value): return hashlib.sha256(value).hexdigest()
def sha(path): return sha_bytes(path.read_bytes())
def read(path): return json.loads(path.read_text('utf-8-sig'))
def check(label, assertion, **detail):
    assert assertion, label
    checks.append(dict(label=label, result='PASS', **detail))


proposal = read(PRIVATE / 'ledger-proposed.json')
review = read(OUT / 'DICTAMEN-FINAL.json')
check('Applied proposal is exactly the independently reviewed proposal', sha(PRIVATE / 'ledger-proposed.json') == review['reviewedProposalSha256'])
baselines = {name: read(PRIVATE / f'ledger-before-{name}.json') for name in ['ROOT', 'R']}
ledger_states = {}
for name, directory in [('ROOT', ROOT), ('R', R)]:
    before = baselines[name]
    after = read(directory / 'docs/PLAN-CIERRE-RACKCLICK.json')
    old, new = ({t['id']: t for t in doc['tasks']} for doc in [before, after])
    check(name + ' live ledger equals reviewed proposal', after == proposal)
    check(name + ' all other52 tasks and identities unchanged', len(old) == len(new) == 53 and set(old) == set(new)
          and all(old[key] == new[key] for key in old if key != 'I-05'))
    check(name + ' frozen fingerprint and baseline version intact', before['frozen_structure_sha256'] == after['frozen_structure_sha256']
          and before['baseline_revision'] == after['baseline_revision'])
    check(name + ' criteria, total weight and dependencies intact', all(old['I-05'][key] == new['I-05'][key]
          for key in ['criteria', 'closure', 'weight_points', 'dependencies', 'criteria_labels_original', 'counting_note']))
    transitions = []
    for previous, current in zip(old['I-05']['checkpoints'], new['I-05']['checkpoints'], strict=True):
        assert previous['id'] == current['id'] and previous['text'] == current['text']
        assert previous['weight_points'] == current['weight_points'] == '5/12'
        assert previous['status'] == 'pending' and current['status'] == 'done'
        transitions.append(current['id'])
    check(name + ' exactly six fixed checkpoints pending to done', transitions == [f'I-05.0{n}' for n in range(1, 7)])
    checkpoints = [c for t in after['tasks'] for c in t['checkpoints']]
    points = sum((Fraction(c['weight_points']) for t in after['tasks'] if t.get('scored')
                  for c in t['checkpoints'] if c['status'] == 'done'), Fraction())
    done = sum(c['status'] == 'done' for c in checkpoints)
    pending = sum(c['status'] == 'pending' for c in checkpoints)
    complete = sum(all(c['status'] == 'done' for c in t['checkpoints']) for t in after['tasks'] if t.get('scored'))
    check(name + ' exact497/12 and94done186pending16results', points == Fraction(497, 12) and (len(checkpoints), done, pending, complete) == (280, 94, 186, 16))
    check(name + ' installed integration/manual acceptance retain prior states', new['I-05']['milestones']['integracion_candidata_actual'] == 'unknown'
          and new['I-05']['milestones']['aceptacion_objetivo'] == 'pending')
    ledger_states[name] = dict(sha256=sha(directory / 'docs/PLAN-CIERRE-RACKCLICK.json'), points=str(points), done=done, pending=pending, completeResults=complete)

baseline = read(PRIVATE / 'baseline.private.json')
updates = read(PRIVATE / 'documentation-updates.json')
recovery = read(PRIVATE / 'history-ending-recovery.private.json')
history_records = []
check('Exactly six documented history suffixes', len(updates) == 6 and {(r['tree'], r['path']) for r in updates}
      == {(n, p) for n in ['ROOT', 'R'] for p in ['docs/CONTINUIDAD-CODEX.md', 'docs/PROGRESO-GLOBAL.md', 'CHANGELOG.md']})
for item in updates:
    name, path = item['tree'], item['path']
    directory = ROOT if name == 'ROOT' else R
    expected = item['previousSha256']
    data = (directory / path).read_bytes()
    offsets, offset = [0], 0
    # A new introductory entry is prepended. Search only the first128 line
    # boundaries; hash the untouched suffix itself, without normalizing bytes.
    for line in data.splitlines(keepends=True)[:128]:
        offset += len(line)
        offsets.append(offset)
    matched = next((position for position in offsets if sha_bytes(data[position:]) == expected), None)
    recovered = next(r for r in recovery if r['tree'] == name and r['path'] == path)
    check(name + ' exact original historical bytes ' + path, matched is not None
          and expected == baseline['trees'][name]['files'][path] == recovered['historySha256']
          and recovered['originalHistoryRestoredExactly'], historyOffsetBytes=matched)
    history_records.append(dict(tree=name, path=path, prefixBytes=matched, historySha256=expected,
                                fileSha256=sha_bytes(data), matchedBaselineExactly=True))

generators = read(PUBLIC / 'GENERADORES.json')
check('Ten author write/check pairs retained and source-pinned', generators['result'] == 'PASS' and len(generators['checks']) == 10
      and all(row['writeExitCode'] == row['checkExitCode'] == 0
              and sha((ROOT if row['tree'] == 'ROOT' else R) / row['script']) == row['scriptSha256'] for row in generators['checks']))
check('Ten final author checks after prose edit recorded', len(generators['finalChecksAfterProseEdit']) == 10
      and all(row['checkExitCode'] == 0 for row in generators['finalChecksAfterProseEdit']))
check('Generator accounting consistent with real ledger', generators['remainingClosure'] == '497/12'
      and generators['closedCheckpoints'] == 94 and generators['pending'] == 186 and generators['globalProductPercentage'] is None)
preservation = read(PUBLIC / 'PRESERVACION.json')
check('Final preservation receipt remains PASS for2936ROOT/2367R', preservation['result'] == 'PASS'
      and preservation['trees']['ROOT']['oldFilesVerified'] == 2936 and preservation['trees']['R']['oldFilesVerified'] == 2367)
for name, directory in [('ROOT', ROOT), ('R', R)]:
    product = {path: digest for path, digest in baseline['trees'][name]['files'].items()
               if path.startswith('development/') and '/tests/' not in path and '/evidence/' not in path}
    check(name + ' product still unchanged against pre-block baseline', all(sha(directory / path) == digest for path, digest in product.items()), files=len(product))

record = dict(passed=True, result='PASS', date='2026-12-01', utc=datetime.now(timezone.utc).isoformat(),
              reviewer='/root/i05_review_20261201', scope='Post-application ledger and exact historical suffix audit',
              controls=len(checks), ledgers=ledger_states, history=history_records,
              checks=checks, generatorResultsReadOnly=True, generatorsExecutedByReviewer=False,
              postgresExecuted=False, browserExecuted=False, buildExecuted=False, productModified=False,
              manualWascarAcceptance=False, installedWindows49Integration=False)
(OUT / 'ADENDA-APLICACION.json').write_text(json.dumps(record, indent=2, ensure_ascii=False) + '\n', 'utf-8')
print(json.dumps({key:value for key,value in record.items() if key not in ['ledgers','history','checks']}, ensure_ascii=False))
