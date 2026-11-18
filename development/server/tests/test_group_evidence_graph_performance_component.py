"""Synthetic graph-only regressions derived from the real 32x96 G1 boundary.

Compose GroupEvidenceRowsComponent, inject .lab/.bootstrap_dll. No public forward,
inverse, authority or physical-rule claim. Preparation/storage are outside the
existing 30s graph deadline. The private runner may allow longer fixture setup.
"""
from __future__ import annotations
import json
from pathlib import Path
import unittest

from pg_support import literal
import test_group_evidence_rows_component as fixtures


SERVER=Path(__file__).resolve().parents[1]


class GroupEvidenceGraphPerformanceComponent(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        if not hasattr(cls,'lab') or not hasattr(cls,'bootstrap_dll'):
            raise RuntimeError('Inject .lab and frozen48 .bootstrap_dll')
        cls.fixture_cls=fixtures.GroupEvidenceRowsComponent
        cls.fixture_cls.lab=cls.lab; cls.fixture_cls.bootstrap_dll=cls.bootstrap_dll
        cls.fixture_cls.setUpClass(); cls.db=cls.fixture_cls.db
        cls.graph_timings=[]
        cls.lab.sql(cls.db,(SERVER/'database/components/compensation-group-graph-v2.sql').read_text(encoding='utf-8'))

    def setUp(self):
        self.f=self.fixture_cls(); self.f.setUp()

    def mutation(self,large=False,alter_cable=False):
        f=self.f
        # The source fixture holds the same fixed table shapes as producer G1.
        # Generate only test identities; current inventory is not the graph's
        # source. Two endpoints per cable are local first/last ports of a group.
        return f"""CREATE TEMP TABLE graph_templates ON COMMIT DROP AS
          SELECT section,row_data FROM component_source WHERE row_index=0;
          DELETE FROM component_source WHERE section<>'deviceAnchor';
          INSERT INTO component_source
            SELECT phase||'Groups',g,t.row_data||jsonb_build_object(
              'id',CASE WHEN g=0 THEN '{f.group}'::uuid ELSE md5('{f.evidence}:g:'||g)::uuid END,
              'sort_order',CASE WHEN phase='before' THEN g ELSE 31-g END,
              'name',CASE WHEN phase='before' THEN 'Before ' ELSE 'After ' END||g::text)
            FROM graph_templates t CROSS JOIN generate_series(0,31)g CROSS JOIN(VALUES('before'),('after'))v(phase)
            WHERE t.section='beforeGroups';
          INSERT INTO component_source
            SELECT phase||'Ports',g*96+p,t.row_data||jsonb_build_object(
              'id',CASE WHEN g=0 AND p=0 THEN '{f.port}'::uuid ELSE md5('{f.evidence}:p:'||g||':'||p)::uuid END,
              'group_id',CASE WHEN g=0 THEN '{f.group}'::uuid ELSE md5('{f.evidence}:g:'||g)::uuid END,
              'gn',p+1,'sort_order',CASE WHEN phase='before' THEN p ELSE 95-p END,
              'type',CASE WHEN p%2=1 THEN 'rj45_poe' ELSE 'rj45' END,'poe',p%2=1,
              'label','Boundary port','status',CASE WHEN p=4 THEN 'reserved' ELSE 'free' END,
              'watts',CASE WHEN p=0 THEN 0.123456789012345678901234567890123456789::numeric WHEN p=2 THEN 0::numeric ELSE NULL END,
              'properties',jsonb_build_object('synthetic',true,'precision','native'))
            FROM graph_templates t CROSS JOIN generate_series(0,31)g CROSS JOIN generate_series(0,95)p
              CROSS JOIN(VALUES('before'),('after'))v(phase) WHERE t.section='beforePorts';
          INSERT INTO component_source
            SELECT phase||'Connections',g,t.row_data||jsonb_build_object(
              'id',CASE WHEN g=0 THEN '{f.connection}'::uuid ELSE md5('{f.evidence}:c:'||g)::uuid END,
              'note',CASE WHEN {str(large).lower()} AND g=0 THEN repeat('x',9*1024*1024)||' Ω 😀' ELSE 'Cable '||g::text END
                ||CASE WHEN {str(alter_cable).lower()} AND g=0 AND phase='after' THEN 'changed' ELSE '' END)
            FROM graph_templates t CROSS JOIN generate_series(0,31)g CROSS JOIN(VALUES('before'),('after'))v(phase)
            WHERE t.section='beforeConnections';
          INSERT INTO component_source
            SELECT phase||'ConnectionEndpoints',g*2+ord,t.row_data||jsonb_build_object(
              'connection_id',CASE WHEN g=0 THEN '{f.connection}'::uuid ELSE md5('{f.evidence}:c:'||g)::uuid END,
              'ordinal',ord,'port_id',CASE WHEN g=0 AND ord=0 THEN '{f.port}'::uuid
                ELSE md5('{f.evidence}:p:'||g||':'||CASE WHEN ord=0 THEN 0 ELSE 95 END)::uuid END)
            FROM graph_templates t CROSS JOIN generate_series(0,31)g CROSS JOIN generate_series(0,1)ord
              CROSS JOIN(VALUES('before'),('after'))v(phase) WHERE t.section='beforeConnectionEndpoints';"""

    def fixture_sql(self,large=False,alter_cable=False):
        return 'BEGIN;'+self.f.document_sql(self.mutation(large,alter_cable))

    def check(self,large=False,alter_cable=False,want=True):
        q=f"""CREATE TEMP TABLE graph_elapsed(value boolean,milliseconds numeric) ON COMMIT DROP;
          DO $$ DECLARE started timestamptz; value boolean; BEGIN
            started:=clock_timestamp(); value:=rc_comp_group_graph_valid('{self.f.evidence}');
            INSERT INTO graph_elapsed VALUES(value,extract(epoch FROM clock_timestamp()-started)*1000);
          END $$;
          SELECT 'graph-perf:'||(jsonb_build_object('graph',value,'elapsedMs',milliseconds))::text FROM graph_elapsed;"""
        prefix=self.fixture_sql(large,alter_cable)
        # Structural validation is a separate precondition, never called by graph.
        prefix+=f"SELECT 'graph-perf:'||(jsonb_build_object('storage',rc_comp_group_storage_valid('{self.f.evidence}')))::text;"
        try:
            output=self.lab.sql(self.db,prefix+"SET LOCAL plan_cache_mode='force_generic_plan'; SET LOCAL statement_timeout='30s';"+q+'ROLLBACK;')
        except RuntimeError as error:
            if 'statement timeout' in str(error): self.fail('G1 graph exceeded the existing 30s deadline')
            raise
        values=[json.loads(x[len('graph-perf:'):]) for x in output.splitlines() if x.startswith('graph-perf:')]
        self.assertEqual(values[0],{'storage':True})
        self.assertEqual(values[1]['graph'],want)
        self.graph_timings.append(dict(test=self.id(),elapsedMs=values[1]['elapsedMs']))
        # Diagnostic regression budget, not a new product quota/timeout. The
        # unoptimized 32x96 graph measured22.3-22.6s on cold/stale plans; its
        # repeated section scans must not return. Product timeout stays30s.
        self.assertLess(values[1]['elapsedMs'],10000,'Graph regression: repeated scans of complete sections')

    def test_01_reorder_3072_with_generic_plan_meets_existing_deadline(self):
        self.check()

    def test_02_retained_nine_mib_cable_and_3072_ports_meet_existing_deadline(self):
        self.check(large=True)

    def test_03_large_retained_cable_change_still_rejected(self):
        self.check(large=True,alter_cable=True,want=False)
