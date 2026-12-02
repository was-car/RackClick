using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Npgsql;
using RackClick.Domain;
using static RackClick.Server.InventoryJson;

namespace RackClick.Server;

public sealed partial class InventoryStore
{
    private const int InventoryCsvMaximumBytes = 4 * 1024 * 1024;
    private const int InventoryCsvMaximumPairs = 128;
    private const int InventoryCsvMaximumColumns = 64;
    private const int InventoryCsvMaximumCell = 8192;
    private sealed record InventoryCsvRecord(int Number, string[] Cells);

    // The adopted RC9 PT labels are format aliases, not connector identities.
    // New server families accept their raw type; no fabricated legacy aliases.
    private static string InventoryCsvTypeLabel(string type) => type switch
    {
        "rj45" => "RJ45", "rj45_poe" => "RJ45 PoE", "sfp" => "SFP/SFP+", "sfp28" => "SFP28", "qsfp" => "QSFP+",
        "mgmt" => "MGMT", "console" => "Console", "power" => "Power", "usb_a" => "USB-A", "usb_c" => "USB-C", _ => type
    };

    private static List<InventoryCsvRecord> ParseInventoryCsv(byte[] bytes)
    {
        if (bytes.Length > InventoryCsvMaximumBytes) throw new DomainError(422, "inventory_csv_too_large");
        string text;
        int offset = bytes.AsSpan().StartsWith(new byte[] { 0xef, 0xbb, 0xbf }) ? 3 : 0;
        try { text = new UTF8Encoding(false, true).GetString(bytes, offset, bytes.Length - offset); }
        catch (DecoderFallbackException) { throw new DomainError(422, "inventory_csv_encoding_invalid"); }
        var records = new List<InventoryCsvRecord>(); var cells = new List<string>(); var cell = new StringBuilder();
        bool quoted = false, closed = false, started = false; int number = 1;
        void Append(char value)
        {
            if (value == '\0' || (char.IsControl(value) && value is not ('\r' or '\n' or '\t')))
                throw new DomainError(422, "inventory_csv_invalid");
            if (cell.Length >= InventoryCsvMaximumCell) throw new DomainError(422, "inventory_csv_cell_too_large");
            cell.Append(value); started = true;
        }
        void Cell()
        {
            if (cells.Count >= InventoryCsvMaximumColumns) throw new DomainError(422, "inventory_csv_too_many_columns");
            // Names and notes are literal data. Trimming them could redirect a
            // quoted name to a different device, or silently change its note.
            cells.Add(cell.ToString()); cell.Clear(); closed = false; started = false;
        }
        void Record()
        {
            Cell();
            // RC9 ignores empty records. They consume the byte budget, not memory or pair slots.
            if (cells.Any(value => !string.IsNullOrWhiteSpace(value)))
            {
                if (records.Count >= InventoryCsvMaximumPairs + 1) throw new DomainError(422, "inventory_csv_too_many_pairs");
                records.Add(new(number, cells.ToArray()));
            }
            cells.Clear(); number++;
        }
        for (int i = 0; i < text.Length; i++)
        {
            char value = text[i];
            if (quoted)
            {
                if (value != '"') Append(value);
                else if (i + 1 < text.Length && text[i + 1] == '"') { Append('"'); i++; }
                else { quoted = false; closed = true; }
                continue;
            }
            if (value == ',') { Cell(); continue; }
            if (value is '\r' or '\n')
            {
                if (value == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                Record(); continue;
            }
            if (closed) throw new DomainError(422, "inventory_csv_invalid");
            if (value == '"')
            {
                if (started || cell.Length != 0) throw new DomainError(422, "inventory_csv_invalid");
                quoted = true; started = true;
            }
            else Append(value);
        }
        if (quoted) throw new DomainError(422, "inventory_csv_invalid");
        if (started || closed || cell.Length != 0 || cells.Count != 0) Record();
        return records;
    }

    private static JsonObject PrepareInventoryCsv(byte[] bytes, Guid rackId, JsonObject snapshot)
    {
        var records = ParseInventoryCsv(bytes);
        if (records.Count == 0) throw new DomainError(422, "inventory_csv_headers_invalid");
        string[] headers = records[0].Cells.Select(value => value.Trim().ToLowerInvariant()).ToArray();
        if (headers.Any(value => value.Length is < 1 or > 256 || value.Any(char.IsControl)) ||
            headers.Distinct(StringComparer.Ordinal).Count() != headers.Length)
            throw new DomainError(422, "inventory_csv_headers_invalid");
        int Column(string pattern, bool required)
        {
            int[] indexes = headers.Select((value, index) => (value, index))
                .Where(pair => Regex.IsMatch(pair.value, pattern, RegexOptions.CultureInvariant | RegexOptions.NonBacktracking))
                .Select(pair => pair.index).ToArray();
            if (indexes.Length > 1 || (required && indexes.Length == 0)) throw new DomainError(422, "inventory_csv_headers_invalid");
            return indexes.Length == 0 ? -1 : indexes[0];
        }
        int fromDevice = Column("from.*dev", true), fromPort = Column("from.*port", true), toDevice = Column("to.*dev", true),
            toPort = Column("to.*port", true), fromType = Column("from.*type", false), toType = Column("to.*type", false),
            noteColumn = Column("cable|note", false), crossColumn = Column("cross", false);
        int[] usedColumns = new[] { fromDevice, fromPort, toDevice, toPort, fromType, toType, noteColumn, crossColumn }.Where(index => index >= 0).ToArray();
        if (usedColumns.Distinct().Count() != usedColumns.Length) throw new DomainError(422, "inventory_csv_headers_invalid");
        if (records.Count == 1) throw new DomainError(422, "inventory_csv_pairs_required");
        if (records.Skip(1).Any(record => record.Cells.Length != headers.Length)) throw new DomainError(422, "inventory_csv_invalid");
        if (!snapshot["racks"]!.AsArray().Any(item => Id(item!.AsObject(), "id") == rackId)) throw new DomainError(404, "not_found");

        var devices = snapshot["devices"]!.AsArray().Select(item => item!.AsObject())
            .Where(device => OptionalId(device, "rackId") == rackId).ToLookup(device => String(device, "name"), StringComparer.Ordinal);
        var ports = snapshot["ports"]!.AsArray().Select(item => item!.AsObject()).ToLookup(port => Id(port, "deviceId"));
        var groups = snapshot["portGroups"]!.AsArray().Select(item => item!.AsObject()).ToDictionary(group => Id(group, "id"));
        // All customer connections participate, including connections crossing rack boundaries.
        var occupied = snapshot["connections"]!.AsArray().SelectMany(item => new[]
            { Id(item!.AsObject(), "fromPortId"), Id(item.AsObject(), "toPortId") }).ToHashSet();
        var pending = new HashSet<Guid>(); var reserved = new HashSet<Guid>(); var pairs = new JsonArray(); var rows = new JsonArray();
        (JsonObject Device, JsonObject Port) Endpoint(string name, string number, string type)
        {
            number = number.Trim(); type = type.Trim();
            var matches = devices[name].ToArray();
            if (matches.Length != 1) throw new DomainError(422, matches.Length == 0 ? "inventory_csv_device_missing" : "inventory_csv_device_ambiguous");
            if (number.Length == 0 || number.Any(c => c is not (>= '0' and <= '9')) ||
                !int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int gn) || gn <= 0)
                throw new DomainError(422, "inventory_csv_port_number_invalid");
            var device = matches[0];
            var matchesPort = ports[Id(device, "id")].Where(port => Integer(port, "gn", 1, int.MaxValue) == gn &&
                (type.Length == 0 || type == String(port, "type") || type == InventoryCsvTypeLabel(String(port, "type")))).ToArray();
            if (matchesPort.Length != 1) throw new DomainError(422, matchesPort.Length == 0 ? "inventory_csv_port_missing" : "inventory_csv_port_ambiguous");
            return (device, matchesPort[0]);
        }
        JsonObject Describe(JsonObject device, JsonObject port)
        {
            Guid groupId = Id(port, "groupId");
            if (!groups.TryGetValue(groupId, out var group)) throw new DomainError(409, "inventory_csv_snapshot_invalid");
            return new JsonObject
            {
                ["portId"] = Id(port, "id").ToString("D"), ["deviceId"] = Id(device, "id").ToString("D"), ["deviceName"] = String(device, "name"),
                ["groupId"] = groupId.ToString("D"), ["groupName"] = String(group, "name"), ["type"] = String(port, "type"),
                ["typeLabel"] = InventoryCsvTypeLabel(String(port, "type")), ["gn"] = Integer(port, "gn", 1, int.MaxValue),
                ["label"] = String(port, "label", ""), ["status"] = String(port, "status")
            };
        }
        foreach (var record in records.Skip(1))
        {
            string[] values = record.Cells;
            if (crossColumn >= 0 && values[crossColumn].Length != 0) throw new DomainError(422, "inventory_csv_cross_rack_unsupported");
            var from = Endpoint(values[fromDevice], values[fromPort], fromType < 0 ? "" : values[fromType]);
            var to = Endpoint(values[toDevice], values[toPort], toType < 0 ? "" : values[toType]);
            Guid first = Id(from.Port, "id"), second = Id(to.Port, "id");
            if (first == second) throw new DomainError(422, "same_port");
            if (!pending.Add(first) || !pending.Add(second)) throw new DomainError(422, "duplicate_ids");
            if (occupied.Contains(first) || occupied.Contains(second)) throw new DomainError(409, "port_occupied");
            if (new[] { from.Port, to.Port }.Any(port => String(port, "status") is "disabled" or "faulty")) throw new DomainError(409, "port_blocked");
            FamilyLRules.PowerPair(String(from.Port, "type"), String(from.Port, "powerRole"), PowerSystem(from.Port),
                String(to.Port, "type"), String(to.Port, "powerRole"), PowerSystem(to.Port));
            InventoryRules.RequireConnectorPair(String(from.Port, "type"), String(to.Port, "type"),
                from.Device["hardwareProfileKey"] is not null || to.Device["hardwareProfileKey"] is not null);
            foreach (var port in new[] { from.Port, to.Port }) if (String(port, "status") == "reserved") reserved.Add(Id(port, "id"));
            string note = FreeText.Validate(noteColumn < 0 ? "" : values[noteColumn], 2000);
            pairs.Add(new JsonObject { ["fromPortId"] = first.ToString("D"), ["toPortId"] = second.ToString("D"), ["note"] = note });
            rows.Add(new JsonObject { ["rowNumber"] = record.Number, ["from"] = Describe(from.Device, from.Port), ["to"] = Describe(to.Device, to.Port), ["note"] = note });
        }
        return new JsonObject { ["rowCount"] = pairs.Count, ["pairs"] = pairs, ["reservedPortIds"] = new JsonArray(reserved.Order().Select(id => (JsonNode)JsonValue.Create(id.ToString("D"))!).ToArray()), ["rows"] = rows };
    }

    private static string InventoryCsvHash(string hash)
    {
        if (hash.Length != 64 || hash.Any(c => c is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
            throw new DomainError(422, "import_hash_invalid");
        return hash;
    }
    private static async Task<byte[]> InventoryCsvSource(NpgsqlConnection db, NpgsqlTransaction tx, Actor actor, Guid stageId, string originalSha256, CancellationToken ct)
    {
        _ = InventoryCsvHash(originalSha256);
        var stage = (await ReadImport(db, tx, actor, stageId, ct))?.Value ?? throw new DomainError(404, "not_found");
        if (String(stage, "kind") != "inventoryImportStage") throw new DomainError(404, "not_found");
        var receipt = ImportReceipt(stage, stageId); byte[] bytes = ImportBytes(String(stage, "originalBase64"));
        string actual = ImportBytesHash(bytes);
        if (actual != String(receipt, "originalSha256") || actual != originalSha256) throw new DomainError(409, "import_original_invalid");
        return bytes;
    }

    public async Task<JsonObject> PreviewInventoryCsvImport(Actor actor, Guid customer, Guid rackId, Guid stageId, string originalSha256, long expected, CancellationToken ct)
    {
        _ = InventoryCsvHash(originalSha256);
        await using var db = await source.OpenConnectionAsync(ct); await using var tx = await db.BeginTransactionAsync(ct);
        // Same lock order as inventory writers: House, customer, then session/permissions.
        await using (var house = Cmd(db, tx, "SELECT id FROM systemhaus WHERE id=@house FOR SHARE", ("house", actor.HouseId)))
            if (await house.ExecuteScalarAsync(ct) is not Guid) throw new DomainError(404, "not_found");
        long revision;
        await using (var scope = Cmd(db, tx, "SELECT revision FROM customer WHERE systemhaus_id=@house AND id=@customer FOR SHARE", ("house", actor.HouseId), ("customer", customer)))
            revision = await scope.ExecuteScalarAsync(ct) is long value ? value : throw new DomainError(404, "not_found");
        await ImportAuthority(db, tx, actor, ct); await RequireRead(db, tx, actor, customer, ct); Revisions.Require(expected, revision);
        byte[] bytes = await InventoryCsvSource(db, tx, actor, stageId, originalSha256, ct);
        var preview = PrepareInventoryCsv(bytes, rackId, JsonNode.Parse(await Snapshot(db, tx, actor, customer, ct))!.AsObject());
        // Pair reads are authoritative and reuse every existing physical/occupancy rule.
        foreach (var pair in preview["pairs"]!.AsArray())
            _ = await Pair(db, tx, actor, customer, Id(pair!.AsObject(), "fromPortId"), Id(pair.AsObject(), "toPortId"), null, ct);
        preview["kind"] = "inventoryCsvPreview"; preview["customerId"] = customer.ToString("D"); preview["rackId"] = rackId.ToString("D");
        preview["stageId"] = stageId.ToString("D"); preview["revision"] = revision; preview["originalSha256"] = originalSha256;
        await ImportAuthority(db, tx, actor, ct); await RequireRead(db, tx, actor, customer, ct); await tx.CommitAsync(ct); return preview;
    }

    // Execute owns the lock, transaction, original request digest and mutation.
    // Resolve before beginning its canonical batch journal, enabling the same
    // typed Undo/Redo as connections.createBatch without importing bytes again.
    // Browser-suggested pairs are never accepted, including on this internal path.
    private static async Task<JsonObject> ResolveCsvConnectionBatch(NpgsqlConnection db, NpgsqlTransaction tx, Actor actor, Guid customer, JsonObject payload, CancellationToken ct)
    {
        DataKeys(payload, "rackId", "stageId", "originalSha256", "confirmedReservedPortIds");
        Guid rack = Id(payload, "rackId"), stage = Id(payload, "stageId"); string hash = InventoryCsvHash(String(payload, "originalSha256"));
        Guid[] confirmed = Ids(payload, "confirmedReservedPortIds");
        await ImportAuthority(db, tx, actor, ct); await RequireRead(db, tx, actor, customer, ct);
        byte[] bytes = await InventoryCsvSource(db, tx, actor, stage, hash, ct);
        var resolved = PrepareInventoryCsv(bytes, rack, JsonNode.Parse(await Snapshot(db, tx, actor, customer, ct))!.AsObject());
        var batch = new JsonObject { ["pairs"] = resolved["pairs"]!.DeepClone(),
            ["confirmedReservedPortIds"] = new JsonArray(confirmed.Select(id => (JsonNode)JsonValue.Create(id.ToString("D"))!).ToArray()) };
        await ImportAuthority(db, tx, actor, ct); await RequireRead(db, tx, actor, customer, ct); return batch;
    }
}
