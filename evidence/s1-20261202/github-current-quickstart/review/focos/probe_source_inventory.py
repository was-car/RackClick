"""Independent, pure manifest/source inventory negatives. No build, PG or UI."""
from pathlib import Path
import hashlib,importlib.util,json,os,tempfile,unittest

entry=Path(os.environ['RACKCLICK_REVIEW_DEMO_ENTRY'])
spec=importlib.util.spec_from_file_location('review_source_demo51',entry)
demo=importlib.util.module_from_spec(spec);spec.loader.exec_module(demo)

class SourceSetReview(unittest.TestCase):
    def fixture(self,root):
        for folder in ('development/server/database','development/frontend/src','development/hardware','development/examples/demo50-trilingual03','tools','reference'):
            (root/folder).mkdir(parents=True,exist_ok=True)
        for n in range(1,52):(root/'development/server/database'/f'{n:03}-fixture.sql').write_text('-- fixture\n')
        fixed={'global.json':'{}','development/toolchain.lock.json':'{}','tools/start_demo50.py':'# fixture\n','reference/'+demo.REFERENCE:'fixture reference'}
        variable={'development/server/Review.cs':'// original\n','development/frontend/src/review.ts':'// original\n','development/hardware/review.json':'{}','development/examples/demo50-trilingual03/review.json':'{}'}
        for name,value in (fixed|variable).items():(root/name).write_text(value,'utf-8')
        source={p.relative_to(root).as_posix():demo.digest(p) for p in root.rglob('*') if p.is_file()}
        build=root/'.local/source-demo50/builds'/('a'*32);build.mkdir(parents=True)
        for name in demo.expected_output_paths(root):
            path=build/name;path.parent.mkdir(parents=True,exist_ok=True);path.write_bytes(('fixture '+name).encode())
        manifest={'kind':'RackClickSourceDemo50Build','schemaVersion':1,'schema':51,'files':{name:demo.digest(build/name) for name in demo.expected_output_paths(root)},'sourceFiles':source}
        (build/'BUILD.json').write_text(json.dumps(manifest),'utf-8')
        demo.validate_build(build,root)
        return build,manifest

    def test_removing_a_source_pin_cannot_hide_a_changed_existing_source(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp);build,manifest=self.fixture(root)
            manifest['sourceFiles'].pop('development/server/Review.cs')
            (root/'development/server/Review.cs').write_text('// changed after build\n','utf-8')
            (build/'BUILD.json').write_text(json.dumps(manifest),'utf-8')
            with self.assertRaises(RuntimeError):demo.validate_build(build,root)

    def test_a_new_compiled_source_is_detected_before_reusing_an_old_build(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp);build,_=self.fixture(root)
            (root/'development/server/NewFeature.cs').write_text('// added after build\n','utf-8')
            with self.assertRaises(RuntimeError):demo.validate_build(build,root)

if __name__=='__main__':unittest.main()
