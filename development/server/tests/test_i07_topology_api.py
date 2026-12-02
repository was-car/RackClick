"""I07 black-box topology API contract on a new private PostgreSQL17 lab.

No product changes, installs, builds, historical logs as inputs, installed QA or
VM/D access. The caller pins a complete candidate externally. Schema50 is allowed
only to demonstrate the missing feature; schema51 is the future implementation.
Raw logs and synthetic credentials remain in a new directory under R/.local.
"""
from __future__ import annotations

import argparse
import base64
import copy
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path, PurePosixPath
import platform
import re
import sys
import time
import unittest
import uuid

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT/'development/server/tests'))
sys.path.insert(0, str(ROOT/'tools/windows'))
import pg_support as pg
from test_i03_faces_gui import configure
from test_i03_group_role_matrix import MatrixLab
from test_inventory_postgres import InventoryPostgres
from test_postgres import EvidenceResult

KEY = 'rackclickInternalTopologyV1'
SOURCES = tuple(Path(__file__).with_name(name) for name in (
    'test_i07_topology_api.py', 'test_i03_faces_gui.py',
    'test_i03_group_role_matrix.py', 'test_inventory_postgres.py',
    'pg_support.py', 'test_postgres.py'))


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def candidate_inputs(candidate, external_sha):
    candidate = candidate.resolve(strict=True)
    if not candidate.is_relative_to((ROOT/'.local').resolve()):
        raise ValueError('Candidate must reside under this checkout .local')
    if not re.fullmatch(r'[0-9a-fA-F]{64}', external_sha or ''):
        raise ValueError('An external manifest SHA256 is required')
    if sha(candidate/'CANDIDATE.json') != external_sha.lower():
        raise ValueError('External manifest SHA256 mismatch')
    manifest = json.loads((candidate/'CANDIDATE.json').read_text('utf-8-sig'))
    rows = manifest['files']
    paths = [row['path'] for row in rows]
    if manifest['schema'] not in (50, 51) or not paths or len(paths) != len(set(paths)):
        raise ValueError('A complete schema50/51 candidate is required')
    if {p.relative_to(candidate).as_posix() for p in candidate.rglob('*') if p.is_file()} != set(paths)|{'CANDIDATE.json'}:
        raise ValueError('Actual candidate file set differs from pinned manifest')
    for row in rows:
        relative = row['path']
        if (not relative.startswith(('server/', 'frontend/')) or '\\' in relative
                or ':' in relative or '..' in PurePosixPath(relative).parts):
            raise ValueError('Candidate path not permitted')
        target = (candidate/relative).resolve(strict=True)
        if not target.is_relative_to(candidate) or sha(target) != row['sha256']:
            raise ValueError('Candidate file SHA256 mismatch')
    if not {'server/RackClick.Server.dll', 'frontend/app.js'}.issubset(paths):
        raise ValueError('Candidate entry artifacts missing')
    return manifest


class ApiLab(MatrixLab):
    def bootstrap(self, database, username, password, dll=None):
        result=super().bootstrap(database,username,password,dll=dll)
        # InventoryPostgres intentionally prints no raw CLI output. Preserve
        # that boundary, while retaining this new run's actual failure detail.
        (database.directory/'bootstrap.stdout.private.txt').write_text(result.stdout,encoding='utf-8')
        (database.directory/'bootstrap.stderr.private.txt').write_text(result.stderr,encoding='utf-8')
        return result


class ApiResult(EvidenceResult):
    def stop_after_setup_failure(self, error):
        frame=error[2]
        while frame is not None:
            if frame.tb_frame.f_code.co_name in ('_callSetUp','setUp'):
                self.stop()
                return
            frame=frame.tb_next

    def addFailure(self, test, error):
        super().addFailure(test,error)
        self.stop_after_setup_failure(error)

    def addError(self, test, error):
        super().addError(test,error)
        self.stop_after_setup_failure(error)


class TopologyApi(InventoryPostgres):
    observations = []
    fixtures_ready = 0

    def setUp(self):
        super().setUp()
        self.assertEqual(self.lab.sql(self.db, 'SELECT max(version) FROM schema_migration'), str(self.schema))
        role = pg.literal(self.db.runtime)
        self.assertNotEqual(self.db.runtime, self.db.owner)
        self.assertEqual(self.lab.sql(self.db, f'SELECT rolsuper,rolcreatedb,rolcreaterole,rolreplication,rolbypassrls FROM pg_roles WHERE rolname={role}'), 'f|f|f|f|f')
        self.assertEqual(self.lab.sql(self.db, f"SELECT has_schema_privilege({role},'public','CREATE'),EXISTS(SELECT FROM pg_tables WHERE schemaname='public' AND tableowner={role})"), 'f|f')
        type(self).fixtures_ready += 1

    def trace(self, port_id, mode='data', client=None, customer=None, revision=None):
        customer = customer or self.customer_id
        client = client or self.admin
        if revision is None:
            revision = self.snapshot(customer, client)['revision']
        return client.request('GET', f'/api/v1/customers/{customer}/inventory/trace?portId={port_id}&mode={mode}',
                              headers={'If-Match': f'"{revision}"'})

    def stored_layout(self, device):
        return next(d for d in self.snapshot()['devices'] if d['id']==device['id'])['properties'].get(KEY)

    def set_layout(self, device, topology, **options):
        return self.command('device.update', {'id':device['id'],'internalTopology':topology}, **options)

    def data_layout(self, ports, name='Explicit passive termination Ω <b>'):
        return {'version':1,'nodes':[{'id':str(uuid.uuid4()),'kind':'data','name':name,
                                    'source':'manual','ports':[p['id'] for p in ports]}]}

    def complete_state(self):
        # Table identifiers come only from the local database catalog, match a
        # closed lexical pattern, and never contain request data.
        names = self.lab.sql(self.db, "SELECT tablename FROM pg_tables WHERE schemaname='public' AND (tablename LIKE 'inventory\\_%' ESCAPE '\\' OR tablename IN ('customer','operation','audit_event','audit_context','audit_context_object')) ORDER BY tablename").splitlines()
        self.assertTrue(all(re.fullmatch(r'[a-z][a-z0-9_]*', name) for name in names))
        queries = [f"SELECT jsonb_build_array('{name}',COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]')) FROM {name} t" for name in names]
        return dict(json.loads(line) for line in self.lab.sql(self.db,';\n'.join(queries)+';').splitlines())

    def reject_atomic(self, kind, payload, status=422, **options):
        before, rows = self.snapshot(), self.complete_state()
        customer=options.pop('customer',self.customer_id)
        client=options.pop('client',self.admin)
        revision=options.pop('revision',None)
        if revision is None:
            revision=self.snapshot(customer)['revision']
        headers={'If-Match':f'"{revision}"','Idempotency-Key':options.pop('key',str(uuid.uuid4())),
                 'X-RackClick-Actor':options.pop('actor',client.actor_id)}
        self.assertFalse(options,'Unknown test option')
        response=client.request('POST',f'/api/v1/customers/{customer}/commands',{'type':kind,'payload':payload},headers)
        if isinstance(status,tuple):
            self.assertIn(response.status,status,'Invalid topology must reject as domain/native validation')
        else:
            self.expect(response,status)
        self.assertEqual(self.snapshot(),before,'Rejected intent changed inventory/revision')
        self.assertEqual(self.complete_state(),rows,'Rejected intent changed durable inventory, journal, operation or audit')
        return response

    def power_device(self, name, rack, inputs=1, outputs=2):
        device, groups, ports = self.device(name,rack=rack,groups=[{'type':'power','count':inputs+outputs}])
        ports = sorted(ports,key=lambda p:p['gn'])
        incoming, outgoing = ports[:inputs],ports[inputs:]
        self.port_changes(device,groups[0],incoming,{'powerRole':'inlet'})
        self.port_changes(device,groups[0],outgoing,{'powerRole':'outlet'})
        layout = {'version':1,'nodes':[{'id':str(uuid.uuid4()),'kind':'ac','name':'Declared dependency only',
                   'source':'manual','inputs':[p['id'] for p in incoming],
                   'outputs':[p['id'] for p in outgoing],'selection':'unknown'}]}
        return device,groups[0],incoming,outgoing,layout

    def assert_trace_contract(self, port, mode='data'):
        revision=self.snapshot()['revision']
        response=self.expect(self.trace(port['id'],mode,revision=revision),200)
        route=response.json()
        self.assertEqual(response.headers.get('etag'),f'"{revision}"')
        self.assertEqual((route['customerId'],route['revision'],route['originPortId'],route['mode']),
                         (self.customer_id,revision,port['id'],mode))
        self.assertEqual(route['serviceVerification'],'not_verified')
        self.assertIn(route['status'],('documented_path','open_end','continuity_not_documented','cycle_detected','ambiguous_topology','limit_reached'))
        self.assertIsInstance(route['paths'],list)
        self.assertIsInstance(route['warnings'],list)
        for path in route['paths']:
            self.assertIsInstance(path['status'],str)
            self.assertEqual(len(path['portIds']),len(path['hops'])+1)
            self.assertEqual(path['portIds'][0],port['id'])
            for index,hop in enumerate(path['hops']):
                self.assertIn(hop['kind'],('cable','data-step','ac-dependency'))
                uuid.UUID(hop['id'])
                self.assertEqual((hop['fromPortId'],hop['toPortId']),tuple(path['portIds'][index:index+2]))
                self.assertIn('deviceId',hop)
                self.assertTrue(hop['fromRoute'])
                self.assertTrue(hop['toRoute'])
        if mode.startswith('ac-'):
            self.assertEqual(route['energization'],'not_verified')
            self.assertEqual(route['activeFeed'],'not_determined')
        return route

    def test_data_dose_two_cables_persists_internal_step_and_traces_real_ids(self):
        # A dropped/ignored typed update, or a trace that ignores its internal
        # step, must fail. All expected identities come from this HTTP fixture.
        _, _, room, rack = self.hierarchy()
        dose, _, ports = self.device('Explicit manual passive Dose Ω <b>', kind='dose', room=room['id'], groups=[{'type':'rj45','count':2}])
        switch, _, upstream = self.device('Active switch endpoint', rack=rack['id'], groups=[{'type':'rj45','count':1}])
        final, _, downstream = self.device('Active final endpoint', kind='endDevice', room=room['id'], groups=[{'type':'rj45','count':1}])
        cable_a = self.connect(upstream[0], ports[0], note='External cable A')
        cable_b = self.connect(ports[1], downstream[0], note='External cable B')
        before = self.snapshot()
        self.assertEqual(len(before['connections']), 2)
        self.assertEqual(len([p for p in before['ports'] if p['deviceId']==dose['id']]), 2)
        topology = {'version':1, 'nodes':[{'id':str(uuid.uuid4()), 'kind':'data',
                    'name':'Manual passive step Ω <img>', 'source':'manual',
                    'ports':[ports[0]['id'], ports[1]['id']]}]}
        response = self.admin.request('POST', f'/api/v1/customers/{self.customer_id}/commands',
            {'type':'device.update', 'payload':{'id':dose['id'], 'internalTopology':topology}},
            {'If-Match':f'"{before["revision"]}"', 'Idempotency-Key':str(uuid.uuid4()), 'X-RackClick-Actor':self.admin_id})
        after = self.snapshot()
        stored = next(d for d in after['devices'] if d['id']==dose['id'])['properties'].get(KEY)
        traced = self.trace(upstream[0]['id'], revision=after['revision'])
        error = response.json().get('error') if response.status >= 400 and response.body else None
        self.observations.append(dict(case=self._testMethodName, fixtureReady=True,
            externalCables=2, dosePorts=2, typedUpdateStatus=response.status,
            typedUpdateError=error, reservedMapPresent=stored is not None,
            traceStatus=traced.status, fixtureSchema=self.schema))
        self.assertEqual(response.status, 200, f'I07 typed topology feature absent: device.update rejected internalTopology; error={error}')
        self.assertEqual(stored, topology, 'I07 typed topology was not persisted in the reserved device property')
        self.assertEqual(after['connections'], before['connections'], 'Internal step must preserve the two external cables')
        self.expect(traced, 200)
        route = self.assert_trace_contract(upstream[0])
        expected_ports=[upstream[0]['id'],ports[0]['id'],ports[1]['id'],downstream[0]['id']]
        matching=[path for path in route['paths'] if path['portIds']==expected_ports]
        self.assertEqual(len(matching),1,'Return the exact two-cable passive path once')
        self.assertEqual([(h['kind'],h['id']) for h in matching[0]['hops']],
                         [('cable',cable_a['id']),('data-step',topology['nodes'][0]['id']),('cable',cable_b['id'])])
        reverse=self.assert_trace_contract(downstream[0])
        self.assertTrue(any(path['portIds']==list(reversed(expected_ports)) for path in reverse['paths']))
        group=next(g for g in after['portGroups'] if g['id']==ports[0]['groupId'])
        for state in ('reserved','disabled','faulty'):
            self.port_changes(dose,group,[ports[0]],{'status':state})
            warned=self.assert_trace_contract(upstream[0])
            self.assertTrue(any(path['portIds']==expected_ports for path in warned['paths']),
                            'Documented cables must remain visible through a warned port')
            self.assertIn(state,json.dumps(warned['warnings']).lower())
            self.assertEqual(self.snapshot()['connections'],before['connections'])
            self.assertEqual(self.stored_layout(dose),topology)

    def test_idc_catalog_factory_pairs_and_three_external_cables(self):
        _,_,room,rack=self.hierarchy()
        made=self.command('device.createHardware',{'profileKey':'selected-nb-d9eff11e7e0c11f7',
            'profileVersion':'selected506k-20261101-v1','rackId':rack['id'],'name':'Factory Panduit DP24688TGY'}).json()
        panel=next(d for d in self.snapshot()['devices'] if d['id']==made['result']['resourceId'])
        panel_ports=[p for p in self.snapshot()['ports'] if p['deviceId']==panel['id']]
        fronts=sorted((p for p in panel_ports if p['type']=='rj45'),key=lambda p:p['gn'])
        rears=sorted((p for p in panel_ports if p['type']=='idc'),key=lambda p:p['gn'])
        self.assertEqual((len(fronts),len(rears)),(24,24))
        self.assertIsNone(self.stored_layout(panel),'A catalog declaration alone must not create active topology')
        self.set_layout(panel,{'fromCatalog':True})
        canonical=self.stored_layout(panel)
        self.assertEqual(canonical['version'],1)
        self.assertEqual(len(canonical['nodes']),24)
        self.assertEqual({frozenset(n['ports']) for n in canonical['nodes']},
                         {frozenset((f['id'],r['id'])) for f,r in zip(fronts,rears)})
        self.assertTrue(all(n['kind']=='data' and n['source']=='catalog' for n in canonical['nodes']))
        duplicate=self.reject_atomic('device.update',{'id':panel['id'],'internalTopology':{'fromCatalog':True}},status=409)
        self.assertEqual(duplicate.json()['error'],'internal_topology_exists')
        dose,_,dp=self.device('Manual passive IDC Dose',room=room['id'],kind='dose',
                             groups=[{'type':'idc','count':1},{'type':'rj45','count':1}])
        di=next(p for p in dp if p['type']=='idc');df=next(p for p in dp if p['type']=='rj45')
        self.set_layout(dose,self.data_layout([di,df]))
        _,_,sw=self.device('Switch endpoint',rack=rack['id'],groups=[{'type':'rj45','count':1}])
        _,_,end=self.device('Final endpoint',room=room['id'],kind='endDevice',groups=[{'type':'rj45','count':1}])
        cables=[self.connect(sw[0],fronts[0]),self.connect(rears[0],di),self.connect(df,end[0])]
        invalid=self.reject_atomic('connections.create',{'fromPortId':fronts[1]['id'],'toPortId':rears[1]['id']},status=409)
        self.assertEqual(invalid.json()['error'],'connection_incompatible')
        route=self.assert_trace_contract(sw[0])
        matching=[path for path in route['paths'] if path['portIds']==[
            sw[0]['id'],fronts[0]['id'],rears[0]['id'],di['id'],df['id'],end[0]['id']]]
        self.assertEqual(len(matching),1)
        self.assertEqual([hop['kind'] for hop in matching[0]['hops']],
                         ['cable','data-step','cable','data-step','cable'])
        self.assertEqual([hop['id'] for hop in matching[0]['hops'] if hop['kind']=='cable'],[c['id'] for c in cables])
        expected_catalog=next(n for n in canonical['nodes'] if set(n['ports'])=={fronts[0]['id'],rears[0]['id']})
        self.assertEqual(matching[0]['hops'][1]['id'],expected_catalog['id'])
        reverse=self.assert_trace_contract(end[0])
        self.assertTrue(any(path['portIds']==list(reversed(matching[0]['portIds'])) for path in reverse['paths']))
        self.assertEqual(len(self.snapshot()['connections']),3)
        self.observations.append(dict(case=self._testMethodName,factoryPairs=24,externalCables=3,internalStepsOnPath=2,
            catalogSourceServerResolved=True,externalRj45IdcRejected=True))

    def test_ac_distribution_and_ats_keep_directed_alternatives_unverified(self):
        _,_,_,rack=self.hierarchy()
        pdu,_,pins,pouts,layout=self.power_device('Generic declared PDU',rack['id'])
        self.set_layout(pdu,layout)
        self.assertEqual(self.stored_layout(pdu),layout)
        source,sg,sp=self.device('AC source endpoint',rack=rack['id'],groups=[{'type':'power','count':1}])
        self.port_changes(source,sg[0],sp,{'powerRole':'outlet'})
        source_cable=self.connect(sp[0],pins[0])
        sinks=[];external=[source_cable]
        for index,outlet in enumerate(pouts):
            load,lg,lp=self.device(f'AC load endpoint {index+1}',rack=rack['id'],groups=[{'type':'power','count':1}])
            self.port_changes(load,lg[0],lp,{'powerRole':'inlet'})
            external.append(self.connect(outlet,lp[0]));sinks.append(lp[0])
        downstream=self.assert_trace_contract(pins[0],'ac-downstream')
        upstream=self.assert_trace_contract(pouts[0],'ac-upstream')
        for route in (downstream,upstream):
            doc=json.dumps(route)
            self.assertIn('not_verified',doc)
            self.assertIn('not_determined',doc)
        self.assertEqual({tuple(p['portIds']) for p in downstream['paths']},
                         {(pins[0]['id'],p['id'],s['id']) for p,s in zip(pouts,sinks)})
        self.assertEqual([p['portIds'] for p in upstream['paths']],[[pouts[0]['id'],pins[0]['id'],sp[0]['id']]])
        self.assertTrue(all(p['hops'][0]['kind']=='ac-dependency' for p in downstream['paths']))
        self.assertTrue(all([h['kind'] for h in p['hops']]==['ac-dependency','cable'] for p in downstream['paths']))
        ats,_,ain,aout,alternative=self.power_device('ATS two candidate feeds',rack['id'],inputs=2,outputs=1)
        self.set_layout(ats,alternative)
        route=self.assert_trace_contract(aout[0],'ac-upstream')
        self.assertGreaterEqual(len(route['paths']),2,'ATS upstream must expose both feed alternatives')
        alternatives=[path['portIds'] for path in route['paths']]
        self.assertEqual({tuple(path) for path in alternatives},
                         {(aout[0]['id'],port['id']) for port in ain})
        self.assertFalse(any(all(port['id'] in path for port in ain) for path in alternatives),
                         'An ATS alternative must never join its two input feeds')
        for origin,other in ((ain[0],ain[1]),(ain[1],ain[0])):
            route=self.assert_trace_contract(origin,'ac-upstream')
            self.assertFalse(any(other['id'] in p['portIds'] for p in route['paths']),
                             'Upstream must not go inlet-to-inlet')
        self.assertEqual({c['id']:c for c in self.snapshot()['connections']},{c['id']:c for c in external},
                         'Internal dependencies are never external cables')
        self.observations.append(dict(case=self._testMethodName,pduInputs=1,pduOutputs=2,atsAlternativeInputs=2,
            externalCables=3,noSourceToSourceTraversal=True,serviceNotVerified=True,activeFeedNotDetermined=True))

    def test_closed_json_invalid_references_and_reserved_property_are_atomic(self):
        _,_,room,rack=self.hierarchy()
        dose,_,ports=self.device('Passive dose',kind='dose',room=room['id'],groups=[{'type':'rj45','count':3}])
        _,_,peer=self.device('Other device',rack=rack['id'],groups=[{'type':'rj45','count':1}])
        valid=self.data_layout(ports[:2])
        variants=[None,{'version':2,'nodes':[]},{'version':1,'nodes':[],'extra':True},
                  {'fromCatalog':True,'nodes':[]}, {'version':1,'nodes':'invalid'}]
        def altered(**fields):
            value=copy.deepcopy(valid);value['nodes'][0].update(fields);return value
        variants += [altered(id=str(uuid.UUID(int=0))),altered(id='not-a-uuid'),altered(kind='bridge'),
                     altered(source='browser'),altered(source='catalog'),altered(name='x'*121),altered(extra=True),
                     altered(ports=[ports[0]['id'],ports[0]['id']]),altered(ports=[ports[0]['id']]),
                     altered(ports=[ports[0]['id'],peer[0]['id']]),
                     altered(ports=[ports[0]['id'],str(uuid.uuid4())])]
        reused=copy.deepcopy(valid);second=copy.deepcopy(valid['nodes'][0]);second.update(id=str(uuid.uuid4()),ports=[ports[1]['id'],ports[2]['id']]);reused['nodes'].append(second)
        repeated=copy.deepcopy(valid);repeated['nodes'].append(copy.deepcopy(repeated['nodes'][0]))
        variants += [reused,repeated]
        for value in variants:
            with self.subTest(layout=variants.index(value)):
                self.reject_atomic('device.update',{'id':dose['id'],'internalTopology':value})
        for value in (None,valid):
            self.reject_atomic('device.update',{'id':dose['id'],'properties':{KEY:value}})
        self.set_layout(dose,valid)
        self.assertEqual(self.stored_layout(dose),valid)
        self.reject_atomic('device.update',{'id':dose['id'],'properties':{KEY:None}})
        self.assertEqual(self.stored_layout(dose),valid)
        order=[d['id'] for d in self.snapshot()['devices'] if d['rackId']==rack['id']]
        self.reject_atomic('device.reorder',{'rackId':rack['id'],'deviceIds':order,'internalTopology':valid})
        self.observations.append(dict(case=self._testMethodName,invalidTypedDocuments=len(variants),
            reservedPropertyPatchNegatives=3,typedFieldOnReorderRejected=True,
            allDurableInventoryJournalOperationAuditExact=True))

    def test_ac_invalid_roles_types_selection_and_duplicate_members_are_atomic(self):
        _,_,_,rack=self.hierarchy()
        device,group,ins,outs,valid=self.power_device('Declared PDU negative fixture',rack['id'])
        _,_,data=self.device('Data peer',rack=rack['id'],groups=[{'type':'rj45','count':1}])
        dc,dcg,dcp=self.device('DC peer',rack=rack['id'],groups=[{'type':'power_dc','count':1}])
        variants=[]
        for fields in ({'selection':'first'},{'inputs':[]},{'outputs':[]},
                       {'inputs':[outs[0]['id']]},{'outputs':[ins[0]['id']]},
                       {'inputs':[data[0]['id']]},{'inputs':[dcp[0]['id']]},
                       {'outputs':[outs[0]['id'],outs[0]['id']]},
                       {'inputs':[ins[0]['id'],ins[0]['id']]},
                       {'inputs':[ins[0]['id']],'outputs':[ins[0]['id']]}):
            value=copy.deepcopy(valid);value['nodes'][0].update(fields);variants.append(value)
        for index,value in enumerate(variants):
            with self.subTest(invalidAc=index):
                self.reject_atomic('device.update',{'id':device['id'],'internalTopology':value})
        self.set_layout(device,valid)
        before,rows=self.snapshot(),self.complete_state()
        self.reject_atomic('ports.update',{'deviceId':device['id'],'groupId':group['id'],'groupType':group['type'],
            'portIds':[ins[0]['id']],'changes':{'powerRole':'outlet'}},status=(409,422))
        self.assertEqual((self.snapshot(),self.complete_state()),(before,rows))
        self.observations.append(dict(case=self._testMethodName,acInvalidDocuments=len(variants),
            incidentPowerRoleEditRejected=True,allDurableInventoryJournalOperationAuditExact=True))

    def test_read_edit_scopes_revocation_and_trace_headers(self):
        _,_,room,_=self.hierarchy()
        dose,_,ports=self.device('Scoped passive dose',kind='dose',room=room['id'],groups=[{'type':'rj45','count':2}])
        layout=self.data_layout(ports);self.set_layout(dose,layout)
        reader,read_group,_=self.add_user('i07-scoped-reader',['inventory.read'],self.customer_id)
        editor,edit_group,_=self.add_user('i07-scoped-editor',['inventory.read','inventory.edit'],self.customer_id)
        self.expect(self.trace(ports[0]['id'],client=reader),200)
        self.reject_atomic('device.update',{'id':dose['id'],'internalTopology':{'version':1,'nodes':[]}},client=reader,status=403)
        self.set_layout(dose,layout,client=editor)
        path=f'/api/v1/customers/{self.customer_id}/inventory/trace?portId={ports[0]["id"]}&mode=data'
        self.expect(self.admin.request('GET',path),428)
        self.expect(self.admin.request('GET',path,headers={'If-Match':'bad'}),422)
        self.expect(self.admin.request('GET',path,headers={'If-Match':'"1"'}),412)
        self.expect(self.trace(ports[0]['id'],mode='switching'),422)
        other=self.customer('Foreign I07 customer')['id']
        _,_,foreign_room,_=self.hierarchy(' foreign',other)
        foreign,_,fp=self.device('Foreign passive dose',kind='dose',room=foreign_room['id'],groups=[{'type':'rj45','count':2}],customer=other)
        self.expect(self.trace(fp[0]['id']),404)
        self.expect(self.trace(fp[0]['id'],customer=other,client=reader,revision=self.snapshot(other)['revision']),404)
        self.reject_atomic('device.update',{'id':dose['id'],'internalTopology':self.data_layout([ports[0],fp[0]])})
        self.reject_atomic('device.update',{'id':foreign['id'],'internalTopology':self.data_layout(fp)},status=404)
        self.lab.sql(self.db,f"DELETE FROM user_group_member WHERE user_id='{reader.actor_id}' AND group_id='{read_group}'")
        self.expect(self.trace(ports[0]['id'],client=reader,revision=self.snapshot()['revision']),404)
        self.lab.sql(self.db,f"DELETE FROM permission_grant WHERE user_group_id='{edit_group}' AND capability='inventory.edit'")
        self.reject_atomic('device.update',{'id':dose['id'],'internalTopology':{'version':1,'nodes':[]}},client=editor,status=403)
        self.observations.append(dict(case=self._testMethodName,readerRead200=True,readerEdit403=True,
            foreignPortAndCustomer404=True,revokedRead404=True,revokedEdit403=True,traceHeadersRevalidated=True))

    def test_retype_reduction_requires_explicit_map_removal_and_duplicate_remaps(self):
        _,_,room,rack=self.hierarchy()
        device,groups,ports=self.device('Generic passive rack coupler',rack=rack['id'],groups=[{'type':'rj45','count':2}])
        layout=self.data_layout(ports);self.set_layout(device,layout)
        desired=self.desired_groups(device['id']);desired[0]['type']='sfp'
        self.reject_atomic('device.editPortGroups',{'deviceId':device['id'],'groups':desired,'removedPortIds':[]},status=(409,422))
        reduce={'deviceId':device['id'],'groups':self.desired_groups(device['id'],removed=[ports[0]['id']]),'removedPortIds':[ports[0]['id']]}
        self.reject_atomic('device.editPortGroups',reduce,status=(409,422))
        before=self.snapshot()
        self.command('rack.duplicate',{'id':rack['id'],'name':'Copied passive topology','includeConnections':True})
        after=self.snapshot();original_ids={d['id'] for d in before['devices']}
        copies=[d for d in after['devices'] if d['id'] not in original_ids]
        self.assertEqual(len(copies),1)
        clone=copies[0];copied=clone['properties'][KEY]
        self.assertEqual(len(copied['nodes']),1)
        self.assertNotEqual(copied['nodes'][0]['id'],layout['nodes'][0]['id'])
        copied_ports={p['id'] for p in after['ports'] if p['deviceId']==clone['id']}
        self.assertEqual(set(copied['nodes'][0]['ports']),copied_ports)
        self.assertFalse(copied_ports & set(layout['nodes'][0]['ports']))
        self.assertEqual({k:v for k,v in copied['nodes'][0].items() if k not in ('id','ports')},
                         {k:v for k,v in layout['nodes'][0].items() if k not in ('id','ports')})
        self.set_layout(device,{'version':1,'nodes':[]})
        self.assertEqual(self.stored_layout(device),{'version':1,'nodes':[]})
        desired=self.desired_groups(device['id']);desired[0]['type']='sfp'
        self.command('device.editPortGroups',{'deviceId':device['id'],'groups':desired,'removedPortIds':[]})
        self.assertTrue(all(p['type']=='sfp' for p in self.snapshot()['ports'] if p['deviceId']==device['id']))
        self.observations.append(dict(case=self._testMethodName,incidentRetypeRejected=True,incidentReductionRejected=True,
            explicitEmptyThenRetype=True,duplicateNewNodeAndPortIds=True))

    def inventory_archive(self):
        snapshot=self.snapshot()
        return {'formatVersion':1,'kind':'RackClickInventoryBackup','schemaVersion':48,
                'createdAt':datetime.now(timezone.utc).isoformat(),
                'customers':[{'id':self.customer_id,'name':'Customer inventory QA','revision':snapshot['revision'],
                              'inventory':{key:snapshot[key] for key in (
                                  'sites','buildings','rooms','racks','devices','portGroups','ports','connections')}}]}

    def archive_preview(self, document, client=None):
        client=client or self.admin
        encoded=base64.b64encode(json.dumps(document,ensure_ascii=False,separators=(',',':')).encode()).decode('ascii')
        return client.request('POST','/api/v1/admin/inventory-data/preview',{'contentBase64':encoded},
                              {'X-RackClick-Actor':client.actor_id})

    def test_legacy_archive_must_reject_reserved_map_instead_of_promoting_it(self):
        _,_,room,_=self.hierarchy()
        dose,_,ports=self.device('Legacy reserved-map collision',kind='dose',room=room['id'],groups=[{'type':'rj45','count':2}])
        legacy=self.inventory_archive()
        # A schema48/format1 archive from this same valid HTTP inventory is the
        # control. Only the reserved property changes in the failing specimen.
        control=self.archive_preview(legacy)
        self.expect(control,200)
        altered=copy.deepcopy(legacy)
        next(d for d in altered['customers'][0]['inventory']['devices'] if d['id']==dose['id'])['properties'][KEY]=self.data_layout(ports)
        before,rows=self.snapshot(),self.complete_state()
        response=self.archive_preview(altered)
        self.observations.append(dict(case=self._testMethodName,legacyControlStatus=control.status,
            reservedLegacyStatus=response.status,fixtureSchema=self.schema,
            plausibleMapOnlyDifference=True))
        self.assertEqual(self.snapshot(),before)
        self.assertEqual(self.complete_state(),rows)
        self.assertEqual(response.status,422,'I07 legacy archive silently accepts a reserved topology map')

    def global_action(self, action, body, client=None):
        client=client or self.admin
        revision=self.expect(client.request('GET','/api/v1/systemhaus'),200).json()['revision']
        return client.request('POST','/api/v1/admin/inventory-data/'+action,body,
            {'If-Match':f'"{revision}"','Idempotency-Key':str(uuid.uuid4()),'X-RackClick-Actor':client.actor_id})

    def decode_artifact(self, receipt):
        artifact=receipt['archive']
        raw=base64.b64decode(artifact['contentBase64'],validate=True)
        self.assertEqual(hashlib.sha256(raw).hexdigest(),artifact['sha256'])
        self.assertEqual(len(raw),artifact['byteLength'])
        return artifact,json.loads(raw)

    def customer_export(self):
        revision=self.snapshot()['revision']
        response=self.expect(self.admin.request('POST',f'/api/v1/customers/{self.customer_id}/exports/inventory-json',
            {'formatVersion':1,'scope':'customer'},
            {'If-Match':f'"{revision}"','Idempotency-Key':str(uuid.uuid4()),'X-RackClick-Actor':self.admin_id}),200)
        return self.decode_artifact(response.json())

    def test_archive_v2_feature_roundtrip_preserves_ids_and_maps_in_new_empty_house(self):
        _,_,room,rack=self.hierarchy()
        dose,_,ports=self.device('Archive passive dose Ω <img>',kind='dose',room=room['id'],groups=[{'type':'rj45','count':2}])
        _,_,peer=self.device('Archive external peer',rack=rack['id'],groups=[{'type':'rj45','count':1}])
        cable=self.connect(peer[0],ports[0],note='Preserve cable and literal <svg>')
        plain_receipt=self.expect(self.global_action('backup',{}),200).json()
        plain,plain_document=self.decode_artifact(plain_receipt)
        self.assertEqual((plain['format'],plain_document['formatVersion'],plain_document['schemaVersion']),
                         ('RackClickInventoryBackup-v1',1,48))
        self.assertNotIn('features',plain_document)
        self.assertEqual(self.lab.sql(self.db,f"SELECT after_json->>'format' FROM audit_event WHERE id={pg.literal(plain_receipt['operationId'])}"),plain['format'])
        plain_customer,plain_customer_document=self.customer_export()
        self.assertEqual((plain_customer['format'],plain_customer_document['formatVersion']),('RackClickInventory-v1',1))
        self.assertNotIn('features',plain_customer_document)
        layout=self.data_layout(ports);self.set_layout(dose,layout)
        expected=self.snapshot()
        backup_receipt=self.expect(self.global_action('backup',{}),200).json()
        artifact,document=self.decode_artifact(backup_receipt)
        self.assertEqual((artifact['format'],document['formatVersion'],document['schemaVersion']),
                         ('RackClickInventoryBackup-v2',2,51))
        self.assertEqual(document['features'],['internalTopologyV1'])
        self.assertEqual(self.lab.sql(self.db,f"SELECT after_json->>'format' FROM audit_event WHERE id={pg.literal(backup_receipt['operationId'])}"),artifact['format'],
                         'Backup audit must describe the actual v2 artifact format')
        self.assertEqual(set(document),{'formatVersion','kind','schemaVersion','createdAt','customers','features'})
        self.assertEqual(next(d for d in document['customers'][0]['inventory']['devices'] if d['id']==dose['id'])['properties'][KEY],layout)
        exported,export_document=self.customer_export()
        self.assertEqual((exported['format'],export_document['formatVersion']),('RackClickInventory-v2',2))
        self.assertEqual(export_document['features'],['internalTopologyV1'])
        self.assertEqual(export_document['inventory'],document['customers'][0]['inventory'])
        self.expect(self.archive_preview(document),200)
        # A second native database/bootstrap is empty inventory with independent
        # users, sessions and roles. Transport must retain inventory UUIDs only.
        destination=self.lab.create_database('i07-empty-archive-destination')
        boot=self.lab.bootstrap(destination,'qa-i07-restore-admin',self.password)
        self.assertEqual(boot.returncode,0,'New destination bootstrap must succeed')
        self.lab.grant_runtime(destination)
        restored_server=self.lab.start_server(destination)
        target=pg.Client(restored_server)
        target.actor_id=self.lab.sql(destination,'SELECT id FROM app_user')
        self.expect(target.login('qa-i07-restore-admin',self.password),200)
        self.assertTrue(self.expect(target.request('GET','/api/v1/admin/inventory-data'),200).json()['empty'])
        security_before=self.lab.sql(destination,"SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM app_user t")
        body={'contentBase64':artifact['contentBase64'],'archiveSha256':artifact['sha256'],'confirmation':'RESTORE INVENTORY'}
        result=self.expect(self.global_action('restore',body,client=target),200).json()
        self.assertEqual(result['action'],'restore')
        self.assertEqual(self.lab.sql(destination,f"SELECT after_json->>'format' FROM audit_event WHERE id={pg.literal(result['operationId'])}"),artifact['format'],
                         'Restore audit must describe the imported v2 format')
        actual=self.snapshot(client=target)
        for collection in ('sites','buildings','rooms','racks','devices','portGroups','ports','connections'):
            self.assertEqual(actual[collection],expected[collection],collection)
        self.assertEqual(actual['revision'],expected['revision'])
        self.assertEqual(self.lab.sql(destination,"SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM app_user t"),security_before)
        self.assertNotEqual(target.actor_id,self.admin_id)
        self.expect(self.trace(peer[0]['id'],client=target),200)
        self.assertEqual(self.snapshot()['connections'],[cable])
        before=self.expect(target.request('GET','/api/v1/admin/inventory-data'),200).json()
        self.expect(self.global_action('restore',body,client=target),409)
        self.assertEqual(self.expect(target.request('GET','/api/v1/admin/inventory-data'),200).json(),before)
        self.observations.append(dict(case=self._testMethodName,plainGlobalFormat=1,plainCustomerFormat=1,
            topologyGlobalFormat=2,topologyCustomerFormat=2,feature='internalTopologyV1',
            destinationFreshBootstrap=True,emptyDestinationRequired=True,
            allEightCollectionsExact=True,idsMapsCablesExact=True,destinationUsersUnchanged=True,
            backupAndRestoreAuditFormatMatchesArtifact=True))

    def test_unmapped_optical_active_hardware_and_documented_cycle_controls(self):
        _,_,room,rack=self.hierarchy()
        optical,_,op=self.device('Unmapped optical passive Dose',kind='dose',room=room['id'],groups=[{'type':'sfp','count':2}])
        _,_,external=self.device('Optical endpoint',rack=rack['id'],groups=[{'type':'sfp','count':1}])
        cable=self.connect(external[0],op[0])
        route=self.assert_trace_contract(external[0])
        self.assertEqual(route['status'],'continuity_not_documented')
        self.assertTrue(any(p['portIds']==[external[0]['id'],op[0]['id']] for p in route['paths']))
        self.reject_atomic('device.update',{'id':optical['id'],'internalTopology':self.data_layout(op)})
        made=self.command('device.createHardware',{'profileKey':'aruba-jl682a','profileVersion':'aruba-20261030-v1',
            'rackId':rack['id'],'name':'Active switch cannot become a passive bridge'}).json()
        active=next(d for d in self.snapshot()['devices'] if d['id']==made['result']['resourceId'])
        ap=[p for p in self.snapshot()['ports'] if p['deviceId']==active['id'] and p['type']=='rj45']
        self.assertGreaterEqual(len(ap),2)
        self.reject_atomic('device.update',{'id':active['id'],'internalTopology':self.data_layout(ap[:2])})
        self.reject_atomic('device.update',{'id':active['id'],'internalTopology':{'fromCatalog':True}})
        first,_,fp=self.device('Cycle passive A',kind='dose',room=room['id'],groups=[{'type':'rj45','count':2}])
        second,_,sp=self.device('Cycle passive B',kind='dose',room=room['id'],groups=[{'type':'rj45','count':2}])
        self.set_layout(first,self.data_layout(fp));self.set_layout(second,self.data_layout(sp))
        self.connect(fp[0],sp[0]);self.connect(fp[1],sp[1])
        before,rows=self.snapshot(),self.complete_state()
        route=self.assert_trace_contract(fp[0])
        self.assertEqual(route['status'],'cycle_detected')
        self.assertTrue(any(path['status']=='cycle_detected' for path in route['paths']))
        self.assertLessEqual(max(len(path['hops']) for path in route['paths']),256)
        self.assertEqual((self.snapshot(),self.complete_state()),(before,rows))
        self.assertIn(cable,self.snapshot()['connections'])
        self.observations.append(dict(case=self._testMethodName,opticalUnknownContinuity=True,
            activeHardwareNoManualBridge=True,documentedPhysicalCycleAccepted=True,cycleReadBoundedAndPure=True))

    def test_replay_conflict_second_actor_and_process_restart_preserve_layout(self):
        _,_,room,_=self.hierarchy()
        dose,_,ports=self.device('Persistent passive dose',kind='dose',room=room['id'],groups=[{'type':'rj45','count':2}])
        layout=self.data_layout(ports);revision=self.snapshot()['revision'];key=str(uuid.uuid4())
        first=self.set_layout(dose,layout,revision=revision,key=key).json()
        rows=self.complete_state()
        self.assertEqual(self.set_layout(dose,layout,revision=revision,key=key).json(),first)
        self.assertEqual(self.complete_state(),rows)
        self.reject_atomic('device.update',{'id':dose['id'],'internalTopology':{'version':1,'nodes':[]}},revision=revision,status=412)
        self.reject_atomic('device.update',{'id':dose['id'],'internalTopology':{'version':1,'nodes':[]}},revision=revision,key=key,status=409)
        second,_,_=self.add_user('i07-second-reader',['inventory.read'],self.customer_id)
        self.assertEqual(next(d for d in self.snapshot(client=second)['devices'] if d['id']==dose['id'])['properties'][KEY],layout)
        expected,rows=self.snapshot(),self.complete_state()
        self.server.close();self.server=self.lab.start_server(self.db)
        self.admin=pg.Client(self.server);self.admin.actor_id=self.admin_id
        self.expect(self.admin.login('qa-inventory-admin',self.password),200)
        self.assertEqual(self.snapshot(),expected)
        self.assertEqual(self.complete_state(),rows)
        self.assertEqual(self.stored_layout(dose),layout)
        self.expect(self.trace(ports[0]['id']),200)
        self.observations.append(dict(case=self._testMethodName,replaySameReceiptAndExactDurableRows=True,
            stale412=True,keyBody409=True,secondActorReadsSameLayout=True,processRestartPersistence=True))

    def inverse(self, operation, redo=False):
        kind='operations.redo' if redo else 'operations.compensate'
        revision=self.snapshot()['revision'];headers={'If-Match':f'"{revision}"','X-RackClick-Actor':self.admin_id}
        command={'type':kind,'payload':{'operationId':operation}}
        preview=self.expect(self.admin.request('POST',f'/api/v1/customers/{self.customer_id}/commands/preview',command,headers),200).json()
        self.assertEqual(preview['evidenceKind'],'journal')
        path=f'/api/v1/customers/{self.customer_id}/compensation/previews/{preview["previewId"]}'
        reserved=self.expect(self.admin.request('GET',path+'/reserved-port-ids'),200).json()
        self.expect(self.admin.request('GET',path+'/impact'),200)
        consent=self.expect(self.admin.request('POST',path+'/ack',{'previewId':preview['previewId'],
            'expectedRevision':revision,'acknowledgedImpact':True,'reservedPortIds':reserved,
            'acknowledgedReserved':bool(reserved)},headers),200).json()
        headers.update({'Idempotency-Key':str(uuid.uuid4()),'X-RackClick-Consent-Id':consent['consentId']})
        result=self.expect(self.admin.request('POST',f'/api/v1/customers/{self.customer_id}/commands',command,headers),200).json()
        self.assertEqual(result['revision'],revision+1)
        return result

    def test_native_compensation_undo_redo_restores_typed_map_and_keeps_cables(self):
        _,_,room,rack=self.hierarchy()
        dose,_,ports=self.device('Compensated passive dose',kind='dose',room=room['id'],groups=[{'type':'rj45','count':2}])
        _,_,peer=self.device('Cable peer',rack=rack['id'],groups=[{'type':'rj45','count':1}])
        cable=self.connect(peer[0],ports[0]);before=self.snapshot()
        layout=self.data_layout(ports)
        original=self.set_layout(dose,layout).json()
        self.assertEqual(self.stored_layout(dose),layout)
        undo=self.inverse(original['operationId'])
        restored=self.snapshot()
        for collection in ('devices','portGroups','ports','connections'):
            self.assertEqual(restored[collection],before[collection])
        self.inverse(undo['operationId'],redo=True)
        self.assertEqual(self.stored_layout(dose),layout)
        self.assertEqual(self.snapshot()['connections'],[cable])
        self.observations.append(dict(case=self._testMethodName,nativePreviewAckUndoRedo=True,
            typedMapRestored=True,externalCableExact=True,devicePortGroupsAndPortsExact=True))

    def test_native_duplicate_undo_redo_preserves_original_and_remaps_new_topology(self):
        _,_,room,rack=self.hierarchy()
        original,_,ports=self.device('Passive rack coupler duplicate Ω',rack=rack['id'],groups=[{'type':'rj45','count':2}])
        layout=self.data_layout(ports);self.set_layout(original,layout)
        _,_,outside=self.device('Outside duplicated rack',kind='endDevice',room=room['id'],groups=[{'type':'rj45','count':2}])
        cables=[self.connect(ports[i],outside[i],note=f'Original external cable {i+1}') for i in range(2)]
        collections=('sites','buildings','rooms','racks','devices','portGroups','ports','connections')
        def by_id(snapshot):
            return {key:{row['id']:row for row in snapshot[key]} for key in collections}
        before=self.snapshot();before_rows=by_id(before)
        made=self.command('rack.duplicate',{'id':rack['id'],'name':'Duplicated passive rack Ω','includeConnections':True}).json()
        copied=self.snapshot();copied_rows=by_id(copied)
        for collection in collections:
            for identity,row in before_rows[collection].items():
                self.assertEqual(copied_rows[collection][identity],row,'Duplication changed the original '+collection)
        new_racks=set(copied_rows['racks'])-set(before_rows['racks'])
        new_devices=set(copied_rows['devices'])-set(before_rows['devices'])
        new_ports=set(copied_rows['ports'])-set(before_rows['ports'])
        self.assertEqual((len(new_racks),len(new_devices),len(new_ports)),(1,1,2))
        clone=copied_rows['devices'][next(iter(new_devices))]
        cloned=clone['properties'][KEY]
        self.assertEqual(clone['rackId'],next(iter(new_racks)))
        self.assertEqual(cloned['version'],1);self.assertEqual(len(cloned['nodes']),1)
        self.assertNotEqual(cloned['nodes'][0]['id'],layout['nodes'][0]['id'])
        self.assertEqual(set(cloned['nodes'][0]['ports']),new_ports)
        self.assertFalse(set(cloned['nodes'][0]['ports']) & set(layout['nodes'][0]['ports']))
        for key in ('kind','name','source'):
            self.assertEqual(cloned['nodes'][0][key],layout['nodes'][0][key])
        self.assertEqual(copied_rows['connections'],before_rows['connections'],
                         'An internal step is not a cable and outside cables are not copied')
        # Native preview/ACK uses the duplicate's complete journal, including
        # new devices with their remapped property. No artificial inverse rows.
        undone=self.inverse(made['operationId'])
        self.assertEqual(by_id(self.snapshot()),before_rows)
        self.assertEqual(self.stored_layout(original),layout)
        self.inverse(undone['operationId'],redo=True)
        self.assertEqual(by_id(self.snapshot()),copied_rows,
                         'Redo must restore the exact copied UUIDs and remapped topology')
        self.assertEqual(self.stored_layout(original),layout)
        self.assertEqual({c['id'] for c in self.snapshot()['connections']},{c['id'] for c in cables})
        self.observations.append(dict(case=self._testMethodName,sourcePorts=2,sourceMapExact=True,
            copiedRackAndDeviceIdsNew=True,copiedNodeAndTerminalIdsRemapped=True,
            externalCablesNotCopied=True,originalEightCollectionsPreserved=True,
            nativeDuplicateJournalUndoRedo=True,redoRestoresSameCopiedIdsAndMap=True))

    def test_native_hardware_catalog_map_adoption_undo_redo_preserves_sealed_ports(self):
        _,_,_,rack=self.hierarchy()
        made=self.command('device.createHardware',{'profileKey':'selected-nb-d9eff11e7e0c11f7',
            'profileVersion':'selected506k-20261101-v1','rackId':rack['id'],'name':'Catalog map compensation literal Ω <img>'}).json()
        panel=next(d for d in self.snapshot()['devices'] if d['id']==made['result']['resourceId'])
        before=self.snapshot()
        self.assertNotIn(KEY,panel['properties'])
        adopted=self.set_layout(panel,{'fromCatalog':True}).json()
        mapped=self.snapshot();canonical=self.stored_layout(panel)
        self.assertEqual(canonical['version'],1)
        self.assertEqual(len(canonical['nodes']),24)
        self.assertEqual(len({n['id'] for n in canonical['nodes']}),24)
        self.assertTrue(all(n['source']=='catalog' and n['kind']=='data' for n in canonical['nodes']))
        self.assertEqual(mapped['ports'],before['ports'])
        self.assertEqual(mapped['portGroups'],before['portGroups'])
        changed=next(d for d in mapped['devices'] if d['id']==panel['id'])
        self.assertEqual(changed,{**panel,'properties':{**panel['properties'],KEY:canonical}})
        undo=self.inverse(adopted['operationId'])
        restored=self.snapshot()
        for collection in ('racks','devices','portGroups','ports','connections'):
            self.assertEqual(restored[collection],before[collection],collection)
        self.inverse(undo['operationId'],redo=True)
        after=self.snapshot()
        for collection in ('racks','devices','portGroups','ports','connections'):
            self.assertEqual(after[collection],mapped[collection],collection)
        self.assertEqual(self.stored_layout(panel),canonical)
        self.observations.append(dict(case=self._testMethodName,profileKey='selected-nb-d9eff11e7e0c11f7',
            catalogPairs=24,typedCatalogMapOnlyChange=True,sealedPortsAndMetadataExact=True,
            nativeCatalogAdoptionJournalUndoRedo=True,redoSameNodeAndTerminalIds=True))


CASES = {
    'data-minimal':'test_data_dose_two_cables_persists_internal_step_and_traces_real_ids',
    'data-idc-catalog':'test_idc_catalog_factory_pairs_and_three_external_cables',
    'ac-directed':'test_ac_distribution_and_ats_keep_directed_alternatives_unverified',
    'invalid-atomic':'test_closed_json_invalid_references_and_reserved_property_are_atomic',
    'ac-invalid':'test_ac_invalid_roles_types_selection_and_duplicate_members_are_atomic',
    'authorization':'test_read_edit_scopes_revocation_and_trace_headers',
    'lifecycle-duplicate':'test_retype_reduction_requires_explicit_map_removal_and_duplicate_remaps',
    'replay-persistence':'test_replay_conflict_second_actor_and_process_restart_preserve_layout',
    'compensation':'test_native_compensation_undo_redo_restores_typed_map_and_keeps_cables',
    'legacy-reserved':'test_legacy_archive_must_reject_reserved_map_instead_of_promoting_it',
    'archive-roundtrip':'test_archive_v2_feature_roundtrip_preserves_ids_and_maps_in_new_empty_house',
    'continuity-controls':'test_unmapped_optical_active_hardware_and_documented_cycle_controls',
    'duplicate-compensation':'test_native_duplicate_undo_redo_preserves_original_and_remaps_new_topology',
    'catalog-compensation':'test_native_hardware_catalog_map_adoption_undo_redo_preserves_sealed_ports',
}


def main():
    parser = argparse.ArgumentParser()
    for name in ('workspace','candidate','output'):
        parser.add_argument('--'+name, type=Path, required=True)
    parser.add_argument('--expected-manifest-sha256', required=True)
    parser.add_argument('--case', choices=CASES, action='append')
    args = parser.parse_args()
    workspace = args.workspace.resolve(strict=True)
    output = args.output.resolve()
    if output.exists() or not output.is_relative_to((ROOT/'.local').resolve()):
        parser.error('Output must be a NEW private directory under this checkout .local')
    try:
        manifest = candidate_inputs(args.candidate, args.expected_manifest_sha256)
    except (ValueError, KeyError, TypeError, OSError) as error:
        parser.error(str(error))
    output.mkdir(parents=True, exist_ok=False)
    pg.protect_directory(output)
    pins = {path.relative_to(ROOT).as_posix():sha(path) for path in SOURCES}
    for source in SOURCES:
        target = output/'sources'/source.relative_to(ROOT)
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(source.read_bytes())
    dll = args.candidate.resolve()/'server/RackClick.Server.dll'
    configure(workspace, output, dll)
    lab = ApiLab('i07-topology-api')
    TopologyApi.lab, TopologyApi.schema = lab, manifest['schema']
    TopologyApi.observations = []
    TopologyApi.fixtures_ready = 0
    selected = args.case or list(CASES)
    started = time.monotonic()
    record = dict(result='FAIL', schemaVersion=manifest['schema'], startedUtcMeasured=datetime.now(timezone.utc).isoformat(),
        platform=platform.platform(), externalManifestSha256=args.expected_manifest_sha256.lower(),
        serverSha256=sha(dll), frontendSha256=sha(args.candidate/'frontend/app.js'), candidateFileCount=len(manifest['files']),
        sourcePins=pins, selectedCases=selected, fixture='New synthetic PG17 bootstrap; mutations and reads use real HTTP',
        freshCluster=True, restrictedRuntime=False, separateOwner=True, buildExecuted=False, productModified=False,
        installed=False, edgeStarted=False, dAccessed=False, vmAccessed=False, realQaAccessed=False)
    try:
        with lab, (output/'tests.private.log').open('w', encoding='utf-8') as log:
            result = unittest.TextTestRunner(stream=log, verbosity=2, resultclass=ApiResult).run(
                unittest.TestSuite(TopologyApi(CASES[name]) for name in selected))
            record.update(result='PASS' if result.wasSuccessful() else 'FAIL', testsRun=result.testsRun,
                failures=len(result.failures), errors=len(result.errors), cases=result.records,
                observations=TopologyApi.observations, fixturesReady=TopologyApi.fixtures_ready,
                stoppedAfterSetupFailure=result.shouldStop and result.testsRun<len(selected),
                restrictedRuntime=TopologyApi.fixtures_ready==result.testsRun and result.testsRun>0,
                postgresql=lab.sql('postgres','SHOW server_version'))
    except Exception as error:
        import traceback
        (output/'failure.private.log').write_text(traceback.format_exc(), encoding='utf-8')
        record['fixtureFailureType'] = type(error).__name__
    finally:
        try:
            candidate_inputs(args.candidate, args.expected_manifest_sha256)
            record['candidateUnchanged'] = True
        except Exception:
            record.update(candidateUnchanged=False,result='FAIL')
        record.update(labStopped=not lab.running, serversStarted=len(lab.servers), serversStopped=all(s.process.poll() is not None for s in lab.servers),
                      seconds=round(time.monotonic()-started,3), testSourceSha256=sha(Path(__file__)))
        (output/'result.json').write_text(json.dumps(record,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    print(json.dumps({key:value for key,value in record.items() if key not in ('cases','sourcePins')},ensure_ascii=False))
    return 0 if record['result']=='PASS' and record['labStopped'] and record['serversStopped'] else 1


if __name__ == '__main__':
    raise SystemExit(main())
