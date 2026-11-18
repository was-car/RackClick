"""Admission selectors and locks, composed with injected native/G1 fixtures.

Inject .lab/.bootstrap_dll; coordinator starts/stops PG and observes RED/GREEN.
No HTTP, build, authority, inverse, causal receipt or global-root proof. Native
large-set fixtures exercise the selector, not a forward command's eligibility.
Lock checks use a second owner connection; no sleeps or new credentials persist.
"""
from __future__ import annotations
from contextlib import contextmanager
import json
from pathlib import Path
import queue
import subprocess
import threading
import unittest
import uuid

from pg_support import literal, NO_WINDOW
import test_compensation_journal_scope_component as scope_fixtures


SERVER=Path(__file__).resolve().parents[1]


def uid():
    return str(uuid.uuid4())


class CompensationInverseAdmissionComponent(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        if not hasattr(cls,'lab') or not hasattr(cls,'bootstrap_dll'):
            raise RuntimeError('Inject .lab and explicit frozen48 .bootstrap_dll')
        cls.scope_cls=scope_fixtures.CompensationJournalScopeComponent
        cls.scope_cls.lab=cls.lab; cls.scope_cls.bootstrap_dll=cls.bootstrap_dll
        cls.scope_cls.setUpClass(); cls.db=cls.scope_cls.db
        for name in ('compensation-group-graph-v2.sql','compensation-inverse-admission-v2.sql'):
            cls.lab.sql(cls.db,(SERVER/'database/components'/name).read_text(encoding='utf-8'))

    def setUp(self):
        self.s=self.scope_cls(); self.s.setUp()
        self.fr=self.s.fr; self.f=self.s.f; self.j=self.s.j

    def tagged(self,sql):
        return [json.loads(x[10:]) for x in self.lab.sql(self.db,sql).splitlines() if x.startswith('admission:')]

    def query(self,expression):
        return "SELECT 'admission:'||("+expression+")::text;"

    def native(self,action=None,command='ports.update',resource=None):
        self.lab.sql(self.db,self.fr.prefix(action,command,resource)+self.s.complete()+'COMMIT;')

    def group(self,mutation='',live=''):
        sql='BEGIN;'+self.f.document_sql(mutation)+live
        q=self.query(f"jsonb_build_object('storage',rc_comp_group_storage_valid('{self.f.evidence}'),'graph',rc_comp_group_graph_valid('{self.f.evidence}'))")
        self.assertEqual(self.tagged(sql+q+'SET CONSTRAINTS ALL IMMEDIATE; COMMIT;'),[{'storage':True,'graph':True}])

    def reserved(self,kind='journal',after=False):
        identity=self.f.operation if kind=='journal' else self.f.evidence
        name=f'rc_comp_{kind}_reserved_candidates'
        return self.tagged(f"SELECT 'admission:'||(to_jsonb(r))::text FROM {name}('{identity}',{'true' if after else 'false'}) r ORDER BY port_id;")

    def reserve(self,*ports):
        ids=','.join(literal(p) for p in ports)
        self.lab.sql(self.db,f"UPDATE inventory_port SET status='reserved' WHERE id IN ({ids});")

    def target(self,table,after=False,link=None,key=None,ordinal=None):
        values=(literal(self.f.evidence),'true' if after else 'false',literal(table),
                'NULL' if link is None else literal(link),'NULL' if key is None else literal(key),
                'NULL' if ordinal is None else str(ordinal)+'::smallint')
        return 'rc_comp_group_target_rows('+','.join(values)+')'

    def count(self,relation):
        return self.tagged(self.query(f'to_jsonb((SELECT count(*) FROM {relation}))'))[0]

    def probe(self,table,key,ordinal=None):
        column='connection_id' if table=='inventory_connection_endpoint' else 'id'
        predicate=f"{column}='{key}'"+(f' AND ordinal={ordinal}' if ordinal is not None else '')
        sql=f"""BEGIN; SET LOCAL lock_timeout='180ms';
          CREATE TEMP TABLE admission_probe(value text) ON COMMIT DROP;
          DO $$ BEGIN BEGIN UPDATE {table} SET {column}={column} WHERE {predicate};
            INSERT INTO admission_probe VALUES('available');
          EXCEPTION WHEN lock_not_available THEN INSERT INTO admission_probe VALUES('blocked'); END; END $$;
          SELECT 'admission:'||(to_jsonb(value))::text FROM admission_probe; ROLLBACK;"""
        return self.tagged(sql)[0]

    @contextmanager
    def holding(self,kind='journal'):
        identity=self.f.operation if kind=='journal' else self.f.evidence
        environment=self.lab.environment()
        environment['PGPASSFILE']=str(self.db.directory/'owner.pgpass')
        process=subprocess.Popen([str(self.lab.pg_bin/'psql.exe'),'-X','-w','-v','ON_ERROR_STOP=1',
            '-h','127.0.0.1','-p',str(self.lab.port),'-U',self.db.owner,'-d',self.db.name,'-At'],
            stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=subprocess.PIPE,text=True,
            encoding='utf-8',env=environment,creationflags=NO_WINDOW)
        lines=queue.Queue()
        def read_lines():
            for line in process.stdout: lines.put(line.strip())
            lines.put(None)
        reader=threading.Thread(target=read_lines,daemon=True); reader.start()
        try:
            process.stdin.write(f"BEGIN; SELECT rc_comp_{kind}_lock_scope('{identity}'); SELECT 'admission_ready';\n")
            process.stdin.flush()
            while True:
                line=lines.get(timeout=15)
                if line=='admission_ready': break
                if line is None:
                    raise RuntimeError('Admission lock holder failed: '+process.stderr.read())
            yield
        finally:
            if process.poll() is None:
                try:
                    process.stdin.write('ROLLBACK;\\q\n'); process.stdin.flush()
                    process.wait(timeout=10)
                except (BrokenPipeError,subprocess.TimeoutExpired):
                    process.kill(); process.wait(timeout=5)
            process.stdin.close(); process.stdout.close(); process.stderr.close(); reader.join(timeout=2)

    def hierarchy(self):
        site,building,room=uid(),uid(),uid()
        self.lab.sql(self.db,f"""INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES('{site}','{self.f.house}','{self.f.customer}','Site');
          INSERT INTO inventory_building(id,systemhaus_id,customer_id,site_id,name) VALUES('{building}','{self.f.house}','{self.f.customer}','{site}','Building');
          INSERT INTO inventory_room(id,systemhaus_id,customer_id,building_id,name) VALUES('{room}','{self.f.house}','{self.f.customer}','{building}','Room');
          UPDATE inventory_rack SET room_id='{room}' WHERE id='{self.f.rack}';""")
        return site,building,room

    def reduction(self):
        return "DELETE FROM component_source WHERE section IN ('afterGroups','afterPorts','afterConnections','afterConnectionEndpoints');"+\
            f"UPDATE operation SET result_json=jsonb_set(result_json,'{{result,removedIds}}','[\"{self.f.port}\"]'::jsonb) WHERE request_id='{self.f.request}';"

    def test_01_native_lock_count_is_deduplicated_across_payload_and_anchors(self):
        self.native()
        self.assertEqual(self.tagged('BEGIN;'+self.query(f"to_jsonb(rc_comp_journal_lock_scope('{self.f.operation}'))")+'ROLLBACK;'),[10])

    def test_02_native_locks_all_nine_table_types_and_releases_after_rollback(self):
        site,building,room=self.hierarchy(); self.native()
        keys=(('inventory_site',site,None),('inventory_building',building,None),('inventory_room',room,None),
              ('inventory_rack',self.f.rack,None),('inventory_device',self.f.external,None),
              ('inventory_port_group',self.f.ext_group,None),('inventory_port',self.f.ext_port,None),
              ('inventory_connection',self.f.connection,None),('inventory_connection_endpoint',self.f.connection,1))
        with self.holding(): results=[self.probe(*key) for key in keys]
        self.assertEqual(results,['blocked']*9)
        self.assertEqual(self.probe('inventory_port',self.f.port),'available')

    def test_03_native_locks_new_current_members_then_validator_rejects_extra(self):
        self.native(); sibling=uid(); self.lab.sql(self.db,self.s.device(sibling,self.f.rack,2))
        with self.holding(): locked=self.probe('inventory_device',sibling)
        valid=self.tagged(self.query(f"to_jsonb(rc_comp_journal_scope_current_valid('{self.f.operation}',false))"))[0]
        self.assertEqual((locked,valid),('blocked',False))

    def test_04_native_missing_stored_cable_is_expected_absence_not_lock_failure(self):
        self.native(f"DELETE FROM inventory_connection WHERE id='{self.f.connection}';",'connections.disconnect',self.f.connection)
        self.assertEqual(self.tagged('BEGIN;'+self.query(f"to_jsonb(rc_comp_journal_lock_scope('{self.f.operation}'))")+'ROLLBACK;'),[7])

    def test_05_native_reservations_exclude_unchanged_contextual_remote_port(self):
        self.reserve(self.f.port,self.f.ext_port); self.native()
        rows=self.reserved(); self.assertEqual([r['port_id'] for r in rows],[self.f.port])
        self.assertTrue(rows[0]['current_reserved']); self.assertTrue(rows[0]['target_reserved'])
        self.assertNotEqual(rows[0]['current_sha256'],rows[0]['target_sha256'])

    def test_06_native_deleted_cable_requires_both_reserved_endpoints(self):
        self.reserve(self.f.port,self.f.ext_port)
        self.native(f"DELETE FROM inventory_connection WHERE id='{self.f.connection}';",'connections.disconnect',self.f.connection)
        rows=self.reserved(); self.assertEqual([r['port_id'] for r in rows],sorted((self.f.port,self.f.ext_port)))
        self.assertTrue(all(r['current_exists'] and r['target_exists'] and r['current_sha256']==r['target_sha256'] for r in rows))

    def test_07_native_absent_port_to_restore_reserved_has_explicit_absence(self):
        self.reserve(self.f.port)
        action=f"DELETE FROM inventory_connection WHERE id='{self.f.connection}'; DELETE FROM inventory_port WHERE id='{self.f.port}'; DELETE FROM inventory_port_group WHERE id='{self.f.group}';"
        self.native(action,'device.editPortGroups')
        rows=self.reserved(); self.assertEqual(len(rows),1)
        self.assertEqual({k:rows[0][k] for k in ('port_id','current_exists','target_exists','current_reserved','target_reserved','current_sha256')},
                         {'port_id':self.f.port,'current_exists':False,'target_exists':True,'current_reserved':False,'target_reserved':True,'current_sha256':None})
        self.assertEqual(len(rows[0]['target_sha256']),64)
        self.assertEqual(self.reserved(after=True),[])

    def test_08_native_noop_reserved_ports_require_no_blanket_ack(self):
        self.reserve(self.f.port,self.f.ext_port); self.native(self.j.update_port(''))
        self.assertEqual(self.reserved(),[])

    def test_09_native_reconnect_unions_old_kept_new_reserved_endpoints(self):
        device,group,port=uid(),uid(),uid()
        self.lab.sql(self.db,self.s.device(device,self.f.rack,2)+self.s.ports(device,group,port))
        self.reserve(self.f.port,self.f.ext_port,port)
        self.native(f"UPDATE inventory_connection_endpoint SET port_id='{port}' WHERE connection_id='{self.f.connection}' AND ordinal=1;",'connections.reconnect',self.f.connection)
        self.assertEqual([r['port_id'] for r in self.reserved()],sorted((self.f.port,self.f.ext_port,port)))

    def test_10_native_hashes_are_native_row_sha_and_distinguish_null_from_zero(self):
        self.reserve(self.f.port)
        self.native(f"UPDATE inventory_port SET watts=0 WHERE id='{self.f.port}';")
        fn=f"rc_comp_journal_reserved_candidates('{self.f.operation}',false)"
        q=self.query(f"jsonb_build_object('current',(SELECT current_sha256=encode(sha256(convert_to(to_jsonb(p)::text,'UTF8')),'hex') FROM {fn} r JOIN inventory_port p ON p.id=r.port_id),'different',(SELECT current_sha256<>target_sha256 FROM {fn}))")
        self.assertEqual(self.tagged(q),[{'current':True,'different':True}])

    def test_11_native_lock_keeps_same_uuid_bits_in_distinct_types(self):
        shared=uid()
        self.lab.sql(self.db,self.s.device(shared,self.f.rack,2)+f"INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,sort_order) VALUES('{shared}','{self.f.house}','{self.f.customer}','{shared}','rj45',0);")
        self.native(f"UPDATE inventory_device SET name='Changed' WHERE id='{shared}';",'device.update',shared)
        with self.holding(): result=(self.probe('inventory_device',shared),self.probe('inventory_port_group',shared))
        self.assertEqual(result,('blocked','blocked'))

    def test_12_group_target_replaces_only_proven_keys_and_preserves_extras(self):
        mutation="UPDATE component_source SET row_data=jsonb_set(row_data,'{name}','\"After name\"') WHERE section='afterGroups';"
        self.group(mutation)
        extra=uid(); self.lab.sql(self.db,f"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order) VALUES('{extra}','{self.f.house}','{self.f.customer}','{self.f.device}','{self.f.group}','rj45',2,1);")
        before=self.target('inventory_port_group',False,'id',self.f.group); after=self.target('inventory_port_group',True,'id',self.f.group)
        ports=self.target('inventory_port',False,'device_id',self.f.device)
        q=self.query(f"jsonb_build_object('before',(SELECT row_data->>'name' FROM {before}),'after',(SELECT row_data->>'name' FROM {after}),'ports',(SELECT count(*) FROM {ports}))")
        self.assertEqual(self.tagged(q),[{'before':'LAN','after':'After name','ports':2}])

    def test_13_group_target_does_not_restore_device_or_remote_anchor_history(self):
        self.group(); self.lab.sql(self.db,f"UPDATE inventory_device SET name='Current remote' WHERE id='{self.f.external}'; UPDATE inventory_port SET label='Current remote port' WHERE id='{self.f.ext_port}';")
        devices=self.target('inventory_device',False,'id',self.f.external); ports=self.target('inventory_port',False,'id',self.f.ext_port)
        q=self.query(f"jsonb_build_object('device',(SELECT row_data->>'name' FROM {devices}),'port',(SELECT row_data->>'label' FROM {ports}))")
        self.assertEqual(self.tagged(q),[{'device':'Current remote','port':'Current remote port'}])

    def test_14_group_target_projects_deleted_rows_endpoints_and_utc_without_dml(self):
        live=f"DELETE FROM inventory_connection WHERE id='{self.f.connection}'; DELETE FROM inventory_port WHERE id='{self.f.port}'; DELETE FROM inventory_port_group WHERE id='{self.f.group}';"
        self.group(self.reduction(),live)
        eps=self.target('inventory_connection_endpoint',False,'connection_id',self.f.connection,1)
        cable=self.target('inventory_connection',False,'id',self.f.connection)
        after=self.target('inventory_port',True,'id',self.f.port)
        q=self.query(f"jsonb_build_object('endpoint',(SELECT (row_data->>'port_id')::uuid FROM {eps}),'sameDate',(SELECT row_data->>'created_at' FROM {cable})=(SELECT row_data->>'created_at' FROM inventory_compensation_group_row WHERE evidence_id='{self.f.evidence}' AND section='beforeConnections'),'after',(SELECT count(*) FROM {after}),'liveCable',(SELECT count(*) FROM inventory_connection WHERE id='{self.f.connection}'))")
        self.assertEqual(self.tagged("SET timezone='Pacific/Honolulu';"+q),[{'endpoint':self.f.ext_port,'sameDate':True,'after':0,'liveCable':0}])

    def test_15_group_locks_scope_ancestors_remote_and_both_endpoint_rows(self):
        site,building,room=self.hierarchy(); self.group()
        keys=(('inventory_site',site,None),('inventory_building',building,None),('inventory_room',room,None),
              ('inventory_rack',self.f.rack,None),('inventory_device',self.f.external,None),('inventory_port_group',self.f.ext_group,None),
              ('inventory_port',self.f.ext_port,None),('inventory_connection',self.f.connection,None),('inventory_connection_endpoint',self.f.connection,1))
        with self.holding('group'): results=[self.probe(*key) for key in keys]
        self.assertEqual(results,['blocked']*9)

    def test_16_group_lock_includes_new_current_cable_and_leaves_other_customer_available(self):
        self.group(); port,remote,cable,customer,rack=uid(),uid(),uid(),uid(),uid()
        h,c=self.f.house,self.f.customer
        self.lab.sql(self.db,f"""BEGIN; INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order) VALUES('{port}','{h}','{c}','{self.f.device}','{self.f.group}','rj45',2,1),('{remote}','{h}','{c}','{self.f.external}','{self.f.ext_group}','rj45',2,1);
          INSERT INTO inventory_connection(id,systemhaus_id,customer_id) VALUES('{cable}','{h}','{c}');
          INSERT INTO inventory_connection_endpoint VALUES('{h}','{c}','{cable}',0,'{port}'),('{h}','{c}','{cable}',1,'{remote}');
          INSERT INTO customer(id,systemhaus_id,name) VALUES('{customer}','{h}','Other');
          INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,size_u) VALUES('{rack}','{h}','{customer}','Other',42); COMMIT;""")
        with self.holding('group'): result=(self.probe('inventory_connection',cable),self.probe('inventory_rack',rack))
        self.assertEqual(result,('blocked','available'))

    def test_17_group_reservations_include_absent_restore_and_remote_cable_end(self):
        self.reserve(self.f.port,self.f.ext_port)
        live=f"DELETE FROM inventory_connection WHERE id='{self.f.connection}'; DELETE FROM inventory_port WHERE id='{self.f.port}'; DELETE FROM inventory_port_group WHERE id='{self.f.group}';"
        self.group(self.reduction(),live)
        rows={r['port_id']:r for r in self.reserved('group')}
        self.assertEqual(set(rows),{self.f.port,self.f.ext_port})
        self.assertEqual((rows[self.f.port]['current_exists'],rows[self.f.port]['target_exists']),(False,True))
        self.assertEqual((rows[self.f.ext_port]['current_exists'],rows[self.f.ext_port]['target_exists']),(True,True))

    def test_18_group_group_name_change_does_not_ack_all_contextual_reservations(self):
        self.reserve(self.f.port,self.f.ext_port)
        self.group("UPDATE component_source SET row_data=jsonb_set(row_data,'{name}','\"Changed group\"') WHERE section='afterGroups';")
        self.assertEqual(self.reserved('group'),[])

    def test_19_closed_filters_missing_sources_and_null_direction_reject(self):
        self.group()
        bad=(self.target('inventory_port; DROP TABLE inventory_port'),self.target('inventory_port',False,'properties',self.f.port),
             self.target('inventory_connection_endpoint',False,'connection_id',self.f.connection,3),
             f"rc_comp_group_target_rows('{self.f.evidence}',NULL,'inventory_port')",
             f"rc_comp_journal_reserved_candidates('{self.f.operation}',NULL)",
             f"rc_comp_group_reserved_candidates('{self.f.evidence}',NULL)")
        for relation in bad:
            with self.subTest(relation=relation):
                sql=f"""BEGIN; CREATE TEMP TABLE admission_outcome(value text) ON COMMIT DROP;
                  DO $$ BEGIN BEGIN PERFORM 1 FROM {relation}; INSERT INTO admission_outcome VALUES('accepted');
                    EXCEPTION WHEN check_violation THEN INSERT INTO admission_outcome VALUES('rejected'); END; END $$;
                  SELECT 'admission:'||(to_jsonb(value))::text FROM admission_outcome; ROLLBACK;"""
                self.assertEqual(self.tagged(sql),['rejected'])
        for kind in ('journal','group'):
            with self.subTest(missing=kind):
                sql=f"""BEGIN; CREATE TEMP TABLE admission_outcome(value text) ON COMMIT DROP;
                  DO $$ BEGIN BEGIN PERFORM rc_comp_{kind}_lock_scope('{uid()}'); INSERT INTO admission_outcome VALUES('accepted');
                    EXCEPTION WHEN check_violation THEN INSERT INTO admission_outcome VALUES('rejected'); END; END $$;
                  SELECT 'admission:'||(to_jsonb(value))::text FROM admission_outcome; ROLLBACK;"""
                self.assertEqual(self.tagged(sql),['rejected'])

    def test_20_native_reserved_rows_above_group_limit_are_streamed_as_sql_rows(self):
        h,c,rack=self.f.house,self.f.customer,self.f.rack
        self.reserve(self.f.port)
        # Representable hierarchy: 98 devices fit in 1000U; each of the 96 new
        # devices has one group of exactly 96 ports. The initial reserved port
        # makes 9217; the initial remote port remains unreserved. This models a
        # rack deletion rather than exceeding the ordinary ports.update limit.
        self.lab.sql(self.db,f"""UPDATE inventory_rack SET size_u=1000 WHERE id='{rack}';
          INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order)
            SELECT md5('{c}:device:'||n::text)::uuid,'{h}','{c}','rackEquipment','{rack}','Device '||n::text,1,n+1
            FROM generate_series(1,96)n;
          INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order)
            SELECT md5('{c}:group:'||n::text)::uuid,'{h}','{c}',md5('{c}:device:'||n::text)::uuid,'rj45','LAN','',0
            FROM generate_series(1,96)n;
          INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,status)
            SELECT md5('{c}:port:'||d::text||':'||p::text)::uuid,'{h}','{c}',
              md5('{c}:device:'||d::text)::uuid,md5('{c}:group:'||d::text)::uuid,'rj45',p,p-1,'reserved'
            FROM generate_series(1,96)d CROSS JOIN generate_series(1,96)p;""")
        action=f"""DELETE FROM inventory_connection WHERE id='{self.f.connection}';
          DELETE FROM inventory_port WHERE device_id IN (SELECT id FROM inventory_device WHERE rack_id='{rack}');
          DELETE FROM inventory_port_group WHERE device_id IN (SELECT id FROM inventory_device WHERE rack_id='{rack}');
          DELETE FROM inventory_device WHERE rack_id='{rack}'; DELETE FROM inventory_rack WHERE id='{rack}';"""
        self.native(action,'rack.delete',rack)
        relation=f"rc_comp_journal_reserved_candidates('{self.f.operation}',false)"
        self.assertEqual(self.tagged(self.query(f"jsonb_build_object('count',(SELECT count(*) FROM {relation}),'unique',(SELECT count(DISTINCT port_id) FROM {relation}))")),[{'count':9217,'unique':9217}])
