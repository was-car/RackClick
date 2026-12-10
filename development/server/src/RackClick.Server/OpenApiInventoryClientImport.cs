namespace RackClick.Server;

public static partial class OpenApiDocument
{
    private static void AddInventoryClientImports(Dictionary<string,object?> paths,Dictionary<string,object?> schemas)
    {
        object Closed(string[] required,params(string Key,object? Value)[] fields)
        {var result=(Dictionary<string,object?>)Shape(required,fields);result["additionalProperties"]=false;return result;}
        object uuid=Text("uuid"),hash=Obj(("type","string"),("pattern","^[a-f0-9]{64}$")),revision=Obj(("type","integer"),("format","int64"),("minimum",1),("maximum",9007199254740991L));
        object mode=Obj(("type","string"),("enum",new[]{"append","replace"}));
        object integer=Obj(("type","integer"),("minimum",0));
        schemas["ClientInventoryImportSourceInput"]=Closed(["stageId","originalSha256","mapping"],("stageId",uuid),("originalSha256",hash),("mapping",Ref("InventoryImportMapping")));
        schemas["ClientInventoryImportPreviewInput"]=Closed(["mode","customerRevision","sources"],("mode",mode),("customerRevision",revision),("sources",Obj(("type","array"),("minItems",1),("maxItems",32),("items",Ref("ClientInventoryImportSourceInput")))));
        schemas["ClientInventoryImportCommitInput"]=Closed(["planSha256","sourcesSha256","customerRevision","confirmation"],("planSha256",hash),("sourcesSha256",hash),("customerRevision",revision),("confirmation",Obj(("type","string"),("enum",new[]{"APPEND CUSTOMER INVENTORY","REPLACE CUSTOMER INVENTORY"}))));
        schemas["ClientInventoryImportCancelInput"]=Obj(("oneOf",new[]{
            Closed(["step","mode","customerRevision","sourcesSha256"],("step",Obj(("type","string"),("enum",new[]{"preview"}))),("mode",mode),("customerRevision",revision),("sourcesSha256",hash)),
            Closed(["step","planId","planSha256","sourcesSha256","customerRevision","mode"],("step",Obj(("type","string"),("enum",new[]{"commit"}))),("planId",uuid),("planSha256",hash),("sourcesSha256",hash),("customerRevision",revision),("mode",mode))}));
        schemas["ClientInventoryImportSource"]=Closed(["stageId","originalSha256","mappingSha256","format","byteLength"],("stageId",uuid),("originalSha256",hash),("mappingSha256",hash),("format",Text()),("byteLength",integer),("writesDocumentProfile",Obj(("type","boolean"))));
        schemas["ClientInventoryImportIdentity"]=Closed(["stageId","kind","sourceKey","sourceId","targetId"],("stageId",uuid),("kind",Text()),("sourceKey",Text()),("sourceId",Text()),("targetId",uuid));
        schemas["ClientInventoryImportRescue"]=Closed(["available","sha256","byteLength"],("available",Obj(("type","boolean"))),("sha256",Obj(("anyOf",new[]{hash,Obj(("type","null"))}))),("byteLength",integer));
        schemas["ClientInventoryImportReceipt"]=Closed(["kind","requestId","planId","operationId","customerId","mode","systemhausRevision","customerRevision","sourcesSha256","planSha256","counts","impact","identityPolicy","sources","identityMap","rescue"],
            ("kind",Obj(("type","string"),("enum",new[]{"inventoryClientImportPlan","inventoryClientImport"}))),("requestId",uuid),("planId",uuid),("operationId",uuid),("customerId",uuid),("mode",mode),("systemhausRevision",revision),("customerRevision",revision),("sourcesSha256",hash),("planSha256",hash),("counts",Ref("InventoryImportCounts")),("impact",Ref("InventoryImportCounts")),("identityPolicy",Obj(("type","string"),("enum",new[]{"fresh","preserveNativeTarget"}))),("sources",ArrayOf(Ref("ClientInventoryImportSource"))),("identityMap",ArrayOf(Ref("ClientInventoryImportIdentity"))),("rescue",Ref("ClientInventoryImportRescue")));
        schemas["ClientInventoryImportStatus"]=Closed(["state","customerId","requestId","operation"],("state",Obj(("type","string"),("enum",new[]{"committed","cancelled","notRecorded"}))),("customerId",uuid),("requestId",uuid),("operation",Obj(("anyOf",new[]{Ref("ClientInventoryImportReceipt"),Obj(("type","null"))}))));
        schemas["InventorySnapshotInput"]=Closed(["label"],("label",Obj(("type","string"),("minLength",1),("maxLength",200))));
        schemas["InventorySnapshotRetireInput"]=Closed(["confirmation"],("confirmation",Obj(("type","string"),("enum",new[]{"RETIRE SNAPSHOT"}))));
        schemas["InventorySnapshotReceipt"]=Closed(["kind","customerId","revision","requestId","operationId","label","createdAt","archive","retired"],
            ("kind",Obj(("type","string"),("enum",new[]{"inventorySnapshot"}))),("customerId",uuid),("revision",revision),("requestId",uuid),("operationId",uuid),("label",Text()),("createdAt",Text("date-time")),("archive",Ref("InventoryJsonArchive")),("retired",Obj(("type","boolean"))));
        schemas["InventorySnapshotRetirementReceipt"]=Closed(["kind","customerId","requestId","snapshotRequestId","operationId","retired"],("kind",Obj(("type","string"),("enum",new[]{"inventorySnapshotRetirement"}))),("customerId",uuid),("requestId",uuid),("snapshotRequestId",uuid),("operationId",uuid),("retired",Obj(("type","boolean"),("enum",new[]{true}))));
        schemas["InventorySnapshotStatus"]=Closed(["state","customerId","requestId","operation"],("state",Obj(("type","string"),("enum",new[]{"committed","notRecorded"}))),("customerId",uuid),("requestId",uuid),("operation",Obj(("anyOf",new[]{Ref("InventorySnapshotReceipt"),Ref("InventorySnapshotRetirementReceipt"),Obj(("type","null"))}))));
        schemas["InventorySnapshotListItem"]=Closed(["requestId","operationId","label","createdAt","revision","sha256","byteLength","retired"],("requestId",uuid),("operationId",uuid),("label",Text()),("createdAt",Text("date-time")),("revision",revision),("sha256",hash),("byteLength",integer),("retired",Obj(("type","boolean"))));
        schemas["InventorySnapshotList"]=Closed(["customerId","offset","limit","total","nextOffset","items"],("customerId",uuid),("offset",integer),("limit",Obj(("type","integer"),("minimum",1),("maximum",20))),("total",integer),("nextOffset",Obj(("anyOf",new[]{integer,Obj(("type","null"))}))),("items",ArrayOf(Ref("InventorySnapshotListItem"))));
        void Path(Dictionary<string,object?> operation,string name)
        {
            var parameters=(List<object>)operation["parameters"]!;parameters.Add(Obj(("in","path"),("name",name),("required",true),("schema",uuid)));
        }
        Dictionary<string,object?> Post(string name,string input,string output,string text,bool etag=false)
        {
            var operation=(Dictionary<string,object?>)Operation(name,text,"200",Ref(output),input,mutation:true,revision:true,customer:true,etag:etag);
            foreach(var p in ((List<object>)operation["parameters"]!).OfType<Dictionary<string,object?>>())if((string?)p.GetValueOrDefault("name")=="X-RackClick-Actor")p["required"]=true;
            return operation;
        }
        const string authority="Current global systemhaus.manage,security.manage,customer.create,inventory.edit,reports.export AND current inventory.read/inventory.edit on the explicit target. Actor-owned source/plan only; session and permissions rechecked after waits. ";
        const string scoped="Current customer inventory.read AND reports.export only, with current session and actor ownership; no invented global import authority. ";
        var preview=Post("previewClientInventoryImport","ClientInventoryImportPreviewInput","ClientInventoryImportReceipt",authority+"REPLACE additionally requires current inventory.delete on target. If-Match is HOUSE revision, customerRevision is target inventory revision. Append1–32 exact P01 stages totalling at most32MiB; replace exactly1. The64MiB body ceiling applies only to this route. Explicit flattening under selected UUID, never names. Independent per-stage identity namespace. Same-customer native replace may retain IDs after foreign-scope collision checks. Immutable plan includes complete impact and private pre-replace rescue.");
        ((Dictionary<string,object?>)preview["requestBody"]!)["description"]="Closed preview intent, maximum 67108864 bytes (64 MiB); only this exact preview route has the large body budget.";
        ((Dictionary<string,object?>)preview["responses"]!)["413"]=Response("Request body exceeds 67108864 bytes (64 MiB).",Ref("Error"));
        paths["/api/v1/customers/{id}/imports/preview"]=Obj(("post",preview));
        var commit=Post("commitClientInventoryImport","ClientInventoryImportCommitInput","ClientInventoryImportReceipt",authority+"REPLACE additionally requires current inventory.delete on target before mutation and immediately before commit. Original HOUSE If-Match and original customerRevision. Atomic inventory/audit/receipt and monotonically current+1 customer/House revisions, never historical archive revisions. Replace clears only target inventory; all security/history/customer records remain. APPEND CUSTOMER INVENTORY or REPLACE CUSTOMER INVENTORY confirmation. Stale House OR customer returns412. Replay returns historical receipt without repeating effects.",etag:true);Path(commit,"planId");
        paths["/api/v1/customers/{id}/imports/{planId}/commit"]=Obj(("post",commit));
        var status=(Dictionary<string,object?>)Operation("readClientInventoryImportOperation",authority+"Closed own state/receipt only; never original bytes, mapping, projected archive or rescue bytes.","200",Ref("ClientInventoryImportStatus"),customer:true);Path(status,"requestId");
        paths["/api/v1/customers/{id}/imports/operations/{requestId}"]=Obj(("get",status));
        var cancel=Post("cancelClientInventoryImport","ClientInventoryImportCancelInput","ClientInventoryImportStatus",authority+"Cancellation does not require inventory.delete. Original HOUSE If-Match binds a persistent same-digest fence even if now stale. sourcesSha256 is canonical SHA256 of ordered stageId/originalSha256/mappingSha256 metadata; mappingSha256 hashes the raw mapping JSON fragment. Existing applied request returns committed receipt, never cancelled or undone.");Path(cancel,"requestId");
        paths["/api/v1/customers/{id}/imports/operations/{requestId}/cancel"]=Obj(("post",cancel));
        var rescue=(Dictionary<string,object?>)Operation("downloadClientInventoryImportRescue",authority+"Immutable pre-replace native customer JSON attachment from this actor's plan, bounded to4MiB. Remains historical after commit. Append plans have no rescue.","200",null,customer:true);Path(rescue,"planId");
        ((Dictionary<string,object?>)rescue["responses"]!)["200"]=Obj(("description","Authorized exact pre-replace archive."),("content",Obj(("application/json",Obj(("schema",Obj(("type","string"),("format","binary"))))))));
        paths["/api/v1/customers/{id}/imports/{planId}/rescue"]=Obj(("get",rescue));
        var create=Post("createInventorySnapshot","InventorySnapshotInput","InventorySnapshotReceipt",scoped+"If-Match is CUSTOMER revision. Label1–200, complete current SQL customer inventory, native v1/v2 UUIDs,4MiB/100000records, no security. Audit and immutable own artifact receipt persist together before success; does not mutate inventory revision. Restore is a separate explicit replace preview/commit.",etag:true);
        var list=(Dictionary<string,object?>)Operation("listInventorySnapshots",scoped+"Own metadata only; pages1–20. Older or retired immutable snapshots are never physically deleted. Retired state is explicit and historical direct receipt/bytes remain available.","200",Ref("InventorySnapshotList"),customer:true);
        var pages=(List<object>)list["parameters"]!;pages.Add(Obj(("in","query"),("name","offset"),("required",false),("schema",Obj(("type","integer"),("minimum",0),("default",0)))));pages.Add(Obj(("in","query"),("name","limit"),("required",false),("schema",Obj(("type","integer"),("minimum",1),("maximum",20),("default",20)))));
        paths["/api/v1/customers/{id}/snapshots"]=Obj(("get",list),("post",create));
        var snapshotStatus=(Dictionary<string,object?>)Operation("readInventorySnapshotOperation",scoped+"Own creation receipt includes verified immutable bytes; own retirement receipt has metadata only. Retired creation receipts remain readable with retired:true. Generic recovery cannot expose either kind.","200",Ref("InventorySnapshotStatus"),customer:true);Path(snapshotStatus,"requestId");
        paths["/api/v1/customers/{id}/snapshots/operations/{requestId}"]=Obj(("get",snapshotStatus));
        var retire=Post("retireInventorySnapshot","InventorySnapshotRetireInput","InventorySnapshotRetirementReceipt",scoped+"If-Match is current CUSTOMER revision. RETIRE SNAPSHOT appends retirement audit/receipt metadata; never physically deletes any operation, audit or artifact. A new request UUID is required and replay is idempotent.");Path(retire,"snapshotRequestId");
        paths["/api/v1/customers/{id}/snapshots/{snapshotRequestId}/retire"]=Obj(("post",retire));
    }
}
