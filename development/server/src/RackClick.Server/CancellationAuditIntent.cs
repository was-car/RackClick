using System.Text.Json;
using System.Text.Json.Nodes;

namespace RackClick.Server;

/// <summary>Bounded internal UUID intent, not execution validation or proof of existence.
/// Cancellation deliberately does not execute/validate the original command.
/// Unknown commands, arbitrary keys, names, definitions and secrets are never copied.</summary>
internal static class CancellationAuditIntent
{
    private const int MaximumIds = 256;

    public static JsonObject Capture(string type, JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object) return new JsonObject();
        var projection = new Projection();
        string[] fields = type switch
        {
            "site.update" or "site.delete" or "building.delete" or "room.delete" or "rack.delete" or "rack.duplicate"
                or "device.update" or "device.delete" => ["id"],
            "building.create" => ["siteId"],
            "building.update" => ["id", "siteId"],
            "room.create" => ["buildingId"],
            "room.update" => ["id", "buildingId"],
            "rack.create" or "rack.createHardware" => ["roomId"],
            "rack.update" or "rack.assignRoom" => ["id", "roomId"],
            "device.create" or "device.createFromCatalog" => ["rackId", "roomId"],
            "device.move" => ["id", "rackId", "roomId"],
            "device.reorder" => ["rackId"],
            "device.createHardware" => ["rackId", "roomId", "mountParentId"],
            "device.createFromPrivateTemplate" or "device.createFromSharedTemplate" => ["templateId", "rackId", "roomId"],
            "ports.update" => ["deviceId", "groupId"],
            "device.editPortGroups" => ["deviceId"],
            "connections.create" => ["fromPortId", "toPortId"],
            "connections.update" or "connections.disconnect" => ["connectionId"],
            "connections.reconnect" => ["connectionId", "keepPortId", "newPortId"],
            "operations.compensate" or "operations.redo" => ["operationId"],
            _ => []
        };
        foreach (string field in fields) projection.Id(payload, projection.Value, field);
        if (type is "device.reorder" or "devices.delete") projection.Ids(payload, projection.Value, "deviceIds");
        if (type == "ports.update") projection.Ids(payload, projection.Value, "portIds");
        if (type is "connections.create" or "connections.createBatch" or "connections.reconnect")
            projection.Ids(payload, projection.Value, "confirmedReservedPortIds");
        if (type == "connections.createBatch") projection.Objects(payload, "pairs", false);
        if (type == "device.editPortGroups")
        {
            projection.Ids(payload, projection.Value, "removedPortIds");
            projection.Objects(payload, "groups", true);
        }
        if (projection.Limited)
        {
            projection.Value["idLimit"] = MaximumIds;
            projection.Value["limited"] = true;
        }
        return projection.Value;
    }

    private static bool Uuid(JsonElement value, out Guid id)
    {
        id = Guid.Empty;
        return value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out id) && id != Guid.Empty;
    }

    private sealed class Projection
    {
        public JsonObject Value { get; } = new();
        public bool Limited { get; private set; }
        private int remaining = MaximumIds;

        public void Id(JsonElement source, JsonObject target, string key)
        {
            if (!source.TryGetProperty(key, out var value) || !Uuid(value, out Guid id)) return;
            if (remaining == 0) { Limited = true; return; }
            target[key] = id; remaining--;
        }

        public void Ids(JsonElement source, JsonObject target, string key)
        {
            if (!source.TryGetProperty(key, out var array) || array.ValueKind != JsonValueKind.Array) return;
            // Ill-typed arrays cannot be interpreted as a known UUID field.
            foreach (var value in array.EnumerateArray()) if (!Uuid(value, out _)) return;
            var result = new JsonArray();
            foreach (var value in array.EnumerateArray())
            {
                if (remaining == 0) { Limited = true; break; }
                _ = Uuid(value, out Guid id); result.Add(JsonValue.Create(id)); remaining--;
            }
            target[key] = result;
        }

        public void Objects(JsonElement source, string key, bool groups)
        {
            if (!source.TryGetProperty(key, out var array) || array.ValueKind != JsonValueKind.Array) return;
            var result = new JsonArray();
            foreach (var value in array.EnumerateArray())
            {
                if (value.ValueKind != JsonValueKind.Object) continue;
                var item = new JsonObject();
                int before = remaining;
                if (groups) { Id(value, item, "id"); Ids(value, item, "retainedPortIds"); }
                else { Id(value, item, "fromPortId"); Id(value, item, "toPortId"); }
                if (remaining != before) result.Add(item);
            }
            Value[key] = result;
        }
    }
}
