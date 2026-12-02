"""Fresh private PG17 reproduction; no build and no published candidate edits."""
from pathlib import Path
import argparse,hashlib,json,secrets,subprocess,sys,time

ROOT=Path('C:/RackClick_SVR')
R=ROOT/'.local/github-installable-20261112/worktree'
E=ROOT/'evidence/s1-20261201/i07-077-080-implementacion/db51'
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--output',type=Path,required=True,help='NEW private directory under R/.local')
args=parser.parse_args()
OUT=args.output.resolve()
assert OUT.is_relative_to((R/'.local').resolve())
CANDIDATE=R/'.local/i06-7276-20261201/candidate50-i06'
sys.path.insert(0,str(R/'development/server/tests'))
from test_i03_faces_gui import configure
from test_i03_group_role_matrix import MatrixLab
import pg_support as pg

bad_expression="port_row.power_role IS DISTINCT FROM CASE WHEN member_index<=jsonb_array_length(node->'inputs') THEN 'inlet' ELSE 'outlet' END"
good_expression="port_row.power_role IS DISTINCT FROM (CASE WHEN member_index<=jsonb_array_length(node->'inputs') THEN 'inlet' ELSE 'outlet' END)"
source=R/'development/server/database/051-inventory-internal-topology.sql'
source_at_start=source.read_text('utf-8')
bad_guard="""   IF TG_TABLE_NAME='inventory_device' AND NEW.properties ? 'rackclickInternalTopologyV1'
      AND current_setting('transaction_isolation')<>'read committed' THEN
     RAISE EXCEPTION 'Internal topology mutations require READ COMMITTED' USING ERRCODE='25001'; END IF;"""
good_guard="""   IF TG_TABLE_NAME='inventory_device' THEN
     IF NEW.properties ? 'rackclickInternalTopologyV1' AND current_setting('transaction_isolation')<>'read committed' THEN
       RAISE EXCEPTION 'Internal topology mutations require READ COMMITTED' USING ERRCODE='25001'; END IF;
   END IF;"""
if source_at_start.count(bad_expression)==1:
    original=source_at_start
    assert original.count(bad_guard)==1
    corrected=original.replace(bad_expression,good_expression).replace(bad_guard,good_guard)
else:
    assert source_at_start.count(good_expression)==1 and source_at_start.count(good_guard)==1
    corrected=source_at_start
    original=corrected.replace(good_expression,bad_expression).replace(good_guard,bad_guard)
assert hashlib.sha256((CANDIDATE/'server/RackClick.Server.dll').read_bytes()).hexdigest()=='e66b56d22ee7bec817474ca20a4951b8f3daf099972e63439ed47555737de3f2'
assert hashlib.sha256((CANDIDATE/'CANDIDATE.json').read_bytes()).hexdigest()=='120919074a8b8591f16e3676d68838808bbc979183426edbcb9a3eff5fc1acb7'
OUT.mkdir(parents=True,exist_ok=False)
pg.protect_directory(OUT)
(OUT/'051-before.sql').write_text(original,'utf-8')
(OUT/'051-hypothesis.sql').write_text(corrected,'utf-8')
configure(ROOT,OUT,CANDIDATE/'server/RackClick.Server.dll')
lab=MatrixLab('i07-dbfix51')
report={'result':'FAIL','productionChanged':False,'candidate50Changed':False,'buildExecuted':False,'dVmQaAccessed':False,
        'oldSqlSha256':hashlib.sha256(original.encode()).hexdigest(),'checks':[]}
tick=time.monotonic()
def note(name,**values):
    report['checks'].append(dict(name=name,**values))
    print(json.dumps(report['checks'][-1]),flush=True)
def sql(db,command):
    return lab.sql(db,'\\set VERBOSITY verbose\n'+command)
def rejected(name,db,command):
    try:sql(db,command)
    except RuntimeError as err:
        error=str(err)
        (OUT/(name+'.private.txt')).write_text(error,'utf-8')
        assert '42601' in error and 'end of input' in error,error[:300]
        note(name,result='EXPECTED_42601',error=error.splitlines()[0])
    else:raise AssertionError(name+' was unexpectedly accepted')
try:
    with lab:
        report['postgresql']=lab.sql('postgres','SHOW server_version')
        rejected('minimal-red','postgres',"DO $$ DECLARE role text:='inlet'; BEGIN IF role IS DISTINCT FROM CASE WHEN true THEN 'inlet' ELSE 'outlet' END THEN RAISE EXCEPTION 'wrong'; END IF; END $$;")
        sql('postgres',"DO $$ DECLARE role text:='inlet'; BEGIN IF role IS DISTINCT FROM (CASE WHEN true THEN 'inlet' ELSE 'outlet' END) THEN RAISE EXCEPTION 'wrong'; END IF; END $$;")
        note('minimal-parentheses',result='PASS')
        db=lab.create_database('exact50-native51')
        boot=lab.bootstrap(db,'i07-synthetic-owner',secrets.token_urlsafe(32))
        (db.directory/'bootstrap.private.stdout.txt').write_text(boot.stdout,'utf-8')
        (db.directory/'bootstrap.private.stderr.txt').write_text(boot.stderr,'utf-8')
        assert boot.returncode==0,'Pinned50 bootstrap failed'
        lab.grant_runtime(db)
        rejected('exact051-red',db,'BEGIN;\n'+original+'\nCOMMIT;')
        assert lab.sql(db,'SELECT max(version) FROM public.schema_migration')=='50'
        assert lab.sql(db,"SELECT to_regprocedure('public.rc_internal_topology_valid(uuid,uuid,uuid,jsonb)') IS NULL")=='t'
        note('red-transaction-rollback',result='PASS')
        digest=hashlib.sha256(corrected.encode()).hexdigest().upper()
        sql(db,'BEGIN;\n'+corrected+f"\nINSERT INTO public.schema_migration(version,digest) VALUES(51,'{digest}'); COMMIT;")
        note('exact051-memory-correction',result='PASS',sqlSha256=hashlib.sha256(corrected.encode()).hexdigest())
        result=sql(db,(E/'native.sql').read_text('utf-8'))
        (OUT/'native.private.stdout.txt').write_text(result,'utf-8')
        note('native-owner',result='PASS')
        passfile=db.directory/'runtime.pgpass'
        passfile.write_text(f'127.0.0.1:{lab.port}:{db.name}:{db.runtime}:{db.runtime_password}\n','utf-8')
        env=lab.environment();env['PGPASSFILE']=str(passfile)
        args=[str(lab.pg_bin/'psql.exe'),'-X','-w','-v','ON_ERROR_STOP=1','-h','127.0.0.1','-p',str(lab.port),'-U',db.runtime,'-d',db.name,'-At']
        for name in ('runtime-acl.sql','native.sql'):
            run=subprocess.run(args,input=(E/name).read_text('utf-8'),text=True,encoding='utf-8',capture_output=True,env=env,timeout=45,creationflags=pg.NO_WINDOW)
            (OUT/(name+'.runtime.private.stdout.txt')).write_text(run.stdout,'utf-8')
            (OUT/(name+'.runtime.private.stderr.txt')).write_text(run.stderr,'utf-8')
            assert run.returncode==0,run.stderr[:500]
            note('runtime-'+name,result='PASS')
        prior=lab.create_database('preflight50-to51')
        boot=lab.bootstrap(prior,'i07-collision-owner',secrets.token_urlsafe(32))
        assert boot.returncode==0,'Pinned50 preflight bootstrap failed'
        call='BEGIN;\n'+(E/'preflight.sql').read_text('utf-8')+'\nSELECT pg_temp.i07_preflight51('+pg.literal(corrected)+');\nROLLBACK;'
        result=sql(prior,call)
        (OUT/'preflight.private.stdout.txt').write_text(result,'utf-8')
        assert lab.sql(prior,'SELECT max(version) FROM public.schema_migration')=='50'
        note('preflight-three-collisions-clean-upgrade-outer-rollback',result='PASS')
        report['result']='PASS'
except Exception as error:
    import traceback
    (OUT/'failure.private.txt').write_text(traceback.format_exc(),'utf-8')
    report['failureType']=type(error).__name__
finally:
    report.update(labStopped=not lab.running,seconds=round(time.monotonic()-tick,3),sourceUnchanged=source.read_text('utf-8')==source_at_start,
                  candidate50DllUnchanged=hashlib.sha256((CANDIDATE/'server/RackClick.Server.dll').read_bytes()).hexdigest()=='e66b56d22ee7bec817474ca20a4951b8f3daf099972e63439ed47555737de3f2')
    (OUT/'result.json').write_text(json.dumps(report,indent=2)+'\n','utf-8')
    print(json.dumps(report),flush=True)
sys.exit(0 if report['result']=='PASS' else 1)
