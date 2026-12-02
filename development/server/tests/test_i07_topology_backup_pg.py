"""Independent PG17 backup/restore and two-session I07 integrity tests.

Breaks caught: omitted topology/journal/receipt bytes in a native backup, unsafe
restore ACLs or validation, unusable restored Undo/replay, and child mutations
that bypass the owner lock/final constraint. Real tools/HTTP only, no product edit.
Only these two named tests run; inherited TopologyApi cases are not rediscovered.
"""
from __future__ import annotations

import argparse
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import platform
import queue
import re
import subprocess
import sys
import threading
import time
import unittest
import uuid

ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'development/server/tests'))
import pg_support as pg
from test_i03_faces_gui import configure
from test_i03_group_role_matrix import MatrixLab
from test_i07_topology_api import TopologyApi,ApiLab,ApiResult,KEY,candidate_inputs,sha

QUEUES=('public.inventory_compensation_group_validation',
        'public.inventory_compensation_journal_validation',
        'public.inventory_compensation_journal_rows_validation')
CASES={
    'backup':'test_native_custom_dump_new_owner_restore_replay_undo_redo_and_trace',
    'concurrency':'test_runtime_rc_owner_lock_and_rr_rejection_preserve_committed_state',
}
SOURCES=tuple(Path(__file__).with_name(name) for name in (
    'test_i07_topology_backup_pg.py','test_i07_topology_api.py','test_i03_faces_gui.py',
    'test_i03_group_role_matrix.py','test_inventory_postgres.py','pg_support.py','test_postgres.py'))


class RuntimeSession:
    """One actual persistent restricted psql; markers expose no row values."""
    def __init__(self,test,label):
        self.test=test
        self.label=label+'-'+uuid.uuid4().hex
        self.lines=queue.Queue()
        self.errors=[]
        self.log=(test.db.directory/(self.label+'.private.txt')).open('w',encoding='utf-8')
        self.process=subprocess.Popen(test.psql_args(test.db,runtime=True),stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,stderr=subprocess.PIPE,text=True,encoding='utf-8',bufsize=1,
            env=test.pg_environment(test.db,True),creationflags=pg.NO_WINDOW)
        self.readers=[threading.Thread(target=self.read,args=(stream,is_error),daemon=True)
                      for stream,is_error in ((self.process.stdout,False),(self.process.stderr,True))]
        for reader in self.readers:reader.start()
        self.send('SET application_name='+pg.literal(self.label)+';')

    def read(self,stream,is_error):
        for line in stream:
            self.log.write(line);self.log.flush()
            if is_error:self.errors.append(line)
            else:self.lines.put(line.strip())

    def send(self,sql,marker=None):
        self.process.stdin.write(sql+'\n'+('SELECT '+pg.literal(marker)+';\n' if marker else ''))
        self.process.stdin.flush()

    def wait(self,marker,timeout=10):
        end=time.monotonic()+timeout
        while time.monotonic()<end:
            try:line=self.lines.get(timeout=min(.1,end-time.monotonic()))
            except queue.Empty:
                if self.process.poll() is not None:raise AssertionError('Runtime session stopped before marker; private log retained')
                continue
            if line==marker:return
        raise AssertionError('Runtime marker timed out; private log retained')

    def finish(self,timeout=10):
        self.process.wait(timeout=timeout)
        for reader in self.readers:reader.join(timeout=2)
        return self.process.returncode,''.join(self.errors)

    def close(self):
        if self.process.poll() is None:
            try:self.send('ROLLBACK;\n\\q')
            except (OSError,BrokenPipeError):pass
            try:self.process.wait(timeout=5)
            except subprocess.TimeoutExpired:self.process.kill();self.process.wait(timeout=5)
        for reader in self.readers:reader.join(timeout=2)
        for stream in (self.process.stdin,self.process.stdout,self.process.stderr):
            if stream:stream.close()
        self.log.close()


class TopologyBackupPg(TopologyApi):
    observations=[]

    def setUp(self):
        super().setUp()
        self.runtime_sessions=[]
        self.assertEqual(self.schema,51)

    def tearDown(self):
        for session in getattr(self,'runtime_sessions',[]):session.close()
        super().tearDown()

    def pg_environment(self,db,runtime=False):
        environment=self.lab.environment()
        if runtime:
            passfile=db.directory/'backup-runtime.private.pgpass'
            passfile.write_text(f'127.0.0.1:{self.lab.port}:{db.name}:{db.runtime}:{db.runtime_password}\n',encoding='utf-8')
        else:passfile=db.directory/'owner.pgpass'
        environment['PGPASSFILE']=str(passfile)
        return environment

    def psql_args(self,db,runtime=False):
        return [str(self.lab.pg_bin/'psql.exe'),'-X','-w','-v','ON_ERROR_STOP=1','-v','VERBOSITY=verbose',
                '-h','127.0.0.1','-p',str(self.lab.port),'-U',db.runtime if runtime else db.owner,'-d',db.name,'-At']

    def tool(self,name,db,arguments,log_name):
        command=[str(self.lab.pg_bin/(name+'.exe')),'-h','127.0.0.1','-p',str(self.lab.port),'-U',db.owner,*arguments]
        result=subprocess.run(command,env=self.pg_environment(db),capture_output=True,timeout=60,creationflags=pg.NO_WINDOW)
        (db.directory/(log_name+'.stdout.private.txt')).write_bytes(result.stdout)
        (db.directory/(log_name+'.stderr.private.txt')).write_bytes(result.stderr)
        self.assertEqual(result.returncode,0,name+' failed; private output retained')
        self.assertFalse(result.stderr,name+' emitted diagnostics; inspect private output')
        return result.stdout.decode('utf-8')

    def cli(self,payload,db,label):
        result=subprocess.run([str(self.lab.dotnet),str(pg.DEFAULT_DLL),'--compensation-schema'],
            input=json.dumps(payload),text=True,encoding='utf-8',env=self.lab.environment(),cwd=pg.SERVER_ROOT,
            capture_output=True,timeout=60,creationflags=pg.NO_WINDOW)
        (db.directory/(label+'.stdout.private.txt')).write_text(result.stdout,encoding='utf-8')
        (db.directory/(label+'.stderr.private.txt')).write_text(result.stderr,encoding='utf-8')
        self.assertEqual(result.returncode,0,'Native schema CLI rejected; private output retained')
        self.assertFalse(result.stderr,'Native schema CLI emitted diagnostics')
        return json.loads(result.stdout)

    def all_rows(self,db,exclude=QUEUES):
        names=self.lab.sql(db,"SELECT tablename FROM pg_tables WHERE schemaname='public' ORDER BY tablename").splitlines()
        self.assertTrue(all(re.fullmatch(r'[a-z][a-z0-9_]*',name) for name in names))
        names=[name for name in names if 'public.'+name not in exclude]
        queries=[f"SELECT jsonb_build_array('{name}',coalesce(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]')) FROM public.{name} t" for name in names]
        return dict(json.loads(line) for line in self.lab.sql(db,';\n'.join(queries)+';').splitlines())

    @staticmethod
    def digest(value):
        return hashlib.sha256(json.dumps(value,sort_keys=True,ensure_ascii=True,separators=(',',':')).encode()).hexdigest()

    def fixture(self):
        _,_,room,rack=self.hierarchy()
        dose,groups,ports=self.device('Native backup passive dose literal <b> Ω',kind='dose',room=room['id'],groups=[{'type':'rj45','count':2}])
        _,_,up=self.device('Native backup source endpoint',rack=rack['id'],groups=[{'type':'rj45','count':1}])
        _,_,down=self.device('Native backup destination endpoint',room=room['id'],kind='endDevice',groups=[{'type':'rj45','count':1}])
        self.connect(up[0],ports[0],note='External cable A');self.connect(ports[1],down[0],note='External cable B')
        before=self.snapshot();layout=self.data_layout(ports);request=str(uuid.uuid4())
        receipt=self.set_layout(dose,layout,revision=before['revision'],key=request).json()
        self.assertEqual(self.stored_layout(dose),layout)
        traced=self.assert_trace_contract(up[0])
        wanted=[up[0]['id'],ports[0]['id'],ports[1]['id'],down[0]['id']]
        self.assertTrue(any(path['portIds']==wanted for path in traced['paths']))
        return dict(device=dose,groups=groups,ports=ports,up=up[0],before=before,layout=layout,request=request,receipt=receipt)

    def assert_runtime(self,db):
        role=pg.literal(db.runtime)
        value=self.lab.sql(db,f"SELECT rolsuper,rolcreatedb,rolcreaterole,rolreplication,rolbypassrls FROM pg_roles WHERE rolname={role}")
        self.assertEqual(value,'f|f|f|f|f')
        self.assertEqual(self.lab.sql(db,f"SELECT has_schema_privilege({role},'public','CREATE'),has_database_privilege({role},current_database(),'CREATE,TEMP'),EXISTS(SELECT FROM pg_tables WHERE schemaname='public' AND tableowner={role})"),'f|f|f')
        self.assertEqual(self.lab.sql(db,f"SELECT bool_and(has_table_privilege({role},oid,'SELECT') AND has_table_privilege({role},oid,'INSERT') AND NOT has_table_privilege({role},oid,'UPDATE,DELETE,TRUNCATE')) FROM pg_class WHERE relnamespace='public'::regnamespace AND relkind='r' AND relname LIKE 'inventory_compensation_%'"),'t')

    def test_native_custom_dump_new_owner_restore_replay_undo_redo_and_trace(self):
        f=self.fixture();source=self.db;source_snapshot=self.snapshot()
        policy=self.cli({'operation':'policy'},source,'policy')
        self.assertEqual(tuple(policy['validationQueueTables']),QUEUES)
        exclusions=['--exclude-table-data='+name for name in QUEUES]
        self.assertEqual(policy['dumpExclusionArguments'],exclusions)
        source_queues=[int(self.lab.sql(source,'SELECT count(*) FROM '+name)) for name in QUEUES]
        self.assertGreater(sum(source_queues),0,'Queue exclusion must exercise populated source data')
        source_rows=self.all_rows(source)
        self.assertGreater(len(source_rows['inventory_compensation_journal_rows_part']),0)
        self.assertGreater(len(source_rows['inventory_compensation_journal_event']),0)
        self.server.close();self.server=None
        archive=source.directory/'topology51.private.dump'
        self.tool('pg_dump',source,['-Fc','--no-owner',*exclusions,'-f',str(archive),source.name],'pg-dump')
        toc=self.tool('pg_restore',source,['--list',str(archive)],'archive-list')
        filtered=self.cli({'operation':'filterRestoreList','archiveList':toc.splitlines()},source,'filter-list')
        self.assertEqual(filtered['excludedLineIndexes'],[],'Dump already excludes exactly queue DATA')
        for name in QUEUES:
            table=name.split('.')[1]
            self.assertFalse(any(' TABLE DATA public '+table+' ' in line for line in toc.splitlines()))
        target=self.lab.create_database('native51-restored-new-owner')
        self.assertNotEqual((source.name,source.owner,source.runtime),(target.name,target.owner,target.runtime))
        self.assertEqual(self.lab.sql(target,"SELECT count(*) FROM pg_tables WHERE schemaname='public'"),'0')
        self.tool('pg_restore',target,['--no-owner','--no-acl','--single-transaction','--exit-on-error','-d',target.name,str(archive)],'pg-restore')
        self.assertEqual(self.lab.sql(target,'SELECT count(*) FROM schema_migration'),'51')
        self.assertEqual(self.lab.sql(target,'SELECT max(version) FROM schema_migration'),'51')
        self.assertEqual([int(self.lab.sql(target,'SELECT count(*) FROM '+name)) for name in QUEUES],[0,0,0])
        # Native preparation includes ValidateRestoreAsync on actual restored
        # documents, map integrity, receipts and ACL; no bootstrap or SQL repair.
        self.lab.grant_runtime(target)
        prepared=self.lab.runtime_preparations[target.name]
        self.assertEqual(prepared['code'],'compensation_runtime_prepared')
        self.assertGreater(prepared['validation']['journals'],0)
        self.assert_runtime(target)
        restored_rows=self.all_rows(target)
        self.assertEqual(restored_rows,source_rows,'Native restore changed non-excluded durable table rows')
        sequence='inventory_compensation_journal_event_event_id_seq'
        self.assertEqual(self.lab.sql(source,f'SELECT last_value,is_called FROM {sequence}'),self.lab.sql(target,f'SELECT last_value,is_called FROM {sequence}'))
        self.assertEqual(self.lab.sql(target,"SELECT bool_and(rc_internal_topology_valid(systemhaus_id,customer_id,id,properties->'rackclickInternalTopologyV1')) FROM inventory_device WHERE properties ? 'rackclickInternalTopologyV1'"),'t')
        self.db=target;self.server=self.lab.start_server(target)
        self.admin=pg.Client(self.server);self.admin.actor_id=self.admin_id
        self.expect(self.admin.login('qa-inventory-admin',self.password),200)
        self.assertEqual(self.snapshot(),source_snapshot)
        self.assertEqual(self.stored_layout(f['device']),f['layout'])
        self.assert_trace_contract(f['up'])
        replay_rows=self.complete_state()
        replay=self.set_layout(f['device'],f['layout'],revision=f['before']['revision'],key=f['request']).json()
        self.assertEqual(replay,f['receipt']);self.assertEqual(self.complete_state(),replay_rows)
        undone=self.inverse(f['receipt']['operationId'])
        after=self.snapshot()
        for key in ('devices','portGroups','ports','connections'):self.assertEqual(after[key],f['before'][key])
        self.inverse(undone['operationId'],redo=True)
        self.assertEqual(self.stored_layout(f['device']),f['layout'])
        self.assertEqual(self.snapshot()['connections'],source_snapshot['connections'])
        self.assert_trace_contract(f['up'])
        self.assertEqual(self.all_rows(source),source_rows,'Restore operations changed the source database')
        self.observations.append(dict(case='backup',customPgDump=True,newEmptyDatabaseAndOwner=True,noOwnerNoAclRestore=True,
            exactNonQueueTables=len(source_rows),exactRows=sum(map(len,source_rows.values())),queueSourceRows=sum(source_queues),queueRestoredRows=0,
            journalParts=len(source_rows['inventory_compensation_journal_rows_part']),schemaReceipts=51,
            sourceDataSha256=self.digest(source_rows),restoredDataSha256=self.digest(restored_rows),
            archiveBytes=archive.stat().st_size,archiveSha256=sha(archive),nativeValidation=prepared['validation'],
            restrictedRuntime=True,freshLogin=True,replayExact=True,undoRedoAfterRestore=True,traceAfterRestore=True,sourceUnchanged=True))

    def test_runtime_rc_owner_lock_and_rr_rejection_preserve_committed_state(self):
        f=self.fixture();before=self.complete_state();self.assert_runtime(self.db)
        did=pg.literal(f['device']['id']);gid=pg.literal(f['groups'][0]['id'])
        a=RuntimeSession(self,'topology-a');b=RuntimeSession(self,'retype-b');self.runtime_sessions.extend((a,b))
        # A is an explicit typed-map row update, preserving its exact JSON bytes.
        a.send(f'BEGIN ISOLATION LEVEL READ COMMITTED; UPDATE inventory_device SET properties=properties WHERE id={did};','A_LOCKED');a.wait('A_LOCKED')
        b.send('BEGIN ISOLATION LEVEL READ COMMITTED;','B_STARTED');b.wait('B_STARTED')
        b.send(f"UPDATE inventory_port_group SET type='sfp' WHERE id={gid};",'B_OWNER_ACQUIRED')
        waiting=False;end=time.monotonic()+5
        while time.monotonic()<end:
            waiting=self.lab.sql('postgres',"SELECT EXISTS(SELECT 1 FROM pg_stat_activity WHERE application_name="+pg.literal(b.label)+" AND wait_event_type='Lock' AND state='active')")=='t'
            if waiting:break
            time.sleep(.03)
        self.assertTrue(waiting,'Child retype did not wait for the owner row lock')
        a.send('COMMIT;','A_COMMITTED');a.wait('A_COMMITTED');b.wait('B_OWNER_ACQUIRED')
        owner_xmin=self.lab.sql(self.db,f'SELECT xmin::text FROM inventory_device WHERE id={did}')
        b.send(f"UPDATE inventory_port SET type='sfp' WHERE group_id={gid}; SET CONSTRAINTS ALL IMMEDIATE; COMMIT;\n\\q")
        code,error=b.finish();self.assertNotEqual(code,0);self.assertIn('23514',error)
        self.assertIn('inventory_internal_topology',error)
        self.assertEqual(self.complete_state(),before,'Rejected concurrent retype changed committed inventory or journal bytes')
        self.assertEqual(self.lab.sql(self.db,f'SELECT xmin::text FROM inventory_device WHERE id={did}'),owner_xmin,
                         'Child lock/validation performed an artificial owner UPDATE')
        # A committed, valid child update is essential here: rollback alone
        # would also hide a buggy artificial owner UPDATE made by its trigger.
        valid=subprocess.run(self.psql_args(self.db,True),
            input=f'BEGIN ISOLATION LEVEL READ COMMITTED; UPDATE inventory_port SET label=label WHERE group_id={gid}; COMMIT;',
            env=self.pg_environment(self.db,True),text=True,encoding='utf-8',capture_output=True,timeout=15,creationflags=pg.NO_WINDOW)
        (self.db.directory/'valid-rc-child.stderr.private.txt').write_text(valid.stderr,encoding='utf-8')
        self.assertEqual(valid.returncode,0,'Valid child UPDATE failed; private output retained')
        self.assertFalse(valid.stderr)
        self.assertEqual(self.complete_state(),before)
        self.assertEqual(self.lab.sql(self.db,f'SELECT xmin::text FROM inventory_device WHERE id={did}'),owner_xmin,
                         'A successful child UPDATE made an artificial owner UPDATE')
        for label,change in (('device',f'UPDATE inventory_device SET properties=properties WHERE id={did}'),
                             ('child',f"UPDATE inventory_port SET label=label WHERE group_id={gid}")):
            run=subprocess.run(self.psql_args(self.db,True),input='BEGIN ISOLATION LEVEL REPEATABLE READ; '+change+'; COMMIT;',
                env=self.pg_environment(self.db,True),text=True,encoding='utf-8',capture_output=True,timeout=15,creationflags=pg.NO_WINDOW)
            (self.db.directory/(label+'-rr.stderr.private.txt')).write_text(run.stderr,encoding='utf-8')
            self.assertNotEqual(run.returncode,0);self.assertIn('25001',run.stderr)
            self.assertEqual(self.complete_state(),before)
            self.assertEqual(self.lab.sql(self.db,f'SELECT xmin::text FROM inventory_device WHERE id={did}'),owner_xmin)
        self.observations.append(dict(case='concurrency',twoRestrictedRuntimeSessions=True,rcWaitObservedInPgStatActivity=True,
            rejectedRetypeSqlState='23514',rrDeviceSqlState='25001',rrChildSqlState='25001',
            committedInventoryJournalExact=True,ownerXminUnchangedByChild=True,successfulChildUpdateNoArtificialOwnerUpdate=True,
            stateSha256=self.digest(before)))


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    for name in ('workspace','candidate','output'):parser.add_argument('--'+name,type=Path,required=True)
    parser.add_argument('--expected-manifest-sha256',required=True)
    parser.add_argument('--case',choices=CASES,action='append')
    args=parser.parse_args();output=args.output.resolve();workspace=args.workspace.resolve(strict=True)
    if output.exists() or not output.is_relative_to((ROOT/'.local').resolve()):parser.error('Output must be NEW under this checkout .local')
    manifest=candidate_inputs(args.candidate,args.expected_manifest_sha256)
    if manifest['schema']!=51:parser.error('Complete schema51 candidate required')
    output.mkdir(parents=True,exist_ok=False);pg.protect_directory(output)
    pins={path.relative_to(ROOT).as_posix():sha(path) for path in SOURCES}
    for path in SOURCES:
        target=output/'sources'/path.relative_to(ROOT);target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(path.read_bytes())
    configure(workspace,output,args.candidate.resolve()/'server/RackClick.Server.dll')
    lab=ApiLab('i07-native-backup51');TopologyBackupPg.lab=lab;TopologyBackupPg.schema=51;TopologyBackupPg.observations=[]
    selected=args.case or list(CASES);tick=time.monotonic()
    report=dict(result='FAIL',schemaVersion=51,startedUtcMeasured=datetime.now(timezone.utc).isoformat(),platform=platform.platform(),
        externalManifestSha256=args.expected_manifest_sha256.lower(),serverSha256=sha(pg.DEFAULT_DLL),candidateFileCount=len(manifest['files']),
        selectedCases=selected,sourcePins=pins,freshCluster=True,restrictedRuntime=True,separateOwner=True,
        buildExecuted=False,productModified=False,installed=False,edgeStarted=False,dAccessed=False,vmAccessed=False,realQaAccessed=False)
    try:
        with lab,(output/'tests.private.log').open('w',encoding='utf-8') as log:
            result=unittest.TextTestRunner(stream=log,verbosity=2,resultclass=ApiResult).run(
                unittest.TestSuite(TopologyBackupPg(CASES[name]) for name in selected))
            report.update(result='PASS' if result.wasSuccessful() else 'FAIL',testsRun=result.testsRun,failures=len(result.failures),errors=len(result.errors),
                cases=result.records,observations=TopologyBackupPg.observations,postgresql=lab.sql('postgres','SHOW server_version'))
    except Exception as error:
        import traceback
        (output/'failure.private.log').write_text(traceback.format_exc(),encoding='utf-8');report['fixtureFailureType']=type(error).__name__
    finally:
        try:candidate_inputs(args.candidate,args.expected_manifest_sha256);report['candidateUnchanged']=True
        except Exception:report.update(candidateUnchanged=False,result='FAIL')
        report.update(labStopped=not lab.running,serversStopped=all(server.process.poll() is not None for server in lab.servers),
                      seconds=round(time.monotonic()-tick,3),testSourceSha256=sha(Path(__file__)))
        (output/'result.json').write_text(json.dumps(report,ensure_ascii=True,indent=2)+'\n',encoding='utf-8')
    print(json.dumps({key:value for key,value in report.items() if key not in ('cases','sourcePins')},ensure_ascii=True))
    return 0 if report['result']=='PASS' and report['labStopped'] and report['serversStopped'] else 1


if __name__=='__main__':raise SystemExit(main())
