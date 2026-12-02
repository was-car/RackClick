-- Owner-only schema50 fixture. Caller owns an outer transaction and rollback.
-- Execute this definition, then parameterized:
-- SELECT pg_temp.i07_preflight51(@migration_sql);
-- @migration_sql = File.ReadAllText(actual database/051-inventory-internal-topology.sql).
-- On return schema51 is installed INSIDE caller transaction; caller can run
-- SchemaMigrations.Apply twice and assert unchanged receipts/state, then rollback.
CREATE FUNCTION pg_temp.i07_preflight51(migration_sql text) RETURNS void
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE h uuid; c uuid:=gen_random_uuid(); rack uuid:=gen_random_uuid(); d uuid:=gen_random_uuid();
        value jsonb; original_definition text; constraint_name text; receipts jsonb;
BEGIN
 IF (SELECT count(*) FROM public.schema_migration)<>50
    OR (SELECT max(version) FROM public.schema_migration)<>50
    OR to_regprocedure('public.rc_internal_topology_valid(uuid,uuid,uuid,jsonb)') IS NOT NULL
 THEN RAISE EXCEPTION 'Preflight fixture requires exact schema50'; END IF;
 SELECT pg_get_functiondef('public.rc_comp_journal_effect_valid(uuid)'::regprocedure) INTO original_definition;
 SELECT jsonb_agg(to_jsonb(m) ORDER BY m.version) INTO receipts FROM public.schema_migration m;
 SELECT id INTO h FROM public.systemhaus;
 IF h IS NULL THEN h:=gen_random_uuid(); INSERT INTO public.systemhaus(id,name) VALUES(h,'I07 collision fixture'); END IF;
 INSERT INTO public.customer(id,systemhaus_id,name) VALUES(c,h,'I07 collision fixture');
 INSERT INTO public.inventory_rack(id,systemhaus_id,customer_id,name,size_u) VALUES(rack,h,c,'I07 collision fixture',42);
 INSERT INTO public.inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order)
 VALUES(d,h,c,'rackEquipment',rack,'I07 collision fixture',1,0);
 FOR value IN SELECT payload FROM (VALUES('null'::jsonb),('{}'::jsonb),('{"version":1,"nodes":[]}'::jsonb)) samples(payload) LOOP
   UPDATE public.inventory_device SET properties=jsonb_build_object('rackclickInternalTopologyV1',value) WHERE id=d;
   BEGIN
     EXECUTE migration_sql;
     RAISE EXCEPTION 'Legacy collision was promoted';
   EXCEPTION WHEN check_violation THEN
     GET STACKED DIAGNOSTICS constraint_name=CONSTRAINT_NAME;
     IF constraint_name IS DISTINCT FROM 'inventory_internal_topology_legacy_collision' THEN RAISE; END IF;
   END;
   IF (SELECT properties FROM public.inventory_device WHERE id=d)
        IS DISTINCT FROM jsonb_build_object('rackclickInternalTopologyV1',value)
      OR (SELECT jsonb_agg(to_jsonb(m) ORDER BY m.version) FROM public.schema_migration m) IS DISTINCT FROM receipts
      OR pg_get_functiondef('public.rc_comp_journal_effect_valid(uuid)'::regprocedure) IS DISTINCT FROM original_definition
      OR to_regprocedure('public.rc_comp_journal_effect_valid_v50(uuid)') IS NOT NULL
      OR to_regprocedure('public.rc_internal_topology_valid(uuid,uuid,uuid,jsonb)') IS NOT NULL
      OR to_regprocedure('public.rc_internal_json_compact_size(jsonb,integer)') IS NOT NULL
      OR EXISTS(SELECT 1 FROM pg_trigger WHERE tgname LIKE 'inventory_internal_topology_%')
   THEN RAISE EXCEPTION 'Rejected upgrade left data/receipt/DDL effects'; END IF;
 END LOOP;
 UPDATE public.inventory_device SET properties='{}' WHERE id=d;
 EXECUTE migration_sql;
 INSERT INTO public.schema_migration(version,digest) VALUES(51,upper(encode(sha256(convert_to(migration_sql,'UTF8')),'hex')));
 IF public.rc_internal_topology_valid(h,c,d,'{"version":1,"nodes":[]}') IS NOT TRUE
    OR (SELECT jsonb_agg(to_jsonb(m) ORDER BY m.version) FROM public.schema_migration m WHERE version<=50) IS DISTINCT FROM receipts
    OR NOT EXISTS(SELECT 1 FROM pg_trigger WHERE tgname='inventory_internal_topology_device' AND tgdeferrable AND tginitdeferred)
 THEN RAISE EXCEPTION 'Schema51 upgrade did not retain history/final constraint'; END IF;
 RAISE NOTICE 'I07 preflight: null/object/apparently-valid collisions rolled back; clean upgrade retained 50 receipts';
END;
$$;
