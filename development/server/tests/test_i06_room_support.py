"""I06 room operations, AP/templates and logical occupancy on isolated PG17.

No installed QA/VM/D, historical SQL edits, installations or real credentials. Selected
existing tests keep their original assertions; new cases cover room-only limits.
"""
import argparse,hashlib,json,subprocess,sys,time,unittest,uuid
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
from test_i03_faces_gui import configure
from test_i03_group_role_matrix import MatrixLab
from test_inventory_catalog import InventoryCatalogPostgres
from test_inventory_postgres import InventoryPostgres
from test_private_device_templates import PrivateDeviceTemplatesPostgres
from test_shared_device_templates import SharedDeviceTemplatesPostgres
from test_postgres import EvidenceResult

def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
class RoomSupport(InventoryCatalogPostgres):
 observations=[]
 def test_i06_migration50_preserves49_and_requires_explicit_upgrade(self):
  old=ROOT/'.local/i06-7276-20261201/candidate49';self.assertEqual(sha(old/'server/RackClick.Server.dll'),'92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d')
  db=self.lab.create_database('i06-upgrade49');boot=self.lab.bootstrap(db,'synthetic-migration',self.password,dll=old/'server/RackClick.Server.dll');self.assertEqual(boot.returncode,0)
  def cli(mode):
   env=self.lab.environment();env['ConnectionStrings__RackClick']=db.connection(self.lab.port,False)
   return subprocess.run([str(self.lab.dotnet),str(self.dll),mode],input=(json.dumps({'operation':'prepare-runtime','connectionString':db.connection(self.lab.port,False),'runtimeRole':db.runtime})if mode=='--compensation-schema'else ''),env=env,cwd=ROOT/'development/server',capture_output=True,text=True,timeout=60,creationflags=0x08000000)
  receipts=self.lab.sql(db,'SELECT jsonb_agg(to_jsonb(s) ORDER BY version) FROM schema_migration s');users=self.lab.sql(db,'SELECT jsonb_agg(to_jsonb(u) ORDER BY id) FROM app_user u')
  denied=cli('--compensation-schema');self.assertEqual(denied.returncode,1);self.assertEqual(json.loads(denied.stdout)['code'],'compensation_schema50_required');self.assertEqual(self.lab.sql(db,'SELECT max(version) FROM schema_migration'),'49')
  before_function=self.lab.sql(db,"SELECT prosrc FROM pg_proc WHERE oid='public.rc_comp_journal_effect_valid(uuid)'::regprocedure")
  for _ in range(2):
   migrated=cli('--migrate');self.assertEqual(migrated.returncode,0);self.assertIn('version 50',migrated.stdout)
   self.assertEqual(self.lab.sql(db,'SELECT count(*) FROM schema_migration'),'50')
   self.assertEqual(self.lab.sql(db,'SELECT jsonb_agg(to_jsonb(s) ORDER BY version) FROM schema_migration s WHERE version<=49'),receipts)
   self.assertEqual(self.lab.sql(db,'SELECT jsonb_agg(to_jsonb(u) ORDER BY id) FROM app_user u'),users)
   self.assertEqual(self.lab.sql(db,"SELECT prosrc FROM pg_proc WHERE oid='public.rc_comp_journal_effect_valid_v49(uuid)'::regprocedure"),before_function)
  # Native CLI performs real restricted grants/restore validation at schema50.
  from pg_support import Lab
  Lab.grant_runtime(self.lab,db);self.assertEqual(cli('--compensation-schema').returncode,0)
  self.observations.append(dict(case=self._testMethodName,sourceSchema=49,targetSchema=50,first49ReceiptsAndUserRowsExact=True,oldFunctionBodyPreserved=True,repeatMigrationIdempotent=True,preparation49RejectedWithoutUpgrade=True,nativeOwnerGrantAndValidation50=True))
 def test_i06_base_ap_room_and_exact_catalog_ports(self):
  _,_,room,rack=self.hierarchy()
  for language in ['en','de','es']:
   body=self.payload('ap',room=room['id'],kind='endDevice',language=language)
   item,groups=self.assert_created(self.create_catalog(body).json(),body)
   self.assertEqual((item['kind'],item['roomId'],item['rackId'],item['sizeU']),('endDevice',room['id'],None,None))
   for kind,target in [('dose',{'room':room['id']}),('rackEquipment',{'rack':rack['id']})]:
    before=self.tables();bad=self.payload('ap',kind=kind,**target);response=self.create_catalog(bad,status=422);self.assertEqual(response.json()['error'],'placement_invalid');self.assertEqual(self.tables(),before)
  self.observations.append(dict(case=self._testMethodName,languages=['en','de','es'],baseApCreates=3,kind='endDevice',noRackOrU=True,placementNegatives=6,allFourteenTablesUnchangedOnRejection=True))

 def test_i06_dose_one_logical_occupancy_and_distinct_external_ports(self):
  _,_,room,rack=self.hierarchy();dose,groups,ports=self.device('Logical Dose Ω',kind='dose',room=room['id'],groups=[{'type':'rj45','count':2}]);peer,pg,pp=self.device('Rack peer',rack=rack['id']);end,eg,ep=self.device('Room final',kind='endDevice',room=room['id'])
  first=self.connect(pp[0],ports[0],note='External cable A',color='#123456',patch='tested')
  before=self.tables();response=self.command('connections.create',{'fromPortId':ports[0]['id'],'toPortId':ep[0]['id']},status=409);self.assertEqual(response.json()['error'],'port_occupied');self.assertEqual(self.tables(),before)
  second=self.connect(ports[1],ep[0],note='External cable B',color='#654321',patch='planned');original=self.snapshot()
  for face in ['rear','front']:
   before_ports={p['id']:p for p in self.snapshot()['ports']};self.port_changes(dose,groups[0],[ports[0]],{'face':face});after=self.snapshot();self.assertEqual(after['connections'],original['connections'])
   self.assertEqual({p['id']:p for p in after['ports']},{k:({**v,'face':face}if k==ports[0]['id']else v)for k,v in before_ports.items()})
  # Direct SQL cannot smuggle another cable onto the same logical UUID; the
  # nested exception rolls back every row, and application audit stays exact.
  before=self.tables();new=str(uuid.uuid4());h=self.house_id;c=self.customer_id
  self.lab.sql(self.db,f"DO $$ BEGIN BEGIN INSERT INTO inventory_connection(id,systemhaus_id,customer_id) VALUES('{new}','{h}','{c}'); INSERT INTO inventory_connection_endpoint VALUES('{h}','{c}','{new}',0,'{ports[0]['id']}'),('{h}','{c}','{new}',1,'{ep[1]['id']}'); SET CONSTRAINTS ALL IMMEDIATE; RAISE EXCEPTION 'Expected unique constraint'; EXCEPTION WHEN unique_violation THEN NULL; END; END $$;")
  self.assertEqual(self.tables(),before);pairs={(p['id'],sum(p['id']in [x['fromPortId'],x['toPortId']]for x in self.snapshot()['connections']))for p in ports};self.assertEqual({n for _,n in pairs},{1})
  constraints=self.lab.sql(self.db,"SELECT pg_get_constraintdef(oid) FROM pg_constraint WHERE conrelid='inventory_connection_endpoint'::regclass AND contype='u'")
  self.assertIn('systemhaus_id, customer_id, port_id',constraints)
  self.observations.append(dict(case=self._testMethodName,externalCables=2,explicitDosePortUuids=2,automaticInternalEdge=False,faceChangeSameUuidAndOccupancy=True,duplicateApi409='port_occupied',directSqlConstraint='unique_violation',allFourteenRowsExactOnRejections=True))

 def test_i06_fixed_room_hardware_move_preserves_profile_ports_cables(self):
  site,building,room,rack=self.hierarchy();target=self.create('room',{'name':'Destination Ω','buildingId':building['id']},'rooms')
  created=self.command('device.createHardware',{'profileKey':'selected-nb-bd9d2291941ee640','profileVersion':'selected506l-20261101-v1','roomId':room['id'],'name':'U7 Outdoor synthetic'}).json();id_=created['result']['resourceId'];source=next(d for d in self.snapshot()['devices']if d['id']==id_)
  self.assertEqual((source['kind'],source['rackId'],source['sizeU'],source['roomId']),('endDevice',None,None,room['id']))
  ap_ports=[p for p in self.snapshot()['ports']if p['deviceId']==id_];self.assertEqual(len(ap_ports),1);self.assertEqual(ap_ports[0]['type'],'rj45')
  peer,_,ports=self.device('AP cable peer',rack=rack['id']);cable=self.connect(ap_ports[0],ports[0],note='Keep AP cable <img> Ω',color='#123abc',patch='tested')
  before=self.tables();project=self.snapshot();self.command('device.move',{'id':id_,'roomId':target['id']});after=self.snapshot();moved=next(d for d in after['devices']if d['id']==id_)
  self.assertEqual(moved,{**source,'roomId':target['id'],'sortOrder':0});self.assertEqual(after['connections'],project['connections']);self.assertEqual(after['ports'],project['ports']);self.assertEqual(after['portGroups'],project['portGroups'])
  native_after=self.tables()
  for table in before:
   if table not in ['inventory_device','customer','operation','audit_event']:self.assertEqual(before[table],native_after[table],table)
  # Closed move payload cannot bypass fixed hardware metadata protections.
  for patch in [{'name':'Unpermitted'},{'properties':{'preset':'forged'}},{'poeBudget':100},{'sizeU':1},{'rackId':rack['id']},{'mountParentId':peer['id']},{'profileKey':'other'}]:
   state=self.tables();response=self.command('device.move',{'id':id_,'roomId':room['id'],**patch},status=422);self.assertEqual(response.json()['error'],'hardware_operation_unsupported');self.assertEqual(self.tables(),state)
  other=self.customer('Foreign room customer')['id'];_,_,foreign,_=self.hierarchy(' foreign',other)
  for destination in [foreign['id'],str(uuid.uuid4())]:
   state=self.tables();self.command('device.move',{'id':id_,'roomId':destination},status=404);self.assertEqual(self.tables(),state)
  reader,_,_=self.add_user('room-hardware-reader',['inventory.read'],self.customer_id);state=self.tables();self.command('device.move',{'id':id_,'roomId':room['id']},client=reader,status=403);self.assertEqual(self.tables(),state)
  final=self.snapshot();self.server.close();self.server=self.lab.start_server(self.db,dll=self.dll,frontend=self.frontend);self.admin.server=self.server;self.expect(self.admin.login('qa-inventory-admin',self.password),200);self.assertEqual(self.snapshot(),final)
  self.observations.append(dict(case=self._testMethodName,profileKey=source['hardwareProfileKey'],profileVersion=source['properties']['hardwareProfileVersion'],sameDevicePortsGroupsCableAndMetadata=True,roomMoves=1,closedPayloadNegatives=7,foreignAndMissing404=2,reader403=1,processRestartPersistence=True))

CASES={
 'migration50':(RoomSupport,'test_i06_migration50_preserves49_and_requires_explicit_upgrade'),
 'generic':(InventoryPostgres,'test_dose_and_end_device_have_room_without_fictitious_rack_u'),
 'base-ap':(RoomSupport,'test_i06_base_ap_room_and_exact_catalog_ports'),
 'private':(PrivateDeviceTemplatesPostgres,'test_05_instantiate_three_kinds_new_ids_private_reset_and_change_feed'),
 'shared':(SharedDeviceTemplatesPostgres,'test_05_instantiation_three_kinds_second_actor_reset_changes_and_retirement_race'),
 'occupancy':(RoomSupport,'test_i06_dose_one_logical_occupancy_and_distinct_external_ports'),
 'native-constraints':(InventoryPostgres,'test_postgres_constraints_enforce_scope_group_placement_and_two_endpoints'),
 'hardware-move':(RoomSupport,'test_i06_fixed_room_hardware_move_preserves_profile_ports_cables')}
def main():
 p=argparse.ArgumentParser();p.add_argument('--workspace',type=Path,required=True);p.add_argument('--candidate',type=Path,required=True);p.add_argument('--expected-manifest-sha256',required=True);p.add_argument('--output',type=Path,required=True);p.add_argument('--case',choices=CASES,action='append');a=p.parse_args()
 c=a.candidate.resolve(strict=True);c.relative_to(ROOT/'.local');out=a.output.resolve();out.relative_to(ROOT/'.local');out.mkdir(parents=True,exist_ok=False)
 assert sha(c/'CANDIDATE.json')==a.expected_manifest_sha256
 manifest=json.loads((c/'CANDIDATE.json').read_text('utf-8'));assert manifest['schema']==50 and len(manifest['files'])==78
 assert {p.relative_to(c).as_posix()for p in c.rglob('*')if p.is_file()}=={r['path']for r in manifest['files']}|{'CANDIDATE.json'}
 for r in manifest['files']:assert sha(c/r['path'])==r['sha256']
 dll=c/'server/RackClick.Server.dll';configure(a.workspace.resolve(strict=True),out,dll);lab=MatrixLab('i06-room-support');names=a.case or list(CASES);tick=time.monotonic();record=dict(result='FAIL',schema=50,candidateManifestSha256=sha(c/'CANDIDATE.json'),serverSha256=sha(dll),frontendSha256=sha(c/'frontend/app.js'),candidateFiles=78,selectedCases=names,fixtureCreatedBy='New synthetic SQL/bootstrap; actions under test use real HTTP',buildExecuted=False,dAccessed=False,vmAccessed=False)
 try:
  with lab,(out/'tests.private.log').open('w',encoding='utf-8')as log:
   classes={cls for cls,_ in CASES.values()}
   for cls in classes:cls.lab=lab;cls.dll=dll;cls.frontend=c/'frontend'
   suite=unittest.TestSuite(CASES[n][0](CASES[n][1])for n in names);result=unittest.TextTestRunner(stream=log,verbosity=2,resultclass=EvidenceResult).run(suite)
   record.update(result='PASS'if result.wasSuccessful()else'FAIL',testsRun=result.testsRun,failures=len(result.failures),errors=len(result.errors),cases=result.records,observations=RoomSupport.observations,postgresql=lab.sql('postgres','SHOW server_version'))
 finally:
  for r in manifest['files']:assert sha(c/r['path'])==r['sha256']
  record.update(candidateUnchanged=True,labStopped=not lab.running,serversStopped=all(s.process.poll()is not None for s in lab.servers),seconds=round(time.monotonic()-tick,3),testSourceSha256=sha(Path(__file__)));(out/'result.json').write_text(json.dumps(record,ensure_ascii=False,indent=2)+'\n','utf-8')
 print(json.dumps({k:v for k,v in record.items()if k not in ['cases','observations']},ensure_ascii=False));return 0 if record['result']=='PASS'and record['labStopped']and record['serversStopped']else 1
if __name__=='__main__':raise SystemExit(main())
