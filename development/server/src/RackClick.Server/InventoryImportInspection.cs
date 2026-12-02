using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RackClick.Domain;

namespace RackClick.Server;

/// <summary>Read-only occurrence inspection of staged bytes. This projection is never input to an inventory command.</summary>
public sealed partial class InventoryStore
{
    private const int ImportInspectionRawLimit = 8192;
    private const int ImportInspectionRecordLimit = 100000;

    private sealed record ImportInspectionRow(int Index, string SourceKey, string Path, string Collection, JsonElement Value)
    {
        internal HashSet<string> OwnerKeys { get; } = new(StringComparer.Ordinal);
        internal List<ImportInspectionEndpoint> Endpoints { get; } = [];
    }
    private sealed record ImportInspectionEndpoint(string Field, int Ordinal, JsonElement Value, ImportInspectionReference Reference);
    private sealed class ImportInspectionReference(string key, string sourceKey, JsonElement value)
    {
        internal string Key { get; } = key;
        internal string SourceKey { get; } = sourceKey;
        internal JsonElement Value { get; } = value;
        internal int Uses { get; set; }
        internal int Owners { get; set; }
    }

    /// <summary>Reuses the original reader's actor/House/capability checks and returns no durable state changes.</summary>
    public async Task<JsonObject> ReadInventoryImportInspection(Actor actor, Guid stageId, string view, int offset, int limit, string? reference, CancellationToken ct)
    {
        ValidateImportInspectionQuery(view, offset, limit, reference);
        byte[] bytes = await ReadInventoryImportOriginal(actor, stageId, ct);
        ct.ThrowIfCancellationRequested();
        return BuildImportInspection(bytes, stageId, view, offset, limit, reference);
    }

    private static void ValidateImportInspectionQuery(string view, int offset, int limit, string? reference)
    {
        if (view is not ("records" or "connections" or "occupations") || offset < 0 || limit is < 1 or > 50 ||
            (view == "occupations" && !string.IsNullOrEmpty(reference)) ||
            (!string.IsNullOrEmpty(reference) && (reference.Length != 64 || reference.Any(c => c is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))))
            throw new DomainError(422, "request_invalid");
    }

    private static JsonObject BuildImportInspection(byte[] bytes, Guid stageId, string view, int offset, int limit, string? reference)
    {
        ValidateImportInspectionQuery(view, offset, limit, reference);
        var result = new JsonObject
        {
            ["kind"] = "inventoryImportInspection", ["inspectionVersion"] = 1, ["stageId"] = stageId.ToString("D"),
            ["originalSha256"] = Convert.ToHexStringLower(SHA256.HashData(bytes)), ["byteLength"] = bytes.Length,
            ["normalization"] = "notApplied", ["view"] = view, ["offset"] = offset, ["limit"] = limit,
            ["total"] = 0, ["nextOffset"] = null,
            ["parse"] = new JsonObject { ["validJson"] = false, ["code"] = "import_inspection_json_invalid", ["lineNumber"] = null, ["bytePositionInLine"] = null },
            ["recordsComplete"] = false, ["rawTextLimit"] = ImportInspectionRawLimit,
            ["counts"] = new JsonObject { ["records"] = 0, ["connections"] = 0, ["occupations"] = 0 }, ["items"] = new JsonArray()
        };
        int bom = bytes.AsSpan().StartsWith(new byte[] { 0xef, 0xbb, 0xbf }) ? 3 : 0;
        JsonDocument document;
        try
        {
            // JsonDocument can defer string decoding. Validate all UTF8 now without allocating a replacement-character string.
            _ = new UTF8Encoding(false, true).GetCharCount(bytes.AsSpan(bom));
            document = JsonDocument.Parse(bytes.AsMemory(bom));
        }
        catch (JsonException error)
        {
            result["parse"]!["lineNumber"] = error.LineNumber ?? 0;
            result["parse"]!["bytePositionInLine"] = error.BytePositionInLine ?? 0;
            return result;
        }
        catch (DecoderFallbackException error)
        {
            int position = Math.Clamp(error.Index, 0, bytes.Length - bom); long line = 0, column = 0;
            foreach (byte value in bytes.AsSpan(bom, position)) { if (value == 10) { line++; column = 0; } else column++; }
            result["parse"]!["lineNumber"] = line; result["parse"]!["bytePositionInLine"] = column;
            return result;
        }
        using (document)
        {
            var inspection = new ImportInspectionBuild(); inspection.Root(document.RootElement);
            result["parse"] = new JsonObject { ["validJson"] = true, ["code"] = inspection.Complete ? null : "import_inspection_record_limit", ["lineNumber"] = null, ["bytePositionInLine"] = null };
            result["recordsComplete"] = inspection.Complete;
            result["counts"] = new JsonObject { ["records"] = inspection.Rows.Count,
                ["connections"] = inspection.Rows.Count(row => ImportInspectionConnection(row.Collection)), ["occupations"] = inspection.References.Count };
            bool filtered = !string.IsNullOrEmpty(reference);
            if (view == "occupations")
            {
                var groups = inspection.References.Values;
                result["total"] = groups.Count;
                result["items"] = new JsonArray(groups.Skip(offset).Take(limit).Select(group => (JsonNode)ImportInspectionOccupation(group)).ToArray());
            }
            else
            {
                IEnumerable<ImportInspectionRow> rows = inspection.Rows;
                if (view == "connections") rows = rows.Where(row => ImportInspectionConnection(row.Collection));
                if (filtered) rows = rows.Where(row => view == "records" ? row.OwnerKeys.Contains(reference!) : row.Endpoints.Any(endpoint => endpoint.Reference.Key == reference));
                var selected = rows.ToArray(); result["total"] = selected.Length;
                result["items"] = new JsonArray(selected.Skip(offset).Take(limit).Select(row => (JsonNode)ImportInspectionRecord(row, view == "connections")).ToArray());
            }
            int total = result["total"]!.GetValue<int>();
            result["nextOffset"] = offset < total && total - offset > limit ? offset + limit : null;
        }
        return result;
    }

    private static bool ImportInspectionConnection(string collection) => collection is "connections" or "conns" or "crossConns";
    private static string ImportInspectionName(JsonProperty property)
    {
        try { return property.Name; }
        catch (InvalidOperationException) { return ""; } // A malformed escaped property name remains visible in the containing raw record/original.
    }
    private static bool ImportInspectionIdField(string field) => field is "id" or "fd" or "td" or "fp" or "tp" or "rackFrom" or "rackTo" || field.EndsWith("Id", StringComparison.Ordinal);
    private static string ImportInspectionRaw(JsonElement value, out int length)
    {
        string raw = value.GetRawText(); length = raw.Length;
        int size = Math.Min(length, ImportInspectionRawLimit);
        // Never introduce an invalid UTF16 string when the literal itself contains a supplementary character at the boundary.
        if (size < length && size > 0 && char.IsHighSurrogate(raw[size - 1]) && char.IsLowSurrogate(raw[size])) size--;
        return raw[..size];
    }
    private static JsonObject ImportInspectionOccupation(ImportInspectionReference group)
    {
        string raw = ImportInspectionRaw(group.Value, out int length);
        return new JsonObject { ["referenceKey"] = group.Key, ["sourceKey"] = group.SourceKey,
            ["rawReference"] = raw, ["referenceTruncated"] = raw.Length != length, ["uses"] = group.Uses, ["owners"] = group.Owners };
    }
    private static JsonObject ImportInspectionRecord(ImportInspectionRow row, bool endpoints)
    {
        string raw = ImportInspectionRaw(row.Value, out int length); var ids = new JsonArray();
        if (row.Value.ValueKind == JsonValueKind.Object)
        {
            int ordinal = 0;
            foreach (var property in row.Value.EnumerateObject())
            {
                string field = ImportInspectionName(property);
                if (ImportInspectionIdField(field))
                {
                    string id = ImportInspectionRaw(property.Value, out int idLength);
                    ids.Add(new JsonObject { ["field"] = field, ["ordinal"] = ordinal, ["rawJson"] = id, ["rawLength"] = idLength, ["rawTruncated"] = id.Length != idLength });
                }
                ordinal++;
            }
        }
        var value = new JsonObject { ["index"] = row.Index, ["sourceKey"] = row.SourceKey, ["path"] = row.Path,
            ["collection"] = row.Collection, ["valueKind"] = row.Value.ValueKind.ToString().ToLowerInvariant(),
            ["rawJson"] = raw, ["rawLength"] = length, ["rawTruncated"] = raw.Length != length, ["ids"] = ids };
        if (endpoints)
        {
            value["endpoints"] = new JsonArray(row.Endpoints.Select(endpoint =>
            {
                string reference = ImportInspectionRaw(endpoint.Value, out int referenceLength);
                return (JsonNode)new JsonObject { ["field"] = endpoint.Field, ["ordinal"] = endpoint.Ordinal,
                    ["referenceKey"] = endpoint.Reference.Key, ["rawReference"] = reference, ["referenceTruncated"] = reference.Length != referenceLength,
                    ["uses"] = endpoint.Reference.Uses, ["owners"] = endpoint.Reference.Owners };
            }).ToArray());
        }
        return value;
    }

    /// <summary>Keeps only occurrences and aggregate counts; raw DTOs are allocated for the requested page, never all 100000 records.</summary>
    private sealed class ImportInspectionBuild
    {
        internal List<ImportInspectionRow> Rows { get; } = [];
        internal Dictionary<string, ImportInspectionReference> References { get; } = new(StringComparer.Ordinal);
        internal bool Complete { get; private set; } = true;
        private int customers, racks;

        private ImportInspectionReference Reference(string scope, JsonElement value, bool native)
        {
            string identity, representation = value.ValueKind == JsonValueKind.String ? "decodedString" : "rawLiteral";
            try
            {
                identity = value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText();
                if (native && value.ValueKind == JsonValueKind.String && Guid.TryParse(identity, out var guid)) identity = guid.ToString("D");
            }
            catch (InvalidOperationException) { identity = value.GetRawText(); representation = "rawLiteral"; } // Invalid escaped surrogate: retain the literal, never U+FFFD.
            string key = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new[]
                { "RackClickImportInspection-v1", scope, value.ValueKind.ToString(), representation, identity })));
            if (!References.TryGetValue(key, out var group)) References.Add(key, group = new(key, scope, value));
            return group;
        }
        private ImportInspectionRow? Add(JsonElement value, string collection, string sourceKey, string scope, string path, bool native)
        {
            if (Rows.Count >= ImportInspectionRecordLimit) { Complete = false; return null; }
            var row = new ImportInspectionRow(Rows.Count, sourceKey, path, collection, value); Rows.Add(row);
            if (value.ValueKind != JsonValueKind.Object) return row;
            int ordinal = 0;
            foreach (var property in value.EnumerateObject())
            {
                string field = ImportInspectionName(property);
                if (collection == "ports" && field == "id")
                {
                    var group = Reference(scope, property.Value, native);
                    // A row with repeated identical id properties remains one owner occurrence. Different IDs retain all matches.
                    if (row.OwnerKeys.Add(group.Key)) group.Owners++;
                }
                if (ImportInspectionConnection(collection) && (native ? field is "fromPortId" or "toPortId" : field is "fp" or "tp"))
                {
                    var group = Reference(scope, property.Value, native); group.Uses++;
                    row.Endpoints.Add(new(field, ordinal, property.Value, group));
                }
                ordinal++;
            }
            return row;
        }
        private void Collection(JsonElement value, string collection, string sourceKey, string scope, string path, bool native, Action<JsonElement, string>? child = null)
        {
            if (!Complete) return;
            if (value.ValueKind != JsonValueKind.Array)
            {
                if (Add(value, collection, sourceKey, scope, path, native) is not null) child?.Invoke(value, path);
                return;
            }
            int index = 0;
            foreach (var item in value.EnumerateArray())
            {
                string rowPath = path + "/i" + index++;
                if (Add(item, collection, sourceKey, scope, rowPath, native) is null) return;
                child?.Invoke(item, rowPath);
                if (!Complete) return;
            }
        }
        private static IEnumerable<(JsonElement Value, string Name, string Path)> Properties(JsonElement value, string path)
        {
            if (value.ValueKind != JsonValueKind.Object) yield break;
            int ordinal = 0;
            foreach (var property in value.EnumerateObject())
            {
                string name = ImportInspectionName(property);
                yield return (property.Value, name, path + "/p" + ordinal++ + ":" + name);
            }
        }
        private string NativeKey(JsonElement customer)
        {
            string id = "unknown";
            foreach (var property in Properties(customer, "$"))
                if ((property.Name is "id" or "customerId") && property.Value.ValueKind == JsonValueKind.String)
                {
                    try { if (Guid.TryParse(property.Value.GetString(), out var guid)) { id = guid.ToString("D"); break; } }
                    catch (InvalidOperationException) { }
                }
            // Even repeated original customer UUIDs are distinct source occurrences, never merged scopes.
            return "nativecustomer:" + customers++ + ":" + id;
        }
        private void NativeInventory(JsonElement value, string key, string path)
        {
            foreach (var property in Properties(value, path))
            {
                if (!Complete) return;
                if (DataCollections.Contains(property.Name, StringComparer.Ordinal)) Collection(property.Value, property.Name, key, key, property.Path, true);
            }
        }
        private void NativeCustomer(JsonElement value, string path)
        {
            string key = NativeKey(value);
            if (Add(value, "customers", key, key, path, true) is null) return;
            foreach (var property in Properties(value, path))
                if (property.Name == "inventory") NativeInventory(property.Value, key, property.Path);
        }
        private void Rc9Device(JsonElement value, string key, string path)
        {
            foreach (var property in Properties(value, path))
                if (property.Name == "ports") Collection(property.Value, "ports", key, "rc9project", property.Path, false);
        }
        private void Rc9Rack(JsonElement value, string path)
        {
            string key = "rc9rack:" + racks++;
            if (Add(value, "racks", key, "rc9project", path, false) is null) return;
            Rc9RackContents(value, key, path);
        }
        private void Rc9RackContents(JsonElement value, string key, string path)
        {
            foreach (var property in Properties(value, path))
            {
                if (!Complete) return;
                if (property.Name == "devs") Collection(property.Value, "devs", key, "rc9project", property.Path, false, (device, devicePath) => Rc9Device(device, key, devicePath));
                if (property.Name == "conns") Collection(property.Value, "conns", key, "rc9project", property.Path, false);
            }
        }
        private void SourceCollection(JsonElement value, string path, Action<JsonElement, string> source)
        {
            if (value.ValueKind != JsonValueKind.Array) { source(value, path); return; }
            int index = 0;
            foreach (var item in value.EnumerateArray())
            {
                source(item, path + "/i" + index++);
                if (!Complete) return;
            }
        }
        internal void Root(JsonElement value)
        {
            bool singleNative = Properties(value, "$").Any(property => property.Name == "inventory");
            bool singleRack = Properties(value, "$").Any(property => property.Name is "devs" or "conns");
            if (singleNative) NativeCustomer(value, "$");
            if (singleRack) Rc9Rack(value, "$");
            foreach (var property in Properties(value, "$"))
            {
                if (!Complete) return;
                if (property.Name == "customers") SourceCollection(property.Value, property.Path, NativeCustomer);
                if (property.Name == "racks") SourceCollection(property.Value, property.Path, Rc9Rack);
                if (property.Name == "crossConns") Collection(property.Value, "crossConns", "rc9project", "rc9project", property.Path, false);
            }
        }
    }
}
