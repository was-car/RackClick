"""Verify cable colour is materialized by the server, once, for the creating owner."""
import argparse
import hashlib
import json
import uuid
from pathlib import Path

from pg_support import Client, Lab
from test_p08_personal_settings import prepare_runtime, seed


def run(candidate, output):
    dll=candidate/'server/RackClick.Server.dll'
    assert output.resolve().is_relative_to((Path(__file__).resolve().parents[3]/'.local').resolve())
    output.mkdir(parents=True,exist_ok=False)
    with Lab('p08-precedence') as lab:
        db=lab.create_database('precedence')
        ids,password=seed(lab,db,dll,'pairs','unassigned')
        prepare_runtime(lab,db)
        server=lab.start_server(db,dll=dll,frontend=candidate/'frontend')
        admin=Client(server);reader=Client(server)
        assert admin.login('move-admin',password).status==reader.login('move-reader',password).status==200
        actors={client:client.request('GET','/api/v1/me').json()['user']['id'] for client in (admin,reader)}
        route='/api/v1/customers/'+ids['customer']
        colors='/api/v1/me/category-colors'
        def revision():
            return admin.request('GET',route+'/project').json()['revision']
        def headers(client,etag):
            return {'Idempotency-Key':str(uuid.uuid4()),'If-Match':etag,'X-RackClick-Actor':actors[client]}
        def action(client,kind,payload,status):
            response=client.request('POST',route+'/commands',{'type':kind,'payload':payload},headers(client,f'"{revision()}"'))
            assert response.status==status,(kind,response.status,response.json().get('error'))
            return response.json()
        def create(client,a,b,status=200,**opts):
            return action(client,'connections.create',{'fromPortId':ids[a],'toPortId':ids[b],**opts},status)
        def choose(client,value):
            current=client.request('GET',colors)
            assert current.status==200
            response=client.request('POST',colors,{'colors':{'Patch Panel↔Switch':value}},headers(client,current.headers['etag']))
            assert response.status==200
        def cable_map():
            return {r['id']:r['color'] for r in admin.request('GET',route+'/project').json()['connections']}
        original=cable_map()
        start=revision()
        choose(reader,'#3b82f6')
        assert not admin.request('GET',colors).json()['colors']
        create(reader,'pa2','pb2',403)
        assert cable_map()==original and revision()==start
        fallback=create(admin,'pa2','pb2')['result']['resourceId']
        assert cable_map()==original|{fallback:None}
        choose(admin,'#ef4444')
        automatic=create(admin,'pa3','pb3',color=None)['result']['resourceId']
        manual=create(admin,'pa4','pb4',color='#60a5fa')['result']['resourceId']
        expected=original|{fallback:None,automatic:'#ef4444',manual:'#60a5fa'}
        assert cable_map()==expected
        after=revision()
        choose(admin,'#10b981')
        assert cable_map()==expected and revision()==after
        action(admin,'connections.update',{'connectionId':automatic,'note':'Keep the originally selected pair colour'},200)
        assert cable_map()==expected
        pg=lab.sql('postgres','SHOW server_version')
        assert len(expected)==4
    result={'result':'PASS','serverSha256':hashlib.sha256(dll.read_bytes()).hexdigest(),'postgresql':pg,
            'readerSetOwnPair':True,'readerCreateDenied':True,'fallback':None,'pair':'#ef4444','manual':'#60a5fa',
            'earlierCablesUntouchedOnPreferenceAndNoteChange':True,'originalCableCount':len(original),
            'finalCableCount':len(expected),'clusterStopped':not lab.running,'hostsStopped':all(s.process.poll() is not None for s in lab.servers)}
    (output/'result.json').write_text(json.dumps(result,indent=2)+'\n','utf-8')


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--candidate',type=Path,required=True)
    p.add_argument('--output',type=Path,required=True)
    opts=p.parse_args()
    run(opts.candidate.resolve(strict=True),opts.output.resolve())
