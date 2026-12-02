"""I05: current Click-Click/reconnection/two GUI actors, isolated PG17/schema49.

No product changes, builds, previous labs, installed QA or VM access. Raw rows,
credentials, tracebacks and browser HTTP details remain private under .local.
"""
import argparse,hashlib,json,sys,time,uuid
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/windows'))
import pg_support as pg
from windows_job import run_isolated
from test_i03_faces_gui import configure
from test_i03_group_role_matrix import MatrixLab
from test_inventory_movement_gui import fixture as seed,durable,project_by_id

def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def atomic(lab,db):
 tables=['customer','operation','audit_event',*durable(lab,db)]
 return {t:lab.sql(db,f"SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]') FROM {t} t")for t in tables}

def fixture(lab,db,dll,scenario):
 ids,password=seed(lab,db,dll);house=lab.sql(db,'SELECT id FROM systemhaus')
 ids.update({k:str(uuid.uuid4())for k in ['site','building','room','dose','final','gd','ge','foreignRack','foreignDevice','foreignGroup','foreignPort','occupied']})
 q=[f"INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES('{ids['site']}','{house}','{ids['customer']}','I05 Site');",
 f"INSERT INTO inventory_building(id,systemhaus_id,customer_id,site_id,name) VALUES('{ids['building']}','{house}','{ids['customer']}','{ids['site']}','I05 Building');",
 f"INSERT INTO inventory_room(id,systemhaus_id,customer_id,building_id,name) VALUES('{ids['room']}','{house}','{ids['customer']}','{ids['building']}','I05 Room');"]
 for key,kind in [('dose','dose'),('final','endDevice')]:
  group=ids['gd'if key=='dose'else'ge'];q.append(f"INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,room_id,name,size_u,sort_order,properties)VALUES('{ids[key]}','{house}','{ids['customer']}','{kind}','{ids['room']}','I05 {key}',NULL,0,'{{}}');")
  q.append(f"INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order)VALUES('{group}','{house}','{ids['customer']}','{ids[key]}','rj45','Room RJ45','R',0);")
  for n in range(1,5):
   k=('d'if key=='dose'else'e')+str(n);ids[k]=str(uuid.uuid4());status='reserved'if k in ['d3','d4']else'free';q.append(f"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,face,properties)VALUES('{ids[k]}','{house}','{ids['customer']}','{ids[key]}','{group}','rj45',{n},{n-1},'I05 room {k}','{status}',false,'front','{{}}');")
 for key in ['a','b','c']:
  for n in range(3,13):
   k=key+str(n);ids[k]=str(uuid.uuid4());status='disabled'if k=='c3'else'faulty'if k=='c4'else'reserved'if k in ['a6','b6','c5','c6']else'free'
   face='rear'if n==10 and key in ['a','b']else'front'
   q.append(f"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,face,properties)VALUES('{ids[k]}','{house}','{ids['customer']}','{ids[key]}','{ids['g'+key]}','rj45',{n},{n-1},'I05 {k}','{status}',false,'{face}','{{}}');")
 q += [f"INSERT INTO inventory_connection(id,systemhaus_id,customer_id,note,color,patch,properties)VALUES('{ids['occupied']}','{house}','{ids['customer']}','Occupied neighbour','#112233','planned','{{}}');",
       f"INSERT INTO inventory_connection_endpoint VALUES('{house}','{ids['customer']}','{ids['occupied']}',0,'{ids['pc']}'),('{house}','{ids['customer']}','{ids['occupied']}',1,'{ids['pc2']}');",
       f"INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,size_u,location,properties)VALUES('{ids['foreignRack']}','{house}','{ids['other']}','Foreign I05 rack',12,'','{{}}');",
       f"INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order,properties)VALUES('{ids['foreignDevice']}','{house}','{ids['other']}','rackEquipment','{ids['foreignRack']}','Foreign I05 device',1,0,'{{}}');",
       f"INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order)VALUES('{ids['foreignGroup']}','{house}','{ids['other']}','{ids['foreignDevice']}','rj45','Foreign','F',0);",
       f"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,face,properties)VALUES('{ids['foreignPort']}','{house}','{ids['other']}','{ids['foreignDevice']}','{ids['foreignGroup']}','rj45',1,0,'Foreign port','free',false,'front','{{}}');"]
 # Two independent non-global editors, scoped to the current customer only.
 for key,name in [('techOne','i05-technician-a'),('techTwo','i05-technician-b')]:
  ids[key]=str(uuid.uuid4());group=str(uuid.uuid4())
  q += [f"INSERT INTO app_user(id,systemhaus_id,username,password_hash)SELECT '{ids[key]}',systemhaus_id,'{name}',password_hash FROM app_user WHERE username='move-admin';",
        f"INSERT INTO user_group VALUES('{group}','{house}','{name}');",
        f"INSERT INTO user_group_member VALUES('{house}','{ids[key]}','{group}');"]
  for capability,customer in [('systemhaus.read','NULL'),('inventory.read',pg.literal(ids['customer'])),('inventory.edit',pg.literal(ids['customer']))]:
   q.append(f"INSERT INTO permission_grant VALUES('{uuid.uuid4()}','{house}','{group}','{capability}',{customer},NULL);")
 ids['scenario']=scenario;lab.sql(db,'BEGIN;'+''.join(q)+'COMMIT;',sensitive=True)
 return ids,password

def main():
 p=argparse.ArgumentParser();p.add_argument('--workspace',type=Path,required=True);p.add_argument('--candidate',type=Path,required=True);p.add_argument('--output',type=Path,required=True);p.add_argument('--scenario',choices=['matrix','reconnect','race'],required=True);a=p.parse_args()
 c=a.candidate.resolve(strict=True);c.relative_to(ROOT/'.local');a.output=a.output.resolve();a.output.relative_to(ROOT/'.local');a.output.mkdir(parents=True,exist_ok=False);pg.protect_directory(a.output)
 manifest=json.loads((c/'CANDIDATE.json').read_text('utf-8'));assert manifest['schema']==49
 assert manifest['serverSha256']=='92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d'
 assert manifest['frontendSha256']=='5294fd87a263ec700a4901466535070f270b0db943f69997a62985cb128f4c0e'
 for r in manifest['files']:assert sha(c/r['path'])==r['sha256']
 dll=c/'server/RackClick.Server.dll';tools=configure(a.workspace.resolve(strict=True),a.output,dll)
 lab=MatrixLab('i05-'+a.scenario);tick=time.monotonic();record=dict(result='FAIL',scenario=a.scenario,schema=49,serverSha256=sha(dll),frontendSha256=sha(c/'frontend/app.js'),fixtureCreatedBy='SQL synthetic; connection actions through real Edge GUI, specified setup/negative API calls separate',dAccessed=False,vmAccessed=False,buildExecuted=False)
 try:
  with lab:
   db=lab.create_database(a.scenario);ids,password=fixture(lab,db,dll,a.scenario);lab.grant_runtime(db)
   before=durable(lab,db);op=int(lab.sql(db,'SELECT count(*) FROM operation'));audit=int(lab.sql(db,'SELECT count(*) FROM audit_event'))
   server=lab.start_server(db,dll=dll,frontend=c/'frontend');env=lab.environment();env.update(RACKCLICK_TEST_ORIGIN=server.origin,RACKCLICK_TEST_USERNAME='i05-technician-a',RACKCLICK_TEST_PASSWORD=password,RACKCLICK_TEST_OUTPUT=str(a.output),RACKCLICK_FIXTURE=json.dumps(ids))
   browser=ROOT/'development/frontend/tests/browser-i05-connections.mjs'
   with(a.output/'browser.private.log').open('wb')as log:done=run_isolated([str(tools['node']),str(browser)],env=env,cwd=ROOT/'development/frontend',stdout=log,stderr=log,timeout=240)
   assert done.returncode==0,'Browser failed; see retained private output'
   expected=json.loads((a.output/'expected-project.json').read_text('utf-8'));observed=json.loads((a.output/'observations.json').read_text('utf-8'))
   assert int(lab.sql(db,'SELECT count(*) FROM operation'))==op+observed['commits']
   assert int(lab.sql(db,'SELECT count(*) FROM audit_event'))==audit+observed['commits']
   after=durable(lab,db)
   for table in before:
    if table not in ['inventory_connection','inventory_connection_endpoint','inventory_port']:assert before[table]==after[table],table
   allowed={ids['a8']}if a.scenario=='matrix'else{ids['pa']}if a.scenario=='reconnect'else set()
   expected_ports=json.loads(json.dumps(before['inventory_port']))
   for row in expected_ports:
    if row['id']in allowed:row['status']='disabled'if a.scenario=='matrix'else'reserved'
   assert expected_ports==after['inventory_port']
   # Negatives for actual client boundary and every blocked target, using the
   # exact current cable and revision. Check all public rows, operation/audit.
   client=pg.Client(server);assert client.login('i05-technician-a',password).status==200;client.actor_id=ids['techOne'];neg=[]
   for target in ['foreignPort','c3','c4']:
    state=atomic(lab,db);headers={'If-Match':'"'+str(expected['revision'])+'"','Idempotency-Key':str(uuid.uuid4()),'X-RackClick-Actor':ids['techOne']}
    response=client.request('POST',f"/api/v1/customers/{ids['customer']}/commands",{'type':'connections.reconnect','payload':{'connectionId':ids['cable'],'keepPortId':ids['pa'],'newPortId':ids[target],'confirmedReservedPortIds':[ids['pa']]if a.scenario=='reconnect'else[]}},headers)
    error=response.json().get('error');assert (response.status,error)==((404,'not_found')if target=='foreignPort'else(409,'port_blocked')),(response.status,error);assert atomic(lab,db)==state;neg.append(dict(target=target,http=response.status,error=error,allPublicRowsExact=True))
   if a.scenario=='matrix':
    state=atomic(lab,db);response=client.request('POST',f"/api/v1/customers/{ids['customer']}/commands",{'type':'connections.create','payload':{'fromPortId':ids['a8'],'toPortId':ids['c11']}},{'If-Match':'"'+str(expected['revision'])+'"','Idempotency-Key':str(uuid.uuid4()),'X-RackClick-Actor':ids['techOne']})
    assert(response.status,response.json().get('error'))==(409,'port_blocked');assert atomic(lab,db)==state;neg.append(dict(target='disabled_origin',http=409,error='port_blocked',allPublicRowsExact=True))
   server.close();server=lab.start_server(db,dll=dll,frontend=c/'frontend');reader=pg.Client(server);assert reader.login('i05-technician-b',password).status==200
   response=reader.request('GET',f"/api/v1/customers/{ids['customer']}/project");assert response.status==200 and project_by_id(response.json())==project_by_id(expected)
   assert durable(lab,db)==after
   record.update(result='PASS',postgresql=lab.sql('postgres','SHOW server_version'),commits=observed['commits'],observations=observed,nineInventoryTablesCompared=True,operationAuditExactlyOnce=True,apiNegatives=neg,secondAccountRestartPersistence=True)
 except Exception as error:
  import traceback
  (a.output/'failure.private.log').write_text(traceback.format_exc(),'utf-8');record['failureType']=type(error).__name__
 finally:
  for r in manifest['files']:assert sha(c/r['path'])==r['sha256']
  record.update(candidateUnchanged=True,labStopped=not lab.running,serversStopped=all(s.process.poll()is not None for s in lab.servers),seconds=round(time.monotonic()-tick,3),sourcePins={str(p.relative_to(ROOT)).replace('\\','/'):sha(p)for p in [Path(__file__),ROOT/'development/frontend/tests/browser-i05-connections.mjs']})
  (a.output/'result.json').write_text(json.dumps(record,ensure_ascii=False,indent=2)+'\n','utf-8')
 print(json.dumps({k:v for k,v in record.items()if k not in ['observations']},ensure_ascii=False));return 0 if record['result']=='PASS'and record['labStopped']and record['serversStopped']else 1
if __name__=='__main__':raise SystemExit(main())
