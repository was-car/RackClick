"""Pure checks for the schema52 source preview; never starts PostgreSQL or Edge."""
import importlib.util
import json
import os
from pathlib import Path
import tempfile
import subprocess
import unittest
from types import SimpleNamespace
from unittest.mock import patch

ROOT=Path(__file__).resolve().parents[2]
ENTRY=ROOT/'tools/start_demo50.py'
spec=importlib.util.spec_from_file_location('source_demo50',ENTRY) if ENTRY.exists() else None
demo=importlib.util.module_from_spec(spec) if spec else None
if spec:spec.loader.exec_module(demo)


class PreviewTests(unittest.TestCase):
    def api(self):
        self.assertIsNotNone(demo,'A schema52 source-demo50 entrypoint must exist')
        return demo

    def fixture(self,root):
        d=self.api()
        for folder in ('development/server/database','development/frontend','development/hardware','development/examples/demo50-trilingual03','tools','reference'):
            (root/folder).mkdir(parents=True,exist_ok=True)
        for n in range(1,53):(root/'development/server/database'/f'{n:03}-fixture.sql').write_text('-- fixture\n')
        (root/'global.json').write_text('{}');(root/'development/toolchain.lock.json').write_text('{}')
        (root/'tools/start_demo50.py').write_text('# synthetic launcher\n');(root/'reference'/d.REFERENCE).write_text('synthetic reference')
        source={p.relative_to(root).as_posix():d.digest(p) for p in root.rglob('*') if p.is_file()}
        build=root/'.local/source-demo50/builds'/('a'*32);build.mkdir(parents=True)
        for name in d.expected_output_paths(root):
            p=build/name;p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(('fixture '+name).encode())
        receipt={'kind':'RackClickSourceDemo50Build','schemaVersion':1,'schema':52,
                 'files':{n:d.digest(build/n) for n in d.expected_output_paths(root)},'sourceFiles':source}
        (build/'BUILD.json').write_text(json.dumps(receipt))
        return build,receipt

    def add_pinned_input(self,root,name='tools/build_fixture.py',contents=b'# pinned build input\n',include=None):
        d=self.api();base=root/'development/server/src/RackClick.Server';base.mkdir(parents=True,exist_ok=True)
        path=root/name;path.parent.mkdir(parents=True,exist_ok=True);path.write_bytes(contents)
        value=include if include is not None else '$(MSBuildThisFileDirectory)../../../../'+name
        xml='<Project><ItemGroup><Input Include="'+value+'"><ExpectedHash>'+d.digest(path)+'</ExpectedHash></Input></ItemGroup></Project>'
        (base/'Fixture.Generated.targets').write_text(xml)
        return path

    def test_build_inputs_include_the_exact_xml_pinned_tools(self):
        d=self.api();self.assertTrue(hasattr(d,'source_inputs'),'Source selection must include XML-pinned build inputs')
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp);self.fixture(root);file=self.add_pinned_input(root)
            inputs=d.source_inputs(root)
            self.assertEqual(inputs['tools/build_fixture.py'],d.digest(file))
            self.assertNotIn('.local/source-demo50/builds/'+'a'*32+'/BUILD.json',inputs)

    def test_modified_pinned_tool_is_rejected_before_copy_or_build(self):
        d=self.api();self.assertTrue(hasattr(d,'source_inputs'))
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp);self.fixture(root);file=self.add_pinned_input(root);file.write_bytes(b'changed after pin')
            with self.assertRaisesRegex(RuntimeError,'pinned_input'):d.source_inputs(root)

    def test_xml_cannot_pin_private_or_external_paths(self):
        d=self.api();self.assertTrue(hasattr(d,'source_inputs'))
        for name in ('.local/private.json','../outside.json'):
            with self.subTest(name=name),tempfile.TemporaryDirectory() as tmp:
                root=Path(tmp)/'repository';root.mkdir();self.fixture(root);self.add_pinned_input(root,name)
                with self.assertRaisesRegex(RuntimeError,'pinned_input'):d.source_inputs(root)

    def test_source_manifest_requires_the_complete_current_input_set(self):
        d=self.api()
        for change in ('remove','add'):
            with self.subTest(change=change),tempfile.TemporaryDirectory() as tmp:
                root=Path(tmp);build,receipt=self.fixture(root)
                if change=='remove':
                    receipt['sourceFiles'].pop('development/server/database/001-fixture.sql');(build/'BUILD.json').write_text(json.dumps(receipt))
                else:(root/'development/server/NewFeature.cs').write_text('// new compiled source\n')
                with self.assertRaisesRegex(RuntimeError,'source_changed'):d.validate_build(build,root)

    def test_exact_complete_profile_has_80_files_and_52_sql(self):
        d=self.api()
        with tempfile.TemporaryDirectory() as tmp:
            build,_=self.fixture(Path(tmp));names=d.expected_output_paths(Path(tmp))
            self.assertEqual(len(names),80)
            self.assertEqual(sum(n.startswith('server/database/') for n in names),52)
            self.assertIn('server/RackClick.Server.exe',names)
            self.assertEqual(d.validate_build(build,Path(tmp))['schema'],52)

    def test_schema51_sources_cannot_produce_a_current_preview(self):
        d=self.api()
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp);self.fixture(root)
            (root/'development/server/database/052-fixture.sql').unlink()
            with self.assertRaisesRegex(RuntimeError,'source_schema52_required'):
                d.expected_output_paths(root)

    def test_missing_and_modified_output_are_rejected_before_lab(self):
        d=self.api()
        for action in ('modified','missing'):
            with self.subTest(action=action),tempfile.TemporaryDirectory() as tmp:
                root=Path(tmp);build,_=self.fixture(root);file=build/'server/RackClick.Server.dll'
                file.write_bytes(b'changed') if action=='modified' else file.unlink()
                with self.assertRaisesRegex(RuntimeError,'build_changed'):d.validate_build(build,root)

    def test_extra_output_is_not_adopted_even_when_manifest_authorizes_it(self):
        d=self.api()
        for declared in (False,True):
            with self.subTest(declared=declared),tempfile.TemporaryDirectory() as tmp:
                root=Path(tmp);build,receipt=self.fixture(root);file=build/'server/foreign.dll';file.write_bytes(b'foreign')
                if declared:
                    receipt['files']['server/foreign.dll']=d.digest(file);(build/'BUILD.json').write_text(json.dumps(receipt))
                with self.assertRaisesRegex(RuntimeError,'build_layout'):d.validate_build(build,root)

    def test_no_traversal_absolute_or_backslash_manifest_paths(self):
        d=self.api()
        for path in ('../outside.dll','C:/outside.dll','server\\outside.dll','/outside.dll','server/../outside.dll'):
            with self.subTest(path=path),tempfile.TemporaryDirectory() as tmp:
                root=Path(tmp);build,receipt=self.fixture(root);receipt['files'][path]='0'*64;(build/'BUILD.json').write_text(json.dumps(receipt))
                with self.assertRaisesRegex(RuntimeError,'build_layout'):d.validate_build(build,root)

    def test_build_outside_owned_cache_is_refused(self):
        d=self.api()
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp);build,_=self.fixture(root)
            with self.assertRaisesRegex(RuntimeError,'build_location'):d.validate_build(build,root/'different')

    def test_modified_source_rejects_stale_build(self):
        d=self.api()
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp);build,_=self.fixture(root);(root/'global.json').write_text('{"changed":true}')
            with self.assertRaisesRegex(RuntimeError,'source_changed'):d.validate_build(build,root)

    def test_manifest_cannot_select_private_or_unrelated_source_files(self):
        d=self.api()
        for name in ('.local/private.json','docs/unrelated.md','../private.json','development/frontend/node_modules/private.json'):
            with self.subTest(name=name),tempfile.TemporaryDirectory() as tmp:
                root=Path(tmp);build,receipt=self.fixture(root);receipt['sourceFiles'][name]='0'*64
                (build/'BUILD.json').write_text(json.dumps(receipt))
                with self.assertRaisesRegex(RuntimeError,'build_layout'):d.validate_build(build,root)

    def test_manifest_schema_and_top_level_contract_are_closed(self):
        d=self.api()
        for key,value in (('schema',51),('schema',48),('schemaVersion',999),('kind','other'),('unexpected',True)):
            with self.subTest(key=key),tempfile.TemporaryDirectory() as tmp:
                root=Path(tmp);build,receipt=self.fixture(root);receipt[key]=value;(build/'BUILD.json').write_text(json.dumps(receipt))
                with self.assertRaisesRegex(RuntimeError,'build_manifest'):d.validate_build(build,root)

    def test_manifest_digest_fields_are_lowercase_sha256(self):
        d=self.api()
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp);build,receipt=self.fixture(root);receipt['files']['server/Npgsql.dll']='no digest';(build/'BUILD.json').write_text(json.dumps(receipt))
            with self.assertRaisesRegex(RuntimeError,'build_manifest'):d.validate_build(build,root)

    def test_inherited_settings_cannot_enable_mfa_or_redirect_database(self):
        d=self.api();original=dict(os.environ)
        injected={'MfaKeyStore__Enabled':'true','MfaKeyStore__InstancesRoot':'external','ConnectionStrings__RackClick':'external',
                  'DOTNET_STARTUP_HOOKS':'external','CORECLR_ENABLE_PROFILING':'1','COR_PROFILER':'external',
                  'COMPlus_EnableDiagnostics':'1','ASPNETCORE_URLS':'https://external','PublicOrigin':'https://external',
                  'DevelopmentLoopbackHttp':'false','RACKCLICK_TEST_PASSWORD':'not inherited','PGPASSFILE':'external','NODE_OPTIONS':'--inspect'}
        with patch.dict(os.environ,injected):
            child=d.environment({'dotnet':Path('C:/fixed/dotnet.exe'),'node':Path('C:/fixed/node.exe')},ROOT)
            self.assertEqual(child['MfaKeyStore__Enabled'],'false');self.assertEqual(child['DOTNET_EnableDiagnostics'],'0')
            for name in injected:
                if name!='MfaKeyStore__Enabled':self.assertNotIn(name,child)
        self.assertEqual(dict(os.environ),original)

    def test_elevation_and_unsupported_platform_are_rejected(self):
        d=self.api()
        for system,machine,elevated in (('posix','AMD64',False),('nt','x86',False),('nt','AMD64',True)):
            with self.subTest(system=system,machine=machine,elevated=elevated):
                with self.assertRaises(RuntimeError):d.require_platform(system,machine,elevated,(3,12))
        d.require_platform('nt','AMD64',False,(3,12))

    def test_manual_port_55018_and_non_loopback_are_refused(self):
        d=self.api()
        for origin in ('http://127.0.0.1:55018','https://example.com','http://192.168.1.2:51000','http://user@127.0.0.1:51000','http://127.0.0.1:51000/path'):
            with self.subTest(origin=origin):
                with self.assertRaisesRegex(RuntimeError,'origin'):d.validate_origin(origin)
        d.validate_origin('http://127.0.0.1:51001')

    def test_excluded_pg_port_stops_before_constructing_a_lab(self):
        d=self.api();self.assertTrue(hasattr(d,'preview_ports'))
        original=lambda:55018;pg=SimpleNamespace(free_port=original);calls=[]
        with self.assertRaisesRegex(RuntimeError,'excluded_port'):
            with d.preview_ports(pg):calls.append('lab would be constructed')
        self.assertEqual(calls,[]);self.assertIs(pg.free_port,original)

    def test_excluded_http_port_stops_before_launch_and_restores_selector(self):
        d=self.api();self.assertTrue(hasattr(d,'preview_ports'))
        values=iter((51001,55018));original=lambda:next(values);pg=SimpleNamespace(free_port=original);calls=[]
        with self.assertRaisesRegex(RuntimeError,'excluded_port'):
            with d.preview_ports(pg):
                self.assertEqual(pg.free_port(),51001)
                pg.free_port();calls.append('HTTP child would be launched')
        self.assertEqual(calls,[]);self.assertIs(pg.free_port,original)

    def test_safe_port_selection_stays_scoped_to_the_preview(self):
        d=self.api();self.assertTrue(hasattr(d,'preview_ports'))
        values=iter((51001,51002));original=lambda:next(values);pg=SimpleNamespace(free_port=original)
        with d.preview_ports(pg):self.assertEqual((pg.free_port(),pg.free_port()),(51001,51002))
        self.assertIs(pg.free_port,original)

    def test_expected_counts_are_fixed_inventory_not_accounts(self):
        d=self.api();self.assertEqual(d.EXPECTED,{'customers':50,'sites':66,'buildings':88,'rooms':226,'racks':180,'devices':1563,'portGroups':2869,'ports':20665,'connections':2207})

    def test_wrong_demo_count_cannot_be_reported_as_success(self):
        d=self.api();value=dict(d.EXPECTED);value['ports']-=1
        with self.assertRaisesRegex(RuntimeError,'count'):d.validate_counts(value)
        d.validate_counts(dict(d.EXPECTED))

    def test_failed_or_uncertain_load_is_never_retried(self):
        d=self.api()
        class Fake:
            calls=0
            def request(self,*args,**kwargs):
                self.calls+=1
                raise TimeoutError('synthetic timeout')
        with tempfile.TemporaryDirectory() as tmp:
            client=Fake()
            with self.assertRaisesRegex(RuntimeError,'uncertain'):d.apply_demo50(client,'11111111-1111-1111-1111-111111111111',1,Path(tmp))
            self.assertEqual(client.calls,1)
            state=json.loads((Path(tmp)/'demo50-intent.private.json').read_text())
            self.assertEqual(state['state'],'uncertain');self.assertNotIn('password',state);self.assertNotIn('connectionString',state)

    def test_load_uses_original_intent_headers_and_exact_confirmation(self):
        d=self.api()
        class Response:
            status=200
            def json(self):return {'kind':'inventoryData','action':'demo50','requestId':self.key,'operationId':'22222222-2222-2222-2222-222222222222','systemhausRevision':2,'counts':dict(d.EXPECTED)}
        class Fake:
            calls=[]
            def request(self,method,path,body,headers):
                self.calls.append((method,path,body,headers));r=Response();r.key=headers['Idempotency-Key'];return r
        with tempfile.TemporaryDirectory() as tmp:
            client=Fake();receipt=d.apply_demo50(client,'11111111-1111-1111-1111-111111111111',1,Path(tmp))
            self.assertEqual(len(client.calls),1);method,path,body,headers=client.calls[0]
            self.assertEqual((method,path,body),('POST','/api/v1/admin/inventory-data/demo50',{'confirmation':'LOAD DEMO50'}))
            self.assertEqual(headers['If-Match'],'"1"');self.assertEqual(headers['X-RackClick-Actor'],'11111111-1111-1111-1111-111111111111')
            self.assertEqual(receipt['requestId'],headers['Idempotency-Key'])

    def test_reparse_build_and_source_are_rejected_when_supported(self):
        d=self.api()
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp);build,_=self.fixture(root);link=build/'frontend/link';target=root/'target';target.mkdir()
            try:link.symlink_to(target,target_is_directory=True)
            except OSError:
                if os.name!='nt':raise
                result=subprocess.run(['cmd.exe','/d','/c','mklink','/J',str(link),str(target)],capture_output=True,creationflags=subprocess.CREATE_NO_WINDOW)
                self.assertEqual(result.returncode,0,'A synthetic junction must be created to exercise the reparse check')
            with self.assertRaisesRegex(RuntimeError,'reparse'):d.validate_build(build,root)

    def test_redirected_lab_parent_is_rejected_before_loading_fixture_helpers(self):
        d=self.api()
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp);build,_=self.fixture(root);target=root/'target';target.mkdir();link=root/'.local/labs'
            try:link.symlink_to(target,target_is_directory=True)
            except OSError:
                if os.name!='nt':raise
                result=subprocess.run(['cmd.exe','/d','/c','mklink','/J',str(link),str(target)],capture_output=True,creationflags=subprocess.CREATE_NO_WINDOW)
                self.assertEqual(result.returncode,0)
            with patch.object(d,'_support',side_effect=AssertionError('Fixture must not be loaded')):
                with self.assertRaisesRegex(RuntimeError,'reparse'):d.start(True,build,root)


if __name__=='__main__':unittest.main()
