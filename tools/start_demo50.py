"""Build and try the current schema52 sources with 50 fictitious customers.

Windows x64, normal non-administrator account. First --build-only, then --smoke
or no mode for the interactive preview. Each run creates another private local
PostgreSQL cluster/database and stops only its own child processes. This is a
loopback HTTP development preview, with MFA explicitly disabled, not a Windows
service installer or a backup/restore tool. No installed server is discovered.

Research/reuse: the existing pg_support/MatrixLab fixtures prepare the separated
runtime through the product --compensation-schema protocol; the existing native
Demo50 endpoint owns seed validation and atomic loading. The historical RC9
loader and its reviewed schema profiles are deliberately not changed.
"""
from __future__ import annotations

import argparse
import ctypes
from contextlib import contextmanager
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import platform
import re
import secrets
import shutil
import subprocess
import sys
import time
from urllib.parse import urlsplit
import uuid
import xml.etree.ElementTree as ET

# Keep the operator's short drive path for Windows PowerShell 5.1 extraction.
# _plain checks the selected root, and source_inputs resolves every pinned path.
ROOT=Path(__file__).absolute().parents[1]
SCHEMA_VERSION = 52
EXPECTED={'customers':50,'sites':66,'buildings':88,'rooms':226,'racks':180,'devices':1563,'portGroups':2869,'ports':20665,'connections':2207}
REFERENCE='RackClick-v0.9.0-rc9-Adoptada-2026-09-28.zip'
NO_WINDOW=getattr(subprocess,'CREATE_NO_WINDOW',0)
HEX=re.compile(r'^[a-f0-9]{64}$')
BUILD_ID=re.compile(r'^[a-f0-9]{32}$')
IGNORED={'.local','.git','bin','obj','node_modules','dist','generated','rc9-reference','__pycache__'}
SERVER_FILES=('Npgsql.dll','Otp.NET.dll','RackClick.Domain.dll','RackClick.Domain.pdb',
 'RackClick.Server.deps.json','RackClick.Server.dll','RackClick.Server.exe','RackClick.Server.pdb',
 'RackClick.Server.runtimeconfig.json','RackClick.Server.staticwebassets.endpoints.json')
FRONTEND_FILES=('app.css','app.js','index.html','vendor/react-dom.production.min.js','vendor/react.production.min.js',
 'licenses/ibm-plex-mono-LICENSE.txt','licenses/ibm-plex-sans-LICENSE.txt','licenses/react-dom-LICENSE.txt',
 'licenses/react-LICENSE.txt','licenses/space-grotesk-LICENSE.txt',
 'assets/fonts/ibm-plex-mono-latin-400-normal.woff2','assets/fonts/ibm-plex-mono-latin-ext-400-normal.woff2',
 'assets/fonts/ibm-plex-sans-latin-400-normal.woff2','assets/fonts/ibm-plex-sans-latin-600-normal.woff2',
 'assets/fonts/ibm-plex-sans-latin-ext-400-normal.woff2','assets/fonts/ibm-plex-sans-latin-ext-600-normal.woff2',
 'assets/fonts/space-grotesk-latin-600-normal.woff2','assets/fonts/space-grotesk-latin-ext-600-normal.woff2')


def digest(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def _plain(path):
    """Reject redirection before resolving or traversing a path."""
    p=Path(path).absolute()
    for ancestor in (p,*p.parents):
        if ancestor.is_symlink() or ancestor.is_junction():
            raise RuntimeError('reparse_path_rejected')
    return p


def _relative(value):
    if not isinstance(value,str) or not value or '\\' in value or ':' in value or any(ord(c)<32 for c in value):
        raise RuntimeError('build_layout_invalid')
    p=PurePosixPath(value)
    if p.is_absolute() or any(v in ('.','..','') for v in value.split('/')):
        raise RuntimeError('build_layout_invalid')
    return p


def _source_name(name,pinned_extras=frozenset()):
    p=_relative(name)
    fixed={'global.json','development/toolchain.lock.json','reference/'+REFERENCE,'tools/start_demo50.py'}
    prefixes=('development/server/','development/frontend/','development/hardware/','development/examples/demo50-trilingual03/')
    if name not in fixed and name not in pinned_extras and (not name.startswith(prefixes) or any(part in IGNORED for part in p.parts)):
        raise RuntimeError('build_layout_invalid')


def _walk(directory):
    _plain(directory)
    for path in sorted(directory.iterdir()):
        _plain(path)
        if path.name in IGNORED:continue
        if path.is_dir():yield from _walk(path)
        elif path.is_file():yield path
        else:raise RuntimeError('source_type_invalid')


def _outputs(directory):
    """Walk only application outputs, with no ignore list for unexpected files."""
    _plain(directory)
    for path in directory.iterdir():
        _plain(path)
        if path.is_dir():yield from _outputs(path)
        elif path.is_file():yield path
        else:raise RuntimeError('build_layout_invalid')


def pinned_build_inputs(root=ROOT):
    """Select only explicit, hash-bound MSBuild inputs, never a tools directory."""
    root=_plain(root).resolve();base=root/'development/server/src/RackClick.Server';pins={}
    if not base.exists():return pins
    marker='$(MSBuildThisFileDirectory)'
    for target in sorted(base.glob('*.targets')):
        _plain(target)
        try:document=ET.parse(target).getroot()
        except (OSError,ET.ParseError):raise RuntimeError('pinned_input_manifest_invalid') from None
        for node in document.iter():
            expected=node.find('ExpectedHash')
            if expected is None:continue
            include=node.get('Include','');pin=(expected.text or '').strip().lower()
            if not include.startswith(marker) or not HEX.fullmatch(pin):raise RuntimeError('pinned_input_manifest_invalid')
            suffix=include[len(marker):]
            if any(c in suffix for c in ('$','*','?',';','\x00')):raise RuntimeError('pinned_input_path_invalid')
            # Inspect the lexical ancestors, including any component before '..',
            # before resolving. A junction must not redirect an otherwise valid path.
            source=_plain(base/suffix).resolve()
            if not source.is_relative_to(root):raise RuntimeError('pinned_input_path_invalid')
            name=source.relative_to(root).as_posix()
            if any(part in IGNORED for part in PurePosixPath(name).parts):raise RuntimeError('pinned_input_path_invalid')
            if not name.startswith('development/'):
                # Existing catalog targets reference flat authoring tools and
                # selected JSON planning records. This is a closed per-file set
                # derived from targets; no unrelated tools/evidence are copied.
                if not (name.startswith(('tools/','evidence/')) and source.suffix in ('.py','.json')):
                    raise RuntimeError('pinned_input_path_invalid')
            if not source.is_file() or digest(source)!=pin:raise RuntimeError('pinned_input_changed')
            if name in pins and pins[name]!=pin:raise RuntimeError('pinned_input_conflict')
            pins[name]=pin
    return pins


def source_inputs(root=ROOT):
    """The complete current build input inventory, shared by build and reuse."""
    root=_plain(root).resolve();pins={}
    folders=('development/server','development/frontend','development/hardware','development/examples/demo50-trilingual03')
    for folder in folders:
        for source in _walk(root/folder):pins[source.relative_to(root).as_posix()]=digest(source)
    for name in ('global.json','development/toolchain.lock.json','reference/'+REFERENCE,'tools/start_demo50.py'):
        source=_plain(root/name)
        if not source.is_file():raise RuntimeError('source_input_missing')
        pins[name]=digest(source)
    for name,pin in pinned_build_inputs(root).items():
        if name in pins and pins[name]!=pin:raise RuntimeError('pinned_input_conflict')
        pins[name]=pin
    return pins


def expected_output_paths(root=ROOT):
    sql=sorted((Path(root)/'development/server/database').glob('*.sql'))
    if len(sql)!=SCHEMA_VERSION or {int(p.name[:3]) for p in sql if re.match(r'^\d{3}-',p.name)}!=set(range(1,SCHEMA_VERSION+1)):
        raise RuntimeError(f'source_schema{SCHEMA_VERSION}_required')
    return {'server/'+n for n in SERVER_FILES}|{'frontend/'+n for n in FRONTEND_FILES}|{'server/database/'+p.name for p in sql}


def _tools(root=ROOT):
    path=_plain(Path(root)/'development/toolchain.lock.json')
    data=json.loads(path.read_text('utf-8-sig'))
    return {row['id']:Path(root)/'.local'/row['installDirectory']/row['executable'] for row in data['components']}


def environment(tools=None,root=ROOT):
    tools=tools or _tools(root);value=dict(os.environ)
    prefixes=('COR_','CORECLR_','COMPLUS_','DOTNET_','ASPNETCORE_','CONNECTIONSTRINGS','MFAKEYSTORE',
              'BOOTSTRAP__','RECOVERY__','RACKCLICK','PG')
    for key in list(value):
        if key.upper().startswith(prefixes) or key.upper() in ('PUBLICORIGIN','DEVELOPMENTLOOPBACKHTTP','NODE_OPTIONS'):
            value.pop(key)
    value.update(DOTNET_ROOT=str(tools['dotnet'].parent),DOTNET_CLI_HOME=str(Path(root)/'.local/dotnet-home'),
                 NUGET_PACKAGES=str(Path(root)/'.local/nuget/packages'),DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',
                 DOTNET_GENERATE_ASPNET_CERTIFICATE='false',DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1',
                 DOTNET_EnableDiagnostics='0',MfaKeyStore__Enabled='false')
    value['PATH']=str(tools['dotnet'].parent)+os.pathsep+str(tools['node'].parent)+os.pathsep+value.get('PATH','')
    return value


def require_platform(system,machine,elevated,version):
    if system!='nt' or machine.lower() not in ('amd64','x86_64') or tuple(version)<(3,12):
        raise RuntimeError('windows_x64_python312_required')
    if elevated:raise RuntimeError('normal_non_administrator_session_required')


def validate_origin(origin):
    try:
        u=urlsplit(origin)
        if (u.scheme!='http' or u.hostname!='127.0.0.1' or u.username or u.password or u.path or u.query or u.fragment
                or not u.port or u.port==55018 or origin!=f'http://127.0.0.1:{u.port}'):
            raise ValueError()
    except (ValueError,TypeError):raise RuntimeError('preview_origin_invalid') from None


@contextmanager
def preview_ports(pg):
    """Guard BOTH PG and HTTP before child launch; restore only process state."""
    original=pg.free_port
    def select():
        port=original()
        if type(port) is not int or not 1<=port<=65535:raise RuntimeError('preview_port_invalid')
        if port==55018:raise RuntimeError('excluded_port_selected')
        return port
    # Select the initial PG port before the caller can even construct its lab.
    pending=[select()]
    def guarded():return pending.pop() if pending else select()
    pg.free_port=guarded
    try:yield
    finally:pg.free_port=original


def validate_counts(counts):
    if counts!=EXPECTED or any(type(v) is not int for v in counts.values()):raise RuntimeError('demo50_count_mismatch')


def validate_build(directory,root=ROOT):
    root=_plain(root);directory=_plain(directory);home=root/'.local/source-demo50/builds'
    if directory.parent!=home or not BUILD_ID.fullmatch(directory.name):raise RuntimeError('build_location_invalid')
    try:manifest=json.loads((directory/'BUILD.json').read_text('utf-8'))
    except (OSError,ValueError):raise RuntimeError('build_manifest_invalid') from None
    keys={'kind','schemaVersion','schema','files','sourceFiles'}
    if (not isinstance(manifest,dict) or set(manifest)!=keys or manifest['kind']!='RackClickSourceDemo50Build'
            or manifest['schemaVersion']!=1 or manifest['schema']!=SCHEMA_VERSION):raise RuntimeError('build_manifest_invalid')
    expected_inputs=source_inputs(root);pinned_extras=frozenset(pinned_build_inputs(root))
    for field in ('files','sourceFiles'):
        if not isinstance(manifest[field],dict) or not manifest[field]:raise RuntimeError('build_manifest_invalid')
        for name,pin in manifest[field].items():
            _source_name(name,pinned_extras) if field=='sourceFiles' else _relative(name)
            if not isinstance(pin,str) or not HEX.fullmatch(pin):raise RuntimeError('build_manifest_invalid')
    expected=expected_output_paths(root)
    if set(manifest['files'])!=expected:raise RuntimeError('build_layout_invalid')
    actual={p.relative_to(directory).as_posix() for folder in ('server','frontend') for p in _outputs(directory/folder)}
    if actual-expected:raise RuntimeError('build_layout_invalid')
    for name,pin in manifest['files'].items():
        p=_plain(directory/name)
        if not p.is_file() or digest(p)!=pin:raise RuntimeError('build_changed')
    if any(p.name not in {'BUILD.json','source','logs','server','frontend'} for p in directory.iterdir()):
        raise RuntimeError('build_layout_invalid')
    if manifest['sourceFiles']!=expected_inputs:raise RuntimeError('source_changed')
    return manifest


def _support(root=ROOT):
    directory=str(Path(root)/'development/server/tests')
    if directory not in sys.path:sys.path.insert(0,directory)
    import pg_support as pg
    from test_i03_group_role_matrix import MatrixLab
    return pg,MatrixLab


def build(root=ROOT):
    root=_plain(root);expected=expected_output_paths(root);tools=_tools(root)
    if not all(tools[k].is_file() for k in ('dotnet','postgresql','node')):raise RuntimeError('prepare_pinned_toolchain_first')
    pg,_=_support(root);home=_plain(root/'.local/source-demo50');home.mkdir(parents=True,exist_ok=True)
    directory=home/'builds'/uuid.uuid4().hex;directory.mkdir(parents=True,exist_ok=False);pg.protect_directory(directory)
    snapshot=directory/'source';snapshot.mkdir();logs=directory/'logs';logs.mkdir();source_pins=source_inputs(root)
    for name,pin in source_pins.items():
        source=_plain(root/name);target=snapshot/name;target.parent.mkdir(parents=True,exist_ok=True)
        shutil.copyfile(source,target)
        if digest(target)!=pin:raise RuntimeError('source_changed_during_build')
    # Explicit, fresh snapshot: neither default bin/obj/dist nor existing caches are overwritten.
    env=environment(tools,root)
    def run(label,args,cwd,timeout=900):
        path=logs/(label+'.private.log')
        with path.open('wb') as stream:
            result=subprocess.run(args,cwd=cwd,env=env,stdout=stream,stderr=subprocess.STDOUT,
                                  stdin=subprocess.DEVNULL,timeout=timeout,creationflags=NO_WINDOW)
        if result.returncode:raise RuntimeError('build_failed_'+label)
    project=snapshot/'development/server/src/RackClick.Server/RackClick.Server.csproj'
    def msbuild(label,args):run(label,[str(tools['dotnet']),*args,'-bl:'+str(logs/(label+'-{}.binlog'))],snapshot)
    msbuild('restore',['restore',str(project),'--locked-mode','--source','https://api.nuget.org/v3/index.json'])
    msbuild('publish',['publish',str(project),'-c','Release','--no-restore','--self-contained','false',
                      '-p:UseAppHost=true','-p:IsWebConfigTransformDisabled=true','-p:UseSharedCompilation=false',
                      '-p:PathMap='+str(snapshot)+'=/_/RackClick','-o',str(directory/'server')])
    run('frontend',['powershell.exe','-NoProfile','-NonInteractive','-ExecutionPolicy','Bypass','-File',
                    str(snapshot/'development/frontend/Build-Frontend.ps1'),'-NodeDirectory',str(tools['node'].parent)],snapshot)
    shutil.copytree(snapshot/'development/frontend/dist',directory/'frontend')
    files={p.relative_to(directory).as_posix():digest(p) for folder in ('server','frontend') for p in _outputs(directory/folder)}
    if set(files)!=expected:raise RuntimeError('build_layout_invalid')
    if source_inputs(root)!=source_pins:raise RuntimeError('source_changed_during_build')
    receipt={'kind':'RackClickSourceDemo50Build','schemaVersion':1,'schema':SCHEMA_VERSION,'files':files,'sourceFiles':source_pins}
    (directory/'BUILD.json').write_text(json.dumps(receipt,sort_keys=True,indent=2)+'\n','utf-8')
    validate_build(directory,root)
    temporary=home/('current-'+uuid.uuid4().hex+'.tmp');temporary.write_text(json.dumps({'buildId':directory.name})+'\n','utf-8')
    os.replace(temporary,home/'CURRENT.json')
    print(f'Build{SCHEMA_VERSION} ready: '+str(directory))
    print('Private build logs and binlogs remain inside that directory; do not publish them.')
    return directory


def selected_build(path=None,root=ROOT):
    if path is not None:directory=Path(path).absolute()
    else:
        try:pointer=json.loads((Path(root)/'.local/source-demo50/CURRENT.json').read_text('utf-8'))
        except (OSError,ValueError):raise RuntimeError('run_build_only_first') from None
        if not isinstance(pointer,dict) or set(pointer)!={'buildId'} or not isinstance(pointer['buildId'],str) or not BUILD_ID.fullmatch(pointer['buildId']):
            raise RuntimeError('build_pointer_invalid')
        directory=Path(root)/'.local/source-demo50/builds'/pointer['buildId']
    validate_build(directory,root);return directory


def apply_demo50(client,actor,revision,directory):
    if type(revision) is not int or not 1<=revision<9007199254740991:raise RuntimeError('house_revision_invalid')
    try:
        if str(uuid.UUID(actor))!=actor or uuid.UUID(actor).int==0:raise ValueError()
    except (ValueError,TypeError,AttributeError):raise RuntimeError('actor_invalid') from None
    request=str(uuid.uuid4());intent={'requestId':request,'revision':revision,'state':'prepared'}
    private=Path(directory)/'demo50-intent.private.json';private.write_text(json.dumps(intent)+'\n','utf-8')
    try:
        response=client.request('POST','/api/v1/admin/inventory-data/demo50',{'confirmation':'LOAD DEMO50'},
            {'If-Match':'"'+str(revision)+'"','Idempotency-Key':request,'X-RackClick-Actor':actor})
        if response.status!=200:raise RuntimeError('response_not_confirmed')
        receipt=response.json();validate_counts(receipt.get('counts'))
        if (receipt.get('kind')!='inventoryData' or receipt.get('action')!='demo50' or receipt.get('requestId')!=request
                or receipt.get('systemhausRevision')!=revision+1):raise RuntimeError('receipt_not_confirmed')
        if not isinstance(receipt.get('operationId'),str) or uuid.UUID(receipt['operationId']).int==0:raise ValueError()
    except Exception:
        intent['state']='uncertain';private.write_text(json.dumps(intent)+'\n','utf-8')
        raise RuntimeError('demo50_load_uncertain_no_retry') from None
    intent['state']='committed';private.write_text(json.dumps(intent)+'\n','utf-8')
    (Path(directory)/'demo50-receipt.private.json').write_text(json.dumps(receipt)+'\n','utf-8')
    return receipt


def start(smoke=False,path=None,root=ROOT):
    directory=selected_build(path,root);_plain(Path(root)/'.local/labs');pg,MatrixLab=_support(root);tools=_tools(root)
    with preview_ports(pg):return _start_build(smoke,directory,pg,MatrixLab,tools,root)


def _start_build(smoke,directory,pg,MatrixLab,tools,root):
    # These globals configure only this process's reused fixture helpers.
    pg.WORKSPACE=Path(root);pg.SERVER_ROOT=Path(root)/'development/server';pg.DEFAULT_DLL=directory/'server/RackClick.Server.dll'
    class PreviewLab(MatrixLab):
        def environment(self):
            value=environment(tools,root);value['PGCLIENTENCODING']='UTF8'
            value['PATH']=str(self.pg_bin)+os.pathsep+value['PATH'];return value
    lab=PreviewLab('source-demo50');server=None
    try:
        if lab.port==55018:raise RuntimeError('excluded_port_selected')
        lab.start();database=lab.create_database(f'new-schema{SCHEMA_VERSION}-demo50');username='demo-admin';password=secrets.token_urlsafe(32)
        boot=lab.bootstrap(database,username,password,dll=pg.DEFAULT_DLL)
        (database.directory/'bootstrap.stdout.private.txt').write_text(boot.stdout,'utf-8')
        (database.directory/'bootstrap.stderr.private.txt').write_text(boot.stderr,'utf-8')
        if boot.returncode:raise RuntimeError('preview_bootstrap_failed')
        if lab.sql(database,'SELECT count(*),max(version) FROM schema_migration')!=f'{SCHEMA_VERSION}|{SCHEMA_VERSION}':
            raise RuntimeError(f'preview_schema{SCHEMA_VERSION}_required')
        lab.grant_runtime(database)
        server=lab.start_server(database,dll=pg.DEFAULT_DLL,frontend=directory/'frontend');validate_origin(server.origin)
        client=pg.Client(server)
        if client.login(username,password).status!=200:raise RuntimeError('preview_login_failed')
        identity=client.request('GET','/api/v1/me')
        initial=client.request('GET','/api/v1/admin/inventory-data')
        if identity.status!=200 or initial.status!=200:raise RuntimeError('preview_administration_unavailable')
        snapshot=initial.json()
        if snapshot.get('empty') is not True or snapshot.get('demo',{}).get('available') is not True:raise RuntimeError('new_inventory_not_empty')
        validate_counts(snapshot['demo']['counts'])
        receipt=apply_demo50(client,identity.json()['user']['id'],snapshot['systemhausRevision'],database.directory)
        current=client.request('GET','/api/v1/admin/inventory-data');customers=client.request('GET','/api/v1/customers')
        if current.status!=200 or customers.status!=200 or len(customers.json())!=50:raise RuntimeError('preview_verification_failed')
        validate_counts(current.json()['counts'])
        if server.request('GET','/').status!=200:raise RuntimeError('preview_frontend_unavailable')
        access=lab.directory/'ACCESO-PRIVADO.json'
        access.write_text(json.dumps({'url':server.origin,'usuario':username,'password':password,'mfaEnabled':False,
                                      'scope':'New synthetic loopback development preview; not an installation'},indent=2)+'\n','utf-8')
        result={'success':True,'schema':SCHEMA_VERSION,'counts':dict(EXPECTED),'frontend':'served','mfaEnabled':False,
                'runtimePrepared':database.name in lab.runtime_preparations,'inventoryRequestId':receipt['requestId'],
                'buildManifestSha256':digest(directory/'BUILD.json'),'installed':False,'automaticRetry':False}
        (lab.directory/'preview-result.json').write_text(json.dumps(result,indent=2)+'\n','utf-8');print(json.dumps(result))
        if not smoke:
            print('Open on this computer: '+server.origin)
            print('Private local access file (never share or screenshot): '+str(access))
            print('HTTP loopback preview only. MFA is disabled; it is not the native Windows/MFA installer.')
            print('Ctrl+C stops only this preview. The next invocation creates another database; existing files are retained.')
            while server.process.poll() is None:time.sleep(1)
            raise RuntimeError('preview_server_stopped')
        return result
    finally:
        lab.close();print('Own preview processes stopped; files retained: '+str(lab.directory))


def main(argv=None):
    parser=argparse.ArgumentParser(description=__doc__);mode=parser.add_mutually_exclusive_group()
    mode.add_argument('--build-only',action='store_true');mode.add_argument('--smoke',action='store_true')
    parser.add_argument('--build',type=Path,help='Select an existing verified build under this clone .local/source-demo50/builds; not a database path')
    args=parser.parse_args(argv)
    try:
        elevated=bool(ctypes.windll.shell32.IsUserAnAdmin()) if os.name=='nt' else False
        require_platform(os.name,platform.machine(),elevated,sys.version_info[:2])
        if args.build_only:
            if args.build is not None:raise RuntimeError('build_mode_conflict')
            build()
        else:start(args.smoke,args.build)
        return 0
    except KeyboardInterrupt:return 0
    except Exception as error:
        # Deliberately do not print arbitrary SQL/child output, exception messages or environment.
        print('Preview stopped ('+type(error).__name__+'). Inspect its private logs; do not retry an uncertain load.',file=sys.stderr)
        return 1


if __name__=='__main__':sys.exit(main())
