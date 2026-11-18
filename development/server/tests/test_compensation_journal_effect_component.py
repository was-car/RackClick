"""Native effect signature tests. Synthetic SQL deltas are not HTTP/forward tests."""
from pathlib import Path
import json,unittest,uuid
from pg_support import literal
import test_compensation_row_journal_component as fixtures

SERVER=Path(__file__).resolve().parents[1]

class CompensationJournalEffectComponent(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.journal_cls=fixtures.CompensationRowJournalComponent
        cls.journal_cls.lab=cls.lab;cls.journal_cls.bootstrap_dll=cls.bootstrap_dll
        cls.journal_cls.setUpClass();cls.db=cls.journal_cls.db
        cls.lab.sql(cls.db,(SERVER/'database/components/compensation-journal-effect-v2.sql').read_text('utf-8'))
    def setUp(self):
        self.j=self.journal_cls();self.j.setUp();self.f=self.j.f
    def run_effect(self,command,action,resource=None,seed=''):
        sql='BEGIN;'+seed+self.j.context(command)+action+self.j.header(command,resource=resource)
        sql+=f"SELECT 'effect:'||to_jsonb(rc_comp_journal_effect_valid({literal(self.f.operation)}))::text;ROLLBACK;"
        result=self.lab.sql(self.db,sql)
        return [json.loads(x[7:]) for x in result.splitlines() if x.startswith('effect:')][0]
    def test_01_ports_mutable_values_and_literal_numeric_metadata(self):
        self.assertTrue(self.run_effect('ports.update',self.j.update_port('New label')))
        self.assertTrue(self.run_effect('ports.update',f"UPDATE inventory_port SET watts=0.125000000000000000000000000000000000001 WHERE id={literal(self.f.port)};"))
    def test_02_port_group_or_type_is_not_a_ports_update_effect(self):
        # Connector families/gn are derived or identity metadata, never mutable here.
        for field,value in [('gn','77'),('sort_order','77'),('face',"'rear'")]:
            with self.subTest(field=field):
                # face is a permitted ports.update field; it is a positive control.
                self.assertEqual(self.run_effect('ports.update',f'UPDATE inventory_port SET {field}={value} WHERE id={literal(self.f.port)};'),field=='face')
    def test_03_device_update_preserves_placement_and_identity(self):
        self.assertTrue(self.run_effect('device.update',f"UPDATE inventory_device SET name='Renamed' WHERE id={literal(self.f.device)};"))
        self.assertFalse(self.run_effect('device.update',f'UPDATE inventory_device SET sort_order=77 WHERE id={literal(self.f.device)};'))
    def test_04_device_move_may_change_its_editor_metadata_together(self):
        self.assertTrue(self.run_effect('device.move',f"UPDATE inventory_device SET sort_order=77,name='Moved editor name' WHERE id={literal(self.f.device)};"))
    def test_05_reorder_is_sort_order_only_and_has_a_rack_root(self):
        self.assertTrue(self.run_effect('device.reorder',f'UPDATE inventory_device SET sort_order=sort_order WHERE rack_id={literal(self.f.rack)};',resource=self.f.rack))
        self.assertFalse(self.run_effect('device.reorder',f"UPDATE inventory_device SET name='Not reordering' WHERE id={literal(self.f.device)};",resource=self.f.rack))
    def test_06_connection_update_keeps_entity_timestamp(self):
        self.assertTrue(self.run_effect('connections.update',f"UPDATE inventory_connection SET color='#123456' WHERE id={literal(self.f.connection)};",resource=self.f.connection))
        self.assertFalse(self.run_effect('connections.update',f"UPDATE inventory_connection SET created_at=created_at+interval '1 second' WHERE id={literal(self.f.connection)};",resource=self.f.connection))
    def test_07_disconnect_is_one_cable_with_both_endpoints(self):
        self.assertTrue(self.run_effect('connections.disconnect',f'DELETE FROM inventory_connection WHERE id={literal(self.f.connection)};',resource=self.f.connection))
    def test_08_reconnect_changes_only_the_selected_port_id(self):
        p=str(uuid.uuid4());h,c,g,d=map(literal,(self.f.house,self.f.customer,self.f.group,self.f.device))
        seed=f"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label) VALUES('{p}',{h},{c},{d},{g},'rj45',2,1,'Second');"
        self.assertTrue(self.run_effect('connections.reconnect',f"UPDATE inventory_connection_endpoint SET port_id='{p}' WHERE connection_id={literal(self.f.connection)} AND ordinal=0;",resource=self.f.connection,seed=seed))
    def test_09_hierarchy_signature_keeps_exact_root_and_one_row(self):
        site=str(uuid.uuid4());h,c=map(literal,(self.f.house,self.f.customer))
        seed=f"INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES('{site}',{h},{c},'Old site');"
        self.assertTrue(self.run_effect('site.update',f"UPDATE inventory_site SET name='New site' WHERE id='{site}';",resource=site,seed=seed))
        self.assertFalse(self.run_effect('site.update',f"UPDATE inventory_site SET name='New site' WHERE id='{site}';",resource=self.f.device,seed=seed))
        self.assertTrue(self.run_effect('site.delete',f"DELETE FROM inventory_site WHERE id='{site}';",resource=site,seed=seed))
        self.assertTrue(self.run_effect('site.create',seed,resource=site))
    def test_10_rack_update_and_assign_room_share_the_actual_editor_signature(self):
        action=f"UPDATE inventory_rack SET name='Rack edited',location='Location' WHERE id={literal(self.f.rack)};"
        self.assertTrue(self.run_effect('rack.update',action,resource=self.f.rack))
        self.assertTrue(self.run_effect('rack.assignRoom',action,resource=self.f.rack))
    def test_11_entity_delete_includes_the_real_device_subgraph(self):
        sql=f'DELETE FROM inventory_connection WHERE id={literal(self.f.connection)};DELETE FROM inventory_port WHERE device_id={literal(self.f.device)};DELETE FROM inventory_port_group WHERE device_id={literal(self.f.device)};DELETE FROM inventory_device WHERE id={literal(self.f.device)};'
        self.assertTrue(self.run_effect('device.delete',sql))
        self.assertFalse(self.run_effect('device.delete',self.j.update_port('Not a device deletion')))
    def test_12_other_entity_or_hierarchy_commands_cannot_smuggle_a_port_update(self):
        # Independent closed catalog, not read from the function under test.
        commands=['building.create','building.delete','building.update','device.create','device.createFromCatalog',
          'device.createFromPrivateTemplate','device.createFromSharedTemplate','device.createHardware','device.delete','devices.delete',
          'rack.create','rack.createHardware','rack.delete','rack.duplicate','rack.update','rack.assignRoom',
          'room.create','room.delete','room.update','site.create','site.delete','site.update','connections.create','connections.createBatch',
          'connections.disconnect','connections.reconnect','connections.update','device.move','device.reorder','device.update']
        for command in commands:
            with self.subTest(command=command):self.assertFalse(self.run_effect(command,self.j.update_port('Wrong effect')))
    def test_13_groups_and_causal_control_use_their_dedicated_profiles(self):
        for command in ['device.editPortGroups','operations.compensate']:
            with self.subTest(command=command):self.assertFalse(self.run_effect(command,self.j.update_port('Not a native entity profile')))
    def test_14_extra_table_effect_is_not_hidden_by_a_correct_primary_update(self):
        action=f"UPDATE inventory_device SET name='New' WHERE id={literal(self.f.device)};"+self.j.update_port('Unexpected child mutation')
        self.assertFalse(self.run_effect('device.update',action))
    def test_15_device_delete_cannot_include_an_unrelated_cable(self):
        p,q,cable=map(str,[uuid.uuid4(),uuid.uuid4(),uuid.uuid4()]);h,c,d,g=map(literal,(self.f.house,self.f.customer,self.f.external,self.f.ext_group))
        seed=f"""INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label)
          VALUES('{p}',{h},{c},{d},{g},'rj45',2,1,'Second'),('{q}',{h},{c},{d},{g},'rj45',3,2,'Third');
          INSERT INTO inventory_connection(id,systemhaus_id,customer_id) VALUES('{cable}',{h},{c});
          INSERT INTO inventory_connection_endpoint(systemhaus_id,customer_id,connection_id,ordinal,port_id)
          VALUES({h},{c},'{cable}',0,'{p}'),({h},{c},'{cable}',1,'{q}');"""
        action=f"DELETE FROM inventory_connection WHERE id IN({literal(self.f.connection)},'{cable}');DELETE FROM inventory_port WHERE device_id={literal(self.f.device)};DELETE FROM inventory_port_group WHERE device_id={literal(self.f.device)};DELETE FROM inventory_device WHERE id={literal(self.f.device)};"
        self.assertFalse(self.run_effect('device.delete',action,seed=seed))
    def test_16_duplicate_target_cannot_create_an_external_edge(self):
        rack,device,group,port,external,cable=map(str,[uuid.uuid4()for _ in range(6)]);h,c,d,g=map(literal,(self.f.house,self.f.customer,self.f.external,self.f.ext_group))
        seed=f"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label) VALUES('{external}',{h},{c},{d},{g},'rj45',2,1,'External unused');"
        action=f"""INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,size_u) VALUES('{rack}',{h},{c},'Copy',42);
          INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order) VALUES('{device}',{h},{c},'rackEquipment','{rack}','Copy device',1,0);
          INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order) VALUES('{group}',{h},{c},'{device}','rj45','Data','P',0);
          INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label) VALUES('{port}',{h},{c},'{device}','{group}','rj45',1,0,'P1');
          INSERT INTO inventory_connection(id,systemhaus_id,customer_id) VALUES('{cable}',{h},{c});
          INSERT INTO inventory_connection_endpoint(systemhaus_id,customer_id,connection_id,ordinal,port_id) VALUES({h},{c},'{cable}',0,'{port}'),({h},{c},'{cable}',1,'{external}');"""
        self.assertFalse(self.run_effect('rack.duplicate',action,resource=rack,seed=seed))
    def test_17_poe_alias_normalization_is_an_actual_ports_update_effect(self):
        p=literal(self.f.port)
        self.assertTrue(self.run_effect('ports.update',f"UPDATE inventory_port SET poe=true,type='rj45_poe' WHERE id={p};"))
        self.assertTrue(self.run_effect('ports.update',f"UPDATE inventory_port SET type='rj45' WHERE id={p};",seed=f"UPDATE inventory_port SET type='rj45_poe',poe=false WHERE id={p};"))
        self.assertFalse(self.run_effect('ports.update',f"UPDATE inventory_port SET type='rj45_poe',poe=false WHERE id={p};"))
    def test_18_unchanged_legacy_alias_is_literal_during_unrelated_edit(self):
        p=literal(self.f.port)
        self.assertTrue(self.run_effect('ports.update',self.j.update_port('Only label'),seed=f"UPDATE inventory_port SET type='rj45',poe=true WHERE id={p};"))
        self.assertTrue(self.run_effect('ports.update',self.j.update_port('Only label'),seed=f"UPDATE inventory_port SET type='rj45_poe',poe=false WHERE id={p};"))
