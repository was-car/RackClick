-- I02 V01 audit supplement, not migration49 or enabled browser admission.
-- Reuse inventory48's seventeen actual port columns, InventoryCompensation.cs,
-- GroupLegacyAdapter and the existing native row/fragments/root/transition.
-- The v1 audit ceiling8MiB and1..256 ports do not cap new native evidence.
-- https://www.postgresql.org/docs/17/functions-json.html
-- https://www.postgresql.org/docs/17/functions-binarystring.html
-- https://www.postgresql.org/docs/17/sql-createtrigger.html

CREATE FUNCTION rc_comp_legacy_ports_header_valid(a public.audit_event,o public.operation,
 house uuid,customer uuid,actor uuid,device uuid) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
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
 RETURN (prior<9223372036854775807 AND next_revision=prior+1 AND o.result_json->'revision'=to_jsonb(next_revision)) IS TRUE;
EXCEPTION WHEN data_exception THEN RETURN false;
END $$;

CREATE FUNCTION rc_comp_legacy_ports_images_valid(old_state jsonb,new_state jsonb,house uuid,customer uuid,device uuid)
RETURNS boolean LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE n integer; i integer; old_row jsonb; new_row jsonb; group_id uuid; family text; changed boolean:=false;
 mutable constant text[]:=ARRAY['status','label','color','face','poe','watts','type'];
BEGIN
 IF jsonb_typeof(old_state) IS DISTINCT FROM 'array' OR jsonb_typeof(new_state) IS DISTINCT FROM 'array'
   OR jsonb_array_length(old_state) NOT BETWEEN 1 AND 256 OR jsonb_array_length(old_state)<>jsonb_array_length(new_state)
 THEN RETURN false; END IF;
 n:=jsonb_array_length(old_state);group_id:=(old_state#>>'{0,group_id}')::uuid;
 family:=CASE old_state#>>'{0,type}' WHEN 'rj45_poe' THEN 'rj45' ELSE old_state#>>'{0,type}' END;
 IF group_id IS NULL OR family IS NULL OR (SELECT count(DISTINCT value->>'id') FROM jsonb_array_elements(old_state))<>n THEN RETURN false; END IF;
 FOR i IN 0..n-1 LOOP
   old_row:=old_state->i;new_row:=new_state->i;
   -- The existing typed validator closes the seventeen actual inventory48
   -- names/types, including connector_family, power_role and properties.
   IF NOT public.rc_comp_journal_row_valid('inventory_port',old_row,house,customer)
     OR NOT public.rc_comp_journal_row_valid('inventory_port',new_row,house,customer)
     OR old_row->'id' IS DISTINCT FROM new_row->'id'
     OR old_row->'device_id' IS DISTINCT FROM to_jsonb(device) OR new_row->'device_id' IS DISTINCT FROM to_jsonb(device)
     OR old_row->'group_id' IS DISTINCT FROM to_jsonb(group_id) OR new_row->'group_id' IS DISTINCT FROM to_jsonb(group_id)
     OR old_row->>'connector_family' IS DISTINCT FROM family OR new_row->>'connector_family' IS DISTINCT FROM family
     OR (CASE old_row->>'type' WHEN 'rj45_poe' THEN 'rj45' ELSE old_row->>'type' END) IS DISTINCT FROM family
     OR (CASE new_row->>'type' WHEN 'rj45_poe' THEN 'rj45' ELSE new_row->>'type' END) IS DISTINCT FROM family
     OR (family<>'power' AND (old_row->>'power_role'<>'unspecified' OR new_row->>'power_role'<>'unspecified'))
     OR (family<>'rj45' AND ((old_row->>'poe')::boolean OR (new_row->>'poe')::boolean))
     OR (old_row-mutable) IS DISTINCT FROM (new_row-mutable) THEN RETURN false; END IF;
   -- Mirror the old V01 inverse, including alias-only normalizations. An
   -- unrelated edit preserves a literal rj45_poe/false old alias unchanged.
   IF old_row->'poe' IS DISTINCT FROM new_row->'poe' OR old_row->'type' IS DISTINCT FROM new_row->'type' THEN
     IF family<>'rj45' OR new_row->>'type' IS DISTINCT FROM (CASE WHEN (new_row->>'poe')::boolean THEN 'rj45_poe' ELSE 'rj45' END)
     THEN RETURN false; END IF;
   END IF;
   changed:=changed OR old_row IS DISTINCT FROM new_row;
 END LOOP;
 RETURN changed;
EXCEPTION WHEN data_exception THEN RETURN false;
END $$;

CREATE FUNCTION rc_comp_legacy_ports_original_valid(a public.audit_event,o public.operation,
 house uuid,customer uuid,actor uuid,device uuid) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE result_body jsonb:=o.result_json->'result'; ids jsonb;
BEGIN
 IF a.action IS DISTINCT FROM 'inventory.ports.update'
   OR NOT public.rc_comp_legacy_ports_header_valid(a,o,house,customer,actor,device)
   OR NOT public.rc_comp_legacy_ports_images_valid(a.before_json->'data',a.after_json->'data',house,customer,device)
   OR jsonb_typeof(result_body) IS DISTINCT FROM 'object'
   OR (SELECT count(*) FROM jsonb_object_keys(result_body))<>2
   OR NOT result_body ?& ARRAY['resourceId','changedIds'] THEN RETURN false; END IF;
 SELECT jsonb_agg(value->'id' ORDER BY ord) INTO ids FROM jsonb_array_elements(a.before_json->'data') WITH ORDINALITY items(value,ord);
 RETURN result_body->'changedIds' IS NOT DISTINCT FROM ids;
EXCEPTION WHEN data_exception THEN RETURN false;
END $$;

CREATE FUNCTION rc_comp_legacy_ports_causal_valid(a public.audit_event,o public.operation,
 u public.audit_event,receipt public.operation) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE customer uuid:=(a.after_json->>'customerId')::uuid; body jsonb:=receipt.result_json->'result';
BEGIN
 IF NOT public.rc_comp_legacy_ports_header_valid(u,receipt,a.systemhaus_id,customer,a.actor_id,a.resource_id) THEN RETURN false; END IF;
 IF u.id=a.id THEN RETURN receipt.request_id=o.request_id AND u.action='inventory.ports.update'; END IF;
 RETURN (u.action='inventory.operations.compensate' AND u.before_json->'revision'=a.after_json->'revision'
   AND u.before_json->'data'=a.after_json->'data' AND u.after_json->'data'=a.before_json->'data'
   AND jsonb_typeof(body)='object' AND (SELECT count(*) FROM jsonb_object_keys(body))=3
   AND body ?& ARRAY['resourceId','changedIds','compensatedOperationId']
   AND body->'compensatedOperationId'=to_jsonb(a.id)
   AND body->'changedIds'=o.result_json#>'{result,changedIds}') IS TRUE;
EXCEPTION WHEN data_exception THEN RETURN false;
END $$;

CREATE FUNCTION rc_comp_journal_legacy_ports_binding_valid(operation uuid) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE d public.inventory_compensation_journal_document%ROWTYPE; a public.audit_event%ROWTYPE; o public.operation%ROWTYPE;
 u public.audit_event%ROWTYPE; receipt public.operation%ROWTYPE; i integer; old_row jsonb; new_row jsonb; digest text;
BEGIN
 SELECT * INTO d FROM public.inventory_compensation_journal_document WHERE operation_id=operation;
 IF NOT FOUND OR d.capture_kind<>'legacy_audit_supplement' OR d.command<>'ports.update' OR d.direction<>'original'
   OR d.original_operation_id<>operation OR d.causal_operation_id<>operation THEN RETURN false; END IF;
 SELECT * INTO a FROM public.audit_event WHERE id=operation AND systemhaus_id=d.systemhaus_id AND actor_id=d.actor_id;
 SELECT * INTO o FROM public.operation WHERE systemhaus_id=d.systemhaus_id AND actor_id=d.actor_id AND request_id=d.request_id;
 IF NOT public.rc_comp_legacy_ports_original_valid(a,o,d.systemhaus_id,d.customer_id,d.actor_id,d.resource_id)
   OR a.request_id IS DISTINCT FROM d.request_id OR a.before_json->'revision' IS DISTINCT FROM to_jsonb(d.before_revision)
   OR a.after_json->'revision' IS DISTINCT FROM to_jsonb(d.after_revision) THEN RETURN false; END IF;
 -- Exact PG17 JSONB/UTF8 digest, identical framing to the group v1 supplement:
 -- SHA256(jsonb_build_object(before,after,result)::text UTF8), lowercase hex.
 -- Not a .NET string digest, a password/MAC or a rewriting of request_hash.
 digest:=encode(sha256(convert_to(jsonb_build_object('before',a.before_json,'after',a.after_json,'result',o.result_json)::text,'UTF8')),'hex');
 IF digest IS DISTINCT FROM d.legacy_audit_sha256 THEN RETURN false; END IF;
 SELECT * INTO u FROM public.audit_event WHERE id=d.eligibility_operation_id AND systemhaus_id=d.systemhaus_id AND actor_id=d.actor_id;
 SELECT * INTO receipt FROM public.operation WHERE systemhaus_id=d.systemhaus_id AND actor_id=d.actor_id AND request_id=d.eligibility_request_id;
 IF u.request_id IS DISTINCT FROM d.eligibility_request_id OR u.after_json->'revision' IS DISTINCT FROM to_jsonb(d.eligibility_revision)
   OR NOT public.rc_comp_legacy_ports_causal_valid(a,o,u,receipt) THEN RETURN false; END IF;
 IF (SELECT count(*) FROM public.inventory_compensation_journal_event WHERE operation_id=operation)<>jsonb_array_length(a.before_json->'data') THEN RETURN false; END IF;
 FOR i IN 0..jsonb_array_length(a.before_json->'data')-1 LOOP
   old_row:=a.before_json->'data'->i;new_row:=a.after_json->'data'->i;
   IF NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_event e WHERE e.operation_id=operation
     AND e.table_name='inventory_port' AND e.row_id=(old_row->>'id')::uuid AND e.row_ordinal=-1 AND e.event_kind='U'
     AND e.old_json IS NOT DISTINCT FROM old_row AND e.new_json IS NOT DISTINCT FROM new_row) THEN RETURN false; END IF;
 END LOOP;
 -- Historical integrity only: current revision/current xid are checked by the
 -- preparation/sealing path, not here. This function must not call storage_valid.
 RETURN true;
EXCEPTION WHEN data_exception THEN RETURN false;
END $$;

CREATE FUNCTION rc_comp_journal_legacy_ports_prepare(p_house uuid,p_customer uuid,p_actor uuid,p_original uuid,p_causal uuid,p_revision bigint)
RETURNS TABLE(device_id uuid,source_request_id uuid,before_revision bigint,after_revision bigint,source_result_sha256 text,
 causal_request_id uuid,eligibility_revision bigint,legacy_audit_sha256 text)
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE a public.audit_event%ROWTYPE; o public.operation%ROWTYPE; u public.audit_event%ROWTYPE; receipt public.operation%ROWTYPE;
 old_row jsonb; new_row jsonb; live jsonb; target jsonb; context_value jsonb; i integer; current_revision bigint; audit_digest text; result_digest text;
BEGIN
 SELECT * INTO a FROM public.audit_event WHERE id=p_original AND systemhaus_id=p_house AND actor_id=p_actor;
 SELECT * INTO o FROM public.operation WHERE systemhaus_id=p_house AND actor_id=p_actor AND request_id=a.request_id;
 IF a.id IS NULL OR o.request_id IS NULL OR a.before_json->'customerId' IS DISTINCT FROM to_jsonb(p_customer)
   OR a.after_json->'customerId' IS DISTINCT FROM to_jsonb(p_customer) OR o.result_json->'customerId' IS DISTINCT FROM to_jsonb(p_customer)
 THEN RAISE EXCEPTION USING ERRCODE='P0002',MESSAGE='not_found'; END IF;
 IF NOT public.rc_comp_legacy_ports_original_valid(a,o,p_house,p_customer,p_actor,a.resource_id)
 THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_unsupported'; END IF;
 SELECT * INTO u FROM public.audit_event WHERE id=p_causal AND systemhaus_id=p_house AND actor_id=p_actor;
 SELECT * INTO receipt FROM public.operation WHERE systemhaus_id=p_house AND actor_id=p_actor AND request_id=u.request_id;
 IF u.id IS NULL OR receipt.request_id IS NULL OR u.before_json->'customerId' IS DISTINCT FROM to_jsonb(p_customer)
   OR u.after_json->'customerId' IS DISTINCT FROM to_jsonb(p_customer) OR receipt.result_json->'customerId' IS DISTINCT FROM to_jsonb(p_customer)
 THEN RAISE EXCEPTION USING ERRCODE='P0002',MESSAGE='not_found'; END IF;
 IF NOT public.rc_comp_legacy_ports_causal_valid(a,o,u,receipt)
 THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_unsupported'; END IF;
 SELECT revision INTO current_revision FROM public.customer WHERE systemhaus_id=p_house AND id=p_customer;
 IF current_revision IS DISTINCT FROM p_revision OR u.after_json->'revision' IS DISTINCT FROM to_jsonb(p_revision)
 THEN RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_not_latest'; END IF;
 IF coalesce(current_setting('rackclick.compensation_journal_context',true),'')<>''
 THEN RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_journal_capture_active'; END IF;
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_journal_document WHERE operation_id=p_original)
 THEN RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_evidence_exists'; END IF;
 IF NOT EXISTS(SELECT 1 FROM public.inventory_device WHERE systemhaus_id=p_house AND customer_id=p_customer AND id=a.resource_id)
   OR NOT EXISTS(SELECT 1 FROM public.inventory_port_group g WHERE g.systemhaus_id=p_house AND g.customer_id=p_customer
     AND g.device_id=a.resource_id AND g.id=(a.before_json#>>'{data,0,group_id}')::uuid
     AND g.type=a.before_json#>>'{data,0,connector_family}')
 THEN RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_state_conflict'; END IF;
 -- Parent/aggregate locks and current authority belong to the caller. Inspect
 -- the correct causal side without acquiring a second, late lock protocol.
 target:=CASE WHEN p_causal=p_original THEN a.after_json->'data' ELSE a.before_json->'data' END;
 FOR new_row IN SELECT value FROM jsonb_array_elements(target) LOOP
   SELECT to_jsonb(p) INTO live FROM public.inventory_port p WHERE p.systemhaus_id=p_house AND p.customer_id=p_customer AND p.id=(new_row->>'id')::uuid;
   IF NOT FOUND OR live IS DISTINCT FROM new_row THEN RAISE EXCEPTION USING ERRCODE='40001',MESSAGE='compensation_state_conflict'; END IF;
 END LOOP;
 audit_digest:=encode(sha256(convert_to(jsonb_build_object('before',a.before_json,'after',a.after_json,'result',o.result_json)::text,'UTF8')),'hex');
 result_digest:=encode(sha256(convert_to(o.result_json::text,'UTF8')),'hex');
 context_value:=jsonb_build_object('systemhausId',p_house,'customerId',p_customer,'actorId',p_actor,'requestId',a.request_id,
   'operationId',p_original,'command','ports.update','direction','original','transactionId',pg_current_xact_id()::text);
 FOR i IN 0..jsonb_array_length(a.before_json->'data')-1 LOOP
   old_row:=a.before_json->'data'->i;new_row:=a.after_json->'data'->i;
   INSERT INTO public.inventory_compensation_journal_event(operation_id,systemhaus_id,customer_id,actor_id,request_id,command,direction,
     context_json,table_name,row_id,row_ordinal,event_kind,old_json,new_json)
   VALUES(p_original,p_house,p_customer,p_actor,a.request_id,'ports.update','original',context_value,'inventory_port',(old_row->>'id')::uuid,-1,'U',old_row,new_row);
 END LOOP;
 INSERT INTO public.inventory_compensation_journal_document(operation_id,systemhaus_id,customer_id,actor_id,request_id,command,direction,
   context_json,row_schema_profile,resource_id,before_revision,after_revision,source_result_sha256,original_operation_id,causal_operation_id,
   capture_kind,eligibility_operation_id,eligibility_request_id,eligibility_revision,legacy_audit_sha256)
 VALUES(p_original,p_house,p_customer,p_actor,a.request_id,'ports.update','original',context_value,'inventory48',a.resource_id,
   (a.before_json->>'revision')::bigint,(a.after_json->>'revision')::bigint,result_digest,p_original,p_original,
   'legacy_audit_supplement',p_causal,u.request_id,p_revision,audit_digest);
 IF NOT public.rc_comp_journal_storage_valid(p_original) OR NOT public.rc_comp_journal_live_valid(p_original)
 THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_unsupported'; END IF;
 RETURN QUERY SELECT a.resource_id,a.request_id,(a.before_json->>'revision')::bigint,(a.after_json->>'revision')::bigint,
   result_digest,u.request_id,p_revision,audit_digest;
END $$;

CREATE FUNCTION rc_comp_journal_legacy_frame_required() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
BEGIN
 IF NEW.capture_kind='legacy_audit_supplement' AND NOT EXISTS(
   SELECT 1 FROM public.inventory_compensation_journal_rows_document d WHERE d.evidence_id=NEW.operation_id
     AND d.source_operation_id=NEW.operation_id AND d.systemhaus_id=NEW.systemhaus_id AND d.customer_id=NEW.customer_id
     AND d.actor_id=NEW.actor_id AND d.source_request_id=NEW.request_id AND d.resource_id=NEW.resource_id
     AND d.source_command='ports.update' AND d.capture_xid=NEW.capture_xid
     AND d.row_schema_profile='inventory48-journal-v2')
 THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_legacy_frame_missing'; END IF;
 RETURN NULL;
END $$;
CREATE CONSTRAINT TRIGGER compensation_journal_legacy_complete AFTER INSERT ON inventory_compensation_journal_document
DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_legacy_frame_required();
