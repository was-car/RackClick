-- I02 operation metadata component, not a product migration or endpoint.
-- Research 18.11.2026: reuse contracts52-54, InventoryCompensationEffects and
-- the consent component's PG17 constraints/clock/locking research. Npgsql direct,
-- caller-owned transaction, no dependencies and no changes to stored v1 receipts.
-- https://www.postgresql.org/docs/17/functions-json.html
-- https://www.postgresql.org/docs/17/functions-binarystring.html
-- https://www.postgresql.org/docs/17/ddl-constraints.html
-- Metadata checksum is integrity only, not a MAC or authorization. It hashes PG17
-- canonical JSONB of ALL metadata columns except its own checksum; no .NET JSON
-- byte-equivalence is assumed. The reader must still check typed scopes, source
-- receipts, original and immediate-causal metadata, and derive capabilities.
-- The legacy-undo profile imports a confirmed v1 U without changing its receipt
-- or recomputing its historical request hash. It cannot be selected as a fallback.
-- V1 Secrets.Digest uses uppercase hex; synthetic/historical lowercase hex also
-- remains literal. Only the new v2 digest profile requires lowercase. Comparisons
-- against operation.request_hash are exact, with no lower()/upper() conversion.
-- Full evidence/adaptation, candidate/fence, permissions and source freshness are
-- caller obligations, not conferred by a successful metadata lookup.

CREATE TABLE inventory_compensation_operation_metadata(
  systemhaus_id uuid NOT NULL,
  customer_id uuid NOT NULL,
  actor_id uuid NOT NULL,
  operation_id uuid PRIMARY KEY CONSTRAINT rc_comp_meta_operation_nonzero CHECK(operation_id<>'00000000-0000-0000-0000-000000000000'),
  request_id uuid NOT NULL CONSTRAINT rc_comp_meta_request_nonzero CHECK(request_id<>'00000000-0000-0000-0000-000000000000'),
  resource_id uuid NOT NULL CONSTRAINT rc_comp_meta_resource_nonzero CHECK(resource_id<>'00000000-0000-0000-0000-000000000000'),
  before_revision bigint NOT NULL CONSTRAINT rc_comp_meta_before_revision CHECK(before_revision>=1 AND before_revision<9223372036854775807),
  after_revision bigint NOT NULL CONSTRAINT rc_comp_meta_after_revision CHECK(after_revision=before_revision+1),
  source_command text NOT NULL CONSTRAINT rc_comp_meta_source_command CHECK(source_command IN(
    'building.create','building.delete','building.update','connections.create','connections.createBatch',
    'connections.disconnect','connections.reconnect','connections.update','device.create','device.createFromCatalog',
    'device.createFromPrivateTemplate','device.createFromSharedTemplate','device.createHardware','device.delete',
    'device.editPortGroups','device.move','device.reorder','device.update','devices.delete','ports.update',
    'rack.assignRoom','rack.create','rack.createHardware','rack.delete','rack.duplicate','rack.update',
    'room.create','room.delete','room.update','site.create','site.delete','site.update')),
  mode text NOT NULL CONSTRAINT rc_comp_meta_mode CHECK(mode IN('original','undo','redo')),
  original_operation_id uuid NOT NULL,
  causal_operation_id uuid NOT NULL,
  evidence_id uuid NOT NULL CONSTRAINT rc_comp_meta_evidence_nonzero CHECK(evidence_id<>'00000000-0000-0000-0000-000000000000'),
  evidence_kind text NOT NULL CONSTRAINT rc_comp_meta_evidence_kind CHECK(evidence_kind IN('group','journal')),
  evidence_root_sha256 text NOT NULL CONSTRAINT rc_comp_meta_evidence_root CHECK(evidence_root_sha256~'^[0-9a-f]{64}$'),
  digest_profile text NOT NULL,
  guard_profile integer NOT NULL CONSTRAINT rc_comp_meta_guard_profile CHECK(guard_profile=2),
  consent_id uuid,
  request_sha256 text NOT NULL CONSTRAINT rc_comp_meta_request_digest CHECK(request_sha256~'^[0-9a-f]{64}$'
    OR(digest_profile IN('inventory-request-v1','inventory-request-v1-legacy-undo') AND request_sha256~'^[0-9a-fA-F]{64}$')),
  metadata_sha256 text NOT NULL CONSTRAINT rc_comp_meta_checksum CHECK(metadata_sha256~'^[0-9a-f]{64}$'),
  CONSTRAINT rc_comp_meta_source_kind CHECK((evidence_kind='group')=(source_command='device.editPortGroups')),
  CONSTRAINT rc_comp_meta_profile CHECK((mode='original' AND original_operation_id=operation_id AND causal_operation_id=operation_id
      AND digest_profile='inventory-request-v1' AND consent_id IS NULL)
    OR(mode IN('undo','redo') AND original_operation_id<>operation_id AND causal_operation_id<>operation_id
      AND digest_profile='inventory-request-v2-consent' AND consent_id IS NOT NULL)
    OR(mode='undo' AND original_operation_id<>operation_id AND causal_operation_id=original_operation_id
      AND source_command IN('ports.update','device.editPortGroups')
      AND digest_profile='inventory-request-v1-legacy-undo' AND consent_id IS NULL)),
  UNIQUE(systemhaus_id,actor_id,request_id),
  FOREIGN KEY(systemhaus_id,customer_id) REFERENCES customer(systemhaus_id,id),
  FOREIGN KEY(systemhaus_id,actor_id) REFERENCES app_user(systemhaus_id,id),
  FOREIGN KEY(operation_id) REFERENCES audit_event(id) DEFERRABLE INITIALLY DEFERRED,
  FOREIGN KEY(systemhaus_id,actor_id,request_id) REFERENCES operation(systemhaus_id,actor_id,request_id) DEFERRABLE INITIALLY DEFERRED,
  FOREIGN KEY(original_operation_id) REFERENCES inventory_compensation_operation_metadata(operation_id) DEFERRABLE INITIALLY DEFERRED,
  FOREIGN KEY(causal_operation_id) REFERENCES inventory_compensation_operation_metadata(operation_id) DEFERRABLE INITIALLY DEFERRED,
  FOREIGN KEY(consent_id) REFERENCES inventory_compensation_consent_use(consent_id) DEFERRABLE INITIALLY DEFERRED
);
CREATE INDEX inventory_compensation_metadata_scope ON inventory_compensation_operation_metadata(systemhaus_id,actor_id,customer_id,after_revision);

CREATE FUNCTION rc_comp_operation_metadata_checksum(m inventory_compensation_operation_metadata) RETURNS text
LANGUAGE sql IMMUTABLE PARALLEL SAFE SET search_path=pg_catalog AS $$
  SELECT encode(sha256(convert_to((to_jsonb(m)-'metadata_sha256')::text,'UTF8')),'hex')
$$;
CREATE FUNCTION rc_comp_operation_metadata_fill() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
BEGIN
  IF NEW.metadata_sha256 IS NULL THEN NEW.metadata_sha256=public.rc_comp_operation_metadata_checksum(NEW); END IF;
  RETURN NEW;
END $$;
CREATE TRIGGER inventory_compensation_metadata_fill BEFORE INSERT ON inventory_compensation_operation_metadata
FOR EACH ROW EXECUTE FUNCTION rc_comp_operation_metadata_fill();

CREATE FUNCTION rc_comp_operation_legacy_ids(v jsonb,p_max integer,p_unique boolean) RETURNS boolean
LANGUAGE plpgsql IMMUTABLE PARALLEL SAFE SET search_path=pg_catalog AS $$
BEGIN
  IF jsonb_typeof(v) IS DISTINCT FROM 'array' THEN RETURN false; END IF;
  IF jsonb_array_length(v)>p_max THEN RETURN false; END IF;
  IF EXISTS(SELECT 1 FROM jsonb_array_elements(v)x WHERE jsonb_typeof(x)<>'string'
      OR (x#>>'{}')!~'^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$'
      OR x#>>'{}'='00000000-0000-0000-0000-000000000000') THEN RETURN false; END IF;
  RETURN NOT p_unique OR jsonb_array_length(v)=(SELECT count(DISTINCT x) FROM jsonb_array_elements(v)x);
END $$;
CREATE FUNCTION rc_comp_operation_legacy_multiset_equal(a jsonb,b jsonb) RETURNS boolean
LANGUAGE sql IMMUTABLE PARALLEL SAFE SET search_path=pg_catalog AS $$
  SELECT NOT EXISTS((SELECT x FROM jsonb_array_elements(a)x EXCEPT ALL SELECT x FROM jsonb_array_elements(b)x)
    UNION ALL(SELECT x FROM jsonb_array_elements(b)x EXCEPT ALL SELECT x FROM jsonb_array_elements(a)x))
$$;
CREATE FUNCTION rc_comp_operation_legacy_undo_valid(m inventory_compensation_operation_metadata,receipt jsonb) RETURNS boolean
LANGUAGE plpgsql STABLE SET search_path=pg_catalog AS $$
DECLARE v jsonb=receipt->'result';original_result jsonb;kind text;
BEGIN
  IF m.mode<>'undo' OR m.digest_profile<>'inventory-request-v1-legacy-undo' OR m.causal_operation_id<>m.original_operation_id
    OR jsonb_typeof(v) IS DISTINCT FROM 'object' OR v->>'resourceId' IS DISTINCT FROM m.resource_id::text
    OR v->>'compensatedOperationId' IS DISTINCT FROM m.original_operation_id::text THEN RETURN false; END IF;
  SELECT o.result_json->'result' INTO original_result FROM public.audit_event a JOIN public.operation o
    ON o.systemhaus_id=a.systemhaus_id AND o.actor_id=a.actor_id AND o.request_id=a.request_id
    WHERE a.id=m.original_operation_id AND a.systemhaus_id=m.systemhaus_id AND a.actor_id=m.actor_id
      AND a.action='inventory.'||m.source_command AND a.resource_id=m.resource_id
      AND o.result_json->>'customerId'=m.customer_id::text AND o.result_json->>'operationId'=m.original_operation_id::text;
  IF jsonb_typeof(original_result) IS DISTINCT FROM 'object' THEN RETURN false; END IF;
  IF m.source_command='ports.update' THEN
    RETURN v ?& ARRAY['resourceId','changedIds','compensatedOperationId']
      AND v-ARRAY['resourceId','changedIds','compensatedOperationId']='{}'::jsonb
      AND public.rc_comp_operation_legacy_ids(v->'changedIds',256,true)
      AND v->'changedIds'<>'[]'::jsonb AND v->'changedIds'=original_result->'changedIds';
  ELSIF m.source_command<>'device.editPortGroups' THEN RETURN false;
  END IF;
  kind=v->>'compensationKind';
  IF kind='groupGrowth' THEN
    IF NOT(v ?& ARRAY['resourceId','compensationKind','removedPortIds','removedGroupIds','compensatedOperationId'])
      OR v-ARRAY['resourceId','compensationKind','removedPortIds','removedGroupIds','compensatedOperationId']<>'{}'::jsonb
      OR NOT public.rc_comp_operation_legacy_ids(v->'removedPortIds',256,true)
      OR NOT public.rc_comp_operation_legacy_ids(v->'removedGroupIds',32,true)
      OR NOT public.rc_comp_operation_legacy_ids(original_result->'createdIds',288,false)
      OR original_result->'removedIds' IS DISTINCT FROM '[]'::jsonb THEN RETURN false; END IF;
    RETURN (v->'removedPortIds')||(v->'removedGroupIds')<>'[]'::jsonb
      AND public.rc_comp_operation_legacy_multiset_equal((v->'removedPortIds')||(v->'removedGroupIds'),original_result->'createdIds');
  ELSIF kind='groupReduction' THEN
    IF NOT(v ?& ARRAY['resourceId','compensationKind','restoredPortIds','restoredGroupIds','restoredConnectionIds','compensatedOperationId'])
      OR v-ARRAY['resourceId','compensationKind','restoredPortIds','restoredGroupIds','restoredConnectionIds','compensatedOperationId']<>'{}'::jsonb
      OR NOT public.rc_comp_operation_legacy_ids(v->'restoredPortIds',256,true)
      OR NOT public.rc_comp_operation_legacy_ids(v->'restoredGroupIds',32,true)
      OR NOT public.rc_comp_operation_legacy_ids(v->'restoredConnectionIds',256,true)
      OR NOT public.rc_comp_operation_legacy_ids(original_result->'removedIds',256,true)
      OR original_result->'createdIds' IS DISTINCT FROM '[]'::jsonb THEN RETURN false; END IF;
    RETURN (v->'restoredPortIds')||(v->'restoredGroupIds')<>'[]'::jsonb
      AND public.rc_comp_operation_legacy_multiset_equal(v->'restoredPortIds',original_result->'removedIds');
  END IF;
  RETURN false;
END $$;

CREATE FUNCTION rc_comp_operation_metadata_base_valid(p_id uuid) RETURNS boolean
LANGUAGE sql STABLE SET search_path=pg_catalog AS $$
  SELECT EXISTS(SELECT 1 FROM public.inventory_compensation_operation_metadata m
    JOIN public.audit_event a ON a.id=m.operation_id AND a.systemhaus_id=m.systemhaus_id AND a.actor_id=m.actor_id AND a.request_id=m.request_id
    JOIN public.operation o ON o.systemhaus_id=m.systemhaus_id AND o.actor_id=m.actor_id AND o.request_id=m.request_id
    WHERE m.operation_id=p_id AND m.metadata_sha256=public.rc_comp_operation_metadata_checksum(m)
      AND a.resource_id=m.resource_id AND a.action='inventory.'||CASE m.mode WHEN 'original' THEN m.source_command WHEN 'undo' THEN 'operations.compensate' ELSE 'operations.redo' END
      AND a.before_json->>'customerId'=m.customer_id::text AND a.after_json->>'customerId'=m.customer_id::text
      AND a.before_json->'revision'=to_jsonb(m.before_revision) AND a.after_json->'revision'=to_jsonb(m.after_revision)
      AND o.request_hash=m.request_sha256 AND o.result_json->>'customerId'=m.customer_id::text
      AND o.result_json->>'requestId'=m.request_id::text AND o.result_json->>'operationId'=m.operation_id::text
      AND o.result_json->'revision'=to_jsonb(m.after_revision)
      AND(m.mode='original'
        OR(m.digest_profile='inventory-request-v1-legacy-undo' AND public.rc_comp_operation_legacy_undo_valid(m,o.result_json))
        OR(m.digest_profile='inventory-request-v2-consent' AND EXISTS(
          SELECT 1 FROM public.inventory_compensation_consent_use u JOIN public.inventory_compensation_consent c ON c.consent_id=u.consent_id
            JOIN public.inventory_compensation_preview p ON p.preview_id=c.preview_id
          WHERE u.consent_id=m.consent_id AND u.systemhaus_id=m.systemhaus_id AND u.customer_id=m.customer_id AND u.actor_id=m.actor_id
            AND u.operation_id=m.operation_id AND u.request_id=m.request_id AND u.request_sha256=m.request_sha256
            AND c.systemhaus_id=m.systemhaus_id AND c.customer_id=m.customer_id AND c.actor_id=m.actor_id
            AND p.systemhaus_id=m.systemhaus_id AND p.customer_id=m.customer_id AND p.actor_id=m.actor_id
            AND p.resource_id=m.resource_id AND p.original_operation_id=m.original_operation_id AND p.causal_operation_id=m.causal_operation_id
            AND p.direction=CASE m.mode WHEN 'undo' THEN 'undoV2' ELSE 'redoV2' END
            AND p.expected_revision=m.before_revision AND p.evidence_id=m.evidence_id AND p.evidence_root_sha256=m.evidence_root_sha256)))
  )
$$;

-- Bounded O + immediate causal lookup only. Never recurse through arbitrary
-- audit JSON or an unbounded history. Monotonic revisions prohibit cycles at
-- publication; append-only privilege protects the already checked references.
-- A historic consumed consent is NOT tested against current TTL/session/epoch:
-- replay authorizes through current permissions, not through an expired preview.
CREATE FUNCTION rc_comp_operation_metadata_valid(p_id uuid) RETURNS boolean
LANGUAGE sql STABLE SET search_path=pg_catalog AS $$
  SELECT EXISTS(SELECT 1 FROM public.inventory_compensation_operation_metadata m
    JOIN public.inventory_compensation_operation_metadata original ON original.operation_id=m.original_operation_id
    JOIN public.inventory_compensation_operation_metadata causal ON causal.operation_id=m.causal_operation_id
    WHERE m.operation_id=p_id AND public.rc_comp_operation_metadata_base_valid(m.operation_id)
      AND public.rc_comp_operation_metadata_base_valid(original.operation_id) AND public.rc_comp_operation_metadata_base_valid(causal.operation_id)
      AND original.mode='original' AND original.original_operation_id=original.operation_id AND original.causal_operation_id=original.operation_id
      AND ROW(original.systemhaus_id,original.customer_id,original.actor_id,original.resource_id,original.source_command,
        original.evidence_id,original.evidence_kind,original.evidence_root_sha256)
        IS NOT DISTINCT FROM ROW(m.systemhaus_id,m.customer_id,m.actor_id,m.resource_id,m.source_command,m.evidence_id,m.evidence_kind,m.evidence_root_sha256)
      AND ROW(causal.systemhaus_id,causal.customer_id,causal.actor_id,causal.resource_id,causal.source_command,
        causal.evidence_id,causal.evidence_kind,causal.evidence_root_sha256,causal.original_operation_id)
        IS NOT DISTINCT FROM ROW(m.systemhaus_id,m.customer_id,m.actor_id,m.resource_id,m.source_command,m.evidence_id,m.evidence_kind,m.evidence_root_sha256,m.original_operation_id)
      AND((m.mode='original' AND original.operation_id=m.operation_id AND causal.operation_id=m.operation_id)
        OR(m.mode='undo' AND causal.mode IN('original','redo') AND m.before_revision=causal.after_revision)
        OR(m.mode='redo' AND causal.mode='undo' AND m.before_revision=causal.after_revision))
  )
$$;
CREATE FUNCTION rc_comp_operation_metadata_commit_check() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
BEGIN
  IF NOT public.rc_comp_operation_metadata_valid(NEW.operation_id)
  THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_operation_metadata_invalid'; END IF;
  RETURN NEW;
END $$;
CREATE CONSTRAINT TRIGGER rc_comp_meta_commit
AFTER INSERT ON inventory_compensation_operation_metadata DEFERRABLE INITIALLY DEFERRED
FOR EACH ROW EXECUTE FUNCTION rc_comp_operation_metadata_commit_check();
