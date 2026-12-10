namespace RackClick.Server;

public static partial class OpenApiDocument
{
    private static void AddInventoryGlobalRestore(Dictionary<string,object?> paths,Dictionary<string,object?> schemas)
    {
        object Closed(string[] required,params(string Key,object? Value)[] fields)
        {var result=(Dictionary<string,object?>)Shape(required,fields);result["additionalProperties"]=false;return result;}
        object uuid=Text("uuid"),hash=Obj(("type","string"),("pattern","^[a-f0-9]{64}$")),revision=Obj(("type","integer"),("format","int64"),("minimum",1),("maximum",9007199254740991L)),integer=Obj(("type","integer"),("minimum",0),("maximum",100000)),nil=Obj(("type","null"));
        object Nullable(object value)=>Obj(("anyOf",new[]{value,nil}));
        string[] countFields=["customers","sites","buildings","rooms","racks","devices","portGroups","ports","connections"];
        schemas["GlobalInventoryRestoreCounts"]=Closed(countFields,countFields.Select(name=>(name,(object?)integer)).ToArray());
        schemas["GlobalInventoryRestorePreviewInput"]=Closed(["contentBase64","archiveSha256"],("contentBase64",Obj(("type","string"),("contentEncoding","base64"),("maxLength",44739244))),("archiveSha256",hash));
        schemas["GlobalInventoryRestoreCommitInput"]=Closed(["planSha256","archiveSha256","rescueSha256","confirmation"],("planSha256",hash),("archiveSha256",hash),("rescueSha256",hash),("confirmation",Obj(("type","string"),("enum",new[]{"REPLACE GLOBAL INVENTORY"}))));
        schemas["GlobalInventoryRestoreCancelInput"]=Obj(("oneOf",new[]{
            Closed(["step","archiveSha256","planId","planSha256","rescueSha256"],("step",Obj(("type","string"),("enum",new[]{"preview"}))),("archiveSha256",hash),("planId",nil),("planSha256",nil),("rescueSha256",nil)),
            Closed(["step","archiveSha256","planId","planSha256","rescueSha256"],("step",Obj(("type","string"),("enum",new[]{"commit"}))),("archiveSha256",hash),("planId",uuid),("planSha256",hash),("rescueSha256",hash))}));
        object disposition=Obj(("type","string"),("enum",new[]{"replace","empty","create"}));
        object counts=Ref("GlobalInventoryRestoreCounts"),rescue=Ref("GlobalInventoryRestoreRescueMetadata");
        schemas["GlobalInventoryRestoreRescueMetadata"]=Closed(["format","filename","contentType","encoding","byteLength","sha256"],("format",Obj(("type","string"),("enum",new[]{"RackClickInventoryBackup-v1","RackClickInventoryBackup-v2","RackClickInventoryBackup-v3"}))),("filename",Text()),("contentType",Obj(("type","string"),("enum",new[]{"application/json; charset=utf-8"}))),("encoding",Obj(("type","string"),("enum",new[]{"utf-8"}))),("byteLength",Obj(("type","integer"),("minimum",1),("maximum",33554432))),("sha256",hash));
        schemas["GlobalInventoryRestoreImpact"]=Closed(["customerId","disposition","nameBefore","nameAfter","revisionBefore","revisionAfter","beforeCounts","incomingCounts"],("customerId",uuid),("disposition",disposition),("nameBefore",Nullable(Text())),("nameAfter",Text()),("revisionBefore",Nullable(revision)),("revisionAfter",revision),("beforeCounts",counts),("incomingCounts",counts),("writesDocumentProfile",Obj(("type","boolean"))));
        schemas["GlobalInventoryRestoreCustomer"]=Closed(["customerId","revision","disposition"],("customerId",uuid),("revision",revision),("disposition",disposition));
        object CustomerArray(string schema)=>Obj(("type","array"),("maxItems",500),("items",Ref(schema)));
        schemas["GlobalInventoryRestorePlan"]=Closed(["kind","requestId","planId","operationId","systemhausRevision","archiveSha256","planSha256","incomingCounts","currentCounts","resultCounts","impact","rescue"],
            ("kind",Obj(("type","string"),("enum",new[]{"inventoryGlobalRestorePlan"}))),("requestId",uuid),("planId",uuid),("operationId",uuid),("systemhausRevision",revision),("archiveSha256",hash),("planSha256",hash),("incomingCounts",counts),("currentCounts",counts),("resultCounts",counts),("impact",CustomerArray("GlobalInventoryRestoreImpact")),("rescue",rescue));
        schemas["GlobalInventoryRestoreResult"]=Closed(["kind","requestId","operationId","planId","systemhausRevision","archiveSha256","planSha256","rescue","counts","customers"],
            ("kind",Obj(("type","string"),("enum",new[]{"inventoryGlobalRestore"}))),("requestId",uuid),("operationId",uuid),("planId",uuid),("systemhausRevision",revision),("archiveSha256",hash),("planSha256",hash),("rescue",rescue),("counts",counts),("customers",CustomerArray("GlobalInventoryRestoreCustomer")));
        var nativeArchive=(Dictionary<string,object?>)Closed(["format","filename","contentType","encoding","byteLength","sha256","contentBase64"],("format",Text()),("filename",Text()),("contentType",Text()),("encoding",Text()),("byteLength",Obj(("type","integer"),("minimum",1),("maximum",33554432))),("sha256",hash),("contentBase64",Obj(("type","string"),("contentEncoding","base64"),("maxLength",44739244))));
        schemas["GlobalInventoryRestoreRescue"]=Closed(["kind","requestId","operationId","systemhausRevision","counts","archive"],("kind",Obj(("type","string"),("enum",new[]{"inventoryGlobalRestoreRescue"}))),("requestId",uuid),("operationId",uuid),("systemhausRevision",revision),("counts",counts),("archive",nativeArchive));
        schemas["GlobalInventoryRestoreStatus"]=Closed(["state","requestId","operation"],("state",Obj(("type","string"),("enum",new[]{"committed","notRecorded","cancelled"}))),("requestId",uuid),("operation",Obj(("anyOf",new[]{Ref("GlobalInventoryRestorePlan"),Ref("GlobalInventoryRestoreResult"),nil}))));
        void Path(Dictionary<string,object?> operation,string name)
        {
            if(!operation.TryGetValue("parameters",out var existing))operation["parameters"]=existing=new List<object>();
            ((List<object>)existing!).Add(Obj(("in","path"),("name",name),("required",true),("schema",uuid)));
        }
        const string authority="Current GLOBAL systemhaus.manage,security.manage,customer.create,inventory.read,inventory.edit,inventory.delete,reports.export required. Current actor/session and all capabilities rechecked after waits and before commit. Own immutable artifacts only. ";
        Dictionary<string,object?> Post(string id,string input,string output,string text,bool etag=false)
        {
            var operation=(Dictionary<string,object?>)Operation(id,authority+text,"200",Ref(output),input,mutation:true,revision:true,etag:etag);
            foreach(var parameter in ((List<object>)operation["parameters"]!).OfType<Dictionary<string,object?>>())
            {
                if((string?)parameter.GetValueOrDefault("name")=="X-RackClick-Actor")parameter["required"]=true;
                if((string?)parameter.GetValueOrDefault("name")=="If-Match")parameter["description"]="Original quoted HOUSE revision, retained with this opaque request intent even for replay/cancellation.";
            }
            return operation;
        }
        const string prefix="/api/v1/admin/inventory-data/replacement";
        var preview=Post("previewGlobalInventoryRestore","GlobalInventoryRestorePreviewInput","GlobalInventoryRestorePlan","Closed native v1/schema48 or v2/schema51 backup; 32MiB/100000rows/500finalcustomers. Only this exact POST accepts45MiB. House UPDATE then all customers ordered UUID SHARE before session locks. Publishes plan/requestId, full current revision vector, explicit name/inventory impact and complete immutable global rescue in one audited transaction; no inventory revision changes.",true);
        ((Dictionary<string,object?>)preview["requestBody"]!)["description"]="Maximum47185920bytes (45MiB); exact contentBase64/archiveSha256 object.";((Dictionary<string,object?>)preview["responses"]!)["413"]=Response("Preview body exceeds47185920bytes (45MiB).",Ref("Error"));paths[prefix+"/preview"]=Obj(("post",preview));
        var commit=Post("commitGlobalInventoryRestore","GlobalInventoryRestoreCommitInput","GlobalInventoryRestoreResult","16KiB body. Exact REPLACE GLOBAL INVENTORY plus acknowledged rescue SHA. No archive bytes sent again. Compare original House AND complete current customer vector; stale returns412. One transaction clears only eight inventory tables; preserves customer identities/security/history, restores matching names, empties absent customers, creates new without grants. Existing customers current+1, new1, House+1. Audit and receipt atomic; consent epoch rotates only after actual commit. Historical replay precedes revision checks and never repeats effects.",true);Path(commit,"planId");paths[prefix+"/plans/{planId}/commit"]=Obj(("post",commit));
        var download=(Dictionary<string,object?>)Operation("readGlobalInventoryRestoreRescue",authority+"Historical native global backup from the preview, exact SHA/length verified on server. Never replaces account/configuration backup. Read-only with current authority after commit.","200",Ref("GlobalInventoryRestoreRescue"));Path(download,"planId");paths[prefix+"/plans/{planId}/rescue"]=Obj(("get",download));
        var status=(Dictionary<string,object?>)Operation("readGlobalInventoryRestoreOperation",authority+"Closed public allowlist only; no originals/rescue bytes or private document. A committed preview means only plan archived. Unknown own request returns notRecorded. Recovery uses GET; no automatic POST retry.","200",Ref("GlobalInventoryRestoreStatus"));Path(status,"requestId");paths[prefix+"/operations/{requestId}"]=Obj(("get",status));
        var cancel=Post("cancelGlobalInventoryRestore","GlobalInventoryRestoreCancelInput","GlobalInventoryRestoreStatus","16KiB body. Same request UUID and original House revision/intent. Durable terminal fence wins if first; stale current revision does not prevent fencing the original intent. Confirmed operation returns its receipt without undo. No fictitious customer or removal of historical artifacts.");Path(cancel,"requestId");paths[prefix+"/operations/{requestId}/cancel"]=Obj(("post",cancel));
    }
}
