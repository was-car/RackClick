from pathlib import Path
import hashlib,json,os,secrets,subprocess,sys,uuid
T=Path(__file__).resolve().parent
ROOT=T.parents[2]
R=ROOT/'.local/github-installable-20261112/worktree'
sys.path.insert(0,str(R/'development/server/tests'))
import pg_support as pg
lock=json.loads((R/'development/toolchain.lock.json').read_text())
tools={x['id']:ROOT/'.local'/x['installDirectory']/x['executable']for x in lock['components']}
pg.toolchain=lambda:tools
pg.WORKSPACE=T
mode=sys.argv[1]
out=T/(mode+'-'+uuid.uuid4().hex)
out.mkdir();pg.protect_directory(out)
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def environment():
    e=os.environ.copy()
    for k in list(e):
        if k.upper().startswith(('RACKCLICK_','PG','CORECLR_','COR_','DOTNET_','COMPLUS_','CONNECTIONSTRINGS','MFAKEYSTORE','SQLSECRET','ASPNETCORE','REVIEW_')):e.pop(k,None)
    e.update(DOTNET_ROOT=str(tools['dotnet'].parent),DOTNET_CLI_HOME=str(ROOT/'.local/dotnet-home'),NUGET_PACKAGES=str(ROOT/'.local/nuget/packages'),DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_EnableDiagnostics='0',MfaKeyStore__Enabled='false')
    return e
def lab_environment(self):
    e=environment();e['PATH']=str(self.dotnet.parent)+os.pathsep+str(self.pg_bin)+os.pathsep+e['PATH'];e['PGCLIENTENCODING']='UTF8';return e
pg.Lab.environment=lab_environment
pins=json.loads((R/'evidence/s1-20261118/i02-04-implementacion/FUENTES-BASES-01.json').read_text())
for item in pins['files']:assert sha(R/item['path'])==item['sha256']
server=R/'development/server/src/RackClick.Server/bin/Release/net10.0/RackClick.Server.dll'
assert sha(server)==pins['serverDllSha256']
e=environment();lab=None;rc=1;record={'mode':mode,'serverDllSha256':sha(server)}
try:
    if mode=='build':
        cmd=[str(tools['dotnet']),'build',str(T/'probe/ReviewProbe.csproj'),'-c','Release','--ignore-failed-sources','-bl:'+str(out/'build-{}.binlog')]
    else:
        if mode=='unit':
            context=dict(evidenceId='11111111-1111-1111-1111-111111111111',systemhausId='22222222-2222-2222-2222-222222222222',customerId='33333333-3333-3333-3333-333333333333',actorId='44444444-4444-4444-4444-444444444444',sourceOperationId='55555555-5555-5555-5555-555555555555',sourceRequestId='66666666-6666-6666-6666-666666666666',resourceId='77777777-7777-7777-7777-777777777777',sourceCommand='device.editPortGroups',rowSchemaProfile='inventory48',beforeRevision=1,afterRevision=2,sourceResultSha256='a'*64,section='beforePorts',rowCount=1)
            header=json.dumps(context,separators=(',',':')).encode('ascii')
            part_hash=hashlib.sha256(b'[]').hexdigest()
            e['REVIEW_EXPECTED_ROOT']=hashlib.sha256(b'I02/evidence/v2\n'+str(len(header)).encode()+b':'+header+b'\n'+f'0:2:{part_hash}\nend:2:1\n'.encode()).hexdigest()
            record['independentRootPin']=e['REVIEW_EXPECTED_ROOT']
        elif mode=='pg':
            lab=pg.Lab('review-i0204-bases');lab.start();db=lab.create_database('review-independent-section')
            candidate=ROOT/'.local/f1201-20261116/candidate'
            candidate_pins=json.loads((R/'evidence/s1-20261117/i01-05-candidata/CANDIDATA.json').read_text())
            assert sha(candidate/'CANDIDATE.json')==candidate_pins['candidateDescriptorSha256']
            descriptor=json.loads((candidate/'CANDIDATE.json').read_text())
            entries=[x for x in descriptor['files']if x['path'].endswith('/RackClick.Server.dll')]
            assert len(entries)==1 and sha(candidate/entries[0]['path'])==entries[0]['sha256']==candidate_pins['application']['serverSha256']
            boot=lab.bootstrap(db,'independent-synthetic-review',secrets.token_urlsafe(32),dll=candidate/entries[0]['path'])
            (out/'bootstrap.private.log').write_text(boot.stdout+'\n'+boot.stderr,'utf-8')
            assert boot.returncode==0,'Frozen schema48 bootstrap failure; private log retained'
            component=R/'development/server/database/components/compensation-evidence-v2.sql'
            lab.sql(db,component.read_text())
            lab.grant_runtime(db)
            for table in ['inventory_compensation_evidence_manifest','inventory_compensation_evidence_part']:
                lab.sql(db,f'REVOKE ALL ON {table} FROM {db.runtime};GRANT SELECT,INSERT ON {table} TO {db.runtime}')
            lab.sql(db,(T/'review_faults.sql').read_text())
            e['REVIEW_OWN_PG']=db.connection(lab.port)
            record.update(postgresql=lab.sql('postgres','SHOW server_version',admin=True),ownNewCluster=True,runtimeRestricted=True,componentSqlSha256=sha(component),fixtureFaultSqlSha256=sha(T/'review_faults.sql'),bootstrapCandidateServerSha256=entries[0]['sha256'])
        else:raise ValueError('Unsupported review mode')
        cmd=[str(tools['dotnet']),str(T/'probe/bin/Release/net10.0/ReviewProbe.dll'),mode]
    with(out/'execution.private.log').open('wb') as log:
        rc=subprocess.run(cmd,cwd=R/'development/server',env=e,stdout=log,stderr=subprocess.STDOUT,creationflags=pg.NO_WINDOW,timeout=240).returncode
    record['exitCode']=rc
    if mode=='build':
        record.update(binlogs=[dict(name=p.name,sha256=sha(p))for p in out.glob('*.binlog')],buildTail=(out/'execution.private.log').read_text('utf-8',errors='replace').splitlines()[-9:])
        assert record['binlogs']
    else:
        output=(out/'execution.private.log').read_text('utf-8',errors='strict')
        record['result']=json.loads(output)
finally:
    if lab:lab.close();record['ownClusterStopped']=not lab.running
    record.update(vmAccessed=False,dAccessed=False,installed=False)
    record['logSha256']=sha(out/'execution.private.log') if(out/'execution.private.log').exists()else None
    (out/'sanitized.json').write_text(json.dumps(record,ensure_ascii=False,indent=2)+'\n','utf-8')
    (T/(mode+'-latest.json')).write_text(json.dumps(dict(output=str(out),result=record),ensure_ascii=False,indent=2)+'\n','utf-8')
print(json.dumps(record,ensure_ascii=False));sys.exit(rc)
