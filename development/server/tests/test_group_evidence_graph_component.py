"""PG17 graph-only checks composed with the frozen row/storage fixture.

Runner injects GroupEvidenceGraphComponent.lab and .bootstrap_dll. No automatic
lab or HTTP startup. Every negative first proves storage_valid=true, then demands
graph_valid=false. The imported fixture is used by composition, not test inheritance.
"""
from __future__ import annotations
import json
from pathlib import Path
import unittest
import uuid

from pg_support import literal
import test_group_evidence_rows_component as row_fixtures


SERVER=Path(__file__).resolve().parents[1]


def uid():
    return str(uuid.uuid4())


class GroupEvidenceGraphComponent(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        if not hasattr(cls,'lab') or not hasattr(cls,'bootstrap_dll'):
            raise RuntimeError('Runner must inject .lab and explicit frozen48 .bootstrap_dll')
        cls.fixture_cls=row_fixtures.GroupEvidenceRowsComponent
        cls.fixture_cls.lab=cls.lab
        cls.fixture_cls.bootstrap_dll=cls.bootstrap_dll
        cls.fixture_cls.setUpClass()
        cls.db=cls.fixture_cls.db
        cls.lab.sql(cls.db,(SERVER/'database/components/compensation-group-graph-v2.sql').read_text(encoding='utf-8'))

    def setUp(self):
        self.f=self.fixture_cls()
        self.f.setUp()

    def patch(self,section,changes,where=''):
        return f"UPDATE component_source SET row_data=row_data||{literal(json.dumps(changes))}::jsonb WHERE section={literal(section)} {where};"

    def clone(self,source,target,changes,index=1,where=''):
        return f"""INSERT INTO component_source(section,row_index,row_data)
          SELECT {literal(target)},{index},row_data||{literal(json.dumps(changes))}::jsonb
          FROM component_source WHERE section={literal(source)} {where} ORDER BY row_index LIMIT 1;"""

    def receipt(self,created=None,removed=None):
        sql=''
        for field,value in (('createdIds',created),('removedIds',removed)):
            if value is not None:
                sql+=f"UPDATE operation SET result_json=jsonb_set(result_json,'{{result,{field}}}',{literal(json.dumps(value))}::jsonb) WHERE request_id={literal(self.f.request)};"
        return sql

    def graph(self,mutation='',want=True):
        # Reindex source rows after removals; graph failures must not be gaps in
        # storage metadata. All bytes/manifests/digests are built after mutation.
        reindex="""WITH positions AS (SELECT ctid,row_number() OVER(PARTITION BY section ORDER BY row_index,
          row_data->>'id',row_data->>'connection_id',row_data->>'ordinal')-1 AS i FROM component_source)
          UPDATE component_source s SET row_index=p.i::integer FROM positions p WHERE s.ctid=p.ctid;"""
        out=self.lab.sql(self.db,'BEGIN;'+self.f.document_sql(mutation+reindex)+
            f"SELECT jsonb_build_object('storage',rc_comp_group_storage_valid({literal(self.f.evidence)}),"
            f"'graph',rc_comp_group_graph_valid({literal(self.f.evidence)})); ROLLBACK;")
        value=json.loads(next(x for x in out.splitlines() if x.startswith('{')))
        self.assertTrue(value['storage'],'Graph fixture must first satisfy storage invariants')
        self.assertEqual(value['graph'],want)

    def growth(self,same_bits=False):
        group=uid(); port=group if same_bits else uid()
        sql=self.clone('afterGroups','afterGroups',{'id':group,'name':'Added','sort_order':1})
        sql+=self.clone('afterPorts','afterPorts',{'id':port,'group_id':group,'gn':1,'sort_order':0})
        return sql,group,port

    def reduction(self):
        return "DELETE FROM component_source WHERE section IN ('afterGroups','afterPorts','afterConnections','afterConnectionEndpoints');"+self.receipt(removed=[self.f.port])

    def test_01_complete_noop_is_valid_internal_evidence(self):
        self.graph()

    def test_02_reduction_preserves_exact_remote_anchor_union(self):
        self.graph(self.reduction())

    def test_03_growth_receipt_is_unordered_multiset(self):
        sql,group,port=self.growth()
        self.graph(sql+self.receipt(created=[port,group]))

    def test_04_mixed_replacement_is_one_valid_graph(self):
        group,port=uid(),uid()
        sql=self.reduction()
        sql+=self.clone('beforeGroups','afterGroups',{'id':group,'name':'Replacement','sort_order':0},0)
        sql+=self.clone('beforePorts','afterPorts',{'id':port,'group_id':group,'gn':1,'sort_order':0},0)
        self.graph(sql+self.receipt(created=[group,port]))

    def test_05_same_uuid_bits_in_two_types_require_two_created_entries(self):
        sql,group,port=self.growth(same_bits=True)
        self.graph(sql+self.receipt(created=[group,port]))

    def test_06_retype_metadata_and_reorder_preserve_immutable_fields(self):
        sql=self.patch('afterGroups',{'type':'sfp','name':'Renamed','prefix':'SFP'})
        sql+=self.patch('afterPorts',{'type':'sfp','connector_family':'sfp'})
        self.graph(sql)
        other=uid()
        sql=self.clone('beforePorts','beforePorts',{'id':other,'gn':2,'sort_order':1})
        sql+=self.clone('afterPorts','afterPorts',{'id':other,'gn':2,'sort_order':0})
        sql+=self.patch('afterPorts',{'sort_order':1},f"AND row_data->>'id'={literal(self.f.port)}")
        self.graph(sql)

    def test_07_local_ports_need_full_same_state_group_reference(self):
        for sql in (self.patch('beforePorts',{'group_id':uid()}),
                    "DELETE FROM component_source WHERE section='beforeGroups';",
                    self.patch('afterPorts',{'group_id':uid()})):
            with self.subTest(sql=sql): self.graph(sql,False)

    def test_08_local_and_external_families_must_match_their_groups(self):
        for sql in (self.patch('beforeGroups',{'type':'sfp'}),
                    self.patch('externalPortAnchors',{'type':'sfp','connector_family':'sfp'})):
            with self.subTest(sql=sql): self.graph(sql,False)

    def test_09_every_cable_has_two_distinct_resolved_ports(self):
        for sql in ("DELETE FROM component_source WHERE section='beforeConnectionEndpoints' AND row_data->>'ordinal'='1';",
                    self.patch('beforeConnectionEndpoints',{'port_id':self.f.port},"AND row_data->>'ordinal'='1'"),
                    self.patch('afterConnectionEndpoints',{'port_id':uid()},"AND row_data->>'ordinal'='1'")):
            with self.subTest(sql=sql): self.graph(sql,False)

    def test_10_orphan_endpoints_and_endpointless_cables_are_rejected(self):
        for sql in (self.patch('beforeConnectionEndpoints',{'connection_id':uid()},"AND row_data->>'ordinal'='1'"),
                    self.clone('beforeConnections','beforeConnections',{'id':uid()})):
            with self.subTest(sql=sql): self.graph(sql,False)

    def test_11_a_port_cannot_belong_to_two_cables_in_one_state(self):
        connection=uid(); sql=''
        for side in ('before','after'):
            sql+=self.clone(side+'Connections',side+'Connections',{'id':connection})
            for ordinal in (0,1):
                sql+=self.clone(side+'ConnectionEndpoints',side+'ConnectionEndpoints',{'connection_id':connection},
                    2+ordinal,f"AND row_data->>'ordinal'='{ordinal}'")
        self.graph(sql,False)

    def test_12_remote_only_cables_are_not_local_group_evidence(self):
        remote=uid(); sql=self.clone('externalPortAnchors','externalPortAnchors',{'id':remote,'gn':2,'sort_order':1})
        for side in ('before','after'):
            sql+=self.patch(side+'ConnectionEndpoints',{'port_id':remote},"AND row_data->>'ordinal'='0'")
        self.graph(sql,False)

    def test_13_missing_remote_anchor_of_each_type_is_rejected(self):
        for section in ('externalPortAnchors','externalGroupAnchors','externalDeviceAnchors'):
            with self.subTest(section=section):
                self.graph(f'DELETE FROM component_source WHERE section={literal(section)};',False)

    def test_14_extra_remote_anchor_of_each_type_is_rejected(self):
        for section in ('externalPortAnchors','externalGroupAnchors','externalDeviceAnchors'):
            with self.subTest(section=section): self.graph(self.clone(section,section,{'id':uid()}),False)

    def test_15_external_anchor_membership_and_device_chain_are_exact(self):
        for sql in (self.patch('externalPortAnchors',{'group_id':uid()}),
                    self.patch('externalPortAnchors',{'device_id':uid()}),
                    self.patch('externalGroupAnchors',{'device_id':uid()})):
            with self.subTest(sql=sql): self.graph(sql,False)

    def test_16_remote_local_id_disjointness_is_typed(self):
        self.graph(self.patch('externalPortAnchors',{'id':self.f.port}),False)
        sql=self.patch('externalGroupAnchors',{'id':self.f.group})
        sql+=self.patch('externalPortAnchors',{'group_id':self.f.group})
        self.graph(sql,False)

    def test_17_after_endpoint_cannot_use_removed_local_port_as_remote(self):
        sql="DELETE FROM component_source WHERE section IN ('afterPorts','afterGroups');"
        self.graph(sql+self.receipt(removed=[self.f.port]),False)

    def test_18_original_edit_cannot_add_modify_or_reconnect_cables(self):
        connection=uid()
        sql=self.patch('afterConnections',{'id':connection})
        sql+=self.patch('afterConnectionEndpoints',{'connection_id':connection})
        self.graph(sql,False)
        self.graph(self.patch('afterConnections',{'note':'Changed cable'}),False)
        remote=uid()
        sql=self.clone('externalPortAnchors','externalPortAnchors',{'id':remote,'gn':2,'sort_order':1})
        sql+=self.patch('afterConnectionEndpoints',{'port_id':remote},"AND row_data->>'ordinal'='1'")
        self.graph(sql,False)

    def test_19_retired_cable_requires_retired_local_port(self):
        self.graph("DELETE FROM component_source WHERE section IN ('afterConnections','afterConnectionEndpoints');",False)

    def test_20_retained_port_fields_are_immutable_except_type_family_order(self):
        for field,value in [('gn',2),('label','changed'),('status','reserved'),('poe',True),('watts',3),
                            ('color','#123456'),('face','front'),('properties',{'changed':True})]:
            with self.subTest(field=field): self.graph(self.patch('afterPorts',{field:value}),False)
        sql=''
        for side in ('before','after'):
            sql+=self.patch(side+'Groups',{'type':'power'})
            sql+=self.patch(side+'Ports',{'type':'power','connector_family':'power'})
        self.graph(sql+self.patch('afterPorts',{'power_role':'inlet'}),False)

    def test_21_retained_port_cannot_reparent_to_valid_added_group(self):
        group=uid(); sql=self.clone('afterGroups','afterGroups',{'id':group,'sort_order':1})
        sql+=self.patch('afterPorts',{'group_id':group})
        self.graph(sql+self.receipt(created=[group]),False)

    def test_22_created_receipt_requires_exact_multiset_without_missing_or_extra(self):
        sql,group,port=self.growth()
        for ids in ([group],[group,port,uid()],[group,group]):
            with self.subTest(ids=ids): self.graph(sql+self.receipt(created=ids),False)
        sql,group,port=self.growth(same_bits=True)
        for ids in ([group],[group,group,group]):
            with self.subTest(same_bits_ids=ids): self.graph(sql+self.receipt(created=ids),False)

    def test_23_removed_receipt_is_exact_without_duplicates_or_surplus(self):
        sql=self.reduction()
        for ids in ([],[self.f.port,self.f.port],[self.f.port,uid()]):
            with self.subTest(ids=ids): self.graph(sql+self.receipt(removed=ids),False)
        self.graph(self.receipt(removed=[self.f.port]),False)

    def test_24_receipt_arrays_and_uuid_elements_are_strict(self):
        for value in ({},[None],[42],['invalid-uuid'],[str(uuid.UUID(int=0))]):
            with self.subTest(value=value): self.graph(self.receipt(created=value),False)
        sql=f"UPDATE operation SET result_json=jsonb_set(result_json,'{{result}}',(result_json->'result')-'createdIds') WHERE request_id={literal(self.f.request)};"
        self.graph(sql,False)

    def test_25_after_signature_matches_editor_and_addport_not_arbitrary_rows(self):
        for sql in (self.patch('afterPorts',{'type':'rj45_poe'}),
                    self.patch('afterGroups',{'sort_order':7}),
                    self.patch('afterPorts',{'sort_order':9}),
                    "DELETE FROM component_source WHERE section IN ('afterPorts','afterConnections','afterConnectionEndpoints');"+self.receipt(removed=[self.f.port])):
            with self.subTest(sql=sql): self.graph(sql,False)
        new_port=uid()
        sql=self.clone('afterPorts','afterPorts',{'id':new_port,'gn':2,'sort_order':1,'label':'invented','status':'disabled','watts':0,'color':'#123456','face':'rear','properties':{'invented':True}})
        with self.subTest(case='added_defaults'): self.graph(sql+self.receipt(created=[new_port]),False)
        sql="""INSERT INTO component_source(section,row_index,row_data)
          SELECT 'afterPorts',n,row_data||jsonb_build_object('id',gen_random_uuid(),'gn',n+1,'sort_order',n)
          FROM component_source CROSS JOIN generate_series(1,96)n WHERE section='afterPorts';"""
        sql+=f"UPDATE operation SET result_json=jsonb_set(result_json,'{{result,createdIds}}',(SELECT jsonb_agg(row_data->'id') FROM component_source WHERE section='afterPorts' AND row_data->>'id'<>'{self.f.port}')) WHERE request_id='{self.f.request}';"
        with self.subTest(case='ninety_seven'): self.graph(sql,False)

    def test_26_added_ports_have_one_requested_type_and_derived_gn_after_retained(self):
        port=uid()
        sql=self.clone('afterPorts','afterPorts',{'id':port,'gn':44,'sort_order':1})
        with self.subTest(case='derived_gn'): self.graph(sql+self.receipt(created=[port]),False)
        port2=uid()
        sql=self.clone('afterPorts','afterPorts',{'id':port,'gn':2,'sort_order':1})
        sql+=self.clone('afterPorts','afterPorts',{'id':port2,'gn':3,'sort_order':2,'type':'rj45_poe','poe':True},2,f"AND row_data->>'id'={literal(self.f.port)}")
        with self.subTest(case='one_requested_type'): self.graph(sql+self.receipt(created=[port,port2]),False)

    def test_27_before_legacy_gaps_and_aliases_are_retained_literally(self):
        sql=self.patch('beforeGroups',{'sort_order':8})
        sql+=self.patch('beforePorts',{'sort_order':23,'type':'rj45_poe','poe':False,'gn':42,'label':'literal Ω','watts':0.125,'face':'rear','properties':{'exact':'東京'}})
        sql+=self.patch('afterPorts',{'type':'rj45_poe','poe':False,'gn':42,'label':'literal Ω','watts':0.125,'face':'rear','properties':{'exact':'東京'}})
        self.graph(sql)

    def test_28_changed_group_text_obeys_names_but_unchanged_legacy_is_literal(self):
        for field in ('name','prefix'):
            for text in ('x'*101,' untrimmed','\u00a0untrimmed','control\u0001'):
                with self.subTest(field=field,text=text): self.graph(self.patch('afterGroups',{field:text}),False)
        sql=self.patch('beforeGroups',{'name':'legacy '*30,'prefix':' old literal '})
        sql+=self.patch('afterGroups',{'name':'legacy '*30,'prefix':' old literal '})
        self.graph(sql)

    def test_29_structural_edit_cannot_claim_a_fixed_hardware_device(self):
        self.graph(self.patch('deviceAnchor',{'hardware_profile_key':'switch-24','hardware_profile_revision':'hw-reference-v1',
            'properties':{'hardwareProfileVersion':'hw-reference-v1'}}),False)


if __name__=='__main__':
    raise SystemExit('Inject .lab and explicit frozen48 .bootstrap_dll with the coordinator runner')
