"""Execute production48 grant generators against a fresh DB; direct runtime login."""
from pathlib import Path
import hashlib,json,os,secrets,subprocess,sys,uuid
T=Path(__file__).resolve().parent;ROOT=T.parents[1];R=ROOT/'.local/github-installable-20261112/worktree';C=ROOT/'.local/f1201-20261116/candidate'
sys.path.insert(0,str(R/'development/server/tests'));import pg_support as pg
lock=json.loads((R/'development/toolchain.lock.json').read_text('utf-8-sig'));tools={x['id']:ROOT/'.local'/x['installDirectory']/x['executable']for x in lock['components']};pg.toolchain=lambda:tools
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def write(p,v):p.write_text(json.dumps(v,ensure_ascii=False,indent=2)+'\n','utf-8')
out=T/('runtime-'+uuid.uuid4().hex);out.mkdir();suffix=uuid.uuid4().hex;database='rc_db_'+suffix;owner='rc_owner_'+suffix;runtime='rc_runtime_'+suffix
profile=R/'tools/windows/RackClick.Instance.ps1';profile_pin=sha(profile)
script=out/'grants.ps1';script.write_text("$ErrorActionPreference='Stop'\n. '"+str(profile)+"'\n$bad=$false;try{$null=Get-InstanceRuntimeGrantsSql -Runtime 'bad;DROP ROLE postgres' -Schema 48}catch{$bad=$_.Exception.Message-ceq'runtime_role_invalid'}\n@{runtimeRejected=$bad;grants=(Get-InstanceRuntimeGrantsSql -Runtime '"+runtime+"' -Schema 48);missingRights=(Get-InstanceMissingTableRightsSql -Runtime '"+runtime+"' -Owner '"+owner+"' -Schema 48);psVersion=$PSVersionTable.PSVersion.ToString()}|ConvertTo-Json -Compress",'ascii')
with (out/'generator.private.log').open('wb')as log:
 result=subprocess.run([r'C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe','-NoProfile','-NonInteractive','-ExecutionPolicy','Bypass','-File',str(script)],cwd=R,capture_output=True,creationflags=pg.NO_WINDOW,timeout=45);log.write(result.stderr)
assert result.returncode==0,'production_generator_failed';generated=json.loads(result.stdout.decode('utf-8-sig'));assert generated['runtimeRejected'];write(out/'generated.private.json',generated)
lab=pg.Lab('f1204-runtime');denied=[
 ('create_table','CREATE TABLE public.f1204_forbidden(id int)'),('alter_table','ALTER TABLE public.customer ADD COLUMN f1204_forbidden int'),
 ('create_schema','CREATE SCHEMA f1204_forbidden'),('create_temp','CREATE TEMP TABLE f1204_forbidden(id int)'),
 ('create_role','CREATE ROLE f1204_forbidden'),('drop_table','DROP TABLE public.customer'),
 ('write_catalog','UPDATE public.hardware_definition SET profile_key=profile_key WHERE false'),('truncate_catalog','TRUNCATE public.hardware_definition'),
 ('write_witness','DELETE FROM public.app_mfa_rotation_witness WHERE false'),
 ('read_private_archive','SELECT * FROM rackclick_private.mfa_loss_factor_archive LIMIT 0'),('read_password_catalog','SELECT rolpassword FROM pg_catalog.pg_authid LIMIT 0')]
try:
 lab.start();folder=lab.directory/database;folder.mkdir();owner_password=secrets.token_urlsafe(32);runtime_password=secrets.token_urlsafe(32)
 lab.sql('postgres',f'CREATE ROLE {owner} LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS PASSWORD {pg.literal(owner_password)};CREATE ROLE {runtime} LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS PASSWORD {pg.literal(runtime_password)};',sensitive=True)
 lab.sql('postgres',f'CREATE DATABASE {database} OWNER {owner} TEMPLATE template0 ENCODING \'UTF8\';');lab.sql(database,f'REVOKE ALL ON DATABASE {database} FROM PUBLIC;GRANT CONNECT ON DATABASE {database} TO {runtime}',admin=True)
 db=pg.Database(database,owner,owner_password,runtime,runtime_password,folder);(folder/'owner.pgpass').write_text(f'127.0.0.1:{lab.port}:{database}:{owner}:{owner_password}\n','utf-8');(folder/'runtime.pgpass').write_text(f'127.0.0.1:{lab.port}:{database}:{runtime}:{runtime_password}\n','utf-8')
 dll=C/'application/server/RackClick.Server.dll';assert sha(dll)=='768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf'
 assert lab.bootstrap(db,'f1204-runtime-admin',secrets.token_urlsafe(32),dll=dll).returncode==0
 lab.sql(db,generated['grants']);assert lab.sql(db,generated['missingRights'])=='0'
 assert lab.sql(db,'SELECT max(version) FROM schema_migration')=='48'
 env=lab.environment();env['PGPASSFILE']=str(folder/'runtime.pgpass')
 def direct(sql):
  done=subprocess.run([str(lab.pg_bin/'psql.exe'),'-X','-w','-v','ON_ERROR_STOP=1','-h','127.0.0.1','-p',str(lab.port),'-U',runtime,'-d',database,'-At'],input=sql,text=True,encoding='utf-8',capture_output=True,env=env,creationflags=pg.NO_WINDOW,timeout=30)
  if done.returncode:(out/'direct-error.private.log').write_text(done.stderr,'utf-8');raise RuntimeError('direct_runtime_probe_failed')
  return done.stdout.strip()
 metadata=json.loads(direct("SELECT json_build_object('notOwner',current_user<>pg_get_userbyid(d.datdba),'noCreateDb',NOT r.rolcreatedb,'noCreateRole',NOT r.rolcreaterole,'noSuper',NOT r.rolsuper,'noReplication',NOT r.rolreplication,'noBypassRls',NOT r.rolbypassrls,'noSchemaCreate',NOT has_schema_privilege(current_user,'public','CREATE'),'noDbCreate',NOT has_database_privilege(current_user,current_database(),'CREATE'),'noTemp',NOT has_database_privilege(current_user,current_database(),'TEMP'),'canRead',has_table_privilege(current_user,'public.customer','SELECT')) FROM pg_roles r CROSS JOIN pg_database d WHERE r.rolname=current_user AND d.datname=current_database()"));assert all(metadata.values())
 privileges=json.loads(direct("SELECT json_agg(json_build_object('table',c.relname,'select',has_table_privilege(current_user,c.oid,'SELECT'),'insert',has_table_privilege(current_user,c.oid,'INSERT'),'update',has_table_privilege(current_user,c.oid,'UPDATE'),'delete',has_table_privilege(current_user,c.oid,'DELETE'),'truncate',has_table_privilege(current_user,c.oid,'TRUNCATE'),'trigger',has_table_privilege(current_user,c.oid,'TRIGGER'),'references',has_table_privilege(current_user,c.oid,'REFERENCES')) ORDER BY c.relname) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND c.relkind IN ('r','p','v')"))
 protected=['hardware_definition','hardware_mount_slot','hardware_group_template','hardware_passthrough','hardware_connector_template','hardware_profile_extension','hardware_group_extension','app_mfa_rotation_witness','app_mfa_loss_startup_witness'];mapping={x['table']:x for x in privileges}
 for table in protected:assert mapping[table]['select'] and not any(mapping[table][x]for x in ['insert','update','delete','truncate','trigger','references'])
 assert all(all(x[k]for k in ['select','insert','update','delete'])for x in privileges if x['table']not in protected)
 for name,sql in denied:direct("BEGIN;DO $$ BEGIN BEGIN "+sql+";RAISE EXCEPTION 'f1204 unexpected permission';EXCEPTION WHEN insufficient_privilege THEN NULL;END;END $$;ROLLBACK;")
 write(out/'privileges-sanitized.json',privileges)
finally:lab.close()
assert sha(profile)==profile_pin
record=dict(schemaVersion=1,result='PASS',directRuntimeLogin=True,postgresql='17.11',schemaVersionApplied=48,productionGrantGeneratorSha256=profile_pin,powerShellVersion=generated['psVersion'],invalidIdentifierRejected=True,individuallyCheckedProtectedTables=protected,publicRelationsChecked=len(privileges),privilegeChecks=metadata,ddlAndRestrictedAccessDenied=[x[0]for x in denied],expectedSqlState='42501',missingRightsCount=0,ownClusterStopped=not lab.running,vmAccessed=False,dAccessed=False,productSourceChanged=False)
write(out/'result-sanitized.json',record);write(T/'runtime-latest.json',dict(output=str(out),result=record));print(json.dumps(record))
