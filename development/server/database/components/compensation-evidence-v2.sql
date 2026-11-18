-- Component under test, NOT registered by SchemaMigrations or included in an installer.
-- Apply as migration owner in a NEW laboratory; application role gets SELECT/INSERT only.
-- Transport integrity/completeness of one section is not row-semantic validity or authorization.
CREATE TABLE inventory_compensation_evidence_manifest(
 evidence_id uuid NOT NULL, section text NOT NULL,
 systemhaus_id uuid NOT NULL, customer_id uuid NOT NULL, actor_id uuid NOT NULL,
 source_operation_id uuid NOT NULL, source_request_id uuid NOT NULL,
 context_json jsonb NOT NULL CHECK(jsonb_typeof(context_json)='object'),
 byte_length bigint NOT NULL CHECK(byte_length>0),
 part_count integer NOT NULL CHECK(part_count>0),
 root_sha256 text NOT NULL CHECK(root_sha256 ~ '^[0-9a-f]{64}$'),
 PRIMARY KEY(evidence_id,section),
 CHECK(byte_length>=part_count AND byte_length<=part_count::bigint*65536),
 CHECK(section IN ('beforeGroups','afterGroups','beforePorts','afterPorts','beforeConnections','afterConnections',
   'beforeConnectionEndpoints','afterConnectionEndpoints','deviceAnchor','externalPortAnchors','externalGroupAnchors','externalDeviceAnchors')),
 CONSTRAINT compensation_evidence_source_request_fk FOREIGN KEY(systemhaus_id,actor_id,source_request_id)
   REFERENCES operation(systemhaus_id,actor_id,request_id) DEFERRABLE INITIALLY DEFERRED,
 CONSTRAINT compensation_evidence_source_operation_fk FOREIGN KEY(source_operation_id)
   REFERENCES audit_event(id) DEFERRABLE INITIALLY DEFERRED
);
CREATE TABLE inventory_compensation_evidence_part(
 evidence_id uuid NOT NULL, section text NOT NULL, part_index integer NOT NULL CHECK(part_index>=0),
 data bytea NOT NULL CHECK(octet_length(data) BETWEEN 1 AND 65536),
 part_sha256 text NOT NULL CHECK(part_sha256 ~ '^[0-9a-f]{64}$' AND part_sha256=encode(sha256(data),'hex')),
 PRIMARY KEY(evidence_id,section,part_index),
 CONSTRAINT compensation_evidence_manifest_fk FOREIGN KEY(evidence_id,section)
   REFERENCES inventory_compensation_evidence_manifest(evidence_id,section) DEFERRABLE INITIALLY DEFERRED
);

-- Invoker rights; no SECURITY DEFINER, extension, external I/O, or dynamic SQL.
-- Deferred so the producer can append parts first and publish the final manifest last.
CREATE FUNCTION inventory_compensation_evidence_check_complete() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE m inventory_compensation_evidence_manifest%ROWTYPE;
        n bigint; size bigint; first_index integer; last_index integer;
BEGIN
 SELECT * INTO m FROM inventory_compensation_evidence_manifest
   WHERE evidence_id=NEW.evidence_id AND section=NEW.section;
 IF NOT FOUND THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_evidence_incomplete';
 END IF;
 SELECT count(*),coalesce(sum(octet_length(data)),0),min(part_index),max(part_index)
   INTO n,size,first_index,last_index FROM inventory_compensation_evidence_part
   WHERE evidence_id=NEW.evidence_id AND section=NEW.section;
 IF n<>m.part_count OR size<>m.byte_length OR first_index<>0 OR last_index<>m.part_count-1 THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='compensation_evidence_incomplete';
 END IF;
 RETURN NULL;
END;
$$;
CREATE CONSTRAINT TRIGGER compensation_evidence_manifest_complete
 AFTER INSERT ON inventory_compensation_evidence_manifest DEFERRABLE INITIALLY DEFERRED
 FOR EACH ROW EXECUTE FUNCTION inventory_compensation_evidence_check_complete();
CREATE CONSTRAINT TRIGGER compensation_evidence_parts_complete
 AFTER INSERT ON inventory_compensation_evidence_part DEFERRABLE INITIALLY DEFERRED
 FOR EACH ROW EXECUTE FUNCTION inventory_compensation_evidence_check_complete();
