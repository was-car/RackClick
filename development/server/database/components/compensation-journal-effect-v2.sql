-- Component, not migration49. Closed forward effect signatures; not authority,
-- source visibility, complete scope selection or current physical eligibility.
-- Reuse contracts52-54 and the native OLD/NEW reducer. PG17 JSONB subtraction
-- and record equality: https://www.postgresql.org/docs/17/functions-json.html
CREATE FUNCTION rc_comp_journal_effect_valid(operation uuid) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE j public.inventory_compensation_journal_document%ROWTYPE; r record;
 allowed_tables text[]; mutable text[]; root_table text; mode text;
 n bigint; roots bigint; connections bigint; devices bigint; ports bigint; endpoints bigint;
 minimum_order integer; maximum_order integer; different_orders bigint;
 selected_group uuid; property_key text;
BEGIN
 SELECT * INTO j FROM public.inventory_compensation_journal_document WHERE operation_id=operation;
 IF NOT FOUND OR j.direction<>'original' OR NOT public.rc_comp_journal_storage_valid(operation) THEN RETURN false; END IF;
 -- EditGroups uses its complete dedicated graph profile; C20 is resolved to O
 -- by typed causal metadata. Neither is a native generic entity effect.
 IF j.command IN ('device.editPortGroups','operations.compensate') THEN RETURN false; END IF;
 root_table:=CASE
   WHEN j.command LIKE 'site.%' THEN 'inventory_site'
   WHEN j.command LIKE 'building.%' THEN 'inventory_building'
   WHEN j.command LIKE 'room.%' THEN 'inventory_room'
   WHEN j.command LIKE 'rack.%' THEN 'inventory_rack'
   WHEN j.command LIKE 'connections.%' THEN 'inventory_connection'
   WHEN j.command='ports.update' THEN 'inventory_port'
   WHEN j.command LIKE 'device.%' OR j.command='devices.delete' THEN 'inventory_device'
   ELSE NULL END;
 IF root_table IS NULL THEN RETURN false; END IF;
 mode:=CASE
   WHEN j.command IN ('site.create','building.create','room.create','rack.create','rack.createHardware','rack.duplicate',
     'device.create','device.createFromCatalog','device.createFromPrivateTemplate','device.createFromSharedTemplate','device.createHardware',
     'connections.create','connections.createBatch') THEN 'insert'
   WHEN j.command IN ('site.delete','building.delete','room.delete','rack.delete','device.delete','devices.delete','connections.disconnect') THEN 'delete'
   ELSE 'update' END;
 allowed_tables:=CASE
   WHEN j.command IN ('device.create','device.createFromCatalog','device.createFromPrivateTemplate','device.createFromSharedTemplate','device.createHardware')
     THEN ARRAY['inventory_device','inventory_port_group','inventory_port']
   WHEN j.command IN ('rack.duplicate','rack.delete') THEN ARRAY['inventory_rack','inventory_device','inventory_port_group','inventory_port','inventory_connection','inventory_connection_endpoint']
   WHEN j.command IN ('device.delete','devices.delete') THEN ARRAY['inventory_device','inventory_port_group','inventory_port','inventory_connection','inventory_connection_endpoint']
   WHEN j.command IN ('connections.create','connections.createBatch','connections.disconnect') THEN ARRAY['inventory_connection','inventory_connection_endpoint']
   WHEN j.command='connections.reconnect' THEN ARRAY['inventory_connection_endpoint']
   ELSE ARRAY[root_table] END;
 mutable:=CASE j.command
   WHEN 'site.update' THEN ARRAY['name','properties']
   WHEN 'building.update' THEN ARRAY['site_id','name','properties']
   WHEN 'room.update' THEN ARRAY['building_id','name','properties']
   WHEN 'rack.update' THEN ARRAY['room_id','name','location','size_u','properties']
   WHEN 'rack.assignRoom' THEN ARRAY['room_id','name','location','size_u','properties']
   WHEN 'device.update' THEN ARRAY['name','size_u','poe_budget','properties']
   WHEN 'device.move' THEN ARRAY['rack_id','room_id','name','size_u','sort_order','poe_budget','properties']
   WHEN 'device.reorder' THEN ARRAY['sort_order']
   WHEN 'ports.update' THEN ARRAY['label','status','poe','watts','color','face','power_role','properties','type']
   WHEN 'connections.update' THEN ARRAY['note','color','patch','properties']
   WHEN 'connections.reconnect' THEN ARRAY['port_id']
   ELSE NULL END;
 n:=0;roots:=0;connections:=0;devices:=0;ports:=0;endpoints:=0;
 FOR r IN SELECT d.* FROM public.rc_comp_journal_reduced(operation) d LOOP
   IF r.first_old IS NULL AND r.last_new IS NULL THEN
     -- A transient I..D is retained by raw capture, but no state inverse targets it.
     CONTINUE;
   END IF;
   n:=n+1;
   IF NOT r.table_name=ANY(allowed_tables) THEN RETURN false; END IF;
   IF mode='insert' AND (r.first_old IS NOT NULL OR r.last_new IS NULL) THEN RETURN false; END IF;
   IF mode='delete' AND (r.first_old IS NULL OR r.last_new IS NOT NULL) THEN RETURN false; END IF;
   IF mode='update' AND (r.first_old IS NULL OR r.last_new IS NULL OR mutable IS NULL
       OR (r.first_old-mutable) IS DISTINCT FROM (r.last_new-mutable)) THEN RETURN false; END IF;
   IF r.table_name=root_table THEN roots:=roots+1; END IF;
   IF r.table_name='inventory_connection' THEN connections:=connections+1; END IF;
   IF r.table_name='inventory_device' THEN devices:=devices+1; END IF;
   IF r.table_name='inventory_port' THEN ports:=ports+1; END IF;
   IF r.table_name='inventory_connection_endpoint' THEN endpoints:=endpoints+1; END IF;
   IF j.command='device.reorder' THEN
     IF r.first_old->'rack_id' IS DISTINCT FROM to_jsonb(j.resource_id) THEN RETURN false; END IF;
   ELSIF j.command='ports.update' OR j.command IN ('connections.create','connections.createBatch','devices.delete') THEN
     NULL; -- Batch roots and selected-port resources are not a typed row identity.
   ELSIF j.command='connections.reconnect' THEN
     IF r.row_id<>j.resource_id THEN RETURN false; END IF;
   ELSIF r.table_name=root_table AND r.row_id<>j.resource_id THEN RETURN false;
   END IF;
   IF j.command='device.move' AND (r.first_old->'hardware_profile_key'<>'null'::jsonb OR r.first_old->'mount_parent_id'<>'null'::jsonb) THEN RETURN false; END IF;
   IF j.command='device.update' AND r.first_old->'hardware_profile_key'<>'null'::jsonb THEN
     -- Hardware editor only permits name and metadata notes/color; its mounting,
     -- dimensions/profile/power values cannot be unlocked by a generic inverse.
     IF r.first_old-ARRAY['name','properties'] IS DISTINCT FROM r.last_new-ARRAY['name','properties']
       OR (r.first_old->'properties')-ARRAY['notes','color'] IS DISTINCT FROM (r.last_new->'properties')-ARRAY['notes','color'] THEN RETURN false; END IF;
   END IF;
   IF j.command='ports.update' AND r.first_old->'power_role' IS DISTINCT FROM r.last_new->'power_role'
     AND r.first_old->>'type' NOT IN ('power','power_dc') THEN RETURN false; END IF;
   IF j.command='ports.update' THEN
     IF r.first_old->'device_id' IS DISTINCT FROM to_jsonb(j.resource_id) THEN RETURN false; END IF;
     IF selected_group IS NULL THEN selected_group:=(r.first_old->>'group_id')::uuid;
     ELSIF selected_group IS DISTINCT FROM (r.first_old->>'group_id')::uuid THEN RETURN false; END IF;
     FOREACH property_key IN ARRAY ARRAY['hardwarePhysicalConnector','hardwarePhysicalFace','hardwareInterfaceRole',
         'hardwareSignalRole','hardwarePowerSystem','declaredPowerSystem'] LOOP
       IF r.first_old->'properties'->property_key IS DISTINCT FROM r.last_new->'properties'->property_key THEN RETURN false; END IF;
     END LOOP;
   END IF;
   IF j.command='ports.update' AND (r.first_old->'type' IS DISTINCT FROM r.last_new->'type'
       OR r.first_old->'poe' IS DISTINCT FROM r.last_new->'poe') THEN
     IF r.first_old->>'connector_family'<>'rj45' OR r.last_new->>'connector_family'<>'rj45'
       OR r.last_new->>'type' IS DISTINCT FROM (CASE WHEN r.last_new->'poe'='true'::jsonb THEN 'rj45_poe' ELSE 'rj45' END)
       THEN RETURN false; END IF;
   END IF;
   IF j.command IN ('rack.delete','rack.duplicate') AND r.table_name='inventory_device'
     AND coalesce(r.first_old,r.last_new)->'rack_id' IS DISTINCT FROM to_jsonb(j.resource_id) THEN RETURN false; END IF;
 END LOOP;
 -- Check parent ownership as sets with one reducer scan, not one full journal
 -- reduction per child (rack delete/duplicate have no global row ceiling).
 IF mode IN ('insert','delete') AND EXISTS(
   WITH delta AS MATERIALIZED(SELECT * FROM public.rc_comp_journal_reduced(operation))
   SELECT 1 FROM delta child WHERE child.table_name='inventory_port_group'
     AND NOT EXISTS(SELECT 1 FROM delta parent WHERE parent.table_name='inventory_device'
       AND parent.row_id=(coalesce(child.first_old,child.last_new)->>'device_id')::uuid
       AND ((mode='insert' AND parent.first_old IS NULL AND parent.last_new IS NOT NULL)
         OR (mode='delete' AND parent.first_old IS NOT NULL AND parent.last_new IS NULL)))
   UNION ALL
   SELECT 1 FROM delta child WHERE child.table_name='inventory_port'
     AND NOT EXISTS(SELECT 1 FROM delta parent WHERE parent.table_name='inventory_port_group'
       AND parent.row_id=(coalesce(child.first_old,child.last_new)->>'group_id')::uuid
       AND coalesce(parent.first_old,parent.last_new)->'device_id'=coalesce(child.first_old,child.last_new)->'device_id')
 ) THEN RETURN false; END IF;
 IF j.command IN ('device.delete','devices.delete','rack.delete') AND EXISTS(
   WITH delta AS MATERIALIZED(SELECT * FROM public.rc_comp_journal_reduced(operation))
   SELECT 1 FROM delta cable WHERE cable.table_name='inventory_connection' AND cable.first_old IS NOT NULL
     AND NOT EXISTS(SELECT 1 FROM delta endpoint JOIN delta port
       ON port.table_name='inventory_port' AND port.row_id=(endpoint.first_old->>'port_id')::uuid
         AND port.first_old IS NOT NULL AND port.last_new IS NULL
       WHERE endpoint.table_name='inventory_connection_endpoint' AND endpoint.row_id=cable.row_id)
 ) THEN RETURN false; END IF;
 IF j.command='rack.duplicate' AND EXISTS(
   WITH delta AS MATERIALIZED(SELECT * FROM public.rc_comp_journal_reduced(operation))
   SELECT 1 FROM delta endpoint WHERE endpoint.table_name='inventory_connection_endpoint' AND endpoint.last_new IS NOT NULL
     AND NOT EXISTS(SELECT 1 FROM delta port WHERE port.table_name='inventory_port'
       AND port.row_id=(endpoint.last_new->>'port_id')::uuid AND port.first_old IS NULL AND port.last_new IS NOT NULL)
 ) THEN RETURN false; END IF;
 IF j.command='device.reorder' THEN
   IF n>256 THEN RETURN false; END IF;
   SELECT min((d.last_new->>'sort_order')::integer),max((d.last_new->>'sort_order')::integer),count(DISTINCT d.last_new->'sort_order')
     INTO minimum_order,maximum_order,different_orders FROM public.rc_comp_journal_reduced(operation) d WHERE d.table_name='inventory_device';
   RETURN n=0 OR (minimum_order=0 AND maximum_order=n-1 AND different_orders=n);
 ELSIF j.command='ports.update' THEN RETURN ports BETWEEN 1 AND 256;
 ELSIF j.command IN ('connections.create','connections.createBatch','connections.disconnect') THEN
   IF connections<1 OR connections>(CASE WHEN j.command='connections.createBatch' THEN 128 ELSE 1 END) OR endpoints<>connections*2 THEN RETURN false; END IF;
   IF j.command<>'connections.createBatch' AND NOT EXISTS(SELECT 1 FROM public.rc_comp_journal_reduced(operation) d WHERE d.table_name='inventory_connection' AND d.row_id=j.resource_id) THEN RETURN false; END IF;
   RETURN NOT EXISTS(SELECT 1 FROM public.rc_comp_journal_reduced(operation) e WHERE e.table_name='inventory_connection_endpoint'
     AND NOT EXISTS(SELECT 1 FROM public.rc_comp_journal_reduced(operation) c WHERE c.table_name='inventory_connection' AND c.row_id=e.row_id));
 ELSIF j.command='connections.reconnect' THEN RETURN endpoints=1;
 ELSIF j.command='devices.delete' THEN RETURN devices BETWEEN 1 AND 64 AND j.resource_id=operation;
 ELSE RETURN roots=1;
 END IF;
EXCEPTION WHEN data_exception THEN RETURN false;
END;
$$;
