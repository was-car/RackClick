"""S08/S09/S25 on the pinned I04 candidate; synthetic independent clients only."""
import argparse,hashlib,json,sys,time,uuid
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'development/server/tests'))
sys.path.insert(0,str(ROOT/'tools/windows'))
import pg_support as pg
from windows_job import run_isolated
from test_i03_faces_gui import configure
from test_i03_group_role_matrix import MatrixLab
from test_inventory_movement_gui import fixture as seed,durable,project_by_id
from test_inventory_duplicate_gui import atomic_state

def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def auth_rows(lab,db):
 return{t:lab.sql(db,f"SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]') FROM {t} t")for t in ['user_group','user_group_member','permission_grant','customer_group','customer_group_member']}

def main():
 p=argparse.ArgumentParser();p.add_argument('--workspace',type=Path,required=True);p.add_argument('--candidate',type=Path,required=True);p.add_argument('--output',type=Path,required=True);a=p.parse_args()
 candidate=a.candidate.resolve(strict=True);candidate.relative_to(ROOT/'.local');a.output.resolve().relative_to(ROOT/'.local');a.output.mkdir(parents=True,exist_ok=False);pg.protect_directory(a.output)
 manifest=json.loads((candidate/'CANDIDATE.json').read_text('utf-8'));assert manifest['schema']==49
 for r in manifest['files']:assert sha(candidate/r['path'])==r['sha256']
 dll=candidate/'server/RackClick.Server.dll';tools=configure(a.workspace.resolve(strict=True),a.output,dll)
 lab=MatrixLab('i04-customer-identity');record=dict(result='FAIL',schema=49,serverSha256=sha(dll),frontendSha256=sha(candidate/'frontend/app.js'),fixtureCreatedBy='SQL synthetic two clients; rename/switch/selection through real EdgeGUI',dAccessed=False,vmAccessed=False,buildExecuted=False)
 tick=time.monotonic()
 try:
  with lab:
   db=lab.create_database('customerIdentity');ids,password=seed(lab,db,dll)
   ids.update({k:str(uuid.uuid4())for k in ['otherRack','otherDevice','otherGroup','otherPort','otherPort2']})
   ids.update(originalName='Northwind Synthetic <img data-i04-customer="name"> Ω',renamedName='Northwind Renamed <img data-i04-customer="name"> 東京',otherPortLabel='B-only port Ω')
   house=lab.sql(db,'SELECT id FROM systemhaus')
   lab.sql(db,f"""BEGIN;
    UPDATE customer SET name={pg.literal(ids['originalName'])};
    INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,size_u,location,properties)VALUES('{ids['otherRack']}','{house}','{ids['other']}','B only rack',12,'B literal','{{}}');
    INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order,properties)VALUES('{ids['otherDevice']}','{house}','{ids['other']}','rackEquipment','{ids['otherRack']}','B only device',1,0,'{{}}');
    INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order)VALUES('{ids['otherGroup']}','{house}','{ids['other']}','{ids['otherDevice']}','rj45','B only group','B',0);
    INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,face,properties)VALUES
    ('{ids['otherPort']}','{house}','{ids['other']}','{ids['otherDevice']}','{ids['otherGroup']}','rj45',1,0,{pg.literal(ids['otherPortLabel'])},'free',false,'front','{{}}'),
    ('{ids['otherPort2']}','{house}','{ids['other']}','{ids['otherDevice']}','{ids['otherGroup']}','rj45',2,1,'B port2','free',false,'front','{{}}');COMMIT;""",sensitive=True)
   lab.grant_runtime(db);before=durable(lab,db);auth=auth_rows(lab,db)
   before_customers=json.loads(lab.sql(db,"SELECT jsonb_agg(to_jsonb(c) ORDER BY id) FROM customer c"))
   operation_count=int(lab.sql(db,'SELECT count(*) FROM operation'));audit_count=int(lab.sql(db,'SELECT count(*) FROM audit_event'))
   server=lab.start_server(db,dll=dll,frontend=candidate/'frontend')
   env=lab.environment();env.update(RACKCLICK_TEST_ORIGIN=server.origin,RACKCLICK_TEST_USERNAME='move-admin',RACKCLICK_TEST_PASSWORD=password,RACKCLICK_TEST_OUTPUT=str(a.output),RACKCLICK_FIXTURE=json.dumps(ids))
   with(a.output/'browser.private.log').open('wb')as log:done=run_isolated([str(tools['node']),str(ROOT/'development/frontend/tests/browser-i04-customer-identity.mjs')],env=env,cwd=ROOT/'development/frontend',stdout=log,stderr=log,timeout=240)
   record['browserExitCode']=done.returncode;assert done.returncode==0,'Browser failed; private evidence retained'
   assert durable(lab,db)==before and auth_rows(lab,db)==auth
   expected=json.loads((a.output/'expected-projects.json').read_text('utf-8'))
   after_customers=json.loads(lab.sql(db,"SELECT jsonb_agg(to_jsonb(c) ORDER BY id) FROM customer c"));wanted=json.loads(json.dumps(before_customers))
   for row in wanted:
    if row['id']==ids['customer']:row['name']=ids['renamedName'];row['revision']+=1
   assert after_customers==wanted
   assert int(lab.sql(db,'SELECT count(*) FROM operation'))==operation_count+1
   assert int(lab.sql(db,'SELECT count(*) FROM audit_event'))==audit_count+1
   assert lab.sql(db,"SELECT count(*) FROM audit_event WHERE action='customer.rename'")=='1'
   reader=pg.Client(server);assert reader.login('move-reader',password).status==200
   visible=reader.request('GET','/api/v1/customers');assert visible.status==200 and{r['id']for r in visible.json()}=={ids['customer']}
   measured=[]
   for id_,status in [(ids['customer'],403),(ids['other'],404)]:
    state=atomic_state(lab,db);grants=auth_rows(lab,db);response=reader.request('PUT',f'/api/v1/customers/{id_}',{'name':'Must remain rejected'},{'If-Match':'"'+str(expected['a']['revision']if id_==ids['customer']else expected['b']['revision'])+'"','Idempotency-Key':str(uuid.uuid4()),'X-RackClick-Actor':ids['reader']})
    assert response.status==status,(response.status,status)
    assert atomic_state(lab,db)==state and auth_rows(lab,db)==grants
    measured.append(dict(status=status,unchanged=True))
   server.close();server=lab.start_server(db,dll=dll,frontend=candidate/'frontend');second=pg.Client(server);assert second.login('move-second',password).status==200
   for key,id_ in [('a',ids['customer']),('b',ids['other'])]:
    response=second.request('GET',f'/api/v1/customers/{id_}/project');assert response.status==200 and project_by_id(response.json())==project_by_id(expected[key])
   assert durable(lab,db)==before and auth_rows(lab,db)==auth
   record.update(result='PASS',postgresql=lab.sql('postgres','SHOW server_version'),homonymousClients=2,customerRenameGuiCommits=1,customerRowsExact=True,nineInventoryTablesExact=True,authorizationFiveTablesExact=True,permissionNegatives=measured,processRestartPersistence=True)
 except Exception as error:
  import traceback
  (a.output/'failure.private.log').write_text(traceback.format_exc(),'utf-8');record['failureType']=type(error).__name__
 finally:
  record.update(labStopped=not lab.running,serversStopped=all(s.process.poll()is not None for s in lab.servers),seconds=round(time.monotonic()-tick,3))
  for r in manifest['files']:assert sha(candidate/r['path'])==r['sha256']
  record['candidateUnchanged']=True;(a.output/'result.json').write_text(json.dumps(record,ensure_ascii=False,indent=2)+'\n','utf-8')
 print(json.dumps(record,ensure_ascii=False));return 0 if record['result']=='PASS'and record['labStopped']and record['serversStopped']else 1

if __name__=='__main__':raise SystemExit(main())
