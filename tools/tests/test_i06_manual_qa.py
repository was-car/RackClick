"""I06 entry guards: no process/network/UI is started by these unit tests."""
import importlib.util
import json
from pathlib import Path
import shutil
import tempfile
import unittest
from unittest.mock import patch

SOURCE = Path(__file__).resolve().parents[2]
ENTRY = SOURCE / 'tools/windows/Qa-I06.py'
CANDIDATE = SOURCE / '.local/i06-7276-20261201/candidate50-i06'


def module():
    if not ENTRY.exists():
        return None
    spec = importlib.util.spec_from_file_location('i06_test_entry', ENTRY)
    value = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(value)
    return value


class EntryGuards(unittest.TestCase):
    def setUp(self):
        self.qa = module()
        self.assertIsNotNone(self.qa, 'I06 isolated entry has not been implemented')
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name).resolve()
        self.home = self.root / '.local/qa-i06-7276'
        self.home.mkdir(parents=True)
        self.directory = self.root / '.local/labs' / ('manual-qa-i06-' + 'a' * 32)
        self.directory.mkdir(parents=True)
        self.qa.ROOT, self.qa.HOME = self.root, self.home
        self.qa.POINTER = self.home / 'current.json'

    def test_old_pointer_is_rejected_before_credentials_are_read(self):
        old = self.root / '.local/labs/manual-qa-wascar-foreign'
        self.qa.POINTER.write_text(json.dumps({'directory': str(old)}))
        with self.assertRaisesRegex(RuntimeError, 'I06 directory'):
            self.qa.load()
        self.assertFalse(old.exists())

    def test_wrong_scope_is_rejected_before_artifacts_or_connections_are_used(self):
        cfg = {'i06Scope': 'old', 'profile': 'i06-7276'}
        with self.assertRaisesRegex(RuntimeError, 'scope'):
            self.qa.validate_config(self.directory, cfg)

    def test_all_78_files_are_pinned_including_a_non_entry_file(self):
        target = self.directory / 'versions/candidate50-i06'
        shutil.copytree(CANDIDATE, target)
        self.assertEqual(len(self.qa.verify_candidate(target)), 78)
        manifest = json.loads((target / 'CANDIDATE.json').read_text())
        changed = target / next(r['path'] for r in manifest['files'] if r['path'].endswith('.sql'))
        changed.write_bytes(changed.read_bytes() + b'\n-- changed')
        with self.assertRaisesRegex(RuntimeError, 'artifact'):
            self.qa.verify_candidate(target)

    def test_extra_file_is_rejected(self):
        target = self.directory / 'versions/candidate50-i06'
        shutil.copytree(CANDIDATE, target)
        (target / 'server/extra.txt').write_text('unexpected')
        with self.assertRaisesRegex(RuntimeError, 'file set'):
            self.qa.verify_candidate(target)

    def test_configuration_cannot_restore_an_old_profile_and_children_use_this_entry(self):
        base = self.qa.bind_base()
        base.configure('manual')
        self.assertEqual(base.HOME, self.home)
        self.assertEqual(base.POINTER, self.home / 'current.json')
        self.assertEqual(Path(base.__file__).resolve(), ENTRY.resolve())
        with self.assertRaisesRegex(RuntimeError, 'profile'):
            base.configure('rc9')

    def test_open_uses_private_edge_profile_and_i06_guide(self):
        guide = self.root / 'GUIA-QA-I06.html'
        guide.write_text('guide')
        cfg = {'webPort': 12345}
        (self.directory / 'ACCESO-PRIVADO.txt').write_text('private')
        with patch('pg_support.protect_directory'), patch.object(self.qa.subprocess, 'Popen') as process, patch.object(self.qa.os, 'startfile') as startfile:
            self.qa.open_qa(self.directory, cfg)
        args = process.call_args.args[0]
        self.assertIn('--user-data-dir=' + str(self.home / 'edge-profile'), args)
        self.assertIn(guide.as_uri(), args)
        self.assertIn('http://127.0.0.1:12345', args)
        self.assertEqual(startfile.call_args.args, (str(self.directory / 'ACCESO-PRIVADO.txt'),))

    def test_open_rejects_foreign_profile_before_loading_credentials(self):
        observed = None
        with patch.object(self.qa, 'bind_base'), patch.object(self.qa, 'load', side_effect=AssertionError('Credentials reached')), patch.object(self.qa.sys, 'argv', [str(ENTRY), 'open', '--profile', 'rc9']):
            try:
                self.qa.main()
            except BaseException as error:
                observed = error
        self.assertIsInstance(observed, SystemExit, 'Foreign open profile must fail argument parsing before loading')
        self.assertEqual(observed.code, 2)

    def test_start_reuses_pointer_without_new_accounts_or_lab(self):
        self.qa.POINTER.write_text('{}')
        pair = (self.directory, {'sameData': True})
        with patch.object(self.qa, 'load', return_value=pair):
            self.assertEqual(self.qa.prepare(), pair)

    def config(self):
        suffix = 'b' * 32
        return {'i06Scope': self.qa.SCOPE, 'profile': self.qa.PROFILE, 'directory': str(self.directory),
            'host': '127.0.0.1', 'origin': 'http://127.0.0.1:12345', 'webPort': 12345,
            'pgPort': 12346, 'database': 'rc_db_'+suffix, 'dllSha256': self.qa.DLL_SHA,
            'bundleSha256': self.qa.FRONT_SHA, 'manifestSha256': self.qa.MANIFEST_SHA,
            'artifactDirectory': str(self.directory/'versions/candidate50'),
            'connection': f'Host=127.0.0.1;Port=12346;Database=rc_db_{suffix};Username=rc_runtime_{suffix};Password=synthetic-local;'}

    def test_foreign_pointer_scope_is_rejected_before_credentials_are_read(self):
        self.qa.POINTER.write_text(json.dumps({'i06Scope': 'foreign', 'directory': str(self.directory)}))
        with self.assertRaisesRegex(RuntimeError, 'pointer scope'):
            self.qa.load()
        self.assertFalse((self.directory/'manual-qa.json').exists())

    def test_changed_home_is_rejected_before_scanning_or_loading_other_qa(self):
        self.qa.HOME = self.root/'.local/qa-i04-6465'
        with self.assertRaisesRegex(RuntimeError, 'home identity'):
            self.qa.load()
        self.assertFalse(self.qa.HOME.exists())

    def test_edited_origin_and_runtime_cannot_target_another_instance(self):
        cfg = self.config(); self.qa.validate_config(self.directory, cfg)
        for field, value, message in [('origin','http://127.0.0.1:54321','origin'),
            ('host','localhost','profile identity'),('connection',cfg['connection'].replace('Host=127.0.0.1','Host=example.invalid'),'runtime identity')]:
            with self.subTest(field=field):
                with self.assertRaisesRegex(RuntimeError, message):
                    self.qa.validate_config(self.directory, cfg | {field:value})

    def test_changed_manifest_or_dll_pin_is_rejected_without_using_a_connection(self):
        cfg = self.config()
        for key in ['dllSha256','manifestSha256','bundleSha256']:
            with self.subTest(key=key), self.assertRaisesRegex(RuntimeError,'pins mismatch'):
                self.qa.validate_config(self.directory, cfg | {key:'0'*64})


if __name__ == '__main__':
    unittest.main(verbosity=2)
