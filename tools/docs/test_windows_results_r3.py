import importlib.util,unittest
from pathlib import Path
spec=importlib.util.spec_from_file_location('winref',Path(__file__).with_name('extract_windows_manual.py'));m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
class WindowsResultSemantics(unittest.TestCase):
 @classmethod
 def setUpClass(cls):cls.data=m.build()
 def action(self,key):return next(x for x in self.data['actions']if x['id']==key)
 def test_opening_export_does_not_claim_postboot_verification(self):
  e=self.action('installed.export');self.assertNotIn('postboot_verified',e['result']['en']);self.assertIn('export_complete',e['result']['en'])
 def test_cancelled_export_is_not_success_even_with_exit_zero(self):
  e=self.action('backup.export-folder');self.assertIn('success=false',e['result']['en']);self.assertIn('export_cancelled',e['result']['en'])
 def test_export_result_mentions_late_receipt_uncertainty(self):
  e=self.action('backup.export-folder');self.assertIn('receipt',e['result']['en'].lower());self.assertIn('alone',e['result']['en'].lower())
 def test_browser_open_is_not_postboot_verification(self):self.assertNotIn('postboot_verified',self.action('installed.open')['result']['en'])
 def test_child_export_can_also_fail(self):self.assertIn('export_failed',self.action('installed.export')['result']['en'])
 def test_cancellation_does_not_require_administrative_receipt(self):self.assertIn('no administrative receipt',self.action('installed.export')['result']['en'].lower())
if __name__=='__main__':unittest.main()
