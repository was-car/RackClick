"""Pure launch-order probe. No process, socket, database or credentials used."""
from pathlib import Path
import importlib.util,os,tempfile,types,unittest
from unittest.mock import patch

entry=Path(os.environ['RACKCLICK_REVIEW_DEMO_ENTRY'])
spec=importlib.util.spec_from_file_location('review_source_demo51_port',entry)
demo=importlib.util.module_from_spec(spec);spec.loader.exec_module(demo)

class PortBoundaryReview(unittest.TestCase):
    def test_http_55018_is_rejected_or_reselected_before_any_child_launch(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp);build=root/'build';build.mkdir();owned=root/'owned';owned.mkdir()
            ports=iter([61000,55018,61001,61002,61003]);launches=[];closed=[]
            pg=types.SimpleNamespace()
            def choose_port():return next(ports)
            pg.free_port=choose_port
            class Lab:
                def __init__(self,label):self.port=pg.free_port();self.directory=owned
                def start(self):pass
                def create_database(self,label):return types.SimpleNamespace(directory=owned,name='fixture')
                def bootstrap(self,*args,**kwargs):return types.SimpleNamespace(returncode=0,stdout='',stderr='')
                def sql(self,*args,**kwargs):return '51|51'
                def grant_runtime(self,*args):pass
                def start_server(self,*args,**kwargs):
                    # Mirror the helper's order: choose a port, then Popen.
                    selected=pg.free_port();launches.append(selected)
                    raise RuntimeError('stop_after_simulated_child_launch')
                def close(self):closed.append(True)
            with patch.object(demo,'selected_build',return_value=build),patch.object(demo,'_tools',return_value={}),patch.object(demo,'_support',return_value=(pg,Lab)):
                with self.assertRaises(RuntimeError):demo.start(smoke=True,root=root)
            self.assertNotIn(55018,launches,'Excluded HTTP port reached the simulated child launch before validation')
            self.assertIs(pg.free_port,choose_port,'Any process-local port override must be restored')
            self.assertEqual(closed,[True])

if __name__=='__main__':unittest.main()
