-- I07, additive schema51. Reserved typed JSON reuses the native journal-v2
-- device row; no new columns/tables/profile and no rewrite of SQL001-050.
-- Research 2026-12-01: SQL002 deferred endpoint/FK pattern, SQL017 sealed
-- catalog/owner lock, SQL040/042 connector families, SQL049/050 effect wrapper.
-- https://www.postgresql.org/docs/17/sql-createtrigger.html
-- https://www.postgresql.org/docs/17/explicit-locking.html
-- https://www.postgresql.org/docs/17/ddl-constraints.html

-- Refuse EVERY legacy collision, including null or an apparently valid map.
-- The caller owns the migration transaction/receipt. Never reinterpret data.
LOCK TABLE public.inventory_device IN SHARE ROW EXCLUSIVE MODE;
DO $$ BEGIN
 IF EXISTS(SELECT 1 FROM public.inventory_device WHERE properties ? 'rackclickInternalTopologyV1') THEN
   RAISE EXCEPTION 'Reserved internal topology key already exists'
     USING ERRCODE='23514',CONSTRAINT='inventory_internal_topology_legacy_collision';
 END IF;
END $$;

-- Count compact UTF8 JSON by tokens, without deleting spaces inside literals.
-- jsonb normalizes number spelling (not numeric value); the budget measures
-- that stored representation, not the original request's exponent/escaping.
-- Saturate above64KiB and reject depth>64; no unbounded recursion on bad SQL
-- input. A valid topology has only its fixed, shallow closed structure.
CREATE FUNCTION public.rc_internal_json_compact_size(data jsonb,depth integer DEFAULT 0)
RETURNS bigint LANGUAGE plpgsql IMMUTABLE STRICT PARALLEL SAFE SECURITY INVOKER
SET search_path=pg_catalog,public AS $$
DECLARE item record; total bigint:=2; entries integer:=0;
BEGIN
 IF depth<0 OR depth>64 THEN RETURN 65537; END IF;
 CASE jsonb_typeof(data)
 WHEN 'object' THEN
   FOR item IN SELECT e.key,e.value FROM jsonb_each(data) e LOOP
     IF entries>0 THEN total:=total+1; END IF;
     total:=total+octet_length(convert_to(to_jsonb(item.key)::text,'UTF8'))+1
       +public.rc_internal_json_compact_size(item.value,depth+1);
     IF total>65536 THEN RETURN 65537; END IF;
     entries:=entries+1;
   END LOOP;
 WHEN 'array' THEN
   FOR item IN SELECT e.value FROM jsonb_array_elements(data) e LOOP
     IF entries>0 THEN total:=total+1; END IF;
     total:=total+public.rc_internal_json_compact_size(item.value,depth+1);
     IF total>65536 THEN RETURN 65537; END IF;
     entries:=entries+1;
   END LOOP;
 ELSE RETURN least(65537,octet_length(convert_to(data::text,'UTF8')));
 END CASE;
 RETURN total;
END;
$$;

CREATE FUNCTION public.rc_internal_topology_valid(house uuid,customer uuid,device uuid,topology jsonb)
RETURNS boolean LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog,public AS $$
DECLARE owner_row public.inventory_device%ROWTYPE; node jsonb; member jsonb; members jsonb;
        first_port public.inventory_port%ROWTYPE; second_port public.inventory_port%ROWTYPE;
        port_row public.inventory_port%ROWTYPE; node_id uuid; member_id uuid;
        node_ids uuid[]:='{}'; port_ids uuid[]:='{}'; member_index integer; node_kind text;
        nil constant uuid:='00000000-0000-0000-0000-000000000000';
        catalog_checked boolean:=false;
BEGIN
 IF house IS NULL OR customer IS NULL OR device IS NULL OR house=nil OR customer=nil OR device=nil
    OR topology IS NULL OR jsonb_typeof(topology) IS DISTINCT FROM 'object'
    OR topology->'version' IS DISTINCT FROM '1'::jsonb
    OR jsonb_typeof(topology->'nodes') IS DISTINCT FROM 'array'
    OR topology-ARRAY['version','nodes'] IS DISTINCT FROM '{}'::jsonb
    OR public.rc_internal_json_compact_size(topology)>65536 THEN RETURN false; END IF;
 IF jsonb_array_length(topology->'nodes')>256 THEN RETURN false; END IF;
 SELECT * INTO owner_row FROM public.inventory_device
   WHERE systemhaus_id=house AND customer_id=customer AND id=device;
 IF NOT FOUND THEN RETURN false; END IF;
 FOR node IN SELECT value FROM jsonb_array_elements(topology->'nodes') LOOP
   IF jsonb_typeof(node) IS DISTINCT FROM 'object'
      OR jsonb_typeof(node->'id') IS DISTINCT FROM 'string'
      OR jsonb_typeof(node->'name') IS DISTINCT FROM 'string'
      OR char_length(btrim(node->>'name')) NOT BETWEEN 1 AND 120
      OR char_length(node->>'name')>120
      OR jsonb_typeof(node->'kind') IS DISTINCT FROM 'string'
      OR jsonb_typeof(node->'source') IS DISTINCT FROM 'string' THEN RETURN false; END IF;
   node_id:=(node->>'id')::uuid;
   IF node_id=nil OR to_jsonb(node_id) IS DISTINCT FROM node->'id' OR node_id=ANY(node_ids) THEN RETURN false; END IF;
   node_ids:=array_append(node_ids,node_id); node_kind:=node->>'kind';
   IF node_kind='data' THEN
     IF node-ARRAY['id','kind','name','source','ports'] IS DISTINCT FROM '{}'::jsonb
        OR node->>'source' NOT IN ('manual','catalog')
        OR jsonb_typeof(node->'ports') IS DISTINCT FROM 'array' THEN RETURN false; END IF;
     IF jsonb_array_length(node->'ports')<>2 THEN RETURN false; END IF;
     IF node->>'source'='manual' AND owner_row.hardware_profile_key IS NOT NULL THEN RETURN false; END IF;
     members:=node->'ports';
   ELSIF node_kind='ac' THEN
     IF node-ARRAY['id','kind','name','source','inputs','outputs','selection'] IS DISTINCT FROM '{}'::jsonb
        OR node->'source' IS DISTINCT FROM '"manual"'::jsonb
        OR node->'selection' IS DISTINCT FROM '"unknown"'::jsonb
        OR jsonb_typeof(node->'inputs') IS DISTINCT FROM 'array'
        OR jsonb_typeof(node->'outputs') IS DISTINCT FROM 'array' THEN RETURN false; END IF;
     IF jsonb_array_length(node->'inputs') NOT BETWEEN 1 AND 8
        OR jsonb_array_length(node->'outputs') NOT BETWEEN 1 AND 256 THEN RETURN false; END IF;
     members:=(node->'inputs')||(node->'outputs');
   ELSE RETURN false;
   END IF;
   IF cardinality(port_ids)+jsonb_array_length(members)>512 THEN RETURN false; END IF;
   member_index:=0;
   FOR member IN SELECT value FROM jsonb_array_elements(members) LOOP
     IF jsonb_typeof(member) IS DISTINCT FROM 'string' THEN RETURN false; END IF;
     member_id:=(member#>>'{}')::uuid;
     IF member_id=nil OR to_jsonb(member_id) IS DISTINCT FROM member OR member_id=ANY(port_ids) THEN RETURN false; END IF;
     port_ids:=array_append(port_ids,member_id); member_index:=member_index+1;
     SELECT p.* INTO port_row FROM public.inventory_port p JOIN public.inventory_port_group g
       ON g.systemhaus_id=p.systemhaus_id AND g.customer_id=p.customer_id AND g.device_id=p.device_id AND g.id=p.group_id
         AND g.type=p.connector_family
       WHERE p.systemhaus_id=house AND p.customer_id=customer AND p.device_id=device AND p.id=member_id;
     IF NOT FOUND THEN RETURN false; END IF;
     IF node_kind='ac' THEN
       IF port_row.type IS DISTINCT FROM 'power'
          OR port_row.power_role IS DISTINCT FROM (CASE WHEN member_index<=jsonb_array_length(node->'inputs') THEN 'inlet' ELSE 'outlet' END)
       THEN RETURN false; END IF;
     ELSIF member_index=1 THEN first_port:=port_row;
     ELSE second_port:=port_row;
     END IF;
   END LOOP;
   IF node_kind='data' THEN
     IF NOT ((first_port.connector_family='rj45' AND second_port.connector_family IN ('rj45','idc'))
         OR (first_port.connector_family='idc' AND second_port.connector_family='rj45')) THEN RETURN false; END IF;
     IF node->>'source'='catalog' THEN
       IF owner_row.hardware_profile_key IS NULL OR owner_row.hardware_profile_revision IS NULL THEN RETURN false; END IF;
       IF NOT catalog_checked THEN
         IF NOT EXISTS(SELECT 1 FROM public.hardware_definition h WHERE h.profile_key=owner_row.hardware_profile_key
             AND h.revision=owner_row.hardware_profile_revision AND h.sealed) THEN RETURN false; END IF;
         -- Physical group identity is the closed catalog order plus exact keys
         -- on every actual member; labels, gn alone and declaredPassthrough
         -- metadata cannot manufacture catalog authority.
         IF (SELECT count(*) FROM public.inventory_port_group g WHERE g.systemhaus_id=house AND g.customer_id=customer AND g.device_id=device)
             <>(SELECT count(*) FROM public.hardware_group_template t WHERE t.profile_key=owner_row.hardware_profile_key AND t.revision=owner_row.hardware_profile_revision)
           OR (SELECT count(DISTINCT g.sort_order) FROM public.inventory_port_group g WHERE g.systemhaus_id=house AND g.customer_id=customer AND g.device_id=device)
             <>(SELECT count(*) FROM public.hardware_group_template t WHERE t.profile_key=owner_row.hardware_profile_key AND t.revision=owner_row.hardware_profile_revision)
           OR EXISTS(SELECT 1 FROM public.inventory_port_group g LEFT JOIN public.hardware_group_template t
             ON t.profile_key=owner_row.hardware_profile_key AND t.revision=owner_row.hardware_profile_revision AND t.sort_order=g.sort_order
             WHERE g.systemhaus_id=house AND g.customer_id=customer AND g.device_id=device AND
               (t.group_key IS NULL OR g.type IS DISTINCT FROM t.type
                OR (SELECT count(*) FROM public.inventory_port p WHERE p.systemhaus_id=house AND p.customer_id=customer AND p.device_id=device AND p.group_id=g.id) IS DISTINCT FROM t.port_count::bigint
                OR (SELECT count(DISTINCT p.gn) FROM public.inventory_port p WHERE p.systemhaus_id=house AND p.customer_id=customer AND p.device_id=device AND p.group_id=g.id) IS DISTINCT FROM t.port_count::bigint))
           OR EXISTS(SELECT 1 FROM public.inventory_port p JOIN public.inventory_port_group g
             ON g.systemhaus_id=p.systemhaus_id AND g.customer_id=p.customer_id AND g.device_id=p.device_id AND g.id=p.group_id
             LEFT JOIN public.hardware_group_template t ON t.profile_key=owner_row.hardware_profile_key
               AND t.revision=owner_row.hardware_profile_revision AND t.sort_order=g.sort_order
             LEFT JOIN public.hardware_connector_template connector USING(profile_key,revision,group_key)
             LEFT JOIN public.hardware_group_extension ext USING(profile_key,revision,group_key)
             WHERE p.systemhaus_id=house AND p.customer_id=customer AND p.device_id=device AND
               (t.group_key IS NULL OR p.connector_family IS DISTINCT FROM t.type OR p.gn NOT BETWEEN 1 AND t.port_count
                OR p.face IS DISTINCT FROM t.face OR p.power_role IS DISTINCT FROM t.power_role
                OR p.properties->'hardwareGroupKey' IS DISTINCT FROM to_jsonb(t.group_key)
                OR p.properties->'hardwarePortKey' IS DISTINCT FROM to_jsonb(t.group_key||':'||p.gn::text)
                OR p.properties->'hardwarePhysicalConnector' IS DISTINCT FROM to_jsonb(connector.physical_connector)
                OR p.properties->'hardwarePhysicalFace' IS DISTINCT FROM ext.metadata->'physicalFace'
                OR p.properties->'hardwareInterfaceRole' IS DISTINCT FROM ext.metadata->'interfaceRole'
                OR p.properties->'hardwareSignalRole' IS DISTINCT FROM ext.metadata->'signalRole'
                OR p.properties->'hardwarePowerSystem' IS DISTINCT FROM ext.metadata->'powerSystem'))
         THEN RETURN false; END IF;
         catalog_checked:=true;
       END IF;
       IF first_port.gn<>second_port.gn OR NOT EXISTS(SELECT 1 FROM public.hardware_passthrough passthrough
         WHERE passthrough.profile_key=owner_row.hardware_profile_key AND passthrough.revision=owner_row.hardware_profile_revision
           AND first_port.gn BETWEEN 1 AND passthrough.port_count
           AND ((first_port.properties->>'hardwareGroupKey'=passthrough.front_group_key AND second_port.properties->>'hardwareGroupKey'=passthrough.rear_group_key)
             OR (second_port.properties->>'hardwareGroupKey'=passthrough.front_group_key AND first_port.properties->>'hardwareGroupKey'=passthrough.rear_group_key)))
       THEN RETURN false; END IF;
     END IF;
   END IF;
 END LOOP;
 RETURN true;
EXCEPTION WHEN data_exception THEN RETURN false;
END;
$$;
COMMENT ON FUNCTION public.rc_internal_topology_valid(uuid,uuid,uuid,jsonb) IS
 'Closed, device-scoped documented data/AC relations. AC inputs are alternatives, selection unknown; no electrical/service verification. Native triggers provide integrity, not relational FK on JSON.';

-- Lock both old/new owners before any child change, even before a map exists.
-- No fake owner UPDATE: it would add hidden journal events. READ COMMITTED is
-- required for topology mutations so a lock wait cannot validate a stale RR
-- snapshot. The pure boolean reader remains usable on a coherent read snapshot.
CREATE FUNCTION public.rc_internal_topology_lock_owner() RETURNS trigger
LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog,public AS $$
DECLARE old_id uuid; new_id uuid; old_house uuid; new_house uuid; old_customer uuid; new_customer uuid; d record;
BEGIN
 IF TG_TABLE_NAME NOT IN ('inventory_device','inventory_port','inventory_port_group') THEN
   RAISE EXCEPTION 'Invalid internal topology lock target' USING ERRCODE='55000'; END IF;
 IF TG_OP<>'INSERT' THEN
   IF TG_TABLE_NAME='inventory_device' THEN old_id:=OLD.id; ELSE old_id:=OLD.device_id; END IF;
   old_house:=OLD.systemhaus_id; old_customer:=OLD.customer_id;
 END IF;
 IF TG_OP<>'DELETE' THEN
   IF TG_TABLE_NAME='inventory_device' THEN new_id:=NEW.id; ELSE new_id:=NEW.device_id; END IF;
   new_house:=NEW.systemhaus_id; new_customer:=NEW.customer_id;
   IF TG_TABLE_NAME='inventory_device' THEN
     IF NEW.properties ? 'rackclickInternalTopologyV1' AND current_setting('transaction_isolation')<>'read committed' THEN
       RAISE EXCEPTION 'Internal topology mutations require READ COMMITTED' USING ERRCODE='25001'; END IF;
   END IF;
 END IF;
 FOR d IN SELECT owner.id,owner.properties FROM public.inventory_device owner
   WHERE (owner.id=old_id AND owner.systemhaus_id=old_house AND owner.customer_id=old_customer)
      OR (owner.id=new_id AND owner.systemhaus_id=new_house AND owner.customer_id=new_customer)
   ORDER BY owner.id FOR UPDATE LOOP
   IF d.properties ? 'rackclickInternalTopologyV1' AND current_setting('transaction_isolation')<>'read committed' THEN
     RAISE EXCEPTION 'Internal topology mutations require READ COMMITTED' USING ERRCODE='25001'; END IF;
 END LOOP;
 IF TG_OP='DELETE' THEN RETURN OLD; ELSE RETURN NEW; END IF;
END;
$$;

CREATE FUNCTION public.rc_internal_topology_check_final() RETURNS trigger
LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog,public AS $$
DECLARE old_id uuid; new_id uuid; old_house uuid; new_house uuid; old_customer uuid; new_customer uuid; d record;
BEGIN
 IF TG_TABLE_NAME NOT IN ('inventory_device','inventory_port','inventory_port_group') THEN
   RAISE EXCEPTION 'Invalid internal topology constraint target' USING ERRCODE='55000'; END IF;
 IF TG_OP<>'INSERT' THEN
   IF TG_TABLE_NAME='inventory_device' THEN old_id:=OLD.id; ELSE old_id:=OLD.device_id; END IF;
   old_house:=OLD.systemhaus_id; old_customer:=OLD.customer_id;
 END IF;
 IF TG_OP<>'DELETE' THEN
   IF TG_TABLE_NAME='inventory_device' THEN new_id:=NEW.id; ELSE new_id:=NEW.device_id; END IF;
   new_house:=NEW.systemhaus_id; new_customer:=NEW.customer_id;
 END IF;
 -- Read the final live row, not the queued trigger's obsolete OLD/NEW image.
 -- An absent owner is a complete device deletion, with no dangling JSON row.
 FOR d IN SELECT owner.* FROM public.inventory_device owner
   WHERE (owner.id=old_id AND owner.systemhaus_id=old_house AND owner.customer_id=old_customer)
      OR (owner.id=new_id AND owner.systemhaus_id=new_house AND owner.customer_id=new_customer) LOOP
   IF d.properties ? 'rackclickInternalTopologyV1' AND
      (public.rc_internal_json_compact_size(d.properties-'rackclickInternalTopologyV1')>8192
       OR public.rc_internal_topology_valid(d.systemhaus_id,d.customer_id,d.id,d.properties->'rackclickInternalTopologyV1') IS NOT TRUE) THEN
     RAISE EXCEPTION 'Invalid internal topology final state' USING ERRCODE='23514',CONSTRAINT='inventory_internal_topology';
   END IF;
 END LOOP;
 RETURN NULL;
END;
$$;

CREATE TRIGGER inventory_internal_topology_lock_device BEFORE INSERT OR UPDATE OR DELETE ON public.inventory_device
 FOR EACH ROW EXECUTE FUNCTION public.rc_internal_topology_lock_owner();
CREATE TRIGGER inventory_internal_topology_lock_port BEFORE INSERT OR UPDATE OR DELETE ON public.inventory_port
 FOR EACH ROW EXECUTE FUNCTION public.rc_internal_topology_lock_owner();
CREATE TRIGGER inventory_internal_topology_lock_group BEFORE INSERT OR UPDATE OR DELETE ON public.inventory_port_group
 FOR EACH ROW EXECUTE FUNCTION public.rc_internal_topology_lock_owner();
CREATE CONSTRAINT TRIGGER inventory_internal_topology_device AFTER INSERT OR UPDATE OR DELETE ON public.inventory_device
 DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION public.rc_internal_topology_check_final();
CREATE CONSTRAINT TRIGGER inventory_internal_topology_port AFTER INSERT OR UPDATE OR DELETE ON public.inventory_port
 DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION public.rc_internal_topology_check_final();
CREATE CONSTRAINT TRIGGER inventory_internal_topology_group AFTER INSERT OR UPDATE OR DELETE ON public.inventory_port_group
 DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION public.rc_internal_topology_check_final();

-- Same additive wrapper pattern as50, preserving both previous definitions.
ALTER FUNCTION public.rc_comp_journal_effect_valid(uuid) RENAME TO rc_comp_journal_effect_valid_v50;
CREATE FUNCTION public.rc_comp_journal_effect_valid(operation uuid) RETURNS boolean
LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog,public AS $$
DECLARE j public.inventory_compensation_journal_document%ROWTYPE;
        e public.inventory_compensation_journal_event%ROWTYPE; old_properties jsonb; new_properties jsonb;
BEGIN
 IF public.rc_comp_journal_effect_valid_v50(operation) IS TRUE THEN RETURN true; END IF;
 SELECT * INTO j FROM public.inventory_compensation_journal_document WHERE operation_id=operation;
 IF NOT FOUND OR j.command IS DISTINCT FROM 'device.update' OR j.direction IS DISTINCT FROM 'original'
    OR j.capture_kind IS DISTINCT FROM 'original' OR public.rc_comp_journal_storage_valid(operation) IS NOT TRUE THEN RETURN false; END IF;
 IF (SELECT count(*) FROM public.inventory_compensation_journal_event WHERE operation_id=operation)<>1 THEN RETURN false; END IF;
 SELECT * INTO e FROM public.inventory_compensation_journal_event WHERE operation_id=operation;
 IF NOT FOUND OR e.table_name IS DISTINCT FROM 'inventory_device' OR e.event_kind IS DISTINCT FROM 'U'
    OR e.row_id IS DISTINCT FROM j.resource_id OR e.row_ordinal IS DISTINCT FROM -1
    OR e.old_json IS NULL OR e.new_json IS NULL
    OR e.old_json-ARRAY['name','properties'] IS DISTINCT FROM e.new_json-ARRAY['name','properties']
    OR e.old_json->>'hardware_profile_key' IS NULL OR e.old_json->>'hardware_profile_revision' IS NULL
 THEN RETURN false; END IF;
 old_properties:=e.old_json->'properties'; new_properties:=e.new_json->'properties';
 IF old_properties-ARRAY['notes','color','rackclickInternalTopologyV1'] IS DISTINCT FROM new_properties-ARRAY['notes','color','rackclickInternalTopologyV1']
    OR old_properties->'rackclickInternalTopologyV1' IS NOT DISTINCT FROM new_properties->'rackclickInternalTopologyV1'
    OR NOT EXISTS(SELECT 1 FROM public.hardware_definition h WHERE h.profile_key=e.old_json->>'hardware_profile_key'
      AND h.revision=e.old_json->>'hardware_profile_revision' AND h.sealed)
 THEN RETURN false; END IF;
 IF old_properties ? 'rackclickInternalTopologyV1' AND
    public.rc_internal_topology_valid(j.systemhaus_id,j.customer_id,j.resource_id,old_properties->'rackclickInternalTopologyV1') IS NOT TRUE
 THEN RETURN false; END IF;
 IF new_properties ? 'rackclickInternalTopologyV1' AND
    (public.rc_internal_json_compact_size(new_properties-'rackclickInternalTopologyV1')>8192
      OR public.rc_internal_topology_valid(j.systemhaus_id,j.customer_id,j.resource_id,new_properties->'rackclickInternalTopologyV1') IS NOT TRUE)
 THEN RETURN false; END IF;
 RETURN public.rc_comp_journal_scope_valid(operation) IS TRUE;
EXCEPTION WHEN data_exception THEN RETURN false;
END;
$$;
