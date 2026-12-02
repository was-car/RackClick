"""Read-only independent application/preservation verification."""
import argparse
import ast
import hashlib
import json
import subprocess
from pathlib import Path


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--root', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    root = args.root.resolve(strict=True)
    output = args.output.resolve()
    own = Path(__file__).resolve().parent
    output.relative_to(own)
    assert not output.exists()
    load = lambda path: json.loads(path.read_text('utf-8-sig'))
    baseline = load(root/'.local/i06-7276-20261201/baseline.private.json')
    receipt = load(own.parent/'PRESERVACION.json')
    assert receipt['result'] == 'PASS'
    trees = {}
    for label, checkout in [('ROOT', root), ('R', root/'.local/github-installable-20261112/worktree')]:
        old = baseline['trees'][label]
        changes = []
        for path, digest in old['files'].items():
            assert (checkout/path).is_file(), ('missing baseline path', label, path)
            if sha(checkout/path) != digest:
                changes.append(path)
        assert sorted(changes) == sorted(receipt['trees'][label]['previousFilesChangedOnlyAllowed'])
        assert subprocess.run(['git', '-C', str(checkout), 'rev-parse', 'HEAD'], capture_output=True, text=True, check=True).stdout.strip() == old['head']
        assert all(sha(checkout/path) == digest for path, digest in old['buildPins'].items())
        for path in ['CHANGELOG.md', 'docs/CONTINUIDAD-CODEX.md', 'docs/PROGRESO-GLOBAL.md']:
            assert (checkout/path).read_bytes().endswith((root/'.local/i06-7276-20261201'/('before-'+label)/path).read_bytes())
        applied = load(own/('accounting-applied-'+label+'.json'))
        assert applied['result'] == 'PASS' and applied['checksRun'] == 13
        assert (applied['weightedDone'], applied['done'], applied['pending'], applied['scoredComplete']) == ('87/2', 99, 181, 17)
        trees[label] = dict(previousFilesMeasured=len(old['files']), changedOnlyDeclared=len(changes),
                            headExact=True, buildPinsExact=True, historySuffixesExact=3,
                            accountingChecksPassed=13, ledgerSha256=sha(checkout/'docs/PLAN-CIERRE-RACKCLICK.json'))
    assert trees['ROOT']['ledgerSha256'] == trees['R']['ledgerSha256']
    source_pins = load(own/'candidate50-check-01.json')['sourcePins']
    for path, digest in source_pins.items():
        assert sha(root/path) == sha(root/'.local/github-installable-20261112/worktree'/path) == digest
    migration = 'development/server/database/050-room-hardware-move-journal.sql'
    assert sha(root/migration) == sha(root/'.local/github-installable-20261112/worktree'/migration) == '70d3d4eccb3d45b31c474f85f6863e6c5ee2c7d1a3a910b4b8f2924828a8638c'
    executed = own.parent/'sources/test_i06_room_support.executed.py'
    current = root/'development/server/tests/test_i06_room_support.py'
    def without_docstring(path):
        parsed = ast.parse(path.read_text('utf-8-sig'))
        if isinstance(parsed.body[0], ast.Expr) and isinstance(parsed.body[0].value, ast.Constant) and isinstance(parsed.body[0].value.value, str):
            parsed.body.pop(0)
        return ast.dump(parsed, include_attributes=False)
    assert sha(executed) == load(own.parent/'SOPORTE-API50.json')['testSourceSha256']
    assert without_docstring(executed) == without_docstring(current)
    generators = load(own.parent/'GENERADORES.json')
    assert generators['result'] == 'PASS' and len(generators['checks']) == 10
    assert all(r['writeExitCode'] == r['checkExitCode'] == 0 for r in generators['checks'])
    report = dict(passed=True, result='PASS', trees=trees, criticalSourceMirrorExact=True,
                  migration50MirrorExact=True, executedSupportSourcePreserved=True,
                  finalSupportAssertionsAstExact=True, generatorReceiptsChecked=10,
                  ownGeneratorsExecuted=False, postgresqlExecuted=False, edgeExecuted=False,
                  buildExecuted=False, productModified=False, ledgerModified=False)
    output.write_text(json.dumps(report, indent=2)+'\n', 'utf-8')
    print(json.dumps(report))


if __name__ == '__main__':
    main()
