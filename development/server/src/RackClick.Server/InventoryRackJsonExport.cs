using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using static RackClick.Server.InventoryJson;

namespace RackClick.Server;

/// <summary>Confirmed rack-component export; inventory UUIDs are unchanged and account state is excluded.</summary>
public sealed record InventoryRackJsonExportResult(string Kind, Guid CustomerId, Guid RackId, long Revision,
    Guid RequestId, Guid OperationId, InventoryJsonArchive Archive);
/// <summary>Only this actor's artifact is returned, after current customer transfer authorization.</summary>
public sealed record InventoryRackJsonExportStatus(string State, Guid CustomerId, Guid RackId, Guid RequestId,
    InventoryRackJsonExportResult? Operation);

public sealed partial class InventoryStore
{
    private const string InventoryRackJsonFormat = "RackClickInventoryRack-v1", InventoryRackJsonTopologyFormat = "RackClickInventoryRack-v2";
    private const string InventoryRackClosure = "connectedComponentV1";

    private static void ValidateInventoryRackJsonRequest(JsonElement input)
    {
        try
        {
            var body = Object(input);
            if (body.Count != 2 || Integer(body, "formatVersion", 1, 1) != 1 || String(body, "scope") != "rack")
                throw new DomainError(422, "request_invalid");
        }
        catch (Exception error) when (error is DomainError or InvalidOperationException or FormatException or OverflowException)
        { throw new DomainError(422, "request_invalid"); }
    }

    private static byte[] BuildInventoryRackJson(Guid customer, Guid rack, long revision, string snapshot, out int rowCount)
    {
        rowCount = 0;
        if (Encoding.UTF8.GetByteCount(snapshot) > InventoryDataMaximumBytes) throw new DomainError(422, "report_too_large");
        try
        {
            using var document = JsonDocument.Parse(snapshot);
            var source = Object(document.RootElement);
            DataKeys(source, ["customerId", "revision", .. InventoryJsonCollections]);
            if (Id(source, "customerId") != customer || DataRevision(source) != revision) throw new DomainError(422, "inventory_export_invalid");
            var arrays = new Dictionary<string, JsonArray>(StringComparer.Ordinal);
            long sourceRows = 0;
            // Count all collection lengths before traversing their rows.
            foreach (string name in InventoryJsonCollections)
            {
                var values = Array(source, name, int.MaxValue);
                sourceRows += values.Count;
                if (sourceRows > InventoryJsonMaximumRows) throw new DomainError(422, "report_too_large");
                arrays.Add(name, values);
            }
            var sets = new Dictionary<string, Dictionary<Guid, JsonObject>>(StringComparer.Ordinal);
            foreach (var pair in arrays)
            {
                var rows = new Dictionary<Guid, JsonObject>();
                foreach (var item in pair.Value)
                {
                    var row = item as JsonObject ?? throw new DomainError(422, "inventory_export_invalid");
                    if (!rows.TryAdd(Id(row, "id"), row)) throw new DomainError(422, "inventory_export_invalid");
                }
                sets.Add(pair.Key, rows);
            }
            if (!sets["racks"].ContainsKey(rack)) throw new DomainError(404, "not_found");
            void Require(string collection, Guid id)
            { if (!sets[collection].ContainsKey(id)) throw new DomainError(422, "inventory_export_invalid"); }
            void Optional(string collection, JsonObject row, string field)
            { if (OptionalId(row, field) is Guid id) Require(collection, id); }
            foreach (var row in sets["buildings"].Values) Require("sites", Id(row, "siteId"));
            foreach (var row in sets["rooms"].Values) Require("buildings", Id(row, "buildingId"));
            foreach (var row in sets["racks"].Values) Optional("rooms", row, "roomId");
            var neighbors = sets["devices"].Keys.ToDictionary(id => id, _ => new List<Guid>());
            void Join(Guid a, Guid b) { neighbors[a].Add(b); neighbors[b].Add(a); }
            var parents = new Dictionary<Guid, Guid>();
            foreach (var pair in sets["devices"])
            {
                var row = pair.Value;
                string kind = String(row, "kind");
                Guid? rackId = OptionalId(row, "rackId"), roomId = OptionalId(row, "roomId");
                if (kind == "rackEquipment")
                {
                    if (rackId is null || roomId is not null) throw new DomainError(422, "inventory_export_invalid");
                    Require("racks", rackId.Value);
                }
                else if (kind is "dose" or "endDevice")
                {
                    if (rackId is not null || roomId is null) throw new DomainError(422, "inventory_export_invalid");
                    Require("rooms", roomId.Value);
                }
                else throw new DomainError(422, "inventory_export_invalid");
                Guid? parent = OptionalId(row, "mountParentId");
                if ((parent is null) != (row["mountSlotKey"] is null)) throw new DomainError(422, "inventory_export_invalid");
                if (parent is Guid parentId)
                {
                    Require("devices", parentId);
                    var owner = sets["devices"][parentId];
                    if (parentId == pair.Key || OptionalId(owner, "rackId") != rackId || OptionalId(owner, "roomId") != roomId)
                        throw new DomainError(422, "inventory_export_invalid");
                    parents.Add(pair.Key, parentId);
                    Join(pair.Key, parentId);
                }
            }
            // Each parent chain is visited once; a cycle is invalid rather than an arbitrary root.
            var complete = new HashSet<Guid>();
            foreach (Guid start in parents.Keys)
            {
                var path = new HashSet<Guid>(); Guid current = start;
                while (!complete.Contains(current) && parents.TryGetValue(current, out Guid parent))
                {
                    if (!path.Add(current)) throw new DomainError(422, "inventory_export_invalid");
                    current = parent;
                }
                complete.UnionWith(path);
            }
            foreach (var row in sets["portGroups"].Values) Require("devices", Id(row, "deviceId"));
            foreach (var row in sets["ports"].Values)
            {
                Guid device = Id(row, "deviceId"), group = Id(row, "groupId");
                Require("devices", device); Require("portGroups", group);
                if (Id(sets["portGroups"][group], "deviceId") != device) throw new DomainError(422, "inventory_export_invalid");
            }
            foreach (var row in sets["connections"].Values)
            {
                Guid a = Id(row, "fromPortId"), b = Id(row, "toPortId");
                Require("ports", a); Require("ports", b);
                Join(Id(sets["ports"][a], "deviceId"), Id(sets["ports"][b], "deviceId"));
            }
            var devices = new HashSet<Guid>(); var queue = new Queue<Guid>();
            foreach (var pair in sets["devices"])
                if (OptionalId(pair.Value, "rackId") == rack && devices.Add(pair.Key)) queue.Enqueue(pair.Key);
            while (queue.TryDequeue(out Guid device))
                foreach (Guid other in neighbors[device]) if (devices.Add(other)) queue.Enqueue(other);
            var racks = new HashSet<Guid> { rack }; var rooms = new HashSet<Guid>();
            foreach (Guid device in devices)
            {
                var row = sets["devices"][device];
                if (OptionalId(row, "rackId") is Guid rackId) racks.Add(rackId);
                if (OptionalId(row, "roomId") is Guid roomId) rooms.Add(roomId);
            }
            foreach (Guid rackId in racks) if (OptionalId(sets["racks"][rackId], "roomId") is Guid roomId) rooms.Add(roomId);
            var buildings = rooms.Select(id => Id(sets["rooms"][id], "buildingId")).ToHashSet();
            var sites = buildings.Select(id => Id(sets["buildings"][id], "siteId")).ToHashSet();
            var groups = sets["portGroups"].Where(p => devices.Contains(Id(p.Value, "deviceId"))).Select(p => p.Key).ToHashSet();
            var ports = sets["ports"].Where(p => devices.Contains(Id(p.Value, "deviceId"))).Select(p => p.Key).ToHashSet();
            var connections = sets["connections"].Where(p => ports.Contains(Id(p.Value, "fromPortId")) || ports.Contains(Id(p.Value, "toPortId"))).Select(p => p.Key).ToHashSet();
            var selected = new Dictionary<string, HashSet<Guid>>(StringComparer.Ordinal)
            { ["sites"] = sites, ["buildings"] = buildings, ["rooms"] = rooms, ["racks"] = racks, ["devices"] = devices,
                ["portGroups"] = groups, ["ports"] = ports, ["connections"] = connections };
            var inventory = new JsonObject();
            foreach (string name in InventoryJsonCollections)
            {
                var rows = new JsonArray();
                foreach (var row in arrays[name]) if (selected[name].Contains(Id(row!.AsObject(), "id"))) rows.Add(row.DeepClone());
                rowCount = checked(rowCount + rows.Count); inventory[name] = rows;
            }
            bool topology = inventory["devices"]!.AsArray().Any(d => d!["properties"] is JsonObject properties && properties.ContainsKey(InternalTopologyKey));
            var archive = new JsonObject { ["formatVersion"] = topology ? 2 : 1, ["kind"] = "RackClickInventoryRack", ["scope"] = "rack",
                ["customerId"] = customer.ToString("D"), ["rackId"] = rack.ToString("D"), ["revision"] = revision,
                ["closure"] = InventoryRackClosure, ["inventory"] = inventory };
            if (topology) archive["features"] = new JsonArray("internalTopologyV1");
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(archive, Json);
            if (bytes.Length > InventoryJsonMaximumBytes) throw new DomainError(422, "report_too_large");
            return bytes;
        }
        catch (DomainError) { throw; }
        catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException or OverflowException or ArgumentException)
        { throw new DomainError(422, "inventory_export_invalid"); }
    }

    private static string InventoryRackJsonFilename(Guid rack, long revision) =>
        $"rackclick-rack-{rack:D}-r{revision.ToString(CultureInfo.InvariantCulture)}.json";

    private static InventoryRackJsonExportResult StoredInventoryRackJsonExport(string json, Guid customer, Guid rack, Guid request)
    {
        try
        {
            using var receiptDocument = JsonDocument.Parse(json);
            var root = Object(receiptDocument.RootElement);
            DataKeys(root, "kind", "customerId", "rackId", "revision", "requestId", "operationId", "archive");
            var result = JsonSerializer.Deserialize<InventoryRackJsonExportResult>(json, Json);
            if (result is null || result.Kind != "inventoryRackExport" || result.CustomerId != customer || result.RackId != rack ||
                result.RequestId != request || result.OperationId == Guid.Empty || result.Revision is < 1 or > InventoryDataMaximumRevision ||
                result.Archive is not { } archive || archive.Scope != "rack" || archive.ContentType != InventoryJsonContentType ||
                archive.Encoding != "utf-8" || archive.RowCount is < 1 or > InventoryJsonMaximumRows ||
                archive.ByteLength is < 1 or > InventoryJsonMaximumBytes || archive.Filename != InventoryRackJsonFilename(rack, result.Revision) ||
                archive.Format is not (InventoryRackJsonFormat or InventoryRackJsonTopologyFormat) ||
                archive.ContentBase64 is null || archive.ContentBase64.Length > ((InventoryJsonMaximumBytes + 2) / 3) * 4)
                throw new DomainError(404, "not_found");
            DataKeys(root["archive"]!.AsObject(), "format", "scope", "filename", "contentType", "encoding", "rowCount", "byteLength", "sha256", "contentBase64");
            byte[] bytes = Convert.FromBase64String(archive.ContentBase64);
            if (bytes.Length != archive.ByteLength || Convert.ToBase64String(bytes) != archive.ContentBase64 ||
                Convert.ToHexStringLower(SHA256.HashData(bytes)) != archive.Sha256 || bytes.AsSpan().StartsWith(new byte[]{0xef,0xbb,0xbf}))
                throw new DomainError(404, "not_found");
            using var artifactDocument = JsonDocument.Parse(bytes);
            var content = Object(artifactDocument.RootElement);
            bool topology = archive.Format == InventoryRackJsonTopologyFormat;
            DataKeys(content, topology ? ["formatVersion", "kind", "scope", "customerId", "rackId", "revision", "closure", "inventory", "features"]
                : ["formatVersion", "kind", "scope", "customerId", "rackId", "revision", "closure", "inventory"]);
            if (Integer(content, "formatVersion", 1, 2) != (topology ? 2 : 1) || String(content, "kind") != "RackClickInventoryRack" ||
                String(content, "scope") != "rack" || Id(content, "customerId") != customer || Id(content, "rackId") != rack ||
                DataRevision(content) != result.Revision || String(content, "closure") != InventoryRackClosure ||
                topology && !JsonNode.DeepEquals(content["features"], new JsonArray("internalTopologyV1")))
                throw new DomainError(404, "not_found");
            // Reuse the complete native profile before dereferencing inventory/collections.
            // It validates required row fields, physical relationships and the declared component closure.
            var parsed = ImportNativeArchive(content, archive.Format);
            var counts = parsed.Counts;
            long rows = (long)counts.Sites + counts.Buildings + counts.Rooms + counts.Racks + counts.Devices +
                counts.PortGroups + counts.Ports + counts.Connections;
            if (rows != archive.RowCount) throw new DomainError(404, "not_found");
            return result;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException or OverflowException or ArgumentException or DomainError)
        { throw new DomainError(404, "not_found"); }
    }

    public async Task<InventoryRackJsonExportResult> GenerateInventoryRackJsonExport(Actor actor, Guid customer, Guid rack,
        JsonElement input, long expected, Guid requestId, CancellationToken ct)
    {
        ValidateInventoryRackJsonRequest(input);
        if (requestId == Guid.Empty) throw new DomainError(422, "request_id_invalid");
        string digest = Secrets.Digest(JsonSerializer.Serialize(new { action = "inventory.rack.json.export", customerId = customer,
            rackId = rack, expected, format = InventoryRackJsonFormat, closure = InventoryRackClosure }, Json));
        await using var db = await source.OpenConnectionAsync(ct);
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        try
        {
            await PostgresStore.LockOperation(db, tx, actor, requestId, ct, allowReport: true);
            await RequireRead(db, tx, actor, customer, ct);
            long revision = await RevisionForInventoryJsonExport(db, tx, actor, customer, ct);
            await RequireReportAuthorization(db, tx, actor, customer, ct);
            await OperationCancellation.EnsureNotCanceled(db, tx, actor, requestId, digest, ct);
            InventoryRackJsonExportResult? prior = null;
            await using (var command = Cmd(db, tx, "SELECT request_hash,result_json::text FROM operation WHERE systemhaus_id=@house AND actor_id=@actor AND request_id=@request",
                ("house", actor.HouseId), ("actor", actor.Id), ("request", requestId)))
            await using (var row = await command.ExecuteReaderAsync(ct))
                if (await row.ReadAsync(ct))
                {
                    if (row.GetString(0) != digest) throw new DomainError(409, "request_id_reused");
                    prior = StoredInventoryRackJsonExport(row.GetString(1), customer, rack, requestId);
                }
            if (prior is not null)
            {
                await RequireReportAuthorization(db, tx, actor, customer, ct);
                await tx.CommitAsync(ct); return prior;
            }
            Revisions.Require(expected, revision);
            byte[] bytes = BuildInventoryRackJson(customer, rack, revision, await Snapshot(db, tx, actor, customer, ct), out int rows);
            Guid operation = Guid.NewGuid();
            string format = JsonNode.Parse(bytes)!["formatVersion"]!.GetValue<int>() == 2 ? InventoryRackJsonTopologyFormat : InventoryRackJsonFormat;
            _ = ImportNativeArchive(JsonNode.Parse(bytes)!.AsObject(), format);
            var artifact = new InventoryJsonArchive(format, "rack", InventoryRackJsonFilename(rack, revision), InventoryJsonContentType,
                "utf-8", rows, bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)), Convert.ToBase64String(bytes));
            var result = new InventoryRackJsonExportResult("inventoryRackExport", customer, rack, revision, requestId, operation, artifact);
            string metadata = JsonSerializer.Serialize(new { customerId = customer, rackId = rack, sourceRevision = revision, format,
                scope = "rack", closure = InventoryRackClosure, rowCount = rows, artifact.ByteLength, artifact.Sha256 }, Json);
            await Exec(db, tx, "INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json) VALUES(@id,@house,@actor,@request,'inventory.rack.json.export',@rack,NULL,CAST(@metadata AS jsonb))", ct,
                ("id", operation), ("house", actor.HouseId), ("actor", actor.Id), ("request", requestId), ("rack", rack), ("metadata", metadata));
            await Exec(db, tx, "INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json) VALUES(@house,@actor,@request,@hash,CAST(@result AS jsonb))", ct,
                ("house", actor.HouseId), ("actor", actor.Id), ("request", requestId), ("hash", digest), ("result", JsonSerializer.Serialize(result, Json)));
            await RequireReportAuthorization(db, tx, actor, customer, ct);
            await tx.CommitAsync(ct); return result;
        }
        catch (PostgresException error) when (error.SqlState is "23503" or "23505" or "23514")
        { throw new DomainError(409, "report_conflict"); }
    }

    public async Task<InventoryRackJsonExportStatus> InventoryRackJsonExportStatus(Actor actor, Guid customer, Guid rack,
        Guid requestId, CancellationToken ct)
    {
        if (requestId == Guid.Empty) throw new DomainError(422, "request_id_invalid");
        await using var db = await source.OpenConnectionAsync(ct);
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        await PostgresStore.LockOperation(db, tx, actor, requestId, ct, allowReport: true);
        await RequireRead(db, tx, actor, customer, ct);
        _ = await RevisionForInventoryJsonExport(db, tx, actor, customer, ct);
        await RequireReportAuthorization(db, tx, actor, customer, ct);
        InventoryRackJsonExportResult? result = null;
        await using (var command = Cmd(db, tx, "SELECT result_json::text FROM operation WHERE systemhaus_id=@house AND actor_id=@actor AND request_id=@request",
            ("house", actor.HouseId), ("actor", actor.Id), ("request", requestId)))
            if (await command.ExecuteScalarAsync(ct) is string json) result = StoredInventoryRackJsonExport(json, customer, rack, requestId);
        await RequireReportAuthorization(db, tx, actor, customer, ct);
        await tx.CommitAsync(ct);
        return new(result is null ? "notRecorded" : "committed", customer, rack, requestId, result);
    }
}
