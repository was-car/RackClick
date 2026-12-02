-- Additive I06 correction. Keep migration049 and its effect validator intact.
-- PG17 ALTER FUNCTION preserves the old function under an explicit version name;
-- the wrapper only adds the standalone room-hardware move signature below.
-- https://www.postgresql.org/docs/17/sql-alterfunction.html
-- https://www.postgresql.org/docs/17/functions-json.html
ALTER FUNCTION public.rc_comp_journal_effect_valid(uuid)
 RENAME TO rc_comp_journal_effect_valid_v49;

CREATE FUNCTION public.rc_comp_journal_effect_valid(operation uuid) RETURNS boolean
LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog,public AS $$
DECLARE j public.inventory_compensation_journal_document%ROWTYPE;
        e public.inventory_compensation_journal_event%ROWTYPE;
BEGIN
 -- Every effect already accepted by49 retains its historical behavior.
 IF public.rc_comp_journal_effect_valid_v49(operation) IS TRUE THEN RETURN true; END IF;
 SELECT * INTO j FROM public.inventory_compensation_journal_document WHERE operation_id=operation;
 IF NOT FOUND OR j.command IS DISTINCT FROM 'device.move' OR j.direction IS DISTINCT FROM 'original'
    OR j.capture_kind IS DISTINCT FROM 'original'
    OR public.rc_comp_journal_storage_valid(operation) IS NOT TRUE THEN RETURN false; END IF;

 -- One physical UPDATE only: no extra keys, cascades or net-cancelled events.
 -- With one U event, these are also the reducer's complete first/last images.
 IF (SELECT count(*) FROM public.inventory_compensation_journal_event WHERE operation_id=operation)<>1 THEN RETURN false; END IF;
 SELECT * INTO e FROM public.inventory_compensation_journal_event WHERE operation_id=operation;
 IF NOT FOUND OR e.table_name IS DISTINCT FROM 'inventory_device' OR e.event_kind IS DISTINCT FROM 'U'
    OR e.row_id IS DISTINCT FROM j.resource_id OR e.row_ordinal IS DISTINCT FROM -1
    OR e.old_json IS NULL OR e.new_json IS NULL
    OR (e.old_json-ARRAY['room_id','sort_order']) IS DISTINCT FROM (e.new_json-ARRAY['room_id','sort_order'])
    OR e.old_json->>'kind' IS DISTINCT FROM 'endDevice'
    OR e.old_json->>'room_id' IS NULL OR e.new_json->>'room_id' IS NULL
    OR e.old_json->'rack_id' IS DISTINCT FROM 'null'::jsonb
    OR e.old_json->'size_u' IS DISTINCT FROM 'null'::jsonb
    OR e.old_json->'mount_parent_id' IS DISTINCT FROM 'null'::jsonb
    OR e.old_json->'mount_slot_key' IS DISTINCT FROM 'null'::jsonb
    OR e.old_json->>'hardware_profile_key' IS NULL
    OR e.old_json->>'hardware_profile_revision' IS NULL THEN RETURN false; END IF;

 -- Same sealed physical definition/revision as before. Room kinds mirror
 -- FamilyLRules.IsRoom and SQL042/045; desktop/rack assemblies stay excluded.
 IF NOT EXISTS(SELECT 1 FROM public.hardware_definition h
   WHERE h.profile_key=e.old_json->>'hardware_profile_key'
     AND h.revision=e.old_json->>'hardware_profile_revision' AND h.sealed
     AND h.mount_kind IN ('wall','pole','din','floor','tabletop') AND h.rack_units=0)
    OR NOT EXISTS(SELECT 1 FROM public.inventory_room r
      WHERE r.systemhaus_id=j.systemhaus_id AND r.customer_id=j.customer_id AND r.id=(e.old_json->>'room_id')::uuid)
    OR NOT EXISTS(SELECT 1 FROM public.inventory_room r
      WHERE r.systemhaus_id=j.systemhaus_id AND r.customer_id=j.customer_id AND r.id=(e.new_json->>'room_id')::uuid)
 THEN RETURN false; END IF;

 -- Reuse the complete native scope/row frame and exact current post-image.
 -- No bypass of receipts, anchor selection, permissions or physical guards.
 RETURN public.rc_comp_journal_scope_valid(operation) IS TRUE;
EXCEPTION WHEN data_exception THEN RETURN false;
END;
$$;
