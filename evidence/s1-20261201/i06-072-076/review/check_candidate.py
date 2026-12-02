"""Read-only hash/provenance checks, not a build or runtime product test."""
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
    output = args.output.resolve()
    own = Path(__file__).resolve().parent
    output.relative_to(own)
    assert not output.exists()
    local = root/'.local/github-installable-20261112/worktree/.local/i06-7276-20261201'
    old_dir, new_dir = local/'candidate49', local/'candidate49-i06fix'
    old = json.loads((old_dir/'CANDIDATE.json').read_text('utf-8'))
    new = json.loads((new_dir/'CANDIDATE.json').read_text('utf-8'))
    a, b = [{r['path']: r['sha256'] for r in manifest['files']} for manifest in [old, new]]
    assert len(a) == len(b) == 77 and a.keys() == b.keys()
    assert all(sha(directory/path) == value for directory, files in [(old_dir, a), (new_dir, b)] for path, value in files.items())
    changed = [p for p in a if a[p] != b[p]]
    assert changed == ['server/RackClick.Server.dll', 'server/RackClick.Server.pdb', 'server/RackClick.Server.staticwebassets.endpoints.json']
    assert new['userFacingDate'] == '2026-12-01' and new['buildExecuted'] is True
    assert all(a[p] == b[p] for p in a if p.startswith('frontend/') or p.startswith('server/database/'))
    evidence = own.parent
    assert (evidence/'CANDIDATA-I06.json').read_bytes() == (new_dir/'CANDIDATE.json').read_bytes()
    build = json.loads((evidence/'BUILD.json').read_text('utf-8'))
    assert build['result'] == 'PASS' and build['candidateFiles'] == 77
    assert build['candidateManifestSha256'] == sha(new_dir/'CANDIDATE.json')
    assert new['serverSha256'] == b['server/RackClick.Server.dll'] == build['serverSha256']
    baseline = json.loads((root/'.local/i06-7276-20261201/baseline.private.json').read_text('utf-8'))
    assert baseline['candidate49']['manifestSha256'] == sha(old_dir/'CANDIDATE.json')
    report = dict(result='PASS', oldCandidateFiles=77, newCandidateFiles=77, changedArtifacts=changed,
                  originalCandidateManifestExact=True, originalFilesExact=True, correctedFilesExact=True,
                  frontendAndSqlExact=True, buildMetadataConsistent=True,
                  serverSha256=new['serverSha256'], manifestSha256=sha(new_dir/'CANDIDATE.json'),
                  postgresqlExecuted=False, browserExecuted=False, buildExecuted=False)
    output.write_text(json.dumps(report, indent=2)+'\n', 'utf-8')
    print(json.dumps(report))


if __name__ == '__main__':
    main()
