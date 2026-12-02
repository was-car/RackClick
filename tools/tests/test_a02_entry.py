"""Pure dispatch/identity controls; never starts PostgreSQL or opens prior QA."""
import copy,importlib.util,json,sys,tempfile,types,unittest
from pathlib import Path
from unittest.mock import patch
ROOT=Path(__file__).resolve().parents[2]
def entry():
 spec=importlib.util.spec_from_file_location('a02_dispatch_under_test',ROOT/'tools/windows/Qa-A02.py');m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m);return m

class EntryTests(unittest.TestCase):
 def test_open_argument_orders_cannot_dispatch_the_legacy_qa_open(self):
  for args in [['open'],['open','--profile','manual'],['--profile','manual','open']]:
   with self.subTest(args=args),tempfile.TemporaryDirectory(prefix='a02-dispatch-') as name:
    m=entry();seen=[];directory=Path(name);cfg={}
    base=types.SimpleNamespace(protect_directory=lambda p:None,ready=lambda d,c:True,main=lambda:seen.append('legacy'))
    with patch.object(m,'bind_base',return_value=base),patch.object(m,'HOME',directory),patch.object(m,'load',return_value=(directory,cfg)),patch.object(m,'open_qa',side_effect=lambda d,c:seen.append('own')),patch.object(sys,'argv',['Qa-A02.py',*args]):m.main()
    self.assertEqual(seen,['own'])
 def test_own_home_rejects_another_qa_namespace(self):
  m=entry()
  with patch.object(m,'HOME',m.ROOT/'.local/qa-i07-7780'):
   with self.assertRaises(RuntimeError):m.home_identity()
 def test_safe_directory_rejects_foreign_or_root_paths(self):
  m=entry()
  for path in [m.ROOT,m.ROOT/'.local/labs/manual-qa-i07-00000000000000000000000000000000',m.ROOT/'.local/qa-wascar']:
   with self.assertRaises(RuntimeError):m.safe_directory(path)

if __name__=='__main__':unittest.main()
