"""Global populated restore in a NEW disposable PG17/Edge laboratory only.

No installed instance, VM, D, manual55018, default build or credentials are used.
All fixtures, downloaded inventories and diagnostics remain under .local.
"""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import uuid
from pg_support import Lab, Client, protect_directory, toolchain, NO_WINDOW
from test_hardware_mounting_gui import fixture

ROOT=Path(__file__).resolve().parents[3]
COLLECTIONS=('sites','buildings','rooms','racks','devices','portGroups','ports','connections')
COMPENSATION_TABLES=('inventory_compensation_evidence_manifest','inventory_compensation_evidence_part',
 'inventory_compensation_group_document','inventory_compensation_group_row','inventory_compensation_group_row_part','inventory_compensation_group_validation',
 'inventory_compensation_journal_document','inventory_compensation_journal_event','inventory_compensation_journal_validation',
 'inventory_compensation_journal_rows_document','inventory_compensation_journal_rows_row','inventory_compensation_journal_rows_part','inventory_compensation_journal_rows_validation',
 'inventory_compensation_preview','inventory_compensation_consent','inventory_compensation_consent_use',
 'inventory_compensation_native_preview','inventory_compensation_native_reserved','inventory_compensation_native_ack',
 'inventory_compensation_operation_metadata','inventory_compensation_operation_source')
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
def load(p):return json.loads(p.read_text('utf-8-sig'))
def save(p,v):p.write_text(json.dumps(v,ensure_ascii=False,indent=2)+'\n','utf-8')
def main():
 p=argparse.ArgumentParser();p.add_argument('--candidate',type=Path,required=True);p.add_argument('--output',type=Path,required=True);a=p.parse_args()
 candidate=a.candidate.resolve(strict=True);out=a.output.resolve();assert not out.exists() and out.is_relative_to((ROOT/'.local').resolve())
 m=load(candidate/'CANDIDATE.json');assert len(m['files'])==79 and all(sha(candidate/r['path'])==r['sha256'] for r in m['files'])
 out.mkdir(parents=True);protect_directory(out);dll=candidate/'server/RackClick.Server.dll';frontend=candidate/'frontend';lab=Lab('p05-global-gui')
 report=dict(result='FAIL',candidateManifestSha256=sha(candidate/'CANDIDATE.json'),serverSha256=sha(dll),frontendSha256=sha(frontend/'app.js'),vmAccessed=False,dAccessed=False,manual55018Accessed=False)
 try:
  with lab:
   db=lab.create_database('p05-global-restore');ids,password=fixture(lab,db,dll);house=lab.sql(db,'SELECT id FROM systemhaus');absent=str(uuid.uuid4());added=str(uuid.uuid4())
   lab.sql(db,f"""BEGIN;
    INSERT INTO customer(id,systemhaus_id,name,revision) VALUES('{absent}','{house}','Absent client preserved Ω',17);
    INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,size_u) VALUES('{uuid.uuid4()}','{house}','{absent}','Absent rack',24);
    UPDATE inventory_port SET face='rear' WHERE id='{ids['legacyPort2']}';
    UPDATE inventory_device SET properties=properties||jsonb_build_object('rackclickInternalTopologyV1',jsonb_build_object('version',1,'nodes',jsonb_build_array(jsonb_build_object('id','{uuid.uuid4()}','kind','data','name','Passive path Ω','source','manual','ports',jsonb_build_array('{ids['legacyPort']}','{ids['legacyPort2']}'))))) WHERE id='{ids['legacy']}';
    INSERT INTO permission_grant(id,systemhaus_id,user_group_id,capability,customer_id) VALUES('{uuid.uuid4()}','{house}','{ids['readGroup']}','inventory.edit','{ids['customer']}');
    COMMIT;""")
   lab.grant_runtime(db)
   lab.sql(db,f'REVOKE CREATE,TEMPORARY ON DATABASE {db.name} FROM PUBLIC,{db.runtime}; GRANT EXECUTE ON FUNCTION rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) TO {db.runtime}; GRANT USAGE,SELECT ON SEQUENCE inventory_compensation_journal_event_event_id_seq TO {db.runtime};')
   for table in COMPENSATION_TABLES:
    lab.sql(db,f'REVOKE ALL ON TABLE {table} FROM {db.runtime}; GRANT SELECT,INSERT ON TABLE {table} TO {db.runtime};')
    assert lab.sql(db,f"SELECT has_table_privilege('{db.runtime}','{table}','SELECT,INSERT') AND NOT has_table_privilege('{db.runtime}','{table}','UPDATE,DELETE,TRUNCATE,REFERENCES,TRIGGER')")=='t'
   assert lab.sql(db,f"SELECT NOT rol super FROM pg_roles WHERE rolname='{db.runtime}'".replace('rol super','rolsuper'))=='t'
   assert lab.sql(db,f"SELECT NOT has_schema_privilege('{db.runtime}','public','CREATE') AND NOT has_database_privilege('{db.runtime}',current_database(),'CREATE,TEMP')")=='t'
   server=lab.start_server(db,dll=dll,frontend=frontend);assert server.port!=55018
   def account(name):
    c=Client(server);assert c.login(name,password).status==200;return c
   c=account('hardware-admin');actor=c.request('GET','/api/v1/me').json()['user']['id'];key=lambda:str(uuid.uuid4())
   def call(method,path,body=None,revision=None):
    headers={'X-RackClick-Actor':actor}
    if method=='POST':headers.update({'Idempotency-Key':key(),'If-Match':'"'+str(revision)+'"'})
    r=c.request(method,path,body,headers);assert r.status==200,(path,r.status,r.body.decode('utf-8','replace')[:140]);return r.json()
   def project(cid=ids['customer']):return call('GET',f'/api/v1/customers/{cid}/project')
   def command(t,body):return call('POST',f"/api/v1/customers/{ids['customer']}/commands",dict(type=t,payload=body),project()['revision'])
   def create(profile,name,parent=None):
    payload=dict(profileKey=profile,profileVersion='hw-reference-v1',rackId=ids['mixedRack'],name=name)
    if parent:payload.update(mountParentId=parent,mountSlotKey='main')
    command('device.createHardware',payload);return next(d['id'] for d in project()['devices'] if d['name']==name)
   shelf=create('shelf-2u','Restore shelf');firewall=create('desktop-firewall-6','Restore firewall',shelf);switch=create('switch-24','Restore switch');patch=create('patchpanel-24','Restore panel')
   state=project()
   port=lambda d,face,gn:next(p['id'] for p in state['ports'] if p['deviceId']==d and p['face']==face and p['gn']==gn)
   command('connections.create',dict(fromPortId=port(firewall,'front',1),toPortId=port(switch,'front',1),color='#123456',confirmedReservedPortIds=[]))
   house_revision=call('GET','/api/v1/systemhaus')['revision'];backup=call('POST','/api/v1/admin/inventory-data/backup',{},house_revision)
   import base64
   source=json.loads(base64.b64decode(backup['archive']['contentBase64']));assert source['formatVersion']==2 and source['schemaVersion']==51
   source['customers']=[n for n in source['customers'] if n['id']!=absent];source['customers'][0]['name']='Restored company Ω <script>literal</script>'
   source['customers'].append(dict(id=added,name='New backup company',revision=999,inventory={k:[] for k in COLLECTIONS}))
   source_file=out/'source.private.json';save(source_file,source)
   command('rack.update',dict(id=ids['mixedRack'],name='Technical edit after source'))
   snap=call('POST',f'/api/v1/customers/{absent}/snapshots',dict(label='Before global restore'),17)
   def security():
    tables=('app_user','app_mfa_user','app_mfa_factor','app_mfa_challenge','app_mfa_recovery_code','user_group','user_group_member','customer_group','customer_group_member','permission_grant')
    # Hash privately, do not export rows or password/factor/session material.
    rows=[]
    for table in tables:
     exists=lab.sql(db,f"SELECT to_regclass('public.{table}') IS NOT NULL")=='t'
     if exists:rows.append(lab.sql(db,f"SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]'::jsonb)::text FROM {table} t",sensitive=True))
    return hashlib.sha256('\n'.join(rows).encode()).hexdigest()
   sec=security();history=lab.sql(db,"SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY request_id),'[]'::jsonb)::text FROM operation t",sensitive=True)
   sessions=json.loads(lab.sql(db,"SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY id),'[]'::jsonb)::text FROM app_session t",sensitive=True))
   installed_before={cid:project(cid) for cid in (ids['customer'],absent)}
   fixture_path=out/'fixture.private.json';save(fixture_path,dict(disposableGlobalRestore=True,globalArchiveFile=str(source_file),technicianUsername='hardware-reader'))
   # Reset only the new ASP.NET process after fixture setup; no inherited rate window.
   server.close();server=lab.start_server(db,dll=dll,frontend=frontend);assert server.port!=55018
   browser_out=out/'browser';browser_out.mkdir();protect_directory(browser_out);env=lab.environment()
   for k in list(env):
    if k.upper().startswith('RACKCLICK_'):env.pop(k)
   env.update(RACKCLICK_P05_GLOBAL_GUI_APPROVED='1',RACKCLICK_P05_GLOBAL_FIXTURE_PATH=str(fixture_path),RACKCLICK_TEST_ORIGIN=server.origin,RACKCLICK_TEST_USERNAME='hardware-admin',RACKCLICK_TEST_PASSWORD=password,RACKCLICK_TEST_OUTPUT=str(browser_out))
   script=ROOT/'development/frontend/tests/browser-inventory-global-restore-p05.mjs'
   with (out/'browser.private.log').open('wb') as log:
    rc=subprocess.run([str(toolchain()['node']),str(script)],env=env,cwd=ROOT/'development/frontend',stdout=log,stderr=subprocess.STDOUT,timeout=600,creationflags=NO_WINDOW).returncode
   report['browserExitCode']=rc;assert rc==0,'Browser failed; inspect private log, preserve attempt'
   observed=load(browser_out/'global-restore-browser.json');assert observed['result']=='PASS';c=account('hardware-admin');actor=c.request('GET','/api/v1/me').json()['user']['id']
   after={n['id']:project(n['id']) for n in call('GET','/api/v1/customers')};assert security()==sec
   for row in sessions:
    actual=lab.sql(db,f"SELECT to_jsonb(t)::text FROM app_session t WHERE id='{row['id']}'",sensitive=True);assert json.loads(actual)==row
   # Original operation rows remain an immutable subset, not merely a count.
   for row in json.loads(history):
    actual=lab.sql(db,f"SELECT to_jsonb(t)::text FROM operation t WHERE request_id='{row['request_id']}'",sensitive=True);assert json.loads(actual)==row
   for incoming in source['customers']:
    actual=after[incoming['id']]
    for collection in COLLECTIONS:assert sorted(actual[collection],key=lambda n:n['id'])==sorted(incoming['inventory'][collection],key=lambda n:n['id']),collection
   assert all(after[absent][k]==[] for k in COLLECTIONS)
   assert after[ids['customer']]['revision']==installed_before[ids['customer']]['revision']+1 and after[absent]['revision']==18 and after[added]['revision']==1
   assert next(d for d in after[ids['customer']]['devices'] if d['id']==firewall)['mountParentId']==shelf
   assert next(d for d in after[ids['customer']]['devices'] if d['id']==ids['legacy'])['properties']['rackclickInternalTopologyV1']
   # Scoped technical edits after global restore still affect only their customer.
   technician=account('hardware-reader');tid=technician.request('GET','/api/v1/me').json()['user']['id'];before_absent=project(absent)
   response=technician.request('POST',f"/api/v1/customers/{ids['customer']}/commands",dict(type='rack.update',payload=dict(id=ids['mixedRack'],name='Scoped technician edit')),{'X-RackClick-Actor':tid,'Idempotency-Key':key(),'If-Match':'"'+str(after[ids['customer']]['revision'])+'"'})
   assert response.status==200;assert project(absent)==before_absent
   after={n['id']:project(n['id']) for n in call('GET','/api/v1/customers')}
   receipt=call('GET','/api/v1/admin/inventory-data/replacement/operations/'+observed['commitRequestId'])
   server.close();server=lab.start_server(db,dll=dll,frontend=frontend);assert server.port!=55018;c=account('hardware-second');actor=c.request('GET','/api/v1/me').json()['user']['id']
   assert {n['id']:project(n['id']) for n in call('GET','/api/v1/customers')}==after
   # Actor-owned receipt is queried again by its original account after host restart.
   c=account('hardware-admin');actor=c.request('GET','/api/v1/me').json()['user']['id'];assert call('GET','/api/v1/admin/inventory-data/replacement/operations/'+observed['commitRequestId'])==receipt
   report.update(result='PASS',browser=observed,sqlSecurityPreserved=True,preexistingSessionsPreserved=len(sessions),additionalAuthenticatedSessionsExpected=True,compensationTablesSelectInsertOnly=len(COMPENSATION_TABLES),runtimeNoDdlOrTemp=True,historyRowsPreserved=len(json.loads(history)),nativeV2PassiveTopology=True,nativeMountAndCableIdentities=True,scopedTechnicalEditOnlyOwnCustomer=True,aspNetRestartPersistence=True,sourceSha256=sha(source_file),browserScriptSha256=sha(script))
 finally:
  report['ownClusterStopped']=not lab.running;save(out/'RESULTADOS.json',report)
 print(json.dumps({k:v for k,v in report.items() if k!='browser'}))
if __name__=='__main__':main()
