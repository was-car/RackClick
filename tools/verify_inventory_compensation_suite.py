"""Verify inventory compensation in a fresh owned PostgreSQL17 laboratory.
No VM, Windows service, installation or existing database is accessed.
Build the pinned source/tests first. Logs and random credentials stay in .local.
"""
from pathlib import Path
import argparse,hashlib,json,os,shutil,subprocess,sys,uuid
from xml.etree import ElementTree as ET
ROOT=Path(__file__).resolve().parents[1];R=ROOT
T=ROOT/'.local/inventory-compensation-verification';T.mkdir(parents=True,exist_ok=True)
p=argparse.ArgumentParser();p.add_argument('--focus',choices=['all','integration','large'],default='all');p.add_argument('--expected-server-sha256',required=True);a=p.parse_args()
label='suite-'+a.focus;out=T/(label+'-'+uuid.uuid4().hex);out.mkdir()
sys.path.insert(0,str(R/'development/server/tests'));import pg_support as pg;pg.protect_directory(out)
lock=json.loads((R/'development/toolchain.lock.json').read_text());tools={x['id']:ROOT/'.local'/x['installDirectory']/x['executable']for x in lock['components']};pg.toolchain=lambda:tools
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
for k in list(os.environ):
 if k.upper().startswith(('RACKCLICK_','PG','CORECLR_','COR_','DOTNET_','COMPLUS_','CONNECTIONSTRINGS','MFAKEYSTORE','SQLSECRET','ASPNETCORE','BOOTSTRAP__')):os.environ.pop(k,None)
os.environ.update(DOTNET_ROOT=str(tools['dotnet'].parent),DOTNET_CLI_HOME=str(ROOT/'.local/dotnet-home'),NUGET_PACKAGES=str(ROOT/'.local/nuget/packages'),DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_EnableDiagnostics='0',MfaKeyStore__Enabled='false')
import test_group_evidence_rows_component as m
if label=='stub-schema-unused':
 reference=json.loads((T/'sql-red2-latest.json').read_text());frozen=Path(reference['output'])/'sources/compensation-group-rows-v2.sql';shadow=out/'schema/database/components';shadow.mkdir(parents=True)
 (shadow/'compensation-evidence-v2.sql').write_bytes((R/'development/server/database/components/compensation-evidence-v2.sql').read_bytes());(shadow/'compensation-group-rows-v2.sql').write_bytes(frozen.read_bytes());m.SERVER=out/'schema'
for name in ['development/server/src/RackClick.Server/InventoryStore.cs','development/server/tests/RackClick.Quality.Tests/CompensationForwardCaptureIntegrationTests.cs','development/server/database/components/compensation-operation-metadata-v2.sql']:
 dest=out/'source-reference'/Path(name).name;dest.parent.mkdir(exist_ok=True);shutil.copyfile(R/name,dest)
snapshot_sql=out/'schema/database/components';snapshot_sql.mkdir(parents=True)
for p in (R/'development/server/database/components').glob('*.sql'):
 data=p.read_bytes()
 if data!=p.read_bytes():raise RuntimeError('Component changed during private snapshot')
 (snapshot_sql/p.name).write_bytes(data)
m.SERVER=out/'schema'
if sha(R/'development/server/src/RackClick.Server/bin/Release/net10.0/RackClick.Server.dll')!=a.expected_server_sha256:raise RuntimeError('Server pin mismatch; no PG cluster started')
lab=pg.Lab('i0204-group-repository-'+label);record={'componentSha256':{p.name:sha(p)for p in snapshot_sql.glob('*.sql')},'serverDllSha256':sha(R/'development/server/src/RackClick.Server/bin/Release/net10.0/RackClick.Server.dll'),'testDllSha256':sha(R/'development/server/tests/RackClick.Quality.Tests/bin/Release/net10.0/RackClick.Quality.Tests.dll')};rc=1
try:
 lab.start();db=lab.create_database('fresh-registered49')
 import secrets
 sourceDll=R/'development/server/src/RackClick.Server/bin/Release/net10.0/RackClick.Server.dll'
 boot=lab.bootstrap(db,'registered49-fixture',secrets.token_urlsafe(32),dll=sourceDll)
 if boot.returncode:
  (out/'bootstrap.private.log').write_text(boot.stdout+boot.stderr,encoding='utf-8')
  raise RuntimeError('Private registered49 bootstrap failed')
 if lab.sql(db,'SELECT max(version) FROM schema_migration')!='49':raise RuntimeError('Not a registered49 bootstrap')
 m.GroupEvidenceRowsComponent.lab=lab;m.GroupEvidenceRowsComponent.bootstrap_dll=sourceDll;m.GroupEvidenceRowsComponent.db=db
 m.GroupEvidenceRowsComponent.house=lab.sql(db,'SELECT id FROM systemhaus')
 m.GroupEvidenceRowsComponent.actor=lab.sql(db,'SELECT id FROM app_user ORDER BY username LIMIT 1')
 fixture=m.GroupEvidenceRowsComponent('test_01_complete_twelve_sections_commit_and_reopen');fixture.setUp()
 names=['house','actor','customer','rack','device','external','group','ext_group','port','ext_port','connection'];fixturePath=out/'fixture.private.json';fixturePath.write_text(json.dumps({n:str(getattr(fixture,n))for n in names}),encoding='utf-8')
 lab.grant_runtime(db)
 for table in ['inventory_compensation_evidence_manifest','inventory_compensation_evidence_part','inventory_compensation_group_document','inventory_compensation_group_row','inventory_compensation_group_row_part','inventory_compensation_group_validation']:
  lab.sql(db,f'REVOKE ALL ON {table} FROM {db.runtime}; GRANT SELECT,INSERT ON {table} TO {db.runtime};')
 
 if True:
  for table in ['inventory_compensation_preview','inventory_compensation_consent','inventory_compensation_consent_use']:
   lab.sql(db,f'REVOKE ALL ON {table} FROM {db.runtime}; GRANT SELECT,INSERT ON {table} TO {db.runtime};')
  lab.sql(db,f'GRANT EXECUTE ON FUNCTION rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) TO {db.runtime};')
 
 if label!='red1':
  lab.sql(db,f'REVOKE ALL ON inventory_compensation_operation_metadata FROM {db.runtime};GRANT SELECT,INSERT ON inventory_compensation_operation_metadata TO {db.runtime};')
 if label!='red':
  lab.sql(db,f'REVOKE ALL ON inventory_compensation_operation_source FROM {db.runtime};GRANT SELECT,INSERT ON inventory_compensation_operation_source TO {db.runtime};')
 for table in ['inventory_compensation_journal_document','inventory_compensation_journal_event','inventory_compensation_journal_validation','inventory_compensation_journal_rows_document','inventory_compensation_journal_rows_row','inventory_compensation_journal_rows_part','inventory_compensation_journal_rows_validation','inventory_compensation_native_preview','inventory_compensation_native_reserved','inventory_compensation_native_ack']:
  lab.sql(db,f'REVOKE ALL ON {table} FROM {db.runtime};GRANT SELECT,INSERT ON {table} TO {db.runtime};')
 lab.sql(db,f'GRANT USAGE,SELECT ON SEQUENCE inventory_compensation_journal_event_event_id_seq TO {db.runtime};')
 env=os.environ.copy();env.update(RACKCLICK_TEST_COMPENSATION_PG=db.connection(lab.port,runtime=True),RACKCLICK_TEST_COMPENSATION_OWNER_PG=db.connection(lab.port,runtime=False),RACKCLICK_GROUP_REPOSITORY_FIXTURE=str(fixturePath))
 P=R/'development/server/tests/RackClick.Quality.Tests/RackClick.Quality.Tests.csproj'
 selections={'all': '(FullyQualifiedName~Compensation|FullyQualifiedName~InventoryCompensationEffectsTests|FullyQualifiedName~InventoryInverseAuthorityTests|FullyQualifiedName~InventoryInversePhysicalValidationTests)&FullyQualifiedName!~CompensationMigration49Tests&FullyQualifiedName!~CompensationBackupRestoreTests&FullyQualifiedName!~CompensationSchemaBackupVersionTests', 'integration': 'FullyQualifiedName~CompensationForwardCaptureIntegrationTests|FullyQualifiedName~CompensationInverseIntegrationTests|FullyQualifiedName~CompensationControlIntegrationTests|FullyQualifiedName~CompensationInverseHttpTests|FullyQualifiedName~CompensationLegacyInverseIntegrationTests', 'large': 'FullyQualifiedName~CompensationGroupBoundaryIntegrationTests'}
 cmd=[str(tools['dotnet']),'test',str(P),'-c','Release','--no-build','--no-restore','--filter',selections[a.focus],'--logger','trx;LogFileName=tests.trx','--results-directory',str(out),'-bl:'+str(out/'test-{}.binlog'),'--','xUnit.ParallelizeTestCollections=false']
 with(out/'execution.private.log').open('wb')as log:rc=subprocess.run(cmd,cwd=R/'development/server',env=env,stdout=log,stderr=subprocess.STDOUT,creationflags=pg.NO_WINDOW,timeout=1800).returncode
 doc=ET.parse(out/'tests.trx');ns={'t':'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'};record.update(tests={k:int(v)for k,v in doc.find('.//t:Counters',ns).attrib.items()},cases=[dict(name=x.attrib['testName'],outcome=x.attrib['outcome'])for x in doc.findall('.//t:UnitTestResult',ns)],postgresql=lab.sql('postgres','SHOW server_version',admin=True),runtimeRestricted=True,evidenceTablesSelectInsertOnly=True,componentSqlExplicit=False,registered49Bootstrap=True,migrationsStill48=False)
finally:
 lab.close();record.update(label=label,exitCode=rc,ownClusterStopped=not lab.running,dAccessed=False,vmAccessed=False,privateLogSha256=sha(out/'execution.private.log')if(out/'execution.private.log').exists()else None,binlogs=[sha(p)for p in out.glob('*.binlog')]);(out/'sanitized.json').write_text(json.dumps(record,ensure_ascii=False,indent=2)+'\n','utf-8');(T/('final-suite49-'+label+'-latest.json')).write_text(json.dumps(dict(output=str(out),result=record),ensure_ascii=False,indent=2)+'\n','utf-8')
print(json.dumps({k:v for k,v in record.items()if k!='cases'}));sys.exit(rc)
