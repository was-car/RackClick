using System.Text.Json.Nodes;
using RackClick.Domain;
using static RackClick.Server.InventoryJson;

namespace RackClick.Server;

public sealed partial class InventoryStore
{
    // Transport may carry the reserved typed device field only with an explicit
    // feature/version boundary. Ordinary metadata keeps its existing quota.
    private static string InventoryDataDeviceProperties(JsonObject device)
    {
        var ordinary = device.DeepClone().AsObject();
        ordinary["properties"]!.AsObject().Remove(InternalTopologyKey);
        return Properties(ordinary);
    }

    internal static JsonObject RemapInternalTopologyForDuplicate(JsonObject properties, IReadOnlyDictionary<Guid, Guid> portMap)
    {
        var copy = properties.DeepClone().AsObject();
        if (copy[InternalTopologyKey] is not JsonObject topology || topology["nodes"] is not JsonArray nodes)
            throw new DomainError(422, "internal_topology_invalid");
        foreach (var item in nodes)
        {
            var node = item as JsonObject ?? throw new DomainError(422, "internal_topology_invalid");
            node["id"] = Guid.NewGuid().ToString("D");
            foreach (string field in new[] { "ports", "inputs", "outputs" })
                if (node[field] is JsonArray members)
                    for (int i = 0; i < members.Count; i++)
                    {
                        if (!Guid.TryParse(members[i]?.GetValue<string>(), out var old) || !portMap.TryGetValue(old, out var replacement))
                            throw new DomainError(422, "internal_topology_reference_invalid");
                        members[i] = replacement.ToString("D");
                    }
        }
        return copy;
    }
}
