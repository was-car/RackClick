using System.Text;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using static RackClick.Server.InventoryJson;

namespace RackClick.Server;

public sealed partial class InventoryStore
{
    internal const string InternalTopologyKey = "rackclickInternalTopologyV1";

    private static Guid TopologyId(JsonObject value, string key)
        => value[key] is JsonValue scalar && (scalar.TryGetValue<Guid>(out var id) ||
            scalar.TryGetValue<string>(out var text) && Guid.TryParse(text, out id)) && id != Guid.Empty
            ? id : throw new DomainError(422, "internal_topology_invalid");

    private static void TopologyFields(JsonObject value, params string[] fields)
    {
        if (value.Count != fields.Length || value.Any(p => !fields.Contains(p.Key, StringComparer.Ordinal)))
            throw new DomainError(422, "internal_topology_invalid");
    }

    private static JsonObject ParseInternalTopology(JsonNode? input)
    {
        if (input is not JsonObject document) throw new DomainError(422, "internal_topology_invalid");
        TopologyFields(document, "version", "nodes");
        _ = Integer(document, "version", 1, 1);
        var nodes = Array(document, "nodes", 256);
        var nodeIds = new HashSet<Guid>();
        var members = new HashSet<Guid>();
        foreach (var item in nodes)
        {
            if (item is not JsonObject node) throw new DomainError(422, "internal_topology_invalid");
            string kind = String(node, "kind"), source = String(node, "source");
            if (!nodeIds.Add(TopologyId(node, "id")) || source is not ("manual" or "catalog"))
                throw new DomainError(422, "internal_topology_invalid");
            _ = Names.Validate(String(node, "name"), 120);
            Guid[] ports;
            if (kind == "data")
            {
                TopologyFields(node, "id", "kind", "name", "source", "ports");
                ports = Ids(node, "ports");
                if (ports.Length != 2) throw new DomainError(422, "internal_topology_invalid");
            }
            else if (kind == "ac")
            {
                TopologyFields(node, "id", "kind", "name", "source", "inputs", "outputs", "selection");
                var inputs = Ids(node, "inputs"); var outputs = Ids(node, "outputs");
                if (source != "manual" || String(node, "selection") != "unknown" || inputs.Length is < 1 or > 8 || outputs.Length is < 1 or > 256)
                    throw new DomainError(422, "internal_topology_invalid");
                ports = inputs.Concat(outputs).ToArray();
            }
            else throw new DomainError(422, "internal_topology_invalid");
            foreach (var port in ports)
                if (!members.Add(port)) throw new DomainError(422, "internal_topology_terminal_reused");
        }
        if (members.Count > 512 || Encoding.UTF8.GetByteCount(document.ToJsonString()) > 65536)
            throw new DomainError(422, "internal_topology_too_large");
        return document.DeepClone().AsObject();
    }

    // Archive previews use the same closed document and physical membership rules
    // before inserting rows. PostgreSQL repeats validation against final rows.
    internal static JsonObject ValidateInternalTopologyArchive(JsonObject device, IReadOnlyDictionary<Guid, JsonObject> ports)
    {
        JsonObject topology = ParseInternalTopology(device["properties"]?[InternalTopologyKey]);
        Guid deviceId = TopologyId(device, "id");
        string? profileKey = (device["hardwareProfileKey"] ?? device["hardware_profile_key"])?.GetValue<string>();
        string? revision = device["properties"]?["hardwareProfileVersion"]?.GetValue<string>();
        var profile = InventoryHardwareProfiles.Find(profileKey, revision);
        foreach (var item in (JsonArray)topology["nodes"]!)
        {
            var node = item!.AsObject();
            string kind = String(node, "kind"), source = String(node, "source");
            Guid[] ids = kind == "data" ? Ids(node, "ports") : Ids(node, "inputs").Concat(Ids(node, "outputs")).ToArray();
            var members = ids.Select(id => ports.TryGetValue(id, out var port) &&
                TopologyId(port, port.ContainsKey("deviceId") ? "deviceId" : "device_id") == deviceId
                    ? port : throw new DomainError(422, "internal_topology_invalid")).ToArray();
            if (kind == "data")
            {
                string first = InventoryRules.Family(String(members[0], "type"));
                string second = InventoryRules.Family(String(members[1], "type"));
                if (!((first == "rj45" && second is "rj45" or "idc") || first == "idc" && second == "rj45"))
                    throw new DomainError(422, "internal_topology_invalid");
                if (source == "manual")
                {
                    if (profileKey is not null) throw new DomainError(422, "internal_topology_invalid");
                }
                else
                {
                    var mapping = profile?.Passthrough ?? throw new DomainError(422, "internal_topology_invalid");
                    bool Match(JsonObject a, JsonObject b)
                    {
                        string? ga = a["properties"]?["hardwareGroupKey"]?.GetValue<string>();
                        string? gb = b["properties"]?["hardwareGroupKey"]?.GetValue<string>();
                        string? pa = a["properties"]?["hardwarePortKey"]?.GetValue<string>();
                        string? pb = b["properties"]?["hardwarePortKey"]?.GetValue<string>();
                        return ga == mapping.FrontGroupKey && gb == mapping.RearGroupKey &&
                            Enumerable.Range(1, mapping.Count).Any(n => pa == ga + ":" + n && pb == gb + ":" + n);
                    }
                    if (!Match(members[0], members[1]) && !Match(members[1], members[0]))
                        throw new DomainError(422, "internal_topology_invalid");
                }
            }
            else
            {
                int inputCount = Ids(node, "inputs").Length;
                for (int i = 0; i < members.Length; i++)
                {
                    string role = String(members[i], members[i].ContainsKey("powerRole") ? "powerRole" : "power_role");
                    if (String(members[i], "type") != "power" || role != (i < inputCount ? "inlet" : "outlet"))
                        throw new DomainError(422, "internal_topology_invalid");
                }
            }
        }
        return topology;
    }

    private static async Task<string> InternalTopologyProperties(NpgsqlConnection db, NpgsqlTransaction tx, Actor actor,
        Guid customer, JsonObject before, JsonNode? input, string properties, CancellationToken ct)
    {
        Guid device = Id(before, "id");
        JsonObject topology;
        if (input is JsonObject request && request.ContainsKey("fromCatalog"))
        {
            TopologyFields(request, "fromCatalog");
            if (!Boolean(request, "fromCatalog")) throw new DomainError(422, "internal_topology_invalid");
            if (before["properties"]?[InternalTopologyKey]?["nodes"] is JsonArray existing && existing.Count != 0)
                throw new DomainError(409, "internal_topology_exists");
            string? key = before["hardware_profile_key"]?.GetValue<string>();
            string? version = before["properties"]?["hardwareProfileVersion"]?.GetValue<string>();
            var compiled = InventoryHardwareProfiles.Find(key, version) ?? throw new DomainError(422, "internal_topology_catalog_unavailable");
            var profile = await ReadHardwareDefinition(db, tx, compiled, ct);
            var mapping = profile.Passthrough ?? throw new DomainError(422, "internal_topology_catalog_unavailable");
            var nodes = new JsonArray();
            // Physical group key plus declared ordinal is scoped to this exact sealed revision.
            // A free-form gn, face or declaredPassthrough extension is never authority.
            await using var query = Cmd(db, tx, """
                SELECT p.id,p.properties->>'hardwarePortKey',p.properties->>'hardwareGroupKey'
                FROM inventory_port p JOIN inventory_port_group g ON g.id=p.group_id
                  AND g.systemhaus_id=p.systemhaus_id AND g.customer_id=p.customer_id AND g.device_id=p.device_id
                WHERE p.systemhaus_id=@house AND p.customer_id=@customer AND p.device_id=@device
                """, ("house", actor.HouseId), ("customer", customer), ("device", device));
            var ports = new Dictionary<(string Group, string Port), Guid>();
            await using (var rows = await query.ExecuteReaderAsync(ct))
                while (await rows.ReadAsync(ct))
                {
                    if (rows.IsDBNull(1) || rows.IsDBNull(2)) continue;
                    if (!ports.TryAdd((rows.GetString(2), rows.GetString(1)), rows.GetGuid(0)))
                        throw new DomainError(409, "internal_topology_catalog_mismatch");
                }
            for (int ordinal = 1; ordinal <= mapping.Count; ordinal++)
            {
                if (!ports.TryGetValue((mapping.FrontGroupKey, mapping.FrontGroupKey + ":" + ordinal), out Guid front) ||
                    !ports.TryGetValue((mapping.RearGroupKey, mapping.RearGroupKey + ":" + ordinal), out Guid rear))
                    throw new DomainError(409, "internal_topology_catalog_mismatch");
                nodes.Add(new JsonObject { ["id"] = Guid.NewGuid(), ["kind"] = "data", ["name"] = "Pass-through " + ordinal,
                    ["source"] = "catalog", ["ports"] = new JsonArray(front.ToString("D"), rear.ToString("D")) });
            }
            topology = ParseInternalTopology(new JsonObject { ["version"] = 1, ["nodes"] = nodes });
        }
        else topology = ParseInternalTopology(input);
        await using var validation = Cmd(db, tx,
            "SELECT public.rc_internal_topology_valid(@house,@customer,@device,CAST(@topology AS jsonb))",
            ("house", actor.HouseId), ("customer", customer), ("device", device), ("topology", topology.ToJsonString()));
        if (await validation.ExecuteScalarAsync(ct) is not true)
            throw new DomainError(422, "internal_topology_invalid");
        var result = JsonNode.Parse(properties)!.AsObject();
        // Keep the explicit empty document as the recorded removal intent. It
        // has no edges and does not block a later catalog materialization.
        result[InternalTopologyKey] = topology;
        return result.ToJsonString();
    }
}
