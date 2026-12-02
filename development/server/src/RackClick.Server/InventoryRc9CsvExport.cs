using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using static RackClick.Server.InventoryJson;

namespace RackClick.Server;

/// <summary>Explicit inventory revision of one selected customer, never an authorization grant.</summary>
public sealed record InventoryRc9CsvExportTarget(Guid CustomerId, long Revision);
/// <summary>Immutable integrated connection report with an explicit safe CSV byte profile.</summary>
public sealed record InventoryRc9CsvExportReport(string Format, string Filename, string ContentType, string Encoding,
    string CsvValueEncoding, int RowCount, int ByteLength, string Sha256, string ContentBase64);
/// <summary>Actor-owned report receipt. Every customer still requires current read and export permission.</summary>
public sealed record InventoryRc9CsvExportReceipt(string Kind, Guid RequestId, Guid OperationId, string IntentSha256,
    string Scope, string Language, InventoryRc9CsvExportTarget[] Customers, InventoryRc9CsvExportReport Report);
/// <summary>Recovery or cancellation outcome; notRecorded is not a cancellation fence.</summary>
public sealed record InventoryRc9CsvExportState(string State, Guid RequestId, string IntentSha256, InventoryRc9CsvExportReceipt? Operation);

public sealed partial class InventoryStore
{
    private const string Rc9CsvExportFormat = "rc9-integrated-connections-v1";
    private sealed record Rc9CsvContent(byte[] Bytes, int RowCount);
    private static readonly string[] Rc9CsvExportColumns = ["Rack", "From Device", "From Port#", "From Type", "To Device", "To Port#", "To Type", "Cable/Note", "Cross-Rack", "Patch Status", "Created"];

    // Same finite BOM/quoted-CRLF/apostrophe profile as InventoryReports. A
    // streaming writer avoids retaining 500 complete customer snapshots at once.
    private sealed class Rc9CsvWriter : IDisposable
    {
        private readonly MemoryStream output = new();
        private static readonly UTF8Encoding Utf8 = new(false, true);
        private readonly bool includeCustomer;
        private readonly string language;
        internal int RowCount { get; private set; }
        internal Rc9CsvWriter(string scope, string language)
        {
            if (scope is not ("customer" or "customers") || language is not ("en" or "de" or "es")) throw new DomainError(422, "request_invalid");
            includeCustomer = scope == "customers"; this.language = language;
            output.Write([0xef, 0xbb, 0xbf]);
            Row(includeCustomer ? new[] { language switch { "de" => "Kunde", "es" => "Cliente", _ => "Client" } }.Concat(Rc9CsvExportColumns) : Rc9CsvExportColumns, false);
        }
        private void Row(IEnumerable<string> cells, bool protect)
        {
            static string Safe(string value)
            {
                string trimmed = value.TrimStart();
                return value.Length != 0 && (value[0] is '\'' or '\t' or '\r' or '\n' || trimmed.Length != 0 && trimmed[0] is '=' or '+' or '-' or '@') ? "'" + value : value;
            }
            string row = string.Join(",", cells.Select(value => "\"" + (protect ? Safe(value) : value).Replace("\"", "\"\"", StringComparison.Ordinal) + "\"")) + "\r\n";
            try
            {
                if (output.Length + Utf8.GetByteCount(row) > ReportMaximumBytes) throw new DomainError(422, "report_too_large");
                output.Write(Utf8.GetBytes(row));
            }
            catch (EncoderFallbackException) { throw new DomainError(422, "report_source_invalid"); }
        }
        private string Patch(string patch) => (language, patch) switch
        {
            (_, "none") => "—", ("de", "planned") => "Geplant", ("es", "planned") => "Planificado", (_, "planned") => "Planned",
            ("de", "progress") => "In Bearbeitung", ("es", "progress") => "En curso", (_, "progress") => "In Progress",
            ("de", "done") => "Abgeschlossen", ("es", "done") => "Terminado", (_, "done") => "Done",
            ("de", "tested") => "Getestet", ("es", "tested") => "Probado", (_, "tested") => "Tested",
            _ => throw new DomainError(422, "report_source_invalid")
        };
        internal void Append(JsonObject source)
        {
            try
            {
                var snapshot = source["snapshot"] as JsonObject ?? throw new DomainError(422, "report_source_invalid");
                var connections = snapshot["connections"]!.AsArray();
                if (connections.Count > ReportMaximumRows - RowCount) throw new DomainError(422, "report_too_large");
                Dictionary<Guid, JsonObject> Map(string key) => snapshot[key]!.AsArray().Select(item => item!.AsObject()).ToDictionary(row => Id(row, "id"));
                var racks = Map("racks"); var rooms = Map("rooms"); var devices = Map("devices"); var ports = Map("ports");
                var seen = new HashSet<Guid>();
                (JsonObject Port, JsonObject Device) Endpoint(Guid id)
                {
                    if (!ports.TryGetValue(id, out var port) || !devices.TryGetValue(Id(port, "deviceId"), out var device)) throw new DomainError(422, "report_source_invalid");
                    _ = InventoryRules.PortType(String(port, "type")); _ = Integer(port, "gn", 1, int.MaxValue);
                    Guid? rack = OptionalId(device, "rackId"), room = OptionalId(device, "roomId");
                    if (rack.HasValue ? !racks.ContainsKey(rack.Value) || room.HasValue || String(device, "kind") != "rackEquipment" :
                        !room.HasValue || !rooms.ContainsKey(room.Value) || String(device, "kind") is not ("dose" or "endDevice")) throw new DomainError(422, "report_source_invalid");
                    return (port, device);
                }
                string Location(JsonObject device) => OptionalId(device, "rackId") is Guid rack ? String(racks[rack], "name") :
                    (language switch { "de" => "Raum: ", "es" => "Sala: ", _ => "Room: " }) + String(rooms[Id(device, "roomId")], "name") + " [" + Id(device, "roomId").ToString("D") + "] / " + String(device, "name");
                foreach (var item in connections)
                {
                    var cable = item!.AsObject();
                    if (!seen.Add(Id(cable, "id"))) throw new DomainError(422, "report_source_invalid");
                    Guid fromId = Id(cable, "fromPortId"), toId = Id(cable, "toPortId");
                    if (fromId == toId) throw new DomainError(422, "report_source_invalid");
                    var from = Endpoint(fromId); var to = Endpoint(toId);
                    Guid? fromRack = OptionalId(from.Device, "rackId"), toRack = OptionalId(to.Device, "rackId");
                    bool local = fromRack.HasValue && fromRack == toRack;
                    string created;
                    if (cable["properties"] is JsonObject properties && properties["createdAt"] is JsonNode legacy)
                        created = legacy is JsonValue scalar && scalar.TryGetValue<string>(out string? text) && text is not null ? text : throw new DomainError(422, "report_source_invalid");
                    else if (DateTimeOffset.TryParse(String(cable, "createdAt"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var timestamp))
                        created = timestamp.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
                    else throw new DomainError(422, "report_source_invalid");
                    string[] cells = [fromRack is Guid rack ? String(racks[rack], "name") : "", String(from.Device, "name"), Integer(from.Port, "gn", 1, int.MaxValue).ToString(CultureInfo.InvariantCulture),
                        InventoryCsvTypeLabel(String(from.Port, "type")), String(to.Device, "name"), Integer(to.Port, "gn", 1, int.MaxValue).ToString(CultureInfo.InvariantCulture),
                        InventoryCsvTypeLabel(String(to.Port, "type")), String(cable, "note"), local ? "" : Location(from.Device) + " → " + Location(to.Device), Patch(String(cable, "patch")), created];
                    Row(includeCustomer ? new[] { String(source, "name") }.Concat(cells) : cells, true); RowCount++;
                }
            }
            catch (Exception error) when (error is InvalidOperationException or ArgumentException or FormatException or KeyNotFoundException or NullReferenceException)
            { throw new DomainError(422, "report_source_invalid"); }
        }
        internal Rc9CsvContent Finish() => new(output.ToArray(), RowCount);
        public void Dispose() => output.Dispose();
    }
    private static Rc9CsvContent BuildInventoryRc9CsvExport(JsonArray customers, string scope, string language)
    {
        using var writer = new Rc9CsvWriter(scope, language);
        foreach (var customer in customers) writer.Append(customer as JsonObject ?? throw new DomainError(422, "report_source_invalid"));
        return writer.Finish();
    }

    private sealed record Rc9CsvIntent(string Scope, string Language, InventoryRc9CsvExportTarget[] Customers);
    private sealed record Rc9CsvMetadata(Rc9CsvIntent Intent, string Digest, JsonObject Value);
    private const int Rc9CsvMaximumCustomers = 500;
    private static Rc9CsvIntent ParseRc9CsvIntent(JsonObject body)
    {
        DataKeys(body, "formatVersion", "scope", "language", "customers"); _ = Integer(body, "formatVersion", 1, 1);
        string scope = String(body, "scope"), language = String(body, "language");
        if (scope is not ("customer" or "customers") || language is not ("en" or "de" or "es")) throw new DomainError(422, "request_invalid");
        var targets = Array(body, "customers", Rc9CsvMaximumCustomers).Select(item =>
        {
            var row = item as JsonObject ?? throw new DomainError(422, "request_invalid"); DataKeys(row, "customerId", "revision");
            if (!Guid.TryParseExact(String(row, "customerId"), "D", out var customer) || customer == Guid.Empty) throw new DomainError(422, "request_invalid");
            return new InventoryRc9CsvExportTarget(customer, DataRevision(row));
        }).OrderBy(target => target.CustomerId.ToString("D"), StringComparer.Ordinal).ToArray();
        if (targets.Length == 0 || scope == "customer" && targets.Length != 1 || targets.Select(target => target.CustomerId).Distinct().Count() != targets.Length)
            throw new DomainError(422, "request_invalid");
        return new(scope, language, targets);
    }
    private static JsonObject Rc9CsvIntentJson(Rc9CsvIntent intent) => new()
    {
        ["formatVersion"] = 1, ["scope"] = intent.Scope, ["language"] = intent.Language,
        ["customers"] = new JsonArray(intent.Customers.Select(target => (JsonNode)new JsonObject { ["customerId"] = target.CustomerId.ToString("D"), ["revision"] = target.Revision }).ToArray())
    };
    private static string Rc9CsvIntentDigest(Actor actor, Rc9CsvIntent intent) => ImportHash(new JsonObject
    {
        ["version"] = 1, ["houseId"] = actor.HouseId.ToString("D"), ["actorId"] = actor.Id.ToString("D"),
        ["action"] = "reports.rc9Csv.export", ["intent"] = Rc9CsvIntentJson(intent)
    });
    private static string Rc9CsvQueryHash(string hash)
        => hash.Length == 64 && hash.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f') ? hash : throw new DomainError(422, "request_invalid");
    // Preliminary capability queries do not lock actor/session ahead of customer.
    private static async Task Rc9CsvCapabilities(NpgsqlConnection db, NpgsqlTransaction tx, Actor actor, Rc9CsvIntent intent, CancellationToken ct)
    {
        foreach (var target in intent.Customers)
        {
            await RequireRead(db, tx, actor, target.CustomerId, ct);
            if (!await PostgresStore.Can(db, tx, actor, target.CustomerId, Capabilities.ReportsExport, ct)) throw new DomainError(403, "forbidden");
        }
    }
    private static async Task Rc9CsvAuthority(NpgsqlConnection db, NpgsqlTransaction tx, Actor actor, Rc9CsvIntent intent, CancellationToken ct)
    {
        await PostgresStore.RequireCurrentSession(db, tx, actor, ct);
        await Rc9CsvCapabilities(db, tx, actor, intent, ct);
        await PostgresStore.RequireCurrentSession(db, tx, actor, ct);
    }
    private static async Task Rc9CsvAdmission(NpgsqlConnection db, NpgsqlTransaction tx, Actor actor, Guid request, CancellationToken ct)
    {
        if (request == Guid.Empty) throw new DomainError(422, "request_id_invalid");
        await ClientInventoryAdmission(db, tx, ct);
        await PostgresStore.LockOperation(db, tx, actor, request, ct, allowReport: true);
        await using var house = Cmd(db, tx, "SELECT id FROM systemhaus WHERE id=@house FOR SHARE", ("house", actor.HouseId));
        if (await house.ExecuteScalarAsync(ct) is not Guid) throw new DomainError(404, "not_found");
    }
    private static async Task<List<(InventoryRc9CsvExportTarget Target, string Name, long Current)>> LockRc9CsvCustomers(
        NpgsqlConnection db, NpgsqlTransaction tx, Actor actor, Rc9CsvIntent intent, CancellationToken ct)
    {
        var result = new List<(InventoryRc9CsvExportTarget, string, long)>();
        foreach (var target in intent.Customers)
        {
            await using var command = Cmd(db, tx, "SELECT name,revision FROM customer WHERE systemhaus_id=@house AND id=@customer FOR SHARE", ("house", actor.HouseId), ("customer", target.CustomerId));
            await using var row = await command.ExecuteReaderAsync(ct);
            if (!await row.ReadAsync(ct)) throw new DomainError(404, "not_found");
            result.Add((target, row.GetString(0), row.GetInt64(1)));
        }
        return result;
    }
    private static async Task<Rc9CsvMetadata?> ReadRc9CsvMetadata(NpgsqlConnection db, NpgsqlTransaction tx, Actor actor, Guid request, CancellationToken ct)
    {
        // Authorize the finite manifest before materializing any report bytes.
        await using var command = Cmd(db, tx, "SELECT request_hash,CASE WHEN result_json->>'kind' IN ('inventoryRc9CsvExport','inventoryRc9CsvExportCancelled') THEN (result_json-'report')::text ELSE NULL END FROM operation WHERE systemhaus_id=@house AND actor_id=@actor AND request_id=@request",
            ("house", actor.HouseId), ("actor", actor.Id), ("request", request));
        string digest, json;
        await using (var row = await command.ExecuteReaderAsync(ct))
        {
            if (!await row.ReadAsync(ct)) return null;
            if (row.IsDBNull(1)) throw new DomainError(404, "not_found");
            digest = row.GetString(0); json = row.GetString(1);
        }
        try
        {
            var value = JsonNode.Parse(json)!.AsObject();
            DataKeys(value, "kind", "requestId", "operationId", "intentSha256", "scope", "language", "customers");
            if (String(value, "kind") is not ("inventoryRc9CsvExport" or "inventoryRc9CsvExportCancelled") || Id(value, "requestId") != request) throw new DomainError(404, "not_found");
            _ = Id(value, "operationId");
            var body = new JsonObject { ["formatVersion"] = 1, ["scope"] = value["scope"]!.DeepClone(), ["language"] = value["language"]!.DeepClone(), ["customers"] = value["customers"]!.DeepClone() };
            var intent = ParseRc9CsvIntent(body);
            if (Rc9CsvIntentDigest(actor, intent) != digest || String(value, "intentSha256") != digest) throw new DomainError(404, "not_found");
            return new(intent, digest, value);
        }
        catch (Exception error) when (error is DomainError or InvalidOperationException or JsonException or ArgumentException or FormatException or NullReferenceException)
        { throw new DomainError(404, "not_found"); }
    }
    private static async Task<InventoryRc9CsvExportReceipt> ReadRc9CsvReceipt(NpgsqlConnection db, NpgsqlTransaction tx, Actor actor, Guid request, Rc9CsvMetadata metadata, CancellationToken ct)
    {
        await using var command = Cmd(db, tx, "SELECT result_json::text FROM operation WHERE systemhaus_id=@house AND actor_id=@actor AND request_id=@request", ("house", actor.HouseId), ("actor", actor.Id), ("request", request));
        string json = await command.ExecuteScalarAsync(ct) as string ?? throw new DomainError(404, "not_found");
        try
        {
            var value = JsonNode.Parse(json)!.AsObject(); var header = value.DeepClone().AsObject(); header.Remove("report");
            if (!JsonNode.DeepEquals(header, metadata.Value) || String(header, "kind") != "inventoryRc9CsvExport") throw new DomainError(404, "not_found");
            DataKeys(value, "kind", "requestId", "operationId", "intentSha256", "scope", "language", "customers", "report");
            var report = value["report"]!.AsObject(); DataKeys(report, "format", "filename", "contentType", "encoding", "csvValueEncoding", "rowCount", "byteLength", "sha256", "contentBase64");
            if (String(report, "format") != Rc9CsvExportFormat || String(report, "filename") != $"rackclick-connections-{request:D}.csv" || String(report, "contentType") != ReportContentType ||
                String(report, "encoding") != ReportEncoding || String(report, "csvValueEncoding") != ReportValueEncoding) throw new DomainError(404, "not_found");
            _ = Integer(report, "rowCount", 0, ReportMaximumRows); int length = Integer(report, "byteLength", 3, ReportMaximumBytes);
            string base64 = String(report, "contentBase64");
            if (base64.Length > ((ReportMaximumBytes + 2) / 3) * 4) throw new DomainError(404, "not_found");
            byte[] bytes = Convert.FromBase64String(base64);
            if (bytes.Length != length || Convert.ToBase64String(bytes) != base64 || !bytes.AsSpan().StartsWith(new byte[] { 0xef, 0xbb, 0xbf }) || ImportBytesHash(bytes) != String(report, "sha256")) throw new DomainError(404, "not_found");
            return JsonSerializer.Deserialize<InventoryRc9CsvExportReceipt>(json, Json) ?? throw new DomainError(404, "not_found");
        }
        catch (Exception error) when (error is DomainError or InvalidOperationException or JsonException or ArgumentException or FormatException or NullReferenceException)
        { throw new DomainError(404, "not_found"); }
    }
    private static Task SaveRc9CsvOperation(NpgsqlConnection db, NpgsqlTransaction tx, Actor actor, Guid request, string digest, Guid operation,
        string action, JsonObject value, JsonObject metadata, CancellationToken ct)
        => SaveImport(db, tx, actor, request, digest, operation, action, value, metadata, ct);

    public async Task<InventoryRc9CsvExportReceipt> GenerateInventoryRc9CsvExport(Actor actor, JsonElement input, Guid request, CancellationToken ct)
    {
        var intent = ParseRc9CsvIntent(Object(input)); string digest = Rc9CsvIntentDigest(actor, intent);
        await using var db = await source.OpenConnectionAsync(ct); await using var tx = await db.BeginTransactionAsync(ct);
        try
        {
            await Rc9CsvCapabilities(db, tx, actor, intent, ct); await Rc9CsvAdmission(db, tx, actor, request, ct);
            var targets = await LockRc9CsvCustomers(db, tx, actor, intent, ct); await Rc9CsvAuthority(db, tx, actor, intent, ct);
            var prior = await ReadRc9CsvMetadata(db, tx, actor, request, ct);
            if (prior is not null)
            {
                if (prior.Digest != digest) throw new DomainError(409, "request_id_reused");
                if (String(prior.Value, "kind") == "inventoryRc9CsvExportCancelled") throw new DomainError(409, "operation_cancelled");
                var existing = await ReadRc9CsvReceipt(db, tx, actor, request, prior, ct);
                await Rc9CsvAuthority(db, tx, actor, intent, ct); await tx.CommitAsync(ct); return existing;
            }
            await OperationCancellation.EnsureNotCanceled(db, tx, actor, request, digest, ct);
            foreach (var target in targets) Revisions.Require(target.Target.Revision, target.Current);
            long total = 0;
            foreach (var target in targets)
            {
                await using var check = Cmd(db, tx, "SELECT count(*),coalesce(bool_or((SELECT count(*) FROM inventory_connection_endpoint e WHERE e.systemhaus_id=c.systemhaus_id AND e.customer_id=c.customer_id AND e.connection_id=c.id)<>2),false) FROM inventory_connection c WHERE c.systemhaus_id=@house AND c.customer_id=@customer", ("house", actor.HouseId), ("customer", target.Target.CustomerId));
                await using var row = await check.ExecuteReaderAsync(ct); _ = await row.ReadAsync(ct); total += row.GetInt64(0);
                if (row.GetBoolean(1)) throw new DomainError(422, "report_source_invalid");
                if (total > ReportMaximumRows) throw new DomainError(422, "report_too_large");
            }
            using var writer = new Rc9CsvWriter(intent.Scope, intent.Language);
            foreach (var target in targets) writer.Append(new JsonObject { ["customerId"] = target.Target.CustomerId.ToString("D"), ["revision"] = target.Current, ["name"] = target.Name,
                ["snapshot"] = JsonNode.Parse(await Snapshot(db, tx, actor, target.Target.CustomerId, ct)) });
            var content = writer.Finish(); Guid operation = Guid.NewGuid();
            var report = new InventoryRc9CsvExportReport(Rc9CsvExportFormat, $"rackclick-connections-{request:D}.csv", ReportContentType, ReportEncoding, ReportValueEncoding,
                content.RowCount, content.Bytes.Length, ImportBytesHash(content.Bytes), Convert.ToBase64String(content.Bytes));
            var receipt = new InventoryRc9CsvExportReceipt("inventoryRc9CsvExport", request, operation, digest, intent.Scope, intent.Language, intent.Customers, report);
            var metadata = Rc9CsvIntentJson(intent); metadata["intentSha256"] = digest; metadata["rowCount"] = report.RowCount; metadata["byteLength"] = report.ByteLength; metadata["sha256"] = report.Sha256;
            await SaveRc9CsvOperation(db, tx, actor, request, digest, operation, "reports.rc9Csv.generate", JsonSerializer.SerializeToNode(receipt, Json)!.AsObject(), metadata, ct);
            await Rc9CsvAuthority(db, tx, actor, intent, ct); await tx.CommitAsync(ct); return receipt;
        }
        catch (PostgresException error) when (error.SqlState is "23503" or "23505" or "23514") { throw new DomainError(409, "report_conflict"); }
    }

    public async Task<InventoryRc9CsvExportState> InventoryRc9CsvExportOperation(Actor actor, Guid request, string intentSha256, CancellationToken ct)
    {
        string hash = Rc9CsvQueryHash(intentSha256);
        await using var db = await source.OpenConnectionAsync(ct); await using var tx = await db.BeginTransactionAsync(ct);
        await Rc9CsvAdmission(db, tx, actor, request, ct); var metadata = await ReadRc9CsvMetadata(db, tx, actor, request, ct);
        InventoryRc9CsvExportReceipt? receipt = null; string state = "notRecorded";
        if (metadata is not null)
        {
            await Rc9CsvCapabilities(db, tx, actor, metadata.Intent, ct); _ = await LockRc9CsvCustomers(db, tx, actor, metadata.Intent, ct); await Rc9CsvAuthority(db, tx, actor, metadata.Intent, ct);
            if (metadata.Digest != hash) throw new DomainError(404, "not_found");
            state = String(metadata.Value, "kind") == "inventoryRc9CsvExportCancelled" ? "cancelled" : "committed";
            if (state == "committed") receipt = await ReadRc9CsvReceipt(db, tx, actor, request, metadata, ct);
            await Rc9CsvAuthority(db, tx, actor, metadata.Intent, ct);
        }
        await PostgresStore.RequireCurrentSession(db, tx, actor, ct); await tx.CommitAsync(ct); return new(state, request, hash, receipt);
    }
    public async Task<InventoryRc9CsvExportState> CancelInventoryRc9CsvExport(Actor actor, Guid request, string intentSha256, JsonElement input, CancellationToken ct)
    {
        var intent = ParseRc9CsvIntent(Object(input)); string digest = Rc9CsvIntentDigest(actor, intent);
        if (Rc9CsvQueryHash(intentSha256) != digest) throw new DomainError(409, "request_id_reused");
        await using var db = await source.OpenConnectionAsync(ct); await using var tx = await db.BeginTransactionAsync(ct);
        await Rc9CsvCapabilities(db, tx, actor, intent, ct); await Rc9CsvAdmission(db, tx, actor, request, ct);
        _ = await LockRc9CsvCustomers(db, tx, actor, intent, ct); await Rc9CsvAuthority(db, tx, actor, intent, ct);
        var prior = await ReadRc9CsvMetadata(db, tx, actor, request, ct); InventoryRc9CsvExportReceipt? receipt = null; string state;
        if (prior is not null)
        {
            if (prior.Digest != digest) throw new DomainError(409, "request_id_reused");
            state = String(prior.Value, "kind") == "inventoryRc9CsvExportCancelled" ? "cancelled" : "committed";
            if (state == "committed") receipt = await ReadRc9CsvReceipt(db, tx, actor, request, prior, ct);
        }
        else
        {
            await OperationCancellation.EnsureNotCanceled(db, tx, actor, request, digest, ct); state = "cancelled"; Guid operation = Guid.NewGuid();
            var value = Rc9CsvIntentJson(intent); value.Remove("formatVersion"); value["kind"] = "inventoryRc9CsvExportCancelled"; value["requestId"] = request.ToString("D"); value["operationId"] = operation.ToString("D"); value["intentSha256"] = digest;
            var metadata = Rc9CsvIntentJson(intent); metadata["intentSha256"] = digest;
            await SaveRc9CsvOperation(db, tx, actor, request, digest, operation, "reports.rc9Csv.cancel", value, metadata, ct);
        }
        await Rc9CsvAuthority(db, tx, actor, intent, ct); await tx.CommitAsync(ct); return new(state, request, digest, receipt);
    }
}
