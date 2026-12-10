using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RackClick.Domain;
using static RackClick.Server.InventoryJson;

namespace RackClick.Server;

/// <summary>Pure, inventory-only conversion. Exact uploaded bytes belong to durable staging, never to this projection.</summary>
public sealed partial class InventoryStore
{
    private sealed record ImportSource(string Format, JsonArray Sources, string[] BlockingCodes,JsonArray DocumentSources);
    private sealed record PreparedImport(ParsedInventoryData Archive, JsonArray CustomerPlan, JsonArray IdentityMap, string Format);
    private const string ImportEpoch = "1970-01-01T00:00:00Z";
    private static readonly string[] Rc9ImportTypes = ["rj45", "rj45_poe", "sfp", "sfp28", "qsfp", "mgmt", "console", "power", "usb_a", "usb_c"];

    private static JsonObject ImportObject(byte[] bytes)
    {
        if (bytes.Length > InventoryDataMaximumBytes) throw new DomainError(422, "inventory_archive_too_large");
        // A BOM is an encoding marker only. The caller still retains the complete original byte sequence.
        int offset = bytes.AsSpan().StartsWith(new byte[] { 0xef, 0xbb, 0xbf }) ? 3 : 0;
        using var document = JsonDocument.Parse(bytes.AsMemory(offset));
        return Object(document.RootElement);
    }

    private static string ImportFormat(JsonObject root)
    {
        if (root.ContainsKey("kind"))
        {
            string kind = String(root, "kind");
            if (kind is not ("RackClickInventoryBackup" or "RackClickInventory" or "RackClickInventoryRack")) throw new DomainError(422, "import_source_kind_unsupported");
            if (root["formatVersion"] is not JsonValue version || !version.TryGetValue<int>(out int number) || number is < 1 or > 3 || number==3 && kind=="RackClickInventoryRack")
                throw new DomainError(422, "import_source_version_unsupported");
            return kind + "-v" + number;
        }
        if (!root.ContainsKey("version"))
        {
            if (root["devs"] is JsonArray) return "rc9-rack-legacy";
            throw new DomainError(422, "import_source_kind_unsupported");
        }
        return String(root, "version") switch
        {
            "0.8" => "rc9-project-0.8",
            "0.8-rack" => "rc9-rack-0.8-rack",
            _ => throw new DomainError(422, "import_source_version_unsupported")
        };
    }

    private static JsonArray ImportRc9Racks(JsonObject root, string format)
    {
        if (format == "rc9-project-0.8")
        {
            _ = Array(root, "crossConns", InventoryDataMaximumRows, optional: true);
            return Array(root, "racks", InventoryDataMaximumRows);
        }
        return new JsonArray(new JsonObject
        {
            ["id"] = "rc9rack:0", ["name"] = String(root, "note", ""), ["location"] = "",
            ["size"] = Integer(root, "rackSize", 1, 1000, 24),
            ["devs"] = Array(root, "devs", InventoryDataMaximumRows).DeepClone(),
            ["conns"] = Array(root, "conns", InventoryDataMaximumRows, optional: true).DeepClone(),
            // Export metadata and unknown extensions are data. Preserve them on the new rack as well as in staging.
            ["rc9RackExport"] = ImportRc9Properties(root, ["version", "note", "rackSize", "devs", "conns"])
        });
    }

    private static ParsedInventoryData ImportNativeArchive(JsonObject root, string format)
    {
        if (format.StartsWith("RackClickInventoryBackup-", StringComparison.Ordinal))
            return ParseInventoryData(JsonSerializer.SerializeToUtf8Bytes(root, Json));
        int version=Integer(root,"formatVersion",1,3);
        bool topology = ArchiveTopology(root,version);
        bool rack = format.StartsWith("RackClickInventoryRack-", StringComparison.Ordinal);
        string[] fields = rack ? ["formatVersion", "kind", "scope", "customerId", "rackId", "revision", "closure", "inventory"]
            : ["formatVersion", "kind", "scope", "customerId", "revision", "inventory"];
        DataKeys(root, version==3 ? [..fields,"features","documentProfile"] : version==2 ? [.. fields, "features"] : fields);
        if (String(root, "scope") != (rack ? "rack" : "customer")) throw new DomainError(422, "import_source_scope_unsupported");
        if (rack && (String(root, "closure") != InventoryRackClosure || root["inventory"] is not JsonObject rackInventory ||
            !Array(rackInventory, "racks", InventoryDataMaximumRows).Any(item => item is JsonObject row && Id(row, "id") == Id(root, "rackId"))))
            throw new DomainError(422, "inventory_archive_invalid");
        var customers = new JsonArray(new JsonObject
        {
            ["id"] = Id(root, "customerId").ToString("D"), ["name"] = "Imported inventory", ["revision"] = DataRevision(root),
            ["inventory"] = root["inventory"]?.DeepClone()
        });
        if(version==3)customers[0]!["documentProfile"]=root["documentProfile"]?.DeepClone();
        var parsed = ParseInventoryData(ImportArchiveBytes(customers, topology));
        if (rack)
        {
            // The marker is a contract, not authority to import arbitrary extra components.
            // Full physical validation above also makes every collection/row access below safe.
            var snapshot = new JsonObject { ["customerId"] = Id(root, "customerId").ToString("D"), ["revision"] = DataRevision(root) };
            var inventory = root["inventory"]!.AsObject();
            foreach (string collection in InventoryJsonCollections) snapshot[collection] = inventory[collection]!.DeepClone();
            var closed = JsonNode.Parse(BuildInventoryRackJson(Id(root, "customerId"), Id(root, "rackId"), DataRevision(root), snapshot.ToJsonString(), out _))!;
            if (!JsonNode.DeepEquals(inventory, closed["inventory"])) throw new DomainError(422, "inventory_archive_invalid");
        }
        return parsed;
    }

    private static byte[] ImportArchiveBytes(JsonArray customers, bool topology)
    {
        return BuildPortableArchive(customers,topology,ImportEpoch);
    }

    private static byte[] BuildPortableArchive(JsonArray customers,bool topology,string createdAt)
    {
        bool profiles=customers.Any(row=>row!.AsObject().ContainsKey("documentProfile"));
        return SerializePortableArchive(customers,topology,profiles,createdAt);
    }

    private static byte[] SerializePortableArchive(JsonArray customers,bool topology,bool profiles,string createdAt)
    {
        int version=profiles?3:topology?2:1;
        var archive = new JsonObject { ["formatVersion"] = version, ["kind"] = "RackClickInventoryBackup",
            ["schemaVersion"] = DataSchemaVersion(version), ["createdAt"] = createdAt, ["customers"] = customers };
        if(version==3)archive["features"]=DocumentArchiveFeatures(topology);
        else if (topology) archive["features"] = new JsonArray("internalTopologyV1");
        return JsonSerializer.SerializeToUtf8Bytes(archive, Json);
    }

    private static JsonObject ImportSourceUnit(string key, string name, string customer = "", string site = "", string building = "", string room = "") => new()
    {
        ["sourceKey"] = key, ["name"] = name, ["customerName"] = customer, ["site"] = site,
        ["building"] = building, ["room"] = room, ["findings"] = new JsonArray()
    };

    // Diagnostic source keys must address occurrences even for old, blocked native documents.
    // Mutates only the caller's own source projection; never an uploaded original or durable envelope.
    private static bool ImportDistinctNativeSourceKeys(JsonArray sources)
    {
        static string? Key(JsonNode? item) => item is JsonObject row && row["sourceKey"] is JsonValue scalar && scalar.TryGetValue<string>(out string? key) ? key : null;
        var reserved = sources.Select(Key).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal); bool duplicates = false;
        const string prefix = "nativecustomer:";
        for (int index = 0; index < sources.Count; index++)
        {
            string? key = Key(sources[index]);
            if (key is null || seen.Add(key) || !key.StartsWith(prefix, StringComparison.Ordinal) ||
                !Guid.TryParseExact(key[prefix.Length..], "D", out var id) || key[prefix.Length..] != id.ToString("D")) continue;
            string basis = key + ":duplicate:" + index.ToString(System.Globalization.CultureInfo.InvariantCulture), candidate = basis; int suffix = 0;
            while (reserved.Contains(candidate) || !seen.Add(candidate)) candidate = basis + ":" + (++suffix).ToString(System.Globalization.CultureInfo.InvariantCulture);
            sources[index]!["sourceKey"] = candidate; duplicates = true;
        }
        return duplicates;
    }

    private static ImportSource InspectImportSource(byte[] bytes)
    {
        var units = new JsonArray();var documentSources=new JsonArray(); string format = "unsupported"; var codes = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            var root = ImportObject(bytes); format = ImportFormat(root);
            if (format.StartsWith("RackClickInventory", StringComparison.Ordinal))
            {
                bool backup = format.StartsWith("RackClickInventoryBackup-", StringComparison.Ordinal);
                var customers = backup ? Array(root, "customers", 500) : new JsonArray(new JsonObject
                { ["id"] = Id(root, "customerId").ToString("D"), ["inventory"] = root["inventory"]?.DeepClone() });
                foreach (var item in customers)
                {
                    var customer = item as JsonObject ?? throw new DomainError(422, "inventory_archive_invalid");
                    string name = backup ? String(customer, "name") : "";
                    var unit = ImportSourceUnit("nativecustomer:" + Id(customer, "id").ToString("D"), name, name); units.Add(unit);
                    if (customer["inventory"] is JsonObject inventory)
                    {
                        var occupancy = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                        foreach (var connection in Array(inventory, "connections", InventoryDataMaximumRows))
                        {
                            var row = connection as JsonObject ?? throw new DomainError(422, "inventory_archive_invalid"); string id = Id(row, "id").ToString("D");
                            foreach (string field in new[] { "fromPortId", "toPortId" })
                            {
                                string port = Id(row, field).ToString("D");
                                if (!occupancy.TryGetValue(port, out var links)) occupancy[port] = links = [];
                                links.Add(id);
                            }
                        }
                        ImportOccupancyFindings(occupancy, _ => unit["findings"]!.AsArray(), codes);
                    }
                }
                _ = ImportNativeArchive(root, format);
            }
            else
            {
                foreach(var field in OfflineDocumentSources(root,format))
                    documentSources.Add(new JsonObject{["key"]=field.Key,["label"]=field.Label});
                var racks = ImportRc9Racks(root, format);
                for (int index = 0; index < racks.Count; index++)
                {
                    var rack = racks[index] as JsonObject ?? throw new DomainError(422, "import_source_shape_invalid");
                    var hint = rack["rackclickLocation"] as JsonObject;
                    string Hint(string key) => hint?[key] is JsonValue scalar && scalar.TryGetValue<string>(out string? value) ? value : "";
                    units.Add(ImportSourceUnit("rc9rack:" + index, String(rack, "name", ""), Hint("client"), Hint("site"), Hint("building"), Hint("room")));
                }
                ImportRc9Occupancy(root, racks, units, codes);
                // Validate physical rows independently of optional source hierarchy hints. Real destinations are operator decisions.
                var inspectionMap = new JsonObject
                {
                    ["customers"] = new JsonArray(new JsonObject { ["key"] = "inspect", ["name"] = "Inspection" }),
                    ["assignments"] = new JsonArray(units.Select(unit => (JsonNode)new JsonObject
                    {
                        ["sourceKey"] = String(unit!.AsObject(), "sourceKey"), ["customerKey"] = "inspect", ["site"] = "Inspection",
                        ["building"] = "Inspection", ["room"] = "Inspection", ["rackName"] = String(unit.AsObject(), "name", "") is { Length: > 0 } name ? name : "Inspection"
                    }).ToArray())
                };
                if (units.Count > 0 && !codes.Contains("import_connection_occupied"))
                    _ = PrepareImportDocument(root, format, Guid.Parse("03d5957b-f188-4acc-bffa-90a08ec9be54"), inspectionMap, units);
            }
            if (units.Count == 0) codes.Add("import_source_empty");
        }
        catch (DomainError error) { codes.Add(error.Code); }
        catch (Exception error) when (error is JsonException or InvalidOperationException or ArgumentException or FormatException or OverflowException or KeyNotFoundException)
        { codes.Add("import_source_invalid"); }
        if (ImportDistinctNativeSourceKeys(units)) codes.Add("import_original_id_duplicate");
        return new(format, units, codes.Order(StringComparer.Ordinal).ToArray(),documentSources);
    }

    private static PreparedImport PrepareImportSource(byte[] bytes, Guid planId, JsonObject mapping)
    {
        if (planId == Guid.Empty) throw new DomainError(422, "request_id_invalid");
        var inspected = InspectImportSource(bytes);
        if (inspected.BlockingCodes.Length != 0) throw new DomainError(422, "import_source_blocked");
        try { return PrepareImportDocument(ImportObject(bytes), inspected.Format, planId, mapping, inspected.Sources); }
        catch (Exception error) when (error is JsonException or InvalidOperationException or ArgumentException or FormatException or OverflowException or KeyNotFoundException)
        { throw new DomainError(422, "import_source_invalid"); }
    }

    private sealed class ImportBuild(Guid planId)
    {
        internal JsonArray Customers { get; } = [];
        internal JsonArray CustomerPlan { get; } = [];
        internal JsonArray IdentityMap { get; } = [];
        internal readonly Dictionary<string, JsonObject> Destinations = new(StringComparer.Ordinal);
        internal readonly Dictionary<string, JsonObject> Assignments = new(StringComparer.Ordinal);
        private readonly Dictionary<(string Kind, string SourceKey, string SourceId), string> ids = [];
        private int rows;
        internal string Identity(string kind, string sourceKey, string sourceId)
        {
            var key = (kind, sourceKey, sourceId);
            if (ids.TryGetValue(key, out var existing)) return existing;
            // A fresh plan is the namespace. Length-delimited JSON prevents concatenation aliases; no global legacy UUID namespace.
            byte[] digest = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new[] { "RackClickImport-v1", planId.ToString("D"), kind, sourceKey, sourceId }));
            digest[6] = (byte)((digest[6] & 15) | 128); digest[8] = (byte)((digest[8] & 63) | 128);
            string target = new Guid(digest.AsSpan(0, 16), bigEndian: true).ToString("D");
            AddIdentity(kind, sourceKey, sourceId, target);
            ids.Add(key, target);
            return target;
        }
        internal void AddIdentity(string kind, string sourceKey, string sourceId, string target)
        {
            // Typed topology nodes and original-customer aliases also consume the projection budget.
            // Reject before mutating either the projection or the identity dictionary.
            if (IdentityMap.Count >= InventoryDataMaximumRows) throw new DomainError(422, "import_mapping_too_large");
            IdentityMap.Add(new JsonObject { ["kind"] = kind, ["sourceKey"] = sourceKey, ["sourceId"] = sourceId, ["targetId"] = target });
        }
        internal string Reference(string kind, string sourceKey, string sourceId) => ids.GetValueOrDefault((kind, sourceKey, sourceId))
            ?? throw new DomainError(422, "inventory_archive_reference_invalid");
        internal void Add(JsonObject customer, string collection, JsonObject row)
        {
            if (++rows + Customers.Count > InventoryDataMaximumRows) throw new DomainError(422, "inventory_archive_too_large");
            customer["inventory"]![collection]!.AsArray().Add(row);
        }
    }

    private static ImportBuild ImportMapping(Guid planId, JsonObject mapping, JsonArray sources, bool native)
    {
        static string Key(JsonObject row, string key)
        {
            string value = String(row, key);
            if (value.Length is < 1 or > 128 || value.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '.' or ':' or '-')))
                throw new DomainError(422, "import_mapping_invalid");
            return value;
        }
        try
        {
            DataKeys(mapping, "customers", "assignments");
            var build = new ImportBuild(planId); var customers = Array(mapping, "customers", 500); var assignments = Array(mapping, "assignments", InventoryDataMaximumRows);
            foreach (var item in customers)
            {
                var row = item as JsonObject ?? throw new DomainError(422, "import_mapping_invalid");
                DataKeys(row,!native && row.ContainsKey("documentSource") ? ["key","name","documentSource"] : ["key","name"]);
                string key = Key(row, "key"), name = Names.Validate(String(row, "name"));
                string id = build.Identity("customers", "destinationcustomer:" + key, key); var inventory = new JsonObject();
                foreach (string collection in DataCollections) inventory[collection] = new JsonArray();
                var customer = new JsonObject { ["id"] = id, ["name"] = name, ["revision"] = 1, ["inventory"] = inventory };
                if (!build.Destinations.TryAdd(key, customer)) throw new DomainError(422, "import_mapping_invalid");
                build.Customers.Add(customer); build.CustomerPlan.Add(new JsonObject { ["id"] = id, ["name"] = name, ["sourceKeys"] = new JsonArray() });
            }
            var sourceKeys = sources.Select(unit => String(unit!.AsObject(), "sourceKey")).ToHashSet(StringComparer.Ordinal);
            if (assignments.Count != sourceKeys.Count || customers.Count == 0) throw new DomainError(422, "import_mapping_invalid");
            var nativeCustomers = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in assignments)
            {
                var row = item as JsonObject ?? throw new DomainError(422, "import_mapping_invalid");
                DataKeys(row, native ? ["sourceKey", "customerKey"] : ["sourceKey", "customerKey", "site", "building", "room", "rackName"]);
                string source = String(row, "sourceKey"), key = Key(row, "customerKey");
                if (!sourceKeys.Contains(source) || !build.Destinations.ContainsKey(key) || !build.Assignments.TryAdd(source, row)) throw new DomainError(422, "import_mapping_invalid");
                if (native && !nativeCustomers.Add(key)) throw new DomainError(422, "import_mapping_invalid");
                if (!native) foreach (string field in new[] { "site", "building", "room", "rackName" }) _ = Names.Validate(String(row, field));
                var target = build.CustomerPlan.Single(plan => String(plan!.AsObject(), "id") == String(build.Destinations[key], "id"))!.AsObject();
                target["sourceKeys"]!.AsArray().Add(source);
            }
            if (build.CustomerPlan.Any(plan => plan!["sourceKeys"]!.AsArray().Count == 0)) throw new DomainError(422, "import_mapping_invalid");
            return build;
        }
        catch (DomainError) { throw new DomainError(422, "import_mapping_invalid"); }
    }

    private static PreparedImport PrepareImportDocument(JsonObject root, string format, Guid planId, JsonObject mapping, JsonArray units)
    {
        bool native = format.StartsWith("RackClickInventory", StringComparison.Ordinal);
        var build = ImportMapping(planId, mapping, units, native);
        bool topology=false;
        if (native)
        {
            var source=ImportNativeArchive(root, format);
            topology=source.HasTopology;
            ImportNativeRows(source, build);
        }
        else
        {
            ImportRc9Rows(root, ImportRc9Racks(root, format), build);
            MapOfflineDocumentProfiles(root,format,mapping,build);
        }
        var destinationsWithProfile=build.Customers.Where(c=>c!["documentProfile"] is not null).Select(c=>Id(c!.AsObject(),"id")).ToHashSet();
        foreach(var customer in build.CustomerPlan)
            if(destinationsWithProfile.Contains(Id(customer!.AsObject(),"id")))customer["writesDocumentProfile"]=true;
        var validated = ParseInventoryData(ImportArchiveBytes(build.Customers, topology));
        return new(validated, build.CustomerPlan, build.IdentityMap, format);
    }

    private static void ImportNativeRows(ParsedInventoryData archive, ImportBuild build)
    {
        foreach (var item in archive.Customers)
        {
            var source = item!.AsObject(); string sourceKey = "nativecustomer:" + Id(source, "id").ToString("D");
            var destination = build.Destinations[String(build.Assignments[sourceKey], "customerKey")];
            if(source["documentProfile"] is {} profile)destination["documentProfile"]=profile.DeepClone();
            build.AddIdentity("customers", sourceKey, Id(source, "id").ToString("D"), String(destination, "id"));
            var inventory = source["inventory"]!.AsObject();
            foreach (string collection in DataCollections)
                foreach (var entry in inventory[collection]!.AsArray()) _ = build.Identity(collection, sourceKey, Id(entry!.AsObject(), "id").ToString("D"));
            foreach (string collection in DataCollections)
                foreach (var entry in inventory[collection]!.AsArray())
                {
                    var row = entry!.DeepClone().AsObject(); string originalId = Id(row, "id").ToString("D"); row["id"] = build.Reference(collection, sourceKey, originalId);
                    void Remap(string field, string kind)
                    { if (row[field] is not null) row[field] = build.Reference(kind, sourceKey, Id(row, field).ToString("D")); }
                    switch (collection)
                    {
                        case "buildings": Remap("siteId", "sites"); break;
                        case "rooms": Remap("buildingId", "buildings"); break;
                        case "racks": Remap("roomId", "rooms"); break;
                        case "devices":
                            Remap("rackId", "racks"); Remap("roomId", "rooms"); Remap("mountParentId", "devices");
                            if (row["properties"]?[InternalTopologyKey] is JsonObject topology)
                                foreach (var node in topology["nodes"]!.AsArray())
                                {
                                    var document = node!.AsObject(); string nodeId = Id(document, "id").ToString("D");
                                    // Node identity is local to the original device; identical node UUIDs in other devices remain distinct.
                                    document["id"] = build.Identity("topologyNodes", sourceKey, originalId + "/" + nodeId);
                                    foreach (string key in new[] { "ports", "inputs", "outputs" })
                                        if (document[key] is JsonArray ids)
                                            for (int i = 0; i < ids.Count; i++) ids[i] = build.Reference("ports", sourceKey, Guid.Parse(ids[i]!.GetValue<string>()).ToString("D"));
                                }
                            break;
                        case "portGroups": Remap("deviceId", "devices"); break;
                        case "ports": Remap("deviceId", "devices"); Remap("groupId", "portGroups"); break;
                        case "connections": Remap("fromPortId", "ports"); Remap("toPortId", "ports"); break;
                    }
                    build.Add(destination, collection, row);
                }
        }
    }

    private static string ImportRc9Id(JsonObject row)
    {
        string id = String(row, "id"); _ = Names.Validate(id, 8192);
        return id; // Original identifiers are opaque, including their whitespace and case.
    }
    private static string ImportRc9String(JsonObject row, string field, string fallback)
        => row.ContainsKey(field) ? String(row, field) : fallback;
    private static JsonObject ImportRc9Properties(JsonObject original, string[] excluded)
    {
        var properties = new JsonObject();
        foreach (var item in original) if (!excluded.Contains(item.Key, StringComparer.Ordinal)) properties[item.Key] = item.Value?.DeepClone();
        if (original.ContainsKey("id"))
        {
            // Preserve all source extensions before a generated compatibility alias can replace one of them.
            if (properties.ContainsKey("rc9OriginalId")) properties["rc9PreservedSourceFields"] = properties.DeepClone();
            properties["rc9OriginalId"] = original["id"]?.DeepClone();
        }
        if (Encoding.UTF8.GetByteCount(properties.ToJsonString()) > 8192) throw new DomainError(422, "properties_too_large");
        return properties;
    }

    private sealed record ImportRc9Endpoint(string Id, string DeviceId, string OriginalDeviceId, string RackKey, string RackId, string CustomerKey);
    private static IEnumerable<(JsonObject Connection, string? RackKey)> ImportRc9Connections(JsonObject root, JsonArray racks)
    {
        for (int index = 0; index < racks.Count; index++)
            foreach (var entry in Array(racks[index]!.AsObject(), "conns", InventoryDataMaximumRows))
                yield return (entry as JsonObject ?? throw new DomainError(422, "import_source_shape_invalid"), "rc9rack:" + index);
        if (root["racks"] is JsonArray)
            foreach (var entry in Array(root, "crossConns", InventoryDataMaximumRows, optional: true))
                yield return (entry as JsonObject ?? throw new DomainError(422, "import_source_shape_invalid"), null);
    }

    private static void ImportRc9Occupancy(JsonObject root, JsonArray racks, JsonArray units, HashSet<string> codes)
    {
        var owners = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int index = 0; index < racks.Count; index++)
            foreach (var device in Array(racks[index]!.AsObject(), "devs", InventoryDataMaximumRows))
            {
                var deviceRow = device as JsonObject ?? throw new DomainError(422, "import_source_shape_invalid");
                foreach (var port in Array(deviceRow, "ports", InventoryDataMaximumRows))
                {
                    var portRow = port as JsonObject ?? throw new DomainError(422, "import_source_shape_invalid");
                    owners.TryAdd(ImportRc9Id(portRow), index);
                }
            }
        var occupancy = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var (connection, _) in ImportRc9Connections(root, racks))
            foreach (string field in new[] { "fp", "tp" })
            {
                string port = String(connection, field);
                if (!occupancy.TryGetValue(port, out var links)) occupancy[port] = links = [];
                links.Add(ImportRc9Id(connection));
            }
        ImportOccupancyFindings(occupancy, port => owners.TryGetValue(port, out int index) ? units[index]!["findings"]!.AsArray() : null, codes);
    }

    private static void ImportOccupancyFindings(Dictionary<string, List<string>> occupancy, Func<string, JsonArray?> findings, HashSet<string> codes)
    {
        foreach (var pair in occupancy.Where(pair => pair.Value.Count > 1).OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            codes.Add("import_connection_occupied");
            findings(pair.Key)?.Add(new JsonObject { ["code"] = "import_connection_occupied", ["portId"] = pair.Key,
                ["connectionIds"] = new JsonArray(pair.Value.Select(id => (JsonNode)JsonValue.Create(id)!).ToArray()) });
        }
    }

    private static void ImportRc9Rows(JsonObject root, JsonArray racks, ImportBuild build)
    {
        var originals = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (string kind in new[] { "racks", "devices", "ports", "connections" }) originals[kind] = new(StringComparer.Ordinal);
        string Original(string kind, JsonObject row)
        {
            string id = ImportRc9Id(row);
            if (!originals[kind].Add(id)) throw new DomainError(422, "import_original_id_duplicate");
            return id;
        }
        var ports = new Dictionary<string, ImportRc9Endpoint>(StringComparer.Ordinal);
        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int index = 0; index < racks.Count; index++)
        {
            var rack = racks[index]!.AsObject(); string sourceKey = "rc9rack:" + index, rackOriginal = Original("racks", rack);
            var assignment = build.Assignments[sourceKey]; string customerKey = String(assignment, "customerKey"); var destination = build.Destinations[customerKey];
            string siteName = String(assignment, "site"), buildingName = String(assignment, "building"), roomName = String(assignment, "room");
            string Path(string kind, string[] names, string? parentKey, string? parentId)
            {
                string key = JsonSerializer.Serialize(new[] { customerKey, kind }.Concat(names));
                if (paths.TryGetValue(key, out var existing)) return existing;
                string id = build.Identity(kind, "destinationcustomer:" + customerKey, key); paths[key] = id;
                var row = new JsonObject { ["id"] = id, ["name"] = names[^1], ["properties"] = new JsonObject() };
                if (parentKey is not null) row[parentKey] = parentId;
                build.Add(destination, kind, row); return id;
            }
            string site = Path("sites", [siteName], null, null), building = Path("buildings", [siteName, buildingName], "siteId", site);
            string room = Path("rooms", [siteName, buildingName, roomName], "buildingId", building);
            string rackId = build.Identity("racks", sourceKey, rackOriginal);
            build.Add(destination, "racks", new JsonObject { ["id"] = rackId, ["roomId"] = room, ["name"] = String(assignment, "rackName"),
                ["location"] = ImportRc9String(rack, "location", ""), ["sizeU"] = Integer(rack, "size", 1, 1000), ["hardwareProfileKey"] = null,
                ["properties"] = ImportRc9Properties(rack, ["id", "name", "location", "size", "devs", "conns"]) });
            var devices = Array(rack, "devs", InventoryDataMaximumRows);
            for (int order = 0; order < devices.Count; order++)
            {
                var device = devices[order] as JsonObject ?? throw new DomainError(422, "import_source_shape_invalid");
                string deviceOriginal = Original("devices", device), deviceId = build.Identity("devices", sourceKey, deviceOriginal);
                if (device.ContainsKey("groups") || device.ContainsKey("portGroups")) throw new DomainError(422, "import_group_definition_unsupported");
                build.Add(destination, "devices", new JsonObject { ["id"] = deviceId, ["kind"] = "rackEquipment", ["rackId"] = rackId, ["roomId"] = null,
                    ["name"] = String(device, "name"), ["sizeU"] = Integer(device, "u", 1, 1000), ["sortOrder"] = order, ["poeBudget"] = Number(device, "poeBudget", 999999),
                    ["hardwareProfileKey"] = null, ["mountParentId"] = null, ["mountSlotKey"] = null,
                    ["properties"] = ImportRc9Properties(device, ["id", "name", "u", "ports", "poeBudget"]) });
                var groups = new Dictionary<string, (string Id, string Type, string Name, string Prefix)>(StringComparer.Ordinal);
                var numbers = new HashSet<(string, int)>(); var devicePorts = Array(device, "ports", InventoryDataMaximumRows); decimal watts = 0;
                for (int portOrder = 0; portOrder < devicePorts.Count; portOrder++)
                {
                    var port = devicePorts[portOrder] as JsonObject ?? throw new DomainError(422, "import_source_shape_invalid");
                    string portOriginal = Original("ports", port), type = String(port, "type");
                    if (!Rc9ImportTypes.Contains(type, StringComparer.Ordinal)) throw new DomainError(422, "port_type_invalid");
                    string family = InventoryRules.Family(type), groupOriginal = port["groupId"] is null ? "" : String(port, "groupId");
                    if (groupOriginal != "") _ = Names.Validate(groupOriginal, 8192);
                    string groupKey = JsonSerializer.Serialize(new[] { groupOriginal == "" ? "derived" : "explicit", groupOriginal == "" ? family : groupOriginal });
                    string groupName = ImportRc9String(port, "groupName", ""), prefix = ImportRc9String(port, "groupPrefix", "");
                    if (!groups.TryGetValue(groupKey, out var group))
                    {
                        string id = build.Identity("portGroups", sourceKey, JsonSerializer.Serialize(new[] { deviceOriginal, groupKey }));
                        group = (id, family, groupName, prefix); groups.Add(groupKey, group);
                        build.Add(destination, "portGroups", new JsonObject { ["id"] = id, ["deviceId"] = deviceId, ["type"] = family,
                            ["name"] = groupName, ["prefix"] = prefix, ["sortOrder"] = groups.Count - 1 });
                    }
                    if (group.Type != family || group.Name != groupName || group.Prefix != prefix) throw new DomainError(422, "import_group_ambiguous");
                    int gn = Integer(port, "gn", 1, int.MaxValue);
                    if (!numbers.Add((group.Id, gn))) throw new DomainError(422, "import_group_ambiguous");
                    if (port.ContainsKey("poe") && port["poe"] is null) throw new DomainError(422, "field_invalid");
                    bool poe = Boolean(port, "poe", type == "rj45_poe"); decimal? power = Number(port, "watts", 90); if (poe) watts += power ?? 0;
                    string portId = build.Identity("ports", sourceKey, portOriginal);
                    ports.Add(portOriginal, new(portId, deviceId, deviceOriginal, sourceKey, rackOriginal, customerKey));
                    build.Add(destination, "ports", new JsonObject { ["id"] = portId, ["deviceId"] = deviceId, ["groupId"] = group.Id, ["type"] = type,
                        ["gn"] = gn, ["sortOrder"] = portOrder, ["label"] = ImportRc9String(port, "label", ""), ["status"] = ImportRc9String(port, "status", "free"), ["poe"] = poe,
                        ["watts"] = power, ["color"] = Color(port, "portColor"), ["face"] = ImportRc9String(port, "rackclickFace", "auto"), ["powerRole"] = ImportRc9String(port, "rackclickPowerRole", "unspecified"),
                        ["properties"] = ImportRc9Properties(port, ["id", "type", "gn", "label", "status", "poe", "watts", "portColor", "rackclickFace", "rackclickPowerRole", "groupId", "groupName", "groupPrefix"]) });
                }
                if (Number(device, "poeBudget", 999999) is { } budget && watts > budget) throw new DomainError(422, "poe_budget_exceeded");
            }
        }
        var occupied = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (connection, containingRack) in ImportRc9Connections(root, racks))
        {
            string original = Original("connections", connection);
            if (!ports.TryGetValue(String(connection, "fp"), out var a) || !ports.TryGetValue(String(connection, "tp"), out var b)) throw new DomainError(422, "import_connection_dangling");
            if (String(connection, "fd") != a.OriginalDeviceId || String(connection, "td") != b.OriginalDeviceId) throw new DomainError(422, "import_connection_owner_mismatch");
            if (a.CustomerKey != b.CustomerKey) throw new DomainError(422, "import_connection_cross_customer");
            if (!occupied.Add(a.Id) || !occupied.Add(b.Id)) throw new DomainError(422, "import_connection_occupied");
            if (containingRack is not null && (a.RackKey != containingRack || b.RackKey != containingRack) ||
                containingRack is null && a.RackKey == b.RackKey) throw new DomainError(422, "import_connection_rack_mismatch");
            if (connection.ContainsKey("rackFrom") && String(connection, "rackFrom") != a.RackId || connection.ContainsKey("rackTo") && String(connection, "rackTo") != b.RackId)
                throw new DomainError(422, "import_connection_rack_mismatch");
            string sourceKey = containingRack ?? "rc9cross"; string id = build.Identity("connections", sourceKey, original);
            build.Add(build.Destinations[a.CustomerKey], "connections", new JsonObject { ["id"] = id, ["fromPortId"] = a.Id, ["toPortId"] = b.Id,
                ["note"] = ImportRc9String(connection, "note", ""), ["color"] = Color(connection), ["patch"] = ImportRc9String(connection, "patchStatus", "none"),
                ["createdAt"] = ImportRc9String(connection, "createdAt", ImportEpoch),
                ["properties"] = ImportRc9Properties(connection, ["id", "fd", "td", "fp", "tp", "note", "color", "patchStatus", "createdAt", "rackFrom", "rackTo"]) });
        }
    }
}
