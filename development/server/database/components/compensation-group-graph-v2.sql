-- Isolated component, not registered in SchemaMigrations or an installer.
-- Requires compensation-group-rows-v2.sql. Caller first validates storage and
-- integrity. This checks the evidence's internal graph/deltas, not current
-- inventory, authorization, locks, consent, root hashes, or inverse eligibility.
-- Reuses inventory48/forward EditPortGroups and PG17 JSONB/EXISTS/set operators;
-- no new extension, dependency, aggregate JSON snapshot, or dynamic identifier.
-- Performance18.11: cold/stale estimates caused3072x3072 section scans,
-- ~59M buffer hits and22-30s graphs. Keep full typed-key lookups opaque to
-- join pull-up. No planner/JIT setting, deadline, limit or guard is relaxed.
CREATE FUNCTION _rc_comp_group_graph_row(evidence uuid,section_name text,identity uuid,ordinal_value smallint DEFAULT -1)
RETURNS jsonb LANGUAGE plpgsql STABLE SET search_path=pg_catalog,public AS $$
DECLARE data jsonb;
BEGIN
 SELECT r.row_data INTO data FROM public.inventory_compensation_group_row r
 WHERE r.evidence_id=evidence AND r.section=section_name AND r.row_id=identity AND r.row_ordinal=ordinal_value;
 RETURN data;
END;
$$;
CREATE FUNCTION _rc_comp_group_graph_has(evidence uuid,section_name text,identity uuid,ordinal_value smallint DEFAULT -1)
RETURNS boolean LANGUAGE plpgsql STABLE SET search_path=pg_catalog,public AS $$
BEGIN
 RETURN EXISTS(SELECT 1 FROM public.inventory_compensation_group_row r
   WHERE r.evidence_id=evidence AND r.section=section_name AND r.row_id=identity AND r.row_ordinal=ordinal_value);
END;
$$;
CREATE FUNCTION rc_comp_group_graph_valid(evidence uuid) RETURNS boolean
LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE d public.inventory_compensation_group_document%ROWTYPE;
        phase text; groups_section text; ports_section text; connections_section text; endpoints_section text;
        result_body jsonb; created_ids jsonb; removed_ids jsonb; item jsonb; id_value uuid;
        candidate record; prior_row jsonb;
BEGIN
 SELECT * INTO d FROM public.inventory_compensation_group_document WHERE evidence_id=evidence;
 IF NOT FOUND THEN RETURN false; END IF;
 -- RequireLegacyMutableDevice is part of this original command's semantics.
 -- External anchors may be hardware; the edited local device cannot be one.
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row device
   WHERE device.evidence_id=evidence AND device.section='deviceAnchor'
    AND (device.row_data->'hardware_profile_key' IS DISTINCT FROM 'null'::jsonb
      OR device.row_data->'mount_parent_id' IS DISTINCT FROM 'null'::jsonb)) THEN RETURN false; END IF;
 -- Preconditions: row shape/scope/keys/part bytes and document/receipt linkage
 -- were checked by rc_comp_group_storage_valid. Do not repeat its large-row
 -- serialization here or reinterpret hashes as authorization.
 FOR phase IN SELECT value FROM (VALUES('before'),('after')) AS states(value) LOOP
   groups_section:=phase||'Groups'; ports_section:=phase||'Ports';
   connections_section:=phase||'Connections'; endpoints_section:=phase||'ConnectionEndpoints';
   IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row p
     WHERE p.evidence_id=evidence AND p.section=ports_section AND
       (public._rc_comp_group_graph_row(evidence,groups_section,(p.row_data->>'group_id')::uuid)->'device_id' IS DISTINCT FROM p.row_data->'device_id'
        OR public._rc_comp_group_graph_row(evidence,groups_section,(p.row_data->>'group_id')::uuid)->'type' IS DISTINCT FROM p.row_data->'connector_family')) THEN RETURN false; END IF;
   -- Each cable has the exact pair 0/1 and two distinct physical port identities.
   IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row c
     WHERE c.evidence_id=evidence AND c.section=connections_section AND
       (SELECT count(*)=2 AND count(DISTINCT e.row_ordinal)=2
          AND count(DISTINCT e.row_data->>'port_id')=2
        FROM public.inventory_compensation_group_row e
        WHERE e.evidence_id=evidence AND e.section=endpoints_section AND e.row_id=c.row_id) IS NOT TRUE)
   THEN RETURN false; END IF;
   IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row e
     WHERE e.evidence_id=evidence AND e.section=endpoints_section
       AND NOT public._rc_comp_group_graph_has(evidence,connections_section,e.row_id))
   THEN RETURN false; END IF;
   IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row e
     WHERE e.evidence_id=evidence AND e.section=endpoints_section
     GROUP BY e.row_data->>'port_id' HAVING count(*)>1) THEN RETURN false; END IF;
   IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row e
     WHERE e.evidence_id=evidence AND e.section=endpoints_section
       AND NOT public._rc_comp_group_graph_has(evidence,ports_section,(e.row_data->>'port_id')::uuid)
       AND NOT public._rc_comp_group_graph_has(evidence,'externalPortAnchors',(e.row_data->>'port_id')::uuid)) THEN RETURN false; END IF;
   IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row c
     WHERE c.evidence_id=evidence AND c.section=connections_section AND NOT EXISTS(
       SELECT 1 FROM public.inventory_compensation_group_row e
       WHERE e.evidence_id=evidence AND e.section=endpoints_section AND e.row_id=c.row_id
         AND public._rc_comp_group_graph_has(evidence,ports_section,(e.row_data->>'port_id')::uuid)))
   THEN RETURN false; END IF;
 END LOOP;

 -- Local/external disjointness applies within the same table type, across BOTH
 -- states. Equal UUID bits across a group and a port remain separate identities.
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row remote WHERE remote.evidence_id=evidence
     AND ((remote.section='externalPortAnchors' AND (public._rc_comp_group_graph_has(evidence,'beforePorts',remote.row_id) OR public._rc_comp_group_graph_has(evidence,'afterPorts',remote.row_id)))
       OR (remote.section='externalGroupAnchors' AND (public._rc_comp_group_graph_has(evidence,'beforeGroups',remote.row_id) OR public._rc_comp_group_graph_has(evidence,'afterGroups',remote.row_id)))))
 THEN RETURN false; END IF;

 -- Missing remote ports were rejected during endpoint resolution above. Reject
 -- extras too, then establish the exact port -> group -> device anchor closure.
 IF EXISTS((SELECT p.row_id FROM public.inventory_compensation_group_row p WHERE p.evidence_id=evidence AND p.section='externalPortAnchors')
   EXCEPT (SELECT (e.row_data->>'port_id')::uuid FROM public.inventory_compensation_group_row e
     WHERE e.evidence_id=evidence AND e.section IN ('beforeConnectionEndpoints','afterConnectionEndpoints'))) THEN RETURN false; END IF;
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row p
   WHERE p.evidence_id=evidence AND p.section='externalPortAnchors' AND
     (public._rc_comp_group_graph_row(evidence,'externalGroupAnchors',(p.row_data->>'group_id')::uuid)->'device_id' IS DISTINCT FROM p.row_data->'device_id'
      OR public._rc_comp_group_graph_row(evidence,'externalGroupAnchors',(p.row_data->>'group_id')::uuid)->'type' IS DISTINCT FROM p.row_data->'connector_family')) THEN RETURN false; END IF;
 IF EXISTS((SELECT g.row_id FROM public.inventory_compensation_group_row g WHERE g.evidence_id=evidence AND g.section='externalGroupAnchors')
   EXCEPT (SELECT (p.row_data->>'group_id')::uuid FROM public.inventory_compensation_group_row p
     WHERE p.evidence_id=evidence AND p.section='externalPortAnchors')) THEN RETURN false; END IF;
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row g
   WHERE g.evidence_id=evidence AND g.section='externalGroupAnchors'
     AND NOT public._rc_comp_group_graph_has(evidence,'externalDeviceAnchors',(g.row_data->>'device_id')::uuid)) THEN RETURN false; END IF;
 IF EXISTS((SELECT anchor.row_id FROM public.inventory_compensation_group_row anchor WHERE anchor.evidence_id=evidence AND anchor.section='externalDeviceAnchors')
   EXCEPT (SELECT (g.row_data->>'device_id')::uuid FROM public.inventory_compensation_group_row g
     WHERE g.evidence_id=evidence AND g.section='externalGroupAnchors')) THEN RETURN false; END IF;

 -- The original edit may retire cables but never create, modify, or reconnect
 -- them. A retained cable and its endpoints are compared as full JSONB rows.
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row next
   WHERE next.evidence_id=evidence AND next.section='afterConnections'
     AND public._rc_comp_group_graph_row(evidence,'beforeConnections',next.row_id) IS DISTINCT FROM next.row_data) THEN RETURN false; END IF;
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row next
   WHERE next.evidence_id=evidence AND next.section='afterConnectionEndpoints'
     AND public._rc_comp_group_graph_row(evidence,'beforeConnectionEndpoints',next.row_id,next.row_ordinal) IS DISTINCT FROM next.row_data)
 THEN RETURN false; END IF;
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row cable
   WHERE cable.evidence_id=evidence AND cable.section='beforeConnections'
     AND NOT public._rc_comp_group_graph_has(evidence,'afterConnections',cable.row_id)
     AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_group_row endpoint
       WHERE endpoint.evidence_id=evidence AND endpoint.section='beforeConnectionEndpoints'
         AND endpoint.row_id=cable.row_id
         AND public._rc_comp_group_graph_has(evidence,'beforePorts',(endpoint.row_data->>'port_id')::uuid)
         AND NOT public._rc_comp_group_graph_has(evidence,'afterPorts',(endpoint.row_data->>'port_id')::uuid)))
 THEN RETURN false; END IF;
 FOR candidate IN SELECT next.row_id,next.row_data FROM public.inventory_compensation_group_row next
   WHERE next.evidence_id=evidence AND next.section='afterPorts' LOOP
   prior_row:=public._rc_comp_group_graph_row(evidence,'beforePorts',candidate.row_id);
   IF prior_row IS NOT NULL THEN
     IF (prior_row-ARRAY['type','connector_family','sort_order'])
       IS DISTINCT FROM (candidate.row_data-ARRAY['type','connector_family','sort_order']) THEN RETURN false; END IF;
     -- Same-family retained aliases are never rewritten by the editor.
     IF prior_row->'connector_family'=candidate.row_data->'connector_family'
       AND prior_row->'type' IS DISTINCT FROM candidate.row_data->'type' THEN RETURN false; END IF;
   END IF;
 END LOOP;
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row prior
   WHERE prior.evidence_id=evidence AND prior.section='beforeGroups'
     AND public._rc_comp_group_graph_has(evidence,'afterGroups',prior.row_id)
     AND (prior.row_data-ARRAY['name','prefix','type','sort_order'])
       IS DISTINCT FROM (public._rc_comp_group_graph_row(evidence,'afterGroups',prior.row_id)-ARRAY['name','prefix','type','sort_order'])) THEN RETURN false; END IF;

 -- Only AFTER has the shape assigned by the real editor. BEFORE may contain
 -- legacy gaps/aliases/values, which an inverse must preserve literally.
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row g
   WHERE g.evidence_id=evidence AND g.section='afterGroups'
   GROUP BY g.evidence_id HAVING min((g.row_data->>'sort_order')::integer)<>0
     OR max((g.row_data->>'sort_order')::integer)<>count(*)-1
     OR count(DISTINCT g.row_data->>'sort_order')<>count(*)) THEN RETURN false; END IF;
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row g
   WHERE g.evidence_id=evidence AND g.section='afterGroups' AND
     (SELECT count(*) BETWEEN 1 AND 96 AND min((p.row_data->>'sort_order')::integer)=0
       AND max((p.row_data->>'sort_order')::integer)=count(*)-1
       AND count(DISTINCT p.row_data->>'sort_order')=count(*)
      FROM public.inventory_compensation_group_row p WHERE p.evidence_id=evidence AND p.section='afterPorts'
        AND (p.row_data->>'group_id')::uuid=g.row_id) IS NOT TRUE) THEN RETURN false; END IF;
 -- A supplied nonempty Text field passes Names.Validate: scalar-count bound,
 -- Trim's .NET whitespace set and no C0/C1 controls. Unchanged historical text
 -- is read literally by the editor and must not be normalized retroactively.
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row next
   LEFT JOIN public.inventory_compensation_group_row prior ON prior.evidence_id=next.evidence_id
     AND prior.section='beforeGroups' AND prior.row_id=next.row_id
   CROSS JOIN (VALUES('name'),('prefix')) fields(key)
   WHERE next.evidence_id=evidence AND next.section='afterGroups'
     AND (prior.row_id IS NULL OR prior.row_data->fields.key IS DISTINCT FROM next.row_data->fields.key)
     AND next.row_data->>fields.key<>'' AND
       (char_length(next.row_data->>fields.key)>100
        OR btrim(next.row_data->>fields.key,U&'\0009\000A\000B\000C\000D\0020\0085\00A0\1680\2000\2001\2002\2003\2004\2005\2006\2007\2008\2009\200A\2028\2029\202F\205F\3000')<>next.row_data->>fields.key
        OR next.row_data->>fields.key ~ U&'[\0001-\001F\007F-\009F]')) THEN RETURN false; END IF;
 -- Same-family retained aliases are not rewritten by EditPortGroups. If the
 -- family changes, all affected retained/new ports use the one requested type.
 IF EXISTS(SELECT 1 FROM public.inventory_compensation_group_row next
   WHERE next.evidence_id=evidence AND next.section='afterPorts'
    AND public._rc_comp_group_graph_row(evidence,'beforePorts',next.row_id)->'connector_family' IS DISTINCT FROM next.row_data->'connector_family'
   GROUP BY next.row_data->>'group_id' HAVING count(DISTINCT next.row_data->>'type')>1) THEN RETURN false; END IF;
 -- AddPort initializes every added port. Retained ports precede additions;
 -- their literal gn values determine the checked consecutive new gn sequence.
 IF EXISTS(
   -- Materialize only bounded scalar facts, never native row JSON. Counts and
   -- maxima of retained ports are calculated once per group, not per addition.
   WITH facts AS MATERIALIZED(
     SELECT (next.row_data->>'group_id')::uuid AS group_id,(next.row_data->>'gn')::bigint AS gn,
       (next.row_data->>'sort_order')::bigint AS sort_order,
       public._rc_comp_group_graph_has(evidence,'beforePorts',next.row_id) AS retained,
       (next.row_data->>'label'='' AND next.row_data->>'status'='free'
        AND next.row_data->'watts'='null'::jsonb AND next.row_data->'color'='null'::jsonb
        AND next.row_data->>'face'='auto' AND next.row_data->>'power_role'='unspecified'
        AND next.row_data->'properties'='{}'::jsonb
        AND (next.row_data->>'poe')::boolean IS NOT DISTINCT FROM (next.row_data->>'type'='rj45_poe')) AS initialized
     FROM public.inventory_compensation_group_row next WHERE next.evidence_id=evidence AND next.section='afterPorts'),
   retained_stats AS(SELECT group_id,count(*) AS n,max(gn) AS max_gn FROM facts WHERE retained GROUP BY group_id),
   additions AS(SELECT f.*,row_number()OVER(PARTITION BY group_id ORDER BY sort_order) AS added_index FROM facts f WHERE NOT retained)
   SELECT 1 FROM additions added LEFT JOIN retained_stats prior ON prior.group_id=added.group_id
   WHERE added.initialized IS NOT TRUE OR added.gn IS DISTINCT FROM added.added_index+coalesce(prior.max_gn,0)
     OR added.sort_order IS DISTINCT FROM added.added_index-1+coalesce(prior.n,0)
 ) THEN RETURN false; END IF;

 SELECT result_json->'result' INTO result_body FROM public.operation
   WHERE systemhaus_id=d.systemhaus_id AND actor_id=d.actor_id AND request_id=d.source_request_id;
 IF NOT FOUND OR jsonb_typeof(result_body) IS DISTINCT FROM 'object' THEN RETURN false; END IF;
 created_ids:=result_body->'createdIds'; removed_ids:=result_body->'removedIds';
 IF jsonb_typeof(created_ids) IS DISTINCT FROM 'array'
    OR jsonb_typeof(removed_ids) IS DISTINCT FROM 'array' THEN RETURN false; END IF;
 FOR item IN SELECT value FROM jsonb_array_elements(created_ids)
   UNION ALL SELECT value FROM jsonb_array_elements(removed_ids) LOOP
   IF jsonb_typeof(item) IS DISTINCT FROM 'string' THEN RETURN false; END IF;
   id_value:=(item#>>'{}')::uuid;
   IF id_value='00000000-0000-0000-0000-000000000000'::uuid OR to_jsonb(id_value) IS DISTINCT FROM item
   THEN RETURN false; END IF;
 END LOOP;
 -- Only UUID sets are projected here, never aggregated row JSON. EXCEPT ALL
 -- preserves multiplicities when a newly added group/port share UUID bits.
 IF EXISTS(
   WITH expected_ids AS (
     SELECT added.row_id AS id FROM public.inventory_compensation_group_row added
       WHERE added.evidence_id=evidence AND added.section='afterGroups' AND NOT public._rc_comp_group_graph_has(evidence,'beforeGroups',added.row_id)
     UNION ALL
     SELECT added.row_id AS id FROM public.inventory_compensation_group_row added
       WHERE added.evidence_id=evidence AND added.section='afterPorts' AND NOT public._rc_comp_group_graph_has(evidence,'beforePorts',added.row_id)
   ), actual_ids AS (SELECT (value#>>'{}')::uuid AS id FROM jsonb_array_elements(created_ids))
   (SELECT id FROM expected_ids EXCEPT ALL SELECT id FROM actual_ids)
   UNION ALL (SELECT id FROM actual_ids EXCEPT ALL SELECT id FROM expected_ids)
 ) THEN RETURN false; END IF;
 IF EXISTS(
   WITH expected_ids AS (
     SELECT prior.row_id AS id FROM public.inventory_compensation_group_row prior
       WHERE prior.evidence_id=evidence AND prior.section='beforePorts' AND NOT public._rc_comp_group_graph_has(evidence,'afterPorts',prior.row_id)
   ), actual_ids AS (SELECT (value#>>'{}')::uuid AS id FROM jsonb_array_elements(removed_ids))
   (SELECT id FROM expected_ids EXCEPT ALL SELECT id FROM actual_ids)
   UNION ALL (SELECT id FROM actual_ids EXCEPT ALL SELECT id FROM expected_ids)
 ) THEN RETURN false; END IF;
 -- No-op captures remain valid evidence; deciding inverse eligibility belongs
 -- to the causal/authorization layer, which this component does not implement.
 RETURN true;
EXCEPTION WHEN data_exception THEN RETURN false;
END;
$$;
