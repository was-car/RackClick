"""Read-only independent check of proposal or applied ledger; no credit writes."""
import hashlib
import json
import sys
from datetime import datetime, timezone
from fractions import Fraction
from pathlib import Path

ROOT = Path('C:/RackClick_SVR')
R = ROOT / '.local/github-installable-20261112/worktree'
PRIVATE = ROOT / '.local/i03-5963-20261130'
OUT = Path(__file__).resolve().parent
proposal = '--applied' not in sys.argv
paths = [PRIVATE / 'ledger-proposed.json'] if proposal else [ROOT / 'docs/PLAN-CIERRE-RACKCLICK.json', R / 'docs/PLAN-CIERRE-RACKCLICK.json']
records = []
for path in paths:
    old = json.loads((PRIVATE / ('ledger-before-R.json' if not proposal and path.is_relative_to(R) else 'ledger-before-ROOT.json')).read_text(encoding='utf-8-sig'))
    new = json.loads(path.read_text(encoding='utf-8-sig'))
    changes = [a['id'] for a, b in zip(old['tasks'], new['tasks'], strict=True) if a != b]
    assert changes == ['I-03'], changes
    for field in ['schema_version', 'baseline_id', 'metric', 'areas', 'frozen_structure_sha256', 'baseline_revision']:
        assert old[field] == new[field], field
    before = next(t for t in old['tasks'] if t['id'] == 'I-03')
    after = next(t for t in new['tasks'] if t['id'] == 'I-03')
    # Mutable outcome note is read separately; it is not the frozen criterion.
    for field in ['id', 'area', 'title', 'kind', 'criteria', 'dependencies', 'owners', 'closure', 'scored', 'counting_note', 'baseline_state', 'weight_points', 'criteria_labels_original']:
        assert before[field] == after[field], field
    for a, b in zip(before['checkpoints'], after['checkpoints'], strict=True):
        for field in ['id', 'text', 'weight_points']:
            assert a[field] == b[field], field
        assert b['status'] == 'done'
        if a['id'] == 'I-03.01':
            assert a == b
    assert after['milestones'] == {'definicion': 'done', 'implementacion_completa': 'unknown', 'pruebas_mismo_alcance': 'done', 'revision_distinta': 'done', 'integracion_candidata_actual': 'unknown', 'aceptacion_objetivo': 'pending'}
    assert len(new['tasks']) == 53 and sum(len(t.get('checkpoints', [])) for t in new['tasks']) == 280
    assert len(after['checkpoints']) == 6
    counts = {}
    points = Fraction(0)
    for task in new['tasks']:
        for cp in task.get('checkpoints', []):
            counts[cp['status']] = counts.get(cp['status'], 0) + 1
            if cp['status'] == 'done':
                points += Fraction(cp['weight_points'])
    assert points == Fraction(3209, 84) and counts == {'done': 86, 'pending': 194}, (points, counts)
    records.append({'path': str(path), 'sha256': hashlib.sha256(path.read_bytes()).hexdigest(), 'changedTaskIds': changes, 'exactTotal': str(points), 'counts': counts, 'frozen': new['frozen_structure_sha256'], 'outcomeNoteReadAndQualified': after['note']})
result = {'status': 'PASS', 'measuredUtc': datetime.now(timezone.utc).isoformat(), 'proposedOnly': proposal, 'scopeAndWeightsUnchanged': True, 'records': records, 'metricIsNotGlobalProductPercentage': True, 'reviewerAssignedCredit': False}
(OUT / ('LEDGER-PROPUESTO.json' if proposal else 'LEDGER-APLICADO.json')).write_text(json.dumps(result, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
print(json.dumps({'status': 'PASS', 'proposedOnly': proposal, 'copies': len(records), 'exactTotal': '3209/84', 'counts': counts}, ensure_ascii=True))
