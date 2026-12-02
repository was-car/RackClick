"""I03 GUI on a pinned, complete source49 lab candidate; no existing DB/VM/QA.

Reuses the reviewed schema49 lab, old SQL seed and Edge support unchanged.
SQL setup is not GUI creation. All23 type edits are actual GUI actions.
"""
import argparse,hashlib,importlib,json,os,subprocess,sys,time,uuid
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'development/server/tests'))
sys.path.insert(0,str(ROOT/'tools/windows'))
import pg_support as pg
from windows_job import run_isolated
from test_i03_group_role_matrix import MatrixLab

def sha(path):return hashlib.sha256(Path(path).read_bytes()).hexdigest()

def configure(workspace,private,dll):
    for key in list(os.environ):
        if key.upper().startswith(('RACKCLICK_','PG','DOTNET_','CORECLR_','COR_','COMPLUS_','ASPNETCORE_','CONNECTIONSTRINGS','MFAKEYSTORE')):
            os.environ.pop(key,None)
    pg.WORKSPACE=workspace;tools=pg.toolchain();pg.toolchain=lambda:tools
    pg.WORKSPACE=private;pg.DEFAULT_DLL=dll;pg.SERVER_ROOT=ROOT/'development/server'
    pg.Lab=MatrixLab
    return tools

def matrix_fixture(lab,db,dll):
    from test_inventory_movement_gui import fixture as seed
    ids,password=seed(lab,db,dll)
    house=lab.sql(db,'SELECT id FROM systemhaus');commands=['BEGIN;'];racks=[]
    def lit(value):return pg.literal(value)
    def rack(name,size=42):
        value=str(uuid.uuid4());racks.append(value)
        commands.append(f"INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,size_u,location,properties) VALUES('{value}','{house}','{ids['customer']}',{lit(name)},{size},'I03 synthetic','{{}}');")
        return value
    definition=json.loads((ROOT/'docs/MATRIZ-RC9-CONECTORES-CARAS-ROLES-I03.json').read_text('utf-8-sig'))
    stock=[];preset_devices=[];current=rack('I03 reference A');used=0
    for order,preset in enumerate(definition['presets']):
        if used+preset['rackUnits']>36:current=rack('I03 reference B');used=0
        used+=preset['rackUnits'];device=str(uuid.uuid4());props=json.dumps({'preset':preset['label'],'i03Reference':preset['key']})
        preset_devices.append(dict(id=device,preset=preset['key'],rackId=current))
        commands.append(f"INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order,properties) VALUES('{device}','{house}','{ids['customer']}','rackEquipment','{current}',{lit('I03 '+preset['label'])},{preset['rackUnits']},{order},{lit(props)}::jsonb);")
        sequence=0;power=0
        for g in preset['groups']:
            group=str(uuid.uuid4());family='rj45' if g['type']=='rj45_poe' else g['type']
            commands.append(f"INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order) VALUES('{group}','{house}','{ids['customer']}','{device}','{family}',{lit(g['type'])},'P',{g['definitionIndex']});")
            for n in range(1,g['count']+1):
                port=str(uuid.uuid4());role='unspecified'
                if g['type']=='power':role='inlet' if preset['key'] not in ['pdu','ups'] or power==0 else 'outlet';power+=1
                commands.append(f"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,watts,face,power_role,properties) VALUES('{port}','{house}','{ids['customer']}','{device}','{group}','{g['type']}',{n},{sequence},{lit(preset['key']+' '+g['type']+' '+str(n))},'free',{'true' if g['type']=='rj45_poe' else 'false'},NULL,'auto','{role}','{{}}');")
                stock.append(dict(id=port,deviceId=device,rackId=current,type=g['type'],preset=preset['label']));sequence+=1
    types=rack('I03 all23 types');type_values=[]
    # Closed current product list; this fixture does not invent a physical model.
    source=(ROOT/'development/server/src/RackClick.Domain/InventoryRules.cs').read_text('utf-8')
    import re
    port_types=re.findall(r'"([a-z0-9_]+)"',re.search(r'PortTypes\s*=\s*\[(.*?)\];',source,re.S).group(1))
    assert len(port_types)==23
    for order,type_ in enumerate(port_types):
        device,group,first,second=[str(uuid.uuid4())for _ in range(4)]
        family='rj45' if type_=='rj45_poe' else type_
        props=json.dumps({'preset':'Generic I03 '+type_})
        commands.append(f"INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order,properties) VALUES('{device}','{house}','{ids['customer']}','rackEquipment','{types}',{lit('I03 '+type_)},1,{order},{lit(props)}::jsonb);")
        commands.append(f"INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order) VALUES('{group}','{house}','{ids['customer']}','{device}','{family}',{lit(type_)},'T',0);")
        for n,port in enumerate([first,second],1):
            role=('inlet' if n==1 else 'outlet') if type_ in ['power','power_dc'] else 'unspecified'
            commands.append(f"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,watts,face,power_role,properties) VALUES('{port}','{house}','{ids['customer']}','{device}','{group}','{type_}',{n},{n-1},{lit('I03 '+type_+' '+str(n))},'free',{'true' if type_=='rj45_poe' else 'false'},NULL,'auto','{role}','{{}}');")
        type_values.append(dict(type=type_,device=device,group=group,first=first,second=second,rack=types))
    commands.append('COMMIT;');lab.sql(db,'\n'.join(commands),sensitive=True)
    ids['i03']=dict(racks=racks,stock=stock,presetDevices=preset_devices,types=type_values,typesRack=types)
    return ids,password

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--workspace',type=Path,required=True)
    parser.add_argument('--candidate',type=Path,required=True);parser.add_argument('--output',type=Path,required=True)
    parser.add_argument('--scenario',choices=['legacy-face','poe-summary','matrix'],required=True)
    args=parser.parse_args();candidate=args.candidate.resolve(strict=True);workspace=args.workspace.resolve(strict=True)
    manifest=json.loads((candidate/'CANDIDATE.json').read_text('utf-8-sig'))
    for row in manifest['files']:assert sha(candidate/row['path'])==row['sha256']
    assert manifest['schema']==49 and manifest['serverSha256']=='92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d'
    args.output.resolve().relative_to(workspace/'.local');args.output.mkdir(parents=True,exist_ok=False)
    pg.protect_directory(args.output);tools=configure(workspace,args.output,candidate/'server/RackClick.Server.dll')
    dll=candidate/'server/RackClick.Server.dll';frontend=candidate/'frontend'
    if args.scenario!='matrix':
        module=importlib.import_module('test_inventory_poe_face_gui' if args.scenario=='legacy-face' else 'test_poe_budget_summary_gui')
        module.Lab=MatrixLab;module.toolchain=lambda:tools
        sys.argv=[str(module.__file__),'--dll',str(dll),'--frontend',str(frontend),'--output',str(args.output/'result')]
        return module.main()
    from test_inventory_movement_gui import durable,project_by_id
    started=time.monotonic();record=dict(result='FAIL',scenario='matrix',candidateServer=manifest['serverSha256'],candidateFrontend=manifest['frontendSha256'],dAccessed=False,vmAccessed=False,buildExecuted=False)
    lab=MatrixLab('i03-faces62')
    try:
        with lab:
            db=lab.create_database('matrix');ids,password=matrix_fixture(lab,db,dll);lab.grant_runtime(db)
            assert lab.sql(db,'SELECT max(version) FROM schema_migration')=='49'
            server=lab.start_server(db,dll=dll,frontend=frontend);client=pg.Client(server);assert client.login('move-admin',password).status==200
            actor=lab.sql(db,"SELECT id FROM app_user WHERE username='move-admin'");created=[]
            for row in ids['i03']['types']:
                project=client.request('GET',f"/api/v1/customers/{ids['customer']}/project").json()
                response=client.request('POST',f"/api/v1/customers/{ids['customer']}/commands",{'type':'connections.create','payload':{'fromPortId':row['first'],'toPortId':row['second'],'note':'I03 same-family documented cable'}},
                    {'If-Match':f'"{project["revision"]}"','Idempotency-Key':str(uuid.uuid4()),'X-RackClick-Actor':actor})
                # HTTP PowerSystem maps absent generic classification to dc;
                # FamilyL's pure null-rejection is a different entry boundary.
                assert response.status==200,(row['type'],response.status)
                created.append(row['type'])
            record.update(sameFamilyConnectionsCreated=created,dcDefaultClassification='dc via HTTP PowerSystem; not supply certification')
            before=durable(lab,db)
            private_fixture=ROOT/'.local'/('i03-gui62-'+uuid.uuid4().hex);private_fixture.mkdir();pg.protect_directory(private_fixture)
            fixture_file=private_fixture/'fixture.private.json';fixture_file.write_text(json.dumps(ids),'utf-8')
            env=lab.environment();env.update(RACKCLICK_TEST_ORIGIN=server.origin,RACKCLICK_TEST_USERNAME='move-admin',RACKCLICK_TEST_PASSWORD=password,
                RACKCLICK_TEST_OUTPUT=str(args.output),RACKCLICK_FIXTURE_PATH=str(fixture_file))
            browser=ROOT/'development/frontend/tests/browser-i03-faces.mjs'
            with(args.output/'browser.private.log').open('wb')as log:
                done=run_isolated([str(tools['node']),str(browser)],env=env,cwd=ROOT/'development/frontend',stdout=log,stderr=log,timeout=420)
            record['browserExitCode']=done.returncode;assert done.returncode==0,'Browser failed; private evidence preserved'
            expected=json.loads((args.output/'expected-project.json').read_text('utf-8'));after=durable(lab,db)
            expected_rows=json.loads(json.dumps(before))
            final={r['first']:('rear' if r['type']=='power' else 'front') for r in ids['i03']['types']}
            # Final phase leaves every edited first port on an explicit final face.
            for row in expected_rows['inventory_port']:
                if row['id'] in final:row['face']=final[row['id']]
            canon=lambda value:{k:sorted(json.dumps(r,sort_keys=True,ensure_ascii=True) for r in rows) for k,rows in value.items()}
            assert canon(after)==canon(expected_rows),'All9native tables exact except declared first-port faces'
            server.close();restarted=lab.start_server(db,dll=dll,frontend=frontend);read=pg.Client(restarted);assert read.login('move-admin',password).status==200
            response=read.request('GET',f"/api/v1/customers/{ids['customer']}/project")
            assert response.status==200 and project_by_id(response.json())==project_by_id(expected)
            assert canon(durable(lab,db))==canon(after)
            record.update(result='PASS',schema=49,postgresql=lab.sql('postgres','SHOW server_version'),types=23,presets=33,stockPorts=452,
                sameFamilyConnectionsCreated=created,dcDefaultClassification='dc via HTTP PowerSystem; not supply certification',sqlNineTablesExact=True,persistenceAfterProcessRestart=True)
    except Exception as error:
        import traceback
        (args.output/'failure.private.log').write_text(traceback.format_exc(),'utf-8');record['failureType']=type(error).__name__
    finally:
        record.update(labStopped=not lab.running,serversStopped=all(s.process.poll()is not None for s in lab.servers),seconds=round(time.monotonic()-started,3))
        assert all(sha(candidate/r['path'])==r['sha256'] for r in manifest['files'])
        record['candidateUnchanged']=True;(args.output/'result.json').write_text(json.dumps(record,indent=2)+'\n','utf-8')
    print(json.dumps(record));return 0 if record['result']=='PASS' and record['labStopped'] and record['serversStopped'] else 1

if __name__=='__main__':raise SystemExit(main())
