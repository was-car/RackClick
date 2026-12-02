-- Execute as the actual isolated runtime, never as owner/superuser. Read only.
DO $$ BEGIN
 IF NOT EXISTS(SELECT 1 FROM pg_roles r JOIN pg_database d ON d.datname=current_database()
   WHERE r.rolname=current_user AND r.oid<>d.datdba AND NOT r.rolsuper AND NOT r.rolcreatedb
     AND NOT r.rolcreaterole AND NOT r.rolbypassrls AND NOT r.rolreplication
     AND NOT EXISTS(SELECT 1 FROM pg_auth_members m WHERE m.member=r.oid))
   OR has_schema_privilege(current_user,'public','CREATE')
   OR has_database_privilege(current_user,current_database(),'CREATE,TEMP')
   OR has_table_privilege(current_user,'public.inventory_device','TRUNCATE')
   OR has_table_privilege(current_user,'public.inventory_port','TRUNCATE')
   OR has_table_privilege(current_user,'public.inventory_port_group','TRUNCATE')
 THEN RAISE EXCEPTION 'Runtime ownership/DDL privileges are excessive'; END IF;
 IF EXISTS(SELECT 1 FROM unnest(ARRAY[
   'public.rc_internal_json_compact_size(jsonb,integer)',
   'public.rc_internal_topology_valid(uuid,uuid,uuid,jsonb)',
   'public.rc_internal_topology_lock_owner()',
   'public.rc_internal_topology_check_final()',
   'public.rc_comp_journal_effect_valid(uuid)']) names(signature)
   LEFT JOIN pg_proc p ON p.oid=to_regprocedure(names.signature)
   WHERE p.oid IS NULL OR p.prosecdef OR p.proconfig IS NULL
     OR NOT has_function_privilege(current_user,p.oid,'EXECUTE'))
 THEN RAISE EXCEPTION 'Schema51 invoker function boundary changed'; END IF;
 IF (SELECT count(*) FROM pg_trigger WHERE tgname IN(
     'inventory_internal_topology_device','inventory_internal_topology_port','inventory_internal_topology_group')
     AND tgdeferrable AND tginitdeferred AND tgenabled='O')<>3
   OR (SELECT count(*) FROM pg_trigger WHERE tgname IN(
     'inventory_internal_topology_lock_device','inventory_internal_topology_lock_port','inventory_internal_topology_lock_group')
     AND NOT tgdeferrable AND tgenabled='O')<>3
 THEN RAISE EXCEPTION 'Schema51 native trigger boundary changed'; END IF;
 RAISE NOTICE 'I07 runtime: nonowner, no DDL/TEMP/TRUNCATE, 5 invoker functions, 3 locks/3 deferred guards';
END $$;
