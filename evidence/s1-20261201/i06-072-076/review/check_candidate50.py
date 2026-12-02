"""Independent immutable artifact/source scope checks for candidate50."""
import argparse
import hashlib
import json
from pathlib import Path


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--root', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    root = args.root.resolve(strict=True)
    own = Path(__file__).resolve().parent
    output = args.output.resolve()
    output.relative_to(own)
    assert not output.exists()
    checkout = root/'.local/github-installable-20261112/worktree'
    local = checkout/'.local/i06-7276-20261201'
    old_dir, new_dir = local/'candidate49', local/'candidate50-i06'
    old = json.loads((old_dir/'CANDIDATE.json').read_text('utf-8'))
    new = json.loads((new_dir/'CANDIDATE.json').read_text('utf-8'))
    a, b = [{r['path']: r['sha256'] for r in m['files']} for m in [old, new]]
    migration = 'server/database/050-room-hardware-move-journal.sql'
    assert len(a) == 77 and len(b) == 78 and set(b) == set(a) | {migration}
    for directory, files in [(old_dir, a), (new_dir, b)]:
        assert {p.relative_to(directory).as_posix() for p in directory.rglob('*') if p.is_file()} == set(files) | {'CANDIDATE.json'}
        assert all(sha(directory/path) == value for path, value in files.items())
    changed = [p for p in a if a[p] != b[p]]
    assert changed == ['server/RackClick.Server.dll', 'server/RackClick.Server.pdb', 'server/RackClick.Server.staticwebassets.endpoints.json']
    assert new['schema'] == 50 and new['buildExecuted'] is True and new['userFacingDate'] == '2026-12-01'
    assert all(a[p] == b[p] for p in a if p.startswith('frontend/') or p.startswith('server/database/'))
    assert sha(checkout/'development/server/database/050-room-hardware-move-journal.sql') == b[migration]
    evidence = own.parent
    assert (evidence/'CANDIDATA-I06-50.json').read_bytes() == (new_dir/'CANDIDATE.json').read_bytes()
    build = json.loads((evidence/'BUILD50.json').read_text('utf-8'))
    assert build['result'] == 'PASS' and build['candidateFiles'] == 78
    assert build['candidateManifestSha256'] == sha(new_dir/'CANDIDATE.json')
    assert new['serverSha256'] == b['server/RackClick.Server.dll'] == build['serverSha256']
    baseline = json.loads((root/'.local/i06-7276-20261201/baseline.private.json').read_text('utf-8'))
    assert baseline['candidate49']['manifestSha256'] == sha(old_dir/'CANDIDATE.json')
    historical = [p for p in baseline['trees']['R']['files'] if Path(p).parent == Path('development/server/database') and p.endswith('.sql')]
    assert len(historical) == 49
    assert all(sha(checkout/p) == baseline['trees']['R']['files'][p] for p in historical)
    report = dict(result='PASS', oldCandidateFiles=77, newCandidateFiles=78,
                  changedArtifacts=changed, addedMigration=migration, originalCandidateExact=True,
                  historical49SourceSqlExact=True, frontendAndDependenciesExact=True,
                  buildMetadataConsistent=True, serverSha256=new['serverSha256'],
                  manifestSha256=sha(new_dir/'CANDIDATE.json'), migrationSha256=b[migration],
                  sourcePins={p: sha(checkout/p) for p in [
                    'development/server/src/RackClick.Server/InventoryDevices.cs',
                    'development/server/src/RackClick.Server/InventoryHardwareRoomMove.cs',
                    'development/server/src/RackClick.Server/SchemaMigrations.cs',
                    'development/server/src/RackClick.Server/CompensationSchemaAdministration.cs',
                    'development/server/src/RackClick.Server/CompensationSchemaCommand.cs']},
                  postgresqlExecuted=False, browserExecuted=False, buildExecuted=False)
    output.write_text(json.dumps(report, indent=2)+'\n', 'utf-8')
    print(json.dumps({k: v for k, v in report.items() if k != 'sourcePins'}))


if __name__ == '__main__':
    main()
