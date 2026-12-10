"""Verify P06 against an isolated PostgreSQL cluster, built server and built frontend."""
import argparse
import base64
import hashlib
import json
import os
from pathlib import Path
import struct
import subprocess
import uuid
import zlib

from pg_support import Client, Lab, NO_WINDOW, protect_directory, toolchain
from test_hardware_mounting_gui import fixture
from test_p05_global_restore_gui import COMPENSATION_TABLES

ROOT = Path(__file__).resolve().parents[3]


def logo():
    def chunk(name, body):
        return struct.pack('>I', len(body)) + name + body + struct.pack('>I', zlib.crc32(name + body))
    rows = bytearray()
    for y in range(32):
        rows.append(0)
        for x in range(64):
            wire = 8 <= x < 56 and (y in (15, 16) or x in (9,10,53,54) and 8 <= y <= 23)
            rows.extend((55, 215, 187) if wire else (22, 47, 64))
    return (b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB',64,32,8,2,0,0,0))
            + chunk(b'IDAT',zlib.compress(rows)) + chunk(b'IEND',b''))


def main():
    args = argparse.ArgumentParser()
    args.add_argument('--dll', type=Path, required=True)
    args.add_argument('--frontend', type=Path, required=True)
    args.add_argument('--output', type=Path, required=True)
    a = args.parse_args()
    dll, front, output = a.dll.resolve(strict=True), a.frontend.resolve(strict=True), a.output.resolve()
    assert output.is_relative_to(ROOT/'.local') and not output.exists()
    output.mkdir(parents=True)
    protect_directory(output)
    result = {'serverSha256':hashlib.sha256(dll.read_bytes()).hexdigest(),
              'frontendSha256':hashlib.sha256((front/'app.js').read_bytes()).hexdigest()}
    lab = Lab('p06-document-profile')
    try:
        with lab:
            db = lab.create_database('document-profile')
            ids, password = fixture(lab,db,dll)
            house = lab.sql(db,'SELECT id FROM systemhaus')
            other = str(uuid.uuid4())
            lab.sql(db,f"INSERT INTO customer(id,systemhaus_id,name) VALUES('{other}','{house}','Second synthetic customer')")
            ids.update(other=other,readerUser='hardware-reader',secondUser='hardware-second')
            lab.grant_runtime(db)
            lab.sql(db,f'REVOKE CREATE,TEMPORARY ON DATABASE {db.name} FROM PUBLIC,{db.runtime}; '
                       f'GRANT USAGE,SELECT ON ALL SEQUENCES IN SCHEMA public TO {db.runtime}; '
                       f'GRANT EXECUTE ON FUNCTION rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) TO {db.runtime};')
            for table in COMPENSATION_TABLES:
                lab.sql(db,f'REVOKE ALL ON TABLE {table} FROM {db.runtime}; GRANT SELECT,INSERT ON TABLE {table} TO {db.runtime};')
            assert lab.sql(db, f"SELECT NOT (rolsuper OR rolcreaterole OR rolcreatedb) FROM pg_roles WHERE rolname='{db.runtime}'") == 't'
            assert lab.sql(db, f"SELECT NOT has_schema_privilege('{db.runtime}','public','CREATE') AND NOT has_database_privilege('{db.runtime}',current_database(),'CREATE,TEMP')") == 't'
            result.update(pgVersion=lab.sql('postgres','SHOW server_version'), schema=lab.sql(db,'SELECT max(version) FROM schema_migration'))
            assert result['schema']=='52'
            def start():
                server=lab.start_server(db,dll=dll,frontend=front)
                client=Client(server)
                assert client.login('hardware-admin',password).status==200
                actor=client.request('GET','/api/v1/me').json()['user']['id']
                return server,client,actor
            server,client,actor=start()
            def browse(script, folder):
                folder.mkdir(exist_ok=True)
                env=lab.environment()
                env.update(RACKCLICK_TEST_ORIGIN=server.origin,RACKCLICK_TEST_USERNAME='hardware-admin',
                           RACKCLICK_TEST_PASSWORD=password,RACKCLICK_TEST_OUTPUT=str(folder),RACKCLICK_FIXTURE=json.dumps(ids))
                with (folder/'edge.private.log').open('wb') as log:
                    ran=subprocess.run([str(toolchain()['node']), 'tests/'+script],cwd=ROOT/'development/frontend',
                                       env=env,stdout=log,stderr=subprocess.STDOUT,timeout=240,creationflags=NO_WINDOW)
                assert ran.returncode==0, script
                return json.loads((folder/'browser.json').read_text('utf-8'))['checks']
            result['editor']=browse('browser-document-profile.mjs',output/'editor')
            path='/api/v1/customers/'+ids['customer']
            def read(): return client.request('GET',path+'/document-profile').json()
            def headers(revision):return {'X-RackClick-Actor':actor,'If-Match':f'"{revision}"','Idempotency-Key':str(uuid.uuid4())}
            tech='María & Günter <Equipo> 🔌'
            ids['technician']=tech
            form=dict(technician=tech,projectTitle='Centro de pruebas',notes='Texto documental Ω',logoPngBase64=base64.b64encode(logo()).decode())
            put=client.request('PUT',path+'/document-profile',form,headers(read()['revision']))
            assert put.status==200,('profile',put.status,put.json().get('code'))
            original=read()
            assert original['profile']==form
            server.close()
            server,client,actor=start()
            assert read()==original
            result['hostRestartPersistence']=True
            print_dir=output/'print'
            print_dir.mkdir()
            for kind in ('client','rack','rackLabels'):
                r=client.request('POST',path+'/reports/printable',
                                 dict(reportKind=kind,language='es',rackIds=[] if kind=='client' else [ids['rack']]),headers(original['revision']))
                assert r.status==200,(kind,r.status)
                body=base64.b64decode(r.json()['report']['contentBase64'],validate=True)
                assert hashlib.sha256(body).hexdigest()==r.json()['report']['sha256']
                (print_dir/(kind+'.html')).write_bytes(body)
            result['print']=browse('browser-document-report-print.mjs',print_dir)
            result['result']='PASS'
    finally:
        result['clusterStopped']=not lab.running
        result['hostsStopped']=all(s.process.poll() is not None for s in lab.servers)
        (output/'result.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n','utf-8')
    return 0


if __name__=='__main__':
    raise SystemExit(main())
