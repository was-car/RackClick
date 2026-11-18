-- Isolated inventory48/v1 adapter component; not a registered migration.
-- Research before implementation (18.11.2026): contracts52-54 and the native
-- CaptureGroupEditEvidence/GroupGrowth/GroupReduction producers are the source
-- of the legacy shape. Reuse PG17 JSONB typed rows and G1 canonical fragments;
-- no library, extension, new privilege or reconstruction from browser data.
-- https://www.postgresql.org/docs/17/functions-json.html
-- https://www.postgresql.org/docs/17/functions-binarystring.html
-- Current anchors are explicitly a supplement under the immediate causal fence,
-- never a claim that v1 recorded remote history. Parent observed RED14/14.

ALTER TABLE inventory_compensation_group_document ADD COLUMN eligibility_operation_id uuid;
ALTER TABLE inventory_compensation_group_document ADD COLUMN eligibility_request_id uuid;
ALTER TABLE inventory_compensation_group_document ADD CONSTRAINT comp_group_legacy_causal_fields CHECK(
 (capture_kind='original' AND eligibility_operation_id IS NULL AND eligibility_request_id IS NULL)
 OR (capture_kind='legacy_supplement' AND eligibility_operation_id IS NOT NULL AND eligibility_request_id IS NOT NULL
   AND eligibility_operation_id<>'00000000-0000-0000-0000-000000000000'::uuid
   AND eligibility_request_id<>'00000000-0000-0000-0000-000000000000'::uuid));
ALTER TABLE inventory_compensation_group_document ADD CONSTRAINT comp_group_legacy_causal_operation_fk
 FOREIGN KEY(eligibility_operation_id) REFERENCES audit_event(id) DEFERRABLE INITIALLY DEFERRED;
ALTER TABLE inventory_compensation_group_document ADD CONSTRAINT comp_group_legacy_causal_request_fk
 FOREIGN KEY(systemhaus_id,actor_id,eligibility_request_id)
 REFERENCES operation(systemhaus_id,actor_id,request_id) DEFERRABLE INITIALLY DEFERRED;

CREATE FUNCTION rc_comp_group_legacy_canonical(section_name text,data jsonb) RETURNS jsonb
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE stamp timestamptz;
BEGIN
 IF section_name IN ('beforeConnections','afterConnections') THEN
   IF jsonb_typeof(data->'created_at') IS DISTINCT FROM 'string'
      OR data->>'created_at' !~ '^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(\.[0-9]{1,6})?(Z|[+-][0-9]{2}:[0-9]{2})$'
   THEN RETURN NULL; END IF;
   stamp:=(data->>'created_at')::timestamptz;
   IF NOT isfinite(stamp) THEN RETURN NULL; END IF;
   RETURN data||jsonb_build_object('created_at',to_char(stamp AT TIME ZONE 'UTC','YYYY-MM-DD"T"HH24:MI:SS.US"+00:00"'));
 END IF;
 RETURN data;
EXCEPTION WHEN data_exception THEN RETURN NULL;
END $$;

CREATE FUNCTION rc_comp_group_legacy_v1_valid(body jsonb,house uuid,customer uuid,device uuid) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE name text; section_name text; maximum integer; item jsonb; canonical jsonb;
BEGIN
 IF jsonb_typeof(body) IS DISTINCT FROM 'object' OR octet_length(convert_to(body::text,'UTF8'))>8388608
   OR (SELECT count(*) FROM jsonb_object_keys(body))<>9
   OR NOT body ?& ARRAY['formatVersion','complete','systemhausId','customerId','deviceId','groups','ports','connections','connectionEndpoints']
   OR jsonb_typeof(body->'formatVersion') IS DISTINCT FROM 'number' OR body->>'formatVersion'<>'1'
   OR body->'complete' IS DISTINCT FROM 'true'::jsonb
   OR body->'systemhausId' IS DISTINCT FROM to_jsonb(house)
   OR body->'customerId' IS DISTINCT FROM to_jsonb(customer)
   OR body->'deviceId' IS DISTINCT FROM to_jsonb(device) THEN RETURN false; END IF;
 FOR name,section_name,maximum IN SELECT * FROM (VALUES('groups','beforeGroups',32),('ports','beforePorts',3072),
   ('connections','beforeConnections',3072),('connectionEndpoints','beforeConnectionEndpoints',6144)) AS sections(n,s,m) LOOP
   IF jsonb_typeof(body->name) IS DISTINCT FROM 'array' OR jsonb_array_length(body->name)>maximum THEN RETURN false; END IF;
   FOR item IN SELECT value FROM jsonb_array_elements(body->name) LOOP
     canonical:=public.rc_comp_group_legacy_canonical(section_name,item);
     IF canonical IS NULL OR NOT public.rc_comp_group_row_valid(section_name,canonical,house,customer,device) THEN RETURN false; END IF;
   END LOOP;
   IF name='connectionEndpoints' THEN
     IF EXISTS(SELECT 1 FROM jsonb_array_elements(body->name) r
        GROUP BY r->>'connection_id',r->>'ordinal' HAVING count(*)>1) THEN RETURN false; END IF;
   ELSE
     IF EXISTS(SELECT 1 FROM jsonb_array_elements(body->name) r GROUP BY r->>'id' HAVING count(*)>1) THEN RETURN false; END IF;
   END IF;
 END LOOP;
 RETURN true;
EXCEPTION WHEN data_exception THEN RETURN false;
END $$;

CREATE FUNCTION rc_comp_group_legacy_ids_equal(values_json jsonb,expected uuid[]) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
DECLARE item jsonb; id_value uuid;
BEGIN
 IF jsonb_typeof(values_json) IS DISTINCT FROM 'array' OR jsonb_array_length(values_json)>256 THEN RETURN false; END IF;
 FOR item IN SELECT value FROM jsonb_array_elements(values_json) LOOP
   IF jsonb_typeof(item) IS DISTINCT FROM 'string' THEN RETURN false; END IF;
   id_value:=(item#>>'{}')::uuid;
   IF id_value='00000000-0000-0000-0000-000000000000'::uuid OR to_jsonb(id_value) IS DISTINCT FROM item THEN RETURN false; END IF;
 END LOOP;
 RETURN NOT EXISTS(
   (SELECT id FROM unnest(expected) id EXCEPT ALL SELECT (value#>>'{}')::uuid FROM jsonb_array_elements(values_json))
   UNION ALL
   (SELECT (value#>>'{}')::uuid FROM jsonb_array_elements(values_json) EXCEPT ALL SELECT id FROM unnest(expected) id));
EXCEPTION WHEN data_exception THEN RETURN false;
END $$;

-- Header coherence is checked from the actual joined audit/operation records.
-- The source images stay in PostgreSQL; no history JSON is returned to C#.
CREATE FUNCTION rc_comp_group_legacy_header_valid(a public.audit_event,o public.operation,house uuid,customer uuid,actor uuid,device uuid)
RETURNS boolean LANGUAGE plpgsql SET search_path=pg_catalog AS $$
DECLARE prior bigint; next_revision bigint;
BEGIN
 IF a.id IS NULL OR o.request_id IS NULL OR a.systemhaus_id IS DISTINCT FROM house OR o.systemhaus_id IS DISTINCT FROM house
   OR a.actor_id IS DISTINCT FROM actor OR o.actor_id IS DISTINCT FROM actor OR a.request_id IS DISTINCT FROM o.request_id
   OR a.resource_id IS DISTINCT FROM device
   OR jsonb_typeof(a.before_json) IS DISTINCT FROM 'object' OR jsonb_typeof(a.after_json) IS DISTINCT FROM 'object'
   OR jsonb_typeof(o.result_json) IS DISTINCT FROM 'object'
   OR octet_length(convert_to(a.before_json::text,'UTF8'))>8388608
   OR octet_length(convert_to(a.after_json::text,'UTF8'))>8388608
   OR octet_length(convert_to(o.result_json::text,'UTF8'))>8388608
   OR a.before_json->'customerId' IS DISTINCT FROM to_jsonb(customer)
   OR a.after_json->'customerId' IS DISTINCT FROM to_jsonb(customer)
   OR o.result_json->'customerId' IS DISTINCT FROM to_jsonb(customer)
   OR o.result_json->'operationId' IS DISTINCT FROM to_jsonb(a.id)
   OR o.result_json->'requestId' IS DISTINCT FROM to_jsonb(a.request_id)
   OR o.result_json#>'{result,resourceId}' IS DISTINCT FROM to_jsonb(device)
   OR jsonb_typeof(a.before_json->'revision') IS DISTINCT FROM 'number'
   OR jsonb_typeof(a.after_json->'revision') IS DISTINCT FROM 'number'
   OR a.before_json->>'revision' !~ '^[1-9][0-9]{0,18}$'
   OR a.after_json->>'revision' !~ '^[1-9][0-9]{0,18}$' THEN RETURN false; END IF;
 prior:=(a.before_json->>'revision')::bigint;next_revision:=(a.after_json->>'revision')::bigint;
 IF prior>=9223372036854775807 OR next_revision<>prior+1 OR o.result_json->'revision' IS DISTINCT FROM to_jsonb(next_revision) THEN RETURN false; END IF;
 RETURN true;
EXCEPTION WHEN data_exception THEN RETURN false;
END $$;

CREATE FUNCTION rc_comp_group_legacy_causal_valid(original_event public.audit_event,original_receipt public.operation,
 causal_event public.audit_event,causal_receipt public.operation) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE old jsonb:=original_event.before_json#>'{data,groupEditEvidence}';
        next_state jsonb:=original_event.after_json#>'{data,groupEditEvidence}';
        result_body jsonb:=causal_receipt.result_json->'result'; kind text; key text;
        ports uuid[]; groups uuid[]; cables uuid[]; original_body jsonb:=original_receipt.result_json->'result';
BEGIN
 IF NOT public.rc_comp_group_legacy_header_valid(causal_event,causal_receipt,original_event.systemhaus_id,
      (original_event.after_json->>'customerId')::uuid,original_event.actor_id,original_event.resource_id) THEN RETURN false; END IF;
 IF causal_event.id=original_event.id THEN
   RETURN causal_receipt.request_id=original_receipt.request_id AND causal_event.action='inventory.device.editPortGroups';
 END IF;
 IF causal_event.action<>'inventory.operations.compensate'
   OR causal_event.before_json->'revision' IS DISTINCT FROM original_event.after_json->'revision'
   OR result_body->'compensatedOperationId' IS DISTINCT FROM to_jsonb(original_event.id)
   OR causal_event.before_json#>'{data,groupEditEvidence}' IS DISTINCT FROM next_state
   OR causal_event.after_json#>'{data,groupEditEvidence}' IS DISTINCT FROM old
   OR jsonb_typeof(result_body) IS DISTINCT FROM 'object' THEN RETURN false; END IF;
 kind:=result_body->>'compensationKind';
 IF kind NOT IN ('groupGrowth','groupReduction') OR kind IS NULL
   OR causal_event.before_json#>>'{data,kind}' IS DISTINCT FROM kind
   OR causal_event.after_json#>>'{data,kind}' IS DISTINCT FROM kind THEN RETURN false; END IF;
 IF kind='groupGrowth' THEN
   IF (SELECT count(*) FROM jsonb_object_keys(result_body))<>5
     OR NOT result_body ?& ARRAY['resourceId','compensationKind','removedPortIds','removedGroupIds','compensatedOperationId'] THEN RETURN false; END IF;
   FOR key IN SELECT value FROM (VALUES('groups'),('ports')) AS keys(value) LOOP
     IF EXISTS(SELECT 1 FROM jsonb_array_elements(old->key) prior WHERE NOT EXISTS(
       SELECT 1 FROM jsonb_array_elements(next_state->key) next WHERE next=prior)) THEN RETURN false; END IF;
   END LOOP;
   IF old->'connections' IS DISTINCT FROM next_state->'connections'
      OR old->'connectionEndpoints' IS DISTINCT FROM next_state->'connectionEndpoints' THEN RETURN false; END IF;
   ports:=ARRAY(SELECT (p->>'id')::uuid FROM jsonb_array_elements(next_state->'ports') p WHERE NOT EXISTS(
     SELECT 1 FROM jsonb_array_elements(old->'ports') prior WHERE prior->'id'=p->'id'));
   groups:=ARRAY(SELECT (g->>'id')::uuid FROM jsonb_array_elements(next_state->'groups') g WHERE NOT EXISTS(
     SELECT 1 FROM jsonb_array_elements(old->'groups') prior WHERE prior->'id'=g->'id'));
   IF cardinality(ports) NOT BETWEEN 1 AND 256 OR cardinality(ports)+cardinality(groups)>256
     OR cardinality(ARRAY(SELECT DISTINCT id FROM unnest(ports||groups) id))<>cardinality(ports)+cardinality(groups)
     OR NOT public.rc_comp_group_legacy_ids_equal(original_body->'createdIds',ports||groups)
     OR NOT public.rc_comp_group_legacy_ids_equal(original_body->'removedIds',ARRAY[]::uuid[])
     OR NOT public.rc_comp_group_legacy_ids_equal(result_body->'removedPortIds',ports)
     OR NOT public.rc_comp_group_legacy_ids_equal(result_body->'removedGroupIds',groups) THEN RETURN false; END IF;
 ELSE
   IF (SELECT count(*) FROM jsonb_object_keys(result_body))<>6
      OR NOT result_body ?& ARRAY['resourceId','compensationKind','restoredPortIds','restoredGroupIds','restoredConnectionIds','compensatedOperationId'] THEN RETURN false; END IF;
   FOR key IN SELECT value FROM (VALUES('groups'),('ports')) AS keys(value) LOOP
     IF EXISTS(SELECT 1 FROM jsonb_array_elements(next_state->key) next WHERE NOT EXISTS(
       SELECT 1 FROM jsonb_array_elements(old->key) prior WHERE prior=next)) THEN RETURN false; END IF;
   END LOOP;
   ports:=ARRAY(SELECT (p->>'id')::uuid FROM jsonb_array_elements(old->'ports') p WHERE NOT EXISTS(
     SELECT 1 FROM jsonb_array_elements(next_state->'ports') next WHERE next->'id'=p->'id'));
   groups:=ARRAY(SELECT (g->>'id')::uuid FROM jsonb_array_elements(old->'groups') g WHERE NOT EXISTS(
     SELECT 1 FROM jsonb_array_elements(next_state->'groups') next WHERE next->'id'=g->'id'));
   cables:=ARRAY(SELECT (c->>'id')::uuid FROM jsonb_array_elements(old->'connections') c WHERE NOT EXISTS(
     SELECT 1 FROM jsonb_array_elements(next_state->'connections') next WHERE next->'id'=c->'id'));
   IF cardinality(ports) NOT BETWEEN 1 AND 256 OR cardinality(ports)+cardinality(groups)>256
     OR cardinality(ARRAY(SELECT DISTINCT id FROM unnest(ports||groups||cables) id))<>cardinality(ports)+cardinality(groups)+cardinality(cables)
     OR original_event.resource_id=ANY(ports||groups||cables)
     OR NOT public.rc_comp_group_legacy_ids_equal(original_body->'createdIds',ARRAY[]::uuid[])
     OR NOT public.rc_comp_group_legacy_ids_equal(original_body->'removedIds',ports)
     OR NOT public.rc_comp_group_legacy_ids_equal(result_body->'restoredPortIds',ports)
     OR NOT public.rc_comp_group_legacy_ids_equal(result_body->'restoredGroupIds',groups)
     OR NOT public.rc_comp_group_legacy_ids_equal(result_body->'restoredConnectionIds',cables) THEN RETURN false; END IF;
 END IF;
 RETURN true;
EXCEPTION WHEN data_exception THEN RETURN false;
END $$;

CREATE FUNCTION rc_comp_group_legacy_binding_valid(evidence uuid) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE d public.inventory_compensation_group_document%ROWTYPE; a public.audit_event%ROWTYPE;
        o public.operation%ROWTYPE; u public.audit_event%ROWTYPE; receipt public.operation%ROWTYPE;
        customer uuid; digest text;
BEGIN
 SELECT * INTO d FROM public.inventory_compensation_group_document WHERE evidence_id=evidence;
 IF NOT FOUND THEN RETURN false; END IF;
 IF d.capture_kind='original' THEN
   RETURN d.eligibility_operation_id IS NULL AND d.eligibility_request_id IS NULL;
 END IF;
 IF d.capture_kind<>'legacy_supplement' THEN RETURN false; END IF;
 SELECT * INTO a FROM public.audit_event WHERE id=d.source_operation_id;
 SELECT * INTO o FROM public.operation WHERE systemhaus_id=d.systemhaus_id AND actor_id=d.actor_id AND request_id=d.source_request_id;
 IF a.id IS NULL OR a.action IS DISTINCT FROM 'inventory.device.editPortGroups'
   OR NOT public.rc_comp_group_legacy_header_valid(a,o,d.systemhaus_id,d.customer_id,d.actor_id,d.resource_id)
   OR a.before_json->'revision' IS DISTINCT FROM to_jsonb(d.before_revision)
   OR a.after_json->'revision' IS DISTINCT FROM to_jsonb(d.after_revision)
   OR NOT public.rc_comp_group_legacy_v1_valid(a.before_json#>'{data,groupEditEvidence}',d.systemhaus_id,d.customer_id,d.resource_id)
   OR NOT public.rc_comp_group_legacy_v1_valid(a.after_json#>'{data,groupEditEvidence}',d.systemhaus_id,d.customer_id,d.resource_id) THEN RETURN false; END IF;
 digest:=encode(sha256(convert_to(jsonb_build_object('before',a.before_json,'after',a.after_json,'result',o.result_json)::text,'UTF8')),'hex');
 IF d.legacy_audit_sha256 IS DISTINCT FROM digest THEN RETURN false; END IF;
 SELECT * INTO u FROM public.audit_event WHERE id=d.eligibility_operation_id;
 SELECT * INTO receipt FROM public.operation WHERE systemhaus_id=d.systemhaus_id AND actor_id=d.actor_id AND request_id=d.eligibility_request_id;
 RETURN (u.request_id=d.eligibility_request_id AND u.after_json->'revision'=to_jsonb(d.eligibility_revision)
   AND public.rc_comp_group_legacy_causal_valid(a,o,u,receipt)) IS TRUE;
EXCEPTION WHEN data_exception THEN RETURN false;
END $$;

CREATE FUNCTION rc_comp_group_legacy_append_row(evidence uuid,section_name text,data jsonb) RETURNS void
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE bytes bytea:=convert_to(data::text,'UTF8'); count_bytes integer; idx integer; id_value uuid; ord smallint;
BEGIN
 count_bytes:=octet_length(bytes);
 SELECT coalesce(max(row_index),-1)+1 INTO idx FROM public.inventory_compensation_group_row WHERE evidence_id=evidence AND section=section_name;
 IF section_name IN ('beforeConnectionEndpoints','afterConnectionEndpoints') THEN id_value:=(data->>'connection_id')::uuid;ord:=(data->>'ordinal')::smallint;
 ELSE id_value:=(data->>'id')::uuid;ord:=-1; END IF;
 INSERT INTO public.inventory_compensation_group_row(evidence_id,section,row_index,row_id,row_ordinal,row_data,row_byte_length,row_part_count)
 VALUES(evidence,section_name,idx,id_value,ord,data,count_bytes,(count_bytes+65535)/65536);
 INSERT INTO public.inventory_compensation_group_row_part(evidence_id,section,row_index,part_index,data)
 SELECT evidence,section_name,idx,n,substring(bytes,n*65536+1,65536) FROM generate_series(0,(count_bytes-1)/65536)n;
END $$;

CREATE FUNCTION rc_comp_group_legacy_prepare(p_evidence uuid,p_house uuid,p_customer uuid,p_actor uuid,p_original_id uuid,p_causal_id uuid,p_expected_revision bigint)
RETURNS TABLE(device_id uuid,source_request_id uuid,before_revision bigint,after_revision bigint,causal_request_id uuid,legacy_audit_sha256 text)
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE a public.audit_event%ROWTYPE; o public.operation%ROWTYPE; u public.audit_event%ROWTYPE;
        receipt public.operation%ROWTYPE; current_revision bigint; phase text; key text; section_name text;
        body jsonb; item jsonb; canonical jsonb; candidate record;
BEGIN
 -- Filter actual own source identity before loading JSON into any application.
 SELECT * INTO a FROM public.audit_event WHERE id=p_original_id AND systemhaus_id=p_house AND actor_id=p_actor;
 SELECT * INTO o FROM public.operation WHERE systemhaus_id=p_house AND actor_id=p_actor AND request_id=a.request_id;
 IF a.id IS NULL OR o.request_id IS NULL OR a.before_json->'customerId' IS DISTINCT FROM to_jsonb(p_customer)
   OR a.after_json->'customerId' IS DISTINCT FROM to_jsonb(p_customer) OR o.result_json->'customerId' IS DISTINCT FROM to_jsonb(p_customer)
 THEN RAISE EXCEPTION USING ERRCODE='P0002',MESSAGE='not_found'; END IF;
 IF a.action IS DISTINCT FROM 'inventory.device.editPortGroups'
   OR NOT public.rc_comp_group_legacy_header_valid(a,o,p_house,p_customer,p_actor,a.resource_id)
   OR NOT public.rc_comp_group_legacy_v1_valid(a.before_json#>'{data,groupEditEvidence}',p_house,p_customer,a.resource_id)
   OR NOT public.rc_comp_group_legacy_v1_valid(a.after_json#>'{data,groupEditEvidence}',p_house,p_customer,a.resource_id)
 THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_unsupported'; END IF;
 SELECT * INTO u FROM public.audit_event WHERE id=p_causal_id AND systemhaus_id=p_house AND actor_id=p_actor;
 SELECT * INTO receipt FROM public.operation WHERE systemhaus_id=p_house AND actor_id=p_actor AND request_id=u.request_id;
 IF u.id IS NULL OR receipt.request_id IS NULL OR u.after_json->'customerId' IS DISTINCT FROM to_jsonb(p_customer)
 THEN RAISE EXCEPTION USING ERRCODE='P0002',MESSAGE='not_found'; END IF;
 IF NOT public.rc_comp_group_legacy_causal_valid(a,o,u,receipt)
 THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_unsupported'; END IF;
 -- Caller already owns the p_house/p_customer/identity protocol. This check does
 -- not acquire a late lock or silently refresh the immediate causal fence.
 SELECT revision INTO current_revision FROM public.customer WHERE systemhaus_id=p_house AND id=p_customer;
 IF current_revision IS DISTINCT FROM p_expected_revision OR u.after_json->'revision' IS DISTINCT FROM to_jsonb(p_expected_revision)
 THEN RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_not_latest'; END IF;
 IF NOT EXISTS(SELECT 1 FROM public.inventory_device WHERE systemhaus_id=p_house AND customer_id=p_customer AND id=a.resource_id)
 THEN RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_state_conflict'; END IF;
 FOR phase IN SELECT value FROM (VALUES('before'),('after')) states(value) LOOP
   body:=CASE phase WHEN 'before' THEN a.before_json ELSE a.after_json END#>'{data,groupEditEvidence}';
   FOR key,section_name IN SELECT * FROM (VALUES('groups',phase||'Groups'),('ports',phase||'Ports'),
      ('connections',phase||'Connections'),('connectionEndpoints',phase||'ConnectionEndpoints')) sections(k,s) LOOP
     FOR item IN SELECT value FROM jsonb_array_elements(body->key)
        ORDER BY coalesce(value->>'id',value->>'connection_id')::uuid,coalesce((value->>'ordinal')::integer,-1) LOOP
       canonical:=public.rc_comp_group_legacy_canonical(section_name,item);
       PERFORM public.rc_comp_group_legacy_append_row(p_evidence,section_name,canonical);
     END LOOP;
   END LOOP;
 END LOOP;
 -- The local/external partition comes from BOTH historical endpoint states,
 -- not from current labels, gn or which of the cables still happens to exist.
 IF EXISTS(SELECT DISTINCT (e.row_data->>'port_id')::uuid FROM public.inventory_compensation_group_row e
    WHERE e.evidence_id=p_evidence AND e.section IN ('beforeConnectionEndpoints','afterConnectionEndpoints')
      AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_group_row p WHERE p.evidence_id=p_evidence
        AND p.section IN ('beforePorts','afterPorts') AND p.row_id=(e.row_data->>'port_id')::uuid)
    EXCEPT SELECT native.id FROM public.inventory_port native WHERE native.systemhaus_id=p_house AND native.customer_id=p_customer AND native.device_id<>a.resource_id)
 THEN RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_state_conflict'; END IF;
 FOR candidate IN SELECT to_jsonb(t) AS data FROM public.inventory_device t WHERE t.systemhaus_id=p_house AND t.customer_id=p_customer AND t.id=a.resource_id LOOP
   PERFORM public.rc_comp_group_legacy_append_row(p_evidence,'deviceAnchor',candidate.data); END LOOP;
 FOR candidate IN SELECT to_jsonb(t) AS data FROM public.inventory_port t WHERE t.systemhaus_id=p_house AND t.customer_id=p_customer AND t.device_id<>a.resource_id
   AND EXISTS(SELECT 1 FROM public.inventory_compensation_group_row e WHERE e.evidence_id=p_evidence
     AND e.section IN ('beforeConnectionEndpoints','afterConnectionEndpoints') AND (e.row_data->>'port_id')::uuid=t.id)
   ORDER BY t.id LOOP PERFORM public.rc_comp_group_legacy_append_row(p_evidence,'externalPortAnchors',candidate.data); END LOOP;
 FOR candidate IN SELECT to_jsonb(t) AS data FROM public.inventory_port_group t WHERE t.systemhaus_id=p_house AND t.customer_id=p_customer
   AND EXISTS(SELECT 1 FROM public.inventory_compensation_group_row p WHERE p.evidence_id=p_evidence AND p.section='externalPortAnchors' AND (p.row_data->>'group_id')::uuid=t.id)
   ORDER BY t.id LOOP PERFORM public.rc_comp_group_legacy_append_row(p_evidence,'externalGroupAnchors',candidate.data); END LOOP;
 FOR candidate IN SELECT to_jsonb(t) AS data FROM public.inventory_device t WHERE t.systemhaus_id=p_house AND t.customer_id=p_customer
   AND EXISTS(SELECT 1 FROM public.inventory_compensation_group_row g WHERE g.evidence_id=p_evidence AND g.section='externalGroupAnchors' AND (g.row_data->>'device_id')::uuid=t.id)
   ORDER BY t.id LOOP PERFORM public.rc_comp_group_legacy_append_row(p_evidence,'externalDeviceAnchors',candidate.data); END LOOP;
 IF NOT public.rc_comp_group_source_valid(p_evidence,p_house,p_customer,a.resource_id)
 THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_unsupported'; END IF;
 RETURN QUERY SELECT a.resource_id,a.request_id,(a.before_json->>'revision')::bigint,(a.after_json->>'revision')::bigint,u.request_id,
   encode(sha256(convert_to(jsonb_build_object('before',a.before_json,'after',a.after_json,'result',o.result_json)::text,'UTF8')),'hex');
END $$;
