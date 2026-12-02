namespace RackClick.Server;

public static partial class OpenApiDocument
{
    private static void AddInventory(Dictionary<string, object?> paths, Dictionary<string, object?> schemas)
    {
        AddInventoryReadViews(paths, schemas);
        AddInventoryTrace(paths, schemas);
        AddInventoryReports(paths, schemas);
        AddInventoryPrintableReports(paths, schemas);
        AddInventoryCatalog(paths, schemas);
        object uuid = Text("uuid"), text = Text(), properties = Obj(("type", "object"), ("additionalProperties", true));
        object integer = Obj(("type", "integer")), number = Obj(("type", "number"), ("nullable", true)), boolean = Obj(("type", "boolean"));
        object nullableId = Obj(("type", "string"), ("format", "uuid"), ("nullable", true));
        object nullableText = Obj(("type", "string"), ("nullable", true));
        object ids = ArrayOf(uuid);
        object props = properties;
        schemas["InventorySite"] = Shape(["id", "name", "properties"], ("id", uuid), ("name", text), ("properties", props));
        schemas["InventoryBuilding"] = Shape(["id", "siteId", "name", "properties"], ("id", uuid), ("siteId", uuid), ("name", text), ("properties", props));
        schemas["InventoryRoom"] = Shape(["id", "buildingId", "name", "properties"], ("id", uuid), ("buildingId", uuid), ("name", text), ("properties", props));
        schemas["InventoryRack"] = Shape(["id", "roomId", "name", "location", "sizeU", "properties"], ("id", uuid), ("roomId", nullableId), ("name", text), ("location", text), ("sizeU", integer), ("properties", props));
        schemas["InventoryDevice"] = Shape(["id", "kind", "rackId", "roomId", "name", "sizeU", "sortOrder", "poeBudget", "hardwareProfileKey", "mountParentId", "mountSlotKey", "properties"],
            ("id", uuid), ("kind", Obj(("type", "string"), ("enum", new[] { "rackEquipment", "dose", "endDevice" }))),
            ("rackId", nullableId), ("roomId", nullableId), ("name", text), ("sizeU", Obj(("type", "integer"), ("nullable", true), ("minimum", 0), ("description", "Additional rack units reserved. A mounted reference firewall has zero additional U; its physical dimensions remain nonzero and its parent reserves the clearance."))),
            ("sortOrder", integer), ("poeBudget", number), ("hardwareProfileKey", nullableText), ("mountParentId", nullableId), ("mountSlotKey", nullableText), ("properties", props));
        schemas["InventoryPortGroup"] = Shape(["id", "deviceId", "type", "name", "prefix", "sortOrder"],
            ("id", uuid), ("deviceId", uuid), ("type", text), ("name", text), ("prefix", text), ("sortOrder", integer));
        schemas["InventoryPort"] = Shape(["id", "deviceId", "groupId", "type", "gn", "sortOrder", "label", "status", "poe", "watts", "color", "face", "powerRole", "properties"],
            ("id", uuid), ("deviceId", uuid), ("groupId", uuid), ("type", text), ("gn", integer), ("sortOrder", integer), ("label", text), ("status", text),
            ("poe", boolean), ("watts", number), ("color", nullableText), ("face", text), ("powerRole", text), ("properties", props));
        schemas["InventoryConnection"] = Shape(["id", "fromPortId", "toPortId", "note", "color", "patch", "createdAt", "properties"],
            ("id", uuid), ("fromPortId", uuid), ("toPortId", uuid), ("note", text), ("color", nullableText),
            ("patch", Obj(("type", "string"), ("enum", new[] { "none", "planned", "progress", "done", "tested" }))), ("createdAt", Text("date-time")), ("properties", props));
        schemas["InventoryProject"] = Shape(["customerId", "revision", "sites", "buildings", "rooms", "racks", "devices", "portGroups", "ports", "connections"],
            ("customerId", uuid), ("revision", Obj(("type", "integer"), ("format", "int64"))),
            ("sites", ArrayOf(Ref("InventorySite"))), ("buildings", ArrayOf(Ref("InventoryBuilding"))), ("rooms", ArrayOf(Ref("InventoryRoom"))),
            ("racks", ArrayOf(Ref("InventoryRack"))), ("devices", ArrayOf(Ref("InventoryDevice"))), ("portGroups", ArrayOf(Ref("InventoryPortGroup"))),
            ("ports", ArrayOf(Ref("InventoryPort"))), ("connections", ArrayOf(Ref("InventoryConnection"))));
        schemas["InventoryImpact"] = Shape(["rackIds", "deviceIds", "groupIds", "portIds", "connectionIds"],
            ("rackIds", ids), ("deviceIds", ids), ("groupIds", ids), ("portIds", ids), ("connectionIds", ids));
        schemas["InventoryPreview"] = Shape(["customerId", "revision", "impact", "confirmationToken"],
            ("customerId", uuid), ("revision", integer), ("impact", Ref("InventoryImpact")), ("confirmationToken", text));
        schemas["InventoryCommandResult"] = Shape(["customerId", "revision", "requestId", "operationId", "result"],
            ("customerId", uuid), ("revision", integer), ("requestId", uuid), ("operationId", uuid),
            ("result", Obj(("oneOf",new[]{Shape(["resourceId"], ("resourceId", uuid), ("batchId", uuid), ("compensatedOperationId", uuid), ("createdIds", ids), ("changedIds", ids),
                ("removedIds", Obj(("oneOf", new[] { ids, Ref("InventoryImpact") })))),Ref("InventoryCompensationControlResult")}))));
        object Named(bool update, string? parent = null)
        {
            var fields = new List<(string, object?)> { ("id", uuid), ("name", text), ("properties", props) };
            if (parent is not null) fields.Add((parent, uuid));
            return Shape(update ? ["id"] : parent is null ? ["name"] : ["name", parent], fields.ToArray());
        }
        object IdOnly = Shape(["id"], ("id", uuid));
        object Delete = Shape(["id", "confirmationToken"], ("id", uuid), ("confirmationToken", text));
        object DeviceDeleteIds = Obj(("type", "array"), ("items", uuid), ("minItems", 1), ("maxItems", 64), ("uniqueItems", true));
        object DevicesDelete = Shape(["deviceIds", "confirmationToken"], ("deviceIds", DeviceDeleteIds), ("confirmationToken", text));
        object Rack(bool create) => Shape(create ? ["name", "sizeU"] : ["id"], ("id", uuid), ("name", text), ("roomId", nullableId), ("sizeU", integer), ("location", text), ("properties", props));
        object Group = Shape(["type", "count"], ("type", text), ("count", Obj(("type", "integer"), ("minimum", 1), ("maximum", 96))), ("name", text), ("prefix", text));
        object Pair = Shape(["fromPortId", "toPortId"], ("fromPortId", uuid), ("toPortId", uuid), ("note", text), ("color", nullableText), ("patch", text), ("properties", props), ("confirmedReservedPortIds", ids));
        var commands = new Dictionary<string, object?>
        {
            ["device.createHardware"] = Shape(["profileKey", "name"], ("profileKey", text), ("profileVersion", Obj(("type", "string"), ("default", InventoryHardwareProfiles.Version), ("description", "Exact immutable revision. rackId/roomId/parent depend on its mounting contract; unknown dimensions never enable shelf fit."))), ("rackId", nullableId), ("roomId", nullableId), ("name", text), ("mountParentId", nullableId), ("mountSlotKey", nullableText)),
            ["rack.createHardware"] = Shape(["profileKey", "profileVersion", "roomId", "name"], ("profileKey", text), ("profileVersion", text), ("roomId", uuid), ("name", text), ("location", text)),
            ["site.create"] = Named(false), ["site.update"] = Named(true), ["site.delete"] = IdOnly,
            ["building.create"] = Named(false, "siteId"), ["building.update"] = Named(true, "siteId"), ["building.delete"] = IdOnly,
            ["room.create"] = Named(false, "buildingId"), ["room.update"] = Named(true, "buildingId"), ["room.delete"] = IdOnly,
            ["rack.create"] = Rack(true), ["rack.update"] = Rack(false), ["rack.assignRoom"] = Shape(["id", "roomId"], ("id", uuid), ("roomId", nullableId)),
            ["rack.delete"] = Delete, ["rack.duplicate"] = Shape(["id", "includeConnections"], ("id", uuid), ("includeConnections", boolean), ("name", text), ("confirmedReservedPortIds", ids)),
            ["device.create"] = Shape(["kind", "name"], ("kind", text), ("name", text), ("rackId", nullableId), ("roomId", nullableId), ("sizeU", integer), ("poeBudget", number), ("properties", props), ("portGroups", ArrayOf(Group))),
            ["device.createFromCatalog"] = Ref("CreateDeviceFromCatalog"),
            ["device.createFromPrivateTemplate"] = Ref("CreateDeviceFromPrivateTemplate"),
            ["device.createFromSharedTemplate"] = Ref("CreateDeviceFromSharedTemplate"),
            ["device.update"] = Shape(["id"], ("id", uuid), ("name", text), ("sizeU", integer), ("poeBudget", number), ("properties", props), ("internalTopology", Ref("InventoryInternalTopologyInput"))),
            ["device.move"] = Shape(["id"], ("id", uuid), ("rackId", uuid), ("roomId", uuid)),
            ["devices.delete"] = DevicesDelete,
            ["device.reorder"] = Shape(["rackId", "deviceIds"], ("rackId", uuid), ("deviceIds", ids)), ["device.delete"] = Delete,
            ["device.editPortGroups"] = Shape(["deviceId", "groups", "removedPortIds"], ("deviceId", uuid), ("confirmationToken", text), ("removedPortIds", ids),
                ("groups", ArrayOf(Shape(["type", "retainedPortIds", "addCount"], ("id", uuid), ("type", text), ("name", text), ("prefix", text), ("retainedPortIds", ids), ("addCount", integer))))),
            ["ports.update"] = Shape(["deviceId", "groupId", "groupType", "portIds", "changes"], ("deviceId", uuid), ("groupId", uuid), ("groupType", text), ("portIds", ids),
                ("changes", Shape([], ("status", text), ("poe", boolean), ("watts", number), ("color", nullableText), ("label", text), ("face", text), ("powerRole", text), ("properties", props)))),
            ["operations.compensate"] = Obj(("type", "object"), ("required", new[] { "operationId" }), ("additionalProperties", false), ("properties", Obj(("operationId", uuid)))),
            ["operations.redo"] = Obj(("type", "object"), ("required", new[] { "operationId" }), ("additionalProperties", false), ("properties", Obj(("operationId", uuid)))),
            ["connections.create"] = Pair,
            ["connections.createBatch"] = Shape(["pairs"], ("pairs", ArrayOf(Pair)), ("confirmedReservedPortIds", ids)),
            ["connections.update"] = Shape(["connectionId"], ("connectionId", uuid), ("note", text), ("color", nullableText), ("patch", text), ("properties", props)),
            ["connections.disconnect"] = Shape(["connectionId"], ("connectionId", uuid)),
            ["connections.reconnect"] = Shape(["connectionId", "keepPortId", "newPortId"], ("connectionId", uuid), ("keepPortId", uuid), ("newPortId", uuid), ("confirmedReservedPortIds", ids))
        };
        schemas["InventoryCommandRequest"] = Obj(("oneOf", commands.Select(c => Shape(["type", "payload"],
            ("type", Obj(("type", "string"), ("enum", new[] { c.Key }))), ("payload", c.Value))).ToArray()));
        schemas["InventoryPreviewRequest"] = Shape(["type", "payload"],
            ("type", Obj(("type", "string"), ("enum", new[] { "rack.delete", "device.delete", "devices.delete", "device.editPortGroups", "operations.compensate", "operations.redo" }))), ("payload", properties));
        schemas["InventoryOperationState"] = Shape(["state", "customerId", "requestId"],
            ("state", Obj(("type", "string"), ("enum", new[] { "committed", "notRecorded", "cancelled" }))), ("customerId", uuid), ("requestId", uuid),
            ("revision", integer), ("operation", Obj(("allOf", new[] { Ref("InventoryCommandResult") }), ("nullable", true))));
        object direction=Obj(("type","string"),("enum",new[]{"undoV2","redoV2"}));
        object sha=Obj(("type","string"),("pattern","^[0-9a-f]{64}$"));
        object longCount=Obj(("type","integer"),("format","int64"),("minimum",0));
        object exactReserved=Obj(("type","array"),("items",uuid),("uniqueItems",true),
            ("description","Exact server-issued reserved UUID set. Group profile maximum9216; native profile has no global group cap and streams a quota derived from trusted N."));
        schemas["InventoryCompensationControlResult"]=Shape(["resourceId","formatVersion","direction","originalOperationId","causalOperationId","evidenceId","evidenceRootSha256","consentId"],
            ("resourceId",uuid),("formatVersion",Obj(("type","integer"),("enum",new[]{2}))),("direction",direction),
            ("originalOperationId",uuid),("causalOperationId",uuid),("evidenceId",uuid),("evidenceRootSha256",sha),("consentId",uuid));
        schemas["InventoryCompensationPreview"]=Shape(["formatVersion","customerId","revision","previewId","expiresAtUtc","direction","originalOperationId","causalOperationId",
            "evidenceKind","evidenceOrigin","evidenceRootSha256","reservedCount","reservedProfile","impactCount"],
            ("formatVersion",Obj(("type","integer"),("enum",new[]{2}))),("customerId",uuid),("revision",integer),("previewId",uuid),("expiresAtUtc",Text("date-time")),
            ("direction",direction),("originalOperationId",uuid),("causalOperationId",uuid),("evidenceKind",Obj(("type","string"),("enum",new[]{"group","journal"}))),
            ("evidenceOrigin",Obj(("type","string"),("enum",new[]{"original","legacy_supplement","legacy_audit_supplement"}))),
            ("evidenceRootSha256",sha),("reservedCount",longCount),("reservedProfile",Obj(("type","string"),("enum",new[]{"group-array-v2","native-uuid-stream-v1"}))),("impactCount",longCount));
        object impactRow=Obj(("type","object"),("nullable",true),("additionalProperties",true),
            ("description","Bounded descriptor of known native columns. Small properties are preserved; an enormous field is represented by its descriptor/hash/size, not an unlimited raw blob. Null means the directional row is absent."));
        schemas["InventoryCompensationImpactChange"]=Shape(["table","id","ordinal","effect","before","after"],
            ("table",Obj(("type","string"),("enum",new[]{"inventory_site","inventory_building","inventory_room","inventory_rack","inventory_device","inventory_port_group","inventory_port","inventory_connection","inventory_connection_endpoint"}))),
            ("id",uuid),("ordinal",Obj(("type","integer"),("minimum",-1),("maximum",1))),
            ("effect",Obj(("type","string"),("enum",new[]{"delete","restore","update"}))),("before",impactRow),("after",impactRow));
        schemas["InventoryCompensationImpact"]=Shape(["formatVersion","direction","changes"],
            ("formatVersion",Obj(("type","integer"),("enum",new[]{2}))),("direction",direction),("changes",ArrayOf(Ref("InventoryCompensationImpactChange"))),
            ("originalOperationId",uuid),("causalOperationId",uuid),("evidenceId",uuid),("evidenceRootSha256",sha));
        schemas["InventoryPreviewResponse"]=Obj(("oneOf",new[]{Ref("InventoryPreview"),Ref("InventoryCompensationPreview")}));
        schemas["InventoryCompensationEligibility"]=Shape(["formatVersion","customerId","revision","causalOperationId","originalOperationId","sourceCommand",
            "canUndo","canRedo","requiresLegacyPreview","unavailableCode"],
            ("formatVersion",Obj(("type","integer"),("enum",new[]{2}))),("customerId",uuid),("revision",Obj(("type","integer"),("format","int64"),("minimum",1))),
            ("causalOperationId",nullableId),("originalOperationId",nullableId),("sourceCommand",nullableText),
            ("canUndo",boolean),("canRedo",boolean),("requiresLegacyPreview",boolean),("unavailableCode",nullableText));
        schemas["InventoryCompensationAcknowledgement"]=Shape(["previewId","expectedRevision","acknowledgedImpact","reservedPortIds","acknowledgedReserved"],
            ("previewId",uuid),("expectedRevision",integer),("acknowledgedImpact",Obj(("type","boolean"),("enum",new[]{true}))),
            ("reservedPortIds",exactReserved),("acknowledgedReserved",boolean));
        schemas["InventoryCompensationConsent"]=Shape(["consentId","previewId","expiresAtUtc"],("consentId",uuid),("previewId",uuid),("expiresAtUtc",Text("date-time")));
        Dictionary<string, object?> Endpoint(string name, string description, string schema, string? request = null, bool command = false, bool preview = false, bool operationId = false)
        {
            var op = (Dictionary<string, object?>)Operation(name, description, "200", Ref(schema), request,
                mutation: request is not null, revision: command || preview, customer: true, etag: name == "readCustomerProject");
            var parameters = (List<object>)op["parameters"]!;
            foreach (var parameter in parameters.Cast<Dictionary<string, object?>>())
            {
                if (Equals(parameter["name"], "If-Match")) parameter["description"] = "Quoted customer revision; commands mutate one customer atomically.";
                if (Equals(parameter["name"], "X-RackClick-Actor")) parameter["required"] = true;
            }
            if (preview && name != "cancelInventoryOperation") parameters.RemoveAll(p => Equals(((Dictionary<string, object?>)p)["name"], "Idempotency-Key"));
            if (operationId) parameters.Add(Obj(("in", "path"), ("name", "requestId"), ("required", true), ("schema", uuid)));
            return op;
        }
        paths["/api/v1/customers/{id}/project"] = Obj(("get", Endpoint("readCustomerProject", "One authorized RepeatableRead snapshot and customer ETag. Every identity is a UUID; local/cross-rack is derived.", "InventoryProject")));
        paths["/api/v1/customers/{id}/commands"] = Obj(("post", Endpoint("executeInventoryCommand", "Requires inventory.read plus inventory.edit or inventory.delete for .delete commands. Server validates every object and both endpoints. Replays remain bound to actor/customer/key/digest; reply follows commit. devices.delete accepts 1..64 distinct nonempty UUID deviceIds of any device kind in this customer; one atomic revision/audit, resourceId and batchId equal the server-generated operationId/audit.id (batch operation identity, not requestId), removedIds exact union including incident connections. No internal Dose passage is inferred.", "InventoryCommandResult", "InventoryCommandRequest", command: true)));
        paths["/api/v1/customers/{id}/commands/preview"] = Obj(("post", Endpoint("previewInventoryImpact", "Authorized coherent impact. Token binds actor/customer/revision/payload and impact; commit revalidates. devices.delete takes deviceIds without confirmationToken, holds customer SHARE lock, revalidates current session/read/delete after waits and before return; other legacy preview types keep existing behavior. operations.compensate/operations.redo issue a v2 preview bound to the own original, immediate causal operation, current effect capability, root, session, host epoch and revision; TTL300s measured by PostgreSQL after waits. Preview changes no revision or inventory.", "InventoryPreviewResponse", "InventoryPreviewRequest", preview: true)));
        paths["/api/v1/customers/{id}/operations/{requestId}"] = Obj(("get", Endpoint("readInventoryOperation", "Current actor only. notRecorded does not prove a delayed request cannot arrive; keep an uncertain operation until replay or confirmed cancellation.", "InventoryOperationState", operationId: true)));
        paths["/api/v1/customers/{id}/operations/{requestId}/cancel"] = Obj(("post", Endpoint("cancelInventoryOperation", "Body and If-Match must be the original command and original revision (not the current revision). Idempotency-Key must equal requestId in the route; mismatch returns 422 request_id_mismatch. Serializes against commit; returns committed result or durable cancelled tombstone. Does not modify inventory revision. Retain the journal until either result is confirmed.", "InventoryOperationState", "InventoryCommandRequest", preview: true, operationId: true)));
        var execute=(Dictionary<string,object?>)((Dictionary<string,object?>)paths["/api/v1/customers/{id}/commands"]!)["post"]!;
        ((List<object>)execute["parameters"]!).Add(Obj(("in","header"),("name",InventoryCompensationEndpoints.ConsentHeader),("required",false),("schema",uuid),
            ("description","Explicit v2 selector for operations.compensate/operations.redo. Exactly one nonempty D-format UUID; any present invalid/duplicate value rejects, never falls back to v1. Redo and new v2 evidence require consent. Retain the same header/body/original revision for replay; current effect authority is checked before returning its stored receipt.")));
        var executeResponses=(Dictionary<string,object?>)execute["responses"]!;
        executeResponses["413"]=Response("Ordinary commands16384bytes; only device.editPortGroups may use262144bytes. The command type is checked after bounded envelope parsing, including unknown-length bodies.",Ref("Error"));
        var cancellation=(Dictionary<string,object?>)((Dictionary<string,object?>)paths["/api/v1/customers/{id}/operations/{requestId}/cancel"]!)["post"]!;
        ((List<object>)cancellation["parameters"]!).Add(Obj(("in","header"),("name",InventoryCompensationEndpoints.ConsentHeader),("required",false),("schema",uuid),
            ("description","The original v2 consent reference is part of its immutable request digest. Present invalid/duplicate values reject; absent header retains the legacy digest path. Cancellation fences an uncertain intent or returns its committed receipt; it never undoes an existing commit.")));
        ((Dictionary<string,object?>)cancellation["responses"]!)["413"]=Response("Ordinary cancellation16384bytes; only an original device.editPortGroups command may use262144bytes. Both route/request UUIDs must match the original idempotency key.",Ref("Error"));
        var previewOperation=(Dictionary<string,object?>)((Dictionary<string,object?>)paths["/api/v1/customers/{id}/commands/preview"]!)["post"]!;
        ((Dictionary<string,object?>)previewOperation["responses"]!)["413"]=Response("Ordinary/inverse previews16384bytes; device.editPortGroups forward preview may use262144bytes.",Ref("Error"));
        Dictionary<string,object?> ConsentAction(string name,string description,string response,string? body,bool mutation)
        {
            var op=(Dictionary<string,object?>)Operation(name,description,"200",response=="ids"?exactReserved:Ref(response),body,mutation:mutation,customer:true);
            var parameters=(List<object>)op["parameters"]!;
            parameters.Add(Obj(("in","path"),("name","previewId"),("required",true),("schema",uuid)));
            if(mutation)parameters.Add(Header("X-RackClick-Actor","Must equal the current authenticated actor UUID.",uuid));
            var responses=(Dictionary<string,object?>)op["responses"]!;
            responses["404"]=Response("Preview absent, foreign customer/actor/session or invalidated host epoch.",Ref("Error"));
            responses["409"]=Response("Stale revision, changed impact/reservations, expired preview, invalid evidence or incompatible current state. No inventory write.",Ref("Error"));
            responses["412"]=Response("Current customer revision no longer matches the preview.",Ref("Error"));
            responses["422"]=Response("Invalid acknowledgement or actor identity; exact reserved set and impact acknowledgement are mandatory.",Ref("Error"));
            if(mutation)responses["413"]=Response("Group acknowledgement524288bytes. Native acknowledgement quota4096+256*N with N calculated by server SQL; parsed incrementally and never trusts a browser count/Content-Length.",Ref("Error"));
            return op;
        }
        paths["/api/v1/customers/{id}/compensation/previews/{previewId}/ack"]=Obj(("post",ConsentAction("acknowledgeInventoryCompensation",
            "Acknowledge the exact impact and exact reserved UUID set of the own current preview. Same-origin cookie/CSRF and current directional capability/source checks precede body parsing. Consents keep the preview expiry; ACK never renews TTL or mutates inventory. Native UUIDs are parsed in bounded batches and compared as SQL sets.",
            "InventoryCompensationConsent","InventoryCompensationAcknowledgement",true)));
        paths["/api/v1/customers/{id}/compensation/previews/{previewId}/reserved-port-ids"]=Obj(("get",ConsentAction("readInventoryCompensationReservedPorts",
            "Stream the exact ordered reserved UUID array of the current own preview after authority/evidence/state revalidation. No full native set is materialized in the host. A late validation/transport failure aborts the incomplete response instead of manufacturing a completed array or success receipt.","ids",null,false)));
        paths["/api/v1/customers/{id}/compensation/previews/{previewId}/impact"]=Obj(("get",ConsentAction("readInventoryCompensationImpact",
            "Stream the exact directional changed-row list of the own current preview. Before is the current state and after is the target; null is absence. UUIDs and endpoint ordinals remain exact. Large fields use bounded descriptors instead of whole unbounded blobs; this is not a source of authority or a snapshot to submit back. Current source/effect/session, evidence, causal fence and preview TTL are revalidated without inventory writes.","InventoryCompensationImpact",null,false)));
        var eligibility=(Dictionary<string,object?>)Operation("readInventoryCompensationEligibility",
            "Read the current own causal candidate reconstructed by the server after reload/login, never from a browser stack. Session and inventory.read remain required; this GET requires no actor, If-Match, Origin or CSRF header. ETag is the observed customer revision. The nullable original/causal/source and directional flags describe only current availability, not an authorization grant. A visible own candidate without current effect capability returns200 with both flagsfalse and unavailableCode forbidden. Legacy evidence can require a separate explicit preview. This read neither creates preview/consent nor changes inventory; later preview/ACK/commit revalidate every condition.",
            "200",Ref("InventoryCompensationEligibility"),customer:true,etag:true);
        ((Dictionary<string,object?>)eligibility["responses"]!)["404"]=Response("Customer absent or outside current readable scope.",Ref("Error"));
        paths["/api/v1/customers/{id}/compensation/eligibility"]=Obj(("get",eligibility));
    }
}
