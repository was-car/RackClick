namespace RackClick.Server;

public static partial class OpenApiDocument
{
    private static void AddInventoryRc9CsvExports(Dictionary<string, object?> paths, Dictionary<string, object?> schemas)
    {
        object Closed(string[] required, params (string Key, object? Value)[] fields)
        { var value = (Dictionary<string, object?>)Shape(required, fields); value["additionalProperties"] = false; return value; }
        object uuid = Text("uuid"), sha = Obj(("type", "string"), ("pattern", "^[a-f0-9]{64}$")), scope = Obj(("type", "string"), ("enum", new[] { "customer", "customers" })), language = Obj(("type", "string"), ("enum", new[] { "en", "de", "es" }));
        schemas["InventoryRc9CsvTarget"] = Closed(["customerId", "revision"], ("customerId", uuid), ("revision", Obj(("type", "integer"), ("format", "int64"), ("minimum", 1), ("maximum", 9007199254740991L))));
        object targets = Obj(("type", "array"), ("items", Ref("InventoryRc9CsvTarget")), ("minItems", 1), ("maxItems", 500));
        schemas["InventoryRc9CsvIntent"] = Closed(["formatVersion", "scope", "language", "customers"], ("formatVersion", Obj(("type", "integer"), ("enum", new[] { 1 }))), ("scope", scope), ("language", language), ("customers", targets));
        schemas["InventoryRc9CsvReport"] = Closed(["format", "filename", "contentType", "encoding", "csvValueEncoding", "rowCount", "byteLength", "sha256", "contentBase64"],
            ("format", Obj(("type", "string"), ("enum", new[] { "rc9-integrated-connections-v1" }))), ("filename", Text()), ("contentType", Obj(("type", "string"), ("enum", new[] { "text/csv; charset=utf-8" }))),
            ("encoding", Obj(("type", "string"), ("enum", new[] { "utf-8-bom" }))), ("csvValueEncoding", Obj(("type", "string"), ("enum", new[] { "spreadsheet-safe-apostrophe-v1" }))),
            ("rowCount", Obj(("type", "integer"), ("minimum", 0), ("maximum", 10000))), ("byteLength", Obj(("type", "integer"), ("minimum", 3), ("maximum", 4194304))), ("sha256", sha), ("contentBase64", Text("byte")));
        schemas["InventoryRc9CsvReceipt"] = Closed(["kind", "requestId", "operationId", "intentSha256", "scope", "language", "customers", "report"], ("kind", Text()), ("requestId", uuid), ("operationId", uuid), ("intentSha256", sha), ("scope", scope), ("language", language), ("customers", targets), ("report", Ref("InventoryRc9CsvReport")));
        schemas["InventoryRc9CsvState"] = Closed(["state", "requestId", "intentSha256", "operation"], ("state", Obj(("type", "string"), ("enum", new[] { "committed", "notRecorded", "cancelled" }))), ("requestId", uuid), ("intentSha256", sha), ("operation", Obj(("allOf", new[] { Ref("InventoryRc9CsvReceipt") }), ("nullable", true))));
        const string authority = "Current inventory.read AND reports.export in EVERY explicitly selected customer; no global administrator/import capability. Up to500 distinct UUIDs and safe source revisions, customer scope exactly1. ReadCommitted shared maintenance/House/customer locks; no partial report/audit/receipt if any scope fails. Historical receipt recovery reauthorizes its entire immutable manifest without stale-revision rejection. ";
        const string profile = "UTF8 BOM, comma, all fields quoted/double escaped, CRLF including final record; spreadsheet-safe-apostrophe-v1. Integrated11columns plus localized Client/Kunde/Cliente for union; adopted PT labels/raw new types, localized patch, literal names/notes, legacy Created or actual SQL timestamp; real room context for non-rack devices, no invented circuit. At most10000rows/4MiB, no truncation. Report is not backup or general import input: cross/multiple racks/>128pairs/protected cells have separate import limits. ";
        Dictionary<string, object?> Post(string id, string schema)
        {
            var operation = (Dictionary<string, object?>)Operation(id, authority + profile + "Original actor/House/canonical complete intent digest, durable own receipt and cancellation fence; never automatic POST replay after lost response.", "200", Ref(schema), "InventoryRc9CsvIntent", mutation: true);
            var parameters = operation.GetValueOrDefault("parameters") as List<object> ?? [];
            parameters.Add(Header("X-RackClick-Actor", "Original session actor UUID.", uuid)); parameters.Add(Header("Idempotency-Key", "Original nonempty request UUID; same key and complete intent for cancellation.", uuid)); operation["parameters"] = parameters;
            ((Dictionary<string, object?>)operation["requestBody"]!)["description"] = "Closed intent, maximum65536bytes for up to500 UUID/revision references. Each customer revision is an explicit precondition; no invented global If-Match.";
            ((Dictionary<string, object?>)operation["responses"]!)["413"] = Response("Request body exceeds 65536 bytes (64 KiB).", Ref("Error"));
            return operation;
        }
        void RecoveryParameters(Dictionary<string, object?> operation)
        {
            var parameters = operation.GetValueOrDefault("parameters") as List<object> ?? [];
            parameters.Add(Obj(("in", "path"), ("name", "requestId"), ("required", true), ("schema", uuid)));
            parameters.Add(Obj(("in", "query"), ("name", "intentSha256"), ("required", true), ("schema", sha), ("description", "Exact canonical intent binding; never a bearer grant."))); operation["parameters"] = parameters;
        }
        const string route = "/api/v1/exports/rc9-connections-csv";
        var generate = Post("generateInventoryRc9CsvExport", "InventoryRc9CsvReceipt");
        var get = (Dictionary<string, object?>)Operation("readInventoryRc9CsvExport", authority + "Only the original actor/House. GET never generates or repeats a report. notRecorded does not fence a later POST.", "200", Ref("InventoryRc9CsvState")); RecoveryParameters(get);
        var cancel = Post("cancelInventoryRc9CsvExport", "InventoryRc9CsvState"); RecoveryParameters(cancel);
        foreach (var operation in new[] { generate, get, cancel })
        {
            var responses = (Dictionary<string, object?>)operation["responses"]!;
            responses["404"] = Response("Unknown/unreadable scope, wrong actor/kind/hash or absent authorized receipt.", Ref("Error"));
            responses["409"] = Response("Request key reused for another intent, generation fenced or report conflict.", Ref("Error"));
            responses["412"] = Response("Any selected source revision changed for a new generation.", Ref("Error"));
            responses["422"] = Response("Closed intent/hash/query invalid, duplicate/empty/>500 targets, source invalid, >10000rows or >4MiB.", Ref("Error"));
        }
        paths[route] = Obj(("post", generate)); paths[route + "/operations/{requestId}"] = Obj(("get", get)); paths[route + "/operations/{requestId}/cancel"] = Obj(("post", cancel));
    }
}
