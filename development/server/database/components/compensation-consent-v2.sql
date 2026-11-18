-- I02 consent component, not registered in migrations or product endpoints.
-- Research 18.11.2026: contracts52/53/54 and existing CompensationEvidenceStore;
-- PostgreSQL17 functions-datetime (clock_timestamp, not transaction now),
-- explicit-locking (row locks survive until transaction end), ddl-constraints
-- (unique/FK constraints). https://www.postgresql.org/docs/17/functions-datetime.html
-- https://www.postgresql.org/docs/17/explicit-locking.html
-- https://www.postgresql.org/docs/17/ddl-constraints.html
-- Decision: caller-owned Npgsql transaction, immutable preview/ACK/use records;
-- no dependency, bearer credential, browser snapshot or client clock. Scope,
-- epoch and session binding are server-resolved inputs, never authorization.
-- SELECT FOR UPDATE itself requires UPDATE privileges. A narrow SECURITY DEFINER
-- function only locks a row of the supplied scope; the runtime receives EXECUTE
-- explicitly, never UPDATE/DELETE. It returns no metadata and grants no authority.
-- Runtime grant contract (owner/migrator, not executed by this component):
--   SELECT,INSERT on the three tables; EXECUTE on rc_comp_consent_lock's exact
--   signature. Its owner must remain the table owner, with public CREATE revoked.

CREATE FUNCTION rc_comp_consent_array_valid(v uuid[]) RETURNS boolean
LANGUAGE sql IMMUTABLE PARALLEL SAFE SET search_path=pg_catalog AS $$
  SELECT v IS NOT NULL AND cardinality(v)<=9216 AND coalesce(array_ndims(v),1)=1
    AND cardinality(v)=(SELECT count(DISTINCT id) FROM unnest(v)id
      WHERE id IS NOT NULL AND id<>'00000000-0000-0000-0000-000000000000'::uuid)
$$;

CREATE TABLE inventory_compensation_preview(
  preview_id uuid PRIMARY KEY CHECK(preview_id<>'00000000-0000-0000-0000-000000000000'),
  systemhaus_id uuid NOT NULL,
  customer_id uuid NOT NULL,
  actor_id uuid NOT NULL,
  resource_id uuid NOT NULL CHECK(resource_id<>'00000000-0000-0000-0000-000000000000'),
  original_operation_id uuid NOT NULL REFERENCES audit_event(id) DEFERRABLE INITIALLY DEFERRED,
  causal_operation_id uuid NOT NULL REFERENCES audit_event(id) DEFERRABLE INITIALLY DEFERRED,
  epoch uuid NOT NULL CHECK(epoch<>'00000000-0000-0000-0000-000000000000'),
  session_binding_sha256 text NOT NULL CHECK(session_binding_sha256~'^[0-9a-f]{64}$'),
  direction text NOT NULL CHECK(direction IN('undoV2','redoV2')),
  expected_revision bigint NOT NULL CHECK(expected_revision>=1 AND expected_revision<9223372036854775807),
  evidence_id uuid NOT NULL CHECK(evidence_id<>'00000000-0000-0000-0000-000000000000'),
  evidence_root_sha256 text NOT NULL CHECK(evidence_root_sha256~'^[0-9a-f]{64}$'),
  candidate_sha256 text NOT NULL CHECK(candidate_sha256~'^[0-9a-f]{64}$'),
  impact_sha256 text NOT NULL CHECK(impact_sha256~'^[0-9a-f]{64}$'),
  reserved_state_sha256 text NOT NULL CHECK(reserved_state_sha256~'^[0-9a-f]{64}$'),
  reserved_profile text NOT NULL DEFAULT 'group-array-v2' CHECK(reserved_profile IN('group-array-v2','native-uuid-stream-v1')),
  reserved_count bigint NOT NULL DEFAULT 0 CHECK(reserved_count>=0),
  reserved_port_ids uuid[] NOT NULL CHECK(rc_comp_consent_array_valid(reserved_port_ids)),
  issued_at timestamptz NOT NULL,
  expires_at timestamptz NOT NULL,
  CHECK(isfinite(issued_at) AND isfinite(expires_at) AND expires_at=issued_at+interval '300 seconds'),
  CHECK((reserved_profile='group-array-v2' AND reserved_count=cardinality(reserved_port_ids))
    OR (reserved_profile='native-uuid-stream-v1' AND cardinality(reserved_port_ids)=0)),
  FOREIGN KEY(systemhaus_id,customer_id) REFERENCES customer(systemhaus_id,id),
  FOREIGN KEY(systemhaus_id,actor_id) REFERENCES app_user(systemhaus_id,id)
);
CREATE INDEX inventory_compensation_preview_expiry ON inventory_compensation_preview(expires_at);
CREATE INDEX inventory_compensation_preview_actor ON inventory_compensation_preview(systemhaus_id,actor_id,customer_id,issued_at);

CREATE TABLE inventory_compensation_consent(
  consent_id uuid PRIMARY KEY CHECK(consent_id<>'00000000-0000-0000-0000-000000000000'),
  preview_id uuid NOT NULL UNIQUE REFERENCES inventory_compensation_preview(preview_id),
  systemhaus_id uuid NOT NULL,
  customer_id uuid NOT NULL,
  actor_id uuid NOT NULL,
  epoch uuid NOT NULL,
  session_binding_sha256 text NOT NULL CHECK(session_binding_sha256~'^[0-9a-f]{64}$'),
  reserved_profile text NOT NULL DEFAULT 'group-array-v2' CHECK(reserved_profile IN('group-array-v2','native-uuid-stream-v1')),
  reserved_count bigint NOT NULL DEFAULT 0 CHECK(reserved_count>=0),
  acknowledged_impact boolean NOT NULL CHECK(acknowledged_impact),
  acknowledged_reserved boolean NOT NULL,
  acknowledged_reserved_port_ids uuid[] NOT NULL CHECK(rc_comp_consent_array_valid(acknowledged_reserved_port_ids)),
  acknowledged_at timestamptz NOT NULL,
  expires_at timestamptz NOT NULL,
  CHECK(acknowledged_reserved=(reserved_count>0)),
  CHECK((reserved_profile='group-array-v2' AND reserved_count=cardinality(acknowledged_reserved_port_ids))
    OR (reserved_profile='native-uuid-stream-v1' AND cardinality(acknowledged_reserved_port_ids)=0)),
  CHECK(isfinite(acknowledged_at) AND isfinite(expires_at) AND acknowledged_at<expires_at),
  FOREIGN KEY(systemhaus_id,customer_id) REFERENCES customer(systemhaus_id,id),
  FOREIGN KEY(systemhaus_id,actor_id) REFERENCES app_user(systemhaus_id,id)
);

CREATE TABLE inventory_compensation_consent_use(
  consent_id uuid PRIMARY KEY REFERENCES inventory_compensation_consent(consent_id),
  systemhaus_id uuid NOT NULL,
  customer_id uuid NOT NULL,
  actor_id uuid NOT NULL,
  request_id uuid NOT NULL CHECK(request_id<>'00000000-0000-0000-0000-000000000000'),
  operation_id uuid NOT NULL REFERENCES audit_event(id) DEFERRABLE INITIALLY DEFERRED,
  request_sha256 text NOT NULL CHECK(request_sha256~'^[0-9a-f]{64}$'),
  used_at timestamptz NOT NULL DEFAULT clock_timestamp() CHECK(isfinite(used_at)),
  UNIQUE(systemhaus_id,actor_id,request_id),
  FOREIGN KEY(systemhaus_id,customer_id) REFERENCES customer(systemhaus_id,id),
  FOREIGN KEY(systemhaus_id,actor_id,request_id) REFERENCES operation(systemhaus_id,actor_id,request_id) DEFERRABLE INITIALLY DEFERRED
);

CREATE FUNCTION rc_comp_consent_lock(p_kind text,p_id uuid,p_house uuid,p_customer uuid,p_actor uuid,p_session text,p_epoch uuid)
RETURNS boolean LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog AS $$
BEGIN
  IF p_kind='preview' THEN
    PERFORM 1 FROM public.inventory_compensation_preview p
      WHERE p.preview_id=p_id AND p.systemhaus_id=p_house AND p.customer_id=p_customer
        AND p.actor_id=p_actor AND p.session_binding_sha256=p_session AND p.epoch=p_epoch FOR UPDATE;
  ELSIF p_kind='consent' THEN
    PERFORM 1 FROM public.inventory_compensation_consent c
      WHERE c.consent_id=p_id AND c.systemhaus_id=p_house AND c.customer_id=p_customer
        AND c.actor_id=p_actor AND c.session_binding_sha256=p_session AND c.epoch=p_epoch FOR UPDATE;
  ELSE RETURN false;
  END IF;
  RETURN FOUND;
END $$;
REVOKE ALL ON FUNCTION rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) FROM PUBLIC;

-- The native branch is intentionally PL/pgSQL/lazy: installations testing only
-- the group component need not install its separate native transport component.
CREATE FUNCTION rc_comp_consent_preview_prepare() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
BEGIN
  IF NEW.reserved_profile='group-array-v2' THEN
    NEW.reserved_count:=cardinality(NEW.reserved_port_ids);
  ELSIF NEW.reserved_profile='native-uuid-stream-v1' THEN
    IF NOT public.rc_comp_native_preview_valid(NEW.preview_id,NEW.reserved_count,NEW.candidate_sha256)
    THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_native_preview_invalid'; END IF;
  END IF;
  RETURN NEW;
END $$;
CREATE TRIGGER rc_comp_preview_prepare BEFORE INSERT ON inventory_compensation_preview
FOR EACH ROW EXECUTE FUNCTION rc_comp_consent_preview_prepare();

CREATE FUNCTION rc_comp_consent_reservations_valid(p_consent uuid) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
DECLARE c public.inventory_compensation_consent%ROWTYPE; p public.inventory_compensation_preview%ROWTYPE;
BEGIN
  SELECT * INTO c FROM public.inventory_compensation_consent WHERE consent_id=p_consent;
  IF NOT FOUND THEN RETURN false; END IF;
  SELECT * INTO p FROM public.inventory_compensation_preview WHERE preview_id=c.preview_id;
  IF NOT FOUND OR c.reserved_profile<>p.reserved_profile OR c.reserved_count<>p.reserved_count
    OR c.acknowledged_reserved<>(p.reserved_count>0) OR NOT c.acknowledged_impact THEN RETURN false; END IF;
  IF p.reserved_profile='group-array-v2' THEN
    RETURN p.reserved_count=cardinality(p.reserved_port_ids)
      AND c.acknowledged_reserved_port_ids IS NOT DISTINCT FROM p.reserved_port_ids;
  ELSIF p.reserved_profile='native-uuid-stream-v1' THEN
    RETURN cardinality(p.reserved_port_ids)=0 AND cardinality(c.acknowledged_reserved_port_ids)=0
      AND public.rc_comp_native_preview_valid(p.preview_id,p.reserved_count,p.candidate_sha256)
      AND public.rc_comp_native_ack_valid(p.preview_id,c.consent_id,p.reserved_count);
  END IF;
  RETURN false;
END $$;

-- Canonical scope/receipt checks complement, but never replace, the caller's
-- current capability, session, aggregate revision and candidate validations.
CREATE FUNCTION rc_comp_consent_preview_source_check() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
BEGIN
  IF NOT EXISTS(SELECT 1 FROM public.audit_event a JOIN public.operation o
      ON o.systemhaus_id=a.systemhaus_id AND o.actor_id=a.actor_id AND o.request_id=a.request_id
    WHERE a.id=NEW.original_operation_id AND a.systemhaus_id=NEW.systemhaus_id AND a.actor_id=NEW.actor_id
      AND a.resource_id=NEW.resource_id AND a.before_json->>'customerId'=NEW.customer_id::text
      AND a.after_json->>'customerId'=NEW.customer_id::text AND o.result_json->>'customerId'=NEW.customer_id::text
      AND o.result_json->>'requestId'=a.request_id::text AND o.result_json->>'operationId'=a.id::text)
    OR NOT EXISTS(SELECT 1 FROM public.audit_event a JOIN public.operation o
      ON o.systemhaus_id=a.systemhaus_id AND o.actor_id=a.actor_id AND o.request_id=a.request_id
    WHERE a.id=NEW.causal_operation_id AND a.systemhaus_id=NEW.systemhaus_id AND a.actor_id=NEW.actor_id
      AND a.resource_id=NEW.resource_id AND a.before_json->>'customerId'=NEW.customer_id::text
      AND a.after_json->>'customerId'=NEW.customer_id::text AND o.result_json->>'customerId'=NEW.customer_id::text
      AND o.result_json->>'requestId'=a.request_id::text AND o.result_json->>'operationId'=a.id::text
      AND a.after_json->'revision'=to_jsonb(NEW.expected_revision) AND o.result_json->'revision'=to_jsonb(NEW.expected_revision))
  THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_consent_source_invalid'; END IF;
  RETURN NEW;
END $$;
CREATE CONSTRAINT TRIGGER inventory_compensation_preview_source
AFTER INSERT ON inventory_compensation_preview DEFERRABLE INITIALLY DEFERRED
FOR EACH ROW EXECUTE FUNCTION rc_comp_consent_preview_source_check();

CREATE FUNCTION rc_comp_consent_ack_check() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
DECLARE p public.inventory_compensation_preview%ROWTYPE;
BEGIN
  IF NEW.reserved_profile='group-array-v2' THEN
    NEW.reserved_count:=cardinality(NEW.acknowledged_reserved_port_ids);
  END IF;
  SELECT * INTO p FROM public.inventory_compensation_preview WHERE preview_id=NEW.preview_id;
  IF NOT FOUND THEN RETURN NEW; END IF; -- Its FK reports a missing preview.
  IF ROW(NEW.systemhaus_id,NEW.customer_id,NEW.actor_id,NEW.epoch,NEW.session_binding_sha256,NEW.expires_at,NEW.reserved_profile,NEW.reserved_count)
      IS DISTINCT FROM ROW(p.systemhaus_id,p.customer_id,p.actor_id,p.epoch,p.session_binding_sha256,p.expires_at,p.reserved_profile,p.reserved_count)
    OR NEW.acknowledged_reserved_port_ids IS DISTINCT FROM p.reserved_port_ids
    OR NEW.acknowledged_at<p.issued_at OR clock_timestamp()>=p.expires_at
  THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_consent_ack_invalid'; END IF;
  IF p.reserved_profile='native-uuid-stream-v1' THEN
    IF NOT public.rc_comp_native_preview_valid(p.preview_id,p.reserved_count,p.candidate_sha256)
      OR NOT public.rc_comp_native_ack_valid(p.preview_id,NEW.consent_id,p.reserved_count)
    THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_native_ack_invalid'; END IF;
  END IF;
  IF clock_timestamp()>=p.expires_at
  THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_consent_ack_expired'; END IF;
  RETURN NEW;
END $$;
CREATE TRIGGER inventory_compensation_consent_ack BEFORE INSERT ON inventory_compensation_consent
FOR EACH ROW EXECUTE FUNCTION rc_comp_consent_ack_check();

CREATE FUNCTION rc_comp_consent_use_check() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
DECLARE c public.inventory_compensation_consent%ROWTYPE;
BEGIN
  SELECT * INTO c FROM public.inventory_compensation_consent WHERE consent_id=NEW.consent_id;
  IF NOT FOUND THEN RETURN NEW; END IF;
  IF ROW(NEW.systemhaus_id,NEW.customer_id,NEW.actor_id) IS DISTINCT FROM ROW(c.systemhaus_id,c.customer_id,c.actor_id)
    OR NEW.used_at<c.acknowledged_at OR NEW.used_at>=c.expires_at OR clock_timestamp()>=c.expires_at
    OR NOT public.rc_comp_consent_reservations_valid(c.consent_id)
  THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_consent_use_invalid'; END IF;
  IF clock_timestamp()>=c.expires_at
  THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_consent_use_expired'; END IF;
  RETURN NEW;
END $$;
CREATE TRIGGER inventory_compensation_consent_use_check BEFORE INSERT ON inventory_compensation_consent_use
FOR EACH ROW EXECUTE FUNCTION rc_comp_consent_use_check();

CREATE FUNCTION rc_comp_consent_receipt_check() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
BEGIN
  -- Missing parents are diagnosed by their deferred FKs, not replaced by a
  -- CHECK classification. Present but inconsistent parents are a CHECK failure.
  IF NOT EXISTS(SELECT 1 FROM public.operation WHERE systemhaus_id=NEW.systemhaus_id AND actor_id=NEW.actor_id AND request_id=NEW.request_id)
    OR NOT EXISTS(SELECT 1 FROM public.audit_event WHERE id=NEW.operation_id) THEN RETURN NEW; END IF;
  IF NOT EXISTS(SELECT 1 FROM public.operation o JOIN public.audit_event a
      ON a.systemhaus_id=o.systemhaus_id AND a.actor_id=o.actor_id AND a.request_id=o.request_id
      JOIN public.inventory_compensation_consent c ON c.consent_id=NEW.consent_id
      JOIN public.inventory_compensation_preview p ON p.preview_id=c.preview_id
    WHERE o.systemhaus_id=NEW.systemhaus_id AND o.actor_id=NEW.actor_id AND o.request_id=NEW.request_id
      AND o.request_hash=NEW.request_sha256 AND a.id=NEW.operation_id AND a.resource_id=p.resource_id
      AND o.result_json->>'customerId'=NEW.customer_id::text AND o.result_json->>'operationId'=NEW.operation_id::text
      AND o.result_json->>'requestId'=NEW.request_id::text AND o.result_json->'revision'=to_jsonb(p.expected_revision+1)
      AND a.before_json->>'customerId'=NEW.customer_id::text AND a.after_json->>'customerId'=NEW.customer_id::text
      AND a.before_json->'revision'=to_jsonb(p.expected_revision) AND a.after_json->'revision'=to_jsonb(p.expected_revision+1))
  THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_consent_receipt_invalid'; END IF;
  RETURN NEW;
END $$;
CREATE CONSTRAINT TRIGGER inventory_compensation_consent_receipt
AFTER INSERT ON inventory_compensation_consent_use DEFERRABLE INITIALLY DEFERRED
FOR EACH ROW EXECUTE FUNCTION rc_comp_consent_receipt_check();
