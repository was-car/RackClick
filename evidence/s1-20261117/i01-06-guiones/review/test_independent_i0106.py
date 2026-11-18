"""Independent documentary-guide checks. Writes only isolated private fixtures/evidence."""
import copy
import hashlib
import importlib.util
import io
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[4]
PRIVATE = Path('C:/RackClick_SVR/.local/i0106-20261117/review-private')
BEFORE = Path('C:/RackClick_SVR/.local/i0106-20261117/before/worktree')
ARTIFACT_SOURCE = Path('C:/RackClick_SVR/.local/i0106-20261117/snapshot-root/.local/labs/manual-qa-i0106/versions/f12-48-01')
SPEC = importlib.util.spec_from_file_location('independent_qa_guide', ROOT/'tools/windows/qa_guide.py')
GUIDE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(GUIDE)
CATALOG = json.loads(GUIDE.CATALOG.read_text('utf-8'))
IDS = {f'QA-{n}' for n in range(112, 118)}
OBSERVATIONS = {}


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


class IndependentGuideReview(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(prefix='review-', dir=PRIVATE/'tmp')
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.lab = self.root/'.local/labs/manual-qa-independent'
        self.artifacts = self.lab/'versions/f12-48-01'
        shutil.copytree(ARTIFACT_SOURCE, self.artifacts)
        self.manifest = self.artifacts/'manifest.json'
        self.pin = copy.deepcopy(CATALOG['inventoryGroupUndoBuilds'][0])
        self.assertEqual(sha(self.manifest), self.pin['manifest'])
        raw_manifest = json.loads(self.manifest.read_bytes())
        expected = {section+'/'+name: value for section, files in raw_manifest['distributions'].items()
                    for name, value in files.items()}
        measured = {p.relative_to(self.artifacts).as_posix(): sha(p) for section in ('server', 'frontend')
                    for p in (self.artifacts/section).rglob('*') if p.is_file()}
        self.assertEqual(len(expected), 76)
        self.assertEqual(measured, expected)
        self.cfg = dict(directory=str(self.lab), artifactDirectory=str(self.artifacts), host='127.0.0.1',
                        webPort=12345, bundleSha256=self.pin['bundle'], dllSha256=self.pin['dll'])
        self.pointer = self.root/'.local/qa-wascar/current.json'
        self.pointer.parent.mkdir(parents=True)
        self.pointer.write_text(json.dumps(dict(directory=str(self.lab))), 'utf-8')
        (self.lab/'QA-CUENTAS-ESTADO.json').write_text('{"ready":true}', 'utf-8')
        self.save()
        self.assertTrue(self.enabled())

    def save(self):
        (self.lab/'manual-qa.json').write_text(json.dumps(self.cfg), 'utf-8')

    def metadata(self, ctx):
        rendered = GUIDE.render(CATALOG, ctx)
        return json.loads(rendered.split('const guide=', 1)[1].split(';', 1)[0])['cases']

    def enabled(self, profile='manual'):
        ctx = GUIDE.context(self.root, profile)
        metadata = self.metadata(ctx)
        values = [metadata[case]['available'] for case in sorted(IDS)]
        self.assertEqual(len(set(values)), 1)
        return values[0]

    def test_manifest_parse_and_identity_share_the_same_bytes(self):
        approved = self.manifest.read_bytes()
        css = self.artifacts/'frontend/app.css'
        css.write_bytes(css.read_bytes()+b'\n/* independent change */')
        changed = json.loads(approved)
        changed['distributions']['frontend']['app.css'] = sha(css)
        changed_bytes = json.dumps(changed).encode()
        self.manifest.write_bytes(changed_bytes)
        self.assertFalse(self.enabled(), 'A coordinated unreviewed manifest must remain blocked')
        self.manifest.write_bytes(approved)
        self.assertFalse(self.enabled(), 'Approved manifest must reject changed CSS')
        original_read = Path.read_bytes
        switched = False

        def switch_after_read(path):
            nonlocal switched
            if path == self.manifest and not switched:
                switched = True
                self.manifest.write_bytes(approved)
                return changed_bytes
            return original_read(path)

        # Deterministic boundary substitution: parse sees changed manifest, final disk hash sees approved one.
        self.manifest.write_bytes(changed_bytes)
        with patch.object(Path, 'read_bytes', switch_after_read):
            ctx = GUIDE.context(self.root)
        available = all(self.metadata(ctx)[case]['available'] for case in IDS)
        OBSERVATIONS['manifestRead'] = dict(switchObserved=switched, returnedCandidate=ctx['selectedCandidate'],
            available=available, diskManifestSha256=sha(self.manifest), cssDiffersFromApproved=True)
        self.assertTrue(switched)
        self.assertFalse(available, 'Mixed manifest versions must not enable reviewed candidate cases')

    def test_selection_change_and_profile_separation(self):
        rc9 = self.root/'.local/labs/manual-qa-independent-rc9'
        rc9.mkdir()
        rcfg = dict(self.cfg, directory=str(rc9), artifactDirectory=str(rc9/'versions/f12-48-01'), profile='rc9')
        (rc9/'manual-qa.json').write_text(json.dumps(rcfg), 'utf-8')
        rp = self.root/'.local/qa-rc9/current.json'
        rp.parent.mkdir(parents=True)
        rp.write_text(json.dumps(dict(directory=str(rc9))), 'utf-8')
        self.assertFalse(self.enabled('rc9'))
        self.cfg['artifactDirectory'] = str(self.lab/'versions/other-selection')
        self.save()
        self.assertFalse(self.enabled())
        self.assertFalse(self.enabled('rc9'))
        self.cfg['artifactDirectory'] = str(self.artifacts)
        self.save()
        self.assertTrue(self.enabled())
        self.assertFalse(self.enabled('rc9'))
        OBSERVATIONS['selection'] = dict(manualRestored=True, changedSelectionBlocked=True, rc9Unaffected=True)

    def test_valid_bytes_do_not_bypass_traversal_or_reparse(self):
        self.cfg['artifactDirectory'] = str(self.artifacts/'..'/'f12-48-01')
        self.save()
        self.assertFalse(self.enabled())
        link = self.lab/'versions/redirect'
        result = subprocess.run(['cmd.exe', '/d', '/c', 'mklink', '/J', str(link), str(self.artifacts)], capture_output=True)
        self.assertEqual(result.returncode, 0)
        self.addCleanup(lambda: link.rmdir() if link.exists() else None)
        self.cfg['artifactDirectory'] = str(link)
        self.save()
        self.assertFalse(self.enabled())
        self.cfg['artifactDirectory'] = str(self.artifacts)
        self.save()
        self.assertTrue(self.enabled())
        OBSERVATIONS['paths'] = dict(traversalBlocked=True, junctionBlocked=True, baselineStillAvailable=True)

    def test_historical_catalog_storage_and_metadata_are_preserved(self):
        old = json.loads((BEFORE/'docs/QA-CASOS-WASCAR.json').read_text('utf-8'))
        old_tool = (BEFORE/'tools/windows/qa_guide.py').read_bytes()
        new_tool = (ROOT/'tools/windows/qa_guide.py').read_bytes()
        self.assertEqual([c['id'] for c in old['cases']], [c['id'] for c in CATALOG['cases']])
        old_cases = [c for c in old['cases'] if c['id'] not in IDS]
        new_cases = [c for c in CATALOG['cases'] if c['id'] not in IDS]
        self.assertEqual(len(old_cases), 180)
        self.assertEqual(old_cases, new_cases)
        self.assertEqual(old_tool.split(b"const key=", 1)[1], new_tool.split(b"const key=", 1)[1])
        self.assertEqual((BEFORE/'tools/tests/test_qa_guide.py').read_bytes(),
                         (ROOT/'tools/tests/test_qa_guide.py').read_bytes())
        prev_spec = importlib.util.spec_from_file_location('independent_old_qa', BEFORE/'tools/windows/qa_guide.py')
        prev = importlib.util.module_from_spec(prev_spec)
        prev_spec.loader.exec_module(prev)
        ctx = GUIDE.context(self.root)
        previous_metadata = json.loads(prev.render(old, ctx).split('const guide=', 1)[1].split(';', 1)[0])['cases']
        current_metadata = self.metadata(ctx)
        for case in old_cases:
            self.assertEqual(previous_metadata[case['id']], current_metadata[case['id']])
        OBSERVATIONS['preservation'] = dict(caseIdsUnchanged=True, otherCases=180, otherMetadataUnchanged=True,
            storageScriptByteIdentical=True, oldTestSuiteByteIdentical=True, personalResultsRead=False)


if __name__ == '__main__':
    label = sys.argv[1] if len(sys.argv) > 1 else 'FINAL'
    stream = io.StringIO()
    result = unittest.TextTestRunner(stream=stream, verbosity=2).run(unittest.defaultTestLoader.loadTestsFromTestCase(IndependentGuideReview))
    text = stream.getvalue()
    print(text, end='')
    out = Path(__file__).resolve().parent
    (out/f'CONTROLES-{label}.log').write_text(text, 'utf-8')
    (out/f'CONTROLES-{label}.json').write_text(json.dumps(dict(
        sourceSha256=sha(ROOT/'tools/windows/qa_guide.py'), tests=result.testsRun,
        failures=len(result.failures), errors=len(result.errors), skipped=len(result.skipped),
        observations=OBSERVATIONS), ensure_ascii=False, indent=2)+'\n', 'utf-8')
    sys.exit(not result.wasSuccessful())
