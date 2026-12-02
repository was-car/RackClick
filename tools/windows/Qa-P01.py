"""Own persistent P01 administrative acceptance lab; never opens D or other QA."""
from pathlib import Path, PurePosixPath
import argparse,hashlib,importlib.util,json,os,re,secrets,shutil,subprocess,sys,uuid

ENTRY=Path(__file__).resolve()
SOURCE=ENTRY.parents[2]
ROOT=Path('C:/RackClick_SVR').resolve()
HOME=ROOT/'.local/qa-p01-101107'
POINTER=HOME/'current.json'
SCOPE='p01-101-107-schema51-20261201'
PROFILE='p01-101107'
# Reuses the reviewed complete P01 candidate; no build or installed-system change.
MANIFEST_SHA='2b9c00ebd4068e9e3ee0a52d78666f95ea4839966c6798f01fa884041eeea5cf'
DLL_SHA='e2ac336b9a02b4b2b01d7b58c586ef6b4b6ed8f8e0bb14906d006f9faed528c2'
FRONT_SHA='b02b312b47b936131dbe451ef7880117b4031676c9d88779426d55f0efb9253d'
CANDIDATE=ROOT/'.local/p01-101107-20261201/candidate51-p01-02'
EDGE=Path('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe')
sys.path.insert(0,str(SOURCE/'tools/windows'))
sys.path.insert(0,str(SOURCE/'development/server/tests'))
_base=None

def sha(path):return hashlib.sha256(Path(path).read_bytes()).hexdigest()
def pinned():
    if not all(re.fullmatch(r'[0-9a-f]{64}',v) for v in (MANIFEST_SHA,DLL_SHA,FRONT_SHA)):
        raise RuntimeError('P01 candidate not pinned; no laboratory is available')

def home_identity():
    if HOME.resolve()!=(ROOT/'.local/qa-p01-101107').resolve() or POINTER.resolve()!=(HOME/'current.json').resolve():
        raise RuntimeError('P01 home identity mismatch; refusing foreign QA')

def safe_directory(value):
    directory=Path(value).resolve()
    if directory.parent!=(ROOT/'.local/labs').resolve() or not re.fullmatch(r'manual-qa-p01-[0-9a-f]{32}',directory.name):
        raise RuntimeError('Invalid P01 directory; refusing foreign QA before credentials')
    return directory

def verify_candidate(path):
    pinned()
    path=Path(path).resolve()
    if sha(path/'CANDIDATE.json')!=MANIFEST_SHA:raise RuntimeError('P01 manifest mismatch')
    manifest=json.loads((path/'CANDIDATE.json').read_text('utf-8-sig'))
    rows=manifest['files'];names=[r['path'] for r in rows]
    if (manifest['schema']!=51 or len(names)!=79 or len(set(names))!=79
            or sum(n.startswith('server/') for n in names)!=61
            or sum(n.startswith('frontend/') for n in names)!=18):
        raise RuntimeError('P01 complete schema51 file set required')
    for row in rows:
        name=row['path']
        if not name.startswith(('server/','frontend/')) or '\\' in name or ':' in name or '..' in PurePosixPath(name).parts:
            raise RuntimeError('P01 candidate path invalid')
        target=(path/name).resolve(strict=True)
        if not target.is_relative_to(path) or not re.fullmatch(r'[0-9a-f]{64}',row['sha256']) or sha(target)!=row['sha256']:
            raise RuntimeError('P01 frozen artifact mismatch')
    if {p.relative_to(path).as_posix() for p in path.rglob('*') if p.is_file()}!=set(names)|{'CANDIDATE.json'}:
        raise RuntimeError('P01 unexpected candidate file')
    if sha(path/'server/RackClick.Server.dll')!=DLL_SHA or sha(path/'frontend/app.js')!=FRONT_SHA:
        raise RuntimeError('P01 entry artifact mismatch')
    return rows

def validate_config(directory,cfg):
    pinned();home_identity()
    if safe_directory(directory)!=directory.resolve() or cfg.get('p01Scope')!=SCOPE:
        raise RuntimeError('P01 scope identity mismatch')
    if cfg.get('profile')!=PROFILE or cfg.get('host')!='127.0.0.1' or cfg.get('directory')!=str(directory):
        raise RuntimeError('P01 profile identity mismatch')
    if any(type(cfg.get(k))is not int or not 1024<=cfg[k]<=65535 for k in ('webPort','pgPort')) or cfg['webPort']==cfg['pgPort']:
        raise RuntimeError('P01 loopback ports invalid')
    if cfg.get('origin')!=f'http://127.0.0.1:{cfg["webPort"]}' or not re.fullmatch(r'rc_db_[0-9a-f]{32}',cfg.get('database','')):
        raise RuntimeError('P01 endpoint/database identity mismatch')
    if (cfg.get('dllSha256')!=DLL_SHA or cfg.get('bundleSha256')!=FRONT_SHA
            or cfg.get('manifestSha256')!=MANIFEST_SHA or cfg.get('candidateSchema')!=51):
        raise RuntimeError('P01 configured artifact pins mismatch')
    if Path(cfg.get('artifactDirectory','')).resolve()!=(directory/'versions/candidate51').resolve():
        raise RuntimeError('P01 artifact directory mismatch')
    parts=dict(part.split('=',1) for part in cfg.get('connection','').split(';') if '=' in part)
    if (set(parts)!={'Host','Port','Database','Username','Password','SSL Mode','Timeout','Command Timeout'}
            or parts.get('Host')!='127.0.0.1' or parts.get('Port')!=str(cfg['pgPort'])
            or parts.get('Database')!=cfg['database'] or parts.get('Username')!='rc_runtime_'+cfg['database'][6:]
            or parts.get('SSL Mode')!='Disable' or not parts.get('Password')):
        raise RuntimeError('P01 restricted runtime connection mismatch')

def artifact_directory(directory,cfg,verify=True):
    validate_config(directory,cfg)
    result=directory/'versions/candidate51'
    verify_candidate(result)
    return result

def load():
    pinned();home_identity()
    pointer=json.loads(POINTER.read_text('utf-8'))
    if pointer.get('p01Scope')!=SCOPE:raise RuntimeError('P01 pointer scope mismatch; refusing credentials')
    directory=safe_directory(pointer['directory'])
    cfg=json.loads((directory/'manual-qa.json').read_text('utf-8'))
    artifact_directory(directory,cfg)
    return directory,cfg

def configure(profile):
    if profile!='manual':raise RuntimeError('Unsupported P01 profile')
    home_identity()
    _base.HOME,_base.POINTER,_base.PROFILE=HOME,POINTER,PROFILE

def toolchain_setup():
    import pg_support as pg
    pg.WORKSPACE=ROOT;pg.SERVER_ROOT=SOURCE/'development/server';pg.DEFAULT_DLL=CANDIDATE/'server/RackClick.Server.dll'
    return pg

EXPECTED={'customers':50,'sites':66,'buildings':88,'rooms':226,'racks':180,'devices':1563,'portGroups':2869,'ports':20665,'connections':2207}

def seed(lab,database,artifacts):
    from pg_support import Client
    username,password='wascar-pruebas',secrets.token_urlsafe(32)
    boot=lab.bootstrap(database,username,password,dll=artifacts/'server/RackClick.Server.dll')
    (database.directory/'bootstrap.stdout.private.txt').write_text(boot.stdout,'utf-8')
    (database.directory/'bootstrap.stderr.private.txt').write_text(boot.stderr,'utf-8')
    if boot.returncode:raise RuntimeError('P01 bootstrap failed; private lab preserved')
    if lab.sql(database,'SELECT count(*),max(version) FROM schema_migration')!='51|51':raise RuntimeError('P01 schema mismatch')
    lab.grant_runtime(database)
    server=lab.start_server(database,dll=artifacts/'server/RackClick.Server.dll',frontend=artifacts/'frontend')
    try:
        client=Client(server)
        if client.login(username,password).status!=200:raise RuntimeError('P01 seed login rejected')
        identity=client.request('GET','/api/v1/me').json()['user'];actor=identity['id'];client.actor_id=actor
        initial=client.request('GET','/api/v1/admin/inventory-data')
        if initial.status!=200:raise RuntimeError('P01 inventory administration unavailable')
        snap=initial.json()
        if not snap['empty'] or not snap['demo']['available'] or snap['demo']['counts']!=EXPECTED:raise RuntimeError('P01 empty fixture or Demo50 identity mismatch')
        request=str(uuid.uuid4())
        response=client.request('POST','/api/v1/admin/inventory-data/demo50',{'confirmation':'LOAD DEMO50'},
            {'If-Match':'"'+str(snap['systemhausRevision'])+'"','Idempotency-Key':request,'X-RackClick-Actor':actor})
        # A non-200 response is never retried. Preserve this private fixture.
        if response.status!=200:raise RuntimeError('P01 Demo50 response uncertain; do not retry seed')
        receipt=response.json();(database.directory/'demo50-receipt.private.json').write_text(json.dumps(receipt),'utf-8')
        after=client.request('GET','/api/v1/admin/inventory-data')
        if after.status!=200 or after.json()['counts']!=EXPECTED:raise RuntimeError('P01 Demo50 final count mismatch')
        ids={'house':identity['houseId'],'admin':actor,'demoRequest':request}
        return ids,{username:password}
    finally:server.close()

def prepare():
    pinned();home_identity()
    if POINTER.exists():return load()
    verify_candidate(CANDIDATE)
    pg=toolchain_setup()
    from test_i03_group_role_matrix import MatrixLab
    lab=MatrixLab('manual-qa-p01');directory=safe_directory(lab.directory);artifacts=directory/'versions/candidate51'
    try:
        shutil.copytree(CANDIDATE,artifacts);verify_candidate(artifacts)
        lab.start();database=lab.create_database('persistent-p01-demo50');ids,passwords=seed(lab,database,artifacts)
        roles=[{'username':'wascar-pruebas','role':'Administrador global sintetico del laboratorio','userId':ids['admin']}]
        cfg={'p01Scope':SCOPE,'profile':PROFILE,'directory':str(directory),'host':'127.0.0.1',
             'webPort':pg.free_port(),'pgPort':lab.port,'database':database.name,'connection':database.connection(lab.port),
             'dllSha256':DLL_SHA,'bundleSha256':FRONT_SHA,'manifestSha256':MANIFEST_SHA,'candidateSchema':51,
             'artifactDirectory':str(artifacts),'fixture':ids,'accounts':roles,'initialDemoCounts':EXPECTED}
        cfg['origin']='http://127.0.0.1:'+str(cfg['webPort'])
        validate_config(directory,cfg)
        (directory/'manual-qa.json').write_text(json.dumps(cfg,indent=2,ensure_ascii=False),'utf-8')
        (directory/'accounts.private.json').write_text(json.dumps(passwords),'utf-8')
        access='RackClick actual - candidata51-P01-02 - laboratorio separado con50clientes\nURL: '+cfg['origin']+'\n\n'
        access+='Usuario: wascar-pruebas\nContrasena: '+passwords['wascar-pruebas']+'\n\n'
        access+='Acceso local privado. No compartir ni incluir en capturas.\nABRIR-RACKCLICK-ACTUAL.cmd reabre los mismos datos; DETENER-RACKCLICK-ACTUAL.cmd detiene solo este laboratorio.\n'
        access+='No es D ni una instalacion Windows. MFA nativo no esta habilitado en este laboratorio HTTP local.\n'
        (directory/'ACCESO-PRIVADO.txt').write_text(access,'utf-8-sig')
        verify_candidate(artifacts)
    finally:lab.close()
    POINTER.write_text(json.dumps({'p01Scope':SCOPE,'directory':str(directory)}),'utf-8')
    (HOME/'PUBLIC-INFO.json').write_text(json.dumps({'scope':SCOPE,'origin':cfg['origin'],'candidateManifestSha256':MANIFEST_SHA,
        'username':'wascar-pruebas','accessFile':str(directory/'ACCESO-PRIVADO.txt'),'initialCounts':EXPECTED,
        'installed':False,'mfaNativeEnabled':False,'dAccessed':False},indent=2)+'\n','utf-8')
    return directory,cfg


def open_qa(directory,cfg):
    if not EDGE.is_file():raise RuntimeError('P01 native Edge missing')
    profile=HOME/'edge-profile';profile.mkdir(exist_ok=True)
    import pg_support
    pg_support.protect_directory(profile)
    subprocess.Popen([str(EDGE),'--user-data-dir='+str(profile),'--no-first-run','--no-default-browser-check','--new-window',cfg['origin']],
        stdin=subprocess.DEVNULL,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
    os.startfile(str(directory/'ACCESO-PRIVADO.txt'))


def bind_base():
    global _base
    spec=importlib.util.spec_from_file_location('p01_reused_qa_local',SOURCE/'tools/windows/Qa-Local.py')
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
    os.environ['DOTNET_EnableDiagnostics']='0'
    if args.action=='open':
        HOME.mkdir(parents=True,exist_ok=True);base.protect_directory(HOME)
        import msvcrt
        with(HOME/'control.lock').open('a+b')as lock:
            lock.seek(0);msvcrt.locking(lock.fileno(),msvcrt.LK_NBLCK,1)
            directory,cfg=load()
            if not base.ready(directory,cfg):raise RuntimeError('Start P01 QA before opening it')
            open_qa(directory,cfg)
        return
    base.main()

if __name__=='__main__':
    try:main()
    except Exception as error:
        print(f'P01 QA failed: {type(error).__name__}; inspect only private P01 logs. Candidate may still be unpinned.',file=sys.stderr)
        sys.exit(1)
