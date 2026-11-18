-- Isolated inventory48 native transition component; not migration/installer.
-- Research before implementation (18.11.2026): contracts52-54, native journal
-- reducer/row frames and GroupTransition. Reuse PostgreSQL17 JSONB typed records,
-- closed nine-table identifiers and existing FK/constraint behavior. No new
-- extension/dependency, browser snapshots, UUID generation or UPSERT.
-- https://www.postgresql.org/docs/17/functions-json.html
-- https://www.postgresql.org/docs/17/ddl-generated-columns.html
-- https://www.postgresql.org/docs/17/explicit-locking.html
-- Caller owns house/customer/authority, complete scope union, reservations and
-- physical validation. This component does not establish inverse eligibility.
-- Coordinator observed RED22/22 in ApplyAsync, not its fixture/repository.

CREATE FUNCTION rc_comp_journal_transition_profile()
RETURNS TABLE(table_order integer,table_name text,insert_cols text[],update_cols text[])
LANGUAGE sql IMMUTABLE SET search_path=pg_catalog AS $$
 VALUES
 (1,'inventory_site',ARRAY['id','systemhaus_id','customer_id','name','properties'],ARRAY['name','properties']),
 (2,'inventory_building',ARRAY['id','systemhaus_id','customer_id','site_id','name','properties'],ARRAY['site_id','name','properties']),
 (3,'inventory_room',ARRAY['id','systemhaus_id','customer_id','building_id','name','properties'],ARRAY['building_id','name','properties']),
 (4,'inventory_rack',ARRAY['id','systemhaus_id','customer_id','room_id','name','location','size_u','properties','hardware_profile_key'],ARRAY['room_id','name','location','size_u','properties']),
 (5,'inventory_device',ARRAY['id','systemhaus_id','customer_id','kind','rack_id','room_id','name','size_u','sort_order','poe_budget','properties','hardware_profile_key','mount_parent_id','mount_slot_key'],ARRAY['rack_id','room_id','name','size_u','sort_order','poe_budget','properties']),
 (6,'inventory_port_group',ARRAY['id','systemhaus_id','customer_id','device_id','type','name','prefix','sort_order'],ARRAY['type','name','prefix','sort_order']),
 (7,'inventory_port',ARRAY['id','systemhaus_id','customer_id','device_id','group_id','type','gn','sort_order','label','status','poe','watts','color','face','power_role','properties'],ARRAY['type','sort_order','label','status','poe','watts','color','face','power_role','properties']),
 (8,'inventory_connection',ARRAY['id','systemhaus_id','customer_id','note','color','patch','properties','created_at'],ARRAY['note','color','patch','properties']),
 (9,'inventory_connection_endpoint',ARRAY['systemhaus_id','customer_id','connection_id','ordinal','port_id'],ARRAY['port_id']);
$$;

CREATE FUNCTION rc_comp_journal_transition_require_source(p_operation uuid,p_house uuid,p_customer uuid,p_actor uuid)
RETURNS void LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE j public.inventory_compensation_journal_document%ROWTYPE; d public.inventory_compensation_journal_rows_document%ROWTYPE;
        profile_row record; permitted text[];
BEGIN
 IF current_setting('transaction_isolation')<>'read committed'
 THEN RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_transaction_invalid'; END IF;
 IF coalesce(current_setting('rackclick.compensation_journal_context',true),'')<>''
 THEN RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_journal_capture_active'; END IF;
 SELECT * INTO j FROM public.inventory_compensation_journal_document
  WHERE operation_id=p_operation AND systemhaus_id=p_house AND customer_id=p_customer AND actor_id=p_actor;
 SELECT * INTO d FROM public.inventory_compensation_journal_rows_document
  WHERE evidence_id=p_operation AND source_operation_id=p_operation AND systemhaus_id=p_house AND customer_id=p_customer AND actor_id=p_actor;
 IF j.operation_id IS NULL OR d.evidence_id IS NULL
 THEN RAISE EXCEPTION USING ERRCODE='P0002',MESSAGE='not_found'; END IF;
 IF j.direction<>'original' OR j.original_operation_id<>p_operation OR j.causal_operation_id<>p_operation
   OR j.command='operations.compensate' OR d.source_command IS DISTINCT FROM j.command
   OR d.source_request_id IS DISTINCT FROM j.request_id OR d.resource_id IS DISTINCT FROM j.resource_id
   OR d.before_revision IS DISTINCT FROM j.before_revision OR d.after_revision IS DISTINCT FROM j.after_revision
   OR d.source_result_sha256 IS DISTINCT FROM j.source_result_sha256 OR d.capture_xid IS DISTINCT FROM j.capture_xid
   OR d.row_schema_profile<>'inventory48-journal-v2' OR NOT public.rc_comp_journal_storage_valid(p_operation)
 THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_journal_transition_evidence_invalid'; END IF;
 -- Root/parts are verified by the C# repository before admission. These are
 -- per-table writable-column profiles, not a replacement for command semantics.
 FOR profile_row IN SELECT * FROM public.rc_comp_journal_transition_profile() LOOP
   permitted:=profile_row.update_cols;
   IF profile_row.table_name='inventory_port' THEN permitted:=permitted||ARRAY['connector_family']; END IF;
   IF EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row b
     JOIN public.inventory_compensation_journal_rows_row a ON a.evidence_id=b.evidence_id AND a.phase='after'
       AND a.table_name=b.table_name AND a.row_id=b.row_id AND a.row_ordinal=b.row_ordinal
     WHERE b.evidence_id=p_operation AND b.phase='before' AND b.table_name=profile_row.table_name
       AND (b.row_data-permitted) IS DISTINCT FROM (a.row_data-permitted))
   THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_journal_transition_evidence_invalid'; END IF;
 END LOOP;
END $$;

CREATE FUNCTION rc_comp_journal_transition_lock(p_operation uuid,p_house uuid,p_customer uuid,p_actor uuid)
RETURNS void LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE profile_row record; predicate text; ordering text; dummy integer;
BEGIN
 PERFORM public.rc_comp_journal_transition_require_source(p_operation,p_house,p_customer,p_actor);
 -- Caller already locked the union of payload+anchors in this same order.
 -- These existing delta-row locks are reentrant, and never pretend to lock an
 -- absent UUID. A subsequent INSERT still relies on global PK/FK enforcement.
 FOR profile_row IN SELECT * FROM public.rc_comp_journal_transition_profile() ORDER BY table_order LOOP
   IF profile_row.table_name='inventory_connection_endpoint' THEN
     predicate:='t.connection_id=r.row_id AND t.ordinal=r.row_ordinal';ordering:='t.connection_id,t.ordinal';
   ELSE predicate:='t.id=r.row_id';ordering:='t.id'; END IF;
   FOR dummy IN EXECUTE format($query$
     SELECT 1 FROM public.%I t WHERE t.systemhaus_id=$2 AND t.customer_id=$3 AND EXISTS(
       SELECT 1 FROM public.inventory_compensation_journal_rows_row r WHERE r.evidence_id=$1
         AND r.phase IN ('before','after') AND r.table_name=$4 AND %s)
       ORDER BY %s FOR UPDATE OF t
     $query$,profile_row.table_name,predicate,ordering)
     USING p_operation,p_house,p_customer,profile_row.table_name LOOP NULL; END LOOP;
 END LOOP;
END $$;

CREATE FUNCTION rc_comp_journal_transition_match(p_operation uuid,p_house uuid,p_customer uuid,p_after_original boolean)
RETURNS boolean LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE profile_row record; expected_phase text; other_phase text; predicate text; current_data text; matches boolean;
BEGIN
 IF p_after_original IS NULL THEN RETURN false; END IF;
 expected_phase:=CASE WHEN p_after_original THEN 'after' ELSE 'before' END;
 other_phase:=CASE WHEN p_after_original THEN 'before' ELSE 'after' END;
 FOR profile_row IN SELECT * FROM public.rc_comp_journal_transition_profile() ORDER BY table_order LOOP
   IF profile_row.table_name='inventory_connection_endpoint' THEN predicate:='t.connection_id=r.row_id AND t.ordinal=r.row_ordinal';
   ELSE predicate:='t.id=r.row_id'; END IF;
   current_data:='to_jsonb(t)';
   IF profile_row.table_name='inventory_connection' THEN
     current_data:=$expr$to_jsonb(t)||jsonb_build_object('created_at',to_char(t.created_at AT TIME ZONE 'UTC','YYYY-MM-DD"T"HH24:MI:SS.US"+00:00"'))$expr$;
   END IF;
   EXECUTE format($query$
     SELECT NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row r
       WHERE r.evidence_id=$1 AND r.phase=$4 AND r.table_name=$5 AND NOT EXISTS(
         SELECT 1 FROM public.%I t WHERE t.systemhaus_id=$2 AND t.customer_id=$3 AND %s
           AND (%s) IS NOT DISTINCT FROM r.row_data))
       AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row r
         WHERE r.evidence_id=$1 AND r.phase=$6 AND r.table_name=$5
           AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row expected
             WHERE expected.evidence_id=$1 AND expected.phase=$4 AND expected.table_name=$5
               AND expected.row_id=r.row_id AND expected.row_ordinal=r.row_ordinal)
           AND EXISTS(SELECT 1 FROM public.%I t WHERE %s))
       AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_event r
         WHERE r.operation_id=$1 AND r.table_name=$5
           AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row any_state
             WHERE any_state.evidence_id=$1 AND any_state.phase IN ('before','after') AND any_state.table_name=$5
               AND any_state.row_id=r.row_id AND any_state.row_ordinal=r.row_ordinal)
           AND EXISTS(SELECT 1 FROM public.%I t WHERE %s))
     $query$,profile_row.table_name,predicate,current_data,profile_row.table_name,predicate,profile_row.table_name,predicate)
     INTO matches USING p_operation,p_house,p_customer,expected_phase,profile_row.table_name,other_phase;
   IF matches IS NOT TRUE THEN RETURN false; END IF;
 END LOOP;
 RETURN true;
END $$;

CREATE FUNCTION rc_comp_journal_transition_apply(p_operation uuid,p_house uuid,p_customer uuid,p_actor uuid,p_redo boolean)
RETURNS void LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE profile_row record; source_phase text; target_phase text; predicate text; columns_sql text; selected_sql text;
        assignments_sql text; affected bigint; candidate uuid; inserted bigint; expected_count bigint;
BEGIN
 PERFORM public.rc_comp_journal_transition_require_source(p_operation,p_house,p_customer,p_actor);
 IF p_redo IS NULL THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_journal_transition_evidence_invalid'; END IF;
 source_phase:=CASE WHEN p_redo THEN 'before' ELSE 'after' END;
 target_phase:=CASE WHEN p_redo THEN 'after' ELSE 'before' END;
 IF NOT public.rc_comp_journal_transition_match(p_operation,p_house,p_customer,NOT p_redo)
 THEN RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_state_conflict'; END IF;
 -- Child first. Every connection endpoint cascade must have been enumerated;
 -- unknown endpoints are rejected rather than removed implicitly by its FK.
 FOR profile_row IN SELECT * FROM public.rc_comp_journal_transition_profile() ORDER BY table_order DESC LOOP
   IF profile_row.table_name='inventory_connection_endpoint' THEN predicate:='t.connection_id=r.row_id AND t.ordinal=r.row_ordinal';
   ELSE predicate:='t.id=r.row_id'; END IF;
   IF profile_row.table_name='inventory_connection' AND EXISTS(
     SELECT 1 FROM public.inventory_compensation_journal_rows_row r JOIN public.inventory_connection_endpoint ep ON ep.connection_id=r.row_id
      WHERE r.evidence_id=p_operation AND r.phase=source_phase AND r.table_name='inventory_connection'
        AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row target WHERE target.evidence_id=p_operation
          AND target.phase=target_phase AND target.table_name='inventory_connection' AND target.row_id=r.row_id))
   THEN RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_state_conflict'; END IF;
   IF profile_row.table_name='inventory_device' THEN
     LOOP
       DELETE FROM public.inventory_device t USING public.inventory_compensation_journal_rows_row r
        WHERE r.evidence_id=p_operation AND r.phase=source_phase AND r.table_name='inventory_device' AND t.id=r.row_id
          AND t.systemhaus_id=p_house AND t.customer_id=p_customer
          AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row target WHERE target.evidence_id=p_operation
            AND target.phase=target_phase AND target.table_name='inventory_device' AND target.row_id=r.row_id)
          AND NOT EXISTS(SELECT 1 FROM public.inventory_device child WHERE child.mount_parent_id=t.id);
       GET DIAGNOSTICS affected=ROW_COUNT;
       IF affected=0 THEN
         IF EXISTS(SELECT 1 FROM public.inventory_device t JOIN public.inventory_compensation_journal_rows_row r ON r.row_id=t.id
           WHERE r.evidence_id=p_operation AND r.phase=source_phase AND r.table_name='inventory_device'
             AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row target WHERE target.evidence_id=p_operation
               AND target.phase=target_phase AND target.table_name='inventory_device' AND target.row_id=r.row_id))
         THEN RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_state_conflict'; END IF;
         EXIT;
       END IF;
     END LOOP;
   ELSE
     EXECUTE format($query$
       DELETE FROM public.%I t USING public.inventory_compensation_journal_rows_row r
        WHERE r.evidence_id=$1 AND r.phase=$4 AND r.table_name=$5 AND %s AND t.systemhaus_id=$2 AND t.customer_id=$3
          AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row target WHERE target.evidence_id=$1
            AND target.phase=$6 AND target.table_name=$5 AND target.row_id=r.row_id AND target.row_ordinal=r.row_ordinal)
       $query$,profile_row.table_name,predicate) USING p_operation,p_house,p_customer,source_phase,profile_row.table_name,target_phase;
   END IF;
 END LOOP;
 -- Parent first. Composite decoding stays in PG17, retaining numeric precision,
 -- NULL and timestamps. Generated columns are omitted and compared afterward.
 FOR profile_row IN SELECT * FROM public.rc_comp_journal_transition_profile() ORDER BY table_order LOOP
   SELECT string_agg(format('%I',col),',' ORDER BY n),string_agg(format('v.%I',col),',' ORDER BY n)
     INTO columns_sql,selected_sql FROM unnest(profile_row.insert_cols) WITH ORDINALITY cols(col,n);
   IF profile_row.table_name='inventory_device' THEN
     inserted:=0;
     SELECT count(*) INTO expected_count FROM public.inventory_compensation_journal_rows_row target
       WHERE target.evidence_id=p_operation AND target.phase=target_phase AND target.table_name='inventory_device'
         AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row prior WHERE prior.evidence_id=p_operation
           AND prior.phase=source_phase AND prior.table_name='inventory_device' AND prior.row_id=target.row_id);
     FOR candidate IN
       WITH RECURSIVE todo AS NOT MATERIALIZED(
         SELECT target.row_id,(target.row_data->>'mount_parent_id')::uuid AS parent_id
           FROM public.inventory_compensation_journal_rows_row target
           WHERE target.evidence_id=p_operation AND target.phase=target_phase AND target.table_name='inventory_device'
             AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row prior WHERE prior.evidence_id=p_operation
               AND prior.phase=source_phase AND prior.table_name='inventory_device' AND prior.row_id=target.row_id)),
       paths(id,depth) AS(
         SELECT root.row_id,1 FROM todo root WHERE root.parent_id IS NULL OR NOT EXISTS(SELECT 1 FROM todo parent WHERE parent.row_id=root.parent_id)
         UNION ALL SELECT child.row_id,parent.depth+1 FROM todo child JOIN paths parent ON child.parent_id=parent.id)
       SELECT id FROM paths ORDER BY depth,id
     LOOP
       -- Attempt every target INSERT even if another transaction raced for the
       -- UUID. Never infer ownership from a row appearing with matching bytes.
       EXECUTE format($query$
         INSERT INTO public.inventory_device(%s) SELECT %s FROM public.inventory_compensation_journal_rows_row target
          CROSS JOIN LATERAL jsonb_populate_record(NULL::public.inventory_device,target.row_data)v
          WHERE target.evidence_id=$1 AND target.phase=$2 AND target.table_name='inventory_device' AND target.row_id=$3
         $query$,columns_sql,selected_sql) USING p_operation,target_phase,candidate;
       GET DIAGNOSTICS affected=ROW_COUNT;
       IF affected<>1 THEN RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_state_conflict'; END IF;
       inserted:=inserted+1;
     END LOOP;
     IF inserted<>expected_count THEN RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_state_conflict'; END IF;
   ELSE
     EXECUTE format($query$
       INSERT INTO public.%I(%s) SELECT %s FROM public.inventory_compensation_journal_rows_row target
        CROSS JOIN LATERAL jsonb_populate_record(NULL::public.%I,target.row_data)v
        WHERE target.evidence_id=$1 AND target.phase=$2 AND target.table_name=$3
          AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row prior WHERE prior.evidence_id=$1
            AND prior.phase=$4 AND prior.table_name=$3 AND prior.row_id=target.row_id AND prior.row_ordinal=target.row_ordinal)
       $query$,profile_row.table_name,columns_sql,selected_sql,profile_row.table_name)
       USING p_operation,target_phase,profile_row.table_name,source_phase;
   END IF;
   SELECT string_agg(format('%I=v.%I',col,col),',' ORDER BY n) INTO assignments_sql
     FROM unnest(profile_row.update_cols) WITH ORDINALITY cols(col,n);
   IF profile_row.table_name='inventory_connection_endpoint' THEN predicate:='t.connection_id=target.row_id AND t.ordinal=target.row_ordinal';
   ELSE predicate:='t.id=target.row_id'; END IF;
   EXECUTE format($query$
     UPDATE public.%I t SET %s FROM public.inventory_compensation_journal_rows_row target
      CROSS JOIN LATERAL jsonb_populate_record(NULL::public.%I,target.row_data)v
      WHERE target.evidence_id=$1 AND target.phase=$4 AND target.table_name=$5 AND %s
        AND t.systemhaus_id=$2 AND t.customer_id=$3
        AND EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row prior WHERE prior.evidence_id=$1
          AND prior.phase=$6 AND prior.table_name=$5 AND prior.row_id=target.row_id AND prior.row_ordinal=target.row_ordinal
          AND prior.row_data IS DISTINCT FROM target.row_data)
     $query$,profile_row.table_name,assignments_sql,profile_row.table_name,predicate)
     USING p_operation,p_house,p_customer,target_phase,profile_row.table_name,source_phase;
 END LOOP;
 IF NOT public.rc_comp_journal_transition_match(p_operation,p_house,p_customer,p_redo)
 THEN RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_state_conflict'; END IF;
END $$;
