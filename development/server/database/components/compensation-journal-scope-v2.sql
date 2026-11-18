-- Scope-selector component, not migration49 or an enabled inverse/API.
-- Requires the journal and its36-section native frame. Nine tables and UUID
-- relationship filters are internal closed lists, never client identifiers.
-- Before/after virtual capture requires the original top transaction. Current
-- and target projections are read-only historical-O helpers, not past snapshots.
-- Equality is SQL JSONB under contract54 section3; UTC timestamps use six
-- microseconds and literal +00:00, identical to rc_comp_journal_capture.
-- Caller owns permission/fence/house+customer/row locks and physical validation.
CREATE FUNCTION _rc_comp_journal_filter_columns(requested_table text) RETURNS text[]
LANGUAGE sql IMMUTABLE SET search_path=pg_catalog,public AS $$
 SELECT CASE requested_table
 WHEN 'inventory_site' THEN ARRAY['id'] WHEN 'inventory_building' THEN ARRAY['id','site_id']
 WHEN 'inventory_room' THEN ARRAY['id','building_id'] WHEN 'inventory_rack' THEN ARRAY['id','room_id']
 WHEN 'inventory_device' THEN ARRAY['id','rack_id','room_id','mount_parent_id']
 WHEN 'inventory_port_group' THEN ARRAY['id','device_id'] WHEN 'inventory_port' THEN ARRAY['id','device_id','group_id']
 WHEN 'inventory_connection' THEN ARRAY['id'] WHEN 'inventory_connection_endpoint' THEN ARRAY['connection_id','port_id'] ELSE NULL END
$$;
CREATE FUNCTION _rc_comp_journal_phase_rows(operation uuid,requested_phase text,requested_table text,
  link_name text DEFAULT NULL,key_uuid uuid DEFAULT NULL,ordinal_value smallint DEFAULT NULL)
RETURNS TABLE(phase text,table_name text,row_id uuid,row_ordinal smallint,row_data jsonb)
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE j public.inventory_compensation_journal_document%ROWTYPE; allowed text[]; key_column text;
        ordinal_sql text; json_sql text; live_filter text:=''; old_filter text:=''; touched_filter text:=''; sql_text text;
        legacy_after boolean; image_column text; event_order text;
BEGIN
 allowed:=public._rc_comp_journal_filter_columns(requested_table);
 IF allowed IS NULL OR requested_phase IS NULL OR requested_phase NOT IN ('before','after','current')
    OR (link_name IS NULL)<>(key_uuid IS NULL) OR (link_name IS NOT NULL AND NOT link_name=ANY(allowed))
    OR (ordinal_value IS NOT NULL AND ((requested_table='inventory_connection_endpoint' AND ordinal_value NOT IN (0,1))
      OR (requested_table<>'inventory_connection_endpoint' AND ordinal_value<>-1))) THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_scope_filter_invalid';
 END IF;
 SELECT * INTO j FROM public.inventory_compensation_journal_document WHERE operation_id=operation;
 IF NOT FOUND OR j.command='operations.compensate' OR j.direction<>'original'
    OR (requested_phase<>'current' AND j.capture_xid IS DISTINCT FROM pg_current_xact_id()) THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_scope_source_invalid';
 END IF;
 key_column:=CASE WHEN requested_table='inventory_connection_endpoint' THEN 'connection_id' ELSE 'id' END;
 legacy_after:=j.capture_kind='legacy_audit_supplement' AND requested_phase='after';
 image_column:=CASE WHEN legacy_after THEN 'new_json' ELSE 'old_json' END;
 event_order:=CASE WHEN legacy_after THEN ' DESC' ELSE '' END;
 ordinal_sql:=CASE WHEN requested_table='inventory_connection_endpoint' THEN 't.ordinal' ELSE '-1::smallint' END;
 json_sql:=CASE WHEN requested_table='inventory_connection' THEN
   $json$to_jsonb(t)||jsonb_build_object('created_at',to_char(t.created_at AT TIME ZONE 'UTC','YYYY-MM-DD"T"HH24:MI:SS.US"+00:00"'))$json$
   ELSE 'to_jsonb(t)' END;
 IF link_name IS NOT NULL THEN
   live_filter:=format(' AND t.%I=$4',link_name);
   old_filter:=format(' AND (f.%I->>%L)::uuid=$4',image_column,link_name);
 END IF;
 IF ordinal_value IS NOT NULL THEN
   live_filter:=live_filter||format(' AND %s=$5',ordinal_sql); old_filter:=old_filter||' AND f.row_ordinal=$5';
 END IF;
 IF requested_phase='before' OR legacy_after THEN
   touched_filter:=format(' AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_event e WHERE e.operation_id=$3 AND e.table_name=%L AND e.row_id=t.%I AND e.row_ordinal=%s)',requested_table,key_column,ordinal_sql);
 END IF;
 sql_text:=format('SELECT %L::text,%L::text,t.%I,%s,%s FROM public.%I t WHERE t.systemhaus_id=$1 AND t.customer_id=$2%s%s',
   requested_phase,requested_table,key_column,ordinal_sql,json_sql,requested_table,live_filter,touched_filter);
 IF requested_phase='before' OR legacy_after THEN
   -- Legacy's live side may be O.before (after a pure old U). Overlay BOTH
   -- recorded images over today's untouched anchors; neither is old history.
   sql_text:=sql_text||format(' UNION ALL SELECT %L::text,%L::text,f.row_id,f.row_ordinal,f.%I FROM (SELECT DISTINCT ON(e.row_id,e.row_ordinal) e.row_id,e.row_ordinal,e.%I FROM public.inventory_compensation_journal_event e WHERE e.operation_id=$3 AND e.table_name=%L%s ORDER BY e.row_id,e.row_ordinal,e.event_id%s) f WHERE f.%I IS NOT NULL AND f.%I->''systemhaus_id''=to_jsonb($1::uuid) AND f.%I->''customer_id''=to_jsonb($2::uuid)%s',
     requested_phase,requested_table,image_column,image_column,requested_table,
     CASE WHEN link_name=key_column THEN ' AND e.row_id=$4' ELSE '' END,event_order,image_column,image_column,image_column,old_filter);
 END IF;
 RETURN QUERY EXECUTE sql_text USING j.systemhaus_id,j.customer_id,operation,key_uuid,ordinal_value;
END;
$$;
CREATE FUNCTION _rc_comp_journal_global_absent(requested_table text,key_uuid uuid,ordinal_value smallint)
RETURNS boolean LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE result boolean; allowed text[]; key_column text;
BEGIN
 allowed:=public._rc_comp_journal_filter_columns(requested_table);
 IF allowed IS NULL THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_scope_table_invalid'; END IF;
 key_column:=CASE WHEN requested_table='inventory_connection_endpoint' THEN 'connection_id' ELSE 'id' END;
 EXECUTE format('SELECT NOT EXISTS(SELECT 1 FROM public.%I t WHERE t.%I=$1%s)',requested_table,key_column,
   CASE WHEN requested_table='inventory_connection_endpoint' THEN ' AND t.ordinal=$2' ELSE '' END)
 INTO result USING key_uuid,ordinal_value;
 RETURN result;
END;
$$;
CREATE FUNCTION rc_comp_journal_virtual_rows(operation uuid,requested_phase text,requested_table text,
  link_name text DEFAULT NULL,key_uuid uuid DEFAULT NULL,ordinal_value smallint DEFAULT NULL)
RETURNS TABLE(phase text,table_name text,row_id uuid,row_ordinal smallint,row_data jsonb)
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
BEGIN
 IF requested_phase IN ('before','after') THEN
   IF NOT public.rc_comp_journal_live_valid(operation) THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_scope_live_invalid'; END IF;
 ELSIF NOT public.rc_comp_journal_storage_valid(operation) THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_scope_source_invalid'; END IF;
 RETURN QUERY SELECT v.* FROM public._rc_comp_journal_phase_rows(operation,requested_phase,requested_table,link_name,key_uuid,ordinal_value) v;
END;
$$;
CREATE FUNCTION rc_comp_journal_live_valid(operation uuid) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE j public.inventory_compensation_journal_document%ROWTYPE; r record; live jsonb; key_column text; target jsonb; before_causal boolean:=false;
BEGIN
 SELECT * INTO j FROM public.inventory_compensation_journal_document WHERE operation_id=operation;
 IF NOT FOUND OR j.direction<>'original' OR j.command='operations.compensate'
    OR j.capture_xid IS DISTINCT FROM pg_current_xact_id() OR NOT public.rc_comp_journal_storage_valid(operation) THEN RETURN false; END IF;
 IF j.capture_kind='legacy_audit_supplement' THEN
   -- Creation eligibility is an immediate fence. Historical storage readers
   -- deliberately do not reapply this live revision requirement.
   IF NOT EXISTS(SELECT 1 FROM public.customer WHERE systemhaus_id=j.systemhaus_id AND id=j.customer_id AND revision=j.eligibility_revision)
   THEN RETURN false; END IF;
   before_causal:=j.eligibility_operation_id<>operation;
 END IF;
 FOR r IN SELECT d.* FROM public.rc_comp_journal_reduced(operation) d LOOP
   target:=CASE WHEN before_causal THEN r.first_old ELSE r.last_new END;
   IF target IS NULL THEN
     IF NOT public._rc_comp_journal_global_absent(r.table_name,r.row_id,r.row_ordinal) THEN RETURN false; END IF;
   ELSE
     key_column:=CASE WHEN r.table_name='inventory_connection_endpoint' THEN 'connection_id' ELSE 'id' END;
     SELECT v.row_data INTO live FROM public._rc_comp_journal_phase_rows(operation,'current',r.table_name,key_column,r.row_id,r.row_ordinal) v;
     IF NOT FOUND OR live IS DISTINCT FROM target THEN RETURN false; END IF;
   END IF;
 END LOOP;
 RETURN true;
EXCEPTION WHEN data_exception THEN RETURN false;
END;
$$;
CREATE FUNCTION _rc_comp_journal_root_table(command text) RETURNS text
LANGUAGE sql IMMUTABLE SET search_path=pg_catalog,public AS $$
 SELECT CASE
 WHEN command IN ('site.create','site.update','site.delete') THEN 'inventory_site'
 WHEN command IN ('building.create','building.update','building.delete') THEN 'inventory_building'
 WHEN command IN ('room.create','room.update','room.delete') THEN 'inventory_room'
 WHEN command IN ('rack.create','rack.createHardware','rack.update','rack.assignRoom','rack.delete','rack.duplicate','device.reorder') THEN 'inventory_rack'
 WHEN command IN ('device.create','device.createFromCatalog','device.createFromPrivateTemplate','device.createFromSharedTemplate','device.createHardware','device.delete','device.move','device.update','device.editPortGroups','ports.update') THEN 'inventory_device'
 WHEN command IN ('connections.create','connections.createBatch','connections.disconnect','connections.update','connections.reconnect') THEN 'inventory_connection'
 ELSE NULL END
$$;
CREATE FUNCTION _rc_comp_journal_scope_seeds(operation uuid)
RETURNS TABLE(table_name text,row_id uuid,row_ordinal smallint,kind text)
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE j public.inventory_compensation_journal_document%ROWTYPE; r record; image jsonb; root_table text; tree boolean;
BEGIN
 SELECT * INTO j FROM public.inventory_compensation_journal_document WHERE operation_id=operation;
 root_table:=public._rc_comp_journal_root_table(j.command);
 tree:=j.command IN ('site.create','site.delete','building.create','building.delete','room.create','room.delete',
   'rack.create','rack.createHardware','rack.delete','rack.duplicate');
 IF root_table IS NOT NULL THEN
   RETURN QUERY SELECT root_table,j.resource_id,-1::smallint,
     CASE WHEN root_table='inventory_device' THEN 'device' WHEN root_table='inventory_connection' THEN 'cable-root'
       WHEN tree THEN 'tree' WHEN root_table='inventory_rack' THEN 'capacity' ELSE 'location' END;
 END IF;
 FOR r IN SELECT d.* FROM public.rc_comp_journal_reduced(operation) d LOOP
   RETURN QUERY SELECT r.table_name,r.row_id,r.row_ordinal,
     CASE WHEN r.table_name='inventory_device' THEN 'device'
       WHEN r.table_name='inventory_connection' THEN 'cable-root'
       WHEN r.table_name='inventory_connection_endpoint' THEN 'root-endpoint'
       WHEN r.table_name IN ('inventory_site','inventory_building','inventory_room','inventory_rack') AND tree THEN 'tree'
       WHEN r.table_name='inventory_rack' THEN 'capacity' ELSE 'reference' END;
   IF r.table_name='inventory_connection_endpoint' THEN
     RETURN QUERY SELECT 'inventory_connection'::text,r.row_id,-1::smallint,'cable-root'::text;
   END IF;
   -- Parent and endpoint references use the UNION of both images, even when a
   -- row/root is absent in one state. Never infer roots from receipt ID arrays.
   FOR image IN SELECT r.first_old WHERE r.first_old IS NOT NULL UNION ALL SELECT r.last_new WHERE r.last_new IS NOT NULL LOOP
     CASE r.table_name
     WHEN 'inventory_device' THEN
       IF image->>'rack_id' IS NOT NULL THEN RETURN QUERY SELECT 'inventory_rack'::text,(image->>'rack_id')::uuid,-1::smallint,'capacity'::text; END IF;
       IF image->>'room_id' IS NOT NULL THEN RETURN QUERY SELECT 'inventory_room'::text,(image->>'room_id')::uuid,-1::smallint,'room-capacity'::text; END IF;
       IF image->>'mount_parent_id' IS NOT NULL THEN RETURN QUERY SELECT 'inventory_device'::text,(image->>'mount_parent_id')::uuid,-1::smallint,'reference'::text; END IF;
     WHEN 'inventory_port_group','inventory_port' THEN
       RETURN QUERY SELECT 'inventory_device'::text,(image->>'device_id')::uuid,-1::smallint,'device'::text;
     WHEN 'inventory_rack' THEN
       IF image->>'room_id' IS NOT NULL THEN RETURN QUERY SELECT 'inventory_room'::text,(image->>'room_id')::uuid,-1::smallint,'location'::text; END IF;
     WHEN 'inventory_room' THEN RETURN QUERY SELECT 'inventory_building'::text,(image->>'building_id')::uuid,-1::smallint,'location'::text;
     WHEN 'inventory_building' THEN RETURN QUERY SELECT 'inventory_site'::text,(image->>'site_id')::uuid,-1::smallint,'location'::text;
     WHEN 'inventory_connection_endpoint' THEN RETURN QUERY SELECT 'inventory_port'::text,(image->>'port_id')::uuid,-1::smallint,'incident'::text;
     ELSE NULL;
     END CASE;
   END LOOP;
 END LOOP;
END;
$$;
CREATE FUNCTION _rc_comp_journal_scope_neighbors(operation uuid,requested_phase text,node_table text,node_id uuid,node_ordinal smallint,node_kind text)
RETURNS TABLE(table_name text,row_id uuid,row_ordinal smallint,kind text)
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE image jsonb; key_column text;
BEGIN
 key_column:=CASE WHEN node_table='inventory_connection_endpoint' THEN 'connection_id' ELSE 'id' END;
 SELECT v.row_data INTO image FROM public._rc_comp_journal_phase_rows(operation,requested_phase,node_table,key_column,node_id,node_ordinal) v;
 IF NOT FOUND THEN RETURN; END IF;
 CASE node_table
 WHEN 'inventory_site' THEN
   IF node_kind='tree' THEN RETURN QUERY SELECT v.table_name,v.row_id,v.row_ordinal,'tree'::text FROM public._rc_comp_journal_phase_rows(operation,requested_phase,'inventory_building','site_id',node_id) v; END IF;
 WHEN 'inventory_building' THEN
   RETURN QUERY SELECT 'inventory_site'::text,(image->>'site_id')::uuid,-1::smallint,'location'::text;
   IF node_kind='tree' THEN RETURN QUERY SELECT v.table_name,v.row_id,v.row_ordinal,'tree'::text FROM public._rc_comp_journal_phase_rows(operation,requested_phase,'inventory_room','building_id',node_id) v; END IF;
 WHEN 'inventory_room' THEN
   RETURN QUERY SELECT 'inventory_building'::text,(image->>'building_id')::uuid,-1::smallint,'location'::text;
   IF node_kind='tree' THEN
     RETURN QUERY SELECT v.table_name,v.row_id,v.row_ordinal,'tree'::text FROM public._rc_comp_journal_phase_rows(operation,requested_phase,'inventory_rack','room_id',node_id) v;
   END IF;
   IF node_kind IN ('tree','room-capacity') THEN
     RETURN QUERY SELECT v.table_name,v.row_id,v.row_ordinal,CASE WHEN node_kind='tree' THEN 'device' ELSE 'reference' END
       FROM public._rc_comp_journal_phase_rows(operation,requested_phase,'inventory_device','room_id',node_id) v;
   END IF;
 WHEN 'inventory_rack' THEN
   IF image->>'room_id' IS NOT NULL THEN RETURN QUERY SELECT 'inventory_room'::text,(image->>'room_id')::uuid,-1::smallint,'location'::text; END IF;
   IF node_kind IN ('tree','capacity') THEN
     RETURN QUERY SELECT v.table_name,v.row_id,v.row_ordinal,CASE WHEN node_kind='tree' THEN 'device' ELSE 'reference' END
       FROM public._rc_comp_journal_phase_rows(operation,requested_phase,'inventory_device','rack_id',node_id) v;
   END IF;
 WHEN 'inventory_device' THEN
   IF image->>'rack_id' IS NOT NULL THEN RETURN QUERY SELECT 'inventory_rack'::text,(image->>'rack_id')::uuid,-1::smallint,CASE WHEN node_kind='device' THEN 'capacity' ELSE 'location' END; END IF;
   IF image->>'room_id' IS NOT NULL THEN RETURN QUERY SELECT 'inventory_room'::text,(image->>'room_id')::uuid,-1::smallint,CASE WHEN node_kind='device' THEN 'room-capacity' ELSE 'location' END; END IF;
   IF image->>'mount_parent_id' IS NOT NULL THEN RETURN QUERY SELECT 'inventory_device'::text,(image->>'mount_parent_id')::uuid,-1::smallint,'reference'::text; END IF;
   IF node_kind='device' THEN
     RETURN QUERY SELECT v.table_name,v.row_id,v.row_ordinal,'reference'::text FROM public._rc_comp_journal_phase_rows(operation,requested_phase,'inventory_port_group','device_id',node_id) v;
     RETURN QUERY SELECT v.table_name,v.row_id,v.row_ordinal,'incident'::text FROM public._rc_comp_journal_phase_rows(operation,requested_phase,'inventory_port','device_id',node_id) v;
     RETURN QUERY SELECT v.table_name,v.row_id,v.row_ordinal,'reference'::text FROM public._rc_comp_journal_phase_rows(operation,requested_phase,'inventory_device','mount_parent_id',node_id) v;
   END IF;
 WHEN 'inventory_port_group' THEN RETURN QUERY SELECT 'inventory_device'::text,(image->>'device_id')::uuid,-1::smallint,'reference'::text;
 WHEN 'inventory_port' THEN
   RETURN QUERY SELECT 'inventory_port_group'::text,(image->>'group_id')::uuid,-1::smallint,'reference'::text;
   RETURN QUERY SELECT 'inventory_device'::text,(image->>'device_id')::uuid,-1::smallint,'reference'::text;
   IF node_kind='incident' THEN
     RETURN QUERY SELECT v.table_name,v.row_id,v.row_ordinal,'boundary-endpoint'::text FROM public._rc_comp_journal_phase_rows(operation,requested_phase,'inventory_connection_endpoint','port_id',node_id) v;
   END IF;
 WHEN 'inventory_connection' THEN
   RETURN QUERY SELECT v.table_name,v.row_id,v.row_ordinal,CASE WHEN node_kind='cable-root' THEN 'root-endpoint' ELSE 'boundary-endpoint' END
     FROM public._rc_comp_journal_phase_rows(operation,requested_phase,'inventory_connection_endpoint','connection_id',node_id) v;
 WHEN 'inventory_connection_endpoint' THEN
   RETURN QUERY SELECT 'inventory_connection'::text,node_id,-1::smallint,CASE WHEN node_kind='root-endpoint' THEN 'cable-root' ELSE 'cable-boundary' END;
   RETURN QUERY SELECT 'inventory_port'::text,(image->>'port_id')::uuid,-1::smallint,CASE WHEN node_kind='root-endpoint' THEN 'incident' ELSE 'reference' END;
 END CASE;
 RETURN;
END;
$$;
CREATE FUNCTION rc_comp_journal_scope_rows(operation uuid,requested_phase text)
RETURNS TABLE(table_name text,row_id uuid,row_ordinal smallint,row_data jsonb)
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE j public.inventory_compensation_journal_document%ROWTYPE;
BEGIN
 SELECT * INTO j FROM public.inventory_compensation_journal_document WHERE operation_id=operation;
 IF NOT FOUND OR j.direction<>'original' OR j.command='operations.compensate'
    OR requested_phase IS NULL OR requested_phase NOT IN ('before','after','current') THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_scope_source_invalid';
 END IF;
 IF requested_phase='current' THEN
   IF NOT public.rc_comp_journal_storage_valid(operation) THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_scope_source_invalid'; END IF;
 ELSE
   IF NOT public.rc_comp_journal_live_valid(operation) THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_scope_live_invalid'; END IF;
 END IF;
 -- The recursive work table contains compact typed keys/reasons only. Large
 -- row JSON is fetched by indexed PK after deduplication, not accumulated here.
 RETURN QUERY WITH RECURSIVE nodes(t,id,ord,k) AS (
   SELECT s.table_name,s.row_id,s.row_ordinal,s.kind FROM public._rc_comp_journal_scope_seeds(operation) s
   UNION
   SELECT n.table_name,n.row_id,n.row_ordinal,n.kind FROM nodes parent
     CROSS JOIN LATERAL public._rc_comp_journal_scope_neighbors(operation,requested_phase,parent.t,parent.id,parent.ord,parent.k) n
 ), keys AS (SELECT DISTINCT t,id,ord FROM nodes)
 SELECT v.table_name,v.row_id,v.row_ordinal,v.row_data FROM keys key
 CROSS JOIN LATERAL public._rc_comp_journal_phase_rows(operation,requested_phase,key.t,
   CASE WHEN key.t='inventory_connection_endpoint' THEN 'connection_id' ELSE 'id' END,key.id,key.ord) v;
END;
$$;
CREATE FUNCTION rc_comp_journal_capture_scope(operation uuid) RETURNS bigint
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE tables constant text[]:=ARRAY['inventory_site','inventory_building','inventory_room','inventory_rack','inventory_device',
          'inventory_port_group','inventory_port','inventory_connection','inventory_connection_endpoint'];
        counters bigint[]; requested_phase text; r record; i integer; total bigint:=0;
BEGIN
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_document WHERE evidence_id=operation)
    OR NOT public.rc_comp_journal_live_valid(operation) OR NOT public.rc_comp_journal_rows_source_valid(operation) THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_scope_capture_invalid';
 END IF;
 FOREACH requested_phase IN ARRAY ARRAY['before','after'] LOOP
   counters:=array_fill(0::bigint,ARRAY[9]);
   FOR r IN SELECT s.* FROM public.rc_comp_journal_scope_rows(operation,requested_phase) s
     WHERE NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row payload
       WHERE payload.evidence_id=operation AND payload.phase=requested_phase AND payload.table_name=s.table_name
         AND payload.row_id=s.row_id AND payload.row_ordinal=s.row_ordinal)
     ORDER BY s.table_name,s.row_id,s.row_ordinal LOOP
     i:=array_position(tables,r.table_name);
     PERFORM public.rc_comp_journal_rows_append(operation,requested_phase||'Anchor',r.table_name,counters[i],r.row_data);
     counters[i]:=counters[i]+1; total:=total+1;
   END LOOP;
 END LOOP;
 RETURN total;
END;
$$;
CREATE FUNCTION rc_comp_journal_scope_valid(operation uuid) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE requested_phase text; r record; expected bigint;
BEGIN
 IF NOT public.rc_comp_journal_live_valid(operation) OR NOT public.rc_comp_journal_rows_source_valid(operation) THEN RETURN false; END IF;
 FOREACH requested_phase IN ARRAY ARRAY['before','after'] LOOP
   expected:=0;
   FOR r IN SELECT s.* FROM public.rc_comp_journal_scope_rows(operation,requested_phase) s
     WHERE NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row payload
       WHERE payload.evidence_id=operation AND payload.phase=requested_phase AND payload.table_name=s.table_name
         AND payload.row_id=s.row_id AND payload.row_ordinal=s.row_ordinal) LOOP
     expected:=expected+1;
     IF NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row anchor
       WHERE anchor.evidence_id=operation AND anchor.phase=requested_phase||'Anchor' AND anchor.table_name=r.table_name
         AND anchor.row_id=r.row_id AND anchor.row_ordinal=r.row_ordinal AND anchor.row_data IS NOT DISTINCT FROM r.row_data)
     THEN RETURN false; END IF;
   END LOOP;
   IF (SELECT count(*) FROM public.inventory_compensation_journal_rows_row anchor
       WHERE anchor.evidence_id=operation AND anchor.phase=requested_phase||'Anchor')<>expected THEN RETURN false; END IF;
 END LOOP;
 RETURN true;
EXCEPTION WHEN data_exception THEN RETURN false;
END;
$$;
CREATE FUNCTION rc_comp_journal_scope_current_valid(operation uuid,before_original boolean) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE r record; target jsonb; live jsonb; target_phase text; key_column text; actual_count bigint:=0; expected_count bigint;
BEGIN
 IF before_original IS NULL OR NOT public.rc_comp_journal_rows_storage_valid(operation) THEN RETURN false; END IF;
 target_phase:=CASE WHEN before_original THEN 'before' ELSE 'after' END;
 -- Check all touched keys, including absent targets and net-cancelled keys,
 -- independently of scope membership. Absence is global within the table type.
 FOR r IN SELECT d.* FROM public.rc_comp_journal_reduced(operation) d LOOP
   target:=CASE WHEN before_original THEN r.first_old ELSE r.last_new END;
   IF target IS NULL THEN
     IF NOT public._rc_comp_journal_global_absent(r.table_name,r.row_id,r.row_ordinal) THEN RETURN false; END IF;
   ELSE
     key_column:=CASE WHEN r.table_name='inventory_connection_endpoint' THEN 'connection_id' ELSE 'id' END;
     SELECT v.row_data INTO live FROM public._rc_comp_journal_phase_rows(operation,'current',r.table_name,key_column,r.row_id,r.row_ordinal) v;
     IF NOT FOUND OR live IS DISTINCT FROM target THEN RETURN false; END IF;
   END IF;
 END LOOP;
 FOR r IN SELECT s.* FROM public.rc_comp_journal_scope_rows(operation,'current') s LOOP
   actual_count:=actual_count+1;
   IF NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row expected
     WHERE expected.evidence_id=operation AND expected.phase IN (target_phase,target_phase||'Anchor')
       AND expected.table_name=r.table_name AND expected.row_id=r.row_id AND expected.row_ordinal=r.row_ordinal
       AND expected.row_data IS NOT DISTINCT FROM r.row_data) THEN RETURN false; END IF;
 END LOOP;
 SELECT count(*) INTO expected_count FROM public.inventory_compensation_journal_rows_row expected
   WHERE expected.evidence_id=operation AND expected.phase IN (target_phase,target_phase||'Anchor');
 RETURN actual_count=expected_count;
EXCEPTION WHEN data_exception THEN RETURN false;
END;
$$;
CREATE FUNCTION rc_comp_journal_target_rows(operation uuid,target_after_original boolean,requested_table text,
  link_name text DEFAULT NULL,key_uuid uuid DEFAULT NULL,ordinal_value smallint DEFAULT NULL)
RETURNS TABLE(table_name text,row_id uuid,row_ordinal smallint,row_data jsonb)
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE j public.inventory_compensation_journal_document%ROWTYPE; d public.inventory_compensation_journal_rows_document%ROWTYPE;
        allowed text[]; key_column text; ordinal_sql text; json_sql text; live_filter text:=''; target_filter text:=''; target_phase text; sql_text text;
BEGIN
 allowed:=public._rc_comp_journal_filter_columns(requested_table);
 IF target_after_original IS NULL OR allowed IS NULL OR (link_name IS NULL)<>(key_uuid IS NULL)
    OR (link_name IS NOT NULL AND NOT link_name=ANY(allowed))
    OR (ordinal_value IS NOT NULL AND ((requested_table='inventory_connection_endpoint' AND ordinal_value NOT IN (0,1))
      OR (requested_table<>'inventory_connection_endpoint' AND ordinal_value<>-1))) THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_scope_filter_invalid';
 END IF;
 SELECT * INTO j FROM public.inventory_compensation_journal_document WHERE operation_id=operation;
 IF NOT FOUND OR j.direction<>'original' OR j.command='operations.compensate' THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_scope_source_invalid';
 END IF;
 SELECT * INTO d FROM public.inventory_compensation_journal_rows_document WHERE evidence_id=operation;
 IF NOT FOUND OR d.source_operation_id IS DISTINCT FROM operation OR d.systemhaus_id IS DISTINCT FROM j.systemhaus_id
    OR d.customer_id IS DISTINCT FROM j.customer_id OR d.actor_id IS DISTINCT FROM j.actor_id
    OR d.source_request_id IS DISTINCT FROM j.request_id OR d.resource_id IS DISTINCT FROM j.resource_id
    OR d.source_command IS DISTINCT FROM j.command OR d.capture_xid IS DISTINCT FROM j.capture_xid
    OR d.source_result_sha256 IS DISTINCT FROM j.source_result_sha256 OR d.row_schema_profile<>'inventory48-journal-v2' THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_scope_frame_invalid';
 END IF;
 -- Caller verified the full root/frame once. Each lateral PK lookup checks
 -- tiny headers and indexed keys, never reruns the reducer or full-frame scan.
 target_phase:=CASE WHEN target_after_original THEN 'after' ELSE 'before' END;
 key_column:=CASE WHEN requested_table='inventory_connection_endpoint' THEN 'connection_id' ELSE 'id' END;
 ordinal_sql:=CASE WHEN requested_table='inventory_connection_endpoint' THEN 't.ordinal' ELSE '-1::smallint' END;
 json_sql:=CASE WHEN requested_table='inventory_connection' THEN
   $json$to_jsonb(t)||jsonb_build_object('created_at',to_char(t.created_at AT TIME ZONE 'UTC','YYYY-MM-DD"T"HH24:MI:SS.US"+00:00"'))$json$
   ELSE 'to_jsonb(t)' END;
 IF link_name IS NOT NULL THEN
   live_filter:=format(' AND t.%I=$4',link_name);
   target_filter:=CASE WHEN link_name=key_column THEN ' AND payload.row_id=$4'
     ELSE format(' AND (payload.row_data->>%L)::uuid=$4',link_name) END;
 END IF;
 IF ordinal_value IS NOT NULL THEN
   live_filter:=live_filter||format(' AND %s=$5',ordinal_sql); target_filter:=target_filter||' AND payload.row_ordinal=$5';
 END IF;
 sql_text:=format('SELECT %L::text,t.%I,%s,%s FROM public.%I t WHERE t.systemhaus_id=$1 AND t.customer_id=$2%s AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_event touched WHERE touched.operation_id=$3 AND touched.table_name=%L AND touched.row_id=t.%I AND touched.row_ordinal=%s) UNION ALL SELECT payload.table_name,payload.row_id,payload.row_ordinal,payload.row_data FROM public.inventory_compensation_journal_rows_row payload WHERE payload.evidence_id=$3 AND payload.phase=$6 AND payload.table_name=%L%s',
   requested_table,key_column,ordinal_sql,json_sql,requested_table,live_filter,requested_table,key_column,ordinal_sql,requested_table,target_filter);
 RETURN QUERY EXECUTE sql_text USING j.systemhaus_id,j.customer_id,operation,key_uuid,ordinal_value,target_phase;
END;
$$;

-- No locks, source authority, consent, effect signature, or physical DML is
-- supplied here. Current validation is directional data comparison only.
-- Compact provenance/profile-definition pins remain a separate caller concern.
