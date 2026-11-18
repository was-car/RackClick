"""F12.01: a separate closed application48; historical pins remain valid."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools'))
import build_server_distribution as distribution
PROFILE=ROOT/'docs/DISTRIBUCION48-AUTHENTICATION-PERFIL.json'
APP=Path(os.environ.get('RACKCLICK_F1201_APPLICATION',r'C:\RackClick_SVR\.local\f1201-20261116\candidate\application'))
RECORD=ROOT/'docs/F12-CANDIDATA-48-01.json'

class AuthenticationProfileTests(unittest.TestCase):
    def test_new_profile_is_registered_without_replacing_previous_profile(self):
        self.assertIn(PROFILE,distribution.PROFILE_SCHEMAS)
        self.assertEqual(distribution.PROFILE_SCHEMAS[PROFILE],48)

    def test_new_definition_has_exact_existing_inventory_and_own_identity(self):
        self.assertTrue(PROFILE.is_file(),'A separate closed profile is required')
        actual=distribution.load_profile(PROFILE)
        previous=distribution.load_profile(ROOT/'docs/DISTRIBUCION48-PERFIL.json')
        self.assertEqual(actual['profileId'],'schema48-authentication-01')
        for key in ['hosting','serverApplicationFiles','serverSqlFiles','frontendFiles','applicationSchema']:
            self.assertEqual(actual[key],previous[key],key)
        self.assertEqual((actual['serverFileCount'],actual['frontendFileCount']),(58,18))

    def test_existing_schema48_and_admin_data_profiles_remain_registered(self):
        for file,identity in [('DISTRIBUCION48-PERFIL.json','schema48-maintenance-01'),('DISTRIBUCION48-ADMIN-DATA-PERFIL.json','schema48-admin-data-01')]:
            # The concurrent root predates Data20; do not import that unrelated profile.
            path=ROOT/'docs'/file
            if path.is_file():
                self.assertIn(path,distribution.PROFILE_SCHEMAS)
                self.assertEqual(distribution.load_profile(path)['profileId'],identity)

@unittest.skipUnless(APP.is_dir() and RECORD.is_file(),'requires the explicitly frozen F12 candidate; not a product pass')
class NativeAuthenticationDistributionTests(unittest.TestCase):
    def copy(self):
        temporary=tempfile.TemporaryDirectory(prefix='f1201-negative-',dir=APP.parent.parent)
        self.addCleanup(temporary.cleanup)
        target=Path(temporary.name)/'application';shutil.copytree(APP,target)
        return target

    def verify(self,path=APP,pin=None):
        expected=pin or json.loads(RECORD.read_text('utf-8'))['application']['manifestSha256']
        args=['powershell.exe','-NoProfile','-NonInteractive','-ExecutionPolicy','Bypass','-File',str(ROOT/'tools/windows/Test-ServerDistribution.ps1'),'-ManifestPath',str(path/'manifest.json'),'-ExpectedManifestSha256',expected,'-ServerPath',str(path/'server'),'-FrontendPath',str(path/'frontend')]
        result=subprocess.run(args,capture_output=True,encoding='utf-8-sig',timeout=60)
        self.assertFalse(result.stderr,result.stderr)
        report=json.loads(result.stdout);self.assertEqual(result.returncode,report['exitCode'])
        return report

    def test_real_new_candidate_is_accepted(self):
        report=self.verify();self.assertEqual(report['code'],'artifacts_verified')
        self.assertEqual((report['schema'],report['serverFiles'],report['frontendFiles'],report['verifiedFiles']),(48,58,18,76))

    def test_wrong_external_digest_is_rejected(self):
        self.assertEqual(self.verify(pin='0'*64)['code'],'manifest_untrusted')

    def test_changed_manifest_cannot_authorize_itself(self):
        path=self.copy();p=path/'manifest.json';data=json.loads(p.read_text('utf-8'));data['sourceStatus']='Synthetic altered';p.write_text(json.dumps(data),'utf-8')
        self.assertEqual(self.verify(path,hashlib.sha256(p.read_bytes()).hexdigest())['code'],'manifest_distribution_unsupported')

    def test_crossed_profile_with_new_own_digest_is_rejected(self):
        path=self.copy();p=path/'manifest.json';data=json.loads(p.read_text('utf-8'));data['profileId']='schema48-admin-data-01';p.write_text(json.dumps(data),'utf-8')
        self.assertEqual(self.verify(path,hashlib.sha256(p.read_bytes()).hexdigest())['code'],'manifest_distribution_unsupported')

    def test_missing_sql48_is_rejected(self):
        path=self.copy();(path/'server/database/048-mfa-loss-startup.sql').unlink()
        self.assertEqual(self.verify(path)['code'],'distribution_files_missing')

    def test_changed_dll_is_rejected(self):
        path=self.copy();p=path/'server/RackClick.Server.dll';p.write_bytes(p.read_bytes()+b'synthetic alteration')
        self.assertEqual(self.verify(path)['code'],'artifact_hash_mismatch')

    def test_changed_frontend_is_rejected(self):
        path=self.copy();p=path/'frontend/app.js';p.write_bytes(p.read_bytes()+b'synthetic alteration')
        self.assertEqual(self.verify(path)['code'],'artifact_hash_mismatch')

    def test_extra_apphost_is_rejected(self):
        path=self.copy();(path/'server/RackClick.Server.exe').write_bytes(b'synthetic extra')
        self.assertEqual(self.verify(path)['code'],'distribution_files_extra')

    def test_old20_application_remains_accepted(self):
        path=ROOT/'.local/distribution48/admin-data-01'
        self.assertTrue(path.is_dir(),'Historical artifact required for this comparison')
        self.assertEqual(self.verify(path,'f7b971f31dd5f424dbce35c9c18a4c6c75c8968f31d10c5df8bbfe215e5b8a53')['code'],'artifacts_verified')

if __name__=='__main__':unittest.main()
