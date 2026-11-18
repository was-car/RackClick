-- Isolated I02 admission component, not a migration or endpoint.
-- Research reused: contracts53/54 G06-G12, integration plan, native scope/
-- target rows, GroupTransition.LockRows/Reservations and native consent sets.
-- PostgreSQL17 https://www.postgresql.org/docs/17/explicit-locking.html
-- https://www.postgresql.org/docs/17/functions-binarystring.html
-- Caller owns authority, house/customer/request/consent locks, verified roots,
-- causal fence, directional current comparison and physical validation.
-- Locks here never stand in for locks on absent rows. ReadCommitted caller
-- must reread sets after every wait. Runtime already has inventory UPDATE;
-- evidence remains SELECT/INSERT only. No new SECURITY DEFINER or DDL grant.
-- Coordinator observed RED19: 24 failed assertions, no fixture errors.
-- Native N is not bounded by the group9216 profile. The caller resolves O and
-- verifies its root/frame once; indexed target lookups check only tiny headers.

CREATE FUNCTION _rc_comp_admission_source(source_kind text,identity uuid)
RETURNS TABLE(house uuid,customer uuid,actor uuid,resource uuid)
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE j public.inventory_compensation_journal_document%ROWTYPE;
        d public.inventory_compensation_journal_rows_document%ROWTYPE;
        g public.inventory_compensation_group_document%ROWTYPE;
BEGIN
 IF source_kind='journal' THEN
   SELECT * INTO j FROM public.inventory_compensation_journal_document WHERE operation_id=identity;
   SELECT * INTO d FROM public.inventory_compensation_journal_rows_document WHERE evidence_id=identity;
   IF j.operation_id IS NULL OR d.evidence_id IS NULL OR j.direction<>'original'
      OR j.command='operations.compensate' OR j.original_operation_id<>identity OR j.causal_operation_id<>identity
      OR d.source_operation_id IS DISTINCT FROM identity OR d.systemhaus_id IS DISTINCT FROM j.systemhaus_id
      OR d.customer_id IS DISTINCT FROM j.customer_id OR d.actor_id IS DISTINCT FROM j.actor_id
      OR d.source_request_id IS DISTINCT FROM j.request_id OR d.resource_id IS DISTINCT FROM j.resource_id
      OR d.source_command IS DISTINCT FROM j.command OR d.before_revision IS DISTINCT FROM j.before_revision
      OR d.after_revision IS DISTINCT FROM j.after_revision OR d.capture_xid IS DISTINCT FROM j.capture_xid
      OR d.source_result_sha256 IS DISTINCT FROM j.source_result_sha256
      OR d.row_schema_profile<>'inventory48-journal-v2' OR d.format_version<>2 THEN
     RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_admission_source_invalid';
   END IF;
   RETURN QUERY SELECT j.systemhaus_id,j.customer_id,j.actor_id,j.resource_id;
 ELSIF source_kind='group' THEN
   SELECT * INTO g FROM public.inventory_compensation_group_document WHERE evidence_id=identity;
   IF g.evidence_id IS NULL OR g.source_command<>'device.editPortGroups' OR g.row_schema_profile<>'inventory48' THEN
     RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_admission_source_invalid';
   END IF;
   RETURN QUERY SELECT g.systemhaus_id,g.customer_id,g.actor_id,g.resource_id;
 ELSE RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_admission_source_invalid';
 END IF;
END;
$$;

CREATE FUNCTION _rc_comp_admission_rank(table_name text) RETURNS integer
LANGUAGE sql IMMUTABLE SET search_path=pg_catalog AS $$
 SELECT CASE table_name WHEN 'inventory_site' THEN 1 WHEN 'inventory_building' THEN 2
   WHEN 'inventory_room' THEN 3 WHEN 'inventory_rack' THEN 4 WHEN 'inventory_device' THEN 5
   WHEN 'inventory_port_group' THEN 6 WHEN 'inventory_port' THEN 7
   WHEN 'inventory_connection' THEN 8 WHEN 'inventory_connection_endpoint' THEN 9 END
$$;

CREATE FUNCTION _rc_comp_admission_journal_keys(operation uuid)
RETURNS TABLE(table_name text,row_id uuid,row_ordinal smallint)
LANGUAGE sql SET search_path=pg_catalog,public AS $$
 WITH RECURSIVE nodes(t,id,ord,k) AS (
   SELECT s.table_name,s.row_id,s.row_ordinal,s.kind FROM public._rc_comp_journal_scope_seeds(operation) s
   UNION
   SELECT n.table_name,n.row_id,n.row_ordinal,n.kind FROM nodes parent
     CROSS JOIN LATERAL public._rc_comp_journal_scope_neighbors(operation,'current',parent.t,parent.id,parent.ord,parent.k) n
 )
 SELECT r.table_name,r.row_id,r.row_ordinal FROM public.inventory_compensation_journal_rows_row r WHERE r.evidence_id=operation
 UNION SELECT e.table_name,e.row_id,e.row_ordinal FROM public.inventory_compensation_journal_event e WHERE e.operation_id=operation
 UNION SELECT n.t,n.id,n.ord FROM nodes n
$$;

-- Current G1 closure. Only compact typed keys/reasons enter recursion. Stored
-- device/remote anchors supply keys and original parent references, never rows
-- to restore. Remote owners remain references; their other ports do not flood
-- the network. Current incident cables include both EPS and boundary owners.
CREATE FUNCTION _rc_comp_admission_group_seeds(evidence uuid)
RETURNS TABLE(table_name text,row_id uuid,row_ordinal smallint,kind text)
LANGUAGE sql SET search_path=pg_catalog,public AS $$
 SELECT CASE r.section
     WHEN 'deviceAnchor' THEN 'inventory_device' WHEN 'externalDeviceAnchors' THEN 'inventory_device'
     WHEN 'beforeGroups' THEN 'inventory_port_group' WHEN 'afterGroups' THEN 'inventory_port_group'
     WHEN 'externalGroupAnchors' THEN 'inventory_port_group'
     WHEN 'beforePorts' THEN 'inventory_port' WHEN 'afterPorts' THEN 'inventory_port'
     WHEN 'externalPortAnchors' THEN 'inventory_port'
     WHEN 'beforeConnections' THEN 'inventory_connection' WHEN 'afterConnections' THEN 'inventory_connection'
     WHEN 'beforeConnectionEndpoints' THEN 'inventory_connection_endpoint' WHEN 'afterConnectionEndpoints' THEN 'inventory_connection_endpoint' END,
   r.row_id,r.row_ordinal,
   CASE WHEN r.section='deviceAnchor' THEN 'device'
     WHEN r.section IN ('beforePorts','afterPorts','externalPortAnchors') THEN 'incident'
     WHEN r.section IN ('beforeConnections','afterConnections') THEN 'cable'
     WHEN r.section IN ('beforeConnectionEndpoints','afterConnectionEndpoints') THEN 'endpoint' ELSE 'reference' END
 FROM public.inventory_compensation_group_row r WHERE r.evidence_id=evidence
 UNION SELECT 'inventory_device',d.resource_id,-1::smallint,'device' FROM public.inventory_compensation_group_document d WHERE d.evidence_id=evidence
 UNION SELECT 'inventory_port',(r.row_data->>'port_id')::uuid,-1::smallint,'incident'
   FROM public.inventory_compensation_group_row r WHERE r.evidence_id=evidence AND r.section IN ('beforeConnectionEndpoints','afterConnectionEndpoints')
 UNION SELECT 'inventory_rack',(r.row_data->>'rack_id')::uuid,-1::smallint,CASE WHEN r.section='deviceAnchor' THEN 'capacity' ELSE 'location' END
   FROM public.inventory_compensation_group_row r WHERE r.evidence_id=evidence AND r.section IN ('deviceAnchor','externalDeviceAnchors') AND r.row_data->>'rack_id' IS NOT NULL
 UNION SELECT 'inventory_room',(r.row_data->>'room_id')::uuid,-1::smallint,'location'
   FROM public.inventory_compensation_group_row r WHERE r.evidence_id=evidence AND r.section IN ('deviceAnchor','externalDeviceAnchors') AND r.row_data->>'room_id' IS NOT NULL
 UNION SELECT 'inventory_device',(r.row_data->>'mount_parent_id')::uuid,-1::smallint,'reference'
   FROM public.inventory_compensation_group_row r WHERE r.evidence_id=evidence AND r.section IN ('deviceAnchor','externalDeviceAnchors') AND r.row_data->>'mount_parent_id' IS NOT NULL
$$;

CREATE FUNCTION _rc_comp_admission_group_neighbors(house uuid,customer uuid,node_table text,node_id uuid,node_ordinal smallint,node_kind text)
RETURNS TABLE(table_name text,row_id uuid,row_ordinal smallint,kind text)
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE parent_a uuid; parent_b uuid; parent_c uuid;
BEGIN
 CASE node_table
 WHEN 'inventory_site' THEN NULL;
 WHEN 'inventory_building' THEN
   RETURN QUERY SELECT 'inventory_site'::text,b.site_id,-1::smallint,'location'::text FROM public.inventory_building b
     WHERE b.id=node_id AND b.systemhaus_id=house AND b.customer_id=customer;
 WHEN 'inventory_room' THEN
   RETURN QUERY SELECT 'inventory_building'::text,r.building_id,-1::smallint,'location'::text FROM public.inventory_room r
     WHERE r.id=node_id AND r.systemhaus_id=house AND r.customer_id=customer;
 WHEN 'inventory_rack' THEN
   RETURN QUERY SELECT 'inventory_room'::text,r.room_id,-1::smallint,'location'::text FROM public.inventory_rack r
     WHERE r.id=node_id AND r.systemhaus_id=house AND r.customer_id=customer AND r.room_id IS NOT NULL;
   IF node_kind='capacity' THEN
     RETURN QUERY SELECT 'inventory_device'::text,d.id,-1::smallint,'reference'::text FROM public.inventory_device d
       WHERE d.rack_id=node_id AND d.systemhaus_id=house AND d.customer_id=customer;
   END IF;
 WHEN 'inventory_device' THEN
   SELECT d.rack_id,d.room_id,d.mount_parent_id INTO parent_a,parent_b,parent_c FROM public.inventory_device d
     WHERE d.id=node_id AND d.systemhaus_id=house AND d.customer_id=customer;
   IF NOT FOUND THEN RETURN; END IF;
   IF parent_a IS NOT NULL THEN RETURN QUERY SELECT 'inventory_rack'::text,parent_a,-1::smallint,CASE WHEN node_kind='device' THEN 'capacity' ELSE 'location' END; END IF;
   IF parent_b IS NOT NULL THEN RETURN QUERY SELECT 'inventory_room'::text,parent_b,-1::smallint,'location'::text; END IF;
   IF parent_c IS NOT NULL THEN RETURN QUERY SELECT 'inventory_device'::text,parent_c,-1::smallint,'reference'::text; END IF;
   IF node_kind='device' THEN
     RETURN QUERY SELECT 'inventory_port_group'::text,g.id,-1::smallint,'reference'::text FROM public.inventory_port_group g WHERE g.device_id=node_id AND g.systemhaus_id=house AND g.customer_id=customer;
     RETURN QUERY SELECT 'inventory_port'::text,p.id,-1::smallint,'incident'::text FROM public.inventory_port p WHERE p.device_id=node_id AND p.systemhaus_id=house AND p.customer_id=customer;
     RETURN QUERY SELECT 'inventory_device'::text,d.id,-1::smallint,'reference'::text FROM public.inventory_device d WHERE d.mount_parent_id=node_id AND d.systemhaus_id=house AND d.customer_id=customer;
   END IF;
 WHEN 'inventory_port_group' THEN
   RETURN QUERY SELECT 'inventory_device'::text,g.device_id,-1::smallint,'reference'::text FROM public.inventory_port_group g WHERE g.id=node_id AND g.systemhaus_id=house AND g.customer_id=customer;
 WHEN 'inventory_port' THEN
   SELECT p.device_id,p.group_id INTO parent_a,parent_b FROM public.inventory_port p WHERE p.id=node_id AND p.systemhaus_id=house AND p.customer_id=customer;
   IF NOT FOUND THEN RETURN; END IF;
   RETURN QUERY SELECT 'inventory_device'::text,parent_a,-1::smallint,'reference'::text;
   RETURN QUERY SELECT 'inventory_port_group'::text,parent_b,-1::smallint,'reference'::text;
   IF node_kind='incident' THEN
     RETURN QUERY SELECT 'inventory_connection'::text,e.connection_id,-1::smallint,'cable'::text FROM public.inventory_connection_endpoint e WHERE e.port_id=node_id AND e.systemhaus_id=house AND e.customer_id=customer;
   END IF;
 WHEN 'inventory_connection' THEN
   RETURN QUERY SELECT 'inventory_connection_endpoint'::text,e.connection_id,e.ordinal,'endpoint'::text FROM public.inventory_connection_endpoint e WHERE e.connection_id=node_id AND e.systemhaus_id=house AND e.customer_id=customer;
 WHEN 'inventory_connection_endpoint' THEN
   RETURN QUERY SELECT 'inventory_connection'::text,e.connection_id,-1::smallint,'cable'::text FROM public.inventory_connection_endpoint e WHERE e.connection_id=node_id AND e.ordinal=node_ordinal AND e.systemhaus_id=house AND e.customer_id=customer;
   RETURN QUERY SELECT 'inventory_port'::text,e.port_id,-1::smallint,'boundary'::text FROM public.inventory_connection_endpoint e WHERE e.connection_id=node_id AND e.ordinal=node_ordinal AND e.systemhaus_id=house AND e.customer_id=customer;
 ELSE RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_admission_table_invalid';
 END CASE;
END;
$$;

CREATE FUNCTION _rc_comp_admission_group_keys(evidence uuid,house uuid,customer uuid)
RETURNS TABLE(table_name text,row_id uuid,row_ordinal smallint)
LANGUAGE sql SET search_path=pg_catalog,public AS $$
 WITH RECURSIVE nodes(t,id,ord,k) AS (
   SELECT s.table_name,s.row_id,s.row_ordinal,s.kind FROM public._rc_comp_admission_group_seeds(evidence) s
   UNION SELECT n.table_name,n.row_id,n.row_ordinal,n.kind FROM nodes parent
     CROSS JOIN LATERAL public._rc_comp_admission_group_neighbors(house,customer,parent.t,parent.id,parent.ord,parent.k) n
 ) SELECT DISTINCT n.t,n.id,n.ord FROM nodes n
$$;

CREATE FUNCTION _rc_comp_admission_lock(source_kind text,identity uuid) RETURNS bigint
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE context record; node record; present integer; locked bigint:=0; key_column text; ordinal_predicate text; keys_sql text;
BEGIN
 IF current_setting('transaction_isolation')<>'read committed' THEN
   RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_transaction_invalid';
 END IF;
 SELECT * INTO context FROM public._rc_comp_admission_source(source_kind,identity);
 keys_sql:=CASE source_kind
   WHEN 'journal' THEN 'SELECT k.* FROM public._rc_comp_admission_journal_keys($1) k'
   WHEN 'group' THEN 'SELECT k.* FROM public._rc_comp_admission_group_keys($1,$2,$3) k' END;
 -- The complete union is collected and sorted BEFORE acquiring the first row
 -- lock. No JSON row values enter this work set and absent rows add no lock.
 FOR node IN EXECUTE keys_sql||' ORDER BY public._rc_comp_admission_rank(k.table_name),k.row_id,k.row_ordinal'
   USING identity,context.house,context.customer
 LOOP
   IF public._rc_comp_admission_rank(node.table_name) IS NULL THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_admission_table_invalid'; END IF;
   key_column:=CASE WHEN node.table_name='inventory_connection_endpoint' THEN 'connection_id' ELSE 'id' END;
   ordinal_predicate:=CASE WHEN node.table_name='inventory_connection_endpoint' THEN ' AND t.ordinal=$4' ELSE '' END;
   EXECUTE format('SELECT 1 FROM public.%I t WHERE t.systemhaus_id=$1 AND t.customer_id=$2 AND t.%I=$3%s FOR UPDATE',node.table_name,key_column,ordinal_predicate)
     INTO present USING context.house,context.customer,node.row_id,node.row_ordinal;
   IF present IS NOT NULL THEN locked:=locked+1; END IF;
 END LOOP;
 RETURN locked;
END;
$$;

CREATE FUNCTION rc_comp_journal_lock_scope(operation uuid) RETURNS bigint
LANGUAGE sql SET search_path=pg_catalog,public AS $$
 SELECT public._rc_comp_admission_lock('journal',operation)
$$;

CREATE FUNCTION rc_comp_group_target_rows(evidence uuid,target_after_original boolean,requested_table text,
 link_name text DEFAULT NULL,key_uuid uuid DEFAULT NULL,ordinal_value smallint DEFAULT NULL)
RETURNS TABLE(table_name text,row_id uuid,row_ordinal smallint,row_data jsonb)
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE context record; allowed text[]; key_column text; ordinal_sql text; json_sql text;
        live_filter text:=''; target_filter text:=''; section_before text; section_after text; target_section text;
        touched_sql text:=''; payload_sql text:=''; sql_text text;
BEGIN
 allowed:=public._rc_comp_journal_filter_columns(requested_table);
 IF target_after_original IS NULL OR allowed IS NULL OR (link_name IS NULL)<>(key_uuid IS NULL)
    OR (link_name IS NOT NULL AND NOT link_name=ANY(allowed))
    OR (ordinal_value IS NOT NULL AND ((requested_table='inventory_connection_endpoint' AND ordinal_value NOT IN (0,1))
      OR (requested_table<>'inventory_connection_endpoint' AND ordinal_value<>-1))) THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_admission_filter_invalid';
 END IF;
 SELECT * INTO context FROM public._rc_comp_admission_source('group',evidence);
 section_before:=CASE requested_table WHEN 'inventory_port_group' THEN 'beforeGroups' WHEN 'inventory_port' THEN 'beforePorts'
   WHEN 'inventory_connection' THEN 'beforeConnections' WHEN 'inventory_connection_endpoint' THEN 'beforeConnectionEndpoints' END;
 section_after:=CASE requested_table WHEN 'inventory_port_group' THEN 'afterGroups' WHEN 'inventory_port' THEN 'afterPorts'
   WHEN 'inventory_connection' THEN 'afterConnections' WHEN 'inventory_connection_endpoint' THEN 'afterConnectionEndpoints' END;
 target_section:=CASE WHEN target_after_original THEN section_after ELSE section_before END;
 key_column:=CASE WHEN requested_table='inventory_connection_endpoint' THEN 'connection_id' ELSE 'id' END;
 ordinal_sql:=CASE WHEN requested_table='inventory_connection_endpoint' THEN 't.ordinal' ELSE '-1::smallint' END;
 json_sql:=CASE WHEN requested_table='inventory_connection' THEN
   $json$to_jsonb(t)||jsonb_build_object('created_at',to_char(t.created_at AT TIME ZONE 'UTC','YYYY-MM-DD"T"HH24:MI:SS.US"+00:00"'))$json$
   ELSE 'to_jsonb(t)' END;
 IF link_name IS NOT NULL THEN
   live_filter:=format(' AND t.%I=$4',link_name);
   target_filter:=CASE WHEN link_name=key_column THEN ' AND payload.row_id=$4' ELSE format(' AND (payload.row_data->>%L)::uuid=$4',link_name) END;
 END IF;
 IF ordinal_value IS NOT NULL THEN live_filter:=live_filter||format(' AND %s=$5',ordinal_sql); target_filter:=target_filter||' AND payload.row_ordinal=$5'; END IF;
 IF target_section IS NOT NULL THEN
   -- Strip ONLY proved payload keys. New local/remote rows remain projected;
   -- current/absence comparison must reject them instead of making room.
   touched_sql:=format(' AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_group_row touched WHERE touched.evidence_id=$3 AND touched.section IN ($6,$7) AND touched.row_id=t.%I AND touched.row_ordinal=%s)',key_column,ordinal_sql);
   payload_sql:=format(' UNION ALL SELECT %L::text,payload.row_id,payload.row_ordinal,payload.row_data FROM public.inventory_compensation_group_row payload WHERE payload.evidence_id=$3 AND payload.section=$8%s',requested_table,target_filter);
 END IF;
 sql_text:=format('SELECT %L::text,t.%I,%s,%s FROM public.%I t WHERE t.systemhaus_id=$1 AND t.customer_id=$2%s%s%s',requested_table,key_column,ordinal_sql,json_sql,requested_table,live_filter,touched_sql,payload_sql);
 RETURN QUERY EXECUTE sql_text USING context.house,context.customer,evidence,key_uuid,ordinal_value,section_before,section_after,target_section;
END;
$$;

CREATE FUNCTION rc_comp_group_lock_scope(evidence uuid) RETURNS bigint
LANGUAGE sql SET search_path=pg_catalog,public AS $$
 SELECT public._rc_comp_admission_lock('group',evidence)
$$;

-- Effective changed keys contain no row JSON. Noops and IUD cancellation do
-- not become blanket reservation ACKs. A changed EPS brings both ends of its
-- cable, including old/new peers; a port-only metadata edit does not bring an
-- unchanged contextual remote port into the consent set.
CREATE FUNCTION _rc_comp_admission_changed(source_kind text,identity uuid)
RETURNS TABLE(table_name text,row_id uuid,row_ordinal smallint)
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
BEGIN
 IF source_kind='journal' THEN
   RETURN QUERY SELECT coalesce(b.table_name,a.table_name),coalesce(b.row_id,a.row_id),coalesce(b.row_ordinal,a.row_ordinal)
   FROM (SELECT r.table_name,r.row_id,r.row_ordinal,r.row_data FROM public.inventory_compensation_journal_rows_row r
       WHERE r.evidence_id=identity AND r.phase='before' AND r.table_name IN ('inventory_port','inventory_connection','inventory_connection_endpoint')) b
   FULL JOIN (SELECT r.table_name,r.row_id,r.row_ordinal,r.row_data FROM public.inventory_compensation_journal_rows_row r
       WHERE r.evidence_id=identity AND r.phase='after' AND r.table_name IN ('inventory_port','inventory_connection','inventory_connection_endpoint')) a
     ON b.table_name=a.table_name AND b.row_id=a.row_id AND b.row_ordinal=a.row_ordinal
   WHERE b.row_data IS DISTINCT FROM a.row_data;
 ELSIF source_kind='group' THEN
   RETURN QUERY SELECT CASE coalesce(b.section,a.section)
     WHEN 'beforePorts' THEN 'inventory_port' WHEN 'afterPorts' THEN 'inventory_port'
     WHEN 'beforeConnections' THEN 'inventory_connection' WHEN 'afterConnections' THEN 'inventory_connection'
     ELSE 'inventory_connection_endpoint' END,coalesce(b.row_id,a.row_id),coalesce(b.row_ordinal,a.row_ordinal)
   FROM (SELECT r.section,r.row_id,r.row_ordinal,r.row_data FROM public.inventory_compensation_group_row r
       WHERE r.evidence_id=identity AND r.section IN ('beforePorts','beforeConnections','beforeConnectionEndpoints')) b
   FULL JOIN (SELECT r.section,r.row_id,r.row_ordinal,r.row_data FROM public.inventory_compensation_group_row r
       WHERE r.evidence_id=identity AND r.section IN ('afterPorts','afterConnections','afterConnectionEndpoints')) a
     ON substring(b.section,7)=substring(a.section,6) AND b.row_id=a.row_id AND b.row_ordinal=a.row_ordinal
   WHERE b.row_data IS DISTINCT FROM a.row_data;
 ELSE RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_admission_source_invalid';
 END IF;
END;
$$;

CREATE FUNCTION _rc_comp_admission_reserved_keys(source_kind text,identity uuid,house uuid,customer uuid)
RETURNS TABLE(port_id uuid)
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
BEGIN
 IF source_kind='journal' THEN
   RETURN QUERY WITH changed AS MATERIALIZED(SELECT * FROM public._rc_comp_admission_changed(source_kind,identity)),
     cables AS (SELECT DISTINCT c.row_id FROM changed c WHERE c.table_name IN ('inventory_connection','inventory_connection_endpoint'))
   SELECT c.row_id FROM changed c WHERE c.table_name='inventory_port'
   UNION SELECT (r.row_data->>'port_id')::uuid FROM public.inventory_compensation_journal_rows_row r
     WHERE r.evidence_id=identity AND r.table_name='inventory_connection_endpoint' AND EXISTS(SELECT 1 FROM cables c WHERE c.row_id=r.row_id)
   UNION SELECT e.port_id FROM public.inventory_connection_endpoint e
     WHERE e.systemhaus_id=house AND e.customer_id=customer AND EXISTS(SELECT 1 FROM cables c WHERE c.row_id=e.connection_id);
 ELSIF source_kind='group' THEN
   RETURN QUERY WITH changed AS MATERIALIZED(SELECT * FROM public._rc_comp_admission_changed(source_kind,identity)),
     cables AS (SELECT DISTINCT c.row_id FROM changed c WHERE c.table_name IN ('inventory_connection','inventory_connection_endpoint'))
   SELECT c.row_id FROM changed c WHERE c.table_name='inventory_port'
   UNION SELECT (r.row_data->>'port_id')::uuid FROM public.inventory_compensation_group_row r
     WHERE r.evidence_id=identity AND r.section IN ('beforeConnectionEndpoints','afterConnectionEndpoints') AND EXISTS(SELECT 1 FROM cables c WHERE c.row_id=r.row_id)
   UNION SELECT e.port_id FROM public.inventory_connection_endpoint e
     WHERE e.systemhaus_id=house AND e.customer_id=customer AND EXISTS(SELECT 1 FROM cables c WHERE c.row_id=e.connection_id);
 ELSE RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_admission_source_invalid';
 END IF;
END;
$$;

CREATE FUNCTION _rc_comp_admission_reserved(source_kind text,identity uuid,target_after_original boolean)
RETURNS TABLE(port_id uuid,current_exists boolean,target_exists boolean,
 current_reserved boolean,target_reserved boolean,current_sha256 text,target_sha256 text)
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE context record; key record; current_row jsonb; target_row jsonb; emitted bigint:=0;
BEGIN
 IF target_after_original IS NULL THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_admission_direction_invalid'; END IF;
 SELECT * INTO context FROM public._rc_comp_admission_source(source_kind,identity);
 FOR key IN SELECT k.port_id FROM public._rc_comp_admission_reserved_keys(source_kind,identity,context.house,context.customer) k ORDER BY k.port_id LOOP
   SELECT to_jsonb(p) INTO current_row FROM public.inventory_port p
     WHERE p.id=key.port_id AND p.systemhaus_id=context.house AND p.customer_id=context.customer;
   IF source_kind='journal' THEN
     SELECT t.row_data INTO target_row FROM public.rc_comp_journal_target_rows(identity,target_after_original,'inventory_port','id',key.port_id,-1::smallint) t;
   ELSE
     SELECT t.row_data INTO target_row FROM public.rc_comp_group_target_rows(identity,target_after_original,'inventory_port','id',key.port_id,-1::smallint) t;
   END IF;
   current_exists:=current_row IS NOT NULL; target_exists:=target_row IS NOT NULL;
   current_reserved:=coalesce(current_row->>'status'='reserved',false);
   target_reserved:=coalesce(target_row->>'status'='reserved',false);
   IF current_reserved OR target_reserved THEN
     emitted:=emitted+1;
     IF source_kind='group' AND emitted>9216 THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_group_reserved_limit'; END IF;
     port_id:=key.port_id;
     current_sha256:=CASE WHEN current_exists THEN encode(sha256(convert_to(current_row::text,'UTF8')),'hex') END;
     target_sha256:=CASE WHEN target_exists THEN encode(sha256(convert_to(target_row::text,'UTF8')),'hex') END;
     RETURN NEXT;
   END IF;
 END LOOP;
END;
$$;

CREATE FUNCTION rc_comp_journal_reserved_candidates(operation uuid,target_after_original boolean)
RETURNS TABLE(port_id uuid,current_exists boolean,target_exists boolean,
 current_reserved boolean,target_reserved boolean,current_sha256 text,target_sha256 text)
LANGUAGE sql SET search_path=pg_catalog,public AS $$
 SELECT r.* FROM public._rc_comp_admission_reserved('journal',operation,target_after_original) r ORDER BY r.port_id
$$;

CREATE FUNCTION rc_comp_group_reserved_candidates(evidence uuid,target_after_original boolean)
RETURNS TABLE(port_id uuid,current_exists boolean,target_exists boolean,
 current_reserved boolean,target_reserved boolean,current_sha256 text,target_sha256 text)
LANGUAGE sql SET search_path=pg_catalog,public AS $$
 SELECT r.* FROM public._rc_comp_admission_reserved('group',evidence,target_after_original) r ORDER BY r.port_id
$$;

-- Hashes bind per-row PG17 serialization for incremental caller digests;
-- absence flags distinguish absence from nullable column values. They grant no
-- authority and never turn another cable/changed reservation into eligibility.
-- SQL JSONB equality remains semantic (0=0.0); no .NET decimal/string roundtrip.
