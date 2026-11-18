"""PG17 journal component, composed with the existing isolated rows fixture.

Inject .lab/.bootstrap_dll with the coordinator runner. No HTTP/startup/install.
Synthetic SQL effects test capture/storage, not the semantic command profiles or
inverse eligibility. Raw logs, credentials and bootstrap output stay private.
"""
from __future__ import annotations
import json
from pathlib import Path
import unittest
import uuid

from pg_support import literal
import test_group_evidence_rows_component as row_fixtures


SERVER=Path(__file__).resolve().parents[1]
GUC='rackclick.compensation_journal_context'


def uid():
    return str(uuid.uuid4())


class CompensationRowJournalComponent(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        if not hasattr(cls,'lab') or not hasattr(cls,'bootstrap_dll'):
            raise RuntimeError('Runner must inject .lab and explicit frozen48 .bootstrap_dll')
        cls.fixture_cls=row_fixtures.GroupEvidenceRowsComponent
        cls.fixture_cls.lab=cls.lab; cls.fixture_cls.bootstrap_dll=cls.bootstrap_dll
        cls.fixture_cls.setUpClass(); cls.db=cls.fixture_cls.db
        cls.lab.sql(cls.db,(SERVER/'database/components/compensation-row-journal-v2.sql').read_text(encoding='utf-8'))

    def setUp(self):
        self.f=self.fixture_cls(); self.f.setUp()

    def context(self,command='ports.update',direction='original',changes=None,remove=None,local=True):
        value={'systemhausId':self.f.house,'customerId':self.f.customer,'actorId':self.f.actor,
               'requestId':self.f.request,'operationId':self.f.operation,'command':command,'direction':direction}
        value.update(changes or {})
        if remove: value.pop(remove,None)
        encoded=literal(json.dumps(value))+'::jsonb'
        if 'transactionId' not in value:
            encoded+="||jsonb_build_object('transactionId',pg_current_xact_id()::text)"
        return f"SELECT 'configured' WHERE set_config({literal(GUC)},({encoded})::text,{'true' if local else 'false'}) IS NOT NULL;"

    def update_port(self,label='Changed'):
        return f'UPDATE inventory_port SET label={literal(label)} WHERE id={literal(self.f.port)};'

    def header(self,command='ports.update',direction='original',resource=None):
        h,c,a,rq,op,res=map(literal,(self.f.house,self.f.customer,self.f.actor,self.f.request,self.f.operation,resource or self.f.device))
        return f"""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
            VALUES({op},{h},{a},{rq},{literal('inventory.'+command)},{res},
              jsonb_build_object('customerId',{c}::uuid,'revision',1,'data','{{}}'::jsonb),
              jsonb_build_object('customerId',{c}::uuid,'revision',2,'data','{{}}'::jsonb));
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
            VALUES({h},{a},{rq},repeat('A',64),jsonb_build_object('customerId',{c}::uuid,'revision',2,
              'requestId',{rq}::uuid,'operationId',{op}::uuid,'result',jsonb_build_object('resourceId',{res}::uuid)));
          INSERT INTO inventory_compensation_journal_document
            (operation_id,systemhaus_id,customer_id,actor_id,request_id,command,direction,context_json,row_schema_profile,
             resource_id,before_revision,after_revision,source_result_sha256,original_operation_id,causal_operation_id)
            SELECT {op},{h},{c},{a},{rq},{literal(command)},{literal(direction)},current_setting({literal(GUC)})::jsonb,
              'inventory48',{res},1,2,encode(sha256(convert_to(result_json::text,'UTF8')),'hex'),{op},{op}
            FROM operation WHERE systemhaus_id={h} AND actor_id={a} AND request_id={rq};
        """

    def tagged(self,sql):
        output=self.lab.sql(self.db,sql)
        return [json.loads(x[len('journal:'):]) for x in output.splitlines() if x.startswith('journal:')]

    def valid_query(self):
        return f"SELECT 'journal:'||(jsonb_build_object('valid',rc_comp_journal_storage_valid({literal(self.f.operation)}),"+\
            f"'events',(SELECT count(*) FROM inventory_compensation_journal_event WHERE operation_id={literal(self.f.operation)})))::text;"

    def reduced_query(self):
        return f"SELECT 'journal:'||(coalesce(jsonb_agg(to_jsonb(r) ORDER BY table_name,row_id,row_ordinal),'[]'::jsonb))::text FROM rc_comp_journal_reduced({literal(self.f.operation)}) r;"

    def outcome(self,action,prefix='',suffix=''):
        action=action.replace("SELECT 'configured' WHERE ","PERFORM 1 WHERE ")
        sql='BEGIN;'+prefix+"CREATE TEMP TABLE journal_outcome(value text) ON COMMIT DROP;"+f"""
          DO $$ BEGIN BEGIN {action} SET CONSTRAINTS ALL IMMEDIATE; INSERT INTO journal_outcome VALUES('accepted');
            EXCEPTION WHEN check_violation THEN INSERT INTO journal_outcome VALUES('23514'); END; END $$;
          SELECT 'journal:'||(to_jsonb(value))::text FROM journal_outcome; {suffix} ROLLBACK;"""
        return self.tagged(sql)[0]

    def test_01_without_context_v1_writes_generate_no_journal(self):
        result=self.tagged('BEGIN;'+self.update_port()+
            f"SELECT 'journal:'||(to_jsonb(count(*)))::text FROM inventory_compensation_journal_event WHERE operation_id={literal(self.f.operation)}; ROLLBACK;")
        self.assertEqual(result,[0])

    def test_02_all_nine_relations_capture_complete_rows(self):
        site,building,room=uid(),uid(),uid(); h,c=map(literal,(self.f.house,self.f.customer))
        sql=f"""INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES('{site}',{h},{c},'Site');
          INSERT INTO inventory_building(id,systemhaus_id,customer_id,site_id,name) VALUES('{building}',{h},{c},'{site}','Building');
          INSERT INTO inventory_room(id,systemhaus_id,customer_id,building_id,name) VALUES('{room}',{h},{c},'{building}','Room');
          UPDATE inventory_rack SET room_id='{room}' WHERE id={literal(self.f.rack)};
          UPDATE inventory_device SET name='Device update' WHERE id={literal(self.f.device)};
          UPDATE inventory_port_group SET name='Group update' WHERE id={literal(self.f.group)};
          UPDATE inventory_port SET label='Port update' WHERE id={literal(self.f.port)};
          UPDATE inventory_connection SET note='Cable update' WHERE id={literal(self.f.connection)};
          UPDATE inventory_connection_endpoint SET port_id=port_id WHERE connection_id={literal(self.f.connection)} AND ordinal=0;"""
        query=f"SELECT 'journal:'||(jsonb_build_object('tables',count(DISTINCT table_name),'events',count(*),'complete',bool_and(jsonb_typeof(coalesce(new_json,old_json))='object')))::text FROM inventory_compensation_journal_event WHERE operation_id={literal(self.f.operation)};"
        out=self.tagged('BEGIN;'+self.context('device.update')+sql+self.header('device.update')+query+self.valid_query()+'ROLLBACK;')
        self.assertEqual(out[0],{'tables':9,'events':9,'complete':True}); self.assertTrue(out[1]['valid'])

    def test_03_insert_update_delete_reduce_absence_with_event_sequence(self):
        site=uid(); h,c=map(literal,(self.f.house,self.f.customer))
        sql=f"""INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES('{site}',{h},{c},'A');
          UPDATE inventory_site SET name='B' WHERE id='{site}'; DELETE FROM inventory_site WHERE id='{site}';"""
        out=self.tagged('BEGIN;'+self.context('site.update')+sql+self.header('site.update',resource=site)+self.valid_query()+self.reduced_query()+'ROLLBACK;')
        self.assertEqual(out[0],{'valid':True,'events':3}); self.assertEqual(len(out[1]),1)
        row=out[1][0]; self.assertEqual((row['first_exists'],row['last_exists'],row['first_old'],row['last_new'],row['event_count'],row['is_noop']),
                                      (False,False,None,None,3,True)); self.assertLess(row['first_event_id'],row['last_event_id'])

    def test_04_update_chain_preserves_first_old_last_new_and_sql_null_columns(self):
        sql=self.update_port('A')+f"UPDATE inventory_port SET watts=5 WHERE id={literal(self.f.port)};"+self.update_port('A')
        out=self.tagged('BEGIN;'+self.context()+sql+self.header()+self.valid_query()+self.reduced_query()+'ROLLBACK;')
        self.assertEqual(out[0],{'valid':True,'events':3}); self.assertEqual(len(out[1]),1)
        row=out[1][0]; self.assertTrue(row['first_exists']); self.assertTrue(row['last_exists']); self.assertFalse(row['is_noop'])
        self.assertIsNone(row['first_old']['watts']); self.assertEqual(row['last_new']['watts'],5)
        self.assertEqual(row['first_old']['label'],''); self.assertEqual(row['last_new']['label'],'A')

    def test_05_noop_update_is_retained_with_precondition(self):
        out=self.tagged('BEGIN;'+self.context()+self.update_port('')+self.header()+self.reduced_query()+'ROLLBACK;')[0]
        self.assertEqual(len(out),1); self.assertEqual(out[0]['event_count'],1); self.assertTrue(out[0]['is_noop'])
        self.assertTrue(out[0]['first_exists']); self.assertTrue(out[0]['last_exists'])

    def test_06_cascade_captures_cable_and_exactly_two_endpoints(self):
        sql=f'DELETE FROM inventory_connection WHERE id={literal(self.f.connection)};'
        query=f"SELECT 'journal:'||(jsonb_build_object('cables',count(*) FILTER(WHERE table_name='inventory_connection'),'endpoints',count(*) FILTER(WHERE table_name='inventory_connection_endpoint'),'deletes',bool_and(event_kind='D' AND new_json IS NULL AND old_json IS NOT NULL)))::text FROM inventory_compensation_journal_event WHERE operation_id={literal(self.f.operation)};"
        out=self.tagged('BEGIN;'+self.context('connections.disconnect')+sql+self.header('connections.disconnect',resource=self.f.connection)+query+self.valid_query()+'SET CONSTRAINTS ALL IMMEDIATE; ROLLBACK;')
        self.assertEqual(out[0],{'cables':1,'endpoints':2,'deletes':True}); self.assertEqual(out[1],{'valid':True,'events':3})

    def test_07_generated_fields_and_connection_utc_are_captured(self):
        sql=f"UPDATE inventory_port SET type='rj45_poe' WHERE id={literal(self.f.port)}; UPDATE inventory_connection SET note='UTC' WHERE id={literal(self.f.connection)};"
        query=f"SELECT 'journal:'||(jsonb_build_object('family',(SELECT new_json->>'connector_family' FROM inventory_compensation_journal_event WHERE operation_id={literal(self.f.operation)} AND table_name='inventory_port'),'created',(SELECT new_json->>'created_at' FROM inventory_compensation_journal_event WHERE operation_id={literal(self.f.operation)} AND table_name='inventory_connection')))::text;"
        out=self.tagged("BEGIN; SET LOCAL timezone='Pacific/Honolulu';"+self.context()+sql+self.header()+query+'ROLLBACK;')[0]
        self.assertEqual(out,{'family':'rj45','created':'2026-11-18T00:00:00.000000+00:00'})

    def test_08_context_is_strict_and_transaction_bound(self):
        variants=[({'unexpected':'x'},None),({'actorId':None},None),({'actorId':'invalid'},None),
                  ({'operationId':str(uuid.UUID(int=0))},None),({'command':'security.manage'},None),
                  ({'direction':'arbitrary'},None),({'transactionId':'1'},None),({},'customerId')]
        for changes,remove in variants:
            with self.subTest(changes=changes,remove=remove):
                self.assertEqual(self.outcome(self.context(changes=changes,remove=remove)+self.update_port()),'23514')

    def test_09_scope_mismatch_rejects_effect_and_log(self):
        customer,site=uid(),uid()
        prefix=f"INSERT INTO customer(id,systemhaus_id,name) VALUES('{customer}',{literal(self.f.house)},'Other'); INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES('{site}',{literal(self.f.house)},'{customer}','Other site');"+self.context('site.update')
        self.assertEqual(self.outcome(f"UPDATE inventory_site SET name='Wrong scope' WHERE id='{site}';",prefix),'23514')

    def test_10_set_local_context_does_not_leak_to_next_transaction(self):
        out=self.tagged('BEGIN;'+self.context()+self.update_port('Captured')+self.header()+'COMMIT; BEGIN;'+self.update_port('No context')+self.valid_query()+'ROLLBACK;')
        self.assertEqual(out,[{'valid':True,'events':1}])

    def test_11_session_context_reuse_in_next_transaction_is_rejected(self):
        setup='BEGIN;'+self.context(local=False)+self.update_port()+self.header()+'COMMIT;'
        # A single psql session spans both TX; SESSION is deliberately misused.
        action=self.update_port('Leaked context')
        sql=setup+f"""BEGIN; CREATE TEMP TABLE journal_outcome(value text) ON COMMIT DROP;
          DO $$ BEGIN BEGIN {action} INSERT INTO journal_outcome VALUES('accepted');
            EXCEPTION WHEN check_violation THEN INSERT INTO journal_outcome VALUES('23514'); END; END $$;
          SELECT 'journal:'||(to_jsonb(value))::text FROM journal_outcome; ROLLBACK; RESET {GUC};"""
        self.assertEqual(self.tagged(sql),['23514'])

    def test_12_savepoint_reverts_events_queue_and_context_then_recreates(self):
        other_operation=uid()
        sql='BEGIN;'+self.context()+"SAVEPOINT discarded;"+self.context(changes={'operationId':other_operation,'requestId':uid()})+self.update_port('Discarded')+"ROLLBACK TO SAVEPOINT discarded;"+self.update_port('Kept')+self.header()
        query=f"SELECT 'journal:'||(jsonb_build_object('own',(SELECT count(*) FROM inventory_compensation_journal_event WHERE operation_id={literal(self.f.operation)}),'discarded',(SELECT count(*) FROM inventory_compensation_journal_event WHERE operation_id='{other_operation}'),'queue',(SELECT count(*) FROM inventory_compensation_journal_validation WHERE operation_id={literal(self.f.operation)})))::text;"
        out=self.tagged(sql+query+self.valid_query()+'SET CONSTRAINTS ALL IMMEDIATE; ROLLBACK;')
        self.assertEqual(out[0],{'own':1,'discarded':0,'queue':1}); self.assertTrue(out[1]['valid'])

    def test_13_outer_rollback_preserves_inventory_and_discards_journal(self):
        self.lab.sql(self.db,'BEGIN;'+self.context()+self.update_port()+self.header()+'ROLLBACK;')
        query=f"SELECT 'journal:'||(jsonb_build_object('events',(SELECT count(*) FROM inventory_compensation_journal_event WHERE operation_id={literal(self.f.operation)}),'headers',(SELECT count(*) FROM inventory_compensation_journal_document WHERE operation_id={literal(self.f.operation)}),'label',(SELECT label FROM inventory_port WHERE id={literal(self.f.port)})))::text;"
        self.assertEqual(self.tagged(query),[{'events':0,'headers':0,'label':''}])

    def test_14_discontinuous_events_are_rejected_before_reduction(self):
        tamper=f"UPDATE inventory_compensation_journal_event SET old_json=jsonb_set(old_json,'{{label}}','\"wrong\"') WHERE event_id=(SELECT max(event_id) FROM inventory_compensation_journal_event WHERE operation_id={literal(self.f.operation)});"
        out=self.tagged('BEGIN;'+self.context()+self.update_port('A')+self.update_port('B')+self.header()+tamper+self.valid_query()+'ROLLBACK;')[0]
        self.assertFalse(out['valid'])

    def test_15_metadata_receipt_and_context_must_be_coherent(self):
        op=literal(self.f.operation)
        changes=[f"UPDATE audit_event SET action='inventory.device.update' WHERE id={op};",
                 f"UPDATE audit_event SET resource_id='{uid()}' WHERE id={op};",
                 f"UPDATE inventory_compensation_journal_document SET source_result_sha256=repeat('f',64) WHERE operation_id={op};",
                 f"UPDATE inventory_compensation_journal_event SET context_json=context_json||'{{\"unexpected\":1}}' WHERE operation_id={op};",
                 f"UPDATE inventory_compensation_journal_event SET actor_id='{self.f.other_actor}' WHERE operation_id={op};"]
        for mutation in changes:
            with self.subTest(mutation=mutation):
                out=self.tagged('BEGIN;'+self.context()+self.update_port()+self.header()+mutation+self.valid_query()+'ROLLBACK;')[0]
                self.assertFalse(out['valid'])

    def test_16_typed_keys_with_same_uuid_remain_distinct(self):
        shared=uid(); h,c=map(literal,(self.f.house,self.f.customer))
        sql=f"INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES('{shared}',{h},{c},'Site'); INSERT INTO inventory_building(id,systemhaus_id,customer_id,site_id,name) VALUES('{shared}',{h},{c},'{shared}','Building');"
        out=self.tagged('BEGIN;'+self.context('building.create')+sql+self.header('building.create',resource=shared)+self.reduced_query()+'ROLLBACK;')[0]
        self.assertEqual(len(out),2); self.assertEqual({x['table_name'] for x in out},{'inventory_site','inventory_building'})

    def test_17_header_publication_rejects_late_events_before_or_after_forcing(self):
        for forced in (False,True):
            prefix=self.context()+self.update_port('First')+self.header()+('SET CONSTRAINTS ALL IMMEDIATE;' if forced else '')
            with self.subTest(forced=forced): self.assertEqual(self.outcome(self.update_port('Late'),prefix),'23514')

    def test_18_empty_journal_has_explicit_root_and_no_reduced_effect(self):
        out=self.tagged('BEGIN;'+self.context('device.reorder')+self.header('device.reorder',resource=self.f.rack)+self.valid_query()+self.reduced_query()+'SET CONSTRAINTS ALL IMMEDIATE; ROLLBACK;')
        self.assertEqual(out,[{'valid':True,'events':0},[]])

    def test_19_identity_or_scope_changes_in_update_are_rejected(self):
        site=uid(); h,c=map(literal,(self.f.house,self.f.customer))
        prefix=f"INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES('{site}',{h},{c},'Site');"+self.context('site.update')
        self.assertEqual(self.outcome(f"UPDATE inventory_site SET id='{uid()}' WHERE id='{site}';",prefix),'23514')

    def test_20_header_queue_is_one_per_top_transaction(self):
        query=f"SELECT 'journal:'||(to_jsonb(count(*)))::text FROM inventory_compensation_journal_validation WHERE operation_id={literal(self.f.operation)} AND validation_xid=pg_current_xact_id();"
        out=self.tagged('BEGIN;'+self.context()+self.update_port('A')+self.update_port('B')+self.header()+query+'ROLLBACK;')
        self.assertEqual(out,[1])

    def test_21_direct_event_insert_after_forced_validation_is_rejected(self):
        prefix=self.context()+self.update_port('First')+self.header()+'SET CONSTRAINTS ALL IMMEDIATE;'
        action=f"""INSERT INTO inventory_compensation_journal_event
          (operation_id,systemhaus_id,customer_id,actor_id,request_id,command,direction,capture_xid,
           context_json,table_name,row_id,row_ordinal,event_kind,old_json,new_json)
          SELECT operation_id,systemhaus_id,customer_id,actor_id,request_id,command,direction,capture_xid,
            context_json,table_name,row_id,row_ordinal,event_kind,old_json,new_json
          FROM inventory_compensation_journal_event WHERE operation_id={literal(self.f.operation)} ORDER BY event_id LIMIT 1;"""
        self.assertEqual(self.outcome(action,prefix),'23514')


if __name__=='__main__':
    raise SystemExit('Inject .lab and explicit frozen48 .bootstrap_dll with the coordinator runner')
