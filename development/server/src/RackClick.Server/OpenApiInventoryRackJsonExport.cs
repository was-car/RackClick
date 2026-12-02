namespace RackClick.Server;

public static partial class OpenApiDocument
{
    private static void AddInventoryRackJsonExports(Dictionary<string, object?> paths, Dictionary<string, object?> schemas)
    {
        object text = Text(), uuid = Text("uuid"), revision = Obj(("type", "integer"), ("format", "int64"), ("minimum", 1));
        schemas["InventoryRackJsonExportRequest"] = Shape(["formatVersion", "scope"],
            ("formatVersion", Obj(("type", "integer"), ("enum", new[] { 1 }))),
            ("scope", Obj(("type", "string"), ("enum", new[] { "rack" }))));
        ((Dictionary<string, object?>)schemas["InventoryRackJsonExportRequest"]!)["additionalProperties"] = false;
        schemas["InventoryRackJsonArchive"] = Shape(["format", "scope", "filename", "contentType", "encoding", "rowCount", "byteLength", "sha256", "contentBase64"],
            ("format", Obj(("type", "string"), ("enum", new[] { "RackClickInventoryRack-v1", "RackClickInventoryRack-v2" }))),
            ("scope", Obj(("type", "string"), ("enum", new[] { "rack" }))), ("filename", text),
            ("contentType", Obj(("type", "string"), ("enum", new[] { "application/json; charset=utf-8" }))),
            ("encoding", Obj(("type", "string"), ("enum", new[] { "utf-8" }))),
            ("rowCount", Obj(("type", "integer"), ("minimum", 1), ("maximum", 100000))),
            ("byteLength", Obj(("type", "integer"), ("minimum", 1), ("maximum", 4194304))),
            ("sha256", Obj(("type", "string"), ("pattern", "^[0-9a-f]{64}$"))), ("contentBase64", Text("byte")));
        schemas["InventoryRackJsonExportResult"] = Shape(["kind", "customerId", "rackId", "revision", "requestId", "operationId", "archive"],
            ("kind", Obj(("type", "string"), ("enum", new[] { "inventoryRackExport" }))),
            ("customerId", uuid), ("rackId", uuid), ("revision", revision), ("requestId", uuid), ("operationId", uuid), ("archive", Ref("InventoryRackJsonArchive")));
        schemas["InventoryRackJsonExportStatus"] = Shape(["state", "customerId", "rackId", "requestId", "operation"],
            ("state", Obj(("type", "string"), ("enum", new[] { "committed", "notRecorded" }))),
            ("customerId", uuid), ("rackId", uuid), ("requestId", uuid),
            ("operation", Obj(("anyOf", new[] { Ref("InventoryRackJsonExportResult"), Obj(("type", "null")) }))));
        var generate = (Dictionary<string, object?>)Operation("generateInventoryRackJsonExport",
            "Export the chosen rack and connected component from current SQL snapshot. Closure includes physical cables and mount parents/children transitively, all device ports/groups and hierarchy; never silently drops cross-rack/room cables. UUIDs and extensions are literal. A large component can span the whole customer. RackClickInventoryRack-v1/v2, closure connectedComponentV1, UTF8 without BOM, maximum4MiB/100000rows; source budget32MiB/100000rows; no truncation. Requires current inventory.read AND reports.export, actor/CSRF/revision/idempotency. Metadata-only audit; this is not the uploaded original or a full server backup.",
            "200", Ref("InventoryRackJsonExportResult"), "InventoryRackJsonExportRequest", mutation: true, revision: true, customer: true, etag: true);
        foreach (var parameter in ((List<object>)generate["parameters"]!).OfType<Dictionary<string, object?>>())
            if (parameter["name"] is "X-RackClick-Actor") parameter["required"] = true;
        ((List<object>)generate["parameters"]!).Add(Obj(("in", "path"), ("name", "rackId"), ("required", true), ("schema", uuid)));
        paths["/api/v1/customers/{id}/racks/{rackId}/exports/inventory-json"] = Obj(("post", generate));
        var status = (Dictionary<string, object?>)Operation("inventoryRackJsonExportStatus",
            "Read this actor/customer/rack historical immutable artifact after current inventory.read AND reports.export authorization. Rack may have been deleted after generation; identity and bytes remain bound to the receipt. notRecorded does not prove cancellation. No generic recovery-route bypass.",
            "200", Ref("InventoryRackJsonExportStatus"), customer: true);
        ((List<object>)status["parameters"]!).Add(Obj(("in", "path"), ("name", "rackId"), ("required", true), ("schema", uuid)));
        ((List<object>)status["parameters"]!).Add(Obj(("in", "path"), ("name", "requestId"), ("required", true), ("schema", uuid)));
        paths["/api/v1/customers/{id}/racks/{rackId}/exports/inventory-json/operations/{requestId}"] = Obj(("get", status));
    }
}
