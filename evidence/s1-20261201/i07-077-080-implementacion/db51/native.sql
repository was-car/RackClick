-- I07 native behavior fixture. Coordinator executes on the identified PG17 lab.
-- Breaks caught: missing/loose DB51 validator, missing child deferred validation,
-- cross-device/shared ports, forged catalog metadata, AC role/DC acceptance.
-- No real rows selected except the installation's Systemhaus identity. ROLLBACK.
BEGIN ISOLATION LEVEL READ COMMITTED;
SET LOCAL search_path=pg_catalog,public;
DO $$
DECLARE h uuid; c uuid:=gen_random_uuid(); rack uuid:=gen_random_uuid();
 d uuid:=gen_random_uuid(); other_d uuid:=gen_random_uuid(); hardware uuid:=gen_random_uuid();
 g uuid:=gen_random_uuid(); pg uuid:=gen_random_uuid();
 p1 uuid:=gen_random_uuid(); p2 uuid:=gen_random_uuid(); p3 uuid:=gen_random_uuid();
 ai1 uuid:=gen_random_uuid(); ai2 uuid:=gen_random_uuid(); ao1 uuid:=gen_random_uuid(); ao2 uuid:=gen_random_uuid();
 n uuid:=gen_random_uuid(); data_map jsonb; ac_map jsonb; wrong jsonb; sample record; a uuid; b uuid;
 count_checks integer:=0;
BEGIN
 -- Literal compact UTF8 sizes were counted independently: 41 and19 bytes.
 IF public.rc_internal_json_compact_size('{"a":" : , ä😃","n":1,"b":[true,null]}')<>41
    OR public.rc_internal_json_compact_size('{"n":"ä : , 😃"}')<>19
    OR public.rc_internal_json_compact_size(jsonb_build_object('x',repeat('x',8184)))<>8192
    OR public.rc_internal_json_compact_size(jsonb_build_object('x',repeat('x',8185)))<>8193
    OR public.rc_internal_json_compact_size(to_jsonb(repeat('x',65535)))<>65537
    OR public.rc_internal_json_compact_size('{}'::jsonb,65)<>65537
 THEN RAISE EXCEPTION 'Compact UTF8 token sizing changed literals/bounds'; END IF;
 count_checks:=count_checks+6;
 SELECT id INTO h FROM public.systemhaus;
 IF h IS NULL THEN h:=gen_random_uuid(); INSERT INTO public.systemhaus(id,name) VALUES(h,'I07 native synthetic'); END IF;
 INSERT INTO public.customer(id,systemhaus_id,name) VALUES(c,h,'I07 native synthetic');
 INSERT INTO public.inventory_rack(id,systemhaus_id,customer_id,name,size_u) VALUES(rack,h,c,'I07 synthetic rack',42);
 INSERT INTO public.inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order)
 VALUES(d,h,c,'rackEquipment',rack,'I07 generic passive',1,0),(other_d,h,c,'rackEquipment',rack,'I07 other',1,1);
 INSERT INTO public.inventory_port_group(id,systemhaus_id,customer_id,device_id,type,sort_order)
 VALUES(g,h,c,d,'rj45',0),(pg,h,c,d,'power',1);
 INSERT INTO public.inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order)
 VALUES(p1,h,c,d,g,'rj45',1,0),(p2,h,c,d,g,'rj45',2,1),(p3,h,c,d,g,'rj45',3,2);
 INSERT INTO public.inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,power_role)
 VALUES(ai1,h,c,d,pg,'power',1,0,'inlet'),(ai2,h,c,d,pg,'power',2,1,'inlet'),
       (ao1,h,c,d,pg,'power',3,2,'outlet'),(ao2,h,c,d,pg,'power',4,3,'outlet');
 data_map:=jsonb_build_object('version',1,'nodes',jsonb_build_array(jsonb_build_object(
   'id',n,'kind','data','name','<literal & paso>','source','manual','ports',jsonb_build_array(p1,p2))));
 ac_map:=jsonb_build_object('version',1,'nodes',jsonb_build_array(jsonb_build_object(
   'id',gen_random_uuid(),'kind','ac','name','ATS documented alternatives','source','manual',
   'inputs',jsonb_build_array(ai1,ai2),'outputs',jsonb_build_array(ao1,ao2),'selection','unknown')));
 IF public.rc_internal_topology_valid(h,c,d,data_map) IS NOT TRUE THEN RAISE EXCEPTION 'valid data1to1 rejected'; END IF;
 IF public.rc_internal_topology_valid(h,c,d,ac_map) IS NOT TRUE THEN RAISE EXCEPTION 'valid ATS alternatives rejected'; END IF;
 IF public.rc_internal_topology_valid(h,c,other_d,data_map) IS NOT FALSE THEN RAISE EXCEPTION 'cross-device members accepted'; END IF;
 count_checks:=count_checks+3;
 FOR sample IN SELECT * FROM (VALUES
  ('version',jsonb_set(data_map,'{version}','2')),
  ('extra-root',data_map||'{"arbitrary":true}'::jsonb),
  ('extra-node',jsonb_set(data_map,'{nodes,0,arbitrary}','true')),
  ('null', 'null'::jsonb),
  ('nil-node',jsonb_set(data_map,'{nodes,0,id}','"00000000-0000-0000-0000-000000000000"')),
  ('bad-uuid',jsonb_set(data_map,'{nodes,0,ports,1}','"bad"')),
  ('same-port',jsonb_set(data_map,'{nodes,0,ports,1}',to_jsonb(p1))),
  ('catalog-on-generic',jsonb_set(data_map,'{nodes,0,source}','"catalog"')),
  ('three-data-ports',jsonb_set(data_map,'{nodes,0,ports}',jsonb_build_array(p1,p2,p3))),
  ('empty-name',jsonb_set(data_map,'{nodes,0,name}','""')),
  ('long-name',jsonb_set(data_map,'{nodes,0,name}',to_jsonb(repeat('x',121)))),
  ('duplicate-node',jsonb_set(data_map,'{nodes}',(data_map->'nodes')||(data_map->'nodes'))),
  ('shared-members',jsonb_set(data_map,'{nodes}',(data_map->'nodes')||jsonb_build_array(jsonb_build_object(
     'id',gen_random_uuid(),'kind','data','name','Other','source','manual','ports',jsonb_build_array(p2,p3))))),
  ('ac-active-feed',jsonb_set(ac_map,'{nodes,0,selection}','"first"')),
  ('ac-no-input',jsonb_set(ac_map,'{nodes,0,inputs}','[]')),
  ('ac-data-input',jsonb_set(ac_map,'{nodes,0,inputs}',jsonb_build_array(p1))),
  ('ac-inlet-as-output',jsonb_set(ac_map,'{nodes,0,outputs}',jsonb_build_array(ai1))),
  ('ac-shared-input-output',jsonb_set(ac_map,'{nodes,0,outputs}',jsonb_build_array(ai1,ao1)))
 ) failures(label,payload) LOOP
   IF public.rc_internal_topology_valid(h,c,d,sample.payload) IS NOT FALSE THEN RAISE EXCEPTION 'invalid map accepted: %',sample.label; END IF;
   count_checks:=count_checks+1;
 END LOOP;
 UPDATE public.inventory_device SET properties=jsonb_build_object('rackclickInternalTopologyV1',data_map) WHERE id=d;
 SET CONSTRAINTS ALL IMMEDIATE;
 SET CONSTRAINTS ALL DEFERRED;
 -- Exactly8192 ordinary compact bytes remain valid while a separate map exists.
 UPDATE public.inventory_device SET properties=jsonb_build_object('x',repeat('x',8184),'rackclickInternalTopologyV1',data_map) WHERE id=d;
 SET CONSTRAINTS ALL IMMEDIATE;
 SET CONSTRAINTS ALL DEFERRED;
 BEGIN
   UPDATE public.inventory_device SET properties=jsonb_build_object('x',repeat('x',8185),'rackclickInternalTopologyV1',data_map) WHERE id=d;
   SET CONSTRAINTS ALL IMMEDIATE;
   RAISE EXCEPTION 'Ordinary properties budget exceeded';
 EXCEPTION WHEN check_violation THEN count_checks:=count_checks+1;
 END;
 UPDATE public.inventory_device SET properties=jsonb_build_object('rackclickInternalTopologyV1',data_map) WHERE id=d;
 count_checks:=count_checks+1;
 BEGIN
   DELETE FROM public.inventory_port WHERE id=p2;
   SET CONSTRAINTS ALL IMMEDIATE;
   RAISE EXCEPTION 'dangling port delete accepted';
 EXCEPTION WHEN check_violation THEN count_checks:=count_checks+1;
 END;
 IF NOT EXISTS(SELECT 1 FROM public.inventory_port WHERE id=p2) THEN RAISE EXCEPTION 'delete failure leaked port deletion'; END IF;
 BEGIN
   UPDATE public.inventory_port_group SET type='sfp' WHERE id=g;
   UPDATE public.inventory_port SET type='sfp' WHERE group_id=g;
   SET CONSTRAINTS ALL IMMEDIATE;
   RAISE EXCEPTION 'data retype accepted';
 EXCEPTION WHEN check_violation THEN count_checks:=count_checks+1;
 END;
 -- Clearing relation explicitly and reducing the child in the same transaction
 -- is allowed by a genuinely deferred final-state validator.
 UPDATE public.inventory_device SET properties=jsonb_build_object('rackclickInternalTopologyV1','{"version":1,"nodes":[]}'::jsonb) WHERE id=d;
 DELETE FROM public.inventory_port WHERE id=p2;
 SET CONSTRAINTS ALL IMMEDIATE;
 count_checks:=count_checks+1;
 SET CONSTRAINTS ALL DEFERRED;
 UPDATE public.inventory_device SET properties=jsonb_build_object('rackclickInternalTopologyV1',ac_map) WHERE id=d;
 SET CONSTRAINTS ALL IMMEDIATE;
 SET CONSTRAINTS ALL DEFERRED;
 BEGIN
   UPDATE public.inventory_port SET power_role='unspecified' WHERE id=ao1;
   SET CONSTRAINTS ALL IMMEDIATE;
   RAISE EXCEPTION 'AC role removal accepted';
 EXCEPTION WHEN check_violation THEN count_checks:=count_checks+1;
 END;
 BEGIN
   UPDATE public.inventory_port_group SET type='power_dc' WHERE id=pg;
   UPDATE public.inventory_port SET type='power_dc' WHERE group_id=pg;
   SET CONSTRAINTS ALL IMMEDIATE;
   RAISE EXCEPTION 'DC promoted to AC';
 EXCEPTION WHEN check_violation THEN count_checks:=count_checks+1;
 END;
 -- Immutable catalog authority: reviewed synthetic patchpanel revision, exact
 -- group/ordinal keys and native rows; declaredPassthrough is intentionally absent.
 INSERT INTO public.inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order,hardware_profile_key,properties)
 VALUES(hardware,h,c,'rackEquipment',rack,'I07 catalog fixture',1,2,'patchpanel-24','{"hardwareProfileVersion":"hw-reference-v1"}');
 FOR sample IN SELECT * FROM public.hardware_group_template WHERE profile_key='patchpanel-24' AND revision='hw-reference-v1' ORDER BY sort_order LOOP
   a:=gen_random_uuid();
   INSERT INTO public.inventory_port_group(id,systemhaus_id,customer_id,device_id,type,sort_order)
   VALUES(a,h,c,hardware,sample.type,sample.sort_order);
   INSERT INTO public.inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,face,power_role,properties)
   SELECT gen_random_uuid(),h,c,hardware,a,sample.type,k,k-1,sample.face,sample.power_role,
     jsonb_build_object('hardwareGroupKey',sample.group_key,'hardwarePortKey',sample.group_key||':'||k)
   FROM generate_series(1,sample.port_count) k;
 END LOOP;
 SELECT id INTO a FROM public.inventory_port WHERE device_id=hardware AND properties->>'hardwarePortKey'='front-patch:1';
 SELECT id INTO b FROM public.inventory_port WHERE device_id=hardware AND properties->>'hardwarePortKey'='rear-patch:1';
 wrong:=jsonb_build_object('version',1,'nodes',jsonb_build_array(jsonb_build_object(
   'id',gen_random_uuid(),'kind','data','name','Exact catalog pair','source','catalog','ports',jsonb_build_array(a,b))));
 IF public.rc_internal_topology_valid(h,c,hardware,wrong) IS NOT TRUE THEN RAISE EXCEPTION 'exact catalog pair rejected'; END IF;
 count_checks:=count_checks+1;
 UPDATE public.inventory_device SET properties=properties||jsonb_build_object('rackclickInternalTopologyV1',wrong) WHERE id=hardware;
 SET CONSTRAINTS ALL IMMEDIATE;
 SET CONSTRAINTS ALL DEFERRED;
 BEGIN
   UPDATE public.inventory_port SET properties=jsonb_set(properties,'{hardwarePortKey}','"rear-patch:2"') WHERE id=b;
   SET CONSTRAINTS ALL IMMEDIATE;
   RAISE EXCEPTION 'forged catalog ordinal accepted';
 EXCEPTION WHEN check_violation THEN count_checks:=count_checks+1;
 END;
 -- Whole-owner removal remains valid and does not leave a separate topology row.
 DELETE FROM public.inventory_port WHERE device_id IN(d,hardware);
 DELETE FROM public.inventory_port_group WHERE device_id IN(d,hardware);
 DELETE FROM public.inventory_device WHERE id IN(d,hardware);
 SET CONSTRAINTS ALL IMMEDIATE;
 count_checks:=count_checks+1;
 RAISE NOTICE 'I07 native constraints: % checks passed; fixture rolls back',count_checks;
END $$;
ROLLBACK;
