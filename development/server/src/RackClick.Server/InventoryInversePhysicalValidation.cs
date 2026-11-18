using Npgsql;
using RackClick.Domain;
using System.Data;
using System.Text.Json.Nodes;

namespace RackClick.Server;

public sealed partial class InventoryStore
{
    // Research/reuse, 18.11.2026: Pair/ValidateExistingPower, Capacity, hardware
    // mounting and FamilyLRules; schema42's support/fit predicates. No new model,
    // dependency or historical normalization. Native NUMERIC stays in PostgreSQL.
    // https://www.postgresql.org/docs/17/functions-json.html
    // https://www.npgsql.org/doc/basic-usage.html
    // Closed identifiers below never originate in a browser or journal column.
    private static readonly (string Table,string Alias)[] InversePhysicalTables=
    [
        ("inventory_site","sites"),("inventory_building","buildings"),("inventory_room","rooms"),
        ("inventory_rack","racks"),("inventory_device","devices"),("inventory_port_group","port_groups"),
        ("inventory_port","ports"),("inventory_connection","cables"),("inventory_connection_endpoint","endpoints")
    ];
    private enum InversePhysicalSource { Journal,Group }

    /// <summary>Read-only G1 target validation. Evidence/current anchor checks,
    /// exact reserved consent and final native-row comparison remain the caller's
    /// responsibility, just as for the journal variant below.</summary>
    public static Task ValidateGroupInversePhysicalAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        Actor actor,Guid customer,Guid evidenceId,bool targetAfterOriginal,CancellationToken ct)
        =>ValidateInversePhysicalCore(db,tx,actor,customer,evidenceId,targetAfterOriginal,InversePhysicalSource.Group,ct);

    private static string GroupPhysicalDeltaAndFocus()=>"""
          WITH images AS MATERIALIZED(
            SELECT CASE section WHEN 'beforeGroups' THEN 'inventory_port_group' WHEN 'afterGroups' THEN 'inventory_port_group'
              WHEN 'beforePorts' THEN 'inventory_port' WHEN 'afterPorts' THEN 'inventory_port'
              WHEN 'beforeConnections' THEN 'inventory_connection' WHEN 'afterConnections' THEN 'inventory_connection'
              ELSE 'inventory_connection_endpoint' END AS table_name,
              section IN ('beforeGroups','beforePorts','beforeConnections','beforeConnectionEndpoints') AS is_before,
              row_id,row_ordinal,row_data
            FROM public.inventory_compensation_group_row
            WHERE evidence_id=@op AND section IN ('beforeGroups','afterGroups','beforePorts','afterPorts',
              'beforeConnections','afterConnections','beforeConnectionEndpoints','afterConnectionEndpoints')),
          changed AS MATERIALIZED(
            SELECT coalesce(b.table_name,a.table_name) AS table_name,coalesce(b.row_id,a.row_id) AS row_id,
              coalesce(b.row_ordinal,a.row_ordinal) AS row_ordinal,b.row_data AS first_old,a.row_data AS last_new
            FROM (SELECT * FROM images WHERE is_before) b
            FULL JOIN (SELECT * FROM images WHERE NOT is_before) a
              ON b.table_name=a.table_name AND b.row_id=a.row_id AND b.row_ordinal=a.row_ordinal
            WHERE b.row_data IS DISTINCT FROM a.row_data),
          delta AS MATERIALIZED(
            SELECT table_name,row_id,row_ordinal,NULL::uuid AS before_rack,NULL::uuid AS after_rack,
              CASE WHEN table_name IN ('inventory_connection','inventory_connection_endpoint') THEN
                (CASE WHEN @after THEN last_new ELSE first_old END) IS NOT NULL AND
                ((CASE WHEN @after THEN first_old ELSE last_new END) IS NULL OR
                  (table_name='inventory_connection_endpoint' AND first_old->'port_id' IS DISTINCT FROM last_new->'port_id'))
                ELSE false END AS establishes_pair,
              CASE WHEN table_name IN ('inventory_port','inventory_port_group') AND first_old IS NOT NULL AND last_new IS NOT NULL THEN
                (CASE WHEN first_old->>'type'='rj45_poe' THEN 'rj45' ELSE first_old->>'type' END) IS DISTINCT FROM
                (CASE WHEN last_new->>'type'='rj45_poe' THEN 'rj45' ELSE last_new->>'type' END)
                ELSE false END AS retypes_connector
            FROM changed),
          focus AS MATERIALIZED(
            SELECT k.table_name,k.row_id,k.row_ordinal
            FROM public.inventory_compensation_group_document d CROSS JOIN LATERAL
              public._rc_comp_admission_group_keys(d.evidence_id,d.systemhaus_id,d.customer_id) k
            WHERE d.evidence_id=@op),
          """;

    private static string InversePhysicalProjection(InversePhysicalSource source)
    {
        // target_rows is live minus EVERY original touched typed key, including
        // keys whose target is absence, plus the exact persisted target payload.
        // The SQL scope closes both parents, siblings/occupants, support children
        // and both ends of boundary cables. Include the complete historical key
        // union too: a removed target must not disappear from the focus. Joining
        // by typed key avoids inspecting unrelated legacy physical defects.
        // Only focused scalar metadata crosses to C#; no customer JSON aggregate.
        string targetRows=source==InversePhysicalSource.Group?"rc_comp_group_target_rows":"rc_comp_journal_target_rows";
        var sections=InversePhysicalTables.Select(t=>
        {
            string link=t.Table=="inventory_connection_endpoint"?"connection_id":"id";
            string ordinal=t.Table=="inventory_connection_endpoint"?"f.row_ordinal":"NULL::smallint";
            return $"{t.Alias} AS (SELECT p.* FROM focus f CROSS JOIN LATERAL public.{targetRows}(@op,@after,'{t.Table}','{link}',f.row_id,{ordinal}) r CROSS JOIN LATERAL pg_catalog.jsonb_populate_record(NULL::public.{t.Table},r.row_data) p WHERE f.table_name='{t.Table}' AND r.table_name=f.table_name AND r.row_id=f.row_id AND r.row_ordinal=f.row_ordinal)";
        });
        if(source==InversePhysicalSource.Group)return GroupPhysicalDeltaAndFocus()+string.Join(",",sections)+" ";
        return """
          WITH delta AS MATERIALIZED (SELECT table_name,row_id,row_ordinal,
            CASE WHEN table_name='inventory_device' THEN (first_old->>'rack_id')::uuid END AS before_rack,
            CASE WHEN table_name='inventory_device' THEN (last_new->>'rack_id')::uuid END AS after_rack,
            CASE WHEN table_name IN ('inventory_connection','inventory_connection_endpoint') THEN
              (CASE WHEN @after THEN last_new ELSE first_old END) IS NOT NULL AND
              ((CASE WHEN @after THEN first_old ELSE last_new END) IS NULL OR
                (table_name='inventory_connection_endpoint' AND first_old->'port_id' IS DISTINCT FROM last_new->'port_id'))
              ELSE false END AS establishes_pair,
            CASE WHEN table_name IN ('inventory_port','inventory_port_group') AND first_old IS NOT NULL AND last_new IS NOT NULL THEN
              (CASE WHEN first_old->>'type'='rj45_poe' THEN 'rj45' ELSE first_old->>'type' END) IS DISTINCT FROM
              (CASE WHEN last_new->>'type'='rj45_poe' THEN 'rj45' ELSE last_new->>'type' END)
              ELSE false END AS retypes_connector
            FROM public.rc_comp_journal_reduced(@op)),
          focus AS MATERIALIZED (
            SELECT table_name,row_id,row_ordinal FROM public.rc_comp_journal_scope_rows(@op,'current')
            UNION SELECT table_name,row_id,row_ordinal FROM delta
            UNION SELECT table_name,row_id,row_ordinal FROM public.inventory_compensation_journal_rows_row
              WHERE evidence_id=@op AND phase IN ('before','after','beforeAnchor','afterAnchor')),
          """+string.Join(",",sections)+" ";
    }
    private static NpgsqlCommand InversePhysicalQuery(NpgsqlConnection db,NpgsqlTransaction tx,Guid original,
        bool after,string body,InversePhysicalSource source)=>Cmd(db,tx,InversePhysicalProjection(source)+body,("op",original),("after",after));
    private static async Task InversePhysicalRequire(NpgsqlConnection db,NpgsqlTransaction tx,Guid original,bool after,
        string sql,CancellationToken ct,InversePhysicalSource source)
    {
        await using var query=InversePhysicalQuery(db,tx,original,after,sql,source);
        if(await query.ExecuteScalarAsync(ct)is string code)throw new DomainError(409,code);
    }

    /// <summary>Read-only physical validation of a native-journal target. The
    /// caller retains authority/customer locks, verifies evidence/current anchors,
    /// supplies exact fresh reserved consent and owns DML/commit. Reserved ports
    /// are allowed here; this method neither grants nor consumes consent.
    /// After DML the caller MUST also compare the actual complete native target:
    /// projecting a candidate a second time does not prove it was persisted.</summary>
    public static Task ValidateInversePhysicalAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        Actor actor,Guid customer,Guid originalOperationId,bool targetAfterOriginal,CancellationToken ct)
        =>ValidateInversePhysicalCore(db,tx,actor,customer,originalOperationId,targetAfterOriginal,InversePhysicalSource.Journal,ct);

    private static async Task ValidateInversePhysicalCore(NpgsqlConnection db,NpgsqlTransaction tx,
        Actor actor,Guid customer,Guid originalOperationId,bool targetAfterOriginal,InversePhysicalSource source,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if(db.State!=ConnectionState.Open||!ReferenceEquals(tx.Connection,db))throw new InvalidOperationException("Active caller transaction required");
        if(tx.IsolationLevel!=IsolationLevel.ReadCommitted)throw new DomainError(409,"compensation_isolation_invalid");
        if(actor is null||actor.Id==Guid.Empty||actor.HouseId==Guid.Empty||customer==Guid.Empty||originalOperationId==Guid.Empty)
            throw new DomainError(422,"inventory_inverse_physical_invalid");
        string identitySql=source==InversePhysicalSource.Group
            ?"SELECT 1 FROM public.inventory_compensation_group_document WHERE evidence_id=@op AND systemhaus_id=@h AND customer_id=@c AND actor_id=@a"
            :"SELECT 1 FROM public.inventory_compensation_journal_document WHERE operation_id=@op AND systemhaus_id=@h AND customer_id=@c AND actor_id=@a";
        await using(var identity=Cmd(db,tx,identitySql,("op",originalOperationId),("h",actor.HouseId),("c",customer),("a",actor.Id)))
            if(await identity.ExecuteScalarAsync(ct)is not int)throw new DomainError(404,"not_found");

        await InversePhysicalRequire(db,tx,originalOperationId,targetAfterOriginal,"""
          SELECT CASE
          WHEN EXISTS(SELECT 1 FROM endpoints GROUP BY port_id HAVING count(*)>1) THEN 'port_occupied'
          WHEN EXISTS(SELECT 1 FROM buildings b LEFT JOIN sites s ON s.id=b.site_id WHERE s.id IS NULL)
            OR EXISTS(SELECT 1 FROM rooms r LEFT JOIN buildings b ON b.id=r.building_id WHERE b.id IS NULL)
            OR EXISTS(SELECT 1 FROM racks r LEFT JOIN rooms p ON p.id=r.room_id WHERE r.room_id IS NOT NULL AND p.id IS NULL)
            OR EXISTS(SELECT 1 FROM devices d LEFT JOIN racks r ON r.id=d.rack_id LEFT JOIN rooms p ON p.id=d.room_id
              LEFT JOIN devices parent ON parent.id=d.mount_parent_id
              WHERE (d.rack_id IS NOT NULL AND r.id IS NULL) OR (d.room_id IS NOT NULL AND p.id IS NULL)
                OR (d.mount_parent_id IS NOT NULL AND parent.id IS NULL))
            OR EXISTS(SELECT 1 FROM port_groups g LEFT JOIN devices d ON d.id=g.device_id WHERE d.id IS NULL)
            OR EXISTS(SELECT 1 FROM ports p LEFT JOIN port_groups g ON g.id=p.group_id
              WHERE g.id IS NULL OR g.device_id IS DISTINCT FROM p.device_id
                OR g.type IS DISTINCT FROM CASE WHEN p.type='rj45_poe' THEN 'rj45' ELSE p.type END)
            OR EXISTS(SELECT 1 FROM endpoints e LEFT JOIN cables c ON c.id=e.connection_id LEFT JOIN ports p ON p.id=e.port_id
              WHERE c.id IS NULL OR p.id IS NULL) THEN 'inventory_dependency_changed'
          WHEN EXISTS(SELECT 1 FROM cables c LEFT JOIN endpoints e ON e.connection_id=c.id GROUP BY c.id
            HAVING count(e.ordinal)<>2 OR min(e.ordinal)<>0 OR max(e.ordinal)<>1 OR count(DISTINCT e.port_id)<>2)
            THEN 'connection_invalid'
          WHEN EXISTS(SELECT 1 FROM racks r LEFT JOIN devices d ON d.rack_id=r.id
            WHERE EXISTS(SELECT 1 FROM delta touched WHERE (touched.table_name='inventory_rack' AND touched.row_id=r.id)
              OR (touched.table_name='inventory_device' AND r.id IN (touched.before_rack,touched.after_rack)))
            GROUP BY r.id,r.size_u
            HAVING r.size_u NOT BETWEEN 1 AND 1000 OR COALESCE(sum(d.size_u),0)>r.size_u OR COALESCE(sum(d.size_u),0)<0)
            THEN 'rack_capacity_exceeded'
          WHEN EXISTS(SELECT 1 FROM ports p WHERE p.poe AND p.type NOT IN ('rj45','rj45_poe')) THEN 'poe_not_supported'
          WHEN EXISTS(SELECT 1 FROM ports p WHERE p.watts<0 OR p.watts>90) THEN 'watts_invalid'
          WHEN EXISTS(SELECT 1 FROM ports p WHERE p.type NOT IN ('power','power_dc') AND p.power_role<>'unspecified')
            THEN 'power_role_invalid'
          END
          """,ct,source);

        // Reuse the sealed, exact key/revision verifier. It checks runtime catalog
        // rights, compiled digest, slots, groups, connectors and extensions. Close
        // this small reader before issuing any further command on the connection.
        var profiles=new HashSet<(string Key,string Revision)>();
        await using(var query=InversePhysicalQuery(db,tx,originalOperationId,targetAfterOriginal,"""
          SELECT DISTINCT d.hardware_profile_key,d.properties->>'hardwareProfileVersion' FROM devices d
          WHERE d.hardware_profile_key IS NOT NULL AND EXISTS(SELECT 1 FROM focus f WHERE
            (f.table_name='inventory_device' AND (f.row_id=d.id OR f.row_id=d.mount_parent_id)) OR
            (f.table_name='inventory_rack' AND f.row_id=d.rack_id))
          UNION SELECT DISTINCT r.hardware_profile_key,r.properties->>'hardwareProfileVersion' FROM racks r
          WHERE r.hardware_profile_key IS NOT NULL AND EXISTS(SELECT 1 FROM focus f WHERE f.table_name='inventory_rack' AND f.row_id=r.id)
          """,source))
        await using(var rows=await query.ExecuteReaderAsync(ct))
            while(await rows.ReadAsync(ct))
            {
                if(rows.IsDBNull(1))throw new DomainError(409,"hardware_catalog_revision_unavailable");
                profiles.Add((rows.GetString(0),rows.GetString(1)));
            }
        foreach(var(key,revision)in profiles.OrderBy(p=>p.Key,StringComparer.Ordinal).ThenBy(p=>p.Revision,StringComparer.Ordinal))
        {
            var expected=InventoryHardwareProfiles.Find(key,revision)??throw new DomainError(409,"hardware_catalog_revision_unavailable");
            await ReadHardwareDefinition(db,tx,expected,ct);
        }

        // Same placement/fit semantics as CreateHardware/CreateFamilyHardware and
        // inventory_validate_mount (42). All dimensions/NUMERIC comparisons stay
        // native, including third-party occupants and children of touched supports.
        await InversePhysicalRequire(db,tx,originalOperationId,targetAfterOriginal,"""
          , checked_devices AS (
            SELECT d.*,h.mount_kind,h.rack_units,h.width_mm,h.height_mm,h.depth_mm,
              parent.rack_id AS parent_rack,parent.mount_parent_id AS grandparent,parent.size_u AS parent_size,
              parent.hardware_profile_key AS parent_profile,ph.mount_kind AS parent_kind,
              bay.slot_key AS bay_key,bay.width_mm AS bay_width,bay.height_mm AS bay_height,bay.depth_mm AS bay_depth,
              ext.metadata->'mounting'->'parentProfileKeys' AS parent_keys,r.size_u AS rack_size
            FROM devices d LEFT JOIN public.hardware_definition h ON h.profile_key=d.hardware_profile_key
              AND h.revision=d.properties->>'hardwareProfileVersion' AND h.sealed
            LEFT JOIN devices parent ON parent.id=d.mount_parent_id
            LEFT JOIN public.hardware_definition ph ON ph.profile_key=parent.hardware_profile_key
              AND ph.revision=parent.properties->>'hardwareProfileVersion' AND ph.sealed
            LEFT JOIN public.hardware_mount_slot bay ON bay.profile_key=parent.hardware_profile_key
              AND bay.revision=parent.properties->>'hardwareProfileVersion' AND bay.slot_key=d.mount_slot_key
            LEFT JOIN public.hardware_profile_extension ext ON ext.profile_key=h.profile_key AND ext.revision=h.revision
            LEFT JOIN racks r ON r.id=d.rack_id
            WHERE EXISTS(SELECT 1 FROM focus f WHERE
              (f.table_name='inventory_device' AND (f.row_id=d.id OR f.row_id=d.mount_parent_id)) OR
              (f.table_name='inventory_rack' AND f.row_id=d.rack_id)))
          SELECT CASE
          WHEN EXISTS(SELECT 1 FROM devices WHERE mount_parent_id IS NOT NULL GROUP BY mount_parent_id,mount_slot_key HAVING count(*)>1)
            OR EXISTS(SELECT 1 FROM devices WHERE mount_parent_id IS NULL AND mount_slot_key IN ('vertical-left','vertical-right')
              GROUP BY rack_id,mount_slot_key HAVING count(*)>1) THEN 'mount_slot_occupied'
          WHEN EXISTS(SELECT 1 FROM checked_devices d WHERE d.hardware_profile_key IS NULL
            AND (d.mount_parent_id IS NOT NULL OR d.mount_slot_key IS NOT NULL)) THEN 'mount_profile_incompatible'
          WHEN EXISTS(SELECT 1 FROM checked_devices d WHERE d.hardware_profile_key IS NOT NULL AND
            (d.mount_kind IS NULL OR d.mount_kind='rackContainer' OR
             (d.mount_kind IN ('wall','pole','din','floor','tabletop') AND
               (d.kind<>'endDevice' OR d.room_id IS NULL OR d.rack_id IS NOT NULL OR d.size_u IS NOT NULL
                 OR d.mount_parent_id IS NOT NULL OR d.mount_slot_key IS NOT NULL)) OR
             (d.mount_kind NOT IN ('wall','pole','din','floor','tabletop') AND
               (d.kind<>'rackEquipment' OR d.rack_id IS NULL OR d.room_id IS NOT NULL OR d.size_u IS DISTINCT FROM d.rack_units))))
            THEN 'mount_profile_incompatible'
          WHEN EXISTS(SELECT 1 FROM checked_devices d WHERE d.mount_kind IN ('desktop','sharedU') AND
            (d.mount_parent_id IS NULL OR d.parent_rack IS DISTINCT FROM d.rack_id OR d.grandparent IS NOT NULL
              OR d.parent_size IS NULL OR d.parent_size<=0 OR
              (d.mount_kind='desktop' AND (d.parent_kind IS DISTINCT FROM 'shelf' OR d.bay_key IS NULL)) OR
              (d.mount_kind='sharedU' AND (d.mount_slot_key IS DISTINCT FROM 'shared' OR
                (d.parent_keys IS NOT NULL AND jsonb_array_length(d.parent_keys)>0 AND NOT d.parent_keys ? COALESCE(d.parent_profile,''))))))
            THEN 'mount_support_invalid'
          WHEN EXISTS(SELECT 1 FROM checked_devices d WHERE d.mount_kind='desktop' AND
            (d.width_mm IS NULL OR d.height_mm IS NULL OR d.depth_mm IS NULL
              OR d.width_mm>d.bay_width OR d.height_mm>d.bay_height OR d.depth_mm>d.bay_depth))
            OR EXISTS(SELECT 1 FROM checked_devices d WHERE d.mount_kind='vertical0U' AND
              (d.height_mm IS NULL OR d.height_mm>d.rack_size*44.45)) THEN 'mount_dimensions_invalid'
          WHEN EXISTS(SELECT 1 FROM checked_devices d WHERE
            (d.mount_kind='vertical0U' AND (d.mount_parent_id IS NOT NULL OR d.mount_slot_key IS NULL
              OR d.mount_slot_key NOT IN ('vertical-left','vertical-right'))) OR
            (d.hardware_profile_key IS NOT NULL AND d.mount_kind NOT IN ('desktop','sharedU','vertical0U','wall','pole','din','floor','tabletop')
              AND (d.mount_parent_id IS NOT NULL OR d.mount_slot_key IS NOT NULL))) THEN 'mount_support_invalid'
          WHEN EXISTS(SELECT 1 FROM racks r LEFT JOIN public.hardware_definition h ON h.profile_key=r.hardware_profile_key
              AND h.revision=r.properties->>'hardwareProfileVersion' AND h.sealed
            LEFT JOIN public.hardware_profile_extension ext ON ext.profile_key=h.profile_key AND ext.revision=h.revision
            WHERE r.hardware_profile_key IS NOT NULL AND EXISTS(SELECT 1 FROM focus f WHERE f.table_name='inventory_rack' AND f.row_id=r.id)
              AND (h.mount_kind IS DISTINCT FROM 'rackContainer' OR r.size_u IS DISTINCT FROM (ext.metadata->'mounting'->>'capacityU')::integer))
            THEN 'mount_profile_incompatible'
          WHEN EXISTS(SELECT 1 FROM devices WHERE rack_id IS NOT NULL GROUP BY rack_id,sort_order HAVING count(*)>1)
            THEN 'inventory_order_changed'
          END
          """,ct,source);

        // Fixed connector/face/role metadata is still sealed. RJ45 alias and PoE
        // are independent historical values: compare family, never normalize them.
        await InversePhysicalRequire(db,tx,originalOperationId,targetAfterOriginal,"""
          SELECT CASE WHEN EXISTS(
            SELECT 1 FROM ports p JOIN devices d ON d.id=p.device_id JOIN port_groups g ON g.id=p.group_id
            LEFT JOIN public.hardware_group_template t ON t.profile_key=d.hardware_profile_key
              AND t.revision=d.properties->>'hardwareProfileVersion' AND t.group_key=p.properties->>'hardwareGroupKey'
            LEFT JOIN public.hardware_connector_template connector USING(profile_key,revision,group_key)
            LEFT JOIN public.hardware_group_extension ext USING(profile_key,revision,group_key)
            WHERE d.hardware_profile_key IS NOT NULL AND EXISTS(SELECT 1 FROM focus f WHERE
              (f.table_name='inventory_device' AND f.row_id=d.id) OR (f.table_name='inventory_port_group' AND f.row_id=g.id)
              OR (f.table_name='inventory_port' AND f.row_id=p.id)) AND
              (t.group_key IS NULL OR p.gn NOT BETWEEN 1 AND t.port_count OR p.face IS DISTINCT FROM t.face
                OR p.power_role IS DISTINCT FROM t.power_role OR g.type IS DISTINCT FROM CASE WHEN t.type='rj45_poe' THEN 'rj45' ELSE t.type END
                OR p.properties->'hardwareGroupKey' IS DISTINCT FROM to_jsonb(t.group_key)
                OR p.properties->'hardwarePortKey' IS DISTINCT FROM to_jsonb(t.group_key||':'||p.gn::text)
                OR p.properties->'hardwarePhysicalConnector' IS DISTINCT FROM to_jsonb(connector.physical_connector)
                OR p.properties->'hardwarePhysicalFace' IS DISTINCT FROM ext.metadata->'physicalFace'
                OR p.properties->'hardwareInterfaceRole' IS DISTINCT FROM ext.metadata->'interfaceRole'
                OR p.properties->'hardwareSignalRole' IS DISTINCT FROM ext.metadata->'signalRole'
                OR p.properties->'hardwarePowerSystem' IS DISTINCT FROM ext.metadata->'powerSystem'))
            THEN 'hardware_metadata_invalid' END
          """,ct,source);

        // Coordinator ruling after the observed status regression: retain forward
        // and V01 behavior by EFFECT. Pair's status check applies to establishing
        // or reconnecting endpoints; connectors also apply to an effective retype.
        // An intact cable may retain disabled/faulty during status/name/metadata
        // edits. PowerPair still applies to every affected existing link, exactly
        // like ValidateExistingPower. The legacy v1 code path is unchanged.
        // Read only the two power metadata keys, never arbitrary-precision numbers.
        await using var pairs=InversePhysicalQuery(db,tx,originalOperationId,targetAfterOriginal,"""
          SELECT a.type,a.status,a.face,a.power_role,
            jsonb_strip_nulls(jsonb_build_object('hardwarePowerSystem',a.properties->'hardwarePowerSystem',
              'declaredPowerSystem',a.properties->'declaredPowerSystem'))::text,
            b.type,b.status,b.face,b.power_role,
            jsonb_strip_nulls(jsonb_build_object('hardwarePowerSystem',b.properties->'hardwarePowerSystem',
              'declaredPowerSystem',b.properties->'declaredPowerSystem'))::text,
            da.hardware_profile_key IS NOT NULL OR db.hardware_profile_key IS NOT NULL,
            EXISTS(SELECT 1 FROM delta d WHERE d.table_name IN ('inventory_connection','inventory_connection_endpoint')
              AND d.row_id=c.id AND d.establishes_pair),
            EXISTS(SELECT 1 FROM delta d WHERE d.retypes_connector AND
              ((d.table_name='inventory_port' AND d.row_id IN (a.id,b.id)) OR
               (d.table_name='inventory_port_group' AND d.row_id IN (a.group_id,b.group_id))))
          FROM cables c JOIN endpoints ea ON ea.connection_id=c.id AND ea.ordinal=0
          JOIN endpoints eb ON eb.connection_id=c.id AND eb.ordinal=1
          JOIN ports a ON a.id=ea.port_id JOIN ports b ON b.id=eb.port_id
          JOIN devices da ON da.id=a.device_id JOIN devices db ON db.id=b.device_id
          WHERE EXISTS(SELECT 1 FROM delta d WHERE
            (d.table_name IN ('inventory_connection','inventory_connection_endpoint') AND d.row_id=c.id) OR
            (d.table_name='inventory_port' AND d.row_id IN (a.id,b.id)) OR
            (d.table_name='inventory_port_group' AND d.row_id IN (a.group_id,b.group_id)) OR
            (d.table_name='inventory_device' AND d.row_id IN (a.device_id,b.device_id)))
          ORDER BY c.id
          """,source);
        await using var pairRows=await pairs.ExecuteReaderAsync(ct);
        while(await pairRows.ReadAsync(ct))
        {
            string firstType=InventoryRules.PortType(pairRows.GetString(0)),secondType=InventoryRules.PortType(pairRows.GetString(5));
            bool establishesPair=pairRows.GetBoolean(11);
            if(establishesPair&&(InventoryRules.Status(pairRows.GetString(1))is "disabled" or "faulty"||InventoryRules.Status(pairRows.GetString(6))is "disabled" or "faulty"))
                throw new DomainError(409,"port_blocked");
            _=InventoryRules.Face(pairRows.GetString(2));_=InventoryRules.Face(pairRows.GetString(7));
            var first=new JsonObject{["type"]=firstType,["properties"]=JsonNode.Parse(pairRows.GetString(4))};
            var second=new JsonObject{["type"]=secondType,["properties"]=JsonNode.Parse(pairRows.GetString(9))};
            FamilyLRules.PowerPair(firstType,InventoryRules.PowerRole(pairRows.GetString(3)),PowerSystem(first),
                secondType,InventoryRules.PowerRole(pairRows.GetString(8)),PowerSystem(second));
            if(establishesPair||pairRows.GetBoolean(12))
                InventoryRules.RequireConnectorPair(firstType,secondType,pairRows.GetBoolean(10));
        }
        ct.ThrowIfCancellationRequested();
    }
}
