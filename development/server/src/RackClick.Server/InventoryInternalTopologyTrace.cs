using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using RackClick.Domain;

namespace RackClick.Server;

/// <summary>A documented cable or internal dependency, never evidence of live service.</summary>
public sealed record InventoryTraceHop(string Kind, Guid Id, Guid FromPortId, Guid ToPortId, Guid? DeviceId,
    InventoryViewPath[] FromRoute, InventoryViewPath[] ToRoute);
/// <summary>One bounded documentary path. Alternative AC inputs remain separate paths.</summary>
public sealed record InventoryTracePath(string Status, Guid[] PortIds, InventoryTraceHop[] Hops);
/// <summary>Revision-bound, authorized documentary trace. Service and energization are not measured.</summary>
public sealed record InventoryTrace(Guid CustomerId, long Revision, Guid OriginPortId, string Mode, string Status,
    InventoryTracePath[] Paths, string[] Warnings, string ServiceVerification)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Energization { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? ActiveFeed { get; init; }
}

public sealed partial class InventoryStore
{
    public Task<InventoryTrace> Trace(Actor actor, Guid customer, long expected, IQueryCollection query, CancellationToken ct)
    {
        if (query.Count != 2 || query.Any(p => p.Key is not ("portId" or "mode") || p.Value.Count != 1) ||
            !Guid.TryParse(query["portId"].ToString(), out Guid origin) || origin == Guid.Empty ||
            query["mode"].ToString() is not ("data" or "ac-upstream" or "ac-downstream"))
            throw new DomainError(422, "request_invalid");
        string mode = query["mode"].ToString();
        return ReadAuthorizedSnapshot(actor, customer, expected,
            (json, revision) => ProjectTrace(customer, revision, origin, mode, json, ct), ct);
    }

    private sealed record TraceEdge(string Kind, Guid Id, Guid From, Guid To, Guid? Device);
    private sealed record TraceState(Guid Port, string? PreviousKind, Guid[] Ports, InventoryTraceHop[] Hops);

    private static InventoryTrace ProjectTrace(Guid customer, long revision, Guid origin, string mode, string json, CancellationToken ct)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        static Guid Id(JsonElement value, string key = "id") => value.GetProperty(key).GetGuid();
        static string Text(JsonElement value, string key) => value.GetProperty(key).GetString()!;
        static Guid? Optional(JsonElement value, string key) => value.GetProperty(key).ValueKind == JsonValueKind.Null ? null : Id(value, key);
        Dictionary<Guid, JsonElement> Map(string key) => root.GetProperty(key).EnumerateArray().ToDictionary(p => Id(p));
        var sites = Map("sites"); var buildings = Map("buildings"); var rooms = Map("rooms");
        var racks = Map("racks"); var devices = Map("devices"); var ports = Map("ports");
        if (!ports.TryGetValue(origin, out var originPort)) throw new DomainError(404, "not_found");
        if ((mode == "data" && Text(originPort, "type") is "power" or "power_dc") ||
            (mode != "data" && Text(originPort, "type") != "power")) throw new DomainError(422, "trace_mode_incompatible");

        var routeCache = new Dictionary<(string Kind, Guid Id), InventoryViewPath[]>();
        InventoryViewPath[] Route(string kind, Guid id)
        {
            if (routeCache.TryGetValue((kind, id), out var cached)) return cached;
            JsonElement value = kind switch { "site" => sites[id], "building" => buildings[id], "room" => rooms[id],
                "rack" => racks[id], "device" => devices[id], _ => ports[id] };
            (string Kind, Guid? Id) parent = kind switch {
                "building" => ("site", Id(value, "siteId")), "room" => ("building", Id(value, "buildingId")),
                "rack" => ("room", Optional(value, "roomId")),
                "device" => Optional(value, "rackId") is Guid rack ? ("rack", rack) : ("room", Optional(value, "roomId")),
                "port" => ("device", Id(value, "deviceId")), _ => ("site", null) };
            var path = parent.Id.HasValue ? Route(parent.Kind, parent.Id.Value).ToList() : [];
            string name = kind == "port" ? Text(value, "label") : Text(value, "name");
            if (kind == "port" && name.Length == 0) name = value.GetProperty("gn").GetInt32().ToString(CultureInfo.InvariantCulture);
            path.Add(new(kind, id, name));
            return routeCache[(kind, id)] = path.ToArray();
        }

        var adjacency = new Dictionary<Guid, List<TraceEdge>>();
        void Edge(string kind, Guid id, Guid from, Guid to, Guid? device)
        {
            if (!adjacency.TryGetValue(from, out var list)) adjacency[from] = list = [];
            list.Add(new(kind, id, from, to, device));
        }
        bool AcCable(Guid from, Guid to) => Text(ports[from], "type") == "power" && Text(ports[to], "type") == "power" &&
            Text(ports[from], "powerRole") == (mode == "ac-upstream" ? "inlet" : "outlet") &&
            Text(ports[to], "powerRole") == (mode == "ac-upstream" ? "outlet" : "inlet");
        foreach (var cable in root.GetProperty("connections").EnumerateArray())
        {
            Guid from = Id(cable, "fromPortId"), to = Id(cable, "toPortId"), id = Id(cable);
            if (mode == "data")
            {
                if (Text(ports[from], "type") is "power" or "power_dc" || Text(ports[to], "type") is "power" or "power_dc") continue;
                Edge("cable", id, from, to, null); Edge("cable", id, to, from, null);
            }
            else
            {
                if (AcCable(from, to)) Edge("cable", id, from, to, null);
                if (AcCable(to, from)) Edge("cable", id, to, from, null);
            }
        }
        foreach (var (deviceId, device) in devices)
        {
            if (!device.GetProperty("properties").TryGetProperty(InternalTopologyKey, out var topology)) continue;
            foreach (var node in topology.GetProperty("nodes").EnumerateArray())
            {
                Guid nodeId = Id(node);
                if (mode == "data" && Text(node, "kind") == "data")
                {
                    var members = node.GetProperty("ports").EnumerateArray().Select(p => p.GetGuid()).ToArray();
                    Edge("data-step", nodeId, members[0], members[1], deviceId);
                    Edge("data-step", nodeId, members[1], members[0], deviceId);
                }
                else if (mode != "data" && Text(node, "kind") == "ac")
                    foreach (var input in node.GetProperty("inputs").EnumerateArray())
                        foreach (var output in node.GetProperty("outputs").EnumerateArray())
                        {
                            Guid from = mode == "ac-upstream" ? output.GetGuid() : input.GetGuid();
                            Guid to = mode == "ac-upstream" ? input.GetGuid() : output.GetGuid();
                            Edge("ac-dependency", nodeId, from, to, deviceId);
                        }
            }
        }
        var warnings = new SortedSet<string>(StringComparer.Ordinal);
        if (mode != "data") { warnings.Add("energization_not_verified"); warnings.Add("active_feed_not_determined"); }
        var paths = new List<InventoryTracePath>();
        var pending = new Queue<TraceState>(); pending.Enqueue(new(origin, null, [origin], []));
        int expansions = 0;
        bool UnknownContinuity(Guid port)
        {
            var terminal = ports[port]; var device = devices[Id(terminal, "deviceId")];
            if (mode != "data") return Text(terminal, "powerRole") == (mode == "ac-upstream" ? "outlet" : "inlet");
            if (Text(terminal, "type") is "fiber" or "sfp" or "sfp28" or "sfp56" or "qsfp" or "qsfpdd" or "sfpdd" or "cfp2" or "idc") return true;
            if (Text(device, "kind") == "dose") return true;
            var properties = device.GetProperty("properties");
            string? version = properties.TryGetProperty("hardwareProfileVersion", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            return InventoryHardwareProfiles.Find(device.GetProperty("hardwareProfileKey").GetString(), version)?.Passthrough is not null;
        }
        void Complete(TraceState state, string status) => paths.Add(new(status, state.Ports, state.Hops));
        while (pending.TryDequeue(out var state))
        {
            ct.ThrowIfCancellationRequested();
            if (++expansions > 4096 || paths.Count >= 63 && pending.Count != 0)
            {
                warnings.Add("limit_reached"); Complete(state, "limit_reached");
                if (expansions > 4096 || paths.Count >= 64) break;
                continue;
            }
            var port = ports[state.Port];
            if (Text(port, "status") != "free") warnings.Add("port_status:" + state.Port.ToString("D") + ":" + Text(port, "status"));
            if (port.GetProperty("poe").GetBoolean()) warnings.Add("poe_not_verified");
            var next = adjacency.TryGetValue(state.Port, out var edges) ? edges.Where(edge => state.PreviousKind is null ||
                (state.PreviousKind == "cable" ? edge.Kind != "cable" : edge.Kind == "cable"))
                .OrderBy(edge => edge.Kind, StringComparer.Ordinal).ThenBy(edge => edge.Id).ThenBy(edge => edge.To).ToArray() : [];
            if (next.Length == 0)
            {
                Complete(state, state.PreviousKind == "cable" ? (UnknownContinuity(state.Port) ? "continuity_not_documented" : "documented_path") : "open_end");
                continue;
            }
            // The inclusive budget permits a real terminal at exactly256
            // hops. Report truncation only when another hop would be needed.
            if (state.Hops.Length >= 256)
            { warnings.Add("limit_reached"); Complete(state, "limit_reached"); continue; }
            if (mode == "data" && state.PreviousKind is not null && next.Length > 1)
            { Complete(state, "ambiguous_topology"); continue; }
            foreach (var edge in next)
            {
                var hop = new InventoryTraceHop(edge.Kind, edge.Id, edge.From, edge.To, edge.Device, Route("port", edge.From), Route("port", edge.To));
                var child = new TraceState(edge.To, edge.Kind, [.. state.Ports, edge.To], [.. state.Hops, hop]);
                if (state.Ports.Contains(edge.To)) Complete(child, "cycle_detected"); else pending.Enqueue(child);
                if (paths.Count >= 64) { warnings.Add("limit_reached"); pending.Clear(); break; }
            }
        }
        string[] precedence = ["limit_reached", "ambiguous_topology", "cycle_detected", "continuity_not_documented", "documented_path", "open_end"];
        string status = warnings.Contains("limit_reached") ? "limit_reached" : precedence.First(s => paths.Any(p => p.Status == s));
        return new(customer, revision, origin, mode, status, paths.ToArray(), warnings.ToArray(), "not_verified")
        { Energization = mode == "data" ? null : "not_verified", ActiveFeed = mode == "data" ? null : "not_determined" };
    }
}
