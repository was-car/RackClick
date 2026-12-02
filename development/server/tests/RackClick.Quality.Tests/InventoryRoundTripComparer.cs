using System.Text.Json.Nodes;
using System.Security.Cryptography;

namespace RackClick.Quality.Tests;

// Test oracle: no production converter, reflection, recursive UUID substitution,
// extension pruning, or generic array sorting. Only these typed identities move.
internal static class InventoryRoundTripComparer
{
    internal static readonly string[] Collections = ["sites", "buildings", "rooms", "racks", "devices", "portGroups", "ports", "connections"];
    private const string Topology = "rackclickInternalTopologyV1";

    // The global RC9 context travels as a separate exact original. The explicit
    // pairing binds both payloads, both plans/maps, and all source/destination stages.
    internal static IReadOnlyList<string> CompanionDifferences(byte[] current, byte[]? original,
        JsonObject sourceOriginalStage, JsonObject sourcePlan, JsonObject destinationCurrentStage,
        JsonObject destinationPlan, JsonObject? destinationOriginalStage, JsonObject link)
    {
        var differences = new List<string>();
        if (original is null || destinationOriginalStage is null) { differences.Add("Missing original companion"); return differences; }
        string Digest(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
        void Same(string key, JsonNode? expected)
        { if (!link.ContainsKey(key) || !JsonNode.DeepEquals(expected, link[key])) differences.Add("Companion link: " + key); }
        void HashMatches(JsonObject document, string key, string expected)
        { if (document[key]?.GetValue<string>() != expected) differences.Add("Companion digest: " + key); }
        string currentHash = Digest(current), originalHash = Digest(original);
        Same("currentSha256", JsonValue.Create(currentHash));
        Same("originalSha256", JsonValue.Create(originalHash));
        Same("originalByteLength", JsonValue.Create(original.Length));
        Same("sourceOriginalStageId", sourceOriginalStage["stageId"]);
        Same("sourcePlanId", sourcePlan["planId"]); Same("sourcePlanSha256", sourcePlan["planSha256"]); Same("sourceIdentityMap", sourcePlan["identityMap"]);
        Same("destinationCurrentStageId", destinationCurrentStage["stageId"]);
        Same("destinationPlanId", destinationPlan["planId"]); Same("destinationPlanSha256", destinationPlan["planSha256"]); Same("destinationIdentityMap", destinationPlan["identityMap"]);
        Same("destinationOriginalStageId", destinationOriginalStage["stageId"]);
        foreach (var stage in new[] { sourceOriginalStage, destinationCurrentStage, destinationOriginalStage })
            if (!Guid.TryParse(stage["stageId"]?.GetValue<string>(), out var id) || id == Guid.Empty) differences.Add("Companion stage UUID invalid");
        foreach (var plan in new[] { sourcePlan, destinationPlan })
        {
            if (!Guid.TryParse(plan["planId"]?.GetValue<string>(), out var id) || id == Guid.Empty) differences.Add("Companion plan UUID invalid");
            string? digest = plan["planSha256"]?.GetValue<string>();
            if (digest is null || digest.Length != 64 || digest.Any(c => !char.IsAsciiHexDigit(c))) differences.Add("Companion plan digest invalid");
        }
        HashMatches(sourceOriginalStage, "originalSha256", originalHash); HashMatches(sourcePlan, "originalSha256", originalHash);
        HashMatches(destinationOriginalStage, "originalSha256", originalHash);
        HashMatches(destinationCurrentStage, "originalSha256", currentHash); HashMatches(destinationPlan, "originalSha256", currentHash);
        if (!JsonNode.DeepEquals(sourcePlan["stageId"], sourceOriginalStage["stageId"]) || !JsonNode.DeepEquals(destinationPlan["stageId"], destinationCurrentStage["stageId"]))
            differences.Add("Companion plan/stage association");
        if (sourceOriginalStage["byteLength"]?.GetValue<int>() != original.Length || destinationOriginalStage["byteLength"]?.GetValue<int>() != original.Length)
            differences.Add("Companion original length");
        if (destinationCurrentStage["byteLength"]?.GetValue<int>() != current.Length) differences.Add("Companion current length");
        return differences;
    }

    internal static IReadOnlyList<string> Differences(JsonObject source, JsonObject target, JsonObject? persistedPlan = null)
    {
        var expected = source.DeepClone().AsObject();
        var actual = target.DeepClone().AsObject();
        var map = persistedPlan?["identityMap"]?.AsArray().ToDictionary(
            n => (S(n!, "kind"), S(n!, "sourceKey"), S(n!, "sourceId")), n => S(n!, "targetId"));
        string Map(string kind, string customer, string id) => map is null ? id :
            map.TryGetValue((kind, "nativecustomer:" + customer, id), out var value) ? value :
            throw new InvalidOperationException("Missing persisted identity: " + kind + "/" + id);

        void Inventory(JsonObject inventory, string customer)
        {
            foreach (string collection in Collections)
            foreach (var item in inventory[collection]!.AsArray())
            {
                var row = item!.AsObject(); string original = S(row, "id");
                row["id"] = Map(collection, customer, original);
                void Reference(string field, string kind)
                { if (row[field] is not null) row[field] = Map(kind, customer, S(row, field)); }
                switch (collection)
                {
                    case "buildings": Reference("siteId", "sites"); break;
                    case "rooms": Reference("buildingId", "buildings"); break;
                    case "racks": Reference("roomId", "rooms"); break;
                    case "devices":
                        Reference("rackId", "racks"); Reference("roomId", "rooms"); Reference("mountParentId", "devices");
                        if (row["properties"]?[Topology] is JsonObject topology)
                        foreach (var entry in topology["nodes"]!.AsArray())
                        {
                            var node = entry!.AsObject();
                            if (map is not null) node["id"] = Map("topologyNodes", customer, original + "/" + S(node, "id"));
                            foreach (string field in new[] { "ports", "inputs", "outputs" })
                                if (node[field] is JsonArray ports)
                                    for (int i = 0; i < ports.Count; i++) ports[i] = Map("ports", customer, ports[i]!.GetValue<string>());
                        }
                        break;
                    case "portGroups": Reference("deviceId", "devices"); break;
                    case "ports": Reference("deviceId", "devices"); Reference("groupId", "portGroups"); break;
                    case "connections": Reference("fromPortId", "ports"); Reference("toPortId", "ports"); break;
                }
            }
        }

        if (S(expected, "kind") == "RackClickInventoryBackup")
        {
            foreach (var entry in expected["customers"]!.AsArray())
            {
                var customer = entry!.AsObject(); string original = S(customer, "id");
                Inventory(customer["inventory"]!.AsObject(), original);
                customer["id"] = Map("customers", original, original);
                if (persistedPlan is not null)
                {
                    customer["revision"] = 1;
                    customer["name"] = persistedPlan["customers"]!.AsArray().Single(c => S(c!, "id") == S(customer, "id"))!["name"]!.DeepClone();
                }
            }
            // Backup generation time is the sole time exception; cable createdAt stays exact.
            NormalizeArchiveTime(expected); NormalizeArchiveTime(actual);
        }
        else
        {
            string original = S(expected, "customerId");
            Inventory(expected["inventory"]!.AsObject(), original);
            expected["customerId"] = Map("customers", original, original);
            if (expected.ContainsKey("rackId")) expected["rackId"] = Map("racks", original, S(expected, "rackId"));
            if (persistedPlan is not null) expected["revision"] = 1;
        }
        CanonicalCollections(expected); CanonicalCollections(actual);
        var differences = new List<string>(); Compare(expected, actual, "$", differences); return differences;
    }

    private static void NormalizeArchiveTime(JsonObject document)
    {
        if (document["createdAt"] is JsonValue value && value.TryGetValue<string>(out string? text) &&
            DateTimeOffset.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var time) && time.Offset == TimeSpan.Zero)
            document["createdAt"] = "<archive-createdAt>";
    }

    private static void CanonicalCollections(JsonObject document)
    {
        void Sort(JsonObject owner, string key)
        {
            if (owner[key] is not JsonArray rows) return;
            // Duplicate IDs remain duplicate rows and cannot compare equal to a unique collection.
            owner[key] = new JsonArray(rows.OrderBy(n => S(n!, "id"), StringComparer.Ordinal).Select(n => n!.DeepClone()).ToArray());
        }
        void Inventory(JsonObject inventory) { foreach (string key in Collections) Sort(inventory, key); }
        if (document["customers"] is JsonArray customers)
        {
            foreach (var customer in customers) Inventory(customer!["inventory"]!.AsObject());
            Sort(document, "customers");
        }
        else Inventory(document["inventory"]!.AsObject());
    }

    private static void Compare(JsonNode? expected, JsonNode? actual, string path, List<string> differences)
    {
        if (differences.Count >= 30 || JsonNode.DeepEquals(expected, actual)) return;
        if (expected is JsonObject left && actual is JsonObject right)
        {
            foreach (string key in left.Select(p => p.Key).Union(right.Select(p => p.Key)).Order(StringComparer.Ordinal))
                if (!left.ContainsKey(key) || !right.ContainsKey(key)) differences.Add(path + "." + key + ": missing field");
                else Compare(left[key], right[key], path + "." + key, differences);
        }
        else if (expected is JsonArray a && actual is JsonArray b)
        {
            if (a.Count != b.Count) differences.Add(path + ": different row/array count");
            for (int i = 0; i < Math.Min(a.Count, b.Count); i++) Compare(a[i], b[i], path + "[" + i + "]", differences);
        }
        else differences.Add(path + ": different value or type");
    }

    private static string S(JsonNode node, string key) => node[key]!.GetValue<string>();
}
