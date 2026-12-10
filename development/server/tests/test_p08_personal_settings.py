"""Replay the three personal settings Edge scenarios against an explicit laboratory build."""
import argparse
import hashlib
import json
import uuid
from pathlib import Path

from pg_support import Client, Lab, literal, protect_directory, toolchain
from test_inventory_movement_gui import durable, fixture
from test_p05_global_restore_gui import COMPENSATION_TABLES
from windows_job import run_isolated

ROOT = Path(__file__).resolve().parents[3]
SCENARIOS = {
    'appearance': ('browser-user-preferences.mjs', 'prefs-none', 'preferences', 'expected-preferences.json',
                   'user_preference_operation', 'user.preference.set'),
    'ports': ('browser-user-port-colors969.mjs', 'colors-none', 'port-colors', 'expected-colors.json',
              'user_port_color_operation', 'user.portColors.set'),
    'pairs': ('browser-user-category-colors1089.mjs', 'category-none', 'category-colors', 'expected-colors.json',
              'user_category_color_operation', 'user.categoryColors.set')
}


def seed(lab, db, dll, scenario, outsider):
    ids, password = fixture(lab, db, dll)
    ids['none'] = str(uuid.uuid4())
    lab.sql(db, f"""INSERT INTO app_user(id,systemhaus_id,username,password_hash)
        SELECT '{ids['none']}', systemhaus_id, {literal(outsider)}, password_hash
        FROM app_user WHERE username='move-admin'""", sensitive=True)
    if scenario == 'ports':
        # Schema 52 extends the original ten colours with the hardware families.
        ids['paletteKeys']='rj45 rj45_poe sfp sfp28 qsfp mgmt console power usb_a usb_c sfp56 qsfpdd idc ipc fiber sfpdd cfp2 sas dsl telephony isdn expansion power_dc'.split()
        lab.sql(db, f"""UPDATE inventory_port SET color=NULL WHERE id IN
            ('{ids['pa2']}','{ids['pb2']}','{ids['pb']}','{ids['pc2']}');
            UPDATE inventory_port SET poe=false,watts=NULL WHERE id='{ids['pa2']}';
            UPDATE inventory_port SET type='rj45_poe' WHERE id='{ids['pb2']}';
            UPDATE inventory_port SET status='reserved' WHERE id='{ids['pc2']}'""")
    if scenario == 'pairs':
        lab.sql(db, "UPDATE inventory_port SET color=NULL,poe=false,watts=NULL,status='free'")
        for key,preset,label in [('a','pp24','Switch traducido'),('b','sw24','Servidor traducido'),('c','srv1u','Patch Panel')]:
            props=json.dumps({'catalog':{'presetKey':preset},'preset':label})
            lab.sql(db,f"UPDATE inventory_device SET properties=properties||{literal(props)}::jsonb WHERE id='{ids[key]}'")
            for number in [3,4]:
                port_id=str(uuid.uuid4())
                ids['p'+key+str(number)]=port_id
                lab.sql(db,f"""INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,watts,color,face,properties)
                    SELECT '{port_id}',systemhaus_id,customer_id,device_id,group_id,type,{number},{number-1},'Extra {key}{number}','free',false,NULL,NULL,'front','{{}}'::jsonb
                    FROM inventory_port WHERE id='{ids['p'+key]}'""")
    return ids,password


def prepare_runtime(lab,db):
    lab.grant_runtime(db)
    lab.sql(db,f'REVOKE CREATE,TEMPORARY ON DATABASE {db.name} FROM PUBLIC,{db.runtime}; '
            f'GRANT USAGE,SELECT ON ALL SEQUENCES IN SCHEMA public TO {db.runtime}; '
            f'GRANT EXECUTE ON FUNCTION rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) TO {db.runtime}')
    for table in COMPENSATION_TABLES:
        lab.sql(db,f'REVOKE ALL ON TABLE {table} FROM {db.runtime}; GRANT SELECT,INSERT ON TABLE {table} TO {db.runtime}')


def run(scenario, candidate, output):
    browser, outsider, resource, expected_file, operations, action = SCENARIOS[scenario]
    assert output.resolve().is_relative_to((ROOT/'.local').resolve())
    output.mkdir(parents=True,exist_ok=False)
    protect_directory(output)
    dll=candidate/'server/RackClick.Server.dll'
    frontend=candidate/'frontend'
    report={'scenario':scenario,'serverSha256':hashlib.sha256(dll.read_bytes()).hexdigest(),
            'frontendSha256':hashlib.sha256((frontend/'app.js').read_bytes()).hexdigest()}
    with Lab('p08-'+scenario) as lab:
        db=lab.create_database(scenario)
        ids,password=seed(lab,db,dll,scenario,outsider)
        report['schema']=int(lab.sql(db,'SELECT max(version) FROM schema_migration'))
        assert report['schema']==52
        prepare_runtime(lab,db)
        before=durable(lab,db)
        srv=lab.start_server(db,dll=dll,frontend=frontend)
        env=lab.environment()
        env.update(RACKCLICK_TEST_ORIGIN=srv.origin,RACKCLICK_TEST_USERNAME='move-reader',
            RACKCLICK_TEST_PASSWORD=password,RACKCLICK_TEST_OUTPUT=str(output),RACKCLICK_FIXTURE=json.dumps(ids))
        with (output/'edge.private.log').open('wb') as log:
            ret=run_isolated([str(toolchain()['node']),str(ROOT/'development/frontend/tests'/browser)],
                  env=env,cwd=ROOT/'development/frontend',stdout=log,stderr=log,timeout=240)
        if ret.returncode:
            raise RuntimeError(f'{scenario} browser failed; private output in {output}')
        expected=json.loads((output/expected_file).read_bytes())
        after=durable(lab,db)
        if scenario=='pairs':
            assert all(after[t]==before[t] for t in before if t not in ('inventory_connection','inventory_connection_endpoint'))
            assert [r for r in after['inventory_connection'] if r['id']==ids['cable']]==before['inventory_connection']
            assert len(after['inventory_connection'])==5 and len(after['inventory_connection_endpoint'])==10
            assert lab.sql(db,'SELECT count(*) FROM operation')=='3'
        else:
            assert before==after and lab.sql(db,'SELECT count(*) FROM operation')=='0'
        cancelled='user.categoryColors.cancel' if scenario=='pairs' else action+'.cancel'
        audit_count=int(lab.sql(db,f"SELECT count(*) FROM audit_event WHERE action IN ('{action}','{cancelled}')"))
        assert audit_count==int(lab.sql(db,f'SELECT count(*) FROM {operations}')) and audit_count>=6
        srv.close()
        restarted=lab.start_server(db,dll=dll,frontend=frontend)
        for username,k in [('move-reader','reader'),(outsider,'none'),('move-admin','admin')]:
            if k not in expected:
                continue
            client=Client(restarted)
            assert client.login(username,password).status==200
            res=client.request('GET','/api/v1/me/'+resource)
            assert res.status==200 and res.json()==expected[k]
            assert res.headers.get('etag')==f'"{resource}-{expected[k]["revision"]}"'
        assert durable(lab,db)==after
        report.update(auditEqualsReceipts=audit_count,postgresql=lab.sql('postgres','SHOW server_version'),
            restartPreservedOwnerData=True,inventoryComparison=True)
    edge=json.loads((output/'browser.json').read_bytes())
    assert edge['result']=='PASS' and not edge['jsExceptions']
    report.update(result='PASS',browser=edge['browser'],checks=edge['checks'],clusterStopped=not lab.running,
        hostsStopped=all(s.process.poll() is not None for s in lab.servers))
    (output/'result.json').write_text(json.dumps(report,indent=2,ensure_ascii=False)+'\n','utf-8')


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('scenario',choices=SCENARIOS)
    parser.add_argument('--candidate',type=Path,required=True)
    parser.add_argument('--output',type=Path,required=True)
    args=parser.parse_args()
    run(args.scenario,args.candidate.resolve(strict=True),args.output.resolve())
