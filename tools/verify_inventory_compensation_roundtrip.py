"""Repeatable schema49 backup/restore laboratory. No builds, installations, Windows services or VM.
Only a brand-new owned loopback PG cluster and generated native DB identities.
Run after the coordinator supplies final49 app directory and external DLL hash.
"""
from pathlib import Path
import argparse,hashlib,json,os,secrets,shutil,subprocess,sys,time,traceback,uuid
ROOT=Path(__file__).resolve().parents[1]
R=ROOT
HERE=ROOT/'.local/inventory-compensation-verification'
HERE.mkdir(parents=True,exist_ok=True)
sys.path.insert(0,str(R/'development/server/tests'))
import pg_support as pg

QUEUES=['public.inventory_compensation_group_validation','public.inventory_compensation_journal_validation','public.inventory_compensation_journal_rows_validation']
class TrialFailure(Exception):pass
def require(test,code):
    if not test:raise TrialFailure(code)
def digest(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def save(path,value):path.write_text(json.dumps(value,ensure_ascii=True,indent=2)+'\n',encoding='utf-8')
def safe_tree(path):
    for p in [path,*path.parents]:
        require(not p.is_symlink() and not p.is_junction(),'artifact_reparse')

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--application-directory',required=True,type=Path)
    parser.add_argument('--expected-server-sha256',required=True);args=parser.parse_args()
    run=HERE/('run-'+uuid.uuid4().hex);run.mkdir();pg.protect_directory(run)
    started=time.monotonic();record={'schemaVersion':1,'status':'failed','stage':'artifact_snapshot','vmAccessed':False,'dAccessed':False,
        'buildsExecuted':0,'windowsServicesChanged':0,'productSourcesChanged':False,'operationalWindowsPackageAccepted':False}
    lab=None;stage='artifact_snapshot';exit_code=1
    try:
        app=args.application_directory.resolve();safe_tree(args.application_directory)
        require(len(args.expected_server_sha256)==64 and all(c in '0123456789abcdef'for c in args.expected_server_sha256),'invalid_external_pin')
        require((app/'RackClick.Server.dll').is_file() and digest(app/'RackClick.Server.dll')==args.expected_server_sha256,'server_pin_mismatch')
        snapshot=run/'application';snapshot.mkdir()
        files=[p for p in app.iterdir()if p.is_file()and(p.suffix in {'.dll','.pdb'}or p.name in {'RackClick.Server.deps.json','RackClick.Server.runtimeconfig.json'})]
        files.extend(p for p in (app/'database').glob('*.sql')if p.is_file())
        require((app/'database/049-inventory-compensation-v2.sql')in files,'registered49_sql_missing')
        pins={}
        for source in files:
            safe_tree(source);relative=source.relative_to(app);before=digest(source);target=snapshot/relative;target.parent.mkdir(parents=True,exist_ok=True)
            shutil.copyfile(source,target);require(before==digest(source)==digest(target),'artifact_changed_during_copy');pins[str(relative).replace('\\','/')]=before
        require(pins.get('RackClick.Server.dll')==args.expected_server_sha256,'copied_server_pin_mismatch')
        save(run/'artifact-sha256.private.json',pins);record.update(serverSha256=args.expected_server_sha256,artifactFiles=len(pins),schema49SqlSha256=pins['database/049-inventory-compensation-v2.sql'])
        lock=json.loads((R/'development/toolchain.lock.json').read_text(encoding='utf-8'))
        tools={x['id']:ROOT/'.local'/x['installDirectory']/x['executable']for x in lock['components']}
        clean=os.environ.copy()
        for key in list(clean):
            if key.upper().startswith(('RACKCLICK_','PG','CORECLR_','COR_','DOTNET_','COMPLUS_','CONNECTIONSTRINGS','MFAKEYSTORE','SQLSECRET','ASPNETCORE','BOOTSTRAP__','RECOVERY__')):clean.pop(key,None)
        clean.update(DOTNET_ROOT=str(tools['dotnet'].parent),DOTNET_CLI_HOME=str(run/'dotnet-home'),DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_EnableDiagnostics='0',MfaKeyStore__Enabled='false',PGTZ='UTC')
        os.environ.clear();os.environ.update(clean)
        pg.WORKSPACE=run;pg.SERVER_ROOT=snapshot;pg.DEFAULT_DLL=snapshot/'RackClick.Server.dll';pg.toolchain=lambda:tools
        lab=pg.Lab('native49-owned');lab.start();record['postgresql']=lab.sql('postgres','SHOW server_version',admin=True)
        def native_database(label):
            suffix=uuid.uuid4().hex;directory=lab.directory/label;directory.mkdir()
            db=pg.Database('rc_db_'+suffix,'rc_owner_'+suffix,secrets.token_urlsafe(32),'rc_runtime_'+suffix,secrets.token_urlsafe(32),directory)
            lab.sql('postgres','CREATE ROLE '+db.owner+' LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS PASSWORD '+pg.literal(db.owner_password)+';CREATE ROLE '+db.runtime+' LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS PASSWORD '+pg.literal(db.runtime_password)+';',admin=True,sensitive=True)
            lab.sql('postgres','CREATE DATABASE '+db.name+' OWNER '+db.owner+" TEMPLATE template0 ENCODING 'UTF8';",admin=True)
            lab.sql(db,'REVOKE ALL ON DATABASE '+db.name+' FROM PUBLIC;GRANT CONNECT ON DATABASE '+db.name+' TO '+db.runtime+';',admin=True)
            (directory/'owner.pgpass').write_text(f'127.0.0.1:{lab.port}:{db.name}:{db.owner}:{db.owner_password}\n',encoding='utf-8')
            save(directory/'profiles.private.json',{'ownerConnection':db.connection(lab.port,False),'runtimeConnection':db.connection(lab.port,True)})
            lab.metadata['databases'].append({'name':db.name,'label':label,'owner':db.owner,'runtime':db.runtime});return db
        def cli(label,body=None,arguments=None,environment=None):
            env=lab.environment();env.update(environment or {})
            command=[str(tools['dotnet']),str(snapshot/'RackClick.Server.dll'),*(arguments or ['--compensation-schema'])]
            completed=subprocess.run(command,input=json.dumps(body,ensure_ascii=True)if body is not None else None,
                stdout=subprocess.PIPE,stderr=subprocess.PIPE,env=env,cwd=snapshot,text=True,encoding='utf-8',timeout=180,creationflags=pg.NO_WINDOW)
            (run/(label+'.stdout.private.txt')).write_text(completed.stdout,encoding='utf-8');(run/(label+'.stderr.private.txt')).write_text(completed.stderr,encoding='utf-8')
            require(completed.returncode==0 and not completed.stderr,label+'_cli_failed')
            result=json.loads(completed.stdout);require(isinstance(result,dict),label+'_invalid_json');return result
        def prepare(db,label):
            result=cli(label,{'operation':'prepare-runtime','connectionString':db.connection(lab.port,False),'runtimeRole':db.runtime})
            require(result.get('code')=='compensation_runtime_prepared',label+'_not_prepared');return result['validation']
        def table_fingerprints(db):
            names=lab.sql(db,"SELECT c.relname FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND c.relkind='r' ORDER BY c.relname").splitlines()
            result={}
            for table in names:
                require(all(c in 'abcdefghijklmnopqrstuvwxyz_0123456789'for c in table),'unexpected_relation_identifier')
                if 'public.'+table in QUEUES:continue
                text=lab.sql(db,"SELECT jsonb_build_object('rows',count(*),'sha256',encode(sha256(convert_to(coalesce(string_agg(row_text,E'\\n' ORDER BY row_text COLLATE \"C\"),''),'UTF8')),'hex'))::text FROM (SELECT to_jsonb(t)::text AS row_text FROM public."+table+' t) s')
                result[table]=json.loads(text)
            return result
        def queues(db):return {name: int(lab.sql(db,'SELECT count(*) FROM '+name))for name in QUEUES}
        def rights(db):
            role=pg.literal(db.runtime)
            bad=lab.sql(db,"SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND c.relkind='r' AND c.relname LIKE 'inventory_compensation_%' AND (NOT has_table_privilege("+role+",c.oid,'SELECT') OR NOT has_table_privilege("+role+",c.oid,'INSERT') OR has_table_privilege("+role+",c.oid,'UPDATE,DELETE,TRUNCATE,REFERENCES,TRIGGER,MAINTAIN') OR has_any_column_privilege("+role+",c.oid,'UPDATE'))")
            require(bad=='0','evidence_runtime_rights_invalid')
            flags=lab.sql(db,"SELECT NOT rolsuper AND NOT rolcreatedb AND NOT rolcreaterole AND NOT rolbypassrls AND NOT rolreplication AND NOT has_schema_privilege(oid,'public','CREATE') AND NOT has_database_privilege(oid,current_database(),'CREATE,TEMP') AND has_sequence_privilege(oid,'public.inventory_compensation_journal_event_event_id_seq','USAGE') AND has_sequence_privilege(oid,'public.inventory_compensation_journal_event_event_id_seq','SELECT') AND NOT has_sequence_privilege(oid,'public.inventory_compensation_journal_event_event_id_seq','UPDATE') AND has_function_privilege(oid,'public.rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid)','EXECUTE') FROM pg_roles WHERE rolname="+role)
            require(flags=='t','runtime_identity_sequence_or_function_invalid')
            require(lab.sql(db,"SELECT count(*) FROM pg_proc p CROSS JOIN LATERAL aclexplode(coalesce(p.proacl,acldefault('f',p.proowner))) a WHERE p.oid='public.rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid)'::regprocedure AND a.grantee=0 AND a.privilege_type='EXECUTE'")=='0','lock_function_public_execute')
        def pg_command(label,db,exe,extra):
            env=lab.environment();env['PGPASSFILE']=str(db.directory/'owner.pgpass')
            command=[str(lab.pg_bin/(exe+'.exe')),'-w','-h','127.0.0.1','-p',str(lab.port),'-U',db.owner]
            if exe=='pg_dump':command+=['--dbname',db.name]
            else:command+=['--dbname',db.name]
            command+=extra
            with(run/(label+'.stdout.private.log')).open('wb')as stdout,(run/(label+'.stderr.private.log')).open('wb')as stderr:
                result=subprocess.run(command,stdout=stdout,stderr=stderr,stdin=subprocess.DEVNULL,env=env,cwd=run,timeout=180,creationflags=pg.NO_WINDOW)
            require(result.returncode==0,label+'_native_failed')
        stage='source_bootstrap';source=native_database('source');user='native49_'+uuid.uuid4().hex[:12];password=secrets.token_urlsafe(32)
        save(source.directory/'application-profile.private.json',{'username':user,'password':password})
        boot=lab.bootstrap(source,user,password,dll=snapshot/'RackClick.Server.dll')
        (run/'bootstrap.stdout.private.log').write_text(boot.stdout,encoding='utf-8');(run/'bootstrap.stderr.private.log').write_text(boot.stderr,encoding='utf-8')
        require(boot.returncode==0,'native49_bootstrap_failed');require(lab.sql(source,'SELECT max(version) FROM schema_migration')=='49','source_not_49')
        lab.grant_runtime(source);record['sourceInitialPrepare']=prepare(source,'source-prepare');rights(source)
        stage='real_inverse_history';server=lab.start_server(source,dll=snapshot/'RackClick.Server.dll');client=pg.Client(server)
        require(client.login(user,password).status==200,'source_login_failed');me=client.request('GET','/api/v1/me');require(me.status==200,'source_me_failed');actor=me.json()['user']['id']
        house=client.request('GET','/api/v1/systemhaus');require(house.status==200,'house_read_failed')
        def headers(revision):return {'X-RackClick-Actor':actor,'If-Match':'"'+str(revision)+'"','Idempotency-Key':str(uuid.uuid4())}
        create=client.request('POST','/api/v1/customers',{'name':'Synthetic native49 roundtrip'},headers(house.json()['revision']));require(create.status==201,'customer_create_failed')
        customer=create.json()['resource']['id'];revision=1;base='/api/v1/customers/'+customer
        def original(kind,payload):
            nonlocal revision
            response=client.request('POST',base+'/commands',{'type':kind,'payload':payload},headers(revision));require(response.status==200,'original_'+kind+'_failed')
            result=response.json();require(result['revision']==revision+1,'original_revision_invalid');revision=result['revision'];return result
        site=original('site.create',{'name':'Site'})['result']['resourceId']
        building=original('building.create',{'name':'Building','siteId':site})['result']['resourceId']
        room=original('room.create',{'name':'Room','buildingId':building})['result']['resourceId']
        rack=original('rack.create',{'name':'Rack','roomId':room,'sizeU':42})['result']['resourceId']
        a=original('device.create',{'name':'Local','kind':'rackEquipment','rackId':rack,'sizeU':1,'portGroups':[{'type':'rj45','count':4}]})['result']['resourceId']
        b=original('device.create',{'name':'Peer','kind':'rackEquipment','rackId':rack,'sizeU':1,'portGroups':[{'type':'rj45','count':2}]})['result']['resourceId']
        project=client.request('GET',base+'/project');require(project.status==200,'project_read_failed');project=project.json()
        local=sorted([p for p in project['ports']if p['deviceId']==a],key=lambda p:p['sortOrder']);peer=sorted([p for p in project['ports']if p['deviceId']==b],key=lambda p:p['sortOrder'])
        group=next(g['id']for g in project['portGroups']if g['deviceId']==a)
        original('connections.create',{'fromPortId':local[0]['id'],'toPortId':peer[0]['id'],'note':'Synthetic boundary cable'})
        native=original('ports.update',{'deviceId':a,'groupId':group,'groupType':'rj45','portIds':[local[0]['id']],'changes':{'status':'reserved','label':'Native source'}})
        def consent(causal,redo=False):
            request={'type':'operations.redo'if redo else'operations.compensate','payload':{'operationId':causal}}
            preview=client.request('POST',base+'/commands/preview',request,headers(revision));require(preview.status==200,'inverse_preview_failed');preview=preview.json()
            reserved=client.request('GET',base+'/compensation/previews/'+preview['previewId']+'/reserved-port-ids');require(reserved.status==200,'reserved_read_failed');reserved=reserved.json()
            require(len(reserved)==preview['reservedCount'] and len(set(reserved))==len(reserved),'reserved_set_invalid')
            ack=client.request('POST',base+'/compensation/previews/'+preview['previewId']+'/ack',{'previewId':preview['previewId'],'expectedRevision':revision,'acknowledgedImpact':True,'reservedPortIds':reserved,'acknowledgedReserved':bool(reserved)},headers(revision))
            require(ack.status==200,'consent_ack_failed');return request,preview,ack.json()['consentId']
        def apply_inverse(causal):
            nonlocal revision
            request,preview,c=consent(causal);h=headers(revision);h['X-RackClick-Consent-Id']=c
            response=client.request('POST',base+'/commands',request,h);require(response.status==200,'inverse_execute_failed');result=response.json();require(result['revision']==revision+1,'inverse_revision_invalid')
            previous=revision;revision=result['revision'];return result,{'request':request,'headers':h,'expected':previous,'receipt':result},preview
        undone,native_replay,native_preview=apply_inverse(native['operationId']);require(native_preview['reservedProfile']=='native-uuid-stream-v1'and native_preview['reservedCount']==1,'native_reservation_profile_not_exercised')
        native_pending=consent(undone['operationId'],True)[1]
        original('ports.update',{'deviceId':a,'groupId':group,'groupType':'rj45','portIds':[local[1]['id']],'changes':{'status':'reserved','label':'Group source'}})
        edited=original('device.editPortGroups',{'deviceId':a,'groups':[{'id':group,'type':'rj45','name':'Renamed synthetic group','prefix':'LAN ','retainedPortIds':[p['id']for p in reversed(local)],'addCount':1}],'removedPortIds':[]})
        group_undo,_,group_preview=apply_inverse(edited['operationId']);require(group_preview['reservedProfile']=='group-array-v2'and group_preview['reservedCount']==1,'group_reservation_profile_not_exercised')
        group_pending=consent(group_undo['operationId'],True)[1]
        require(client.request('GET',base+'/compensation/previews/'+group_pending['previewId']+'/impact').status==200,'source_pending_not_usable')
        server.close();lab.servers.remove(server)
        record['realHistory']={'originals':10,'inverses':2,'pendingAcknowledgedConsents':2,'usedConsents':2,'nativeReservedProfileExercised':True,'groupReservedProfileExercised':True}
        require(lab.sql(source,'SELECT count(*) FROM inventory_compensation_consent_use')=='2','used_history_missing')
        require(lab.sql(source,'SELECT count(*) FROM inventory_compensation_consent')=='4','ack_history_missing')
        qsource=queues(source);require(all(n>0 for n in qsource.values()),'source_queue_data_not_exercised');record['sourceQueueRows']=list(qsource.values())
        baseline=table_fingerprints(source);save(run/'source-table-fingerprints.private.json',baseline)
        sequence=lab.sql(source,'SELECT last_value::text||\'|\'||is_called::text FROM inventory_compensation_journal_event_event_id_seq')
        policy=cli('backup-policy',{'operation':'policy'});require(policy.get('validationQueueTables')==QUEUES,'backup_policy_not_exact')
        exclusions=policy['dumpExclusionArguments'];require(exclusions==['--exclude-table-data='+q for q in QUEUES],'backup_exclusion_flags_not_exact')
        stage='native_pg_dump';archive=run/'data.dump';pg_command('dump',source,'pg_dump',['--format=custom','--no-owner','--no-acl',*exclusions,'--file',str(archive)])
        record['dumpSha256']=digest(archive);record['dumpBytes']=archive.stat().st_size
        listing=subprocess.run([str(lab.pg_bin/'pg_restore.exe'),'--list',str(archive)],capture_output=True,env=lab.environment(),timeout=30,creationflags=pg.NO_WINDOW)
        require(listing.returncode==0 and not listing.stderr,'archive_list_failed');lines=listing.stdout.decode('utf-8').splitlines();(run/'toc.private.txt').write_bytes(listing.stdout)
        queue_schemas=0;queue_data=0
        for line in lines:
            parts=line.split()
            if len(parts)>=7 and parts[3:5]==['TABLE','public']and'public.'+parts[5]in QUEUES:queue_schemas+=1
            if len(parts)>=8 and parts[3:6]==['TABLE','DATA','public']and'public.'+parts[6]in QUEUES:queue_data+=1
        require(queue_schemas==3 and queue_data==0,'queue_schema_or_data_policy_invalid')
        selected=cli('filter-toc',{'operation':'filterRestoreList','archiveList':lines});require(selected.get('excludedLineIndexes')==[]and selected.get('lineCount')==len(lines),'unexpected_extra_toc_exclusion')
        uselist=run/'restore-list.private.txt';uselist.write_text('\n'.join(lines)+'\n',encoding='utf-8',newline='\n')
        stage='native_pg_restore';target=native_database('target');pg_command('restore',target,'pg_restore',['--single-transaction','--exit-on-error','--no-owner','--no-acl','--use-list',str(uselist),str(archive)])
        require(all(n==0 for n in queues(target).values()),'restored_queue_data_present')
        restored=table_fingerprints(target);require(restored==baseline,'restored_data_fingerprint_mismatch')
        require(lab.sql(target,'SELECT last_value::text||\'|\'||is_called::text FROM inventory_compensation_journal_event_event_id_seq')==sequence,'restored_sequence_mismatch')
        lab.grant_runtime(target);stage='restored_owner_prepare';validation=prepare(target,'target-prepare');rights(target)
        require(validation['historicalConsents']==2 and validation['groups']==1 and validation['operations']==12,'restored_validation_counts_invalid')
        require(table_fingerprints(target)==baseline,'owner_prepare_changed_restored_history');record['restoreValidation']=validation
        record['roundtrip']={'allPublicTableFingerprintsEqualExceptQueueData':True,'tablesCompared':len(baseline),'queueSchemasRetained':3,'queueDataEntriesExcluded':3,'restoredQueueRows':0,'journalSequencePreserved':True,'ownerRuntimePreparePassed':True,'evidenceRuntimeSelectInsertOnly':True}
        stage='new_host_epoch_and_replay';target_server=lab.start_server(target,dll=snapshot/'RackClick.Server.dll');old=pg.Client(target_server);old.cookie=client.cookie;old.csrf=client.csrf
        rejected=old.request('GET',base+'/compensation/previews/'+group_pending['previewId']+'/impact')
        require(rejected.status in(404,409),'old_pending_consent_accepted_by_new_host')
        replay=old.request('POST',base+'/commands',native_replay['request'],native_replay['headers'])
        require(replay.status==200 and replay.json()==native_replay['receipt'],'stored_inverse_replay_after_restore_failed')
        target_server.close();lab.servers.remove(target_server)
        require(table_fingerprints(target)==baseline,'restart_rejection_or_replay_changed_data')
        require(table_fingerprints(source)==baseline and queues(source)==qsource,'source_changed_after_backup')
        record.update(status='passed',stage='completed',sourceUnchanged=True,allConsentAndUseRowsPreserved=True,
            freshProcessRejectsOldPendingConsent=True,historicalConfirmedReplayWithoutNewEffect=True,
            limits=['Loopback development HTTP, not HTTPS/Windows installer/service','No operational RecoveryAdministrator or session revocation in this database-only clone','No MFA provider, keys, user QA or production adoption'])
        exit_code=0
    except Exception as error:
        record.update(status='failed',stage=stage,code=str(error)if isinstance(error,TrialFailure)else'native49_trial_failed',exceptionType=type(error).__name__)
        (run/'failure.private.log').write_text(traceback.format_exc(),encoding='utf-8')
    finally:
        if lab is not None:
            try:lab.close()
            except Exception:
                record.update(status='failed',code='owned_cluster_cleanup_failed');exit_code=1
            record['ownClusterStopped']=not lab.running
        record['elapsedSeconds']=round(time.monotonic()-started,2)
        record['privateArtifactsPreserved']=True
        save(run/'sanitized.json',record);save(HERE/'latest.json',{'directory':str(run),'result':record})
        print(json.dumps(record,ensure_ascii=True));return exit_code
if __name__=='__main__':sys.exit(main())
