from pathlib import Path
import hashlib
import json
import zipfile
import xml.etree.ElementTree as ET

W = Path(__file__).resolve().parents[4]
R = Path('C:/RackClick_SVR')
T = R / '.local/f1105-20261116'
O = Path(__file__).resolve().parent


def load(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def sha(path):
    digest = hashlib.sha256()
    with path.open('rb') as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b''):
            digest.update(chunk)
    return digest.hexdigest()


record = {
    'date': '2026-11-16',
    'productEditedByReviewer': False,
    'fullSuiteBuildBrowserDbExecutedByReviewer': False,
    'readerPreparationIncidents': [
        'Initial archive reader used root instead of worktree for the preserved ZIP paths; corrected reader only.',
        'Initial browser-manifest reader resolved repository GUIA-QA under root instead of worktree; corrected reader only.'
    ],
    'sourceTrees': {}
}
for tree, filename, base in [
    ('worktree', 'worktree-sources-before.json', W),
    ('root', 'root-sources-before.json', R)
]:
    entries = load(T / filename)
    changed = [x['path'] for x in entries if sha(base / x['path']) != x['sha256']]
    assert changed == ['development/frontend/src/OperationDialog.jsx'], changed
    record['sourceTrees'][tree] = {
        'beforeFiles': len(entries),
        'changed': changed,
        'operationSha256': sha(base / 'development/frontend/src/OperationDialog.jsx'),
        'newRaceTestSha256': sha(base / 'development/frontend/tests/operation-reauthentication-race.test.mjs')
    }

sealed = load(T / 'evidence-before.json')
assert all(sha(W / x['path']) == x['sha256'] for x in sealed)
record['sealedEvidenceFilesUnchanged'] = len(sealed)
integrity = load(W / 'evidence/s1-20261116/f11-05-cierre/INTEGRIDAD.json')
for item in integrity['sources']:
    assert sha(W / item['path']) == item['sha256'], item['path']
record['currentSourcesMatchedIntegrity'] = len(integrity['sources'])
for item in integrity['preservedCandidate20Archives']:
    assert sha(W / item['path']) == item['sha256'], item['path']
record['candidate20ArchivesUnchanged'] = len(integrity['preservedCandidate20Archives'])
record['candidate20Frontend'] = []
for item in integrity['oldCandidateFrontend']:
    with zipfile.ZipFile(W / item['archive']) as archive:
        actual = hashlib.sha256(archive.read(item['member'])).hexdigest()
    assert actual == item['sha256'] == '03537b7f59e0d71ef83f45401a95377578f716ce26030ab9ff6086570c017ef4'
    record['candidate20Frontend'].append({
        'archive': item['archive'], 'member': item['member'], 'sha256': actual
    })

qa = load(W / 'docs/QA-CASOS-WASCAR.json')
cases = [x for x in qa['cases'] if x['id'] in ['QA-' + str(i) for i in range(181, 187)]]
assert len(cases) == 6 and all(x['feature'] == 'planned' for x in cases)
locale = load(W / 'docs/QA-F11-REAUTENTICACION-EN-DE-ES.json')
assert len(locale['entries']) == 13 and locale['availability'] == 'planned'
assert locale['installedCandidate'] is None and all(x['availability'] == 'planned' for x in locale['entries'])
record['qa181to186Planned'] = True
record['thirteenLocaleEntriesPlanned'] = True
for tree, base in [('worktree', W), ('root', R)]:
    for rel in ['docs/QA-CASOS-WASCAR.json', 'GUIA-QA-WASCAR.html']:
        assert (base / rel).read_bytes() == (T / 'before' / tree / rel).read_bytes(), rel
record['rootAndWorktreeQaCatalogAndGuideMatchOwnBefore'] = True

pointer = load(T / 'browser-final-latest.json')
folder = Path(pointer['output'])
result = pointer['result']
manifest = folder / 'inputs-before-execution.json'
assert sha(manifest) == result['inputManifestSha256'] == '628a0d39387eed389ae873e7d6e8789f36e833f30016431cacef195cd35a3320'
inputs = load(manifest)
for item in inputs:
    # Repository paths are relative to W. Private .local run/build paths are
    # relative to root, as emitted by the coordinator's runner.
    private = item['path'].startswith(('.local/', '.local\\'))
    path = (R if private else W) / item['path']
    assert sha(path) == item['sha256'], item['path']
record['finalBrowserManifestSha256'] = sha(manifest)
record['finalBrowserInputFilesMatched'] = len(inputs)
record['finalBrowserFrontendSha256'] = result['frontendSha256']

trx_files = list(folder.rglob('*.trx'))
assert len(trx_files) == 5
record['trx'] = {}
for item in result['results']:
    matches = [path for path in trx_files if sha(path) == item['trxSha256']]
    assert len(matches) == 1
    xml = ET.parse(matches[0]).getroot()
    tests = [x for x in xml.iter() if x.tag.endswith('UnitTestResult')]
    assert len(tests) == 1 and tests[0].attrib['outcome'] == 'Passed'
    assert tests[0].attrib['testName'] == item['case']
    record['trx'][item['name']] = {'case': item['case'], 'sha256': item['trxSha256'], 'passed': 1}
reports = list(folder.rglob('*-result.json'))
assert len(reports) == 5
record['browserReports'] = []
for path in reports:
    report = load(path)
    assert report['result'] == 'PASS'
    record['browserReports'].append({'file': path.relative_to(folder).as_posix(), 'checks': len(report['checks'])})
assert sum(x['checks'] for x in record['browserReports']) == 24
record['browserFactsPassed'] = len(record['trx'])
record['browserChecks'] = 24
record['provider'] = result['provider']
record['transport'] = result['transport']
record['ownClusterStopped'] = result['ownClusterStopped']
record['rootWholeGuiTested'] = False
record['integratedCurrentCandidate'] = 'pending'
record['targetAcceptance'] = 'pending'
(O / 'COMPROBACIONES.json').write_text(json.dumps(record, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(json.dumps({k: v for k, v in record.items() if k not in ['trx', 'candidate20Frontend', 'browserReports']}, ensure_ascii=False, indent=2))
