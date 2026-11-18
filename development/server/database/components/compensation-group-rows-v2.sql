-- Isolated component; NOT a migration and NOT registered in an installer.
-- Requires inventory48 and compensation-evidence-v2.sql. Owner applies this DDL;
-- future runtime receives SELECT/INSERT only. All functions use invoker rights.
-- Canonical row bytes are PostgreSQL17 convert_to(row_data::text,'UTF8').
-- SQL validates storage, not authorization, cross-section graph, or document roots.
CREATE TABLE inventory_compensation_group_document (
 evidence_id uuid PRIMARY KEY,
 systemhaus_id uuid NOT NULL, customer_id uuid NOT NULL, actor_id uuid NOT NULL,
 resource_id uuid NOT NULL, source_operation_id uuid NOT NULL, source_request_id uuid NOT NULL,
 source_command text NOT NULL CHECK(source_command='device.editPortGroups'),
 row_schema_profile text NOT NULL CHECK(row_schema_profile='inventory48'),
 before_revision bigint NOT NULL CHECK(before_revision>=1 AND before_revision<9223372036854775807),
 after_revision bigint NOT NULL CHECK(after_revision=before_revision+1),
 source_result_sha256 text NOT NULL CHECK(source_result_sha256 ~ '^[0-9a-f]{64}$'),
 root_sha256 text NOT NULL CHECK(root_sha256 ~ '^[0-9a-f]{64}$'),
 capture_kind text NOT NULL CHECK(capture_kind IN ('original','legacy_supplement')),
 eligibility_revision bigint, legacy_audit_sha256 text,
 CHECK((capture_kind='original' AND eligibility_revision IS NULL AND legacy_audit_sha256 IS NULL)
   OR (capture_kind='legacy_supplement' AND eligibility_revision IS NOT NULL AND eligibility_revision>=1
       AND legacy_audit_sha256 IS NOT NULL AND legacy_audit_sha256 ~ '^[0-9a-f]{64}$')),
 CONSTRAINT comp_group_document_customer_fk FOREIGN KEY(systemhaus_id,customer_id)
   REFERENCES customer(systemhaus_id,id) DEFERRABLE INITIALLY DEFERRED,
 CONSTRAINT comp_group_document_source_operation_fk FOREIGN KEY(source_operation_id)
   REFERENCES audit_event(id) DEFERRABLE INITIALLY DEFERRED,
 CONSTRAINT comp_group_document_source_request_fk FOREIGN KEY(systemhaus_id,actor_id,source_request_id)
   REFERENCES operation(systemhaus_id,actor_id,request_id) DEFERRABLE INITIALLY DEFERRED
);
CREATE TABLE inventory_compensation_group_row (
 evidence_id uuid NOT NULL,
 section text NOT NULL CHECK(section IN ('beforeGroups','afterGroups','beforePorts','afterPorts',
   'beforeConnections','afterConnections','beforeConnectionEndpoints','afterConnectionEndpoints',
   'deviceAnchor','externalPortAnchors','externalGroupAnchors','externalDeviceAnchors')),
 row_index integer NOT NULL CHECK(row_index>=0), row_id uuid NOT NULL,
 row_ordinal smallint NOT NULL,
 row_data jsonb NOT NULL CHECK(jsonb_typeof(row_data)='object'),
 row_byte_length bigint NOT NULL CHECK(row_byte_length>0),
 row_part_count integer NOT NULL CHECK(row_part_count>0),
 PRIMARY KEY(evidence_id,section,row_index),
 UNIQUE(evidence_id,section,row_id,row_ordinal),
 CONSTRAINT comp_group_row_document_fk FOREIGN KEY(evidence_id)
   REFERENCES inventory_compensation_group_document(evidence_id) DEFERRABLE INITIALLY DEFERRED,
 CONSTRAINT comp_group_row_manifest_fk FOREIGN KEY(evidence_id,section)
   REFERENCES inventory_compensation_evidence_manifest(evidence_id,section) DEFERRABLE INITIALLY DEFERRED
);
CREATE TABLE inventory_compensation_group_row_part (
 evidence_id uuid NOT NULL, section text NOT NULL,
 row_index integer NOT NULL CHECK(row_index>=0), part_index integer NOT NULL CHECK(part_index>=0),
 data bytea NOT NULL CHECK(octet_length(data) BETWEEN 1 AND 65536),
 PRIMARY KEY(evidence_id,section,row_index,part_index),
 CONSTRAINT comp_group_row_part_row_fk FOREIGN KEY(evidence_id,section,row_index)
   REFERENCES inventory_compensation_group_row(evidence_id,section,row_index) DEFERRABLE INITIALLY DEFERRED
);

-- One validation event per evidence and TOP transaction, including savepoints.
-- The queue is append-only internal bookkeeping, not an inventory UPSERT.
CREATE TABLE inventory_compensation_group_validation (
 evidence_id uuid NOT NULL,
 validation_xid xid8 NOT NULL DEFAULT pg_current_xact_id(),
 PRIMARY KEY(evidence_id,validation_xid),
 CHECK(validation_xid=pg_current_xact_id()),
 CONSTRAINT comp_group_validation_document_fk FOREIGN KEY(evidence_id)
   REFERENCES inventory_compensation_group_document(evidence_id) DEFERRABLE INITIALLY DEFERRED
);

-- Closed inventory48 composites: populate_record does not run table constraints.
-- Therefore roundtrip checks AND explicit local predicates are both necessary.
-- Only class22 data errors become false; programming/schema errors must surface.
CREATE FUNCTION rc_comp_group_row_valid(section text,data jsonb,house uuid,customer uuid,device uuid)
RETURNS boolean LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE g public.inventory_port_group%ROWTYPE; p public.inventory_port%ROWTYPE;
        c public.inventory_connection%ROWTYPE; e public.inventory_connection_endpoint%ROWTYPE;
        d public.inventory_device%ROWTYPE; ident jsonb; family text; stamp text;
        nil constant uuid := '00000000-0000-0000-0000-000000000000';
BEGIN
 IF data IS NULL OR jsonb_typeof(data) IS DISTINCT FROM 'object'
    OR house IS NULL OR customer IS NULL OR device IS NULL
    OR house=nil OR customer=nil OR device=nil THEN RETURN false; END IF;
 IF data->'systemhaus_id' IS DISTINCT FROM to_jsonb(house)
    OR data->'customer_id' IS DISTINCT FROM to_jsonb(customer) THEN RETURN false; END IF;
 FOR ident IN SELECT value FROM jsonb_each(data)
   WHERE key IN ('id','systemhaus_id','customer_id','device_id','group_id',
                 'connection_id','port_id','rack_id','room_id','mount_parent_id') LOOP
   IF ident=to_jsonb(nil) THEN RETURN false; END IF;
 END LOOP;
 CASE section
 WHEN 'beforeGroups','afterGroups','externalGroupAnchors' THEN
   g:=jsonb_populate_record(NULL::public.inventory_port_group,data);
   IF to_jsonb(g) IS DISTINCT FROM data THEN RETURN false; END IF;
   RETURN (g.id IS NOT NULL AND g.device_id IS NOT NULL
     AND CASE WHEN section='externalGroupAnchors' THEN g.device_id<>device ELSE g.device_id=device END
     AND g.type IN ('rj45','sfp','sfp28','sfp56','qsfp','qsfpdd','mgmt','console','idc',
       'power','usb_a','usb_c','ipc','fiber','sfpdd','cfp2','sas','dsl','telephony','isdn','expansion','power_dc')
     AND g.name IS NOT NULL AND g.prefix IS NOT NULL AND g.sort_order>=0) IS TRUE;
 WHEN 'beforePorts','afterPorts','externalPortAnchors' THEN
   p:=jsonb_populate_record(NULL::public.inventory_port,data);
   IF to_jsonb(p) IS DISTINCT FROM data THEN RETURN false; END IF;
   family:=CASE WHEN p.type='rj45_poe' THEN 'rj45' ELSE p.type END;
   RETURN (p.id IS NOT NULL AND p.device_id IS NOT NULL AND p.group_id IS NOT NULL
     AND CASE WHEN section='externalPortAnchors' THEN p.device_id<>device ELSE p.device_id=device END
     AND p.type IN ('rj45','rj45_poe','sfp','sfp28','sfp56','qsfp','qsfpdd','mgmt','console','idc',
       'power','usb_a','usb_c','ipc','fiber','sfpdd','cfp2','sas','dsl','telephony','isdn','expansion','power_dc')
     AND p.connector_family=family AND p.gn>0 AND p.sort_order>=0 AND p.label IS NOT NULL
     AND p.status IN ('free','reserved','disabled','faulty') AND p.poe IS NOT NULL
     AND (NOT p.poe OR family='rj45') AND p.face IN ('auto','front','rear')
     AND p.power_role IN ('unspecified','inlet','outlet')
     AND (family IN ('power','power_dc') OR p.power_role='unspecified')
     AND (p.watts IS NULL OR (jsonb_typeof(data->'watts')='number' AND p.watts BETWEEN 0 AND 90))
     AND (p.color IS NULL OR p.color ~ '^#[0-9a-fA-F]{6}$')
     AND jsonb_typeof(p.properties)='object') IS TRUE;
 WHEN 'beforeConnections','afterConnections' THEN
   c:=jsonb_populate_record(NULL::public.inventory_connection,data);
   -- to_jsonb(timestamptz) depends on the caller's timezone. Everything else
   -- roundtrips literally; timestamps require an explicit finite UTC string.
   IF (to_jsonb(c)-'created_at') IS DISTINCT FROM (data-'created_at')
      OR jsonb_typeof(data->'created_at') IS DISTINCT FROM 'string' THEN RETURN false; END IF;
   stamp:=data->>'created_at';
   RETURN (c.id IS NOT NULL AND c.note IS NOT NULL
     AND (c.color IS NULL OR c.color ~ '^#[0-9a-fA-F]{6}$')
     AND c.patch IN ('none','planned','progress','done','tested')
     AND jsonb_typeof(c.properties)='object' AND c.created_at IS NOT NULL AND isfinite(c.created_at)
     AND stamp ~ '^[0-9]{4}-[0-9]{2}-[0-9]{2}T([01][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9](\.[0-9]{1,6})?(Z|[+-]00:00)$') IS TRUE;
 WHEN 'beforeConnectionEndpoints','afterConnectionEndpoints' THEN
   e:=jsonb_populate_record(NULL::public.inventory_connection_endpoint,data);
   IF to_jsonb(e) IS DISTINCT FROM data THEN RETURN false; END IF;
   RETURN (e.connection_id IS NOT NULL AND e.port_id IS NOT NULL AND e.ordinal IN (0,1)) IS TRUE;
 WHEN 'deviceAnchor','externalDeviceAnchors' THEN
   d:=jsonb_populate_record(NULL::public.inventory_device,data);
   IF to_jsonb(d) IS DISTINCT FROM data THEN RETURN false; END IF;
   RETURN (d.id IS NOT NULL AND CASE WHEN section='deviceAnchor' THEN d.id=device ELSE d.id<>device END
     AND d.kind IN ('rackEquipment','dose','endDevice') AND d.sort_order>=0
     AND char_length(btrim(d.name)) BETWEEN 1 AND 100 AND jsonb_typeof(d.properties)='object'
     AND (d.poe_budget IS NULL OR (jsonb_typeof(data->'poe_budget')='number' AND d.poe_budget>=0 AND d.poe_budget<1000000))
     AND ((d.kind='rackEquipment' AND d.rack_id IS NOT NULL AND d.room_id IS NULL AND d.size_u IS NOT NULL
           AND (d.size_u BETWEEN 1 AND 1000 OR (d.size_u=0 AND d.hardware_profile_key IS NOT NULL)))
       OR (d.kind IN ('dose','endDevice') AND d.rack_id IS NULL AND d.room_id IS NOT NULL AND d.size_u IS NULL
           AND d.mount_parent_id IS NULL AND d.mount_slot_key IS NULL))
     AND ((d.hardware_profile_key IS NULL AND d.hardware_profile_revision IS NULL
           AND d.mount_parent_id IS NULL AND d.mount_slot_key IS NULL)
       OR (d.hardware_profile_key IS NOT NULL AND d.hardware_profile_key<>''
           AND d.hardware_profile_revision IS NOT NULL AND d.hardware_profile_revision<>''
           AND jsonb_typeof(d.properties->'hardwareProfileVersion')='string'
           AND d.properties->>'hardwareProfileVersion'=d.hardware_profile_revision))
     AND (d.mount_slot_key IS NULL OR d.mount_slot_key<>'')
     AND (d.mount_parent_id IS NULL OR (d.mount_parent_id<>d.id AND d.mount_slot_key IS NOT NULL
           AND d.hardware_profile_key IS NOT NULL))) IS TRUE;
 ELSE RETURN false;
 END CASE;
EXCEPTION WHEN data_exception THEN RETURN false;
END;
$$;

CREATE FUNCTION rc_comp_group_source_valid(evidence uuid,house uuid,customer uuid,device uuid)
RETURNS boolean LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE r public.inventory_compensation_group_row%ROWTYPE; s record;
        bytes bytea; byte_count bigint; n bigint; size bigint; first_index integer; last_index integer;
        nil constant uuid := '00000000-0000-0000-0000-000000000000';
BEGIN
 IF evidence IS NULL OR house IS NULL OR customer IS NULL OR device IS NULL
    OR evidence=nil OR house=nil OR customer=nil OR device=nil THEN RETURN false; END IF;
 IF (SELECT count(*) FROM public.inventory_compensation_group_row
     WHERE evidence_id=evidence AND section='deviceAnchor')<>1 THEN RETURN false; END IF;
 FOR s IN SELECT section,count(*) AS n,min(row_index) AS first_index,max(row_index) AS last_index
   FROM public.inventory_compensation_group_row WHERE evidence_id=evidence GROUP BY section LOOP
   IF s.first_index<>0 OR s.last_index<>s.n-1 OR s.n > (CASE s.section
     WHEN 'beforeGroups' THEN 32 WHEN 'afterGroups' THEN 32 WHEN 'deviceAnchor' THEN 1
     WHEN 'beforePorts' THEN 3072 WHEN 'afterPorts' THEN 3072
     WHEN 'beforeConnections' THEN 3072 WHEN 'afterConnections' THEN 3072
     WHEN 'beforeConnectionEndpoints' THEN 6144 WHEN 'afterConnectionEndpoints' THEN 6144
     WHEN 'externalPortAnchors' THEN 3072 WHEN 'externalGroupAnchors' THEN 3072
     WHEN 'externalDeviceAnchors' THEN 3072 ELSE -1 END) THEN RETURN false; END IF;
 END LOOP;
 IF (SELECT count(DISTINCT row_id) FROM public.inventory_compensation_group_row
     WHERE evidence_id=evidence AND section IN ('beforeConnections','afterConnections'))>3072
    OR (SELECT count(DISTINCT (row_id,row_ordinal)) FROM public.inventory_compensation_group_row
     WHERE evidence_id=evidence AND section IN ('beforeConnectionEndpoints','afterConnectionEndpoints'))>6144
 THEN RETURN false; END IF;
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row_part p
   WHERE p.evidence_id=evidence AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_group_row ownrow
     WHERE ownrow.evidence_id=p.evidence_id AND ownrow.section=p.section AND ownrow.row_index=p.row_index)) THEN RETURN false; END IF;
 FOR r IN SELECT * FROM public.inventory_compensation_group_row WHERE evidence_id=evidence LOOP
   IF NOT public.rc_comp_group_row_valid(r.section,r.row_data,house,customer,device) THEN RETURN false; END IF;
   IF r.section IN ('beforeConnectionEndpoints','afterConnectionEndpoints') THEN
     IF r.row_id IS DISTINCT FROM (r.row_data->>'connection_id')::uuid
        OR r.row_ordinal IS DISTINCT FROM (r.row_data->>'ordinal')::smallint THEN RETURN false; END IF;
   ELSE
     IF r.row_id IS DISTINCT FROM (r.row_data->>'id')::uuid OR r.row_ordinal<>-1 THEN RETURN false; END IF;
   END IF;
   -- Materialize exactly ONE canonical row once, never an aggregate of evidence.
   -- The same bytea is sliced for every part; a large row is not reserialized n times.
   bytes:=convert_to(r.row_data::text,'UTF8'); byte_count:=octet_length(bytes);
   IF r.row_byte_length<>byte_count OR r.row_part_count<>(byte_count+65535)/65536 THEN RETURN false; END IF;
   SELECT count(*),coalesce(sum(octet_length(p.data)),0),min(p.part_index),max(p.part_index)
     INTO n,size,first_index,last_index FROM public.inventory_compensation_group_row_part p
     WHERE p.evidence_id=evidence AND p.section=r.section AND p.row_index=r.row_index;
   IF n<>r.row_part_count OR size<>byte_count OR first_index<>0 OR last_index<>r.row_part_count-1 THEN RETURN false; END IF;
   IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row_part p
     WHERE p.evidence_id=evidence AND p.section=r.section AND p.row_index=r.row_index
       AND p.data IS DISTINCT FROM substring(bytes,p.part_index*65536+1,65536)) THEN RETURN false; END IF;
 END LOOP;
 RETURN true;
END;
$$;

CREATE FUNCTION rc_comp_group_storage_valid(evidence uuid)
RETURNS boolean LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE d public.inventory_compensation_group_document%ROWTYPE; a public.audit_event%ROWTYPE;
        o public.operation%ROWTYPE; m public.inventory_compensation_evidence_manifest%ROWTYPE;
        row_count bigint; row_bytes bigint; part_count bigint; part_bytes bigint;
        first_index integer; last_index integer; expected_context jsonb;
        nil constant uuid := '00000000-0000-0000-0000-000000000000';
BEGIN
 SELECT * INTO d FROM public.inventory_compensation_group_document WHERE evidence_id=evidence;
 IF NOT FOUND THEN RETURN false; END IF;
 IF d.evidence_id=nil OR d.systemhaus_id=nil OR d.customer_id=nil OR d.actor_id=nil
    OR d.resource_id=nil OR d.source_operation_id=nil OR d.source_request_id=nil
    OR NOT EXISTS(SELECT 1 FROM public.customer WHERE systemhaus_id=d.systemhaus_id AND id=d.customer_id)
 THEN RETURN false; END IF;
 SELECT * INTO a FROM public.audit_event WHERE id=d.source_operation_id;
 IF NOT FOUND OR a.systemhaus_id IS DISTINCT FROM d.systemhaus_id OR a.actor_id IS DISTINCT FROM d.actor_id
    OR a.request_id IS DISTINCT FROM d.source_request_id OR a.resource_id IS DISTINCT FROM d.resource_id
    OR a.action IS DISTINCT FROM 'inventory.'||d.source_command
    OR jsonb_typeof(a.before_json) IS DISTINCT FROM 'object' OR jsonb_typeof(a.after_json) IS DISTINCT FROM 'object'
    OR a.before_json->'customerId' IS DISTINCT FROM to_jsonb(d.customer_id)
    OR a.after_json->'customerId' IS DISTINCT FROM to_jsonb(d.customer_id)
    OR a.before_json->'revision' IS DISTINCT FROM to_jsonb(d.before_revision)
    OR a.after_json->'revision' IS DISTINCT FROM to_jsonb(d.after_revision) THEN RETURN false; END IF;
 SELECT * INTO o FROM public.operation WHERE systemhaus_id=d.systemhaus_id
   AND actor_id=d.actor_id AND request_id=d.source_request_id;
 IF NOT FOUND OR jsonb_typeof(o.result_json) IS DISTINCT FROM 'object'
    OR o.result_json->'operationId' IS DISTINCT FROM to_jsonb(d.source_operation_id)
    OR o.result_json->'requestId' IS DISTINCT FROM to_jsonb(d.source_request_id)
    OR o.result_json->'customerId' IS DISTINCT FROM to_jsonb(d.customer_id)
    OR o.result_json->'revision' IS DISTINCT FROM to_jsonb(d.after_revision)
    OR o.result_json#>'{result,resourceId}' IS DISTINCT FROM to_jsonb(d.resource_id)
    OR d.source_result_sha256 IS DISTINCT FROM encode(sha256(convert_to(o.result_json::text,'UTF8')),'hex')
 THEN RETURN false; END IF;
 IF NOT public.rc_comp_group_source_valid(evidence,d.systemhaus_id,d.customer_id,d.resource_id) THEN RETURN false; END IF;
 IF (SELECT count(*) FROM public.inventory_compensation_evidence_manifest WHERE evidence_id=evidence)<>12 THEN RETURN false; END IF;
 FOR m IN SELECT * FROM public.inventory_compensation_evidence_manifest WHERE evidence_id=evidence LOOP
   SELECT count(*),coalesce(sum(row_byte_length),0) INTO row_count,row_bytes
     FROM public.inventory_compensation_group_row WHERE evidence_id=evidence AND section=m.section;
   expected_context:=jsonb_build_object('evidenceId',d.evidence_id,'systemhausId',d.systemhaus_id,
     'customerId',d.customer_id,'actorId',d.actor_id,'sourceOperationId',d.source_operation_id,
     'sourceRequestId',d.source_request_id,'resourceId',d.resource_id,'sourceCommand',d.source_command,
     'rowSchemaProfile',d.row_schema_profile,'beforeRevision',d.before_revision,'afterRevision',d.after_revision,
     'sourceResultSha256',d.source_result_sha256,'section',m.section,'rowCount',row_count);
   IF m.systemhaus_id IS DISTINCT FROM d.systemhaus_id OR m.customer_id IS DISTINCT FROM d.customer_id
      OR m.actor_id IS DISTINCT FROM d.actor_id OR m.source_operation_id IS DISTINCT FROM d.source_operation_id
      OR m.source_request_id IS DISTINCT FROM d.source_request_id OR m.context_json IS DISTINCT FROM expected_context
      OR m.byte_length<>2+row_bytes+greatest(row_count-1,0)
      OR m.part_count<>(m.byte_length+65535)/65536 THEN RETURN false; END IF;
   SELECT count(*),coalesce(sum(octet_length(p.data)),0),min(p.part_index),max(p.part_index)
     INTO part_count,part_bytes,first_index,last_index FROM public.inventory_compensation_evidence_part p
     WHERE p.evidence_id=evidence AND p.section=m.section;
   IF part_count<>m.part_count OR part_bytes<>m.byte_length OR first_index<>0 OR last_index<>m.part_count-1
   THEN RETURN false; END IF;
 END LOOP;
 -- Transport/document SHA roots are verified by the existing C# implementation;
 -- this function deliberately does not define a competing global-root algorithm.
 RETURN true;
END;
$$;

-- Publication is final: append all source rows/parts, transport sections, and
-- then the document. A published document permits no more source INSERTs,
-- including after SET CONSTRAINTS IMMEDIATE has already consumed a queue event.
CREATE FUNCTION rc_comp_group_enqueue_validation() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
BEGIN
 IF TG_TABLE_NAME IN ('inventory_compensation_group_row','inventory_compensation_group_row_part')
    AND EXISTS(SELECT 1 FROM public.inventory_compensation_group_document WHERE evidence_id=NEW.evidence_id)
 THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_group_document_already_published';
 END IF;
 INSERT INTO public.inventory_compensation_group_validation(evidence_id,validation_xid)
   VALUES(NEW.evidence_id,pg_current_xact_id()) ON CONFLICT(evidence_id,validation_xid) DO NOTHING;
 RETURN NULL;
END;
$$;
CREATE FUNCTION rc_comp_group_validate_deferred() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
BEGIN
 IF NOT public.rc_comp_group_storage_valid(NEW.evidence_id) THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_group_storage_incomplete';
 END IF;
 RETURN NULL;
END;
$$;
CREATE TRIGGER comp_group_document_enqueue AFTER INSERT ON inventory_compensation_group_document
 FOR EACH ROW EXECUTE FUNCTION rc_comp_group_enqueue_validation();
CREATE TRIGGER comp_group_row_enqueue AFTER INSERT ON inventory_compensation_group_row
 FOR EACH ROW EXECUTE FUNCTION rc_comp_group_enqueue_validation();
CREATE TRIGGER comp_group_row_part_enqueue AFTER INSERT ON inventory_compensation_group_row_part
 FOR EACH ROW EXECUTE FUNCTION rc_comp_group_enqueue_validation();
CREATE CONSTRAINT TRIGGER comp_group_validation_complete AFTER INSERT ON inventory_compensation_group_validation
 DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION rc_comp_group_validate_deferred();

-- Queue xid8 values are transaction bookkeeping, not portable restore identities.
-- Owner-controlled restore/migration must handle/revalidate this internal queue;
-- integration with that path is explicitly outside this component experiment.
