"""Independent read-only hash replay of pre-block source/document inventory."""
import hashlib
import json
import subprocess
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path('C:/RackClick_SVR')
R = ROOT / '.local/github-installable-20261112/worktree'
OUT = Path(__file__).resolve().parent
baseline = json.loads((ROOT / '.local/i03-5963-20261130/baseline.private.json').read_text(encoding='utf-8-sig'))
allowed = {'CHANGELOG.md', 'docs/CIERRE-METRICA.json', 'docs/CONTINUIDAD-CODEX.md',
           'docs/HOJA-DE-RUTA-MAESTRA.md', 'docs/MAPA-ENTREGA.json', 'docs/PLAN-CIERRE-RACKCLICK.json',
           'docs/PLAN-CIERRE-RACKCLICK.md', 'docs/PLAN-I03-PASOS-059-063.md',
           'docs/PLAN-PENDIENTES-NUMERADO.json', 'docs/PLAN-PENDIENTES-NUMERADO.md',
           'docs/PROGRESO-GLOBAL.md', 'docs/REGISTRO-MAESTRO-CONFIG.json',
           'docs/REGISTRO-REQUISITOS-MAESTRO.json', 'VER-PENDIENTES-RACKCLICK.html'}
sha = lambda p: hashlib.sha256(p.read_bytes()).hexdigest()
trees = {}
for label, tree in [('ROOT', ROOT), ('R', R)]:
    before = baseline['trees'][label]
    head = subprocess.check_output(['git', 'rev-parse', 'HEAD'], cwd=tree, text=True).strip()
    assert head == before['head']
    changes = []
    for path, digest in before['files'].items():
        assert (tree / path).is_file(), path
        if sha(tree / path) != digest:
            assert path in allowed, (label, path)
            changes.append(path)
    for path, digest in before['buildPins'].items():
        assert sha(tree / path) == digest, (label, path)
    trees[label] = {'oldFilesVerified': len(before['files']), 'headUnchanged': True,
                    'existingBuildPinsUnchanged': True, 'onlyAllowedDocumentChanges': sorted(changes)}
for path, digest in baseline['reference'].items():
    assert sha(ROOT / path) == digest
for path, digest in baseline['candidate48'].items():
    assert sha(ROOT / '.local/f1201-20261116/candidate' / path) == digest
public = json.loads((ROOT / 'evidence/s1-20261130/i03-05-gui/CANDIDATA-LAB49.json').read_text(encoding='utf-8-sig'))
for row in public['files']:
    assert sha(ROOT / '.local/i03-5963-20261130/candidate49' / row['path']) == row['sha256']
result = {'status': 'PASS', 'measuredUtc': datetime.now(timezone.utc).isoformat(), 'trees': trees,
          'referenceRc9Unchanged': True, 'candidate48Unchanged': True, 'candidate49FilesVerified': len(public['files']),
          'dAccessed': False, 'vmAccessed': False, 'reviewerModifiedProductOrLedger': False,
          'limit': 'Old inventory replay verifies existing paths only; historical prepend suffixes and new-file secret checks are separate coordinator controls.'}
(OUT / 'PRESERVACION-INDEPENDIENTE.json').write_text(json.dumps(result, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
print(json.dumps({'status': 'PASS', 'oldFiles': {key: value['oldFilesVerified'] for key, value in trees.items()}, 'candidate49Files': len(public['files'])}))
