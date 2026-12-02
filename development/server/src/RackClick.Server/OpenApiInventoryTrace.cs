namespace RackClick.Server;

public static partial class OpenApiDocument
{
    private static void AddInventoryTrace(Dictionary<string, object?> paths, Dictionary<string, object?> schemas)
    {
        object uuid = Text("uuid"), text = Text(), path = ArrayOf(Ref("InventoryViewPath"));
        object Closed(string[] required, params (string, object?)[] fields)
        {
            var schema = (Dictionary<string, object?>)Shape(required, fields);
            schema["additionalProperties"] = false;
            return schema;
        }
        object PortIds(int minimum, int maximum) => Obj(("type", "array"), ("items", uuid), ("minItems", minimum), ("maxItems", maximum), ("uniqueItems", true));
        object Choice(params string[] values) => Obj(("type", "string"), ("enum", values));
        object name = Obj(("type", "string"), ("minLength", 1), ("maxLength", 120));
        schemas["InventoryDataStep"] = Closed(["id", "kind", "name", "source", "ports"],
            ("id", uuid), ("kind", Choice("data")), ("name", name), ("source", Choice("manual", "catalog")), ("ports", PortIds(2, 2)));
        schemas["InventoryAcDependency"] = Closed(["id", "kind", "name", "source", "inputs", "outputs", "selection"],
            ("id", uuid), ("kind", Choice("ac")), ("name", name), ("source", Choice("manual")),
            ("inputs", PortIds(1, 8)), ("outputs", PortIds(1, 256)), ("selection", Choice("unknown")));
        schemas["InventoryInternalTopology"] = Closed(["version", "nodes"],
            ("version", Obj(("type", "integer"), ("enum", new[] { 1 }))),
            ("nodes", Obj(("type", "array"), ("maxItems", 256), ("items", Obj(("oneOf", new[] { Ref("InventoryDataStep"), Ref("InventoryAcDependency") }))))));
        schemas["InventoryInternalTopologyInput"] = Obj(("oneOf", new[] {
            Ref("InventoryInternalTopology"), Closed(["fromCatalog"], ("fromCatalog", Obj(("type", "boolean"), ("enum", new[] { true })))) }),
            ("description", "Typed device.update intent only. Exact sealed catalog mapping or explicit manual generic passive data/AC dependency. Empty nodes removes the map; properties patches cannot set rackclickInternalTopologyV1. Internal membership and external cable occupancy are independent; AC selection and live service remain unknown."));
        schemas["InventoryTraceHop"] = Closed(["kind", "id", "fromPortId", "toPortId", "deviceId", "fromRoute", "toRoute"],
            ("kind", Choice("cable", "data-step", "ac-dependency")), ("id", uuid), ("fromPortId", uuid), ("toPortId", uuid),
            ("deviceId", Obj(("type", "string"), ("format", "uuid"), ("nullable", true))), ("fromRoute", path), ("toRoute", path));
        object status = Choice("documented_path", "open_end", "continuity_not_documented", "cycle_detected", "ambiguous_topology", "limit_reached");
        schemas["InventoryTracePath"] = Closed(["status", "portIds", "hops"], ("status", status), ("portIds", ArrayOf(uuid)), ("hops", ArrayOf(Ref("InventoryTraceHop"))));
        schemas["InventoryTrace"] = Closed(["customerId", "revision", "originPortId", "mode", "status", "paths", "warnings", "serviceVerification"],
            ("customerId", uuid), ("revision", Obj(("type", "integer"), ("format", "int64"))), ("originPortId", uuid),
            ("mode", Choice("data", "ac-upstream", "ac-downstream")), ("status", status),
            ("paths", Obj(("type", "array"), ("maxItems", 64), ("items", Ref("InventoryTracePath")))),
            ("warnings", ArrayOf(text)), ("serviceVerification", Choice("not_verified")),
            ("energization", Choice("not_verified")), ("activeFeed", Choice("not_determined")));
        var operation = (Dictionary<string, object?>)Operation("traceInventory", "Authorized revision-bound documentary trace. GET is read only; shares customer lock, checks current session/scopes before and after projection. Stops at unknown continuity or active interfaces; never bridges active equipment. Bounded to 256 hops/path,64 paths,4096 expansions, with explicit limit status. AC inputs are alternatives, never selected or electrically joined. No energization, PoE supply, battery, voltage, circuit or live-service assertion.",
            "200", Ref("InventoryTrace"), revision: true, customer: true, etag: true);
        var parameters = (List<object>)operation["parameters"]!;
        parameters.RemoveAll(p => p is Dictionary<string, object?> d && d.TryGetValue("name", out var n) && n is "Idempotency-Key" or "X-RackClick-Actor");
        parameters.Add(Obj(("name", "portId"), ("in", "query"), ("required", true), ("schema", uuid)));
        parameters.Add(Obj(("name", "mode"), ("in", "query"), ("required", true), ("schema", Choice("data", "ac-upstream", "ac-downstream"))));
        ((Dictionary<string, object?>)operation["responses"]!)["422"] = Response("Unknown/repeated query, invalid UUID/mode or incompatible power/data mode.", Ref("Error"));
        paths["/api/v1/customers/{id}/inventory/trace"] = Obj(("get", operation));
    }
}
