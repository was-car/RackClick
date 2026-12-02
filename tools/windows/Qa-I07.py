"""Own persistent I07 schema51 loopback lab. Refuses to run until externally pinned."""
from pathlib import Path, PurePosixPath
import argparse,hashlib,importlib.util,json,os,re,secrets,shutil,subprocess,sys,uuid

ENTRY=Path(__file__).resolve()
SOURCE=ENTRY.parents[2]
ROOT=Path('C:/RackClick_SVR').resolve()
HOME=ROOT/'.local/qa-i07-7780'
POINTER=HOME/'current.json'
SCOPE='i07-077-080-schema51-20261201'
PROFILE='i07-7780'
# Frozen by coordinator after the complete candidate51-04 publication.
MANIFEST_SHA='f8a21c0c47342543f2f86d3d32ef155ca33f8b771dc6a0799644eb4b37cfad97'
DLL_SHA='43ab34fdd85af155fe4e3d6304596a87362e7de88bf2471ecd8d38059bdaef73'
FRONT_SHA='edbf01df528315d56f91a9318d90f60c71e46124f6ea58aa81952fa939c3191f'
CANDIDATE=ROOT/'.local/i07-7780-20261201/candidate51-04'
EDGE=Path('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe')
sys.path.insert(0,str(SOURCE/'tools/windows'))
sys.path.insert(0,str(SOURCE/'development/server/tests'))
_base=None

def sha(path):return hashlib.sha256(Path(path).read_bytes()).hexdigest()
def pinned():
    if not all(re.fullmatch(r'[0-9a-f]{64}',v) for v in (MANIFEST_SHA,DLL_SHA,FRONT_SHA)):
        raise RuntimeError('I07 candidate not pinned; no laboratory is available')

def home_identity():
    if HOME.resolve()!=(ROOT/'.local/qa-i07-7780').resolve() or POINTER.resolve()!=(HOME/'current.json').resolve():
        raise RuntimeError('I07 home identity mismatch; refusing foreign QA')

def safe_directory(value):
    directory=Path(value).resolve()
    if directory.parent!=(ROOT/'.local/labs').resolve() or not re.fullmatch(r'manual-qa-i07-[0-9a-f]{32}',directory.name):
        raise RuntimeError('Invalid I07 directory; refusing foreign QA before credentials')
    return directory

def verify_candidate(path):
    pinned()
    path=Path(path).resolve()
    if sha(path/'CANDIDATE.json')!=MANIFEST_SHA:raise RuntimeError('I07 manifest mismatch')
    manifest=json.loads((path/'CANDIDATE.json').read_text('utf-8-sig'))
    rows=manifest['files'];names=[r['path'] for r in rows]
    if (manifest['schema']!=51 or len(names)!=79 or len(set(names))!=79
            or sum(n.startswith('server/') for n in names)!=61
            or sum(n.startswith('frontend/') for n in names)!=18):
        raise RuntimeError('I07 complete schema51 file set required')
    for row in rows:
        name=row['path']
        if not name.startswith(('server/','frontend/')) or '\\' in name or ':' in name or '..' in PurePosixPath(name).parts:
            raise RuntimeError('I07 candidate path invalid')
        target=(path/name).resolve(strict=True)
        if not target.is_relative_to(path) or not re.fullmatch(r'[0-9a-f]{64}',row['sha256']) or sha(target)!=row['sha256']:
            raise RuntimeError('I07 frozen artifact mismatch')
    if {p.relative_to(path).as_posix() for p in path.rglob('*') if p.is_file()}!=set(names)|{'CANDIDATE.json'}:
        raise RuntimeError('I07 unexpected candidate file')
    if sha(path/'server/RackClick.Server.dll')!=DLL_SHA or sha(path/'frontend/app.js')!=FRONT_SHA:
        raise RuntimeError('I07 entry artifact mismatch')
    return rows

def validate_config(directory,cfg):
    pinned();home_identity()
    if safe_directory(directory)!=directory.resolve() or cfg.get('i07Scope')!=SCOPE:
        raise RuntimeError('I07 scope identity mismatch')
    if cfg.get('profile')!=PROFILE or cfg.get('host')!='127.0.0.1' or cfg.get('directory')!=str(directory):
        raise RuntimeError('I07 profile identity mismatch')
    if any(type(cfg.get(k))is not int or not 1024<=cfg[k]<=65535 for k in ('webPort','pgPort')) or cfg['webPort']==cfg['pgPort']:
        raise RuntimeError('I07 loopback ports invalid')
    if cfg.get('origin')!=f'http://127.0.0.1:{cfg["webPort"]}' or not re.fullmatch(r'rc_db_[0-9a-f]{32}',cfg.get('database','')):
        raise RuntimeError('I07 endpoint/database identity mismatch')
    if (cfg.get('dllSha256')!=DLL_SHA or cfg.get('bundleSha256')!=FRONT_SHA
            or cfg.get('manifestSha256')!=MANIFEST_SHA or cfg.get('candidateSchema')!=51):
        raise RuntimeError('I07 configured artifact pins mismatch')
    if Path(cfg.get('artifactDirectory','')).resolve()!=(directory/'versions/candidate51').resolve():
        raise RuntimeError('I07 artifact directory mismatch')
    parts=dict(part.split('=',1) for part in cfg.get('connection','').split(';') if '=' in part)
    if (set(parts)!={'Host','Port','Database','Username','Password','SSL Mode','Timeout','Command Timeout'}
            or parts.get('Host')!='127.0.0.1' or parts.get('Port')!=str(cfg['pgPort'])
            or parts.get('Database')!=cfg['database'] or parts.get('Username')!='rc_runtime_'+cfg['database'][6:]
            or parts.get('SSL Mode')!='Disable' or not parts.get('Password')):
        raise RuntimeError('I07 restricted runtime connection mismatch')

def artifact_directory(directory,cfg,verify=True):
    validate_config(directory,cfg)
    result=directory/'versions/candidate51'
    verify_candidate(result)
    return result

def load():
    pinned();home_identity()
    pointer=json.loads(POINTER.read_text('utf-8'))
    if pointer.get('i07Scope')!=SCOPE:raise RuntimeError('I07 pointer scope mismatch; refusing credentials')
    directory=safe_directory(pointer['directory'])
    cfg=json.loads((directory/'manual-qa.json').read_text('utf-8'))
    artifact_directory(directory,cfg)
    return directory,cfg

def configure(profile):
    if profile!='manual':raise RuntimeError('Unsupported I07 profile')
    home_identity()
    _base.HOME,_base.POINTER,_base.PROFILE=HOME,POINTER,PROFILE

def toolchain_setup():
    import pg_support as pg
    pg.WORKSPACE=ROOT;pg.SERVER_ROOT=SOURCE/'development/server';pg.DEFAULT_DLL=CANDIDATE/'server/RackClick.Server.dll'
    return pg

def seed(lab,database,artifacts):
    """New synthetic accounts via SQL fixtures; all inventory created by real API."""
    from pg_support import Client,literal
    passwords={'i07-writer':secrets.token_urlsafe(32)}
    initial=lab.bootstrap(database,'i07-writer',passwords['i07-writer'],dll=artifacts/'server/RackClick.Server.dll')
    if initial.returncode:raise RuntimeError('I07 new bootstrap failed; private logs retained')
    if lab.sql(database,'SELECT max(version) FROM schema_migration')!='51':raise RuntimeError('I07 bootstrap schema mismatch')
    lab.grant_runtime(database)
    server=lab.start_server(database,dll=artifacts/'server/RackClick.Server.dll',frontend=artifacts/'frontend')
    try:
        client=Client(server)
        if client.login('i07-writer',passwords['i07-writer']).status!=200:raise RuntimeError('I07 seed login failed')
        me=client.request('GET','/api/v1/me').json();actor=me['user']['id'];client.actor_id=actor;house=me['user']['houseId']
        def accepted(response,status=200):
            if response.status!=status:raise RuntimeError('I07 fixture HTTP request rejected')
            return response.json()
        revision=accepted(client.request('GET','/api/v1/systemhaus'))['revision']
        customer=accepted(client.request('POST','/api/v1/customers',{'name':'I07 synthetic paths Ω'},
            {'If-Match':f'"{revision}"','Idempotency-Key':str(uuid.uuid4()),'X-RackClick-Actor':actor}),201)['resource']['id']
        route='/api/v1/customers/'+customer
        def snapshot():return accepted(client.request('GET',route+'/project'))
        def command(kind,payload):
            revision=snapshot()['revision']
            return accepted(client.request('POST',route+'/commands',{'type':kind,'payload':payload},
                {'If-Match':f'"{revision}"','Idempotency-Key':str(uuid.uuid4()),'X-RackClick-Actor':actor}))['result']['resourceId']
        site=command('site.create',{'name':'I07 Lab Site'})
        building=command('building.create',{'siteId':site,'name':'I07 Lab Building'})
        room=command('room.create',{'buildingId':building,'name':'I07 Lab Room'})
        rack=command('rack.create',{'roomId':room,'name':'I07 Rack','sizeU':24})
        def device(name,kind,count,type_='rj45'):
            payload={'kind':kind,'name':name,'portGroups':[{'type':type_,'count':count,'name':name+' terminals','prefix':'P'}]}
            payload.update({'rackId':rack,'sizeU':1} if kind=='rackEquipment' else {'roomId':room})
            id_=command('device.create',payload)
            p=snapshot();return id_,sorted([port for port in p['ports']if port['deviceId']==id_],key=lambda p:p['gn'])
        dose,dose_ports=device('I07 Dose — explicit passive terminals','dose',2)
        switch,switch_ports=device('I07 switch endpoint','rackEquipment',1)
        endpoint,end_ports=device('I07 end-device endpoint','endDevice',1)
        data_cables=[command('connections.create',{'fromPortId':switch_ports[0]['id'],'toPortId':dose_ports[0]['id'],'note':'I07 patch A','confirmedReservedPortIds':[]}),
                     command('connections.create',{'fromPortId':dose_ports[1]['id'],'toPortId':end_ports[0]['id'],'note':'I07 patch B','confirmedReservedPortIds':[]})]
        ats,ats_ports=device('I07 ATS — alternatives unknown','rackEquipment',4,'power')
        source,source_ports=device('I07 upstream supply endpoints','rackEquipment',2,'power')
        loads,load_ports=device('I07 downstream load endpoints','rackEquipment',2,'power')
        for id_,ports,role in [(ats,ats_ports[:2],'inlet'),(ats,ats_ports[2:],'outlet'),(source,source_ports,'outlet'),(loads,load_ports,'inlet')]:
            command('ports.update',{'deviceId':id_,'groupId':ports[0]['groupId'],'groupType':'power','portIds':[p['id']for p in ports],'changes':{'powerRole':role}})
        ac_cables=[]
        for a,b in list(zip(source_ports,ats_ports[:2]))+list(zip(ats_ports[2:],load_ports)):
            ac_cables.append(command('connections.create',{'fromPortId':a['id'],'toPortId':b['id'],'note':'I07 AC external dependency only','confirmedReservedPortIds':[]}))
        ids={'house':house,'admin':actor,'customer':customer,'site':site,'building':building,'room':room,'rack':rack,
             'dose':dose,'ats':ats,'dataCables':data_cables,'acCables':ac_cables,
             'i07':{'deviceId':dose,'acDeviceId':ats,'reader':'i07-reader','peer':'i07-peer'}}
        sql=['BEGIN;'];base_group=str(uuid.uuid4())
        sql.append(f"INSERT INTO user_group VALUES('{base_group}','{house}','I07 base read');")
        sql.append(f"INSERT INTO permission_grant VALUES('{uuid.uuid4()}','{house}','{base_group}','systemhaus.read',NULL,NULL);")
        for name,caps in [('i07-peer',('inventory.read','inventory.edit')),('i07-reader',('inventory.read',))]:
            user,group=str(uuid.uuid4()),str(uuid.uuid4());ids[name]=user
            sql.extend([f"INSERT INTO app_user(id,systemhaus_id,username,password_hash) SELECT '{user}',systemhaus_id,{literal(name)},password_hash FROM app_user WHERE id='{actor}';",
                f"INSERT INTO user_group VALUES('{group}','{house}',{literal(name+' scope')});",
                f"INSERT INTO user_group_member VALUES('{house}','{user}','{base_group}'),('{house}','{user}','{group}');"])
            for cap in caps:sql.append(f"INSERT INTO permission_grant VALUES('{uuid.uuid4()}','{house}','{group}',{literal(cap)},'{customer}',NULL);")
        lab.sql(database,'\n'.join(sql+['COMMIT;']),sensitive=True)
        for name in ('i07-peer','i07-reader'):
            passwords[name]=secrets.token_urlsafe(32)
            revision=lab.sql(database,'SELECT revision FROM systemhaus')
            accepted(client.request('POST',f'/api/v1/admin/users/{ids[name]}/password',{'password':passwords[name]},
                {'If-Match':f'"{revision}"','Idempotency-Key':str(uuid.uuid4()),'X-RackClick-Actor':actor}))
        final=snapshot()
        if any(d['properties'].get('rackclickInternalTopologyV1',{}).get('nodes')for d in final['devices']):raise RuntimeError('I07 seed must not preconfigure internal maps')
        return ids,passwords
    finally:server.close()

def prepare():
    pinned();home_identity()
    if POINTER.exists():return load()
    verify_candidate(CANDIDATE)
    pg=toolchain_setup()
    from test_i03_group_role_matrix import MatrixLab
    lab=MatrixLab('manual-qa-i07');directory=safe_directory(lab.directory);artifacts=directory/'versions/candidate51'
    try:
        shutil.copytree(CANDIDATE,artifacts);verify_candidate(artifacts)
        lab.start();database=lab.create_database('persistent-i07-7780');ids,passwords=seed(lab,database,artifacts)
        roles=[{'username':'i07-writer','role':'global synthetic administrator; read/edit/delete','userId':ids['admin']},
               {'username':'i07-peer','role':'customer read/edit, no delete','userId':ids['i07-peer']},
               {'username':'i07-reader','role':'customer read only','userId':ids['i07-reader']}]
        cfg={'i07Scope':SCOPE,'profile':PROFILE,'directory':str(directory),'host':'127.0.0.1',
             'webPort':pg.free_port(),'pgPort':lab.port,'database':database.name,'connection':database.connection(lab.port),
             'dllSha256':DLL_SHA,'bundleSha256':FRONT_SHA,'manifestSha256':MANIFEST_SHA,'candidateSchema':51,
             'artifactDirectory':str(artifacts),'fixture':ids,'accounts':roles,'customers':[{'id':ids['customer'],'name':'I07 synthetic paths Ω'}]}
        cfg['origin']=f'http://127.0.0.1:{cfg["webPort"]}'
        validate_config(directory,cfg)
        (directory/'manual-qa.json').write_text(json.dumps(cfg,indent=2,ensure_ascii=False),'utf-8')
        (directory/'accounts.private.json').write_text(json.dumps(passwords),'utf-8')
        access=f'QA I07 77–80 · synthetic schema51 loopback laboratory\nURL: {cfg["origin"]}\n\n'
        access+='\n\n'.join(f'{r["username"]} · {r["role"]}\nPassword: {passwords[r["username"]]}'for r in roles)
        access+='\n\nPrivate local credentials. Do not share or include in screenshots. Stop/reopen preserves this lab. Not D, VM or installed QA.\n'
        (directory/'ACCESO-PRIVADO.txt').write_text(access,'utf-8-sig')
    finally:lab.close()
    POINTER.write_text(json.dumps({'i07Scope':SCOPE,'directory':str(directory)}),'utf-8')
    return directory,cfg

def open_qa(directory,cfg):
    guide=ROOT/'GUIA-QA-I07.html'
    if not guide.is_file()or not EDGE.is_file():raise RuntimeError('I07 guide or native Edge missing')
    profile=HOME/'edge-profile';profile.mkdir(exist_ok=True)
    import pg_support
    pg_support.protect_directory(profile)
    subprocess.Popen([str(EDGE),'--user-data-dir='+str(profile),'--no-first-run','--no-default-browser-check','--new-window',guide.as_uri(),cfg['origin']],stdin=subprocess.DEVNULL,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
    os.startfile(str(directory/'ACCESO-PRIVADO.txt'))

def bind_base():
    global _base
    spec=importlib.util.spec_from_file_location('i07_reused_qa_local',SOURCE/'tools/windows/Qa-Local.py')
    base=importlib.util.module_from_spec(spec);spec.loader.exec_module(base)
    base.ROOT=ROOT;base.__file__=str(ENTRY)
    base.configure,base.load,base.prepare=configure,load,prepare
    base.artifact_directory=artifact_directory;base.toolchain=toolchain_setup().toolchain
    _base=base;configure('manual');return base

def main():
    pinned() # No home, account, DB or candidate IO before the final external pins exist.
    base=bind_base()
    for key in list(os.environ):
        if key.upper().startswith(('RACKCLICK_','PG','DOTNET_','CORECLR_','COR_','COMPLUS_','ASPNETCORE_','CONNECTIONSTRINGS','MFAKEYSTORE')):os.environ.pop(key,None)
    os.environ['MfaKeyStore__Enabled']='false'
    if len(sys.argv)>1 and sys.argv[1]=='open':
        parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('action',choices=('open',));parser.add_argument('--profile',choices=('manual',),default='manual');parser.parse_args()
        HOME.mkdir(parents=True,exist_ok=True);base.protect_directory(HOME)
        import msvcrt
        with(HOME/'control.lock').open('a+b')as lock:
            lock.seek(0);msvcrt.locking(lock.fileno(),msvcrt.LK_NBLCK,1)
            directory,cfg=load()
            if not base.ready(directory,cfg):raise RuntimeError('Start I07 QA before opening it')
            open_qa(directory,cfg)
        return
    base.main()

if __name__=='__main__':
    try:main()
    except Exception as error:
        print(f'I07 QA failed: {type(error).__name__}; inspect only private I07 logs. Candidate may still be unpinned.',file=sys.stderr)
        sys.exit(1)
