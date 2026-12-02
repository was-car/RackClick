"""Independent P01 Edge GUI on externally pinned candidate and fresh restricted PG17.

Synthetic RC9 bytes only. No build, installation, existing QA/VM/D or real backup.
All original bytes, SQL, credentials, headers and diagnostics remain private.
"""
from __future__ import annotations
import argparse, base64, hashlib, json, platform, re, secrets, sys, traceback, uuid
from datetime import datetime, timezone
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'development/server/tests'))
sys.path.insert(0,str(ROOT/'tools/windows'))
import pg_support as pg
from test_i03_faces_gui import configure
from test_i07_topology_api import ApiLab,candidate_inputs
from windows_job import run_isolated
SCENARIO=ROOT/'development/frontend/tests/browser-p01-inventory-import.mjs'
COLLECTIONS=['sites','buildings','rooms','racks','devices','portGroups','ports','connections']
TABLES=['customer','inventory_site','inventory_building','inventory_room','inventory_rack','inventory_device','inventory_port_group','inventory_port','inventory_connection']
EXPECTED=dict(zip(['customers',*COLLECTIONS],[10,10,10,10,10,20,20,40,10]))
SOURCES=[Path(__file__),SCENARIO,ROOT/'development/frontend/tests/browser-client-changes-support.mjs',*[ROOT/'development/server/tests'/n for n in ('pg_support.py','test_i03_faces_gui.py','test_i03_group_role_matrix.py','test_i07_topology_api.py')],ROOT/'tools/windows/windows_job.py']
def sha(p):return hashlib.sha256(Path(p).read_bytes()).hexdigest()
def digest(v):return hashlib.sha256(json.dumps(v,sort_keys=True,ensure_ascii=True,separators=(',',':')).encode()).hexdigest()

def project():
    racks=[]
    for i in range(10):
        devices=[]
        for d in range(2):
            ports=[]
            for p in range(2):
                ports.append(dict(id=f'port-{i}-{d}-{p}',type='rj45_poe' if p==0 else 'rj45',gn=p+1,groupId=f'group-{i}-{d}',groupName='Copper <literal>',groupPrefix='P-',label=f'Port {i}/{d}/{p} <&>',status='free' if p==0 else 'reserved',poe=p==0,watts=6.5 if p==0 else None,rackclickFace='front' if p==0 else 'rear',portColor='#A1B2C3',userNote='Keep literal port-0-0-0'))
            devices.append(dict(id=f'device-{i}-{d}',name=f'Device {i}/{d}',u=1,poeBudget=30,ports=ports,custom=dict(literalId='port-0-0-0')))
        racks.append(dict(id=f'rack-{i}',name=f'Source rack {i}',size=24,location=f'Aisle {i}',rackclickLocation=dict(client=f'Source client {i}',site='Source site',building='Source building',room='Source room'),devs=devices,conns=[dict(id=f'cable-{i}',fd=f'device-{i}-0',td=f'device-{i}-1',fp=f'port-{i}-0-0',tp=f'port-{i}-1-0',note=f'Cable {i} <&>',color='#123456',patchStatus='tested',lengthMetres=2.5)]))
    return dict(version='0.8',rackclickSystemhaus='Untrusted source House',racks=racks,crossConns=[])

def security(lab,db):
    names=lab.sql(db,"SELECT tablename FROM pg_tables WHERE schemaname='public' AND (tablename IN ('app_user','user_group','user_group_member','customer_group','customer_group_member','permission_grant') OR tablename LIKE '%mfa%') ORDER BY tablename").splitlines()
    return {n:lab.sql(db,f"SELECT md5(COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text)::text,'')) FROM {n} t") for n in names}

def fixture(lab,db,dll,output):
    password=secrets.token_urlsafe(32)
    if lab.bootstrap(db,'p01-admin',password,dll=dll).returncode:raise RuntimeError('Synthetic bootstrap failed')
    house,admin=lab.sql(db,'SELECT id FROM systemhaus; SELECT id FROM app_user').splitlines()
    user,group=[str(uuid.uuid4()) for _ in range(2)]
    lab.sql(db,f"INSERT INTO app_user(id,systemhaus_id,username,password_hash) SELECT '{user}',systemhaus_id,'p01-no-transfer',password_hash FROM app_user WHERE id='{admin}'; INSERT INTO user_group VALUES('{group}','{house}','P01 limited own synthetic'); INSERT INTO user_group_member VALUES('{house}','{user}','{group}'); INSERT INTO permission_grant VALUES('{uuid.uuid4()}','{house}','{group}','systemhaus.read',NULL,NULL),('{uuid.uuid4()}','{house}','{group}','security.manage',NULL,NULL);",sensitive=True)
    raw=b'\xef\xbb\xbf'+json.dumps(project(),ensure_ascii=False,indent=2).encode('utf-8')
    file=output/'p01-synthetic-original.private.json';file.write_bytes(raw)
    names=[f'P01 destino {i}' for i in range(10)];names[0]+=' <svg onload="globalThis.__p01Xss=1">'
    return dict(admin=admin,house=house,importFile=str(file),originalSha256=sha(file),names=names),password,raw

def verify(lab,db,server,data,raw,browser):
    stage,plan,receipt=browser['stage'],browser['plan'],browser['receipt']
    assert plan['counts']==receipt['counts']==EXPECTED
    stored=json.loads(lab.sql(db,f"SELECT result_json FROM operation WHERE request_id='{stage['stageId']}'"))
    assert base64.b64decode(stored['originalBase64'])==raw
    envelope=json.loads(lab.sql(db,f"SELECT result_json FROM operation WHERE request_id='{plan['planId']}'"))
    archive=json.loads(base64.b64decode(envelope['archiveBase64']))
    assert envelope['document']['mapping']['customers']==[dict(key=f'group-{i+1}',name=data['names'][i]) for i in range(10)]
    ids={row['targetId'] for row in plan['identityMap']}
    assert len(ids)==len(plan['identityMap'])==140
    for ident in ids:assert str(uuid.UUID(ident))==ident
    actual=set()
    sql_rows={}
    for key,table in zip(EXPECTED,TABLES):
        rows=json.loads(lab.sql(db,f"SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY id),'[]') FROM {table} t"));sql_rows[key]=rows
        assert len(rows)==EXPECTED[key],key
        actual.update(r['id'] for r in rows)
    assert actual==ids
    assert lab.sql(db,'SELECT count(*) FROM inventory_connection_endpoint')=='20'
    endpoints=json.loads(lab.sql(db,"SELECT jsonb_agg(to_jsonb(t) ORDER BY connection_id,ordinal) FROM inventory_connection_endpoint t"))
    for row in sql_rows['connections']:
        own=[e for e in endpoints if e['connection_id']==row['id']]
        assert [e['ordinal'] for e in own]==[0,1]
        row['from_port_id'],row['to_port_id']=[e['port_id'] for e in own]
    # Compare every source-derived native field against SQL, with names converted
    # by a closed local table. No external identifiers become SQL identifiers.
    def equal_field(field,a,b):
        if field=='createdAt':return datetime.fromisoformat(a.replace('Z','+00:00'))==datetime.fromisoformat(b.replace('Z','+00:00'))
        return a==b
    for c in archive['customers']:
        p=next(x for x in browser['projects'] if x['customerId']==c['id'])
        assert c['name']==next(x['name'] for x in plan['customers'] if x['id']==c['id'])
        customer_row=next(r for r in sql_rows['customers'] if r['id']==c['id'])
        assert customer_row['name']==c['name'] and customer_row['revision']==c['revision'] and customer_row['systemhaus_id']==data['house']
        for collection in COLLECTIONS:
            sql_by_id={r['id']:r for r in sql_rows[collection]}
            api_by_id={r['id']:r for r in p[collection]}
            for expected in c['inventory'][collection]:
                actual_row=sql_by_id[expected['id']]
                for field,value in expected.items():
                    col=re.sub(r'([A-Z])',lambda m:'_'+m.group(1).lower(),field)
                    assert col in actual_row,(collection,field,col)
                    assert equal_field(field,actual_row[col],value),(collection,field)
                for field,value in expected.items():
                    api_row=api_by_id[expected['id']]
                    if collection=='racks' and field=='hardwareProfileKey' and value is None:assert api_row.get(field) is None
                    else:assert field in api_row and equal_field(field,api_row[field],value),(collection,field,'api')
        i=next(i for i,n in enumerate(data['names']) if n==c['name']);inv=c['inventory']
        assert inv['sites'][0]['name']==f'P01 Site {i}' and inv['buildings'][0]['name']==f'P01 Building {i}' and inv['rooms'][0]['name']==f'P01 Room {i}' and inv['racks'][0]['name']==f'P01 Rack {i}'
        for d in inv['devices']:assert d['properties']['custom']['literalId']=='port-0-0-0'
        for p in inv['ports']:
            original=p['properties']['rc9OriginalId'];parts=original.split('-');d,n=int(parts[2]),int(parts[3])
            assert p['label']==f'Port {i}/{d}/{n} <&>' and p['status']==('free' if n==0 else 'reserved') and p['type']==('rj45_poe' if n==0 else 'rj45')
            assert p['poe']==(n==0) and p['watts']==(6.5 if n==0 else None) and p['face']==('front' if n==0 else 'rear') and p['color']=='#A1B2C3' and p['properties']['userNote']=='Keep literal port-0-0-0'
        cable=inv['connections'][0];assert cable['note']==f'Cable {i} <&>' and cable['color']=='#123456' and cable['patch']=='tested' and cable['properties']['lengthMetres']==2.5
        for field,d in [('fromPortId',0),('toPortId',1)]:assert next(p for p in inv['ports'] if p['id']==cable[field])['properties']['rc9OriginalId']==f'port-{i}-{d}-0'
    assert lab.sql(db,f"SELECT count(*) FROM operation WHERE request_id='{receipt['requestId']}' AND result_json->>'kind'='inventoryImport'")=='1'
    assert lab.sql(db,f"SELECT count(*) FROM operation WHERE request_id='{browser['cancelledStageRequest']}' AND result_json->>'kind'='inventoryImportCancelled'")=='1'
    return dict(nineCollectionsSqlExact=True,allNativeFieldsComparedSqlAndApi=True,identityMapExact=True,identityCount=len(ids),connectionEndpoints=20,metadataAndCableEndpointsExact=True,originalBytesStoredExact=True)

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    for name in ('workspace','candidate','output'):parser.add_argument('--'+name,type=Path,required=True)
    parser.add_argument('--expected-manifest-sha256',required=True);args=parser.parse_args()
    output=args.output.resolve();candidate=args.candidate.resolve()
    if output.exists() or not output.is_relative_to((ROOT/'.local').resolve()):parser.error('NEW private output under checkout/.local required')
    manifest=candidate_inputs(candidate,args.expected_manifest_sha256);assert manifest['schema']==51
    output.mkdir(parents=True);pg.protect_directory(output)
    dll=candidate/'server/RackClick.Server.dll';frontend=candidate/'frontend';tools=configure(args.workspace.resolve(strict=True),output,dll)
    tools['node']=args.workspace.resolve() / '.local/node-v24.21.0-win-x64/node.exe'
    pins={p.relative_to(ROOT).as_posix():sha(p) for p in SOURCES}
    for p in SOURCES:
        target=output/'sources'/p.relative_to(ROOT);target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(p.read_bytes())
    report=dict(result='FAIL',startedUtc=datetime.now(timezone.utc).isoformat(),platform=platform.platform(),candidateManifestSha256=args.expected_manifest_sha256.lower(),serverSha256=sha(dll),frontendSha256=sha(frontend/'app.js'),sourcePins=pins,schema=51,buildExecuted=False,installed=False,vmAccessed=False,dAccessed=False,manualWascarAcceptance=False,developerGuiTest=True,limits=['Synthetic RC9 0.8 only in this GUI run; native/rack formats and server matrix belong to separate tests.','No existing backup, real customer, installation, MFA provider, Wascar QA or adoption.','Language preference and logins intentionally write own preferences/sessions; security configuration remains compared separately.'])
    lab=ApiLab('p01-independent-gui')
    try:
        with lab:
            db=lab.create_database('p01-ten-customers');data,password,raw=fixture(lab,db,dll,output);lab.grant_runtime(db)
            assert lab.sql(db,'SELECT count(*),max(version) FROM schema_migration')=='51|51'
            role=pg.literal(db.runtime);assert db.runtime!=db.owner
            assert lab.sql(db,f'SELECT rolsuper,rolcreatedb,rolcreaterole,rolreplication,rolbypassrls FROM pg_roles WHERE rolname={role}')=='f|f|f|f|f'
            assert lab.sql(db,f"SELECT has_schema_privilege({role},'public','CREATE'),EXISTS(SELECT FROM pg_tables WHERE schemaname='public' AND tableowner={role})")=='f|f'
            before=security(lab,db);house_name=lab.sql(db,'SELECT name FROM systemhaus');server=lab.start_server(db,dll=dll,frontend=frontend)
            edge=output/'edge';edge.mkdir();env=lab.environment();env.update(RACKCLICK_TEST_ORIGIN=server.origin,RACKCLICK_TEST_USERNAME='p01-admin',RACKCLICK_TEST_PASSWORD=password,RACKCLICK_TEST_OUTPUT=str(edge),RACKCLICK_FIXTURE=json.dumps(data,ensure_ascii=True))
            with(output/'edge.private.log').open('wb') as log:completed=run_isolated([str(tools['node']),str(SCENARIO)],env=env,cwd=ROOT/'development/frontend',stdout=log,stderr=log,timeout=420)
            report['browserExitCode']=completed.returncode
            assert completed.returncode==0,'Edge failed; private diagnostics retained'
            browser=json.loads((edge/'browser.json').read_text('utf-8'));measured=json.loads((edge/'p01-sanitized.json').read_text('utf-8'));private=json.loads((edge/'p01-private.json').read_text('utf-8'))
            assert browser['result']==measured['result']=='PASS';assert security(lab,db)==before;assert lab.sql(db,'SELECT name FROM systemhaus')==house_name
            measured.update(verify(lab,db,server,data,raw,private));report.update(result='PASS',browser=browser['browser'],measured=measured,securityConfigurationUnchanged=True,houseNameUnchanged=True,restrictedRuntimeVerified=True,postgresql=lab.sql('postgres','SHOW server_version'))
    except Exception as error:
        report['failureType']=type(error).__name__; (output/'failure.private.log').write_text(traceback.format_exc(),'utf-8')
    finally:
        lab.close();report.update(labStopped=not lab.running,serversStopped=all(s.process.poll() is not None for s in lab.servers),candidateUnchanged=candidate_inputs(candidate,args.expected_manifest_sha256)==manifest,sourcesUnchanged=all(sha(ROOT/k)==v for k,v in pins.items()))
        if not all(report[k] for k in ('labStopped','serversStopped','candidateUnchanged','sourcesUnchanged')):report['result']='FAIL'
        (output/'result.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n','utf-8')
    print(json.dumps({k:v for k,v in report.items() if k not in ('sourcePins','measured')},ensure_ascii=False));return 0 if report['result']=='PASS' else 1
if __name__=='__main__':raise SystemExit(main())
