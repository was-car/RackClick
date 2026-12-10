"""Generate real report files for desktop reader tests, in a disposable Windows/PG cluster."""
import argparse
import base64
import hashlib
import json
import uuid
from pathlib import Path

from pg_support import Client, Lab
from test_document_profile_gui import logo
from test_inventory_spreadsheet_reports_gui import fixture
from test_p05_global_restore_gui import COMPENSATION_TABLES

ROOT = Path(__file__).resolve().parents[3]


def sha(data):
    return hashlib.sha256(data).hexdigest()


def run(candidate, output):
    dll = candidate / 'server/RackClick.Server.dll'
    frontend = candidate / 'frontend'
    assert output.resolve().is_relative_to((ROOT / '.local').resolve())
    output.mkdir(parents=True, exist_ok=False)
    receipts = []
    with Lab('p07-reader-artifacts') as lab:
        db = lab.create_database('customer-reports')
        ids, password = fixture(lab, db, dll)
        lab.grant_runtime(db)
        lab.sql(db, f'REVOKE CREATE,TEMPORARY ON DATABASE {db.name} FROM PUBLIC,{db.runtime}; '
                f'GRANT USAGE,SELECT ON ALL SEQUENCES IN SCHEMA public TO {db.runtime}; '
                f'GRANT EXECUTE ON FUNCTION rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) TO {db.runtime}')
        for table in COMPENSATION_TABLES:
            lab.sql(db, f'REVOKE ALL ON TABLE {table} FROM {db.runtime}; GRANT SELECT,INSERT ON TABLE {table} TO {db.runtime}')
        server = lab.start_server(db, dll=dll, frontend=frontend)
        c = Client(server)
        assert c.login('move-admin',password).status == 200
        path = '/api/v1/customers/' + ids['customer']
        actor = c.request('GET','/api/v1/me').json()['user']['id']
        def revision():
            return c.request('GET',path+'/document-profile').json()['revision']
        def headers():
            return {'X-RackClick-Actor':actor,'If-Match':f'"{revision()}"','Idempotency-Key':str(uuid.uuid4())}
        technician = 'María & Günter <Equipo> 🔌'
        profile = dict(technician=technician,projectTitle='RackClick · Sede 東京',notes='Proyecto de laboratorio',logoPngBase64=base64.b64encode(logo()).decode())
        put = c.request('PUT',path+'/document-profile',profile,headers())
        assert put.status == 200, ('profile',put.status,put.json().get('error'))
        rack = lab.sql(db, f"SELECT id FROM inventory_rack WHERE customer_id='{ids['customer']}' ORDER BY name,id LIMIT 1")
        for kind in ('ports','connections'):
            for fmt in ('xlsx','csv'):
                data = dict(reportKind=kind, query='',status='all',family='all',rackId=None)
                save_report(c,path,headers,fmt,kind+'.'+fmt,data,output,receipts)
        for language in ('es','de','en'):
            for kind in ('client','rack','rackLabels'):
                data = dict(reportKind=kind,language=language,rackIds=[] if kind=='client' else [rack])
                save_report(c,path,headers,'printable',kind+'-'+language+'.html',data,output,receipts)
        for face in ('front','rear'):
            save_report(c,path,headers,'rack-svg',face+'.svg',dict(rackId=rack,face=face,language='es'),output,receipts)
        save_report(c,path,headers,'xls-html','rack.xls',dict(rackId=rack),output,receipts)
        pg=lab.sql('postgres','SHOW server_version')
        schema=int(lab.sql(db,'SELECT max(version) FROM schema_migration'))
    record=dict(schema=schema,postgresql=pg,clusterStopped=not lab.running,hostsStopped=all(s.process.poll() is not None for s in lab.servers),
                serverSha256=sha(dll.read_bytes()),frontendSha256=sha((frontend/'app.js').read_bytes()),files=receipts)
    (output/'artifacts.json').write_text(json.dumps(record,ensure_ascii=False,indent=2)+'\n','utf-8')
    return record


def save_report(client,path,headers,route,name,payload,output,receipts):
    response=client.request('POST',path+'/reports/'+route,payload,headers())
    assert response.status==200,(name,response.status,response.json().get('error'))
    item=response.json()['report']
    raw=base64.b64decode(item['contentBase64'],validate=True)
    assert len(raw)==item['byteLength'] and sha(raw)==item['sha256']
    (output/name).write_bytes(raw)
    receipts.append(dict(file=name,bytes=len(raw),sha256=sha(raw),mime=item['contentType']))


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--candidate',type=Path,required=True)
    parser.add_argument('--output',type=Path,required=True)
    args=parser.parse_args()
    print(len(run(args.candidate.resolve(strict=True),args.output.resolve())['files']))
