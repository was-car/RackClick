"""Native PG17 component checks, with an injected pg_support.Lab and frozen48 DLL.

No HTTP server, real accounts, existing cluster, inverse, authority or global-root
proof. SQL fixtures use real inventory/audit/operation rows in a new database.
The coordinator owns lab startup/shutdown and records RED/GREEN independently:
    GroupEvidenceRowsComponent.lab = running_lab
    GroupEvidenceRowsComponent.bootstrap_dll = Path(frozen48_dll)
    unittest.defaultTestLoader.loadTestsFromTestCase(GroupEvidenceRowsComponent)
Toolchain may belong to ROOT even when this source lives in a separate worktree.
Research reused: PostgreSQL17 JSON functions (jsonb_populate_record/to_jsonb),
binary-string sha256, and CREATE CONSTRAINT TRIGGER; no dependency or extension.
"""
from __future__ import annotations
import copy
import json
from pathlib import Path
import secrets
import unittest
import uuid

import pg_support as pg
from pg_support import literal


SERVER = Path(__file__).resolve().parents[1]
SECTIONS = ('beforeGroups', 'afterGroups', 'beforePorts', 'afterPorts',
            'beforeConnections', 'afterConnections', 'beforeConnectionEndpoints',
            'afterConnectionEndpoints', 'deviceAnchor', 'externalPortAnchors',
            'externalGroupAnchors', 'externalDeviceAnchors')


def uid():
    return str(uuid.uuid4())


class GroupEvidenceRowsComponent(unittest.TestCase):
    lab: pg.Lab
    bootstrap_dll: Path

    @classmethod
    def setUpClass(cls):
        if not hasattr(cls, 'lab') or not hasattr(cls, 'bootstrap_dll'):
            raise RuntimeError('Runner must inject .lab and explicit frozen48 .bootstrap_dll')
        cls.db = cls.lab.create_database('group-evidence-rows-component')
        boot = cls.lab.bootstrap(cls.db, 'group-rows-component', secrets.token_urlsafe(32),
                                 dll=cls.bootstrap_dll)
        if boot.returncode:
            (cls.db.directory / 'private-bootstrap-error.log').write_text(
                boot.stdout + boot.stderr, encoding='utf-8')
            raise RuntimeError('Frozen48 bootstrap failed; details remain in private lab')
        for name in ('compensation-evidence-v2.sql', 'compensation-group-rows-v2.sql'):
            cls.lab.sql(cls.db, (SERVER / 'database/components' / name).read_text(encoding='utf-8'))
        cls.house = cls.lab.sql(cls.db, 'SELECT id FROM systemhaus')
        cls.actor = cls.lab.sql(cls.db, 'SELECT id FROM app_user ORDER BY username LIMIT 1')

    def setUp(self):
        self.customer, self.rack, self.device, self.external = (uid() for _ in range(4))
        self.group, self.ext_group, self.port, self.ext_port, self.connection = (uid() for _ in range(5))
        self.evidence, self.operation, self.request = (uid() for _ in range(3))
        self.other_actor = uid()
        h, c, r, d, x, g, eg, p, ep, cn = map(literal, (self.house, self.customer, self.rack,
            self.device, self.external, self.group, self.ext_group, self.port, self.ext_port, self.connection))
        self.lab.sql(self.db, f"""
            BEGIN; SET LOCAL timezone='UTC';
            INSERT INTO app_user(id,systemhaus_id,username,password_hash,active)
              VALUES('{self.other_actor}',{h},'synthetic-{self.other_actor}','unused-component-value',false);
            INSERT INTO customer(id,systemhaus_id,name,revision) VALUES({c},{h},'Synthetic component',2);
            INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,size_u)
              VALUES({r},{h},{c},'Synthetic rack',42);
            INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order)
              VALUES({d},{h},{c},'rackEquipment',{r},'Local',1,0),
                    ({x},{h},{c},'rackEquipment',{r},'External',1,1);
            INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order)
              VALUES({g},{h},{c},{d},'rj45','LAN','',0),({eg},{h},{c},{x},'rj45','Remote','',0);
            INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order)
              VALUES({p},{h},{c},{d},{g},'rj45',1,0),({ep},{h},{c},{x},{eg},'rj45',1,0);
            INSERT INTO inventory_connection(id,systemhaus_id,customer_id,note,created_at)
              VALUES({cn},{h},{c},'Synthetic cable','2026-11-18T00:00:00Z');
            INSERT INTO inventory_connection_endpoint(systemhaus_id,customer_id,connection_id,ordinal,port_id)
              VALUES({h},{c},{cn},0,{p}),({h},{c},{cn},1,{ep}); COMMIT;
        """)
        self.rows = json.loads(self.lab.sql(self.db, f"""
            SET timezone='UTC';
            SELECT jsonb_build_object('group',(SELECT to_jsonb(t) FROM inventory_port_group t WHERE id={g}),
              'port',(SELECT to_jsonb(t) FROM inventory_port t WHERE id={p}),
              'connection',(SELECT to_jsonb(t) FROM inventory_connection t WHERE id={cn}),
              'endpoint',(SELECT to_jsonb(t) FROM inventory_connection_endpoint t WHERE connection_id={cn} AND ordinal=0),
              'device',(SELECT to_jsonb(t) FROM inventory_device t WHERE id={d}));
        """).splitlines()[-1])

    def document_sql(self, source_mutation=''):
        """A complete12-section storage fixture; root integrity belongs to C# tests."""
        h, c, a, d, x, g, eg, p, ep, cn, ev, op, rq = map(literal, (self.house,
            self.customer, self.actor, self.device, self.external, self.group, self.ext_group,
            self.port, self.ext_port, self.connection, self.evidence, self.operation, self.request))
        sections = ','.join('(' + literal(s) + ')' for s in SECTIONS)
        return f"""
            SET LOCAL timezone='UTC';
            INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
            VALUES({op},{h},{a},{rq},'inventory.device.editPortGroups',{d},
              jsonb_build_object('customerId',{c}::uuid,'revision',1,'data','{{}}'::jsonb),
              jsonb_build_object('customerId',{c}::uuid,'revision',2,'data','{{}}'::jsonb));
            INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
            VALUES({h},{a},{rq},repeat('A',64),jsonb_build_object('customerId',{c}::uuid,
              'revision',2,'requestId',{rq}::uuid,'operationId',{op}::uuid,
              'result',jsonb_build_object('resourceId',{d}::uuid,'createdIds','[]'::jsonb,'removedIds','[]'::jsonb)));
            CREATE TEMP TABLE component_source(section text,row_index integer,row_data jsonb) ON COMMIT DROP;
            INSERT INTO component_source
              SELECT s,0,to_jsonb(t) FROM inventory_port_group t CROSS JOIN (VALUES('beforeGroups'),('afterGroups')) v(s) WHERE id={g}
              UNION ALL SELECT s,0,to_jsonb(t) FROM inventory_port t CROSS JOIN (VALUES('beforePorts'),('afterPorts')) v(s) WHERE id={p}
              UNION ALL SELECT s,0,to_jsonb(t) FROM inventory_connection t CROSS JOIN (VALUES('beforeConnections'),('afterConnections')) v(s) WHERE id={cn}
              UNION ALL SELECT s,ordinal,to_jsonb(t) FROM inventory_connection_endpoint t CROSS JOIN (VALUES('beforeConnectionEndpoints'),('afterConnectionEndpoints')) v(s) WHERE connection_id={cn}
              UNION ALL SELECT 'deviceAnchor',0,to_jsonb(t) FROM inventory_device t WHERE id={d}
              UNION ALL SELECT 'externalPortAnchors',0,to_jsonb(t) FROM inventory_port t WHERE id={ep}
              UNION ALL SELECT 'externalGroupAnchors',0,to_jsonb(t) FROM inventory_port_group t WHERE id={eg}
              UNION ALL SELECT 'externalDeviceAnchors',0,to_jsonb(t) FROM inventory_device t WHERE id={x};
            {source_mutation}
            INSERT INTO inventory_compensation_group_row
              SELECT {ev},section,row_index,coalesce(row_data->>'id',row_data->>'connection_id')::uuid,
                CASE WHEN section IN ('beforeConnectionEndpoints','afterConnectionEndpoints') THEN (row_data->>'ordinal')::smallint ELSE -1 END,
                row_data,octet_length(convert_to(row_data::text,'UTF8')),
                ((octet_length(convert_to(row_data::text,'UTF8'))+65535)/65536)::integer FROM component_source;
            INSERT INTO inventory_compensation_group_row_part
              SELECT evidence_id,section,row_index,n,substring(convert_to(row_data::text,'UTF8'),n*65536+1,65536)
              FROM inventory_compensation_group_row CROSS JOIN LATERAL generate_series(0,row_part_count-1) n WHERE evidence_id={ev};
            CREATE TEMP TABLE component_sections ON COMMIT DROP AS
              SELECT s.section,count(r.row_index)::integer AS row_count,
                convert_to('['||coalesce(string_agg(r.row_data::text,',' ORDER BY r.row_index),'')||']','UTF8') AS bytes
              FROM (VALUES {sections}) s(section) LEFT JOIN component_source r USING(section) GROUP BY s.section;
            INSERT INTO inventory_compensation_evidence_manifest
              SELECT {ev},section,{h},{c},{a},{op},{rq},jsonb_build_object(
                'evidenceId',{ev}::uuid,'systemhausId',{h}::uuid,'customerId',{c}::uuid,'actorId',{a}::uuid,
                'sourceOperationId',{op}::uuid,'sourceRequestId',{rq}::uuid,'resourceId',{d}::uuid,
                'sourceCommand','device.editPortGroups','rowSchemaProfile','inventory48','beforeRevision',1,'afterRevision',2,
                'sourceResultSha256',(SELECT encode(sha256(convert_to(result_json::text,'UTF8')),'hex') FROM operation WHERE request_id={rq}),
                'section',section,'rowCount',row_count),octet_length(bytes),(octet_length(bytes)+65535)/65536,repeat('0',64)
              FROM component_sections;
            INSERT INTO inventory_compensation_evidence_part
              SELECT {ev},section,n,b,encode(sha256(b),'hex') FROM component_sections
              CROSS JOIN LATERAL generate_series(0,(octet_length(bytes)-1)/65536) n
              CROSS JOIN LATERAL (SELECT substring(bytes,n*65536+1,65536) b) part;
            INSERT INTO inventory_compensation_group_document
              (evidence_id,systemhaus_id,customer_id,actor_id,resource_id,source_operation_id,source_request_id,
               source_command,row_schema_profile,before_revision,after_revision,source_result_sha256,root_sha256,capture_kind)
              SELECT {ev},{h},{c},{a},{d},{op},{rq},'device.editPortGroups','inventory48',1,2,
                encode(sha256(convert_to(result_json::text,'UTF8')),'hex'),repeat('0',64),'original'
              FROM operation WHERE request_id={rq};
        """

    def scalar(self, sql):
        return self.lab.sql(self.db, sql).splitlines()[-1]

    def row_valid(self, section, row):
        return self.scalar('SET timezone=\'UTC\'; SELECT rc_comp_group_row_valid(' +
            ','.join(map(literal, (section, json.dumps(row), self.house, self.customer, self.device))) + ');') == 't'

    def storage_valid(self, mutation=''):
        output = self.lab.sql(self.db, 'BEGIN;' + self.document_sql() + mutation +
            f'SELECT rc_comp_group_storage_valid({literal(self.evidence)}); ROLLBACK;')
        return [x for x in output.splitlines() if x in ('t', 'f')][-1] == 't'

    def trigger_outcome(self, mutation):
        output = self.lab.sql(self.db, 'BEGIN;' + self.document_sql() + mutation + """
            CREATE TEMP TABLE component_outcome(value text) ON COMMIT DROP;
            DO $$ BEGIN
              BEGIN SET CONSTRAINTS ALL IMMEDIATE;
                INSERT INTO component_outcome VALUES('accepted');
              EXCEPTION WHEN check_violation THEN INSERT INTO component_outcome VALUES('23514'); END;
            END $$; SELECT value FROM component_outcome; ROLLBACK;
        """)
        return [x for x in output.splitlines() if x in ('accepted', '23514')][-1]

    def sealed_append_outcome(self, mutation, same_transaction=False):
        setup='BEGIN;' + self.document_sql()
        if same_transaction:
            setup+='SET CONSTRAINTS ALL IMMEDIATE;'
        else:
            self.lab.sql(self.db, setup+'COMMIT;')
            setup='BEGIN;'
        output=self.lab.sql(self.db, setup+f"""
            CREATE TEMP TABLE component_outcome(value text) ON COMMIT DROP;
            DO $$ BEGIN BEGIN {mutation} SET CONSTRAINTS ALL IMMEDIATE;
              INSERT INTO component_outcome VALUES('accepted');
              EXCEPTION WHEN check_violation THEN INSERT INTO component_outcome VALUES('23514'); END; END $$;
            SELECT value FROM component_outcome; ROLLBACK;""")
        return [x for x in output.splitlines() if x in ('accepted','23514')][-1]

    def test_01_complete_twelve_sections_commit_and_reopen(self):
        self.lab.sql(self.db, 'BEGIN;' + self.document_sql() + 'COMMIT;')
        self.assertEqual(self.scalar(f'SELECT rc_comp_group_storage_valid({literal(self.evidence)});'), 't')
        self.assertEqual(self.scalar(f'SELECT count(*) FROM inventory_compensation_evidence_manifest WHERE evidence_id={literal(self.evidence)};'), '12')

    def test_02_unknown_and_missing_columns_are_rejected(self):
        for section, key in [('beforeGroups', 'group'), ('beforePorts', 'port'),
                             ('beforeConnections', 'connection'), ('beforeConnectionEndpoints', 'endpoint'), ('deviceAnchor', 'device')]:
            for change in ('unknown', 'missing'):
                row = copy.deepcopy(self.rows[key])
                if change == 'unknown':
                    row['future_column'] = 'unrecognized'
                else:
                    del row[next(iter(row))]
                with self.subTest(section=section, change=change):
                    self.assertFalse(self.row_valid(section, row))

    def test_03_null_type_and_normalized_values_are_rejected(self):
        for value in (None,[],42,'object-shaped text is not an object'):
            with self.subTest(shape=value): self.assertFalse(self.row_valid('beforePorts', value))
        for section, key, field, value in [
            ('beforeGroups','group','name',None),('beforeGroups','group','sort_order','0'),
            ('beforeGroups','group','type','rj45_poe'),('beforeGroups','group','sort_order',-1),
            ('beforePorts','port','poe','false'),('beforePorts','port','gn',0),
            ('beforePorts','port','connector_family','sfp'),('beforePorts','port','status','connected'),
            ('beforePorts','port','face','side'),('beforePorts','port','power_role','outlet'),
            ('beforePorts','port','watts',91),('beforePorts','port','color','#bad'),
            ('beforePorts','port','properties',[]),('beforePorts','port','label',None),
            ('beforeConnections','connection','patch','unknown'),('beforeConnections','connection','created_at',123),
            ('beforeConnections','connection','created_at','2026-11-18T01:00:00+01:00'),
            ('beforeConnections','connection','created_at','invalid'),
            ('beforeConnectionEndpoints','endpoint','ordinal',2),('deviceAnchor','device','name',' '),
            ('deviceAnchor','device','name','x'*101),('deviceAnchor','device','size_u',0),
            ('deviceAnchor','device','hardware_profile_revision','invented'),
            ('deviceAnchor','device','mount_parent_id',self.device),('deviceAnchor','device','poe_budget',1000000)]:
            row = copy.deepcopy(self.rows[key]); row[field] = value
            with self.subTest(section=section, field=field, value=value):
                self.assertFalse(self.row_valid(section, row))

    def test_04_scope_locality_canonical_uuid_and_closed_section_are_rejected(self):
        for section, key, field, value in [
            ('beforeGroups','group','systemhaus_id',uid()),('beforePorts','port','customer_id',uid()),
            ('beforeGroups','group','device_id',self.external),('externalGroupAnchors','group','device_id',self.device),
            ('externalPortAnchors','port','device_id',self.device),('externalDeviceAnchors','device','id',self.device),
            ('deviceAnchor','device','id',self.external),('beforePorts','port','id',str(uuid.UUID(int=0))),
            ('beforePorts','port','id',self.port.upper())]:
            row = copy.deepcopy(self.rows[key]); row[field] = value
            with self.subTest(section=section, field=field):
                self.assertFalse(self.row_valid(section, row))
        self.assertFalse(self.row_valid('unknown', self.rows['group']))

    def test_05_valid_rows_preserve_alias_nulls_unicode_and_utc(self):
        for section, key in [('beforeGroups','group'),('beforePorts','port'),('beforeConnections','connection'),
                             ('beforeConnectionEndpoints','endpoint'),('deviceAnchor','device')]:
            self.assertTrue(self.row_valid(section, self.rows[key]), section)
        row = copy.deepcopy(self.rows['port']); row.update(type='rj45_poe',poe=False,label=' ä😀 ',watts=None,color=None)
        self.assertTrue(self.row_valid('beforePorts', row))
        row = copy.deepcopy(self.rows['device']); row['name'] = ' '+'😀'*100+' '
        self.assertTrue(self.row_valid('deviceAnchor', row))

    def test_06_header_result_and_audit_bindings_are_rejected(self):
        ev, op, rq = map(literal, (self.evidence,self.operation,self.request))
        changes = [
            f"UPDATE inventory_compensation_group_document SET source_result_sha256=repeat('f',64) WHERE evidence_id={ev};",
            f"UPDATE audit_event SET action='inventory.port.update' WHERE id={op};",
            f"UPDATE audit_event SET resource_id='{uid()}' WHERE id={op};",
            f"UPDATE audit_event SET request_id='{uid()}' WHERE id={op};",
            f"UPDATE audit_event SET actor_id='{self.other_actor}' WHERE id={op};",
            f"UPDATE audit_event SET before_json=jsonb_set(before_json,'{{revision}}','2') WHERE id={op};",
            f"UPDATE audit_event SET after_json=jsonb_set(after_json,'{{customerId}}',to_jsonb('{uid()}'::text)) WHERE id={op};",
            f"UPDATE operation SET result_json=jsonb_set(result_json,'{{operationId}}',to_jsonb('{uid()}'::text)) WHERE request_id={rq};",
            f"UPDATE operation SET result_json=jsonb_set(result_json,'{{result,resourceId}}',to_jsonb('{uid()}'::text)) WHERE request_id={rq};"]
        for index, change in enumerate(changes):
            # Rebind the digest for the two result-envelope mutations: these must
            # fail identity checks even when the hash itself is current.
            if index>=7:
                change+=f"""UPDATE inventory_compensation_group_document SET source_result_sha256=
                    (SELECT encode(sha256(convert_to(result_json::text,'UTF8')),'hex') FROM operation WHERE request_id={rq}) WHERE evidence_id={ev};
                    UPDATE inventory_compensation_evidence_manifest SET context_json=jsonb_set(context_json,'{{sourceResultSha256}}',
                      to_jsonb((SELECT source_result_sha256 FROM inventory_compensation_group_document WHERE evidence_id={ev}))) WHERE evidence_id={ev};"""
            with self.subTest(binding=index): self.assertFalse(self.storage_valid(change))

    def test_07_context_count_and_complete_sections_are_rejected(self):
        ev=literal(self.evidence)
        for change in [
            f"DELETE FROM inventory_compensation_evidence_manifest WHERE evidence_id={ev} AND section='afterPorts';",
            f"UPDATE inventory_compensation_evidence_manifest SET context_json=jsonb_set(context_json,'{{rowCount}}','0') WHERE evidence_id={ev} AND section='beforePorts';",
            f"UPDATE inventory_compensation_evidence_manifest SET context_json=context_json||'{{\"unknown\":1}}' WHERE evidence_id={ev} AND section='beforePorts';",
            f"UPDATE inventory_compensation_evidence_manifest SET context_json=jsonb_set(context_json,'{{resourceId}}',to_jsonb('{uid()}'::text)) WHERE evidence_id={ev} AND section='beforePorts';",
            f"UPDATE inventory_compensation_evidence_manifest SET actor_id='{uid()}' WHERE evidence_id={ev} AND section='beforePorts';",
            f"DELETE FROM inventory_compensation_group_row WHERE evidence_id={ev} AND section='deviceAnchor';"]:
            with self.subTest(change=change): self.assertFalse(self.storage_valid(change))

    def test_08_row_indices_identity_ordinal_and_counts_are_rejected(self):
        ev=literal(self.evidence)
        for change in [
            f"UPDATE inventory_compensation_group_row SET row_index=2 WHERE evidence_id={ev} AND section='beforePorts';",
            f"UPDATE inventory_compensation_group_row SET row_id='{uid()}' WHERE evidence_id={ev} AND section='beforePorts';",
            f"UPDATE inventory_compensation_group_row SET row_ordinal=0 WHERE evidence_id={ev} AND section='beforePorts';",
            f"UPDATE inventory_compensation_group_row SET row_ordinal=-1 WHERE evidence_id={ev} AND section='beforeConnectionEndpoints' AND row_index=0;",
            f"UPDATE inventory_compensation_group_row SET row_byte_length=row_byte_length+1 WHERE evidence_id={ev} AND section='beforePorts';",
            f"UPDATE inventory_compensation_group_row SET row_part_count=2 WHERE evidence_id={ev} AND section='beforePorts';",
            f"UPDATE inventory_compensation_group_row SET row_data=row_data||'{{\"unexpected\":1}}' WHERE evidence_id={ev} AND section='beforePorts';"]:
            with self.subTest(change=change): self.assertFalse(self.storage_valid(change))

    def test_09_exact_source_bytes_and_part_sequence_are_rejected(self):
        ev=literal(self.evidence)
        for change in [
            f"UPDATE inventory_compensation_group_row_part SET data=convert_to('different','UTF8') WHERE evidence_id={ev} AND section='beforePorts';",
            f"UPDATE inventory_compensation_group_row_part SET part_index=1 WHERE evidence_id={ev} AND section='beforePorts';",
            f"DELETE FROM inventory_compensation_group_row_part WHERE evidence_id={ev} AND section='beforePorts';",
            f"UPDATE inventory_compensation_evidence_manifest SET byte_length=byte_length+1 WHERE evidence_id={ev} AND section='beforePorts';"]:
            with self.subTest(change=change): self.assertFalse(self.storage_valid(change))

    def test_10_deferred_incomplete_document_is_rejected(self):
        self.assertEqual(self.trigger_outcome(f"DELETE FROM inventory_compensation_group_row_part WHERE evidence_id={literal(self.evidence)} AND section='beforePorts';"), '23514')

    def test_11_late_appended_row_is_rejected_at_commit(self):
        outcome=self.sealed_append_outcome(f"""
            INSERT INTO inventory_compensation_group_row
              SELECT evidence_id,section,1,'{uid()}',-1,row_data,row_byte_length,row_part_count
              FROM inventory_compensation_group_row WHERE evidence_id={literal(self.evidence)} AND section='beforePorts';
            """)
        self.assertEqual(outcome, '23514')

    def test_12_rollback_leaves_no_document_rows_or_fragments(self):
        self.lab.sql(self.db, 'BEGIN;' + self.document_sql() + 'ROLLBACK;')
        for table in ('inventory_compensation_group_document','inventory_compensation_group_row','inventory_compensation_group_row_part',
                      'inventory_compensation_evidence_manifest','inventory_compensation_evidence_part'):
            self.assertEqual(self.scalar(f'SELECT count(*) FROM {table} WHERE evidence_id={literal(self.evidence)};'), '0')

    def test_13_large_multibyte_row_keeps_exact_fragment_boundaries(self):
        self.lab.sql(self.db, f"UPDATE inventory_port SET properties=jsonb_build_object('large',repeat('é',40000)) WHERE id={literal(self.port)};")
        self.lab.sql(self.db, 'BEGIN;' + self.document_sql() + 'COMMIT;')
        self.assertEqual(self.scalar(f'SELECT row_part_count FROM inventory_compensation_group_row WHERE evidence_id={literal(self.evidence)} AND section=\'beforePorts\';'), '2')
        self.assertEqual(self.scalar(f'SELECT rc_comp_group_storage_valid({literal(self.evidence)});'), 't')

    def test_14_empty_optional_sections_are_complete_arrays(self):
        self.lab.sql(self.db, 'BEGIN;' + self.document_sql("DELETE FROM component_source WHERE section<>'deviceAnchor';") + 'COMMIT;')
        self.assertEqual(self.scalar(f'SELECT rc_comp_group_storage_valid({literal(self.evidence)});'), 't')
        self.assertEqual(self.scalar(f'SELECT count(*) FROM inventory_compensation_evidence_manifest WHERE evidence_id={literal(self.evidence)} AND byte_length=2;'), '11')

    def test_15_utc_row_validation_is_independent_of_session_timezone(self):
        section=literal('beforeConnections'); row=literal(json.dumps(self.rows['connection']))
        args=','.join(map(literal,(self.house,self.customer,self.device)))
        self.assertEqual(self.scalar(f"SET timezone='Pacific/Honolulu'; SELECT rc_comp_group_row_valid({section},{row},{args});"), 't')

    def test_16_source_checker_requires_anchor_without_document_or_manifests(self):
        ev=literal(self.evidence)
        args=','.join(map(literal,(self.evidence,self.house,self.customer,self.device)))
        for missing_anchor in (False,True):
            drop_anchor=f"DELETE FROM inventory_compensation_group_row WHERE evidence_id={ev} AND section='deviceAnchor';" if missing_anchor else ''
            output=self.lab.sql(self.db, 'BEGIN;' + self.document_sql() +
                f'DELETE FROM inventory_compensation_group_document WHERE evidence_id={ev};' +
                f'DELETE FROM inventory_compensation_evidence_manifest WHERE evidence_id={ev};' + drop_anchor +
                f'SELECT rc_comp_group_source_valid({args}); ROLLBACK;')
            values=[x for x in output.splitlines() if x in ('t','f')]
            with self.subTest(missing_anchor=missing_anchor):
                self.assertEqual(values[-1], 'f' if missing_anchor else 't')

    def test_17_late_appended_row_fragment_is_rejected_at_commit(self):
        outcome=self.sealed_append_outcome(f"""
            INSERT INTO inventory_compensation_group_row_part
              SELECT evidence_id,section,row_index,1,data FROM inventory_compensation_group_row_part
              WHERE evidence_id={literal(self.evidence)} AND section='beforePorts' AND part_index=0;
            """)
        self.assertEqual(outcome, '23514')

    def test_18_one_validation_per_top_transaction_survives_savepoint_rollback(self):
        ev,p=map(literal,(self.evidence,self.port))
        output=self.lab.sql(self.db, f"""BEGIN; SAVEPOINT discarded_capture;
            INSERT INTO inventory_compensation_group_row
              SELECT {ev},'beforePorts',0,id,-1,to_jsonb(t),
                octet_length(convert_to(to_jsonb(t)::text,'UTF8')),1 FROM inventory_port t WHERE id={p};
            SELECT 'queue-before:'||count(*) FROM inventory_compensation_group_validation WHERE evidence_id={ev};
            ROLLBACK TO SAVEPOINT discarded_capture;
            SELECT 'queue-rolledback:'||count(*) FROM inventory_compensation_group_validation WHERE evidence_id={ev};
            """ + self.document_sql() + f"""
            SELECT 'queue-final:'||count(*) FROM inventory_compensation_group_validation
              WHERE evidence_id={ev} AND validation_xid=pg_current_xact_id(); ROLLBACK;
            """)
        self.assertEqual([x for x in output.splitlines() if x.startswith('queue-')],
                         ['queue-before:1','queue-rolledback:0','queue-final:1'])

    def test_19_append_after_forced_validation_is_still_rejected(self):
        outcome=self.sealed_append_outcome(f"""
            INSERT INTO inventory_compensation_group_row_part
              SELECT evidence_id,section,row_index,1,data FROM inventory_compensation_group_row_part
              WHERE evidence_id={literal(self.evidence)} AND section='beforePorts' AND part_index=0;
            """,same_transaction=True)
        self.assertEqual(outcome,'23514')


if __name__ == '__main__':
    raise SystemExit('Use the coordinator runner: inject .lab and explicit frozen48 .bootstrap_dll; no automatic lab startup')
