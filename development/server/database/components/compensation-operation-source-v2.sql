-- I02 compact source references. Component only, no product migration/endpoint.
-- Research 18.11.2026: actual CreateFromCatalog, CreateFromPrivateTemplate,
-- CreateFromSharedTemplate, CreateHardware, CreateRackHardware audit producers;
-- PrivateDeviceTemplates.LockAggregate/ForCreation, SharedDeviceTemplates's
-- customer aggregate protocol, InventoryRc9Catalog.Preset and the existing
-- InventoryStore.ReadHardwareDefinition. Reuse those validators, no new package.
-- PG17 JSON field projection, constraints and SHA functions are already researched:
-- https://www.postgresql.org/docs/17/functions-json.html
-- https://www.postgresql.org/docs/17/ddl-constraints.html
-- Caller first acquires RC house/customer/session authority. References come only
-- from own original audit metadata, never a browser provenance object. Historical
-- integrity/visibility is separate from current creation-pin validation: replay
-- and Undo do not require a source to remain active/current; first Redo does.
-- Checksum is PG17 JSONB canonical metadata integrity, not an owner-proof MAC.
-- The projection returns bounded scalars only; it never returns audit data,
-- createdIds, device properties or a definition blob to its C# caller.

CREATE TABLE inventory_compensation_operation_source(
  original_operation_id uuid PRIMARY KEY REFERENCES inventory_compensation_operation_metadata(operation_id) DEFERRABLE INITIALLY DEFERRED,
  systemhaus_id uuid NOT NULL,
  customer_id uuid NOT NULL,
  actor_id uuid NOT NULL,
  resource_id uuid NOT NULL,
  source_command text NOT NULL CONSTRAINT rc_comp_source_command CHECK(source_command IN('device.createFromCatalog','device.createFromPrivateTemplate',
    'device.createFromSharedTemplate','device.createHardware','rack.createHardware')),
  kind text NOT NULL CONSTRAINT rc_comp_source_kind CHECK(kind IN('catalog','private','shared','hardware')),
  source_key text CONSTRAINT rc_comp_source_key CHECK(source_key IS NULL OR char_length(source_key) BETWEEN 1 AND 128),
  source_version text CONSTRAINT rc_comp_source_version CHECK(source_version IS NULL OR char_length(source_version) BETWEEN 1 AND 128),
  definition_sha256 text NOT NULL CONSTRAINT rc_comp_source_definition_sha CHECK(definition_sha256~'^[0-9a-f]{64}$'),
  language text,
  template_id uuid,
  owner_id uuid,
  definition_version integer,
  source_checksum_sha256 text NOT NULL CONSTRAINT rc_comp_source_checksum CHECK(source_checksum_sha256~'^[0-9a-f]{64}$'),
  CONSTRAINT rc_comp_source_shape CHECK((
    (kind='catalog' AND source_command='device.createFromCatalog' AND source_key IS NOT NULL AND source_version IS NOT NULL
      AND language IN('en','de','es') AND template_id IS NULL AND owner_id IS NULL AND definition_version IS NULL)
    OR(kind='private' AND source_command='device.createFromPrivateTemplate' AND source_key IS NULL AND source_version IS NULL
      AND language IS NULL AND template_id IS NOT NULL AND template_id<>'00000000-0000-0000-0000-000000000000'
      AND owner_id=actor_id AND definition_version=1)
    OR(kind='shared' AND source_command='device.createFromSharedTemplate' AND source_key IS NULL AND source_version IS NULL
      AND language IS NULL AND template_id IS NOT NULL AND template_id<>'00000000-0000-0000-0000-000000000000'
      AND owner_id IS NULL AND definition_version=1)
    OR(kind='hardware' AND source_command IN('device.createHardware','rack.createHardware') AND source_key IS NOT NULL AND source_version IS NOT NULL
      AND language IS NULL AND template_id IS NULL AND owner_id IS NULL AND definition_version IS NULL)) IS TRUE),
  FOREIGN KEY(systemhaus_id,customer_id) REFERENCES customer(systemhaus_id,id),
  FOREIGN KEY(systemhaus_id,actor_id) REFERENCES app_user(systemhaus_id,id)
);
CREATE FUNCTION rc_comp_operation_source_checksum(s inventory_compensation_operation_source) RETURNS text
LANGUAGE sql IMMUTABLE PARALLEL SAFE SET search_path=pg_catalog AS $$
  SELECT encode(sha256(convert_to((to_jsonb(s)-'source_checksum_sha256')::text,'UTF8')),'hex')
$$;
CREATE FUNCTION rc_comp_operation_source_fill() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
BEGIN
  IF NEW.source_checksum_sha256 IS NULL THEN NEW.source_checksum_sha256=public.rc_comp_operation_source_checksum(NEW); END IF;
  RETURN NEW;
END $$;
CREATE TRIGGER rc_comp_source_fill BEFORE INSERT ON inventory_compensation_operation_source
FOR EACH ROW EXECUTE FUNCTION rc_comp_operation_source_fill();

CREATE FUNCTION rc_comp_source_bounded_text(v jsonb,p_max integer) RETURNS text
LANGUAGE sql IMMUTABLE PARALLEL SAFE SET search_path=pg_catalog AS $$
  SELECT CASE WHEN jsonb_typeof(v)='string' AND char_length(v#>>'{}') BETWEEN 1 AND p_max THEN v#>>'{}' ELSE NULL END
$$;
CREATE FUNCTION rc_comp_operation_source_projection(p_id uuid) RETURNS jsonb
LANGUAGE plpgsql STABLE SET search_path=pg_catalog AS $$
DECLARE command text;house uuid;customer uuid;actor uuid;resource uuid;entity_id text;entity_house text;entity_customer text;
  source_key text;source_version text;source_sha text;language text;template text;definition_version integer;
  catalog_key text;catalog_version text;catalog_sha text;
BEGIN
  SELECT m.source_command,m.systemhaus_id,m.customer_id,m.actor_id,m.resource_id,
    public.rc_comp_source_bounded_text(CASE WHEN m.source_command='rack.createHardware' THEN a.after_json#>'{data,id}' ELSE a.after_json#>'{data,device,id}' END,36),
    public.rc_comp_source_bounded_text(CASE WHEN m.source_command='rack.createHardware' THEN a.after_json#>'{data,systemhaus_id}' ELSE a.after_json#>'{data,device,systemhaus_id}' END,36),
    public.rc_comp_source_bounded_text(CASE WHEN m.source_command='rack.createHardware' THEN a.after_json#>'{data,customer_id}' ELSE a.after_json#>'{data,device,customer_id}' END,36),
    public.rc_comp_source_bounded_text(CASE WHEN m.source_command='device.createFromCatalog' THEN a.after_json#>'{data,presetKey}'
      WHEN m.source_command='rack.createHardware' THEN a.after_json#>'{data,hardware_profile_key}' ELSE a.after_json#>'{data,device,hardware_profile_key}' END,128),
    public.rc_comp_source_bounded_text(CASE WHEN m.source_command='device.createFromCatalog' THEN a.after_json#>'{data,catalogVersion}'
      WHEN m.source_command='rack.createHardware' THEN a.after_json#>'{data,properties,hardwareProfileVersion}' ELSE a.after_json#>'{data,device,properties,hardwareProfileVersion}' END,128),
    public.rc_comp_source_bounded_text(CASE WHEN m.source_command='device.createFromCatalog' THEN a.after_json#>'{data,catalogSha256}' ELSE a.after_json#>'{data,definitionSha256}' END,64),
    public.rc_comp_source_bounded_text(a.after_json#>'{data,device,properties,catalog,language}',2),
    public.rc_comp_source_bounded_text(a.after_json#>'{data,templateId}',36),
    CASE WHEN a.after_json#>'{data,definitionVersion}'='1'::jsonb THEN 1 ELSE NULL END,
    public.rc_comp_source_bounded_text(a.after_json#>'{data,device,properties,catalog,presetKey}',128),
    public.rc_comp_source_bounded_text(a.after_json#>'{data,device,properties,catalog,version}',128),
    public.rc_comp_source_bounded_text(a.after_json#>'{data,device,properties,catalog,sha256}',64)
  INTO command,house,customer,actor,resource,entity_id,entity_house,entity_customer,source_key,source_version,source_sha,language,
    template,definition_version,catalog_key,catalog_version,catalog_sha
  FROM public.inventory_compensation_operation_metadata m JOIN public.audit_event a ON a.id=m.operation_id
  WHERE m.operation_id=p_id AND m.mode='original' AND public.rc_comp_operation_metadata_valid(m.operation_id);
  IF NOT FOUND OR entity_id IS DISTINCT FROM resource::text OR entity_house IS DISTINCT FROM house::text
      OR entity_customer IS DISTINCT FROM customer::text THEN RETURN NULL; END IF;
  IF command='device.createFromCatalog' THEN
    IF source_key IS NULL OR source_version IS NULL OR source_sha IS NULL OR source_sha!~'^[0-9a-f]{64}$'
      OR language IS NULL OR language NOT IN('en','de','es') OR catalog_key IS DISTINCT FROM source_key
      OR catalog_version IS DISTINCT FROM source_version OR catalog_sha IS DISTINCT FROM source_sha THEN RETURN NULL; END IF;
    RETURN jsonb_build_object('kind','catalog','key',source_key,'version',source_version,'definitionSha256',source_sha,
      'language',language,'templateId',NULL,'ownerId',NULL,'definitionVersion',NULL);
  ELSIF command IN('device.createFromPrivateTemplate','device.createFromSharedTemplate') THEN
    IF template IS NULL OR template!~'^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$'
      OR template='00000000-0000-0000-0000-000000000000' OR definition_version IS NULL OR source_sha IS NULL
      OR source_sha!~'^[0-9a-f]{64}$' THEN RETURN NULL; END IF;
    RETURN jsonb_build_object('kind',CASE WHEN command='device.createFromPrivateTemplate' THEN 'private' ELSE 'shared' END,
      'key',NULL,'version',NULL,'definitionSha256',source_sha,'language',NULL,'templateId',template::uuid,
      'ownerId',CASE WHEN command='device.createFromPrivateTemplate' THEN actor ELSE NULL END,'definitionVersion',1);
  ELSIF command IN('device.createHardware','rack.createHardware') THEN
    IF source_key IS NULL OR source_version IS NULL THEN RETURN NULL; END IF;
    -- Native hardware audit carries key/revision, not definition SHA. Capture
    -- supplies the compiled+DB-validated SHA. Historical reads do not substitute a
    -- current catalog pin for that recorded value; first Redo checks it again.
    RETURN jsonb_build_object('kind','hardware','key',source_key,'version',source_version,'definitionSha256',NULL,
      'language',NULL,'templateId',NULL,'ownerId',NULL,'definitionVersion',NULL);
  END IF;
  RETURN NULL;
END $$;

CREATE FUNCTION rc_comp_operation_source_valid(p_id uuid) RETURNS boolean
LANGUAGE plpgsql STABLE SET search_path=pg_catalog AS $$
DECLARE s public.inventory_compensation_operation_source%ROWTYPE;m public.inventory_compensation_operation_metadata%ROWTYPE;p jsonb;
BEGIN
  SELECT * INTO s FROM public.inventory_compensation_operation_source WHERE original_operation_id=p_id;
  IF NOT FOUND OR s.source_checksum_sha256 IS DISTINCT FROM public.rc_comp_operation_source_checksum(s) THEN RETURN false; END IF;
  SELECT * INTO m FROM public.inventory_compensation_operation_metadata WHERE operation_id=p_id AND mode='original';
  IF NOT FOUND OR ROW(s.systemhaus_id,s.customer_id,s.actor_id,s.resource_id,s.source_command)
    IS DISTINCT FROM ROW(m.systemhaus_id,m.customer_id,m.actor_id,m.resource_id,m.source_command) THEN RETURN false; END IF;
  p=public.rc_comp_operation_source_projection(p_id);IF p IS NULL THEN RETURN false; END IF;
  IF ROW(s.kind,s.source_key,s.source_version,s.language,s.template_id,s.owner_id,s.definition_version)
    IS DISTINCT FROM ROW(p->>'kind',p->>'key',p->>'version',p->>'language',(p->>'templateId')::uuid,(p->>'ownerId')::uuid,(p->>'definitionVersion')::integer)
    THEN RETURN false; END IF;
  RETURN s.kind='hardware' OR s.definition_sha256=p->>'definitionSha256';
END $$;
CREATE FUNCTION rc_comp_operation_source_commit() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
BEGIN
  IF NOT public.rc_comp_operation_source_valid(NEW.original_operation_id)
  THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_source_invalid'; END IF;
  RETURN NEW;
END $$;
CREATE CONSTRAINT TRIGGER rc_comp_source_commit AFTER INSERT ON inventory_compensation_operation_source
DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION rc_comp_operation_source_commit();
