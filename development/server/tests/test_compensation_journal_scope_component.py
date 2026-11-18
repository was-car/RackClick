"""Scope/virtual-target component checks composed with the native frame fixture.

Inject .lab/.bootstrap_dll. No HTTP/build/VM or inverse execution. SQL fixtures
and simulated current transitions test selectors, not causal receipts/authority.
All scalar JSON outputs are explicitly text; no whole-client JSON aggregation.
"""
from __future__ import annotations
import json
from pathlib import Path
import unittest
import uuid

from pg_support import literal
import test_compensation_journal_rows_component as frame_fixtures


SERVER=Path(__file__).resolve().parents[1]


def uid():
    return str(uuid.uuid4())


class CompensationJournalScopeComponent(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        if not hasattr(cls,'lab') or not hasattr(cls,'bootstrap_dll'):
            raise RuntimeError('Inject .lab and explicit frozen48 .bootstrap_dll')
        cls.frame_cls=frame_fixtures.CompensationJournalRowsComponent
        cls.frame_cls.lab=cls.lab; cls.frame_cls.bootstrap_dll=cls.bootstrap_dll
        cls.frame_cls.setUpClass(); cls.db=cls.frame_cls.db
        cls.lab.sql(cls.db,(SERVER/'database/components/compensation-journal-scope-v2.sql').read_text(encoding='utf-8'))

    def setUp(self):
        self.fr=self.frame_cls(); self.fr.setUp(); self.f=self.fr.f; self.j=self.fr.j

    def tagged(self,sql):
        return [json.loads(x[6:]) for x in self.lab.sql(self.db,sql).splitlines() if x.startswith('scope:')]

    def query(self,expression):
        return "SELECT 'scope:'||("+expression+")::text;"

    def valid(self,kind='scope',before=False):
        name={'scope':'rc_comp_journal_scope_valid','live':'rc_comp_journal_live_valid','current':'rc_comp_journal_scope_current_valid'}[kind]
        args=literal(self.f.operation)+(','+('true' if before else 'false') if kind=='current' else '')
        return self.query(f'to_jsonb({name}({args}))')

    def scope_capture(self):
        return f'SELECT rc_comp_journal_capture_scope({literal(self.f.operation)});'

    def captured(self):
        return self.fr.capture()+self.scope_capture()

    def complete(self):
        return self.captured()+self.fr.transports()+self.fr.document()

    def virtual(self,phase,table,link=None,key=None):
        return 'rc_comp_journal_virtual_rows('+','.join([literal(self.f.operation),literal(phase),literal(table),
            'NULL' if link is None else literal(link),'NULL' if key is None else literal(key),'NULL'])+')'

    def outcome(self,action,prefix=''):
        sql='BEGIN;'+prefix+"CREATE TEMP TABLE scope_outcome(value text) ON COMMIT DROP;"+f"""
          DO $$ BEGIN BEGIN {action} INSERT INTO scope_outcome VALUES('accepted');
            EXCEPTION WHEN check_violation THEN INSERT INTO scope_outcome VALUES('rejected'); END; END $$;
          SELECT 'scope:'||(to_jsonb(value))::text FROM scope_outcome; ROLLBACK;"""
        return self.tagged(sql)[0]

    def rack(self,rack):
        return f"INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,size_u) VALUES('{rack}','{self.f.house}','{self.f.customer}','Rack',42);"

    def device(self,device,rack,order=0):
        return f"INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order) VALUES('{device}','{self.f.house}','{self.f.customer}','rackEquipment','{rack}','Device',1,{order});"

    def ports(self,device,group,port):
        return f"INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,sort_order) VALUES('{group}','{self.f.house}','{self.f.customer}','{device}','rj45',0); INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order) VALUES('{port}','{self.f.house}','{self.f.customer}','{device}','{group}','rj45',1,0);"

    def test_01_port_scope_materializes_local_inventory_cable_remote_and_rack(self):
        q=self.query(f"jsonb_build_object('before',(SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id='{self.f.operation}' AND phase='beforeAnchor'),'after',(SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id='{self.f.operation}' AND phase='afterAnchor'))")
        self.assertEqual(self.tagged(self.fr.prefix()+self.complete()+q+self.valid()+'SET CONSTRAINTS ALL IMMEDIATE; ROLLBACK;'),[{'before':9,'after':9},True])

    def test_02_virtual_before_excludes_changed_live_row_and_restores_old(self):
        b=self.virtual('before','inventory_port','id',self.f.port); a=self.virtual('after','inventory_port','id',self.f.port)
        q=self.query(f"jsonb_build_object('before',(SELECT row_data->>'label' FROM {b}),'after',(SELECT row_data->>'label' FROM {a}))")
        self.assertEqual(self.tagged(self.fr.prefix()+q+'ROLLBACK;'),[{'before':'','after':'Changed'}])

    def test_03_virtual_noop_and_insert_delete_cancellation_have_one_consistent_phase(self):
        q=self.query(f"to_jsonb((SELECT count(*) FROM {self.virtual('before','inventory_port','id',self.f.port)}))")
        self.assertEqual(self.tagged(self.fr.prefix(self.j.update_port(''))+q+'ROLLBACK;'),[1])
        site=uid(); action=f"INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES('{site}','{self.f.house}','{self.f.customer}','Temporary'); DELETE FROM inventory_site WHERE id='{site}';"
        q=self.query(f"jsonb_build_object('before',(SELECT count(*) FROM {self.virtual('before','inventory_site','id',site)}),'after',(SELECT count(*) FROM {self.virtual('after','inventory_site','id',site)}))")
        self.assertEqual(self.tagged(self.fr.prefix(action,'site.create',site)+q+'ROLLBACK;'),[{'before':0,'after':0}])

    def test_04_live_mismatch_blocks_virtual_capture(self):
        prefix=self.fr.prefix()+"SELECT set_config('rackclick.compensation_journal_context','',true);"+self.j.update_port('Unlogged')
        self.assertEqual(self.tagged(prefix+self.valid('live')+'ROLLBACK;'),[False])
        self.assertEqual(self.outcome(f'PERFORM rc_comp_journal_capture_scope({literal(self.f.operation)});',prefix[len('BEGIN;'):]),'rejected')

    def test_05_deleted_key_absence_is_global_not_filtered_to_customer(self):
        other=uid(); action=f"DELETE FROM inventory_connection WHERE id='{self.f.connection}';"
        mutation=f"SELECT set_config('rackclick.compensation_journal_context','',true); INSERT INTO customer(id,systemhaus_id,name) VALUES('{other}','{self.f.house}','Other'); INSERT INTO inventory_connection(id,systemhaus_id,customer_id) VALUES('{self.f.connection}','{self.f.house}','{other}');"
        self.assertEqual(self.tagged(self.fr.prefix(action,'connections.disconnect',self.f.connection)+mutation+self.valid('live')+'ROLLBACK;'),[False])

    def test_06_cascade_virtual_endpoints_and_utc_literal_are_exact(self):
        action=f"DELETE FROM inventory_connection WHERE id='{self.f.connection}';"
        b=self.virtual('before','inventory_connection_endpoint','connection_id',self.f.connection)
        a=self.virtual('after','inventory_connection_endpoint','connection_id',self.f.connection)
        c=self.virtual('before','inventory_connection','id',self.f.connection)
        q=self.query(f"jsonb_build_object('before',(SELECT count(*) FROM {b}),'after',(SELECT count(*) FROM {a}),'utc',(SELECT row_data->>'created_at' FROM {c}))")
        self.assertEqual(self.tagged(self.fr.prefix(action,'connections.disconnect',self.f.connection)+q+'ROLLBACK;'),[{'before':2,'after':0,'utc':'2026-11-18T00:00:00.000000+00:00'}])

    def test_07_empty_reorder_root_is_preserved_without_delta(self):
        rack=uid(); self.lab.sql(self.db,self.rack(rack))
        q=self.query(f"to_jsonb((SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id='{self.f.operation}' AND table_name='inventory_rack' AND row_id='{rack}' AND phase IN ('beforeAnchor','afterAnchor')))")
        self.assertEqual(self.tagged(self.fr.prefix('','device.reorder',rack)+self.complete()+q+self.valid()+'ROLLBACK;'),[2,True])

    def test_08_rack_siblings_are_rows_and_remote_ports_do_not_expand_transitively(self):
        sibling,group,port,remote_extra=uid(),uid(),uid(),uid()
        self.lab.sql(self.db,self.device(sibling,self.f.rack,2)+self.ports(sibling,group,port)+f"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order) VALUES('{remote_extra}','{self.f.house}','{self.f.customer}','{self.f.external}','{self.f.ext_group}','rj45',2,1);")
        q=self.query(f"jsonb_build_object('sibling',(SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id='{self.f.operation}' AND row_id='{sibling}' AND phase IN ('beforeAnchor','afterAnchor')),'unused',(SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id='{self.f.operation}' AND row_id IN ('{port}','{remote_extra}') AND phase IN ('beforeAnchor','afterAnchor')))")
        self.assertEqual(self.tagged(self.fr.prefix()+self.captured()+q+self.valid()+'ROLLBACK;'),[{'sibling':2,'unused':0},True])

    def test_09_move_selects_both_racks_and_their_sibling_context(self):
        rack,device=uid(),uid(); self.lab.sql(self.db,self.rack(rack)+self.device(device,rack))
        action=f"UPDATE inventory_device SET rack_id='{rack}',sort_order=1 WHERE id='{self.f.device}';"
        q=self.query(f"jsonb_build_object('oldRack',(SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id='{self.f.operation}' AND row_id='{self.f.rack}' AND phase IN ('beforeAnchor','afterAnchor')),'newRack',(SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id='{self.f.operation}' AND row_id='{rack}' AND phase IN ('beforeAnchor','afterAnchor')),'sibling',(SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id='{self.f.operation}' AND row_id='{device}' AND phase IN ('beforeAnchor','afterAnchor')))")
        self.assertEqual(self.tagged(self.fr.prefix(action,'device.move')+self.captured()+q+self.valid()+'ROLLBACK;'),[{'oldRack':2,'newRack':2,'sibling':2},True])

    def test_10_create_hierarchy_scope_detects_new_descendants_after_commit(self):
        site,building=uid(),uid(); action=f"INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES('{site}','{self.f.house}','{self.f.customer}','New');"
        self.lab.sql(self.db,self.fr.prefix(action,'site.create',site)+self.complete()+'COMMIT;')
        self.assertEqual(self.tagged(self.valid('current')),[True])
        self.lab.sql(self.db,f"INSERT INTO inventory_building(id,systemhaus_id,customer_id,site_id,name) VALUES('{building}','{self.f.house}','{self.f.customer}','{site}','Extra');")
        self.assertEqual(self.tagged(self.valid('current')),[False])

    def test_11_reconnect_captures_kept_old_and_new_ports_in_both_phases(self):
        rack,device,group,port=uid(),uid(),uid(),uid()
        self.lab.sql(self.db,self.rack(rack)+self.device(device,rack)+self.ports(device,group,port))
        action=f"UPDATE inventory_connection_endpoint SET port_id='{port}' WHERE connection_id='{self.f.connection}' AND ordinal=1;"
        q=self.query(f"jsonb_build_object('ports',(SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id='{self.f.operation}' AND table_name='inventory_port' AND row_id IN ('{self.f.port}','{self.f.ext_port}','{port}') AND phase IN ('beforeAnchor','afterAnchor')),'cable',(SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id='{self.f.operation}' AND table_name='inventory_connection' AND phase IN ('beforeAnchor','afterAnchor')))")
        self.assertEqual(self.tagged(self.fr.prefix(action,'connections.reconnect',self.f.connection)+self.captured()+q+self.valid()+'ROLLBACK;'),[{'ports':6,'cable':2},True])

    def test_12_batch_resource_is_not_adopted_as_a_device(self):
        rack=uid(); self.lab.sql(self.db,self.rack(rack)+self.device(self.f.operation,rack))
        action=f"DELETE FROM inventory_connection WHERE id='{self.f.connection}'; DELETE FROM inventory_port WHERE id='{self.f.port}'; DELETE FROM inventory_port_group WHERE id='{self.f.group}'; DELETE FROM inventory_device WHERE id='{self.f.device}';"
        q=self.query(f"jsonb_build_object('batchAdopted',(SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id='{self.f.operation}' AND table_name='inventory_device' AND row_id='{self.f.operation}' AND phase IN ('beforeAnchor','afterAnchor')),'remoteOwner',(SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id='{self.f.operation}' AND table_name='inventory_device' AND row_id='{self.f.external}' AND phase IN ('beforeAnchor','afterAnchor')))")
        self.assertEqual(self.tagged(self.fr.prefix(action,'devices.delete',self.f.operation)+self.captured()+q+self.valid()+'ROLLBACK;'),[{'batchAdopted':0,'remoteOwner':2},True])

    def test_13_duplicate_scope_targets_only_the_new_subgraph(self):
        rack,device,group,port=uid(),uid(),uid(),uid(); action=self.rack(rack)+self.device(device,rack)+self.ports(device,group,port)
        q=self.query(f"jsonb_build_object('target',(SELECT count(*) FROM rc_comp_journal_scope_rows('{self.f.operation}','after')),'sourceAnchors',(SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id='{self.f.operation}' AND row_id='{self.f.rack}' AND phase IN ('beforeAnchor','afterAnchor')))")
        self.assertEqual(self.tagged(self.fr.prefix(action,'rack.duplicate',rack)+self.captured()+q+self.valid()+'ROLLBACK;'),[{'target':4,'sourceAnchors':0},True])

    def test_14_anchor_scope_rejects_semantic_missing_and_extra_with_valid_bytes(self):
        rack,device=uid(),uid(); self.lab.sql(self.db,self.rack(rack)+self.device(device,rack))
        op=literal(self.f.operation)
        missing=f"DELETE FROM inventory_compensation_journal_rows_part WHERE evidence_id={op} AND phase='beforeAnchor' AND table_name='inventory_device' AND row_index=(SELECT max(row_index) FROM inventory_compensation_journal_rows_row WHERE evidence_id={op} AND phase='beforeAnchor' AND table_name='inventory_device'); DELETE FROM inventory_compensation_journal_rows_row WHERE evidence_id={op} AND phase='beforeAnchor' AND table_name='inventory_device' AND row_index=(SELECT max(row_index) FROM inventory_compensation_journal_rows_row WHERE evidence_id={op} AND phase='beforeAnchor' AND table_name='inventory_device');"
        extra=self.fr.append('afterAnchor','inventory_device',f"(SELECT coalesce(max(row_index)+1,0) FROM inventory_compensation_journal_rows_row WHERE evidence_id={op} AND phase='afterAnchor' AND table_name='inventory_device')",f"(SELECT to_jsonb(d) FROM inventory_device d WHERE id='{device}')")
        q=self.query(f"jsonb_build_object('physical',rc_comp_journal_rows_source_valid({op}),'scope',rc_comp_journal_scope_valid({op}))")
        for mutation in (missing,extra):
            with self.subTest(mutation=mutation): self.assertEqual(self.tagged(self.fr.prefix()+self.captured()+mutation+q+'ROLLBACK;'),[{'physical':True,'scope':False}])

    def test_15_current_validator_checks_both_original_directions_without_writes(self):
        self.lab.sql(self.db,self.fr.prefix()+self.complete()+'COMMIT;')
        q=self.query(f"jsonb_build_object('after',rc_comp_journal_scope_current_valid('{self.f.operation}',false),'before',rc_comp_journal_scope_current_valid('{self.f.operation}',true))")
        self.assertEqual(self.tagged(q),[{'after':True,'before':False}])
        self.lab.sql(self.db,self.j.update_port(''))
        self.assertEqual(self.tagged(q),[{'after':False,'before':True}])

    def test_16_target_projection_uses_stored_payload_and_scoped_live_rows(self):
        self.lab.sql(self.db,self.fr.prefix()+self.complete()+'COMMIT;')
        op,p=map(literal,(self.f.operation,self.f.port))
        q=self.query(f"jsonb_build_object('before',(SELECT row_data->>'label' FROM rc_comp_journal_target_rows({op},false,'inventory_port','id',{p})),'after',(SELECT row_data->>'label' FROM rc_comp_journal_target_rows({op},true,'inventory_port','id',{p})),'all',(SELECT count(*) FROM rc_comp_journal_target_rows({op},true,'inventory_port')))")
        self.assertEqual(self.tagged(q),[{'before':'','after':'Changed','all':2}])

    def test_17_current_scope_detects_extra_occupants_of_empty_root(self):
        rack,device=uid(),uid(); self.lab.sql(self.db,self.rack(rack))
        self.lab.sql(self.db,self.fr.prefix('','device.reorder',rack)+self.complete()+'COMMIT;')
        self.assertEqual(self.tagged(self.valid('current')),[True])
        self.lab.sql(self.db,self.device(device,rack))
        self.assertEqual(self.tagged(self.valid('current')),[False])

    def test_18_capture_epoch_and_closed_table_relationship_filters_are_enforced(self):
        op=literal(self.f.operation)
        for args in [("'future'","'inventory_port'","'id'"),("'before'","'app_user'","'id'"),("'before'","'inventory_port'","'label'")]:
            action=f'PERFORM rc_comp_journal_virtual_rows({op},{args[0]},{args[1]},{args[2]},{literal(self.f.port)});'
            with self.subTest(args=args): self.assertEqual(self.outcome(action,self.fr.prefix()[len('BEGIN;'):]),'rejected')
        self.lab.sql(self.db,self.fr.prefix()+'COMMIT;')
        self.assertEqual(self.outcome(f'PERFORM rc_comp_journal_capture_scope({op});'),'rejected')


if __name__=='__main__':
    raise SystemExit('Inject .lab and explicit frozen48 .bootstrap_dll with the coordinator runner')
