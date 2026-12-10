namespace RackClick.Server;

public static partial class OpenApiDocument
{
    private static void AddInventoryImports(Dictionary<string,object?> paths,Dictionary<string,object?> schemas)
    {
        object Closed(string[] required,params(string Key,object? Value)[] fields)
        {
            var value=(Dictionary<string,object?>)Shape(required,fields);value["additionalProperties"]=false;return value;
        }
        object count=Obj(("type","integer"),("minimum",0));
        object identifier=Text("uuid");
        schemas["InventoryImportStageInput"]=Closed(["contentBase64"],("contentBase64",Obj(("type","string"),("format","byte"),("description","Exact original bytes, up to32MiB. No SQL or preconverted laboratory plan."))));
        schemas["InventoryImportCustomerMapping"]=Closed(["key","name"],("key",Obj(("type","string"),("pattern","^[A-Za-z0-9_.:-]{1,128}$"))),("name",Obj(("type","string"),("maxLength",100))),("documentSource",Obj(("type","string"),("pattern","^(root|meta:[0-9]+)$"))));
        var assignmentFields=new(string,object?)[]{("sourceKey",Text()),("customerKey",Text()),("site",Text()),("building",Text()),("room",Text()),("rackName",Text())};
        schemas["InventoryImportMapping"]=Closed(["customers","assignments"],("customers",ArrayOf(Ref("InventoryImportCustomerMapping"))),("assignments",ArrayOf(Obj(("oneOf",new[]{Closed(["sourceKey","customerKey"],assignmentFields[..2]),Closed(["sourceKey","customerKey","site","building","room","rackName"],assignmentFields)})))));
        schemas["InventoryImportPreviewInput"]=Closed(["mapping"],("mapping",Ref("InventoryImportMapping")));
        schemas["InventoryImportCommitInput"]=Closed(["planSha256","originalSha256","confirmation"],("planSha256",Text()),("originalSha256",Text()),("confirmation",Obj(("type","string"),("enum",new[]{"IMPORT NEW CUSTOMERS"}))));
        schemas["InventoryImportCancelInput"]=Obj(("oneOf",new[]{
            Closed(["planId","planSha256","originalSha256"],("planId",identifier),("planSha256",Text()),("originalSha256",Text())),
            Closed(["step","originalSha256"],("step",Obj(("type","string"),("enum",new[]{"stage"}))),("originalSha256",Text())),
            Closed(["step","stageId","mappingSha256"],("step",Obj(("type","string"),("enum",new[]{"preview"}))),("stageId",identifier),("mappingSha256",Text()))}));
        schemas["InventoryImportCounts"]=Closed(["customers","sites","buildings","rooms","racks","devices","portGroups","ports","connections"],new[]{"customers","sites","buildings","rooms","racks","devices","portGroups","ports","connections"}.Select(k=>(k,(object?)count)).ToArray());
        schemas["InventoryImportSource"]=Obj(("type","object"),("description","Finite source references and location labels; project0.8 does not distinguish full/client. Optional collision findings never discard cables."));
        schemas["InventoryImportIdentity"]=Closed(["kind","sourceKey","sourceId","targetId"],("kind",Text()),("sourceKey",Text()),("sourceId",Text()),("targetId",identifier));
        schemas["InventoryImportCustomerPlan"]=Closed(["id","name","sourceKeys"],("id",identifier),("name",Text()),("sourceKeys",ArrayOf(Text())),("writesDocumentProfile",Obj(("type","boolean"))));
        var common=new(string,object?)[]{("kind",Text()),("requestId",identifier),("operationId",identifier),("stageId",identifier),("planId",identifier),("systemhausRevision",Obj(("type","integer"),("format","int64"))),("originalSha256",Text()),("planSha256",Text()),("byteLength",count),("format",Text()),("sources",ArrayOf(Ref("InventoryImportSource"))),("documentSources",ArrayOf(Closed(["key","label"],("key",Text()),("label",Text())))),("blockingCodes",ArrayOf(Text())),("counts",Ref("InventoryImportCounts")),("customers",ArrayOf(Ref("InventoryImportCustomerPlan"))),("identityMap",ArrayOf(Ref("InventoryImportIdentity")))};
        schemas["InventoryImportReceipt"]=Shape(["kind","requestId","operationId","systemhausRevision","originalSha256"],common);
        schemas["InventoryImportStatus"]=Closed(["state","requestId","operation"],("state",Obj(("type","string"),("enum",new[]{"committed","cancelled","notRecorded"}))),("requestId",identifier),("operation",Obj(("nullable",true),("allOf",new[]{Ref("InventoryImportReceipt")}))));
        object inspectionFlag=Obj(("type","boolean"));
        object inspectionHash=Obj(("type","string"),("minLength",64),("maxLength",64),("pattern","^[a-f0-9]{64}$"));
        object inspectionRaw=Obj(("type","string"),("maxLength",8192),("description","Literal original JSON text. A truncated prefix is explicitly flagged and may not itself be valid JSON. The full original remains available separately."));
        object nullableCount=Obj(("type","integer"),("minimum",0),("nullable",true));
        schemas["InventoryImportInspectionId"]=Closed(["field","ordinal","rawJson","rawLength","rawTruncated"],
            ("field",Text()),("ordinal",count),("rawJson",inspectionRaw),("rawLength",count),("rawTruncated",inspectionFlag));
        schemas["InventoryImportInspectionEndpoint"]=Closed(["field","ordinal","referenceKey","rawReference","referenceTruncated","uses","owners"],
            ("field",Obj(("type","string"),("enum",new[]{"fromPortId","toPortId","fp","tp"}))),("ordinal",count),("referenceKey",inspectionHash),
            ("rawReference",inspectionRaw),("referenceTruncated",inspectionFlag),("uses",count),("owners",count));
        schemas["InventoryImportInspectionOccupation"]=Closed(["referenceKey","sourceKey","rawReference","referenceTruncated","uses","owners"],
            ("referenceKey",inspectionHash),("sourceKey",Text()),("rawReference",inspectionRaw),("referenceTruncated",inspectionFlag),("uses",count),("owners",count));
        var inspectionRecordFields=new(string,object?)[]{("index",count),("sourceKey",Text()),("path",Text()),("collection",Text()),
            ("valueKind",Obj(("type","string"),("enum",new[]{"object","array","string","number","true","false","null"}))),
            ("rawJson",inspectionRaw),("rawLength",count),("rawTruncated",inspectionFlag),("ids",ArrayOf(Ref("InventoryImportInspectionId")))};
        string[] inspectionRecordRequired=["index","sourceKey","path","collection","valueKind","rawJson","rawLength","rawTruncated","ids"];
        schemas["InventoryImportInspectionRecord"]=Closed(inspectionRecordRequired,inspectionRecordFields);
        schemas["InventoryImportInspectionConnection"]=Closed([..inspectionRecordRequired,"endpoints"],[..inspectionRecordFields,("endpoints",ArrayOf(Ref("InventoryImportInspectionEndpoint")))]);
        schemas["InventoryImportInspectionParse"]=Closed(["validJson","code","lineNumber","bytePositionInLine"],("validJson",inspectionFlag),
            ("code",Obj(("type","string"),("nullable",true),("enum",new object?[]{null,"import_inspection_json_invalid","import_inspection_record_limit"}))),
            ("lineNumber",nullableCount),("bytePositionInLine",nullableCount));
        schemas["InventoryImportInspectionCounts"]=Closed(["records","connections","occupations"],("records",count),("connections",count),("occupations",count));
        schemas["InventoryImportInspection"]=Closed(["kind","inspectionVersion","stageId","originalSha256","byteLength","normalization","view","offset","limit","total","nextOffset","parse","recordsComplete","rawTextLimit","counts","items"],
            ("kind",Obj(("type","string"),("enum",new[]{"inventoryImportInspection"}))),("inspectionVersion",Obj(("type","integer"),("enum",new[]{1}))),
            ("stageId",identifier),("originalSha256",inspectionHash),("byteLength",count),("normalization",Obj(("type","string"),("enum",new[]{"notApplied"}))),
            ("view",Obj(("type","string"),("enum",new[]{"records","connections","occupations"}))),("offset",count),
            ("limit",Obj(("type","integer"),("minimum",1),("maximum",50))),("total",count),("nextOffset",nullableCount),
            ("parse",Ref("InventoryImportInspectionParse")),("recordsComplete",inspectionFlag),("rawTextLimit",Obj(("type","integer"),("enum",new[]{8192}))),
            ("counts",Ref("InventoryImportInspectionCounts")),("items",ArrayOf(Obj(("oneOf",new[]{Ref("InventoryImportInspectionRecord"),Ref("InventoryImportInspectionConnection"),Ref("InventoryImportInspectionOccupation")})))));
        const string authority="Requires current global systemhaus.manage,security.manage,customer.create,inventory.edit,reports.export. Sources and plans belong to the same actor/House. No existing customer is replaced or merged by name.";
        Dictionary<string,object?> Post(string name,string schema,string description,bool large=false)
        {
            var operation=(Dictionary<string,object?>)Operation(name,authority+description,"200",Ref("InventoryImportReceipt"),schema,mutation:true,revision:true);
            var parameters=(List<object>)operation["parameters"]!;
            foreach(var parameter in parameters.Cast<Dictionary<string,object?>>())if((string?)parameter.GetValueOrDefault("name")=="X-RackClick-Actor")parameter["required"]=true;
            if(large)operation["requestBody"]=Obj(("required",true),("description","JSON envelope bounded to45MiB; original bytes up to32MiB."),("content",Obj(("application/json",Obj(("schema",Ref(schema)))))));
            return operation;
        }
        void PathParameter(Dictionary<string,object?> operation,string name)
        {
            if(operation.GetValueOrDefault("parameters") is not List<object> p){p=[];operation["parameters"]=p;}
            p.Add(Obj(("in","path"),("name",name),("required",true),("schema",identifier)));
        }
        paths["/api/v1/imports/stage"]=Obj(("post",Post("stageInventoryImport","InventoryImportStageInput"," Persists the exact original before planning; blocking diagnostics do not apply inventory.",true)));
        var preview=Post("previewInventoryImport","InventoryImportPreviewInput"," Immutable plan of new customer UUIDs and complete source assignments.",true);PathParameter(preview,"stageId");paths["/api/v1/imports/{stageId}/preview"]=Obj(("post",preview));
        var commit=Post("commitInventoryImport","InventoryImportCommitInput"," Atomic inventory/audit/receipt; replay uses the same commit UUID and original revision.");PathParameter(commit,"planId");paths["/api/v1/imports/{planId}/commit"]=Obj(("post",commit));
        var status=(Dictionary<string,object?>)Operation("readInventoryImportOperation",authority+" Safe own receipt; notRecorded is not success or a cancellation fence.","200",Ref("InventoryImportStatus"));PathParameter(status,"requestId");
        var cancel=Post("cancelInventoryImport","InventoryImportCancelInput"," Fences the same unconfirmed commit intent; an existing commit is returned, never undone.");PathParameter(cancel,"requestId");
        ((Dictionary<string,object?>)cancel["responses"]!)["200"]=Response("The original request is cancelled or its previous confirmed safe receipt is returned.",Ref("InventoryImportStatus"));
        paths["/api/v1/imports/operations/{requestId}"]=Obj(("get",status));paths["/api/v1/imports/operations/{requestId}/cancel"]=Obj(("post",cancel));
        var original=(Dictionary<string,object?>)Operation("downloadInventoryImportOriginal",authority+" Exact staged bytes, attachment only; no reconstructed JSON.","200",null);PathParameter(original,"stageId");
        ((Dictionary<string,object?>)original["responses"]!)["200"]=Obj(("description","Authorized original attachment."),("content",Obj(("application/octet-stream",Obj(("schema",Obj(("type","string"),("format","binary"))))))));
        paths["/api/v1/imports/{stageId}/original"]=Obj(("get",original));
        var inspection=(Dictionary<string,object?>)Operation("readInventoryImportInspection",authority+" Read-only occurrence projection over exact immutable staged bytes; never normalizes, writes, merges or chooses a first owner. Native scopes are customer occurrences. RC9 references preserve case/whitespace and all project owners. An incomplete projection or invalid syntax leaves the full original available.","200",Ref("InventoryImportInspection"));
        PathParameter(inspection,"stageId");
        var inspectionResponses=(Dictionary<string,object?>)inspection["responses"]!;
        inspectionResponses["200"]=Response("Read-only inspection; syntax validity never asserts successful normalization or import.",Ref("InventoryImportInspection"));
        inspectionResponses["404"]=Response("Staged original absent or not owned by this actor/House.",Ref("Error"));
        inspectionResponses["409"]=Response("Staged original hash does not match its saved receipt.",Ref("Error"));
        inspectionResponses["422"]=Response("Unknown/repeated query parameter, unsupported view, invalid page bounds or reference key, or nonempty reference with occupations.",Ref("Error"));
        var inspectionParameters=(List<object>)inspection["parameters"]!;
        inspectionParameters.Add(Obj(("in","query"),("name","view"),("required",false),("schema",Obj(("type","string"),("enum",new[]{"records","connections","occupations"}),("default","records")))));
        inspectionParameters.Add(Obj(("in","query"),("name","offset"),("required",false),("schema",Obj(("type","integer"),("minimum",0),("maximum",int.MaxValue),("default",0)))));
        inspectionParameters.Add(Obj(("in","query"),("name","limit"),("required",false),("schema",Obj(("type","integer"),("minimum",1),("maximum",50),("default",25)))));
        inspectionParameters.Add(Obj(("in","query"),("name","reference"),("required",false),("description","Optional empty or lowercase SHA256 reference key. Filters records to every matching port owner, and connections to every using link. Nonempty reference is rejected for occupations. Unknown or repeated query parameters are rejected."),
            ("schema",Obj(("type","string"),("maxLength",64),("pattern","^([a-f0-9]{64})?$")))));
        paths["/api/v1/imports/{stageId}/inspection"]=Obj(("get",inspection));
    }
}
