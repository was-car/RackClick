-- Native journal frame component; NOT migration49 or an installer change.
-- Requires compensation-evidence-v2, group-rows-v2 and row-journal-v2.
-- Owner-only DDL: expand exactly the explicit section CHECK(s), retaining all
-- other constraints and old transport metadata objects accepted by the base.
DO $$
DECLARE target regclass; section_att smallint; n bigint; constraint_name text;
BEGIN
 FOREACH target IN ARRAY ARRAY['public.inventory_compensation_evidence_manifest'::regclass,
                              'public.inventory_compensation_evidence_part'::regclass] LOOP
   SELECT attnum INTO section_att FROM pg_catalog.pg_attribute WHERE attrelid=target AND attname='section' AND NOT attisdropped;
   SELECT count(*),min(conname::text) INTO n,constraint_name FROM pg_catalog.pg_constraint
     WHERE conrelid=target AND contype='c' AND conkey=ARRAY[section_att];
   IF (target='public.inventory_compensation_evidence_manifest'::regclass AND n<>1) OR n>1 THEN
     RAISE EXCEPTION USING ERRCODE='55000',MESSAGE='journal_transport_section_constraint_unexpected';
   END IF;
   IF n=1 THEN
     -- Identifiers come only from these two fixed relations and their sole
     -- direct section CHECK in pg_catalog, never from runtime/user values.
     EXECUTE format('ALTER TABLE %s DROP CONSTRAINT %I',target,constraint_name);
     EXECUTE format($ddl$ALTER TABLE %s ADD CONSTRAINT %I CHECK(
       section IN ('beforeGroups','afterGroups','beforePorts','afterPorts','beforeConnections','afterConnections',
         'beforeConnectionEndpoints','afterConnectionEndpoints','deviceAnchor','externalPortAnchors','externalGroupAnchors','externalDeviceAnchors')
       OR section ~ '^(before|after|beforeAnchor|afterAnchor)\.inventory_(site|building|room|rack|device|port_group|port|connection|connection_endpoint)$')$ddl$,
       target,CASE WHEN target='public.inventory_compensation_evidence_manifest'::regclass THEN 'cjr_manifest_section_ck' ELSE 'cjr_part_section_ck' END);
   END IF;
 END LOOP;
END;
$$;
ALTER TABLE inventory_compensation_evidence_manifest ADD CONSTRAINT cjr_manifest_profile_ck CHECK(
 (section IN ('beforeGroups','afterGroups','beforePorts','afterPorts','beforeConnections','afterConnections',
   'beforeConnectionEndpoints','afterConnectionEndpoints','deviceAnchor','externalPortAnchors','externalGroupAnchors','externalDeviceAnchors')
   AND context_json->>'rowSchemaProfile' IS DISTINCT FROM 'inventory48-journal-v2')
 OR (section ~ '^(before|after|beforeAnchor|afterAnchor)\.inventory_(site|building|room|rack|device|port_group|port|connection|connection_endpoint)$'
   AND (context_json->>'rowSchemaProfile'='inventory48-journal-v2') IS TRUE));

CREATE TABLE inventory_compensation_journal_rows_document (
 evidence_id uuid CONSTRAINT cjr_doc_pk PRIMARY KEY,
 source_operation_id uuid NOT NULL,
 systemhaus_id uuid NOT NULL, customer_id uuid NOT NULL, actor_id uuid NOT NULL, source_request_id uuid NOT NULL,
 resource_id uuid NOT NULL, source_command text NOT NULL,
 before_revision bigint NOT NULL, after_revision bigint NOT NULL,
 source_result_sha256 text NOT NULL,
 format_version integer NOT NULL DEFAULT 2 CONSTRAINT cjr_doc_version_ck CHECK(format_version=2),
 row_schema_profile text NOT NULL CONSTRAINT cjr_doc_profile_ck CHECK(row_schema_profile='inventory48-journal-v2'),
 root_sha256 text NOT NULL CONSTRAINT cjr_doc_root_ck CHECK(root_sha256 ~ '^[0-9a-f]{64}$'),
 capture_xid xid8 NOT NULL DEFAULT pg_current_xact_id(),
 CONSTRAINT cjr_doc_identity_ck CHECK(evidence_id=source_operation_id),
 CONSTRAINT cjr_doc_revisions_ck CHECK(before_revision>=1 AND before_revision<9223372036854775807 AND after_revision=before_revision+1),
 CONSTRAINT cjr_doc_result_ck CHECK(source_result_sha256 ~ '^[0-9a-f]{64}$'),
 CONSTRAINT cjr_doc_source_fk FOREIGN KEY(source_operation_id) REFERENCES inventory_compensation_journal_document(operation_id) DEFERRABLE INITIALLY DEFERRED,
 CONSTRAINT cjr_doc_customer_fk FOREIGN KEY(systemhaus_id,customer_id) REFERENCES customer(systemhaus_id,id) DEFERRABLE INITIALLY DEFERRED
);
CREATE TABLE inventory_compensation_journal_rows_row (
 evidence_id uuid NOT NULL,
 phase text NOT NULL CONSTRAINT cjr_row_phase_ck CHECK(phase IN ('before','after','beforeAnchor','afterAnchor')),
 table_name text NOT NULL CONSTRAINT cjr_row_table_ck CHECK(table_name IN ('inventory_site','inventory_building','inventory_room','inventory_rack',
   'inventory_device','inventory_port_group','inventory_port','inventory_connection','inventory_connection_endpoint')),
 section text GENERATED ALWAYS AS (phase||'.'||table_name) STORED,
 row_index bigint NOT NULL CONSTRAINT cjr_row_index_ck CHECK(row_index>=0), row_id uuid NOT NULL, row_ordinal smallint NOT NULL,
 row_data jsonb NOT NULL CONSTRAINT cjr_row_object_ck CHECK(jsonb_typeof(row_data)='object'),
 byte_length bigint NOT NULL CONSTRAINT cjr_row_bytes_ck CHECK(byte_length>0),
 part_count integer NOT NULL CONSTRAINT cjr_row_parts_ck CHECK(part_count>0),
 CONSTRAINT cjr_row_pk PRIMARY KEY(evidence_id,phase,table_name,row_index),
 CONSTRAINT cjr_row_key_uq UNIQUE(evidence_id,phase,table_name,row_id,row_ordinal),
 CONSTRAINT cjr_row_document_fk FOREIGN KEY(evidence_id) REFERENCES inventory_compensation_journal_rows_document(evidence_id) DEFERRABLE INITIALLY DEFERRED,
 CONSTRAINT cjr_row_manifest_fk FOREIGN KEY(evidence_id,section) REFERENCES inventory_compensation_evidence_manifest(evidence_id,section) DEFERRABLE INITIALLY DEFERRED
);
CREATE TABLE inventory_compensation_journal_rows_part (
 evidence_id uuid NOT NULL, phase text NOT NULL, table_name text NOT NULL,
 row_index bigint NOT NULL CONSTRAINT cjr_part_rowindex_ck CHECK(row_index>=0),
 part_index integer NOT NULL CONSTRAINT cjr_part_index_ck CHECK(part_index>=0),
 data bytea NOT NULL CONSTRAINT cjr_part_bytes_ck CHECK(octet_length(data) BETWEEN 1 AND 65536),
 CONSTRAINT cjr_part_pk PRIMARY KEY(evidence_id,phase,table_name,row_index,part_index),
 CONSTRAINT cjr_part_row_fk FOREIGN KEY(evidence_id,phase,table_name,row_index)
   REFERENCES inventory_compensation_journal_rows_row(evidence_id,phase,table_name,row_index) DEFERRABLE INITIALLY DEFERRED
);
CREATE TABLE inventory_compensation_journal_rows_validation (
 evidence_id uuid NOT NULL, validation_xid xid8 NOT NULL DEFAULT pg_current_xact_id(),
 CONSTRAINT cjr_validation_pk PRIMARY KEY(evidence_id,validation_xid),
 CONSTRAINT cjr_validation_xid_ck CHECK(validation_xid=pg_current_xact_id()),
 CONSTRAINT cjr_validation_doc_fk FOREIGN KEY(evidence_id) REFERENCES inventory_compensation_journal_rows_document(evidence_id) DEFERRABLE INITIALLY DEFERRED
);

-- A row is always a server-owned SELECT/reducer value, never browser evidence.
CREATE FUNCTION rc_comp_journal_rows_append(operation uuid,phase text,table_name text,row_index bigint,data jsonb)
RETURNS void LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE requested_phase ALIAS FOR $2; requested_table ALIAS FOR $3; requested_index ALIAS FOR $4;
        j public.inventory_compensation_journal_document%ROWTYPE;
        key_id uuid; key_ordinal smallint; bytes bytea; size bigint; count_parts integer; i integer;
BEGIN
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_document WHERE evidence_id=operation) THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_rows_already_published';
 END IF;
 SELECT * INTO j FROM public.inventory_compensation_journal_document WHERE operation_id=operation;
 IF NOT FOUND OR j.capture_xid IS DISTINCT FROM pg_current_xact_id() THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_rows_source_transaction_invalid';
 END IF;
 IF requested_phase NOT IN ('before','after','beforeAnchor','afterAnchor')
    OR requested_phase IS NULL OR requested_table IS NULL OR requested_index IS NULL OR requested_index<0
    OR NOT public.rc_comp_journal_row_valid(requested_table,data,j.systemhaus_id,j.customer_id) THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_rows_row_invalid';
 END IF;
 IF requested_table='inventory_connection_endpoint' THEN
   key_id:=(data->>'connection_id')::uuid; key_ordinal:=(data->>'ordinal')::smallint;
 ELSE key_id:=(data->>'id')::uuid; key_ordinal:=-1; END IF;
 -- One canonical conversion for this row; slicing never repeats serialization.
 bytes:=convert_to(data::text,'UTF8'); size:=octet_length(bytes); count_parts:=((size+65535)/65536)::integer;
 INSERT INTO public.inventory_compensation_journal_rows_row
   (evidence_id,phase,table_name,row_index,row_id,row_ordinal,row_data,byte_length,part_count)
 VALUES(operation,requested_phase,requested_table,requested_index,key_id,key_ordinal,data,size,count_parts);
 FOR i IN 0..count_parts-1 LOOP
   INSERT INTO public.inventory_compensation_journal_rows_part(evidence_id,phase,table_name,row_index,part_index,data)
     VALUES(operation,requested_phase,requested_table,requested_index,i,substring(bytes,i*65536+1,65536));
 END LOOP;
 RETURN;
END;
$$;
CREATE FUNCTION rc_comp_journal_capture_rows(operation uuid) RETURNS bigint
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE table_names constant text[]:=ARRAY['inventory_site','inventory_building','inventory_room','inventory_rack','inventory_device',
          'inventory_port_group','inventory_port','inventory_connection','inventory_connection_endpoint'];
        before_counts bigint[]:=array_fill(0::bigint,ARRAY[9]); after_counts bigint[]:=array_fill(0::bigint,ARRAY[9]);
        r record; table_index integer; total bigint:=0; source_capture_xid xid8;
BEGIN
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_document WHERE evidence_id=operation) THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_rows_already_published';
 END IF;
 SELECT capture_xid INTO source_capture_xid FROM public.inventory_compensation_journal_document WHERE operation_id=operation;
 IF NOT FOUND OR source_capture_xid IS DISTINCT FROM pg_current_xact_id() THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_rows_source_transaction_invalid';
 END IF;
 -- Exactly one reducer result scan. Per-table counters are metadata only.
 FOR r IN SELECT reduced.* FROM public.rc_comp_journal_reduced(operation) reduced
   ORDER BY reduced.table_name,reduced.row_id,reduced.row_ordinal LOOP
   table_index:=array_position(table_names,r.table_name);
   IF table_index IS NULL THEN RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_rows_table_invalid'; END IF;
   IF r.first_old IS NOT NULL THEN
     PERFORM public.rc_comp_journal_rows_append(operation,'before',r.table_name,before_counts[table_index],r.first_old);
     before_counts[table_index]:=before_counts[table_index]+1; total:=total+1;
   END IF;
   IF r.last_new IS NOT NULL THEN
     PERFORM public.rc_comp_journal_rows_append(operation,'after',r.table_name,after_counts[table_index],r.last_new);
     after_counts[table_index]:=after_counts[table_index]+1; total:=total+1;
   END IF;
 END LOOP;
 RETURN total;
END;
$$;
CREATE FUNCTION rc_comp_journal_rows_source_valid(operation uuid) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE j public.inventory_compensation_journal_document%ROWTYPE; r public.inventory_compensation_journal_rows_row%ROWTYPE;
        s record; reduced record; bytes bytea; size bigint; n bigint; part_bytes bigint;
        first_index integer; last_index integer; expected_before bigint:=0; expected_after bigint:=0;
BEGIN
 SELECT * INTO j FROM public.inventory_compensation_journal_document WHERE operation_id=operation;
 IF NOT FOUND OR NOT public.rc_comp_journal_storage_valid(operation) THEN RETURN false; END IF;
 FOR s IN SELECT source.phase,source.table_name,count(*) AS n,min(source.row_index) AS first_index,max(source.row_index) AS last_index
   FROM public.inventory_compensation_journal_rows_row source WHERE source.evidence_id=operation GROUP BY source.phase,source.table_name LOOP
   IF s.first_index<>0 OR s.last_index<>s.n-1 THEN RETURN false; END IF;
 END LOOP;
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_part p
   WHERE p.evidence_id=operation AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row source
     WHERE source.evidence_id=p.evidence_id AND source.phase=p.phase AND source.table_name=p.table_name AND source.row_index=p.row_index))
 THEN RETURN false; END IF;
 FOR r IN SELECT source.* FROM public.inventory_compensation_journal_rows_row source WHERE source.evidence_id=operation LOOP
   IF NOT public.rc_comp_journal_row_valid(r.table_name,r.row_data,j.systemhaus_id,j.customer_id) THEN RETURN false; END IF;
   IF r.table_name='inventory_connection_endpoint' THEN
     IF r.row_id IS DISTINCT FROM (r.row_data->>'connection_id')::uuid
        OR r.row_ordinal IS DISTINCT FROM (r.row_data->>'ordinal')::smallint THEN RETURN false; END IF;
   ELSE
     IF r.row_id IS DISTINCT FROM (r.row_data->>'id')::uuid OR r.row_ordinal<>-1 THEN RETURN false; END IF;
   END IF;
   bytes:=convert_to(r.row_data::text,'UTF8'); size:=octet_length(bytes);
   IF r.byte_length<>size OR r.part_count<>(size+65535)/65536 THEN RETURN false; END IF;
   SELECT count(*),coalesce(sum(octet_length(p.data)),0),min(p.part_index),max(p.part_index)
     INTO n,part_bytes,first_index,last_index FROM public.inventory_compensation_journal_rows_part p
     WHERE p.evidence_id=operation AND p.phase=r.phase AND p.table_name=r.table_name AND p.row_index=r.row_index;
   IF n<>r.part_count OR part_bytes<>size OR first_index<>0 OR last_index<>r.part_count-1 THEN RETURN false; END IF;
   IF EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_part p
     WHERE p.evidence_id=operation AND p.phase=r.phase AND p.table_name=r.table_name AND p.row_index=r.row_index
       AND p.data IS DISTINCT FROM substring(bytes,p.part_index*65536+1,65536)) THEN RETURN false; END IF;
 END LOOP;
 -- Compare each expected typed key and SQL absence; counts then reject extras
 -- in the opposite direction. No-op rows stay present; I..D net absence does not.
 FOR reduced IN SELECT delta.* FROM public.rc_comp_journal_reduced(operation) delta LOOP
   IF reduced.first_old IS NULL THEN
     IF EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row source
       WHERE source.evidence_id=operation AND source.phase='before' AND source.table_name=reduced.table_name
         AND source.row_id=reduced.row_id AND source.row_ordinal=reduced.row_ordinal) THEN RETURN false; END IF;
   ELSE
     expected_before:=expected_before+1;
     IF NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row source
       WHERE source.evidence_id=operation AND source.phase='before' AND source.table_name=reduced.table_name
         AND source.row_id=reduced.row_id AND source.row_ordinal=reduced.row_ordinal
         AND source.row_data IS NOT DISTINCT FROM reduced.first_old) THEN RETURN false; END IF;
   END IF;
   IF reduced.last_new IS NULL THEN
     IF EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row source
       WHERE source.evidence_id=operation AND source.phase='after' AND source.table_name=reduced.table_name
         AND source.row_id=reduced.row_id AND source.row_ordinal=reduced.row_ordinal) THEN RETURN false; END IF;
   ELSE
     expected_after:=expected_after+1;
     IF NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_row source
       WHERE source.evidence_id=operation AND source.phase='after' AND source.table_name=reduced.table_name
         AND source.row_id=reduced.row_id AND source.row_ordinal=reduced.row_ordinal
         AND source.row_data IS NOT DISTINCT FROM reduced.last_new) THEN RETURN false; END IF;
   END IF;
 END LOOP;
 IF (SELECT count(*) FROM public.inventory_compensation_journal_rows_row WHERE evidence_id=operation AND phase='before')<>expected_before
    OR (SELECT count(*) FROM public.inventory_compensation_journal_rows_row WHERE evidence_id=operation AND phase='after')<>expected_after
 THEN RETURN false; END IF;
 RETURN true;
EXCEPTION WHEN data_exception THEN RETURN false;
END;
$$;
CREATE FUNCTION rc_comp_journal_rows_storage_valid(operation uuid) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE j public.inventory_compensation_journal_document%ROWTYPE; d public.inventory_compensation_journal_rows_document%ROWTYPE;
        m public.inventory_compensation_evidence_manifest%ROWTYPE; phase_name text; table_value text; section_name text;
        count_rows bigint; row_bytes bigint; n bigint; part_bytes bigint; first_index integer; last_index integer; expected_context jsonb;
BEGIN
 SELECT * INTO j FROM public.inventory_compensation_journal_document WHERE operation_id=operation;
 IF NOT FOUND THEN RETURN false; END IF;
 SELECT * INTO d FROM public.inventory_compensation_journal_rows_document WHERE evidence_id=operation;
 IF NOT FOUND OR d.source_operation_id IS DISTINCT FROM operation OR d.systemhaus_id IS DISTINCT FROM j.systemhaus_id
    OR d.customer_id IS DISTINCT FROM j.customer_id OR d.actor_id IS DISTINCT FROM j.actor_id
    OR d.source_request_id IS DISTINCT FROM j.request_id OR d.resource_id IS DISTINCT FROM j.resource_id
    OR d.source_command IS DISTINCT FROM j.command OR d.before_revision IS DISTINCT FROM j.before_revision
    OR d.after_revision IS DISTINCT FROM j.after_revision OR d.source_result_sha256 IS DISTINCT FROM j.source_result_sha256
    OR d.capture_xid IS DISTINCT FROM j.capture_xid
    OR d.row_schema_profile<>'inventory48-journal-v2' OR d.format_version<>2
    OR NOT public.rc_comp_journal_rows_source_valid(operation) THEN RETURN false; END IF;
 IF (SELECT count(*) FROM public.inventory_compensation_evidence_manifest WHERE evidence_id=operation)<>36 THEN RETURN false; END IF;
 FOREACH phase_name IN ARRAY ARRAY['before','after','beforeAnchor','afterAnchor'] LOOP
   FOREACH table_value IN ARRAY ARRAY['inventory_site','inventory_building','inventory_room','inventory_rack','inventory_device',
     'inventory_port_group','inventory_port','inventory_connection','inventory_connection_endpoint'] LOOP
     section_name:=phase_name||'.'||table_value;
     SELECT * INTO m FROM public.inventory_compensation_evidence_manifest WHERE evidence_id=operation AND section=section_name;
     IF NOT FOUND THEN RETURN false; END IF;
     SELECT count(*),coalesce(sum(source.byte_length),0) INTO count_rows,row_bytes
       FROM public.inventory_compensation_journal_rows_row source
       WHERE source.evidence_id=operation AND source.phase=phase_name AND source.table_name=table_value;
     expected_context:=jsonb_build_object('evidenceId',operation,'systemhausId',j.systemhaus_id,'customerId',j.customer_id,'actorId',j.actor_id,
       'sourceOperationId',operation,'sourceRequestId',j.request_id,'resourceId',j.resource_id,'sourceCommand',j.command,
       'rowSchemaProfile','inventory48-journal-v2','beforeRevision',j.before_revision,'afterRevision',j.after_revision,
       'sourceResultSha256',j.source_result_sha256,'section',section_name,'rowCount',count_rows);
     IF m.systemhaus_id IS DISTINCT FROM j.systemhaus_id OR m.customer_id IS DISTINCT FROM j.customer_id
        OR m.actor_id IS DISTINCT FROM j.actor_id OR m.source_operation_id IS DISTINCT FROM operation
        OR m.source_request_id IS DISTINCT FROM j.request_id OR m.context_json IS DISTINCT FROM expected_context
        OR m.byte_length<>2+row_bytes+greatest(count_rows-1,0) OR m.part_count<>(m.byte_length+65535)/65536 THEN RETURN false; END IF;
     SELECT count(*),coalesce(sum(octet_length(p.data)),0),min(p.part_index),max(p.part_index)
       INTO n,part_bytes,first_index,last_index FROM public.inventory_compensation_evidence_part p
       WHERE p.evidence_id=operation AND p.section=section_name;
     IF n<>m.part_count OR part_bytes<>m.byte_length OR first_index<>0 OR last_index<>m.part_count-1 THEN RETURN false; END IF;
   END LOOP;
 END LOOP;
 -- Section roots and journal-document root use the existing/future C# verifier;
 -- no alternative root framing or authority decision is implemented in SQL.
 RETURN true;
EXCEPTION WHEN data_exception THEN RETURN false;
END;
$$;

CREATE FUNCTION rc_comp_journal_rows_guard() RETURNS trigger LANGUAGE plpgsql
SET search_path=pg_catalog,public AS $$
DECLARE source_capture_xid xid8;
BEGIN
 IF TG_RELID NOT IN ('public.inventory_compensation_journal_rows_document'::regclass,
   'public.inventory_compensation_journal_rows_row'::regclass,'public.inventory_compensation_journal_rows_part'::regclass) THEN
   RAISE EXCEPTION USING ERRCODE='55000',MESSAGE='journal_rows_trigger_target_invalid';
 END IF;
 SELECT capture_xid INTO source_capture_xid FROM public.inventory_compensation_journal_document WHERE operation_id=NEW.evidence_id;
 IF NOT FOUND OR source_capture_xid IS DISTINCT FROM pg_current_xact_id() THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_rows_source_transaction_invalid';
 END IF;
 IF TG_RELID='public.inventory_compensation_journal_rows_document'::regclass THEN
   IF NEW.capture_xid IS DISTINCT FROM source_capture_xid THEN
     RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_rows_transaction_invalid';
   END IF;
 ELSIF TG_RELID IN ('public.inventory_compensation_journal_rows_row'::regclass,'public.inventory_compensation_journal_rows_part'::regclass) THEN
   IF EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_document WHERE evidence_id=NEW.evidence_id) THEN
     RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_rows_already_published';
   END IF;
 ELSE RAISE EXCEPTION USING ERRCODE='55000',MESSAGE='journal_rows_trigger_target_invalid'; END IF;
 RETURN NEW;
END;
$$;
CREATE FUNCTION rc_comp_journal_rows_enqueue() RETURNS trigger LANGUAGE plpgsql
SET search_path=pg_catalog,public AS $$
BEGIN
 INSERT INTO public.inventory_compensation_journal_rows_validation(evidence_id,validation_xid)
   VALUES(NEW.evidence_id,pg_current_xact_id()) ON CONFLICT(evidence_id,validation_xid) DO NOTHING;
 RETURN NULL;
END;
$$;
CREATE FUNCTION rc_comp_journal_rows_validate_deferred() RETURNS trigger LANGUAGE plpgsql
SET search_path=pg_catalog,public AS $$
BEGIN
 IF NOT public.rc_comp_journal_rows_storage_valid(NEW.evidence_id) THEN
   RAISE EXCEPTION USING ERRCODE='23514',MESSAGE='journal_rows_incomplete';
 END IF;
 RETURN NULL;
END;
$$;
CREATE TRIGGER cjr_document_guard BEFORE INSERT ON inventory_compensation_journal_rows_document FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_rows_guard();
CREATE TRIGGER cjr_row_guard BEFORE INSERT ON inventory_compensation_journal_rows_row FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_rows_guard();
CREATE TRIGGER cjr_part_guard BEFORE INSERT ON inventory_compensation_journal_rows_part FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_rows_guard();
CREATE TRIGGER cjr_document_enqueue AFTER INSERT ON inventory_compensation_journal_rows_document FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_rows_enqueue();
CREATE TRIGGER cjr_row_enqueue AFTER INSERT ON inventory_compensation_journal_rows_row FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_rows_enqueue();
CREATE TRIGGER cjr_part_enqueue AFTER INSERT ON inventory_compensation_journal_rows_part FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_rows_enqueue();
CREATE CONSTRAINT TRIGGER cjr_complete AFTER INSERT ON inventory_compensation_journal_rows_validation
 DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION rc_comp_journal_rows_validate_deferred();

-- Runtime is SELECT/INSERT only on these four tables, without DDL/TEMP or
-- UPDATE/DELETE. Caller owns its transaction. Queue data is excluded/rebuilt by
-- the future owner Restore path; durable publication xid is not rewritten.
-- Original capture/seal stays in the source journal's top transaction. Later
-- reads compare durable publication/source xid values, never the reader's xid.
-- This path cannot backfill historical anchors; a labelled legacy supplement
-- remains a separate protocol rather than an original frame assembled later.
-- Empty anchors do not establish inverse eligibility or semantic completeness.
