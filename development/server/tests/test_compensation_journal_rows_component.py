"""Native frame tests using composition, a coordinator Lab and frozen48 DLL.

Only transport/source integrity is asserted. Anchor choice, current state,
authority, command semantics, root hashes and eligibility belong to later code.
The bounded SQL transport fixture never aggregates row JSON or a whole section.
"""
from __future__ import annotations
import json
from pathlib import Path
import unittest
import uuid

from pg_support import literal
import test_compensation_row_journal_component as journal_fixtures


SERVER=Path(__file__).resolve().parents[1]
TABLES=('inventory_site','inventory_building','inventory_room','inventory_rack','inventory_device',
        'inventory_port_group','inventory_port','inventory_connection','inventory_connection_endpoint')
PHASES=('before','after','beforeAnchor','afterAnchor')


def uid():
    return str(uuid.uuid4())


class CompensationJournalRowsComponent(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        if not hasattr(cls,'lab') or not hasattr(cls,'bootstrap_dll'):
            raise RuntimeError('Inject .lab and explicit frozen48 .bootstrap_dll')
        cls.journal_cls=journal_fixtures.CompensationRowJournalComponent
        cls.journal_cls.lab=cls.lab; cls.journal_cls.bootstrap_dll=cls.bootstrap_dll
        cls.journal_cls.setUpClass(); cls.db=cls.journal_cls.db
        cls.lab.sql(cls.db,(SERVER/'database/components/compensation-journal-rows-v2.sql').read_text(encoding='utf-8'))

    def setUp(self):
        self.j=self.journal_cls(); self.j.setUp(); self.f=self.j.f

    def tagged(self,sql):
        out=self.lab.sql(self.db,sql)
        return [json.loads(x[6:]) for x in out.splitlines() if x.startswith('frame:')]

    def prefix(self,action=None,command='ports.update',resource=None):
        return 'BEGIN;'+self.j.context(command)+(self.j.update_port('Changed') if action is None else action)+self.j.header(command,resource=resource)

    def capture(self):
        return f'SELECT rc_comp_journal_capture_rows({literal(self.f.operation)});'

    def append(self,phase,table,index,data_sql):
        return f'SELECT rc_comp_journal_rows_append({literal(self.f.operation)},{literal(phase)},{literal(table)},{index},{data_sql});'

    def transports(self):
        phases=','.join(f'({i},{literal(p)})' for i,p in enumerate(PHASES))
        tables=','.join(f'({i},{literal(t)})' for i,t in enumerate(TABLES))
        return f"""DO $$
        DECLARE j public.inventory_compensation_journal_document%ROWTYPE; s record; ch record;
          buffer bytea; position integer; amount integer; total_bytes bigint; next_part integer; count_rows bigint; context jsonb;
        BEGIN SELECT * INTO j FROM public.inventory_compensation_journal_document WHERE operation_id={literal(self.f.operation)};
          FOR s IN SELECT p.phase,t.table_name FROM (VALUES {phases}) p(i,phase) CROSS JOIN (VALUES {tables}) t(i,table_name) ORDER BY p.i,t.i LOOP
            buffer:=''::bytea; total_bytes:=0; next_part:=0;
            FOR ch IN
              SELECT 0 AS sort_group,0::bigint AS row_pos,0 AS piece,convert_to('[','UTF8') AS data
              UNION ALL SELECT 1,r.row_index,-1,convert_to(',','UTF8') FROM inventory_compensation_journal_rows_row r
                WHERE r.evidence_id=j.operation_id AND r.phase=s.phase AND r.table_name=s.table_name AND r.row_index>0
              UNION ALL SELECT 1,p.row_index,p.part_index,p.data FROM inventory_compensation_journal_rows_part p
                WHERE p.evidence_id=j.operation_id AND p.phase=s.phase AND p.table_name=s.table_name
              UNION ALL SELECT 2,0::bigint,0,convert_to(']','UTF8') ORDER BY sort_group,row_pos,piece LOOP
              total_bytes:=total_bytes+octet_length(ch.data); position:=1;
              WHILE position<=octet_length(ch.data) LOOP
                amount:=least(65536-octet_length(buffer),octet_length(ch.data)-position+1);
                buffer:=buffer||substring(ch.data,position,amount); position:=position+amount;
                IF octet_length(buffer)=65536 THEN
                  INSERT INTO inventory_compensation_evidence_part VALUES(j.operation_id,s.phase||'.'||s.table_name,next_part,buffer,encode(sha256(buffer),'hex'));
                  next_part:=next_part+1; buffer:=''::bytea;
                END IF;
              END LOOP;
            END LOOP;
            IF octet_length(buffer)>0 THEN
              INSERT INTO inventory_compensation_evidence_part VALUES(j.operation_id,s.phase||'.'||s.table_name,next_part,buffer,encode(sha256(buffer),'hex')); next_part:=next_part+1;
            END IF;
            SELECT count(*) INTO count_rows FROM inventory_compensation_journal_rows_row WHERE evidence_id=j.operation_id AND phase=s.phase AND table_name=s.table_name;
            context:=jsonb_build_object('evidenceId',j.operation_id,'systemhausId',j.systemhaus_id,'customerId',j.customer_id,'actorId',j.actor_id,
              'sourceOperationId',j.operation_id,'sourceRequestId',j.request_id,'resourceId',j.resource_id,'sourceCommand',j.command,
              'rowSchemaProfile','inventory48-journal-v2','beforeRevision',j.before_revision,'afterRevision',j.after_revision,
              'sourceResultSha256',j.source_result_sha256,'section',s.phase||'.'||s.table_name,'rowCount',count_rows);
            INSERT INTO inventory_compensation_evidence_manifest VALUES(j.operation_id,s.phase||'.'||s.table_name,j.systemhaus_id,j.customer_id,j.actor_id,
              j.operation_id,j.request_id,context,total_bytes,next_part,repeat('0',64));
          END LOOP;
        END $$;"""

    def document(self):
        return f"""INSERT INTO inventory_compensation_journal_rows_document
          (evidence_id,source_operation_id,systemhaus_id,customer_id,actor_id,source_request_id,resource_id,source_command,
           before_revision,after_revision,source_result_sha256,row_schema_profile,root_sha256)
          SELECT operation_id,operation_id,systemhaus_id,customer_id,actor_id,request_id,resource_id,command,
            before_revision,after_revision,source_result_sha256,'inventory48-journal-v2',repeat('0',64)
          FROM inventory_compensation_journal_document WHERE operation_id={literal(self.f.operation)};"""

    def complete(self):
        return self.capture()+self.transports()+self.document()

    def valid(self,storage=True):
        fn='rc_comp_journal_rows_storage_valid' if storage else 'rc_comp_journal_rows_source_valid'
        return f"SELECT 'frame:'||(to_jsonb({fn}({literal(self.f.operation)})))::text;"

    def summary(self):
        op=literal(self.f.operation)
        return f"SELECT 'frame:'||(jsonb_build_object('rows',(SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id={op}),'sections',(SELECT count(*) FROM inventory_compensation_evidence_manifest WHERE evidence_id={op}),'queue',(SELECT count(*) FROM inventory_compensation_journal_rows_validation WHERE evidence_id={op} AND validation_xid=pg_current_xact_id())))::text;"

    def outcome(self,action,prefix='',force=True,exception='check_violation'):
        action=action.replace('SELECT rc_comp_journal_rows_append(','PERFORM rc_comp_journal_rows_append(').replace('SELECT rc_comp_journal_capture_rows(','PERFORM rc_comp_journal_capture_rows(')
        sql='BEGIN;'+prefix+"CREATE TEMP TABLE frame_outcome(value text) ON COMMIT DROP;"+f"""
          DO $$ BEGIN BEGIN {action} {'SET CONSTRAINTS ALL IMMEDIATE;' if force else ''}
            INSERT INTO frame_outcome VALUES('accepted'); EXCEPTION WHEN {exception} THEN INSERT INTO frame_outcome VALUES('rejected'); END; END $$;
          SELECT 'frame:'||(to_jsonb(value))::text FROM frame_outcome; ROLLBACK;"""
        return self.tagged(sql)[0]

    def test_01_complete_update_publishes_36_sections_and_two_payload_rows(self):
        out=self.tagged(self.prefix()+self.complete()+self.summary()+self.valid()+'SET CONSTRAINTS ALL IMMEDIATE; ROLLBACK;')
        self.assertEqual(out,[{'rows':2,'sections':36,'queue':1},True])

    def test_02_empty_journal_has_all_36_empty_arrays(self):
        query=f"SELECT 'frame:'||(to_jsonb(count(*)))::text FROM inventory_compensation_evidence_manifest WHERE evidence_id={literal(self.f.operation)} AND byte_length=2;"
        out=self.tagged(self.prefix('',command='device.reorder',resource=self.f.rack)+self.complete()+query+self.valid()+'SET CONSTRAINTS ALL IMMEDIATE; ROLLBACK;')
        self.assertEqual(out,[36,True])

    def test_03_noop_rows_are_preserved_when_the_row_exists(self):
        out=self.tagged(self.prefix(self.j.update_port(''))+self.complete()+self.summary()+self.valid()+'ROLLBACK;')
        self.assertEqual(out,[{'rows':2,'sections':36,'queue':1},True])

    def test_04_insert_delete_cancellation_has_no_payload_rows(self):
        site=uid(); action=f"INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES('{site}',{literal(self.f.house)},{literal(self.f.customer)},'Temporary'); DELETE FROM inventory_site WHERE id='{site}';"
        out=self.tagged(self.prefix(action,'site.create',site)+self.complete()+self.summary()+self.valid()+'ROLLBACK;')
        self.assertEqual(out,[{'rows':0,'sections':36,'queue':1},True])

    def test_05_source_checker_is_usable_before_publication(self):
        out=self.tagged(self.prefix()+self.capture()+self.valid(False)+'ROLLBACK;')
        self.assertEqual(out,[True])

    def test_06_generated_alias_and_zero_are_distinct_from_null(self):
        action=f"UPDATE inventory_port SET type='rj45_poe',watts=0 WHERE id={literal(self.f.port)};"
        query=f"SELECT 'frame:'||(jsonb_build_object('beforeNull',(SELECT row_data->'watts'='null'::jsonb FROM inventory_compensation_journal_rows_row WHERE evidence_id={literal(self.f.operation)} AND phase='before'),'afterZero',(SELECT row_data->'watts'='0'::jsonb FROM inventory_compensation_journal_rows_row WHERE evidence_id={literal(self.f.operation)} AND phase='after'),'family',(SELECT row_data->>'connector_family' FROM inventory_compensation_journal_rows_row WHERE evidence_id={literal(self.f.operation)} AND phase='after')))::text;"
        out=self.tagged(self.prefix(action)+self.complete()+query+self.valid()+'ROLLBACK;')
        self.assertEqual(out,[{'beforeNull':True,'afterZero':True,'family':'rj45'},True])

    def test_07_anchor_rows_are_typed_caller_choices_without_payload_authority(self):
        data=f'(SELECT to_jsonb(d) FROM inventory_device d WHERE id={literal(self.f.device)})'
        sql=self.capture()+self.append('beforeAnchor','inventory_device',0,data)+self.append('afterAnchor','inventory_device',0,data)+self.transports()+self.document()
        out=self.tagged(self.prefix()+sql+self.summary()+self.valid()+'ROLLBACK;')
        self.assertEqual(out,[{'rows':4,'sections':36,'queue':1},True])

    def test_08_payload_cannot_differ_from_first_old_or_last_new(self):
        for phase in ('before','after'):
            op=literal(self.f.operation)
            mutation=f"DELETE FROM inventory_compensation_journal_rows_part WHERE evidence_id={op} AND phase='{phase}'; DELETE FROM inventory_compensation_journal_rows_row WHERE evidence_id={op} AND phase='{phase}';"
            field='first_old' if phase=='before' else 'last_new'
            data=f"(SELECT {field}||jsonb_build_object('label','Forged') FROM rc_comp_journal_reduced({op}) WHERE table_name='inventory_port')"
            mutation+=self.append(phase,'inventory_port',0,data)
            with self.subTest(phase=phase):
                out=self.tagged(self.prefix()+self.capture()+mutation+self.valid(False)+'ROLLBACK;')
                self.assertEqual(out,[False])

    def test_09_payload_missing_or_extra_typed_key_is_rejected(self):
        for mutation in [f"DELETE FROM inventory_compensation_journal_rows_part WHERE evidence_id={literal(self.f.operation)} AND phase='after'; DELETE FROM inventory_compensation_journal_rows_row WHERE evidence_id={literal(self.f.operation)} AND phase='after';",
                         self.append('after','inventory_device',0,f'(SELECT to_jsonb(d) FROM inventory_device d WHERE id={literal(self.f.device)})')]:
            with self.subTest(mutation=mutation):
                out=self.tagged(self.prefix()+self.capture()+mutation+self.valid(False)+'ROLLBACK;')
                self.assertEqual(out,[False])

    def test_10_scope_and_closed_type_validation_precede_anchor_writes(self):
        bad=f"(SELECT to_jsonb(d)||jsonb_build_object('customer_id','{uid()}') FROM inventory_device d WHERE id={literal(self.f.device)})"
        for phase,table,data in [('beforeAnchor','inventory_device',bad),('unknown','inventory_device',"'{}'::jsonb"),('beforeAnchor','app_user',"'{}'::jsonb")]:
            with self.subTest(phase=phase,table=table):
                self.assertEqual(self.outcome(self.append(phase,table,0,data),self.prefix()[len('BEGIN;'):]),'rejected')

    def test_11_source_bytes_parts_metadata_and_long_indices_are_checked(self):
        op=literal(self.f.operation)
        mutations=[f"DELETE FROM inventory_compensation_journal_rows_part WHERE evidence_id={op} AND phase='after';",
                   f"UPDATE inventory_compensation_journal_rows_part SET data=convert_to('wrong','UTF8') WHERE evidence_id={op} AND phase='after';",
                   f"UPDATE inventory_compensation_journal_rows_part SET part_index=1 WHERE evidence_id={op} AND phase='after';",
                   f"UPDATE inventory_compensation_journal_rows_row SET byte_length=byte_length+1 WHERE evidence_id={op} AND phase='after';",
                   f"UPDATE inventory_compensation_journal_rows_row SET part_count=2 WHERE evidence_id={op} AND phase='after';",
                   f"UPDATE inventory_compensation_journal_rows_row SET row_index=2147483648 WHERE evidence_id={op} AND phase='after';"]
        for mutation in mutations:
            with self.subTest(mutation=mutation):
                self.assertEqual(self.tagged(self.prefix()+self.complete()+mutation+self.valid(False)+'ROLLBACK;'),[False])

    def test_12_manifest_context_counts_bytes_and_completeness_are_exact(self):
        op=literal(self.f.operation)
        mutations=[f"DELETE FROM inventory_compensation_evidence_manifest WHERE evidence_id={op} AND section='after.inventory_site';",
                   f"UPDATE inventory_compensation_evidence_manifest SET context_json=jsonb_set(context_json,'{{rowCount}}','9') WHERE evidence_id={op} AND section='after.inventory_port';",
                   f"UPDATE inventory_compensation_evidence_manifest SET byte_length=byte_length+1 WHERE evidence_id={op} AND section='after.inventory_port';",
                   f"UPDATE inventory_compensation_evidence_manifest SET context_json=context_json||'{{\"unknown\":1}}' WHERE evidence_id={op} AND section='after.inventory_port';"]
        for mutation in mutations:
            with self.subTest(mutation=mutation):
                self.assertEqual(self.tagged(self.prefix()+self.complete()+mutation+self.valid()+'ROLLBACK;'),[False])

    def test_13_publication_header_must_match_own_source_journal(self):
        op=literal(self.f.operation)
        for mutation in [f"UPDATE inventory_compensation_journal_rows_document SET actor_id='{self.f.other_actor}' WHERE evidence_id={op};",
                         f"UPDATE inventory_compensation_journal_rows_document SET source_result_sha256=repeat('f',64) WHERE evidence_id={op};",
                         f"UPDATE inventory_compensation_journal_rows_document SET resource_id='{uid()}' WHERE evidence_id={op};"]:
            with self.subTest(mutation=mutation):
                self.assertEqual(self.tagged(self.prefix()+self.complete()+mutation+self.valid()+'ROLLBACK;'),[False])

    def test_14_late_anchor_and_direct_fragment_append_are_rejected(self):
        data=f'(SELECT to_jsonb(d) FROM inventory_device d WHERE id={literal(self.f.device)})'
        part=f"INSERT INTO inventory_compensation_journal_rows_part SELECT evidence_id,phase,table_name,row_index,1,data FROM inventory_compensation_journal_rows_part WHERE evidence_id={literal(self.f.operation)} AND phase='after' AND part_index=0;"
        for forced in (False,True):
            for action in (self.append('afterAnchor','inventory_device',0,data),part):
                prefix=self.prefix()[len('BEGIN;'):]+self.complete()+('SET CONSTRAINTS ALL IMMEDIATE;' if forced else '')
                with self.subTest(forced=forced,action=action): self.assertEqual(self.outcome(action,prefix),'rejected')

    def test_15_outer_rollback_discards_native_frame(self):
        self.lab.sql(self.db,self.prefix()+self.complete()+'ROLLBACK;')
        self.assertEqual(self.tagged(self.summary()),[{'rows':0,'sections':0,'queue':0}])

    def test_16_large_multibyte_row_exceeds_eight_mib_without_aggregation(self):
        action=f"UPDATE inventory_port SET properties=jsonb_build_object('blob',repeat('😀',2200000)) WHERE id={literal(self.f.port)};"
        query=f"SELECT 'frame:'||(jsonb_build_object('large',coalesce(max(byte_length)>8388608,false),'manyParts',coalesce(max(part_count)>128,false)))::text FROM inventory_compensation_journal_rows_row WHERE evidence_id={literal(self.f.operation)} AND phase='after';"
        out=self.tagged(self.prefix(action)+self.complete()+query+self.valid()+'SET CONSTRAINTS ALL IMMEDIATE; ROLLBACK;')
        self.assertEqual(out,[{'large':True,'manyParts':True},True])

    def test_17_duplicate_capture_never_adopts_or_upserts_existing_rows(self):
        prefix=self.prefix()[len('BEGIN;'):]+self.capture()
        self.assertEqual(self.outcome(self.capture(),prefix,force=False,exception='unique_violation'),'rejected')

    def test_18_profile_and_section_cross_check_preserves_old_guards(self):
        j=self.f
        for section,profile in [('before.inventory_site','inventory48'),('beforeGroups','inventory48-journal-v2')]:
            action=f"INSERT INTO inventory_compensation_evidence_manifest VALUES('{j.operation}',{literal(section)},'{j.house}','{j.customer}','{j.actor}','{j.operation}','{j.request}',jsonb_build_object('rowSchemaProfile',{literal(profile)}),2,1,repeat('0',64));"
            with self.subTest(section=section,profile=profile):
                self.assertEqual(self.outcome(action,self.prefix('','device.reorder',j.rack)[len('BEGIN;'):],force=False),'rejected')

    def test_19_legacy_transport_metadata_objects_remain_accepted(self):
        j=self.f
        sql=f"INSERT INTO inventory_compensation_evidence_part VALUES('{j.operation}','beforeGroups',0,convert_to('[]','UTF8'),encode(sha256(convert_to('[]','UTF8')),'hex')); INSERT INTO inventory_compensation_evidence_manifest VALUES('{j.operation}','beforeGroups','{j.house}','{j.customer}','{j.actor}','{j.operation}','{j.request}','{{}}',2,1,repeat('0',64));"
        self.lab.sql(self.db,self.prefix('','device.reorder',j.rack)+sql+'SET CONSTRAINTS ALL IMMEDIATE; ROLLBACK;')

    def test_20_reducer_rows_cover_all_nine_native_tables(self):
        site,building,room=uid(),uid(),uid(); h,c=map(literal,(self.f.house,self.f.customer))
        action=f"INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES('{site}',{h},{c},'Site'); INSERT INTO inventory_building(id,systemhaus_id,customer_id,site_id,name) VALUES('{building}',{h},{c},'{site}','Building'); INSERT INTO inventory_room(id,systemhaus_id,customer_id,building_id,name) VALUES('{room}',{h},{c},'{building}','Room'); UPDATE inventory_rack SET room_id='{room}' WHERE id='{self.f.rack}'; UPDATE inventory_device SET name='Native' WHERE id='{self.f.device}'; UPDATE inventory_port_group SET name='Native' WHERE id='{self.f.group}'; UPDATE inventory_port SET label='Native' WHERE id='{self.f.port}'; UPDATE inventory_connection SET note='Native' WHERE id='{self.f.connection}'; UPDATE inventory_connection_endpoint SET port_id=port_id WHERE connection_id='{self.f.connection}' AND ordinal=0;"
        query=f"SELECT 'frame:'||(jsonb_build_object('tables',count(DISTINCT table_name),'rows',count(*)))::text FROM inventory_compensation_journal_rows_row WHERE evidence_id={literal(self.f.operation)};"
        out=self.tagged(self.prefix(action,'device.update')+self.complete()+query+self.valid()+'ROLLBACK;')
        self.assertEqual(out,[{'tables':9,'rows':15},True])

    def test_21_original_frame_cannot_be_backfilled_after_source_commit(self):
        self.lab.sql(self.db,self.prefix()+'COMMIT;')
        data=f'(SELECT to_jsonb(d) FROM inventory_device d WHERE id={literal(self.f.device)})'
        for action in (self.capture(),self.append('beforeAnchor','inventory_device',0,data),self.document()):
            with self.subTest(action=action):
                self.assertEqual(self.outcome(action,force=False),'rejected')

    def test_22_stored_capture_xids_remain_bound_when_reading(self):
        mutation=f"UPDATE inventory_compensation_journal_rows_document SET capture_xid=(capture_xid::text::numeric+1)::text::xid8 WHERE evidence_id={literal(self.f.operation)};"
        self.assertEqual(self.tagged(self.prefix()+self.complete()+mutation+self.valid()+'ROLLBACK;'),[False])

    def test_23_sealed_frame_can_be_verified_in_a_later_transaction(self):
        self.lab.sql(self.db,self.prefix()+self.complete()+'COMMIT;')
        self.assertEqual(self.tagged('BEGIN;'+self.valid(False)+self.valid()+'ROLLBACK;'),[True,True])

    def test_24_cascade_endpoints_share_uuid_with_distinct_ordinals_and_array_comma(self):
        action=f'DELETE FROM inventory_connection WHERE id={literal(self.f.connection)};'
        query=f"SELECT 'frame:'||(jsonb_build_object('rows',count(*),'ordinals',count(DISTINCT row_ordinal)))::text FROM inventory_compensation_journal_rows_row WHERE evidence_id={literal(self.f.operation)} AND phase='before' AND table_name='inventory_connection_endpoint';"
        out=self.tagged(self.prefix(action,'connections.disconnect',self.f.connection)+self.complete()+query+self.valid()+'SET CONSTRAINTS ALL IMMEDIATE; ROLLBACK;')
        self.assertEqual(out,[{'rows':2,'ordinals':2},True])


if __name__=='__main__':
    raise SystemExit('Inject .lab and explicit frozen48 .bootstrap_dll with the coordinator runner')
