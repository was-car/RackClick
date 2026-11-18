"""Bounded existing negative suites. New labs only; exact candidate44, no builds/VM."""
from pathlib import Path
import argparse,hashlib,importlib,json,os,subprocess,sys,unittest,uuid,xml.etree.ElementTree as ET
T=Path(__file__).resolve().parent;ROOT=T.parents[1];R=ROOT/'.local/github-installable-20261112/worktree';C=ROOT/'.local/f1201-20261116/candidate'
sys.path.insert(0,str(R/'development/server/tests'));import pg_support as pg
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def write(p,v):p.write_text(json.dumps(v,ensure_ascii=False,indent=2)+'\n','utf-8')
lock=json.loads((R/'development/toolchain.lock.json').read_text('utf-8-sig'));toolchain={x['id']:ROOT/'.local'/x['installDirectory']/x['executable']for x in lock['components']};pg.toolchain=lambda:toolchain
pg.DEFAULT_DLL=C/'application/server/RackClick.Server.dll';assert sha(pg.DEFAULT_DLL)=='768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf'
a=argparse.ArgumentParser();a.add_argument('mode',choices=['python','quality','browser','node']);args=a.parse_args();out=T/(args.mode+'-'+uuid.uuid4().hex);out.mkdir()
baseline=[]
for p in [C/'application/manifest.json',pg.DEFAULT_DLL,*sorted((C/'application/server/database').glob('*.sql'))]:baseline.append(dict(path=str(p.relative_to(ROOT)),sha256=sha(p)))
write(out/'inputs-before.json',baseline)
env=os.environ.copy()
for k in list(env):
 if k.startswith(('RACKCLICK_','PG','CORECLR_','COR_','DOTNET_','COMPlus_','ConnectionStrings','MfaKeyStore','SqlSecret','ASPNETCORE')):env.pop(k,None)
env.update(DOTNET_ROOT=str(toolchain['dotnet'].parent),DOTNET_CLI_HOME=str(R/'.local/dotnet-home'),DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_EnableDiagnostics='0',MfaKeyStore__Enabled='false')
# Keep the historical helpers' process environment explicit too.
os.environ.update(env);os.environ['MfaKeyStore__Enabled']='false'
lab=None;rc=1;record={}
if args.mode=='python':
 selection={
 'test_postgres.FoundationPostgres':['test_customer_isolation_direct_and_group_union_read_write','test_group_membership_revocation_immediate_without_logout','test_no_membership_me_empty_and_all_customer_reads_filtered','test_csrf_valid_session_missing_foreign_correct_and_origin','test_login_malformed_json_unicode_rejected_without_session','test_runtime_role_separate_minimum_privileges_no_ddl','test_me_effective_permissions_only_readable_customers_and_own_sources','test_original_actor_guard_prevents_cross_identity_retry'],
 'test_inventory_postgres.InventoryPostgres':['test_customer_scopes_read_write_and_group_revocation','test_cross_customer_parent_and_placement_rejected','test_connections_cross_customer_port_rejected','test_cancel_requires_current_scope_capability_actor_and_csrf'],
 'test_inventory_read_views.InventoryReadViewsPostgres':['test_search_unicode_homonyms_input_readonly','test_groups_scope_and_foreign_customer'],
 'test_inventory_reports.InventoryReportsPostgres':['test_csv_ports_connections_unicode_formulas_exact_bytes','test_revocation_expiry_and_generic_bypass'],
 'test_inventory_printable_reports.InventoryPrintableReportsPostgres':['test_printable_three_kinds_unicode_context_csp_identity','test_printable_authorization_revocation_expiry_generic_guards'],
 'test_inventory_rack_svg.InventoryRackSvgPostgres':['test_01_faces_unicode_identities_passive_geometry','test_03_authorization_revocation_expiry_and_generic_guards'],
 'test_rc9_excel_reports.Rc9ExcelPostgres':['test_projection_literal_source_groups_intra_cross_room_and_office_fixture','test_permissions_scope_other_actor_formats_and_generic_denials'],
 'test_private_device_templates.PrivateDeviceTemplatesPostgres':['test_03_scope_roles_validation_csrf_revocation_and_expiry'],
 'test_shared_device_templates.SharedDeviceTemplatesPostgres':['test_02_role_union_customer_groups_isolation_csrf_closed_contract'],
 'test_admin_users.AdminPostgres':['test_admin_replay_password_and_audit_no_secrets','test_admin_groups_require_global_permission_and_revocation']}
 lab=pg.Lab('f1204-routes');suite=unittest.TestSuite()
 for qualified,names in selection.items():
  module,klass=qualified.rsplit('.',1);m=importlib.import_module(module);cls=getattr(m,klass);cls.lab=lab;cls.dll=pg.DEFAULT_DLL;cls.frontend=C/'application/frontend';cls.evidence=out
  for name in names:assert hasattr(cls,name);suite.addTest(cls(name))
 from test_postgres import EvidenceResult
 try:
  lab.start()
  with (out/'execution.private.log').open('w',encoding='utf-8')as log:result=unittest.TextTestRunner(stream=log,verbosity=2,resultclass=EvidenceResult).run(suite)
  rc=0 if result.wasSuccessful()else 1;record=dict(testsRun=result.testsRun,failures=len(result.failures),errors=len(result.errors),skipped=len(result.skipped),cases=result.records,selection=selection)
 finally:lab.close()
elif args.mode=='quality':
 build=json.loads((ROOT/'.local/f1202-20261116/quality-build-latest.json').read_text('utf-8'))['result'];quality=Path(build['qualityPath']);assert sha(quality)=='a5458f81e343c90efa5c47276d291974b5b1a6d536dc41a681a864af121872fc' and sha(quality.parent/'RackClick.Server.dll')==sha(pg.DEFAULT_DLL)
 selector='FullyQualifiedName~HttpSecurityHeadersTests|FullyQualifiedName~InventoryDataAdministrationTests'
 lab=pg.Lab('f1204-quality')
 try:
  lab.start();env['RACKCLICK_TEST_PG_ADMIN']=f'Host=127.0.0.1;Port={lab.port};Database=postgres;Username={lab.admin};Password={lab.admin_password};SSL Mode=Disable;Timeout=5;Command Timeout=15'
  command=[str(toolchain['dotnet']),'vstest',str(quality),'/TestCaseFilter:'+selector,'/Logger:trx;LogFileName=result.trx','/ResultsDirectory:'+str(out)]
  with (out/'execution.private.log').open('wb')as log:rc=subprocess.run(command,cwd=R,env=env,stdout=log,stderr=subprocess.STDOUT,creationflags=pg.NO_WINDOW,timeout=600).returncode
 finally:lab.close()
 ns={'t':'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'};trx=ET.parse(out/'result.trx');record=dict(counters=trx.find('.//t:Counters',ns).attrib,cases=[dict(name=x.attrib['testName'],outcome=x.attrib['outcome'])for x in trx.findall('.//t:UnitTestResult',ns)],qualitySha256=sha(quality),trxSha256=sha(out/'result.trx'))
elif args.mode=='node':
 files=['inventory-reports.test.mjs','inventory-print-reports.test.mjs','inventory-rack-svg.test.mjs','inventory-spreadsheet-reports.test.mjs','inventory-rc9-excel-reports.test.mjs','foundation-auth-scope.test.mjs']
 with (out/'execution.private.log').open('wb')as log:rc=subprocess.run([str(toolchain['node']),'--test','--test-reporter=tap',*[str(R/'development/frontend/tests'/x)for x in files]],cwd=R/'development/frontend',env=env,stdout=log,stderr=subprocess.STDOUT,creationflags=pg.NO_WINDOW,timeout=240).returncode
 text=(out/'execution.private.log').read_text('utf-8');record=dict(files=files,tail=text.splitlines()[-12:])
else:
 m=importlib.import_module('test_inventory_rack_svg_gui');m.toolchain=lambda:toolchain
 sys.argv=[str(R/'development/server/tests/test_inventory_rack_svg_gui.py'),'--dll',str(pg.DEFAULT_DLL),'--frontend',str(C/'application/frontend'),'--output',str(out/'browser')]
 with (out/'execution.private.log').open('w',encoding='utf-8')as log:
  from contextlib import redirect_stdout,redirect_stderr
  with redirect_stdout(log),redirect_stderr(log):rc=m.main()
 record=json.loads((out/'browser/fixture.json').read_text('utf-8')) if (out/'browser/fixture.json').exists() else dict(browserReportMissing=True)
unchanged=all(sha(ROOT/x['path'])==x['sha256']for x in baseline);assert unchanged
record.update(mode=args.mode,exitCode=rc,inputsUnchanged=unchanged,serverSha256=sha(pg.DEFAULT_DLL),frontendSha256=sha(C/'application/frontend/app.js'),ownClusterStopped=not lab.running if lab else record.get('labStopped',True),vmAccessed=False,dAccessed=False,buildPerformed=False,transport='local development HTTP/in-memory; TLS reused from46')
write(out/'result-sanitized.json',record);write(T/(args.mode+'-latest.json'),dict(output=str(out),result=record));print(json.dumps({k:v for k,v in record.items()if k not in ['selection','cases','inputs','sourceHashes','serverHashes','frontendHashes','tail']}));sys.exit(rc)
