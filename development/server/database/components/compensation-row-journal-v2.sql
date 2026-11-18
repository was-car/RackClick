-- Isolated hybrid-capture component, NOT migration49 or an installer change.
-- Requires inventory48 and compensation-group-rows-v2.sql row recognition.
-- GUC correlates approved server work; it is NOT a credential or authorization.
-- The server will pass a parameterized JSON value to set_config(...,true).
-- No active context preserves the existing v1 path without journal writes.
-- Primary research reused: PG17 trigger-definition, sql-set, generated-columns;
-- see docs/PLAN-I0204-INTEGRACION-ACTIVA.md, five architectural conditions.
CREATE TABLE inventory_compensation_journal_document (
 operation_id uuid PRIMARY KEY,
 systemhaus_id uuid NOT NULL, customer_id uuid NOT NULL, actor_id uuid NOT NULL, request_id uuid NOT NULL,
 command text NOT NULL, direction text NOT NULL CHECK(direction IN ('original','undo','redo')),
 capture_xid xid8 NOT NULL DEFAULT pg_current_xact_id(),
 context_json jsonb NOT NULL CHECK(jsonb_typeof(context_json)='object'),
 row_schema_profile text NOT NULL CHECK(row_schema_profile='inventory48'),
 resource_id uuid NOT NULL,
 before_revision bigint NOT NULL CHECK(before_revision>=1 AND before_revision<9223372036854775807),
 after_revision bigint NOT NULL CHECK(after_revision=before_revision+1),
 source_result_sha256 text NOT NULL CHECK(source_result_sha256 ~ '^[0-9a-f]{64}$'),
 original_operation_id uuid NOT NULL, causal_operation_id uuid NOT NULL,
 -- Original trigger capture and a later v1-audit supplement are different
 -- origins. Its xid is the supplement transaction, never an invented old xid.
 capture_kind text NOT NULL DEFAULT 'original' CONSTRAINT cjr_origin_ck CHECK(capture_kind IN('original','legacy_audit_supplement')),
 eligibility_operation_id uuid, eligibility_request_id uuid, eligibility_revision bigint, legacy_audit_sha256 text,
 CONSTRAINT cjr_legacy_shape_ck CHECK(
   (capture_kind='original' AND eligibility_operation_id IS NULL AND eligibility_request_id IS NULL
     AND eligibility_revision IS NULL AND legacy_audit_sha256 IS NULL)
   OR (capture_kind='legacy_audit_supplement' AND command='ports.update' AND direction='original'
     AND eligibility_operation_id IS NOT NULL AND eligibility_request_id IS NOT NULL AND eligibility_revision IS NOT NULL
     AND eligibility_operation_id<>'00000000-0000-0000-0000-000000000000'::uuid
     AND eligibility_request_id<>'00000000-0000-0000-0000-000000000000'::uuid
     AND eligibility_revision>=after_revision AND eligibility_revision<9223372036854775807
     AND legacy_audit_sha256 IS NOT NULL AND legacy_audit_sha256~'^[0-9a-f]{64}$')),
 CHECK(direction<>'original' OR (original_operation_id=operation_id AND causal_operation_id=operation_id)),
 FOREIGN KEY(systemhaus_id,customer_id) REFERENCES customer(systemhaus_id,id) DEFERRABLE INITIALLY DEFERRED,
 FOREIGN KEY(operation_id) REFERENCES audit_event(id) DEFERRABLE INITIALLY DEFERRED,
 FOREIGN KEY(systemhaus_id,actor_id,request_id) REFERENCES operation(systemhaus_id,actor_id,request_id) DEFERRABLE INITIALLY DEFERRED,
 FOREIGN KEY(original_operation_id) REFERENCES audit_event(id) DEFERRABLE INITIALLY DEFERRED,
 FOREIGN KEY(causal_operation_id) REFERENCES audit_event(id) DEFERRABLE INITIALLY DEFERRED,
 FOREIGN KEY(eligibility_operation_id) REFERENCES audit_event(id) DEFERRABLE INITIALLY DEFERRED,
 FOREIGN KEY(systemhaus_id,actor_id,eligibility_request_id) REFERENCES operation(systemhaus_id,actor_id,request_id) DEFERRABLE INITIALLY DEFERRED
);
CREATE TABLE inventory_compensation_journal_event (
 event_id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY CHECK(event_id>0),
 operation_id uuid NOT NULL,
 systemhaus_id uuid NOT NULL, customer_id uuid NOT NULL, actor_id uuid NOT NULL, request_id uuid NOT NULL,
 command text NOT NULL, direction text NOT NULL CHECK(direction IN ('original','undo','redo')),
 capture_xid xid8 NOT NULL DEFAULT pg_current_xact_id(),
 context_json jsonb NOT NULL CHECK(jsonb_typeof(context_json)='object'),
 table_name text NOT NULL CHECK(table_name IN ('inventory_site','inventory_building','inventory_room','inventory_rack',
   'inventory_device','inventory_port_group','inventory_port','inventory_connection','inventory_connection_endpoint')),
 row_id uuid NOT NULL, row_ordinal smallint NOT NULL,
 event_kind text NOT NULL CHECK(event_kind IN ('I','U','D')),
 old_json jsonb CHECK(old_json IS NULL OR jsonb_typeof(old_json)='object'),
 new_json jsonb CHECK(new_json IS NULL OR jsonb_typeof(new_json)='object'),
 CHECK((event_kind='I' AND old_json IS NULL AND new_json IS NOT NULL)
   OR (event_kind='U' AND old_json IS NOT NULL AND new_json IS NOT NULL)
   OR (event_kind='D' AND old_json IS NOT NULL AND new_json IS NULL)),
 FOREIGN KEY(operation_id) REFERENCES inventory_compensation_journal_document(operation_id) DEFERRABLE INITIALLY DEFERRED
);
CREATE INDEX compensation_journal_event_key ON inventory_compensation_journal_event(operation_id,table_name,row_id,row_ordinal,event_id);
CREATE TABLE inventory_compensation_journal_validation (
 operation_id uuid NOT NULL, validation_xid xid8 NOT NULL DEFAULT pg_current_xact_id(),
 PRIMARY KEY(operation_id,validation_xid), CHECK(validation_xid=pg_current_xact_id()),
 FOREIGN KEY(operation_id) REFERENCES inventory_compensation_journal_document(operation_id) DEFERRABLE INITIALLY DEFERRED
);

-- Current xid is checked at capture/INSERT time. Historical readers explicitly
-- supply the recorded xid, preserving durable metadata across owner restores.
CREATE FUNCTION rc_comp_journal_context_valid(data jsonb,transaction_id xid8 DEFAULT pg_current_xact_id())
RETURNS boolean LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE house uuid; customer uuid; actor uuid; request uuid; operation uuid; command text; direction text;
        nil constant uuid:='00000000-0000-0000-0000-000000000000';
BEGIN
 IF data IS NULL OR jsonb_typeof(data) IS DISTINCT FROM 'object' OR transaction_id IS NULL THEN RETURN false; END IF;
 house:=(data->>'systemhausId')::uuid; customer:=(data->>'customerId')::uuid;
 actor:=(data->>'actorId')::uuid; request:=(data->>'requestId')::uuid; operation:=(data->>'operationId')::uuid;
 command:=data->>'command'; direction:=data->>'direction';
 IF house IS NULL OR customer IS NULL OR actor IS NULL OR request IS NULL OR operation IS NULL
    OR house=nil OR customer=nil OR actor=nil OR request=nil OR operation=nil THEN RETURN false; END IF;
 RETURN (command IN ('building.create','building.delete','building.update','connections.create','connections.createBatch',
   'connections.disconnect','connections.reconnect','connections.update','device.create','device.createFromCatalog',
   'device.createFromPrivateTemplate','device.createFromSharedTemplate','device.createHardware','device.delete',
   'device.editPortGroups','device.move','device.reorder','device.update','devices.delete','operations.compensate',
   'ports.update','rack.assignRoom','rack.create','rack.createHardware','rack.delete','rack.duplicate','rack.update',
   'room.create','room.delete','room.update','site.create','site.delete','site.update')
   AND direction IN ('original','undo','redo') AND data=jsonb_build_object(
     'systemhausId',house,'customerId',customer,'actorId',actor,'requestId',request,'operationId',operation,
     'command',command,'direction',direction,'transactionId',transaction_id::text)) IS TRUE;
EXCEPTION WHEN data_exception THEN RETURN false;
END;
$$;
CREATE FUNCTION rc_comp_journal_row_valid(table_name text,data jsonb,house uuid,customer uuid)
RETURNS boolean LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE allowed_columns text[]; ident jsonb; site public.inventory_site%ROWTYPE;
        building public.inventory_building%ROWTYPE; room public.inventory_room%ROWTYPE; rack public.inventory_rack%ROWTYPE;
        nil constant uuid:='00000000-0000-0000-0000-000000000000';
BEGIN
 IF data IS NULL OR jsonb_typeof(data) IS DISTINCT FROM 'object' OR house IS NULL OR customer IS NULL
    OR house=nil OR customer=nil OR data->'systemhaus_id' IS DISTINCT FROM to_jsonb(house)
    OR data->'customer_id' IS DISTINCT FROM to_jsonb(customer) THEN RETURN false; END IF;
 allowed_columns:=CASE table_name
   WHEN 'inventory_site' THEN ARRAY['id','systemhaus_id','customer_id','name','properties']
   WHEN 'inventory_building' THEN ARRAY['id','systemhaus_id','customer_id','site_id','name','properties']
   WHEN 'inventory_room' THEN ARRAY['id','systemhaus_id','customer_id','building_id','name','properties']
   WHEN 'inventory_rack' THEN ARRAY['id','systemhaus_id','customer_id','room_id','name','location','size_u','properties','hardware_profile_key','hardware_profile_revision']
   WHEN 'inventory_device' THEN ARRAY['id','systemhaus_id','customer_id','kind','rack_id','room_id','name','size_u','sort_order','poe_budget','properties','hardware_profile_key','mount_parent_id','mount_slot_key','hardware_profile_revision']
   WHEN 'inventory_port_group' THEN ARRAY['id','systemhaus_id','customer_id','device_id','type','name','prefix','sort_order']
   WHEN 'inventory_port' THEN ARRAY['id','systemhaus_id','customer_id','device_id','group_id','type','connector_family','gn','sort_order','label','status','poe','watts','color','face','power_role','properties']
   WHEN 'inventory_connection' THEN ARRAY['id','systemhaus_id','customer_id','note','color','patch','properties','created_at']
   WHEN 'inventory_connection_endpoint' THEN ARRAY['systemhaus_id','customer_id','connection_id','ordinal','port_id']
   ELSE NULL END;
 IF allowed_columns IS NULL OR EXISTS(SELECT 1 FROM jsonb_object_keys(data) f(name) WHERE NOT name=ANY(allowed_columns))
    OR EXISTS(SELECT 1 FROM unnest(allowed_columns) f(name) WHERE NOT data ? name) THEN RETURN false; END IF;
 FOR ident IN SELECT value FROM jsonb_each(data)
   WHERE key IN ('id','systemhaus_id','customer_id','site_id','building_id','room_id','rack_id','device_id',
     'group_id','connection_id','port_id','mount_parent_id') AND value<>'null'::jsonb LOOP
   IF jsonb_typeof(ident) IS DISTINCT FROM 'string' OR ident=to_jsonb(nil)
      OR to_jsonb((ident#>>'{}')::uuid) IS DISTINCT FROM ident THEN RETURN false; END IF;
 END LOOP;
 CASE table_name
 WHEN 'inventory_site' THEN
   site:=jsonb_populate_record(NULL::public.inventory_site,data);
   RETURN (to_jsonb(site)=data AND site.id IS NOT NULL AND char_length(btrim(site.name)) BETWEEN 1 AND 100
     AND jsonb_typeof(site.properties)='object') IS TRUE;
 WHEN 'inventory_building' THEN
   building:=jsonb_populate_record(NULL::public.inventory_building,data);
   RETURN (to_jsonb(building)=data AND building.id IS NOT NULL AND building.site_id IS NOT NULL
     AND char_length(btrim(building.name)) BETWEEN 1 AND 100 AND jsonb_typeof(building.properties)='object') IS TRUE;
 WHEN 'inventory_room' THEN
   room:=jsonb_populate_record(NULL::public.inventory_room,data);
   RETURN (to_jsonb(room)=data AND room.id IS NOT NULL AND room.building_id IS NOT NULL
     AND char_length(btrim(room.name)) BETWEEN 1 AND 100 AND jsonb_typeof(room.properties)='object') IS TRUE;
 WHEN 'inventory_rack' THEN
   rack:=jsonb_populate_record(NULL::public.inventory_rack,data);
   RETURN (to_jsonb(rack)=data AND rack.id IS NOT NULL AND char_length(btrim(rack.name)) BETWEEN 1 AND 100
     AND rack.location IS NOT NULL AND rack.size_u BETWEEN 1 AND 1000 AND jsonb_typeof(rack.properties)='object'
     AND ((rack.hardware_profile_key IS NULL AND rack.hardware_profile_revision IS NULL)
       OR (rack.hardware_profile_key IS NOT NULL AND rack.hardware_profile_key<>''
         AND rack.hardware_profile_revision IS NOT NULL AND rack.hardware_profile_revision<>''
         AND jsonb_typeof(rack.properties->'hardwareProfileVersion')='string'
         AND rack.properties->>'hardwareProfileVersion'=rack.hardware_profile_revision))) IS TRUE;
 WHEN 'inventory_device' THEN
   RETURN public.rc_comp_group_row_valid('deviceAnchor',data,house,customer,(data->>'id')::uuid);
 WHEN 'inventory_port_group' THEN
   RETURN public.rc_comp_group_row_valid('beforeGroups',data,house,customer,(data->>'device_id')::uuid);
 WHEN 'inventory_port' THEN
   RETURN public.rc_comp_group_row_valid('beforePorts',data,house,customer,(data->>'device_id')::uuid);
 WHEN 'inventory_connection' THEN
   RETURN public.rc_comp_group_row_valid('beforeConnections',data,house,customer,house);
 WHEN 'inventory_connection_endpoint' THEN
   RETURN public.rc_comp_group_row_valid('beforeConnectionEndpoints',data,house,customer,house);
 ELSE RETURN false;
 END CASE;
EXCEPTION WHEN data_exception THEN RETURN false;
END;
$$;
CREATE FUNCTION rc_comp_journal_storage_valid(operation uuid)
RETURNS boolean LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE d public.inventory_compensation_journal_document%ROWTYPE;
        a public.audit_event%ROWTYPE; o public.operation%ROWTYPE; ref_operation uuid;
        r public.inventory_compensation_journal_event%ROWTYPE; row_value jsonb;
        expected_context jsonb; previous_table text; previous_id uuid; previous_ordinal smallint; previous_new jsonb;
        nil constant uuid:='00000000-0000-0000-0000-000000000000';
BEGIN
 SELECT * INTO d FROM public.inventory_compensation_journal_document WHERE operation_id=operation;
 IF NOT FOUND THEN RETURN false; END IF;
 expected_context:=jsonb_build_object('systemhausId',d.systemhaus_id,'customerId',d.customer_id,'actorId',d.actor_id,
   'requestId',d.request_id,'operationId',d.operation_id,'command',d.command,'direction',d.direction,'transactionId',d.capture_xid::text);
 IF d.context_json IS DISTINCT FROM expected_context
    OR NOT public.rc_comp_journal_context_valid(d.context_json,d.capture_xid)
    OR d.resource_id=nil OR d.original_operation_id=nil OR d.causal_operation_id=nil
    OR d.row_schema_profile<>'inventory48'
    OR (d.direction='original' AND (d.original_operation_id<>operation OR d.causal_operation_id<>operation))
    OR NOT EXISTS(SELECT 1 FROM public.customer WHERE systemhaus_id=d.systemhaus_id AND id=d.customer_id)
 THEN RETURN false; END IF;
 SELECT * INTO a FROM public.audit_event WHERE id=operation;
 IF NOT FOUND OR a.systemhaus_id IS DISTINCT FROM d.systemhaus_id OR a.actor_id IS DISTINCT FROM d.actor_id
    OR a.request_id IS DISTINCT FROM d.request_id OR a.resource_id IS DISTINCT FROM d.resource_id
    OR a.action IS DISTINCT FROM 'inventory.'||d.command
    OR jsonb_typeof(a.before_json) IS DISTINCT FROM 'object' OR jsonb_typeof(a.after_json) IS DISTINCT FROM 'object'
    OR a.before_json->'customerId' IS DISTINCT FROM to_jsonb(d.customer_id)
    OR a.after_json->'customerId' IS DISTINCT FROM to_jsonb(d.customer_id)
    OR a.before_json->'revision' IS DISTINCT FROM to_jsonb(d.before_revision)
    OR a.after_json->'revision' IS DISTINCT FROM to_jsonb(d.after_revision) THEN RETURN false; END IF;
 SELECT * INTO o FROM public.operation WHERE systemhaus_id=d.systemhaus_id AND actor_id=d.actor_id AND request_id=d.request_id;
 IF NOT FOUND OR jsonb_typeof(o.result_json) IS DISTINCT FROM 'object'
    OR o.result_json->'customerId' IS DISTINCT FROM to_jsonb(d.customer_id)
    OR o.result_json->'requestId' IS DISTINCT FROM to_jsonb(d.request_id)
    OR o.result_json->'operationId' IS DISTINCT FROM to_jsonb(operation)
    OR o.result_json->'revision' IS DISTINCT FROM to_jsonb(d.after_revision)
    OR o.result_json#>'{result,resourceId}' IS DISTINCT FROM to_jsonb(d.resource_id)
    OR d.source_result_sha256 IS DISTINCT FROM encode(sha256(convert_to(o.result_json::text,'UTF8')),'hex')
 THEN RETURN false; END IF;
 IF d.capture_kind='legacy_audit_supplement' THEN
   -- Lazy branch allows original-only journal fixtures without the v1 adapter.
   -- Binding validation is historical: no live revision/current-xid requirement
   -- and no call back into storage_valid (therefore no recursive validation).
   IF NOT public.rc_comp_journal_legacy_ports_binding_valid(operation) THEN RETURN false; END IF;
 ELSIF d.capture_kind IS DISTINCT FROM 'original' OR d.eligibility_operation_id IS NOT NULL
    OR d.eligibility_request_id IS NOT NULL OR d.eligibility_revision IS NOT NULL OR d.legacy_audit_sha256 IS NOT NULL THEN RETURN false;
 END IF;
 -- These are own-scope receipt references, not a proof of a typed O/U/R chain.
 -- Causal eligibility and capabilities remain the responsibility of G2/G4.
 FOR ref_operation IN SELECT d.original_operation_id UNION SELECT d.causal_operation_id LOOP
   IF ref_operation=operation THEN CONTINUE; END IF;
   SELECT * INTO a FROM public.audit_event WHERE id=ref_operation;
   IF NOT FOUND OR a.systemhaus_id IS DISTINCT FROM d.systemhaus_id OR a.actor_id IS DISTINCT FROM d.actor_id
      OR a.action NOT LIKE 'inventory.%'
      OR a.before_json->'customerId' IS DISTINCT FROM to_jsonb(d.customer_id)
      OR a.after_json->'customerId' IS DISTINCT FROM to_jsonb(d.customer_id) THEN RETURN false; END IF;
   SELECT * INTO o FROM public.operation WHERE systemhaus_id=d.systemhaus_id AND actor_id=d.actor_id AND request_id=a.request_id;
   IF NOT FOUND OR o.result_json->'operationId' IS DISTINCT FROM to_jsonb(ref_operation)
      OR o.result_json->'requestId' IS DISTINCT FROM to_jsonb(a.request_id)
      OR o.result_json->'customerId' IS DISTINCT FROM to_jsonb(d.customer_id)
      OR o.result_json->'revision' IS DISTINCT FROM a.after_json->'revision'
      OR o.result_json#>'{result,resourceId}' IS DISTINCT FROM to_jsonb(a.resource_id) THEN RETURN false; END IF;
 END LOOP;
 FOR r IN SELECT event_row.* FROM public.inventory_compensation_journal_event event_row
   WHERE event_row.operation_id=operation ORDER BY event_row.table_name,event_row.row_id,event_row.row_ordinal,event_row.event_id LOOP
   IF r.systemhaus_id IS DISTINCT FROM d.systemhaus_id OR r.customer_id IS DISTINCT FROM d.customer_id
      OR r.actor_id IS DISTINCT FROM d.actor_id OR r.request_id IS DISTINCT FROM d.request_id
      OR r.command IS DISTINCT FROM d.command OR r.direction IS DISTINCT FROM d.direction
      OR r.capture_xid IS DISTINCT FROM d.capture_xid OR r.context_json IS DISTINCT FROM expected_context
      OR ((r.event_kind='I' AND r.old_json IS NULL AND r.new_json IS NOT NULL)
        OR (r.event_kind='U' AND r.old_json IS NOT NULL AND r.new_json IS NOT NULL)
        OR (r.event_kind='D' AND r.old_json IS NOT NULL AND r.new_json IS NULL)) IS NOT TRUE THEN RETURN false; END IF;
   FOR row_value IN SELECT r.old_json WHERE r.old_json IS NOT NULL
     UNION ALL SELECT r.new_json WHERE r.new_json IS NOT NULL LOOP
     IF NOT public.rc_comp_journal_row_valid(r.table_name,row_value,d.systemhaus_id,d.customer_id) THEN RETURN false; END IF;
     IF r.table_name='inventory_connection_endpoint' THEN
       IF r.row_id IS DISTINCT FROM (row_value->>'connection_id')::uuid
          OR r.row_ordinal IS DISTINCT FROM (row_value->>'ordinal')::smallint THEN RETURN false; END IF;
     ELSE
       IF r.row_id IS DISTINCT FROM (row_value->>'id')::uuid OR r.row_ordinal<>-1 THEN RETURN false; END IF;
     END IF;
   END LOOP;
   IF previous_table=r.table_name AND previous_id=r.row_id AND previous_ordinal=r.row_ordinal
      AND previous_new IS DISTINCT FROM r.old_json THEN RETURN false; END IF;
   previous_table:=r.table_name; previous_id:=r.row_id; previous_ordinal:=r.row_ordinal; previous_new:=r.new_json;
 END LOOP;
 RETURN true;
EXCEPTION WHEN data_exception THEN RETURN false;
END;
$$;
CREATE FUNCTION rc_comp_journal_reduced(operation uuid)
RETURNS TABLE(table_name text,row_id uuid,row_ordinal smallint,first_old jsonb,last_new jsonb,
  first_exists boolean,last_exists boolean,event_count bigint,is_noop boolean,first_event_id bigint,last_event_id bigint)
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE r public.inventory_compensation_journal_event%ROWTYPE; seen boolean:=false;
BEGIN
 IF NOT public.rc_comp_journal_storage_valid(operation) THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_journal_invalid';
 END IF;
 -- Ordered by the typed-key index. Keep only the current key's first/last
 -- rows; no array/JSON aggregation of row values and no command interpretation.
 FOR r IN SELECT event_row.* FROM public.inventory_compensation_journal_event event_row
   WHERE event_row.operation_id=operation ORDER BY event_row.table_name,event_row.row_id,event_row.row_ordinal,event_row.event_id LOOP
   IF seen AND (table_name IS DISTINCT FROM r.table_name OR row_id IS DISTINCT FROM r.row_id OR row_ordinal IS DISTINCT FROM r.row_ordinal) THEN
     is_noop:=first_old IS NOT DISTINCT FROM last_new; RETURN NEXT; seen:=false;
   END IF;
   IF NOT seen THEN
     table_name:=r.table_name; row_id:=r.row_id; row_ordinal:=r.row_ordinal;
     first_old:=r.old_json; first_exists:=r.old_json IS NOT NULL; first_event_id:=r.event_id;
     event_count:=0; seen:=true;
   END IF;
   last_new:=r.new_json; last_exists:=r.new_json IS NOT NULL; last_event_id:=r.event_id; event_count:=event_count+1;
 END LOOP;
 IF seen THEN is_noop:=first_old IS NOT DISTINCT FROM last_new; RETURN NEXT; END IF;
 RETURN;
END;
$$;
CREATE FUNCTION rc_comp_journal_capture() RETURNS trigger LANGUAGE plpgsql
SET search_path=pg_catalog,public AS $$
DECLARE raw_context text; context_value jsonb; entries bigint; distinct_entries bigint;
        old_value jsonb; new_value jsonb; key_value jsonb; key_id uuid; key_ordinal smallint;
        house uuid; customer uuid;
BEGIN
 IF TG_RELID NOT IN ('public.inventory_site'::regclass,'public.inventory_building'::regclass,
   'public.inventory_room'::regclass,'public.inventory_rack'::regclass,'public.inventory_device'::regclass,
   'public.inventory_port_group'::regclass,'public.inventory_port'::regclass,
   'public.inventory_connection'::regclass,'public.inventory_connection_endpoint'::regclass)
 THEN RAISE EXCEPTION USING ERRCODE='55000',MESSAGE='compensation_journal_trigger_target_invalid'; END IF;
 raw_context:=current_setting('rackclick.compensation_journal_context',true);
 IF raw_context IS NULL OR raw_context='' THEN RETURN NULL; END IF;
 -- JSONB normally collapses duplicate names. Reject duplicate raw GUC keys
 -- before conversion; the approved server writer itself emits unique names.
 SELECT count(*),count(DISTINCT key) INTO entries,distinct_entries FROM json_each(raw_context::json);
 context_value:=raw_context::jsonb;
 IF entries<>8 OR distinct_entries<>8 OR NOT public.rc_comp_journal_context_valid(context_value)
 THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_journal_context_invalid'; END IF;
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_journal_document WHERE operation_id=(context_value->>'operationId')::uuid)
 THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_journal_already_published'; END IF;
 house:=(context_value->>'systemhausId')::uuid; customer:=(context_value->>'customerId')::uuid;
 IF TG_OP IN ('UPDATE','DELETE') THEN old_value:=to_jsonb(OLD); END IF;
 IF TG_OP IN ('INSERT','UPDATE') THEN new_value:=to_jsonb(NEW); END IF;
 IF TG_RELID='public.inventory_connection'::regclass THEN
   IF old_value IS NOT NULL THEN
     old_value:=jsonb_set(old_value,'{created_at}',to_jsonb(to_char(OLD.created_at AT TIME ZONE 'UTC','YYYY-MM-DD"T"HH24:MI:SS.US"+00:00"')));
   END IF;
   IF new_value IS NOT NULL THEN
     new_value:=jsonb_set(new_value,'{created_at}',to_jsonb(to_char(NEW.created_at AT TIME ZONE 'UTC','YYYY-MM-DD"T"HH24:MI:SS.US"+00:00"')));
   END IF;
 END IF;
 IF (old_value IS NOT NULL AND NOT public.rc_comp_journal_row_valid(TG_TABLE_NAME,old_value,house,customer))
    OR (new_value IS NOT NULL AND NOT public.rc_comp_journal_row_valid(TG_TABLE_NAME,new_value,house,customer))
 THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_journal_row_scope_invalid'; END IF;
 key_value:=coalesce(new_value,old_value);
 IF TG_RELID='public.inventory_connection_endpoint'::regclass THEN
   key_id:=(key_value->>'connection_id')::uuid; key_ordinal:=(key_value->>'ordinal')::smallint;
   IF TG_OP='UPDATE' AND (old_value->'connection_id' IS DISTINCT FROM new_value->'connection_id'
      OR old_value->'ordinal' IS DISTINCT FROM new_value->'ordinal') THEN
     RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_journal_key_changed';
   END IF;
 ELSE
   key_id:=(key_value->>'id')::uuid; key_ordinal:=-1;
   IF TG_OP='UPDATE' AND old_value->'id' IS DISTINCT FROM new_value->'id' THEN
     RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_journal_key_changed';
   END IF;
 END IF;
 INSERT INTO public.inventory_compensation_journal_event
   (operation_id,systemhaus_id,customer_id,actor_id,request_id,command,direction,context_json,
    table_name,row_id,row_ordinal,event_kind,old_json,new_json)
 VALUES((context_value->>'operationId')::uuid,house,customer,(context_value->>'actorId')::uuid,
   (context_value->>'requestId')::uuid,context_value->>'command',context_value->>'direction',context_value,
   TG_TABLE_NAME,key_id,key_ordinal,CASE TG_OP WHEN 'INSERT' THEN 'I' WHEN 'UPDATE' THEN 'U' WHEN 'DELETE' THEN 'D' END,
   old_value,new_value);
 RETURN NULL;
EXCEPTION WHEN data_exception THEN
 RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_journal_context_or_row_invalid';
END;
$$;

CREATE FUNCTION rc_comp_journal_guard_insert() RETURNS trigger LANGUAGE plpgsql
SET search_path=pg_catalog,public AS $$
DECLARE expected_context jsonb;
BEGIN
 IF TG_RELID NOT IN ('public.inventory_compensation_journal_document'::regclass,'public.inventory_compensation_journal_event'::regclass)
 THEN RAISE EXCEPTION USING ERRCODE='55000',MESSAGE='compensation_journal_guard_target_invalid'; END IF;
 IF NEW.capture_xid IS DISTINCT FROM pg_current_xact_id() THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_journal_transaction_invalid';
 END IF;
 expected_context:=jsonb_build_object('systemhausId',NEW.systemhaus_id,'customerId',NEW.customer_id,'actorId',NEW.actor_id,
   'requestId',NEW.request_id,'operationId',NEW.operation_id,'command',NEW.command,'direction',NEW.direction,'transactionId',NEW.capture_xid::text);
 IF NEW.context_json IS DISTINCT FROM expected_context OR NOT public.rc_comp_journal_context_valid(NEW.context_json,NEW.capture_xid) THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_journal_context_invalid';
 END IF;
 IF TG_RELID='public.inventory_compensation_journal_event'::regclass AND EXISTS(
   SELECT 1 FROM public.inventory_compensation_journal_document WHERE operation_id=NEW.operation_id) THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_journal_already_published';
 END IF;
 RETURN NEW;
END;
$$;
CREATE FUNCTION rc_comp_journal_enqueue() RETURNS trigger LANGUAGE plpgsql
SET search_path=pg_catalog,public AS $$
BEGIN
 INSERT INTO public.inventory_compensation_journal_validation(operation_id,validation_xid)
   VALUES(NEW.operation_id,pg_current_xact_id()) ON CONFLICT(operation_id,validation_xid) DO NOTHING;
 RETURN NULL;
END;
$$;
CREATE FUNCTION rc_comp_journal_validate_deferred() RETURNS trigger LANGUAGE plpgsql
SET search_path=pg_catalog,public AS $$
BEGIN
 IF NOT public.rc_comp_journal_storage_valid(NEW.operation_id) THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_journal_invalid';
 END IF;
 RETURN NULL;
END;
$$;
CREATE TRIGGER compensation_journal_document_guard BEFORE INSERT ON inventory_compensation_journal_document
 FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_guard_insert();
CREATE TRIGGER compensation_journal_event_guard BEFORE INSERT ON inventory_compensation_journal_event
 FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_guard_insert();
CREATE TRIGGER compensation_journal_document_enqueue AFTER INSERT ON inventory_compensation_journal_document
 FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_enqueue();
CREATE TRIGGER compensation_journal_event_enqueue AFTER INSERT ON inventory_compensation_journal_event
 FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_enqueue();
CREATE CONSTRAINT TRIGGER compensation_journal_complete AFTER INSERT ON inventory_compensation_journal_validation
 DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_validate_deferred();

-- Runtime needs SELECT/INSERT on the three journal tables and USAGE on the
-- event identity sequence. It gets no evidence UPDATE/DELETE, DDL, or definer
-- privilege. Source inventory privileges remain the existing server contract.
-- Identity gaps after rollback are valid; IDs order events, not commits.
-- Owner restore/retention and the validation queue require G5 integration;
-- no runtime bypass or historical xid rewrite is provided here.
CREATE TRIGGER compensation_journal_site AFTER INSERT OR UPDATE OR DELETE ON inventory_site FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_capture();
CREATE TRIGGER compensation_journal_building AFTER INSERT OR UPDATE OR DELETE ON inventory_building FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_capture();
CREATE TRIGGER compensation_journal_room AFTER INSERT OR UPDATE OR DELETE ON inventory_room FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_capture();
CREATE TRIGGER compensation_journal_rack AFTER INSERT OR UPDATE OR DELETE ON inventory_rack FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_capture();
CREATE TRIGGER compensation_journal_device AFTER INSERT OR UPDATE OR DELETE ON inventory_device FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_capture();
CREATE TRIGGER compensation_journal_port_group AFTER INSERT OR UPDATE OR DELETE ON inventory_port_group FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_capture();
CREATE TRIGGER compensation_journal_port AFTER INSERT OR UPDATE OR DELETE ON inventory_port FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_capture();
CREATE TRIGGER compensation_journal_connection AFTER INSERT OR UPDATE OR DELETE ON inventory_connection FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_capture();
CREATE TRIGGER compensation_journal_endpoint AFTER INSERT OR UPDATE OR DELETE ON inventory_connection_endpoint FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_capture();
