"""A04 retention contract: new HTTP executions on a pinned schema51 candidate.

No TTL is simulated: owner SQL only ages real receipts/audit records. Partial
evidence removal is an explicit corruption fixture, never a supported purge.
Exact 30d means exact at a PostgreSQL UTC anchor, not at a later HTTP instant.
"""
from __future__ import annotations

import argparse
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import platform
import re
import secrets
import sys
import time
import unittest
import uuid

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT/'development/server/tests'))
import pg_support as pg
from test_i03_faces_gui import configure
from test_i07_topology_api import ApiLab, ApiResult, TopologyApi, candidate_inputs

AGES = (('before30d', 30*86400-60), ('exact30d', 30*86400),
        ('after30d', 30*86400+60), ('365d', 365*86400))


def sha(path): return hashlib.sha256(Path(path).read_bytes()).hexdigest()
def uid(): return str(uuid.uuid4())
def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, ensure_ascii=True,
                                    separators=(',', ':')).encode()).hexdigest()


class OperationRetention(TopologyApi):
    observations = []

    def durable(self):
        # Compare actual rows by table. Every aggregate has an explicit order;
        # no order-sensitive UNION/string concatenation is used as a witness.
        names = self.lab.sql(self.db, "SELECT tablename FROM pg_tables WHERE schemaname='public' ORDER BY tablename").splitlines()
        self.assertTrue(all(re.fullmatch(r'[a-z][a-z0-9_]*', name) for name in names))
        queries = [f"SELECT jsonb_build_array('{name}',COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]')) FROM public.\"{name}\" t" for name in names]
        return dict(json.loads(line) for line in self.lab.sql(self.db, ';\n'.join(queries)+';').splitlines())

    def save_private_rows(self, label, rows):
        path = self.db.directory/(label+'.private.json')
        path.write_text(json.dumps(rows, sort_keys=True, ensure_ascii=True, indent=2)+'\n', encoding='utf-8')
        return sha(path)

    def state_response(self, key, client=None, customer=None):
        return self.expect((client or self.admin).request('GET',
            f'/api/v1/customers/{customer or self.customer_id}/operations/{key}'), 200)

    def age(self, key, seconds, table='operation'):
        self.assertIn(table, ('operation', 'operation_cancellation'))
        # One statement fixes both timestamps against precisely the same anchor.
        # UTC session makes the archived observation unambiguous across DST.
        sql = f"""SET TIME ZONE 'UTC';
          WITH anchor AS MATERIALIZED (SELECT clock_timestamp() AS t),
          receipt AS (UPDATE {table} SET created_at=(SELECT t FROM anchor)-make_interval(secs=>{seconds})
            WHERE request_id='{key}' RETURNING created_at),
          audit AS (UPDATE audit_event SET occurred_at=(SELECT t FROM anchor)-make_interval(secs=>{seconds})
            WHERE request_id='{key}' RETURNING occurred_at)
          SELECT jsonb_build_object('anchorUtc',anchor.t,'storedUtc',receipt.created_at,
            'ageAtAnchorSeconds',extract(epoch FROM anchor.t-receipt.created_at),
            'auditSameInstant',audit.occurred_at=receipt.created_at) FROM anchor,receipt,audit;"""
        value = json.loads(self.lab.sql(self.db, sql).splitlines()[-1])
        self.assertEqual(value['ageAtAnchorSeconds'], seconds)
        self.assertTrue(value['auditSameInstant'])
        self.assertIsNotNone(datetime.fromisoformat(value['anchorUtc']).tzinfo)
        return value

    def measured(self, anchor, send):
        started = time.monotonic()
        response = send()
        elapsed = time.monotonic()-started
        now = self.lab.sql(self.db, "SET TIME ZONE 'UTC'; SELECT clock_timestamp()::text").splitlines()[-1]
        delta = (datetime.fromisoformat(now)-datetime.fromisoformat(anchor['anchorUtc'])).total_seconds()
        return response, dict(httpElapsedSeconds=round(elapsed, 6),
                              anchorToPostHttpPgSeconds=delta)

    def test_committed_receipts_and_status_survive_30d_boundaries_and_365d(self):
        observations = []
        for label, seconds in AGES:
            with self.subTest(age=label):
                revision = self.snapshot()['revision']; key = uid()
                payload = {'name':'A04 retained commit '+label}
                initial = self.command('site.create', payload, revision=revision, key=key)
                first_replay = self.command('site.create', payload, revision=revision, key=key)
                first_state = self.state_response(key)
                self.assertEqual(first_replay.json(), initial.json())
                self.assertEqual(first_state.json()['operation'], initial.json())
                anchor = self.age(key, seconds); before = self.durable()
                replay, measured = self.measured(anchor, lambda:self.command('site.create', payload, revision=revision, key=key))
                state = self.state_response(key)
                self.assertEqual(replay.body, first_replay.body, 'Aging changed replay bytes')
                self.assertEqual(state.body, first_state.body, 'Aging changed status bytes at the same customer revision')
                self.assertEqual(replay.json(), initial.json())
                self.assertEqual(state.json()['state'], 'committed')
                self.assertEqual(state.json()['operation'], initial.json())
                self.assertEqual(before, self.durable(), 'Replay/status wrote durable rows')
                self.assertEqual(self.lab.sql(self.db, f"SELECT count(*) FROM operation WHERE request_id='{key}'; SELECT count(*) FROM audit_event WHERE request_id='{key}'"), '1\n1')
                observations.append(dict(age=label, **anchor, **measured,
                    replayBytesStable=True, statusBytesStable=True, exactReceipt=True, noWrites=True,
                    initialResponseBytesEqualReplay=initial.body==first_replay.body))
        self.observations.append(dict(case=self._testMethodName, ages=observations,
            boundaryPrecision='Exact at fixture PG UTC anchor; HTTP occurs later by the measured elapsed interval'))

    def test_cancelled_tombstones_survive_boundaries_and_reject_late_or_changed_body(self):
        observations = []
        for label, seconds in AGES:
            with self.subTest(age=label):
                key = uid(); revision = self.snapshot()['revision']
                payload = {'name':'A04 never executed '+label}
                initial = self.cancel('site.create', payload, key, revision=revision)
                replay0 = self.cancel('site.create', payload, key, revision=revision)
                status0 = self.state_response(key)
                self.assertEqual(initial.json(), replay0.json())
                anchor = self.age(key, seconds, 'operation_cancellation'); before = self.durable()
                replay, measured = self.measured(anchor, lambda:self.cancel('site.create', payload, key, revision=revision))
                status = self.state_response(key)
                self.assertEqual(replay.body, replay0.body)
                self.assertEqual(status.body, status0.body)
                self.assertEqual(replay.body, status.body)
                self.assertEqual(replay.json(), initial.json())
                self.assertEqual(replay.json()['state'], 'cancelled')
                self.expect(self.command('site.create', payload, revision=revision, key=key, status=409), 409, 'operation_cancelled')
                self.expect(self.command('site.create', {'name':'altered'}, revision=revision, key=key, status=409), 409, 'request_id_reused')
                self.expect(self.cancel('site.create', {'name':'altered'}, key, revision=revision, status=409), 409, 'request_id_reused')
                self.assertEqual(before, self.durable(), 'Old fence replay/rejections changed durable rows')
                self.assertEqual(self.lab.sql(self.db, f"SELECT count(*) FROM operation WHERE request_id='{key}'; SELECT count(*) FROM operation_cancellation WHERE request_id='{key}'; SELECT count(*) FROM audit_event WHERE request_id='{key}'"), '0\n1\n1')
                observations.append(dict(age=label, **anchor, **measured, replayAndStatusBytesStable=True,
                    receiptExact=True, late409='operation_cancelled', changed409='request_id_reused', noWrites=True,
                    initialResponseBytesEqualReplay=initial.body==replay0.body))
        self.observations.append(dict(case=self._testMethodName, ages=observations))

    def test_not_recorded_is_unknown_and_old_cancel_fence_blocks_delayed_write(self):
        key = uid(); payload = {'name':'A04 absent is not success'}
        before = self.durable(); state = self.state_response(key).json()
        self.assertEqual(state['state'], 'notRecorded'); self.assertIsNone(state['operation'])
        self.assertEqual(before, self.durable())
        self.assertEqual(self.snapshot()['sites'], [])
        # Never delete a receipt/fence to fabricate a native TTL. This request
        # has genuinely never been submitted; its new cancellation is aged.
        first = self.cancel('site.create', payload, key).json()
        anchor = self.age(key, 365*86400, 'operation_cancellation'); before = self.durable()
        self.expect(self.command('site.create', payload, revision=1, key=key, status=409),409,'operation_cancelled')
        self.assertEqual(self.state_response(key).json(), first)
        self.assertEqual(before, self.durable()); self.assertEqual(self.snapshot()['sites'], [])
        self.observations.append(dict(case=self._testMethodName, **anchor, notRecordedIsNotSuccess=True,
                                     fenceBeforeLateWrite=True, oldFenceBlocks=True, noWrites=True))

    def test_old_intact_journal_compensation_and_redo_use_native_v2_consent(self):
        _, _, _, rack = self.hierarchy()
        device, _, _ = self.device('A04 old original', rack=rack['id'])
        before = self.snapshot()
        payload = {'id':device['id'], 'name':'A04 changed and aged'}
        changed = self.command('device.update', payload).json()
        anchor = self.age(changed['requestId'], 365*86400)
        self.assertEqual(self.lab.sql(self.db, f"SELECT evidence_kind FROM inventory_compensation_operation_metadata WHERE operation_id='{changed['operationId']}'"), 'journal')
        undo = self.inverse(changed['operationId'])
        for collection in ('devices','portGroups','ports','connections'):
            self.assertEqual(self.snapshot()[collection], before[collection])
        undo_anchor = self.age(undo['requestId'], 365*86400)
        redo = self.inverse(undo['operationId'], redo=True)
        self.assertEqual(next(d for d in self.snapshot()['devices'] if d['id']==device['id'])['name'], payload['name'])
        self.assertEqual(redo['revision'], undo['revision']+1)
        self.observations.append(dict(case=self._testMethodName, originalAge=anchor, undoAge=undo_anchor,
            nativePreviewReservedImpactAck=True, intactEvidenceUndo=True, agedCausalRedo=True, sameResource=True))

    def test_missing_original_journal_manifest_rejects_without_reconstruction_or_execution(self):
        _, _, _, rack = self.hierarchy()
        device, _, _ = self.device('A04 missing evidence original', rack=rack['id'])
        revision = self.snapshot()['revision']; payload = {'id':device['id'],'name':'A04 committed despite lost evidence'}
        original = self.command('device.update', payload, revision=revision).json()
        self.age(original['requestId'], 365*86400)
        replay0 = self.command('device.update', payload, revision=revision, key=original['requestId'])
        status0 = self.state_response(original['requestId'])
        evidence = original['operationId']
        command = {'type':'operations.compensate','payload':{'operationId':evidence}}
        current_revision = self.snapshot()['revision']
        headers = {'If-Match':f'"{current_revision}"','X-RackClick-Actor':self.admin_id}
        prepared = self.expect(self.admin.request('POST',f'/api/v1/customers/{self.customer_id}/commands/preview',command,headers),200).json()
        self.assertEqual(prepared['evidenceKind'],'journal')
        path = f'/api/v1/customers/{self.customer_id}/compensation/previews/{prepared["previewId"]}'
        reserved = self.expect(self.admin.request('GET',path+'/reserved-port-ids'),200).json()
        self.expect(self.admin.request('GET',path+'/impact'),200)
        consent = self.expect(self.admin.request('POST',path+'/ack',{'previewId':prepared['previewId'],
            'expectedRevision':current_revision,'acknowledgedImpact':True,'reservedPortIds':reserved,
            'acknowledgedReserved':bool(reserved)},headers),200).json()
        self.assertGreater(int(self.lab.sql(self.db, f"SELECT count(*) FROM inventory_compensation_evidence_manifest WHERE evidence_id='{evidence}'")),0)
        # Deliberate partial corruption by the migration owner. Preserve the
        # journal, metadata marker, operation and cancellation fences. Remove
        # only transport evidence and its dependent semantic transport rows.
        self.lab.sql(self.db, f"""BEGIN;
          DELETE FROM inventory_compensation_journal_rows_part WHERE evidence_id='{evidence}';
          DELETE FROM inventory_compensation_journal_rows_row WHERE evidence_id='{evidence}';
          DELETE FROM inventory_compensation_evidence_part WHERE evidence_id='{evidence}';
          DELETE FROM inventory_compensation_evidence_manifest WHERE evidence_id='{evidence}'; COMMIT;""")
        before = self.durable(); before_sha = self.save_private_rows('missing-evidence-before', before)
        preview = self.expect(self.admin.request('POST',f'/api/v1/customers/{self.customer_id}/commands/preview',command,headers),409,'compensation_evidence_missing')
        # A real consent issued while evidence was intact cannot bypass its
        # loss. The no-consent legacy path cannot reconstruct evidence either.
        headers.update({'Idempotency-Key':uid(),'X-RackClick-Consent-Id':consent['consentId']})
        direct = self.expect(self.admin.request('POST',f'/api/v1/customers/{self.customer_id}/commands',command,headers),409,'compensation_evidence_missing')
        legacy = self.expect(self.command('operations.compensate',{'operationId':evidence},status=409),409,'compensation_consent_required')
        self.assertEqual(self.command('device.update',payload,revision=revision,key=original['requestId']).body,replay0.body)
        self.assertEqual(self.state_response(original['requestId']).body,status0.body)
        after = self.durable(); after_sha = self.save_private_rows('missing-evidence-after',after)
        self.assertEqual(before, after, 'Missing evidence caused reconstruction, preview persistence or inverse execution')
        self.assertEqual(before_sha,after_sha)
        self.observations.append(dict(case=self._testMethodName, fixture='Manual partial corruption, unsupported as TTL/purge',
            preview409=preview.json()['error'], direct409=direct.json()['error'], legacy409=legacy.json()['error'],
            priorNativeConsent=True, receiptAndStatusStillConfirmed=True, noReconstruction=True, noExecution=True,
            stableOrderedDurableSnapshotSha256=before_sha, privateSnapshotsExact=True))

    def test_old_transactional_audit_paginates_correlates_scope_and_keeps_actor_identity(self):
        other, _, _ = self.add_user('a04-second-identity', ['inventory.read','inventory.edit'], self.customer_id)
        different = self.customer('A04 separate scope')['id']; receipts = []
        for index in range(3):
            original = self.command('site.create',{'name':'A04 old audited '+str(index)}).json()
            self.age(original['requestId'],365*86400+index)
            receipts.append(original)
        before = self.durable(); events = []; cursor = None; pages = 0
        while True:
            path = f'/api/v1/admin/audit?limit=1&actorId={self.admin_id}'
            if cursor: path += '&beforeId='+cursor
            response = self.expect(self.admin.request('GET',path),200)
            page = response.json(); pages += 1
            if pages <= 2:
                target = self.db.directory/f'audit-page-{pages:02d}.private.json'
                target.write_bytes(response.body)
                self.lab.audit_pages = getattr(self.lab,'audit_pages',[]) + [
                    dict(path=str(target),sha256=sha(target),page=pages,source='Exact real GET audit response body; no headers')]
            self.assertLessEqual(len(page['events']),1)
            events.extend(page['events']); cursor = page['nextBeforeId']
            if cursor is None: break
            self.assertLess(pages,30, 'Audit cursor failed to advance')
        self.assertEqual(len({event['id'] for event in events}),len(events))
        for original in receipts:
            event = next(event for event in events if event['id']==original['operationId'])
            self.assertEqual(event['requestId'],original['requestId'])
            self.assertEqual(event['actor']['id'],self.admin_id)
            self.assertEqual(event['action'],'inventory.site.create')
            sql = json.loads(self.lab.sql(self.db,f"SELECT jsonb_build_object('customer',after_json->>'customerId','resource',resource_id,'request',request_id,'id',id,'actor',actor_id) FROM audit_event WHERE id='{event['id']}'"))
            self.assertEqual((sql['customer'],sql['resource'],sql['request'],sql['id'],sql['actor']),
                (self.customer_id,event['resourceId'],original['requestId'],original['operationId'],self.admin_id))
            state = self.state_response(original['requestId'],client=other).json()
            self.assertEqual(state['state'],'notRecorded'); self.assertIsNone(state['operation'])
            self.expect(self.admin.request('GET',f'/api/v1/customers/{different}/operations/{original["requestId"]}'),404,'not_found')
        self.expect(other.request('GET','/api/v1/admin/audit'),403,'forbidden')
        self.assertEqual(before,self.durable())
        self.observations.append(dict(case=self._testMethodName, oldRealHttpAuditRows=3,
            pageSize=1,pages=pages,noDuplicateIds=True,requestOperationResourceActorScopeCorrelated=True,
            secondIdentityDoesNotInheritReceipt=True, wrongCustomer404=True, noWrites=True))

    def test_forced_audit_503_rolls_back_trace_correlates_privately_then_cancel_fences(self):
        key = uid(); canary = 'A04-PRIVATE-CANARY-'+secrets.token_hex(16)
        payload = {'name':canary}; revision = self.snapshot()['revision']
        # P0001 reaches the real middleware 503 handler. AFTER audit proves the
        # transactional write path was entered; sequence is a nontransactional
        # witness only, and is excluded from row equality by design.
        self.lab.sql(self.db, "CREATE SEQUENCE a04_audit_witness; CREATE FUNCTION a04_fail_audit() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM nextval('a04_audit_witness'); RAISE EXCEPTION 'A04 forced audit rollback'; END $$; CREATE TRIGGER a04_fail_audit AFTER INSERT ON audit_event FOR EACH ROW EXECUTE FUNCTION a04_fail_audit(); "+f'GRANT USAGE ON SEQUENCE a04_audit_witness TO {self.db.runtime};')
        before = self.durable()
        try:
            failed = self.expect(self.command('site.create',payload,revision=revision,key=key,status=503),503,'service_unavailable')
            self.assertEqual(self.lab.sql(self.db,'SELECT is_called FROM a04_audit_witness'),'t')
            self.assertEqual(before,self.durable(), '503 did not roll back inventory/revision/receipt/audit/journal')
        finally:
            self.lab.sql(self.db,'DROP TRIGGER a04_fail_audit ON audit_event; DROP FUNCTION a04_fail_audit(); DROP SEQUENCE a04_audit_witness;')
        self.assertEqual(set(failed.json()),{'error','traceId'})
        trace = failed.json()['traceId']; self.assertTrue(isinstance(trace,str) and trace)
        private_log = self.server.log_path.read_text('utf-8',errors='replace')
        self.assertIn(trace,private_log)
        for secret in (canary,self.password,self.admin.csrf,self.admin.cookie,self.db.owner_password,self.db.runtime_password):
            self.assertNotIn(secret,private_log); self.assertNotIn(secret,failed.body.decode('utf-8'))
        self.assertEqual(self.state_response(key).json()['state'],'notRecorded')
        self.assertEqual(self.snapshot()['sites'],[])
        cancelled = self.cancel('site.create',payload,key,revision=revision).json()
        before = self.durable()
        self.expect(self.command('site.create',payload,revision=revision,key=key,status=409),409,'operation_cancelled')
        self.assertEqual(self.state_response(key).json(),cancelled)
        self.assertEqual(before,self.durable())
        self.observations.append(dict(case=self._testMethodName,http503=True,afterAuditWitness=True,
            fullTransactionalRollback=True,traceIdCorrelatedInPrivateServerLog=True,
            canaryAndCredentialsAbsentFromResponseAndServerLog=True,notRecordedAfterRollback=True,
            laterCancelFenceBlocksDelayedWrite=True))


CASES = ('test_committed_receipts_and_status_survive_30d_boundaries_and_365d',
         'test_cancelled_tombstones_survive_boundaries_and_reject_late_or_changed_body',
         'test_not_recorded_is_unknown_and_old_cancel_fence_blocks_delayed_write',
         'test_old_intact_journal_compensation_and_redo_use_native_v2_consent',
         'test_missing_original_journal_manifest_rejects_without_reconstruction_or_execution',
         'test_old_transactional_audit_paginates_correlates_scope_and_keeps_actor_identity',
         'test_forced_audit_503_rolls_back_trace_correlates_privately_then_cancel_fences')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ('workspace','candidate','output'): parser.add_argument('--'+key,type=Path,required=True)
    parser.add_argument('--expected-manifest-sha256',required=True)
    parser.add_argument('--case',choices=CASES,action='append')
    args = parser.parse_args(); output=args.output.resolve()
    if output.exists() or not output.is_relative_to((ROOT/'.local').resolve()):
        parser.error('Output must be a NEW private directory under this checkout .local')
    manifest = candidate_inputs(args.candidate,args.expected_manifest_sha256)
    if manifest['schema']!=51: parser.error('Schema51 required')
    output.mkdir(parents=True); pg.protect_directory(output)
    dll=args.candidate.resolve()/'server/RackClick.Server.dll'
    configure(args.workspace.resolve(strict=True),output,dll)
    # Imports capture the configured pinned paths. Pin every local imported
    # fixture rather than attributing historical executions to this run.
    sources = {Path(__file__)}
    for module in list(sys.modules.values()):
        source = getattr(module,'__file__',None)
        if source and Path(source).is_relative_to(ROOT/'development/server/tests'):
            sources.add(Path(source))
    pins={p.relative_to(ROOT).as_posix():sha(p) for p in sorted(sources)}
    for source in sorted(sources):
        target=output/'sources'/source.relative_to(ROOT);target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(source.read_bytes())
    lab=ApiLab('a04-operation-retention');OperationRetention.lab=lab;OperationRetention.schema=51
    OperationRetention.observations=[];OperationRetention.fixtures_ready=0
    selected=args.case or list(CASES)
    record=dict(schemaVersion=1,result='FAIL',startedUtc=datetime.now(timezone.utc).isoformat(),schema=51,
        candidateManifestSha256=args.expected_manifest_sha256.lower(),candidateFiles=len(manifest['files']),
        serverSha256=sha(dll),frontendSha256=sha(args.candidate/'frontend/app.js'),sourcePins=pins,
        platform=platform.platform(),selectedCases=selected,fixture='fresh isolated PG17; real TCP HTTP; synthetic only',
        retentionPolicy='Minimum30d; conservative indefinite retention while the database remains intact; no purge/TTL added',
        boundaryPrecision='PG UTC anchor exactness, with HTTP elapsed; no OS clock changes',
        researchedSources=['https://www.postgresql.org/docs/17/functions-datetime.html',
                           'https://www.postgresql.org/docs/17/functions-aggregate.html'],
        reuseDecision='Reuse A03/ApiLab/MatrixLab/configure and native v2 TopologyApi.inverse; no new dependencies',
        buildExecuted=False,productModified=False,installed=False,mfaProvider=False,
        vmAccessed=False,dAccessed=False,realQaAccessed=False,sourceResultsReused=False,historicalTestsCounted=0)
    started=time.monotonic()
    try:
        with lab,(output/'tests.private.log').open('w',encoding='utf-8') as log:
            record['postgresql']=lab.sql('postgres','SHOW server_version')
            result=unittest.TextTestRunner(stream=log,verbosity=2,resultclass=ApiResult).run(
                unittest.TestSuite(OperationRetention(name) for name in selected))
            record.update(result='PASS' if result.wasSuccessful() else 'FAIL',testsRun=result.testsRun,
                failures=len(result.failures),errors=len(result.errors),skipped=len(result.skipped),cases=result.records,
                observations=OperationRetention.observations,fixturesReady=OperationRetention.fixtures_ready,
                restrictedRuntime=OperationRetention.fixtures_ready==result.testsRun and result.testsRun>0,
                runtimePreparations=len(getattr(lab,'runtime_preparations',{})),
                privateAuditPages=getattr(lab,'audit_pages',[]))
    except Exception as error:
        import traceback
        (output/'failure.private.log').write_text(traceback.format_exc(),encoding='utf-8')
        record['fixtureFailureType']=type(error).__name__
    finally:
        try:
            candidate_inputs(args.candidate,args.expected_manifest_sha256);record['candidateUnchanged']=True
        except Exception:
            record.update(candidateUnchanged=False,result='FAIL')
        record.update(sourcesUnchanged=all(sha(ROOT/key)==value for key,value in pins.items()),
            labStopped=not lab.running,serversStarted=len(lab.servers),
            serversStopped=all(server.process.poll() is not None for server in lab.servers),
            seconds=round(time.monotonic()-started,3),testSourceSha256=sha(Path(__file__)))
        if not record['sourcesUnchanged']: record['result']='FAIL'
        (output/'result.json').write_text(json.dumps(record,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
        # Public receipt is an allowlisted result only. Raw errors, SQL rows,
        # cookies, canary values, connection strings and logs remain private.
        public={key:value for key,value in record.items() if key not in ('cases','privateAuditPages')}
        public['caseResults']=[dict(case=row['test'],outcome=row['status']) for row in record.get('cases',[])]
        (output/'receipt.public.json').write_text(json.dumps(public,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    print(json.dumps({key:record.get(key) for key in ('result','testsRun','failures','errors','skipped','candidateUnchanged','sourcesUnchanged','restrictedRuntime','labStopped','serversStopped','seconds')}))
    return 0 if all((record['result']=='PASS',record['labStopped'],record['serversStopped'],record['candidateUnchanged'],record['sourcesUnchanged'])) else 1


if __name__=='__main__': raise SystemExit(main())
