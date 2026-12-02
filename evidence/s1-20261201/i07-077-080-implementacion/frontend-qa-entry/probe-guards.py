"""Pure I07 admission/guide tests. No PG, process, account, VM or QA access."""
from pathlib import Path
import copy,importlib.util,json,sys,unittest
from unittest.mock import patch

R=Path(r'C:/RackClick_SVR/.local/github-installable-20261112/worktree')
def module(name,path):
    spec=importlib.util.spec_from_file_location(name,path);m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m);return m
m=module('qa_i07_pure',R/'tools/windows/Qa-I07.py')
guide=module('guide_i07_pure',R/'tools/build_i07_qa_guide.py')

class Guards(unittest.TestCase):
    def pins(self):
        return patch.multiple(m,MANIFEST_SHA='a'*64,DLL_SHA='b'*64,FRONT_SHA='c'*64)
    def cfg(self):
        directory=m.ROOT/'.local/labs'/('manual-qa-i07-'+'1'*32)
        cfg={'i07Scope':m.SCOPE,'profile':m.PROFILE,'directory':str(directory),'host':'127.0.0.1','webPort':40001,'pgPort':40002,'origin':'http://127.0.0.1:40001','database':'rc_db_'+'2'*32,'dllSha256':'b'*64,'bundleSha256':'c'*64,'manifestSha256':'a'*64,'candidateSchema':51,'artifactDirectory':str(directory/'versions/candidate51'),'connection':'Host=127.0.0.1;Port=40002;Database=rc_db_'+'2'*32+';Username=rc_runtime_'+'2'*32+';Password=synthetic-fixture-only;SSL Mode=Disable;Timeout=5;Command Timeout=15;'}
        return directory,cfg
    def test_unpinned_before_any_pointer_read(self):
        with patch.multiple(m,MANIFEST_SHA='not_pinned',DLL_SHA='not_pinned',FRONT_SHA='not_pinned'),patch.object(Path,'read_text',side_effect=AssertionError('No file read expected')):
            with self.assertRaises(RuntimeError):m.load()
    def test_unpinned_before_base_or_home_write(self):
        with patch.multiple(m,MANIFEST_SHA='not_pinned',DLL_SHA='not_pinned',FRONT_SHA='not_pinned'),patch.object(m,'bind_base',side_effect=AssertionError('No worker binding expected')):
            with self.assertRaises(RuntimeError):m.main()
    def test_unpinned_before_candidate_read(self):
        with patch.multiple(m,MANIFEST_SHA='not_pinned',DLL_SHA='not_pinned',FRONT_SHA='not_pinned'),patch.object(Path,'read_bytes',side_effect=AssertionError('No candidate read expected')):
            with self.assertRaises(RuntimeError):m.verify_candidate(Path('Z:/not-owned'))
    def test_scope_and_directory_whitelist(self):
        self.assertEqual(m.safe_directory(m.ROOT/'.local/labs'/('manual-qa-i07-'+'1'*32)).name,'manual-qa-i07-'+'1'*32)
        for directory in [m.ROOT,m.ROOT/'.local/qa-i06-7276',m.ROOT/'.local/labs'/('manual-qa-i06-'+'1'*32),m.ROOT/'.local/labs/manual-qa-i07-x']:
            with self.subTest(path=directory):
                with self.assertRaises(RuntimeError):m.safe_directory(directory)
    def test_valid_config_is_own_loopback_restricted_identity(self):
        with self.pins():
            directory,cfg=self.cfg();m.validate_config(directory,cfg)
    def test_invalid_configs_reject_before_candidate_or_secret_read(self):
        with self.pins(),patch.object(Path,'read_text',side_effect=AssertionError('No file read expected')):
            directory,cfg=self.cfg()
            mutations=[lambda c:c.update(i07Scope='i06'),lambda c:c.update(profile='manual'),lambda c:c.update(host='192.168.1.1'),lambda c:c.update(webPort=40002),lambda c:c.update(origin='http://localhost:40001'),lambda c:c.update(candidateSchema=50),lambda c:c.update(artifactDirectory=str(m.ROOT/'.local/qa-i06-7276')),lambda c:c.update(connection=c['connection'].replace('rc_runtime_','rc_owner_')),lambda c:c.update(connection=c['connection']+'Options=-c bad;'),lambda c:c.update(manifestSha256='f'*64)]
            for index,change in enumerate(mutations):
                with self.subTest(case=index):
                    bad=copy.deepcopy(cfg);change(bad)
                    with self.assertRaises(RuntimeError):m.validate_config(directory,bad)
    def test_foreign_pointer_rejected_before_credentials(self):
        with self.pins(),patch.object(Path,'read_text',return_value=json.dumps({'i07Scope':'i06','directory':'foreign'}))as read:
            with self.assertRaises(RuntimeError):m.load()
            self.assertEqual(read.call_count,1)
    def test_guide_has_exact_five_cases_in_three_languages(self):
        data=json.loads((R/'docs/QA-I07-LOCAL.json').read_text('utf-8'));html=guide.render(data)
        self.assertEqual(html.count('<article '),15)
        self.assertIn('prepared_pinned_not_executed',html)
        self.assertFalse(data['manualWascarAcceptance'])
    def test_guide_escapes_all_case_text(self):
        data=json.loads((R/'docs/QA-I07-LOCAL.json').read_text('utf-8'));data['cases'][0]['title']['en']='<img src=x onerror=alert(1)>';html=guide.render(data)
        self.assertNotIn('<img src=x',html);self.assertIn('&lt;img src=x',html)
    def test_guide_rejects_missing_language(self):
        data=json.loads((R/'docs/QA-I07-LOCAL.json').read_text('utf-8'));del data['cases'][0]['steps']['de']
        with self.assertRaises(ValueError):guide.render(data)
    def test_launchers_ascii_crlf_and_own_entry_only(self):
        for name in ['ABRIR-QA-I07.cmd','DETENER-QA-I07.cmd']:
            content=(R/name).read_bytes();content.decode('ascii')
            self.assertIn(b'Qa-I07.py',content);self.assertNotIn(b'Qa-I06.py',content)
            self.assertNotIn(b'\n',content.replace(b'\r\n',b''))

if __name__=='__main__':unittest.main(verbosity=2)
