"""A03 minimal inventory attribution on an externally pinned candidate and fresh PG17.

HTTP assertions and SQL observations are new executions, not historical results.
Internal UUID intent never implies existence or widens the public context21 API.
"""
from __future__ import annotations
import argparse
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import platform
import sys
import time
import unittest
import uuid

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT/'development/server/tests'))
import pg_support as pg
from test_i03_faces_gui import configure
from test_i07_topology_api import candidate_inputs, ApiLab, ApiResult


def sha(path): return hashlib.sha256(Path(path).read_bytes()).hexdigest()
def uid(): return str(uuid.uuid4())


def cases():
    # Import only after configure: legacy fixtures capture DEFAULT_DLL/WORKSPACE.
    from test_shared_device_templates import SharedDeviceTemplatesPostgres
    from test_private_device_templates import PrivateDeviceTemplatesPostgres
    from test_private_template_rename import PrivateTemplateRenamePostgres
    from test_inventory_postgres import InventoryPostgres

    class InventoryAudit(SharedDeviceTemplatesPostgres):
        observations = []

        def durable(self):
            names = self.lab.sql(self.db, "SELECT tablename FROM pg_tables WHERE schemaname='public' ORDER BY tablename").splitlines()
            sql = ' UNION ALL '.join(f"SELECT '{name}',md5(COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text)::text,'')) FROM public.\"{name}\" t" for name in names)
            return dict(row.split('|') for row in self.lab.sql(self.db,sql).splitlines())

        def event(self, key):
            value = json.loads(self.lab.sql(self.db, f"SELECT row_to_json(t) FROM audit_event t WHERE request_id='{key}'"))
            self.assertEqual(value['actor_id'], self.admin_id)
            self.assertIsNotNone(datetime.fromisoformat(value['occurred_at']).tzinfo)
            return value

        def minimal_private(self):
            _, _, room, rack = self.hierarchy()
            device, _, _ = self.device('A03 source marker <svg>', rack=rack['id'])
            return device, self.capture(device, name='A03 private marker')

        def assert_no_public_context(self, event):
            response = self.expect(self.admin.request('GET', '/api/v1/admin/audit/'+event['id']+'/context'), 200)
            self.assertTrue(response.json()['event']['occurredAt'].endswith('Z'), 'Public timestamp must be UTC')
            context = response.json()['context']
            self.assertEqual(context['status'], 'notRecorded')
            self.assertEqual(context['objects'], [])
            self.assertTrue(all(v is None for k, v in context.items() if k not in ('status', 'objects')))

        def assert_cancel_replay(self, key, first, send, table):
            before = self.durable()
            self.assertEqual(send().json(), first)
            self.assertEqual(self.durable(), before, 'Replay must not duplicate audit, receipts or revisions')
            self.assertEqual(self.lab.sql(self.db, f"SELECT count(*) FROM {table} WHERE request_id='{key}'; SELECT count(*) FROM audit_event WHERE request_id='{key}'"), '1\n1')

        def test_private_cancel_known_uuid_intent_and_replay(self):
            source, template = uid(), uid()
            intents = [({'type':'capture','deviceId':source,'sourceRevision':1,'name':'UNSENT-PRIVATE-NAME'}, 'sourceDeviceId', source),
                       ({'type':'deactivate','templateId':template}, 'templateId', template),
                       ({'type':'rename','templateId':template,'name':'UNSENT-PRIVATE-RENAME'}, 'templateId', template)]
            for intent, field, target in intents:
                with self.subTest(type=intent['type']):
                    key = uid(); before = self.snapshot()
                    first = self.cancel_template(key, intent).json()
                    self.assertEqual(first['state'], 'cancelled')
                    self.assertEqual(self.snapshot(), before)
                    self.assert_cancel_replay(key, first, lambda:self.cancel_template(key, intent), 'user_device_template_operation')
                    event = self.event(key)
                    self.assertEqual(event['resource_id'], self.admin_id, 'Keep historical private cancellation resource owner')
                    self.assert_no_public_context(event)
                    self.assertNotIn('UNSENT-PRIVATE', json.dumps(event))
                    self.assertEqual(event['after_json'].get(field), target, 'Known UUID intent is missing from internal audit')

        def test_capture_source_uuid_and_noop_keep_public_contract(self):
            device, receipt = self.minimal_private()
            event = self.event(receipt['requestId'])
            self.assertEqual(event['resource_id'], receipt['result']['templateId'])
            self.assert_no_public_context(event)
            intent = {'type':'rename','templateId':receipt['result']['templateId'],'name':receipt['result']['name']}
            noop = self.change(intent).json()
            self.assertFalse(noop['result']['changed'])
            self.assertEqual(noop['revision'], receipt['revision'])
            self.assertEqual(self.event(noop['requestId'])['resource_id'], receipt['result']['templateId'])
            self.assertNotIn('sourceDeviceId', json.dumps(receipt))
            self.assertNotIn('portGroups', json.dumps(event))
            self.assertEqual(event['after_json'].get('sourceDeviceId'), device['id'], 'Capture source UUID is missing')

        def test_shared_cancel_known_uuid_intent_stays_internal(self):
            private, shared = uid(), uid()
            intents = [({'type':'publish','privateTemplateId':private,'definitionVersion':1,'definitionSha256':'a'*64,'name':'UNSENT-SHARED-NAME'}, 'privateTemplateId', private),
                       ({'type':'deactivate','templateId':shared}, 'templateId', shared)]
            for intent, field, target in intents:
                with self.subTest(type=intent['type']):
                    key = uid(); before = self.snapshot()
                    first = self.sh_cancel(key, intent).json()
                    self.assertEqual(first['state'], 'cancelled')
                    self.assertEqual(self.snapshot(), before)
                    self.assert_cancel_replay(key, first, lambda:self.sh_cancel(key, intent), 'customer_device_template_operation')
                    event = self.event(key)
                    self.assertEqual(event['resource_id'], self.customer_id)
                    self.assert_no_public_context(event)
                    self.assertNotIn(target, json.dumps(first))
                    self.assertNotIn('UNSENT-SHARED', json.dumps(event))
                    self.assertEqual(event['after_json'].get(field), target, 'Known template UUID is missing from cancellation audit')

        def test_generic_cancel_closed_uuid_map_and_replay(self):
            values = [uid() for _ in range(7)]
            fixtures = [
                ('device.update', {'id':values[0],'name':'UNSENT-ARBITRARY','properties':{'secret':'UNSENT-SECRET'}}, {'id':values[0]}),
                ('device.move', {'id':values[0],'rackId':values[1],'roomId':values[2]}, {'id':values[0],'rackId':values[1],'roomId':values[2]}),
                ('ports.update', {'deviceId':values[0],'groupId':values[1],'groupType':'rj45','portIds':values[2:4],'changes':{'label':'UNSENT-SECRET'}}, {'deviceId':values[0],'groupId':values[1],'portIds':values[2:4]}),
                ('connections.reconnect', {'connectionId':values[0],'keepPortId':values[1],'newPortId':values[2]}, {'connectionId':values[0],'keepPortId':values[1],'newPortId':values[2]}),
                ('connections.createBatch', {'pairs':[{'fromPortId':values[0],'toPortId':values[1],'note':'UNSENT-SECRET'}]}, {'pairs':[{'fromPortId':values[0],'toPortId':values[1]}]}),
                ('devices.delete', {'deviceIds':values[:2]}, {'deviceIds':values[:2]}),
                ('device.editPortGroups', {'deviceId':values[0],'removedPortIds':[values[1]],'groups':[{'id':values[2],'retainedPortIds':[values[3]],'name':'UNSENT-SECRET'}]}, {'deviceId':values[0],'removedPortIds':[values[1]],'groups':[{'id':values[2],'retainedPortIds':[values[3]]}]}),
                ('device.createFromPrivateTemplate', {'templateId':values[0],'rackId':values[1],'name':'UNSENT-SECRET'}, {'templateId':values[0],'rackId':values[1]}),
            ]
            for kind, body, intent in fixtures:
                with self.subTest(type=kind):
                    key = uid(); before = self.snapshot()
                    first = self.cancel(kind, body, key).json()
                    self.assertEqual(first['state'], 'cancelled')
                    self.assertEqual(before, self.snapshot())
                    self.assert_cancel_replay(key, first, lambda:self.cancel(kind, body, key), 'operation_cancellation')
                    event = self.event(key)
                    self.assertEqual(event['resource_id'], self.customer_id)
                    self.assert_no_public_context(event)
                    self.assertNotIn('UNSENT-', json.dumps(event))
                    self.assertEqual(event['after_json'].get('intent'), intent, 'Closed UUID projection is missing')

        def test_generic_cancel_limits_and_malformed_uuid_do_not_change_acceptance(self):
            for kind, body in [('device.update',{'id':'not-a-uuid','arbitraryId':uid()}),
                               ('device.update',{'id':17}), ('unknown.command',{'id':uid(),'secret':'UNSENT-SECRET'})]:
                key = uid(); self.cancel(kind, body, key)
                self.assertEqual(self.event(key)['after_json'].get('intent'), {}, 'Unrecognized or ill-typed data is not UUID intent')
            ids = [uid() for _ in range(257)]; key = uid()
            self.cancel('devices.delete', {'deviceIds':ids}, key)
            intent = self.event(key)['after_json'].get('intent', {})
            self.assertEqual(intent.get('idLimit'), 256)
            self.assertTrue(intent.get('limited'))
            self.assertEqual(intent.get('deviceIds'), ids[:256])

        def fail_after_audit(self, table, send, key, status):
            # Operation receipts follow audit for templates; cancellation audit is
            # last, so AFTER INSERT checks its fence is already transaction-visible.
            if table == 'audit_event':
                witness = "EXISTS(SELECT 1 FROM operation_cancellation WHERE request_id=NEW.request_id)"
                timing = 'AFTER'
            else:
                witness = "EXISTS(SELECT 1 FROM audit_event WHERE request_id=NEW.request_id)"
                timing = 'BEFORE'
            self.lab.sql(self.db, "CREATE SEQUENCE a03_after_audit_witness; CREATE FUNCTION a03_after_audit() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN "
                f"IF NOT ({witness}) THEN RAISE EXCEPTION 'missing transaction witness'; END IF; "
                "PERFORM nextval('a03_after_audit_witness'); RAISE EXCEPTION 'A03 after audit rollback' USING ERRCODE='23514'; END $$; "
                f"CREATE TRIGGER a03_after_audit {timing} INSERT ON {table} FOR EACH ROW EXECUTE FUNCTION a03_after_audit(); "
                f"GRANT USAGE ON SEQUENCE a03_after_audit_witness TO {self.db.runtime};")
            before = self.durable()
            try:
                self.expect(send(), status)
                self.assertEqual(self.lab.sql(self.db, 'SELECT is_called FROM a03_after_audit_witness'), 't', 'Failure must occur after real audit/fence insert')
                self.assertEqual(before, self.durable(), 'Failed audit tx must roll back mutation, operation, audit and revisions')
                self.assertEqual(self.lab.sql(self.db, f"SELECT count(*) FROM audit_event WHERE request_id='{key}'"), '0')
            finally:
                self.lab.sql(self.db, f'DROP TRIGGER a03_after_audit ON {table}; DROP FUNCTION a03_after_audit(); DROP SEQUENCE a03_after_audit_witness;')

        def test_failures_after_real_audit_insert_roll_back_all_families(self):
            device, own = self.minimal_private(); private = own['result']['templateId']
            published = self.sh(self.publish_intent(own)).json(); shared = published['result']['templateId']
            actions = [
                ('user_device_template_operation',lambda k:self.change(self.capture_intent(device),key=k,status=409),409),
                ('user_device_template_operation',lambda k:self.change({'type':'rename','templateId':private,'name':'rolled back'},key=k,status=409),409),
                ('user_device_template_operation',lambda k:self.cancel_template(k,{'type':'deactivate','templateId':private},status=409),409),
                ('customer_device_template_operation',lambda k:self.sh(self.publish_intent(own),key=k,status=409),409),
                ('customer_device_template_operation',lambda k:self.sh({'type':'deactivate','templateId':shared},key=k,status=409),409),
                ('customer_device_template_operation',lambda k:self.sh_cancel(k,{'type':'deactivate','templateId':shared},status=409),409),
                ('audit_event',lambda k:self.cancel('device.update',{'id':device['id']},k,status=503),503),
            ]
            for table, send, status in actions:
                with self.subTest(table=table, action=actions.index((table,send,status))):
                    key = uid(); self.fail_after_audit(table, lambda:send(key), key, status)

        def test_authority_and_historical_absent_context_remain_honest(self):
            editor, _, _ = self.add_user('a03-editor',['inventory.read','inventory.edit'],self.customer_id)
            reader, _, _ = self.add_user('a03-reader',['inventory.read'],self.customer_id)
            other = self.customer('A03 other customer')['id']; key = uid()
            intent = {'type':'deactivate','templateId':uid()}
            before = self.durable()
            self.cancel_template(key,intent,client=reader,status=403)
            self.cancel_template(key,intent,customer=other,client=editor,status=404)
            self.cancel('device.update',{'id':uid()},key,customer=other,client=editor,status=404)
            self.sh_cancel(key,{'type':'deactivate','templateId':uid()},client=editor,status=403)
            self.assertEqual(self.durable(), before)
            first = self.cancel_template(key,intent).json(); event = self.event(key)
            self.expect(editor.request('GET','/api/v1/admin/audit/'+event['id']+'/context'),403)
            # Controlled pre-context old record, not a reconstruction or HTTP claim.
            old = uid()
            self.lab.sql(self.db,f"INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json) VALUES('{old}','{self.house_id}','{self.admin_id}','{uid()}','operation.cancel','{self.customer_id}','{{}}','{{}}')")
            self.assert_no_public_context({'id':old})
            before = self.durable(); self.cancel_template(key,intent)
            self.assertEqual(before,self.durable()); self.assert_no_public_context(event)

        def test_v2_cancel_records_validated_causal_uuid_replay_and_rollback(self):
            _,_,_,rack = self.hierarchy(); device,_,_ = self.device('A03 v2 source',rack=rack['id'])
            original = self.command('device.update',{'id':device['id'],'name':'A03 changed'}).json()['operationId']
            revision = self.snapshot()['revision']; consent = uid(); key = uid()
            body = {'type':'operations.compensate','payload':{'operationId':original}}
            path = f'/api/v1/customers/{self.customer_id}/operations/{{key}}/cancel'
            def send(key, status=200, client=None):
                client = client or self.admin
                return self.expect(client.request('POST',path.format(key=key),body,{'If-Match':f'"{revision}"','Idempotency-Key':key,
                    'X-RackClick-Actor':client.actor_id,'X-RackClick-Consent-Id':consent}),status)
            first = send(key).json()
            self.assert_cancel_replay(key,first,lambda:send(key),'operation_cancellation')
            event = self.event(key); self.assert_no_public_context(event)
            self.assertEqual(event['resource_id'], self.customer_id)
            failkey = uid(); self.fail_after_audit('audit_event',lambda:send(failkey,503),failkey,503)
            other,_,_ = self.add_user('a03-other-actor',['inventory.read','inventory.edit'],self.customer_id)
            send(uid(),404,other)
            self.assertEqual(event['after_json'].get('intent'),{'operationId':original}, 'Validated v2 causal UUID is missing')

    selected = [InventoryAudit(name) for name in unittest.defaultTestLoader.getTestCaseNames(InventoryAudit)
                if name.startswith(('test_private_cancel_', 'test_capture_source_', 'test_shared_cancel_', 'test_generic_cancel_',
                                    'test_failures_after_', 'test_authority_', 'test_v2_cancel_'))]
    class PrivateTemplateAuditRegression(PrivateDeviceTemplatesPostgres):
        # The legacy whole-DB hash concatenates UNION ALL results without an
        # outer ORDER BY. Compare the same complete per-table aggregates by key.
        # Keep every historical test method and the historical fixture unchanged.
        durable = InventoryAudit.durable

    historical = [PrivateTemplateAuditRegression('test_06_concurrency_atomic_rollback_and_audit'),
        PrivateTemplateRenamePostgres('test_03_lost_reply_replay_cancel_digest_concurrency_rollback_and_audit'),
        SharedDeviceTemplatesPostgres('test_04_atomic_publication_retirement_fence_and_inventory_rollback'),
        InventoryPostgres('test_concurrent_execute_cancel_only_one_terminal_state')]
    return selected, historical


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ('workspace','candidate','output'): parser.add_argument('--'+key,type=Path,required=True)
    parser.add_argument('--expected-manifest-sha256',required=True)
    parser.add_argument('--include-regression',action='store_true')
    parser.add_argument('--case',action='append',help='Run only these method names from the selected focuses')
    args = parser.parse_args(); output=args.output.resolve()
    if output.exists() or not output.is_relative_to((ROOT/'.local').resolve()):
        parser.error('Output must be a NEW private directory under this checkout .local')
    manifest=candidate_inputs(args.candidate,args.expected_manifest_sha256)
    if manifest['schema']!=51: parser.error('Schema51 required')
    output.mkdir(parents=True);pg.protect_directory(output)
    dll=args.candidate.resolve()/'server/RackClick.Server.dll'
    configure(args.workspace.resolve(strict=True),output,dll)
    selected,historical=cases()
    if args.include_regression: selected+=historical
    if args.case:
        available={test._testMethodName for test in selected}
        if not set(args.case).issubset(available): parser.error('Unknown case in selected focuses')
        selected=[test for test in selected if test._testMethodName in args.case]
    historical_ids={test.id() for test in historical}
    sources={Path(__file__),ROOT/'development/server/tests/pg_support.py',ROOT/'development/server/tests/test_i03_faces_gui.py',
             ROOT/'development/server/tests/test_i03_group_role_matrix.py',ROOT/'development/server/tests/test_i07_topology_api.py'}
    for test in selected:
        for cls in type(test).__mro__:
            module=sys.modules.get(cls.__module__)
            if module and getattr(module,'__file__',None) and Path(module.__file__).is_relative_to(ROOT/'development/server/tests'):
                sources.add(Path(module.__file__))
    sources.update(ROOT/'development/server/src/RackClick.Server'/name for name in (
        'PrivateDeviceTemplates.cs','SharedDeviceTemplates.cs','OperationCancellation.cs','InventoryCompensationCancellationV2.cs'))
    helper=ROOT/'development/server/src/RackClick.Server/CancellationAuditIntent.cs'
    if helper.exists(): sources.add(helper)
    pins={p.relative_to(ROOT).as_posix():sha(p) for p in sorted(sources)}
    for p in sorted(sources):
        target=output/'sources'/p.relative_to(ROOT);target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(p.read_bytes())
    record=dict(schemaVersion=1,result='FAIL',startedUtc=datetime.now(timezone.utc).isoformat(),schema=51,
        candidateManifestSha256=args.expected_manifest_sha256.lower(),serverSha256=sha(dll),frontendSha256=sha(args.candidate/'frontend/app.js'),
        candidateFiles=len(manifest['files']),sourcePins=pins,platform=platform.platform(),fixture='fresh PG17; real TCP HTTP; synthetic only',
        buildExecuted=False,installed=False,mfaProvider=False,dAccessed=False,vmAccessed=False,sourceResultsReused=False,
        historicalFocusesExecuted=sum(test.id() in historical_ids for test in selected))
    started=time.monotonic();lab=ApiLab('a03-inventory')
    for test in selected: type(test).lab=lab
    try:
        with lab,(output/'tests.private.log').open('w',encoding='utf-8') as log:
            record['postgresql']=lab.sql('postgres','SHOW server_version')
            result=unittest.TextTestRunner(stream=log,verbosity=2,resultclass=ApiResult).run(unittest.TestSuite(selected))
            record.update(result='PASS' if result.wasSuccessful() else 'FAIL',testsRun=result.testsRun,failures=len(result.failures),
                errors=len(result.errors),skipped=len(result.skipped),cases=result.records,runtimePreparations=len(getattr(lab,'runtime_preparations',{})))
    except Exception as error:
        import traceback
        (output/'failure.private.log').write_text(traceback.format_exc(),encoding='utf-8');record['fixtureFailureType']=type(error).__name__
    finally:
        candidate_inputs(args.candidate,args.expected_manifest_sha256)
        record.update(candidateUnchanged=True,sourcesUnchanged=all(sha(ROOT/key)==value for key,value in pins.items()),
            labStopped=not lab.running,serversStopped=all(s.process.poll() is not None for s in lab.servers),seconds=round(time.monotonic()-started,3))
        (output/'result.json').write_text(json.dumps(record,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    print(json.dumps({k:v for k,v in record.items() if k not in ('sourcePins','cases')},ensure_ascii=False))
    return 0 if all((record['result']=='PASS',record['labStopped'],record['serversStopped'],record['sourcesUnchanged'])) else 1


if __name__=='__main__': raise SystemExit(main())
