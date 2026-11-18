-- I02 native reservation transport, additive explicit profile; not group expansion.
-- Research: reuse approved consent protocol/PG17 locks/constraints and integration
-- plan's native transmission addendum. Group9216/524288 remains its own profile.
-- Native N derives from trusted server SQL candidate rows. No browser count, digest
-- as blanket acknowledgement, global Guid[] or global HashSet is authoritative.
-- https://www.postgresql.org/docs/17/ddl-constraints.html
-- Headers seal previously staged rows. Deferred FKs permit staging before the
-- immutable header without granting UPDATE/DELETE. Per-set transaction locks
-- serialize insertion and sealing, including direct runtime INSERTs. Native N
-- has no group9216 cap: counts and exact comparisons remain SQL bigint/sets.
CREATE TABLE inventory_compensation_native_preview(
  preview_id uuid PRIMARY KEY REFERENCES inventory_compensation_preview(preview_id) DEFERRABLE INITIALLY DEFERRED,
  reserved_count bigint NOT NULL CHECK(reserved_count>=0),
  candidate_sha256 text NOT NULL CHECK(candidate_sha256~'^[0-9a-f]{64}$')
);
CREATE TABLE inventory_compensation_native_reserved(
  preview_id uuid NOT NULL REFERENCES inventory_compensation_native_preview(preview_id) DEFERRABLE INITIALLY DEFERRED,
  port_id uuid NOT NULL CHECK(port_id<>'00000000-0000-0000-0000-000000000000'),
  PRIMARY KEY(preview_id,port_id)
);
CREATE TABLE inventory_compensation_native_ack(
  consent_id uuid NOT NULL REFERENCES inventory_compensation_consent(consent_id) DEFERRABLE INITIALLY DEFERRED,
  preview_id uuid NOT NULL,
  port_id uuid NOT NULL,
  PRIMARY KEY(consent_id,port_id),
  FOREIGN KEY(preview_id,port_id) REFERENCES inventory_compensation_native_reserved(preview_id,port_id) DEFERRABLE INITIALLY DEFERRED
);

CREATE FUNCTION rc_comp_native_reserved_open() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
BEGIN
  PERFORM pg_advisory_xact_lock(hashtextextended('RackClick/consent/native/preview/'||NEW.preview_id::text,0));
  IF EXISTS(SELECT 1 FROM public.inventory_compensation_native_preview WHERE preview_id=NEW.preview_id)
    OR EXISTS(SELECT 1 FROM public.inventory_compensation_preview WHERE preview_id=NEW.preview_id)
  THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_native_set_sealed'; END IF;
  RETURN NEW;
END $$;
CREATE TRIGGER rc_comp_native_reserved_open BEFORE INSERT ON inventory_compensation_native_reserved
FOR EACH ROW EXECUTE FUNCTION rc_comp_native_reserved_open();

CREATE FUNCTION rc_comp_native_preview_seal() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
BEGIN
  PERFORM pg_advisory_xact_lock(hashtextextended('RackClick/consent/native/preview/'||NEW.preview_id::text,0));
  IF EXISTS(SELECT 1 FROM public.inventory_compensation_preview WHERE preview_id=NEW.preview_id)
    OR NEW.reserved_count<>(SELECT count(*) FROM public.inventory_compensation_native_reserved WHERE preview_id=NEW.preview_id)
  THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_native_set_invalid'; END IF;
  RETURN NEW;
END $$;
CREATE TRIGGER rc_comp_native_preview_seal BEFORE INSERT ON inventory_compensation_native_preview
FOR EACH ROW EXECUTE FUNCTION rc_comp_native_preview_seal();

CREATE FUNCTION rc_comp_native_preview_valid(p_preview uuid,p_count bigint,p_candidate text) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
BEGIN
  PERFORM pg_advisory_xact_lock(hashtextextended('RackClick/consent/native/preview/'||p_preview::text,0));
  RETURN EXISTS(SELECT 1 FROM public.inventory_compensation_native_preview p
    WHERE p.preview_id=p_preview AND p.reserved_count=p_count AND p.candidate_sha256=p_candidate)
    AND p_count=(SELECT count(*) FROM public.inventory_compensation_native_reserved WHERE preview_id=p_preview);
END $$;

CREATE FUNCTION rc_comp_native_ack_open() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
BEGIN
  PERFORM pg_advisory_xact_lock(hashtextextended('RackClick/consent/native/ack/'||NEW.consent_id::text,0));
  IF EXISTS(SELECT 1 FROM public.inventory_compensation_consent WHERE consent_id=NEW.consent_id)
  THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_native_ack_sealed'; END IF;
  -- Reject extras immediately, before a deferred FK can escape the caller's
  -- acknowledgement savepoint. The FK remains as an independent commit guard.
  IF NOT EXISTS(SELECT 1 FROM public.inventory_compensation_native_reserved
    WHERE preview_id=NEW.preview_id AND port_id=NEW.port_id)
  THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_native_ack_extra'; END IF;
  RETURN NEW;
END $$;
CREATE TRIGGER rc_comp_native_ack_open BEFORE INSERT ON inventory_compensation_native_ack
FOR EACH ROW EXECUTE FUNCTION rc_comp_native_ack_open();

CREATE FUNCTION rc_comp_native_ack_valid(p_preview uuid,p_consent uuid,p_count bigint) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
BEGIN
  PERFORM pg_advisory_xact_lock(hashtextextended('RackClick/consent/native/ack/'||p_consent::text,0));
  RETURN p_count=(SELECT count(*) FROM public.inventory_compensation_native_ack WHERE consent_id=p_consent)
    AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_native_ack
      WHERE consent_id=p_consent AND preview_id<>p_preview)
    AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_native_reserved r
      WHERE r.preview_id=p_preview AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_native_ack a
        WHERE a.consent_id=p_consent AND a.preview_id=p_preview AND a.port_id=r.port_id))
    AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_native_ack a
      WHERE a.consent_id=p_consent AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_native_reserved r
        WHERE r.preview_id=p_preview AND r.port_id=a.port_id));
END $$;

-- A native-preview header must eventually be paired with the matching base
-- header, even for callers bypassing the C# convenience API.
CREATE FUNCTION rc_comp_native_preview_complete() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
BEGIN
  IF NOT EXISTS(SELECT 1 FROM public.inventory_compensation_preview p
    WHERE p.preview_id=NEW.preview_id AND p.reserved_profile='native-uuid-stream-v1'
      AND p.reserved_count=NEW.reserved_count AND p.candidate_sha256=NEW.candidate_sha256)
  THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_native_header_invalid'; END IF;
  RETURN NEW;
END $$;
CREATE CONSTRAINT TRIGGER rc_comp_native_preview_complete AFTER INSERT ON inventory_compensation_native_preview
DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION rc_comp_native_preview_complete();

CREATE FUNCTION rc_comp_native_ack_parent() RETURNS trigger
LANGUAGE plpgsql SET search_path=pg_catalog AS $$
BEGIN
  IF NOT EXISTS(SELECT 1 FROM public.inventory_compensation_consent c
    WHERE c.consent_id=NEW.consent_id AND c.preview_id=NEW.preview_id
      AND c.reserved_profile='native-uuid-stream-v1')
  THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_native_ack_parent_invalid'; END IF;
  RETURN NEW;
END $$;
CREATE CONSTRAINT TRIGGER rc_comp_native_ack_parent AFTER INSERT ON inventory_compensation_native_ack
DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION rc_comp_native_ack_parent();
