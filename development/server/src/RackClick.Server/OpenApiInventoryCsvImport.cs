namespace RackClick.Server;

public static partial class OpenApiDocument
{
    private static void AddInventoryCsvImports(Dictionary<string, object?> paths, Dictionary<string, object?> schemas)
    {
        object Closed(string[] required, params (string Key, object? Value)[] fields)
        { var value = (Dictionary<string, object?>)Shape(required, fields); value["additionalProperties"] = false; return value; }
        object uuid = Text("uuid"), sha = Obj(("type", "string"), ("pattern", "^[a-f0-9]{64}$"));
        object reserved = Obj(("type", "array"), ("items", uuid), ("uniqueItems", true), ("maxItems", 256));
        schemas["InventoryCsvImportInput"] = Closed(["rackId", "stageId", "originalSha256", "confirmedReservedPortIds"],
            ("rackId", uuid), ("stageId", uuid), ("originalSha256", sha), ("confirmedReservedPortIds", reserved));
        ((Dictionary<string, object?>)schemas["InventoryCsvImportInput"]!)["description"] =
            "Public CSV intent. Server resolves the owned staged original and executes the canonical connections.createBatch effect in the same transaction, including its typed Undo/Redo, audit and evidence. The request digest stays bound to this CSV stage/hash/rack/revision, including replay; replay still requires all five global import capabilities. Historical generic receipt lookup retains its current customer-read contract.";
        schemas["InventoryCsvEndpoint"] = Closed(["portId", "deviceId", "deviceName", "groupId", "groupName", "type", "typeLabel", "gn", "label", "status"],
            ("portId", uuid), ("deviceId", uuid), ("deviceName", Text()), ("groupId", uuid), ("groupName", Text()), ("type", Text()), ("typeLabel", Text()),
            ("gn", Obj(("type", "integer"), ("minimum", 1))), ("label", Text()), ("status", Text()));
        schemas["InventoryCsvRow"] = Closed(["rowNumber", "from", "to", "note"], ("rowNumber", Obj(("type", "integer"), ("minimum", 2))),
            ("from", Ref("InventoryCsvEndpoint")), ("to", Ref("InventoryCsvEndpoint")), ("note", Text()));
        schemas["InventoryCsvPair"] = Closed(["fromPortId", "toPortId", "note"], ("fromPortId", uuid), ("toPortId", uuid), ("note", Text()));
        schemas["InventoryCsvPreview"] = Closed(["kind", "customerId", "rackId", "stageId", "revision", "originalSha256", "rowCount", "pairs", "reservedPortIds", "rows"],
            ("kind", Obj(("type", "string"), ("enum", new[] { "inventoryCsvPreview" }))), ("customerId", uuid), ("rackId", uuid), ("stageId", uuid),
            ("revision", Obj(("type", "integer"), ("format", "int64"))), ("originalSha256", sha), ("rowCount", Obj(("type", "integer"), ("minimum", 1), ("maximum", 128))),
            ("pairs", ArrayOf(Ref("InventoryCsvPair"))), ("reservedPortIds", reserved), ("rows", ArrayOf(Ref("InventoryCsvRow"))));
        var command = (Dictionary<string, object?>)schemas["InventoryCommandRequest"]!;
        command["oneOf"] = ((object[])command["oneOf"]!).Append(Closed(["type", "payload"],
            ("type", Obj(("type", "string"), ("enum", new[] { "connections.importCsv" }))), ("payload", Ref("InventoryCsvImportInput")))).ToArray();
        var get = (Dictionary<string, object?>)Operation("previewInventoryCsvImport",
            "Read-only RC9 connection CSV preview from exact immutable actor-owned P01 staging. Requires current global systemhaus.manage, security.manage, customer.create, inventory.edit and reports.export plus target inventory.read. If-Match is the customer revision. JSON staging diagnostics do not validate CSV. Strict UTF8/BOM, comma, CR/LF/CRLF, quoted multiline and doubled quotes; 4MiB, 1–128 pairs, 64 columns, 8192 characters per cell. Names are exact inside the selected rack; positive decimal gn and optional raw/PT label type must identify exactly one port. Cross-rack, ambiguous, occupied, repeated, blocked and physically incompatible endpoints fail the complete preview. Rack/patch/created/color columns are ignored metadata. Commit only via connections.importCsv with stage/hash/rack/reserved IDs; no uploaded or suggested pairs. This is connection import, not backup restoration.",
            "200", Ref("InventoryCsvPreview"));
        var parameters = get.GetValueOrDefault("parameters") as List<object> ?? [];
        foreach (string name in new[] { "customerId", "rackId", "stageId" }) parameters.Add(Obj(("in", "path"), ("name", name), ("required", true), ("schema", uuid)));
        parameters.Add(Obj(("in", "header"), ("name", "If-Match"), ("required", true), ("schema", Text())));
        parameters.Add(Obj(("in", "query"), ("name", "originalSha256"), ("required", true), ("schema", sha))); get["parameters"] = parameters;
        var responses = (Dictionary<string, object?>)get["responses"]!;
        responses["403"] = Response("Current global import authority is missing.", Ref("Error"));
        responses["404"] = Response("Target/rack/stage missing or unreadable, or stage not owned by actor.", Ref("Error"));
        responses["409"] = Response("Original hash differs, endpoint occupied/blocked or physical pairing incompatible.", Ref("Error"));
        responses["412"] = Response("Customer revision changed; preview again.", Ref("Error"));
        responses["422"] = Response("Invalid/ambiguous CSV, strict UTF8/hash/query, exceeded limits, nonlocal row or nonpositive/nondecimal port number.", Ref("Error"));
        responses["428"] = Response("If-Match customer revision is required.", Ref("Error"));
        responses["429"] = Response("Inventory data rate limit exceeded.", Ref("Error"));
        paths["/api/v1/customers/{customerId}/racks/{rackId}/imports/csv/{stageId}/preview"] = Obj(("get", get));
    }
}
