-- Private isolated lab fixture only. Invoker-rights fault injection, never product DDL.
CREATE FUNCTION review_i0204_fail_manifest() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
 IF current_setting('review.fail_manifest',true)='on' THEN
  RAISE EXCEPTION USING ERRCODE='P0001',MESSAGE='synthetic review publish failure';
 END IF;
 RETURN NEW;
END;
$$;
CREATE TRIGGER review_i0204_publish_fault BEFORE INSERT ON inventory_compensation_evidence_manifest
 FOR EACH ROW EXECUTE FUNCTION review_i0204_fail_manifest();
CREATE FUNCTION review_i0204_mutate_part() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
 IF current_setting('review.mutate_part',true)='on' THEN
  NEW.data=set_byte(NEW.data,0,123);
  NEW.part_sha256=encode(sha256(NEW.data),'hex');
 END IF;
 RETURN NEW;
END;
$$;
CREATE TRIGGER review_i0204_bytes_fault BEFORE INSERT ON inventory_compensation_evidence_part
 FOR EACH ROW EXECUTE FUNCTION review_i0204_mutate_part();
