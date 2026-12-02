"""Own persistent A02 administrative acceptance lab; never opens D or other QA."""
from pathlib import Path, PurePosixPath
import argparse,hashlib,importlib.util,json,os,re,secrets,shutil,subprocess,sys,uuid

ENTRY=Path(__file__).resolve()
SOURCE=ENTRY.parents[2]
ROOT=Path('C:/RackClick_SVR').resolve()
HOME=ROOT/'.local/qa-a02-8690'
POINTER=HOME/'current.json'
SCOPE='a02-086-090-schema51-20261201'
PROFILE='a02-8690'
# Frozen by coordinator after the complete candidate51-04 publication.
MANIFEST_SHA='cb7ba29a212a77fed45b4a8c6a74cd07f446e3f5e9ec15bacf30474796c6f618'
DLL_SHA='7e5fab714915a74a972dfd94bb938706e8f18e074aea07a6da902abc1a0d1b80'
FRONT_SHA='edbf01df528315d56f91a9318d90f60c71e46124f6ea58aa81952fa939c3191f'
CANDIDATE=ROOT/'.local/a01-8185-20261201/candidate51-a01-01'
EDGE=Path('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe')
sys.path.insert(0,str(SOURCE/'tools/windows'))
sys.path.insert(0,str(SOURCE/'development/server/tests'))
_base=None

def sha(path):return hashlib.sha256(Path(path).read_bytes()).hexdigest()
def pinned():
    if not all(re.fullmatch(r'[0-9a-f]{64}',v) for v in (MANIFEST_SHA,DLL_SHA,FRONT_SHA)):
        raise RuntimeError('A02 candidate not pinned; no laboratory is available')

def home_identity():
    if HOME.resolve()!=(ROOT/'.local/qa-a02-8690').resolve() or POINTER.resolve()!=(HOME/'current.json').resolve():
        raise RuntimeError('A02 home identity mismatch; refusing foreign QA')

def safe_directory(value):
    directory=Path(value).resolve()
    if directory.parent!=(ROOT/'.local/labs').resolve() or not re.fullmatch(r'manual-qa-a02-[0-9a-f]{32}',directory.name):
        raise RuntimeError('Invalid A02 directory; refusing foreign QA before credentials')
    return directory

def verify_candidate(path):
    pinned()
    path=Path(path).resolve()
    if sha(path/'CANDIDATE.json')!=MANIFEST_SHA:raise RuntimeError('A02 manifest mismatch')
    manifest=json.loads((path/'CANDIDATE.json').read_text('utf-8-sig'))
    rows=manifest['files'];names=[r['path'] for r in rows]
    if (manifest['schema']!=51 or len(names)!=79 or len(set(names))!=79
            or sum(n.startswith('server/') for n in names)!=61
            or sum(n.startswith('frontend/') for n in names)!=18):
        raise RuntimeError('A02 complete schema51 file set required')
    for row in rows:
        name=row['path']
        if not name.startswith(('server/','frontend/')) or '\\' in name or ':' in name or '..' in PurePosixPath(name).parts:
            raise RuntimeError('A02 candidate path invalid')
        target=(path/name).resolve(strict=True)
        if not target.is_relative_to(path) or not re.fullmatch(r'[0-9a-f]{64}',row['sha256']) or sha(target)!=row['sha256']:
            raise RuntimeError('A02 frozen artifact mismatch')
    if {p.relative_to(path).as_posix() for p in path.rglob('*') if p.is_file()}!=set(names)|{'CANDIDATE.json'}:
        raise RuntimeError('A02 unexpected candidate file')
    if sha(path/'server/RackClick.Server.dll')!=DLL_SHA or sha(path/'frontend/app.js')!=FRONT_SHA:
        raise RuntimeError('A02 entry artifact mismatch')
    return rows

def validate_config(directory,cfg):
    pinned();home_identity()
    if safe_directory(directory)!=directory.resolve() or cfg.get('a02Scope')!=SCOPE:
        raise RuntimeError('A02 scope identity mismatch')
    if cfg.get('profile')!=PROFILE or cfg.get('host')!='127.0.0.1' or cfg.get('directory')!=str(directory):
        raise RuntimeError('A02 profile identity mismatch')
    if any(type(cfg.get(k))is not int or not 1024<=cfg[k]<=65535 for k in ('webPort','pgPort')) or cfg['webPort']==cfg['pgPort']:
        raise RuntimeError('A02 loopback ports invalid')
    if cfg.get('origin')!=f'http://127.0.0.1:{cfg["webPort"]}' or not re.fullmatch(r'rc_db_[0-9a-f]{32}',cfg.get('database','')):
        raise RuntimeError('A02 endpoint/database identity mismatch')
    if (cfg.get('dllSha256')!=DLL_SHA or cfg.get('bundleSha256')!=FRONT_SHA
            or cfg.get('manifestSha256')!=MANIFEST_SHA or cfg.get('candidateSchema')!=51):
        raise RuntimeError('A02 configured artifact pins mismatch')
    if Path(cfg.get('artifactDirectory','')).resolve()!=(directory/'versions/candidate51').resolve():
        raise RuntimeError('A02 artifact directory mismatch')
    parts=dict(part.split('=',1) for part in cfg.get('connection','').split(';') if '=' in part)
    if (set(parts)!={'Host','Port','Database','Username','Password','SSL Mode','Timeout','Command Timeout'}
            or parts.get('Host')!='127.0.0.1' or parts.get('Port')!=str(cfg['pgPort'])
            or parts.get('Database')!=cfg['database'] or parts.get('Username')!='rc_runtime_'+cfg['database'][6:]
            or parts.get('SSL Mode')!='Disable' or not parts.get('Password')):
        raise RuntimeError('A02 restricted runtime connection mismatch')

def artifact_directory(directory,cfg,verify=True):
    validate_config(directory,cfg)
    result=directory/'versions/candidate51'
    verify_candidate(result)
    return result

def load():
    pinned();home_identity()
    pointer=json.loads(POINTER.read_text('utf-8'))
    if pointer.get('a02Scope')!=SCOPE:raise RuntimeError('A02 pointer scope mismatch; refusing credentials')
    directory=safe_directory(pointer['directory'])
    cfg=json.loads((directory/'manual-qa.json').read_text('utf-8'))
    artifact_directory(directory,cfg)
    return directory,cfg

def configure(profile):
    if profile!='manual':raise RuntimeError('Unsupported A02 profile')
    home_identity()
    _base.HOME,_base.POINTER,_base.PROFILE=HOME,POINTER,PROFILE

def toolchain_setup():
    import pg_support as pg
    pg.WORKSPACE=ROOT;pg.SERVER_ROOT=SOURCE/'development/server';pg.DEFAULT_DLL=CANDIDATE/'server/RackClick.Server.dll'
    return pg

def seed(lab,database,artifacts):
    """Reuses the relational fixture; all identities/passwords are synthetic/new."""
    from pg_support import Client,literal
    from test_admin_group_relations_gui import fixture
    data,password=fixture(lab,database,artifacts/'server/RackClick.Server.dll')
    ids=data['ids'];house=lab.sql(database,'SELECT id FROM systemhaus')
    # Keep portal authority independent from the two customer permission paths.
    base,alternate=str(uuid.uuid4()),str(uuid.uuid4())
    lab.sql(database,f"BEGIN; INSERT INTO user_group VALUES('{base}','{house}','A02 portal base'); "
        f"INSERT INTO permission_grant VALUES('{uuid.uuid4()}','{house}','{base}','systemhaus.read',NULL,NULL); "
        f"INSERT INTO user_group_member VALUES('{house}','{ids['person']}','{base}'); "
        f"UPDATE app_user SET username='a02-technician' WHERE id='{ids['person']}'; "
        f"INSERT INTO app_user(id,systemhaus_id,username,password_hash) SELECT '{alternate}',systemhaus_id,'a02-admin-alt',password_hash FROM app_user WHERE id='{ids['admin']}'; "
        f"INSERT INTO user_group_member SELECT systemhaus_id,'{alternate}',group_id FROM user_group_member WHERE user_id='{ids['admin']}'; "
        f"INSERT INTO permission_grant VALUES('{uuid.uuid4()}','{house}','{ids['readerGroup']}','inventory.read','{ids['c1']}',NULL); COMMIT;",sensitive=True)
    ids.update(house=house,alternate=alternate,portalGroup=base,customer=ids['c1'])
    lab.grant_runtime(database)
    server=lab.start_server(database,dll=artifacts/'server/RackClick.Server.dll',frontend=artifacts/'frontend')
    passwords={'relations-admin':password}
    try:
        client=Client(server)
        if client.login('relations-admin',password).status!=200:raise RuntimeError('A02 seed login failed')
        client.actor_id=ids['admin']
        def accepted(response,status=200):
            if response.status!=status:raise RuntimeError('A02 fixture HTTP request rejected')
            return response.json()
        for name,user in [('a02-admin-alt',alternate),('a02-technician',ids['person']),('relations-reader',ids['reader'])]:
            passwords[name]=secrets.token_urlsafe(32)
            revision=lab.sql(database,'SELECT revision FROM systemhaus')
            accepted(client.request('POST',f'/api/v1/admin/users/{user}/password',{'password':passwords[name]},
                {'If-Match':f'"{revision}"','Idempotency-Key':str(uuid.uuid4()),'X-RackClick-Actor':ids['admin']}))
        route='/api/v1/customers/'+ids['customer']
        def command(kind,payload):
            snap=accepted(client.request('GET',route+'/project'));revision=snap['revision']
            return accepted(client.request('POST',route+'/commands',{'type':kind,'payload':payload},
                {'If-Match':f'"{revision}"','Idempotency-Key':str(uuid.uuid4()),'X-RackClick-Actor':ids['admin']}))['result']['resourceId']
        ids['site']=command('site.create',{'name':'A02 Site'})
        ids['building']=command('building.create',{'siteId':ids['site'],'name':'A02 Building'})
        ids['room']=command('room.create',{'buildingId':ids['building'],'name':'A02 Room'})
        ids['rack']=command('rack.create',{'roomId':ids['room'],'name':'A02 Rack','sizeU':24})
        if lab.sql(database,'SELECT count(*),max(version) FROM schema_migration')!='51|51':raise RuntimeError('A02 schema mismatch')
        return ids,passwords
    finally:server.close()


def prepare():
    pinned();home_identity()
    if POINTER.exists():return load()
    verify_candidate(CANDIDATE)
    pg=toolchain_setup()
    from test_i03_group_role_matrix import MatrixLab
    lab=MatrixLab('manual-qa-a02');directory=safe_directory(lab.directory);artifacts=directory/'versions/candidate51'
    try:
        shutil.copytree(CANDIDATE,artifacts);verify_candidate(artifacts)
        lab.start();database=lab.create_database('persistent-a02-8690');ids,passwords=seed(lab,database,artifacts)
        roles=[{'username':'relations-admin','role':'Global synthetic administrator','userId':ids['admin']},
            {'username':'a02-admin-alt','role':'Independent global synthetic administrator','userId':ids['alternate']},
            {'username':'a02-technician','role':'Two explicit customer permission paths, edit through u1','userId':ids['person']},
            {'username':'relations-reader','role':'Portal reader, no administration','userId':ids['reader']}]
        cfg={'a02Scope':SCOPE,'profile':PROFILE,'directory':str(directory),'host':'127.0.0.1',
             'webPort':pg.free_port(),'pgPort':lab.port,'database':database.name,'connection':database.connection(lab.port),
             'dllSha256':DLL_SHA,'bundleSha256':FRONT_SHA,'manifestSha256':MANIFEST_SHA,'candidateSchema':51,
             'artifactDirectory':str(artifacts),'fixture':ids,'accounts':roles,'customers':[{'id':ids['customer'],'name':'Cliente <b>literal</b>'}]}
        cfg['origin']=f'http://127.0.0.1:{cfg["webPort"]}'
        validate_config(directory,cfg)
        (directory/'manual-qa.json').write_text(json.dumps(cfg,indent=2,ensure_ascii=False),'utf-8')
        (directory/'accounts.private.json').write_text(json.dumps(passwords),'utf-8')
        access=f'QA A02 86-90 | schema51 | not D or installed QA\nURL: {cfg["origin"]}\n\n'
        access+='\n\n'.join(f'{r["username"]} | {r["role"]}\nPassword: {passwords[r["username"]]}'for r in roles)
        access+='\n\nUse separate browser profiles for different users. Private local credentials. Never share them or include them in screenshots. Stop/reopen preserves this lab.\n'
        (directory/'ACCESO-PRIVADO.txt').write_text(access,'utf-8-sig')
    finally:lab.close()
    POINTER.write_text(json.dumps({'a02Scope':SCOPE,'directory':str(directory)}),'utf-8')
    public={'scope':SCOPE,'id':directory.name,'origin':cfg['origin'],'candidateManifestSha256':MANIFEST_SHA,'fixture':ids,'accounts':[r['username']for r in roles],'passwordsIncluded':False}
    (HOME/'PUBLIC-INFO.json').write_text(json.dumps(public,ensure_ascii=False,indent=2)+'\n','utf-8')
    return directory,cfg


def open_qa(directory,cfg):
    guide=ROOT/'GUIA-QA-A02.html'
    if not guide.is_file()or not EDGE.is_file():raise RuntimeError('A02 guide or native Edge missing')
    profile=HOME/'edge-profile';profile.mkdir(exist_ok=True)
    import pg_support
    pg_support.protect_directory(profile)
    subprocess.Popen([str(EDGE),'--user-data-dir='+str(profile),'--no-first-run','--no-default-browser-check','--new-window',guide.as_uri(),cfg['origin']],stdin=subprocess.DEVNULL,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
    os.startfile(str(directory/'ACCESO-PRIVADO.txt'))

def bind_base():
    global _base
    spec=importlib.util.spec_from_file_location('a02_reused_qa_local',SOURCE/'tools/windows/Qa-Local.py')
    base=importlib.util.module_from_spec(spec);spec.loader.exec_module(base)
    base.ROOT=ROOT;base.__file__=str(ENTRY)
    base.configure,base.load,base.prepare=configure,load,prepare
    base.artifact_directory=artifact_directory;base.toolchain=toolchain_setup().toolchain
    _base=base;configure('manual');return base

def main():
    pinned() # No home, account, DB or candidate IO before the final external pins exist.
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('action',choices=('start','stop','status','open','_serve','_worker'))
    parser.add_argument('--profile',choices=('manual',),default='manual')
    args=parser.parse_args()
    base=bind_base()
    for key in list(os.environ):
        if key.upper().startswith(('RACKCLICK_','PG','DOTNET_','CORECLR_','COR_','COMPLUS_','ASPNETCORE_','CONNECTIONSTRINGS','MFAKEYSTORE')):os.environ.pop(key,None)
    os.environ['MfaKeyStore__Enabled']='false'
    if args.action=='open':
        HOME.mkdir(parents=True,exist_ok=True);base.protect_directory(HOME)
        import msvcrt
        with(HOME/'control.lock').open('a+b')as lock:
            lock.seek(0);msvcrt.locking(lock.fileno(),msvcrt.LK_NBLCK,1)
            directory,cfg=load()
            if not base.ready(directory,cfg):raise RuntimeError('Start A02 QA before opening it')
            open_qa(directory,cfg)
        return
    base.main()

if __name__=='__main__':
    try:main()
    except Exception as error:
        print(f'A02 QA failed: {type(error).__name__}; inspect only private A02 logs. Candidate may still be unpinned.',file=sys.stderr)
        sys.exit(1)
