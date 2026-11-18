"""Candidate-bound guide availability. Synthetic files; no database or user results."""
import copy
import hashlib
import importlib.util
import json
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location('qa_group_guide', ROOT / 'tools/windows/qa_guide.py')
guide = importlib.util.module_from_spec(spec)
spec.loader.exec_module(guide)


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


class SelectedGuideTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix='rackclick-guide-')
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.lab = self.root / '.local/labs/manual-qa-synthetic'
        self.artifacts = self.lab / 'versions/selected'
        self.artifacts.mkdir(parents=True)
        for name, value in [('server/RackClick.Server.dll', b'synthetic server'), ('frontend/app.js', b'synthetic app'), ('frontend/app.css', b'synthetic css')]:
            p = self.artifacts / name
            p.parent.mkdir(exist_ok=True)
            p.write_bytes(value)
        self.manifest = self.artifacts / 'manifest.json'
        self.manifest.write_text(json.dumps(dict(kind='RackClickDistributionManifest', schema=48, fileCount=3,
            distributions={s: {p.name: digest(p) for p in (self.artifacts/s).iterdir()} for s in ['server', 'frontend']})), 'utf-8')
        self.pair = dict(bundle=digest(self.artifacts/'frontend/app.js'), dll=digest(self.artifacts/'server/RackClick.Server.dll'),
                         manifest=digest(self.manifest), schema=48, fileCount=3)
        self.cfg = dict(directory=str(self.lab), host='127.0.0.1', webPort=12345, artifactDirectory=str(self.artifacts),
                        bundleSha256=self.pair['bundle'], dllSha256=self.pair['dll'])
        pointer = self.root / '.local/qa-wascar/current.json'
        pointer.parent.mkdir(parents=True)
        pointer.write_text(json.dumps(dict(directory=str(self.lab))), 'utf-8')
        (self.lab/'QA-CUENTAS-ESTADO.json').write_text('{"ready":true}', 'utf-8')
        self.catalog = copy.deepcopy(json.loads(guide.CATALOG.read_text('utf-8')))
        self.catalog['inventoryGroupUndoBuilds'] = [self.pair]
        for c in self.catalog['cases']:
            if c['id'] in [f'QA-{n}' for n in range(112,118)]:
                c['feature'] = 'inventoryGroupUndoGui'
        self.save()

    def save(self):
        (self.lab/'manual-qa.json').write_text(json.dumps(self.cfg), 'utf-8')

    def context(self):
        return guide.context(self.root)

    def available(self, ctx=None):
        html = guide.render(self.catalog, self.context() if ctx is None else ctx)
        cases = json.loads(html.split('const guide=',1)[1].split(';',1)[0])['cases']
        values = [cases[f'QA-{n}']['available'] for n in range(112,118)]
        self.assertEqual(len(set(values)), 1)
        return values[0]

    def test_matching_selected_bytes_and_roles_enable_all_six(self):
        self.assertEqual(self.context().get('selectedCandidate'), self.pair)
        self.assertTrue(self.available())

    def test_declared_hashes_without_measurement_cannot_enable(self):
        self.assertFalse(self.available(dict(configured=True, origin='', bundle=self.pair['bundle'], dll=self.pair['dll'], roles=True)))

    def test_each_side_of_declared_pair_must_match_actual(self):
        for field in ['bundleSha256', 'dllSha256']:
            with self.subTest(field=field):
                original=self.cfg[field]; self.cfg[field]='0'*64; self.save()
                self.assertFalse(self.available()); self.cfg[field]=original
        self.save()

    def test_missing_manifest_does_not_enable(self):
        self.manifest.unlink()
        self.assertFalse(self.available())

    def test_altered_payload_does_not_enable(self):
        (self.artifacts/'frontend/app.js').write_bytes(b'other app')
        self.assertFalse(self.available())

    def test_other_payload_missing_or_extra_does_not_enable(self):
        p=self.artifacts/'frontend/extra.js';p.write_bytes(b'extra')
        self.assertFalse(self.available());p.unlink()
        (self.artifacts/'server/RackClick.Server.dll').unlink()
        self.assertFalse(self.available())

    def test_coordinated_manifest_and_payload_change_is_not_reviewed(self):
        p=self.artifacts/'frontend/app.js';p.write_bytes(b'other app')
        m=json.loads(self.manifest.read_text());m['distributions']['frontend']['app.js']=digest(p)
        self.manifest.write_text(json.dumps(m),'utf-8');self.cfg['bundleSha256']=digest(p);self.save()
        self.assertFalse(self.available())

    def test_path_outside_lab_does_not_enable(self):
        self.cfg['artifactDirectory']=str(self.root);self.save()
        self.assertFalse(self.available())

    def test_nested_version_is_not_selected_artifact_root(self):
        self.cfg['artifactDirectory']=str(self.artifacts/'nested');self.save()
        self.assertFalse(self.available())

    def test_missing_roles_does_not_enable(self):
        (self.lab/'QA-CUENTAS-ESTADO.json').unlink()
        self.assertFalse(self.available())

    def test_false_roles_does_not_enable(self):
        (self.lab/'QA-CUENTAS-ESTADO.json').write_text('{"ready":false}','utf-8')
        self.assertFalse(self.available())

    def test_unconfigured_does_not_enable(self):
        (self.root/'.local/qa-wascar/current.json').unlink()
        self.assertFalse(self.available())

    def test_unreviewed_manifest_does_not_enable(self):
        self.manifest.write_text(self.manifest.read_text()+'\n','utf-8')
        self.assertFalse(self.available())

    def test_manifest_parse_and_hash_cannot_measure_different_versions(self):
        approved=self.manifest.read_bytes()
        css=self.artifacts/'frontend/app.css';css.write_bytes(b'unreviewed css')
        data=json.loads(approved);data['distributions']['frontend']['app.css']=digest(css)
        unreviewed=json.dumps(data).encode();self.manifest.write_bytes(unreviewed)
        original=Path.read_bytes
        def switch_after_read(path):
            if path==self.manifest:
                self.manifest.write_bytes(approved)
                return unreviewed
            return original(path)
        with patch.object(Path,'read_bytes',switch_after_read):
            self.assertFalse(self.available())

    def test_artifact_junction_is_rejected_even_for_same_files(self):
        link=self.lab/'versions/redirect'
        result=subprocess.run(['cmd.exe','/d','/c','mklink','/J',str(link),str(self.artifacts)],capture_output=True)
        self.assertEqual(result.returncode,0)
        self.addCleanup(lambda: link.rmdir() if link.exists() else None)
        self.cfg['artifactDirectory']=str(link);self.save()
        self.assertFalse(self.available())

    def test_child_junction_is_rejected(self):
        target=self.root/'elsewhere'; (self.artifacts/'frontend').rename(target)
        link=self.artifacts/'frontend'
        result=subprocess.run(['cmd.exe','/d','/c','mklink','/J',str(link),str(target)],capture_output=True)
        self.assertEqual(result.returncode,0)
        self.addCleanup(lambda: link.rmdir() if link.exists() else None)
        self.assertFalse(self.available())

    def test_unsafe_manifest_path_does_not_enable(self):
        m=json.loads(self.manifest.read_text());m['distributions']['frontend']={'../outside.js':'0'*64}
        self.manifest.write_text(json.dumps(m),'utf-8')
        self.assertFalse(self.available())

    def test_case_and_result_storage_contracts_are_preserved(self):
        old=json.loads(guide.CATALOG.read_text('utf-8'))
        self.assertEqual([c['id'] for c in old['cases']], [c['id'] for c in self.catalog['cases']])
        rendered=guide.render(self.catalog,self.context())
        for text in ["RackClick.QA.Wascar.results.v1", "records={...records,...accepted}", "RackClick-QA-v1", "conservar notas y volver a probar"]:
            self.assertIn(text,rendered)


if __name__ == '__main__':
    unittest.main()
