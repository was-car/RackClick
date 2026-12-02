"""Independent frozen accounting/QA comparison; output only under review/."""
import argparse
import hashlib
import json
from fractions import Fraction
from pathlib import Path


def load(path):
    return json.loads(path.read_text('utf-8-sig'))


def digest(value):
    return hashlib.sha256(json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(',', ':')).encode()).hexdigest()


def file_sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def snapshot(root, ledger_override=None):
    ledger_path = ledger_override or root/'docs/PLAN-CIERRE-RACKCLICK.json'
    ledger = load(ledger_path)
    qa = load(root/'docs/QA-CASOS-WASCAR.json')
    i06 = next(t for t in ledger['tasks'] if t['id'] == 'I-06')
    return dict(ledgerSha256=file_sha(ledger_path), frozen=ledger['frozen_structure_sha256'],
                tasks={t['id']: digest(t) for t in ledger['tasks']},
                i06Contract={k: i06[k] for k in ['criteria', 'closure', 'weight_points', 'criteria_labels_original', 'counting_note']},
                checkpointSpecs=[[t['id'], c['id'], c['text'], c['weight_points']] for t in ledger['tasks'] for c in t['checkpoints']],
                checkpoints={c['id']: digest(c) for c in i06['checkpoints']},
                statuses={c['id']: c['status'] for t in ledger['tasks'] for c in t['checkpoints']},
                qaCases={c['id']: digest(c) for c in qa['cases']},
                qaStatuses={c['id']: c.get('feature') for c in qa['cases']},
                qaGlobalProgress=qa.get('globalProgressEstimate'),
                weightedDone=str(sum((Fraction(c['weight_points']) for t in ledger['tasks'] for c in t['checkpoints'] if c['status']=='done'), Fraction())),
                doneCount=sum(c['status']=='done' for t in ledger['tasks'] for c in t['checkpoints']),
                pendingCount=sum(c['status']=='pending' for t in ledger['tasks'] for c in t['checkpoints']),
                scoredComplete=sum(t.get('scored', True) and all(c['status']=='done' for c in t['checkpoints']) for t in ledger['tasks']))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--root', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--before', type=Path)
    parser.add_argument('--ledger', type=Path, help='Read a proposed ledger without changing the product ledger')
    parser.add_argument('--phase', choices=['before-credit', 'after-credit'], default='after-credit')
    args = parser.parse_args()
    root = args.root.resolve(strict=True)
    output = args.output.resolve()
    output.relative_to(Path(__file__).resolve().parent)
    assert not output.exists(), 'Preserve prior reviewer outputs'
    current = snapshot(root, args.ledger.resolve(strict=True) if args.ledger else None)
    if args.before is None:
        parent = load(root/'.local/i06-7276-20261201/baseline.private.json')
        assert current['ledgerSha256'] == parent['trees']['ROOT']['files']['docs/PLAN-CIERRE-RACKCLICK.json']
        assert len(current['qaCases']) == 195
        assert current['statuses']['I-06.02'] == 'done'
        assert all(current['statuses'][f'I-06.{n:02}'] == 'pending' for n in [1, 3, 4, 5, 6])
        output.write_text(json.dumps(current, ensure_ascii=False, indent=2)+'\n', 'utf-8')
        print(json.dumps(dict(result='PASS', baselineMatchesParent=True, tasks=len(current['tasks']), qaCases=len(current['qaCases']))))
        return 0
    before = load(args.before.resolve(strict=True))
    checks = []

    def add(name, value):
        checks.append(dict(name=name, result='PASS' if value else 'FAIL'))

    allowed = [f'I-06.{n:02}' for n in [1, 3, 4, 5, 6]]
    add('all other 52 tasks exact', {k: v for k, v in current['tasks'].items() if k != 'I-06'} == {k: v for k, v in before['tasks'].items() if k != 'I-06'})
    add('I06.02 exact', current['checkpoints']['I-06.02'] == before['checkpoints']['I-06.02'])
    add('I06 criterion and weight exact', current['i06Contract'] == before['i06Contract'])
    add('all checkpoint ids text and weights exact', current['checkpointSpecs'] == before['checkpointSpecs'])
    add('frozen structure exact', current['frozen'] == before['frozen'])
    changed = {k: (before['statuses'][k], v) for k, v in current['statuses'].items() if v != before['statuses'][k]}
    expected = {} if args.phase == 'before-credit' else {k: ('pending', 'done') for k in allowed}
    add('only five authorized status transitions or none before credit', changed == expected)
    add('195 previous QA cases exact', all(current['qaCases'].get(k) == v for k, v in before['qaCases'].items()))
    new_qa = sorted(set(current['qaCases'])-set(before['qaCases']))
    add('new QA cases remain planned', all(current['qaStatuses'][k] == 'planned' for k in new_qa))
    add('no invented global percentage', current['qaGlobalProgress'] == before['qaGlobalProgress'])
    after_credit = args.phase == 'after-credit'
    add('280 checkpoints retained', len(current['statuses']) == 280)
    add('exact weighted credit', current['weightedDone'] == ('87/2' if after_credit else '497/12'))
    add('exact done and pending totals', (current['doneCount'], current['pendingCount']) == ((99, 181) if after_credit else (94, 186)))
    add('exact scored complete result total', current['scoredComplete'] == (17 if after_credit else 16))
    report = dict(result='PASS' if all(x['result'] == 'PASS' for x in checks) else 'FAIL',
                  phase=args.phase, checks=checks, checksRun=len(checks),
                  originalQaCases=len(before['qaCases']), newQaCases=new_qa,
                  statusTransitions=changed, ledgerSha256=current['ledgerSha256'],
                  weightedDone=current['weightedDone'], done=current['doneCount'], pending=current['pendingCount'], scoredComplete=current['scoredComplete'],
                  postgresqlExecuted=False, browserExecuted=False)
    output.write_text(json.dumps(report, ensure_ascii=False, indent=2)+'\n', 'utf-8')
    print(json.dumps(dict(result=report['result'], checksRun=len(checks), newQaCases=new_qa)))
    return 0 if report['result'] == 'PASS' else 1


if __name__ == '__main__':
    raise SystemExit(main())
