using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using static RackClick.Server.InventoryJson;

namespace RackClick.Server;

public sealed partial class InventoryStore
{
    private static readonly string[] ImportKinds=["inventoryImportStage","inventoryImportPlan","inventoryImport","inventoryImportCancelled"];
    private static string ImportHash(JsonNode value)=>Secrets.Digest(Canonical(value)).ToLowerInvariant();
    private static string ImportBytesHash(byte[] value)=>Convert.ToHexStringLower(SHA256.HashData(value));
    private static JsonNode? ImportSafeDiagnostic(JsonNode? value)=>value switch
    {
        JsonObject obj=>new JsonObject(obj.Select(p=>KeyValuePair.Create(p.Key,ImportSafeDiagnostic(p.Value)))),
        JsonArray array=>new JsonArray(array.Select(ImportSafeDiagnostic).ToArray()),
        JsonValue scalar when scalar.TryGetValue<string>(out string? text)=>JsonValue.Create(text?.Replace("\0","\uFFFD",StringComparison.Ordinal)),
        _=>value?.DeepClone()
    };
    private static async Task ImportAuthority(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,CancellationToken ct)
    {
        await DataAuthority(db,tx,actor,"restore",ct);
        if(!await PostgresStore.Can(db,tx,actor,null,Capabilities.ReportsExport,ct))throw new DomainError(403,"forbidden");
    }
    private static byte[] ImportBytes(string base64)
    {
        if(base64.Length>((InventoryDataMaximumBytes+2)/3)*4)throw new DomainError(422,"inventory_archive_too_large");
        byte[] bytes;
        try{bytes=Convert.FromBase64String(base64);}catch(FormatException){throw new DomainError(422,"inventory_archive_invalid");}
        if(bytes.Length is <1 or >InventoryDataMaximumBytes)throw new DomainError(422,"inventory_archive_too_large");
        return bytes;
    }
    private static string ImportDigest(Actor actor,string action,long expected,JsonObject intent)=>
        ImportHash(new JsonObject{["version"]=1,["houseId"]=actor.HouseId.ToString("D"),["actorId"]=actor.Id.ToString("D"),["action"]=action,["expected"]=expected,["intent"]=intent.DeepClone()});
    private static async Task<(string Digest,JsonObject Value)?> ReadImport(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid request,CancellationToken ct)
    {
        await using var q=Cmd(db,tx,"SELECT request_hash,result_json::text FROM operation WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@r",("h",actor.HouseId),("a",actor.Id),("r",request));
        await using var rows=await q.ExecuteReaderAsync(ct);
        if(!await rows.ReadAsync(ct))return null;
        var result=JsonNode.Parse(rows.GetString(1)) as JsonObject;
        if(result is null||result["kind"] is not JsonValue kind||!kind.TryGetValue<string>(out var text)||!ImportKinds.Contains(text))throw new DomainError(404,"not_found");
        return(rows.GetString(0),result);
    }
    private static JsonObject ImportReceipt(JsonObject envelope,Guid request)
    {
        if(envelope["receipt"] is not JsonObject receipt||Id(receipt,"requestId")!=request)throw new DomainError(404,"not_found");
        string kind=String(envelope,"kind");
        string[] fields=kind switch
        {
            "inventoryImportStage"=>["kind","requestId","stageId","operationId","systemhausRevision","originalSha256","byteLength","format","sources","blockingCodes"],
            "inventoryImportPlan"=>["kind","requestId","planId","stageId","operationId","systemhausRevision","originalSha256","planSha256","format","counts","customers","identityMap"],
            "inventoryImport"=>["kind","requestId","operationId","planId","stageId","systemhausRevision","counts","customers","originalSha256","planSha256"],
            _=>throw new DomainError(404,"not_found")
        };
        if(String(receipt,"kind")!=kind||fields.Any(f=>!receipt.ContainsKey(f)))throw new DomainError(404,"not_found");
        var projected=new JsonObject(fields.Select(f=>KeyValuePair.Create(f,receipt[f]?.DeepClone())));
        if(kind=="inventoryImportStage" && receipt["documentSources"] is JsonArray choices)projected["documentSources"]=choices.DeepClone();
        // Historical P01 stages may contain repeated native source keys. Repair only this public clone;
        // its original bytes, stored receipt, request hash and idempotent operation remain unchanged.
        if(kind=="inventoryImportStage"&&projected["sources"] is JsonArray sources&&ImportDistinctNativeSourceKeys(sources))
        {
            var codes=projected["blockingCodes"] as JsonArray??throw new DomainError(404,"not_found");
            projected["blockingCodes"]=new JsonArray(codes.Select(code=>code!.GetValue<string>()).Append("import_original_id_duplicate")
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(code=>(JsonNode)JsonValue.Create(code)!).ToArray());
        }
        return projected;
    }
    private static async Task SaveImport(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid request,string digest,Guid operation,string action,JsonObject envelope,JsonObject metadata,CancellationToken ct)
    {
        await Exec(db,tx,"INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json) VALUES(@o,@h,@a,@r,@action,@h,NULL,CAST(@m AS jsonb))",ct,("o",operation),("h",actor.HouseId),("a",actor.Id),("r",request),("action",action),("m",metadata.ToJsonString()));
        await Exec(db,tx,"INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json) VALUES(@h,@a,@r,@d,CAST(@v AS jsonb))",ct,("h",actor.HouseId),("a",actor.Id),("r",request),("d",digest),("v",envelope.ToJsonString()));
    }
    public async Task<JsonObject> StageInventoryImport(Actor actor,JsonElement input,long expected,Guid request,CancellationToken ct)
    {
        var body=Object(input);DataKeys(body,"contentBase64");byte[] bytes=ImportBytes(String(body,"contentBase64"));string hash=ImportBytesHash(bytes);
        string digest=ImportDigest(actor,"stage",expected,new JsonObject{["sha256"]=hash});
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        await PostgresStore.LockOperation(db,tx,actor,request,ct,allowReport:true);
        long revision=await DataHouseRevision(db,tx,actor,true,ct);await ImportAuthority(db,tx,actor,ct);
        if(await ReadImport(db,tx,actor,request,ct) is {} prior)
        {if(prior.Digest!=digest)throw new DomainError(409,"request_id_reused");if(String(prior.Value,"kind")=="inventoryImportCancelled")throw new DomainError(409,"operation_cancelled");var stored=ImportReceipt(prior.Value,request);await ImportAuthority(db,tx,actor,ct);await tx.CommitAsync(ct);return stored;}
        await OperationCancellation.EnsureNotCanceled(db,tx,actor,request,digest,ct);Revisions.Require(expected,revision);
        // A compatibility diagnosis never removes the authorized original.
        var inspection=InspectImportSource(bytes);Guid operation=Guid.NewGuid();
        var receipt=new JsonObject{["kind"]="inventoryImportStage",["requestId"]=request.ToString("D"),["stageId"]=request.ToString("D"),["operationId"]=operation.ToString("D"),["systemhausRevision"]=revision,["originalSha256"]=hash,["byteLength"]=bytes.Length,["format"]=inspection.Format,["sources"]=ImportSafeDiagnostic(inspection.Sources),["blockingCodes"]=JsonSerializer.SerializeToNode(inspection.BlockingCodes,Json)};
        if(inspection.DocumentSources.Count>0)receipt["documentSources"]=ImportSafeDiagnostic(inspection.DocumentSources);
        var envelope=new JsonObject{["kind"]="inventoryImportStage",["version"]=1,["receipt"]=receipt.DeepClone(),["originalBase64"]=Convert.ToBase64String(bytes)};
        await SaveImport(db,tx,actor,request,digest,operation,"inventory.import.stage",envelope,new JsonObject{["stageId"]=request.ToString("D"),["originalSha256"]=hash,["byteLength"]=bytes.Length,["format"]=inspection.Format,["sourceRevision"]=revision},ct);
        await ImportAuthority(db,tx,actor,ct);await tx.CommitAsync(ct);return receipt;
    }
    public async Task<JsonObject> PreviewInventoryImport(Actor actor,Guid stageId,JsonElement input,long expected,Guid request,CancellationToken ct)
    {
        var body=Object(input);DataKeys(body,"mapping");var mapping=body["mapping"] as JsonObject??throw new DomainError(422,"import_mapping_invalid");
        // Bind to the exact mapping JSON fragment. The client can retain its SHA
        // for cancellation without persisting the mapping or file in IndexedDB.
        string mappingHash=Secrets.Digest(input.GetProperty("mapping").GetRawText()).ToLowerInvariant();
        string digest=ImportDigest(actor,"preview",expected,new JsonObject{["stageId"]=stageId.ToString("D"),["mappingSha256"]=mappingHash});
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        await PostgresStore.LockOperation(db,tx,actor,request,ct,allowReport:true);
        long revision=await DataHouseRevision(db,tx,actor,true,ct);await ImportAuthority(db,tx,actor,ct);
        if(await ReadImport(db,tx,actor,request,ct) is {} prior)
        {if(prior.Digest!=digest)throw new DomainError(409,"request_id_reused");if(String(prior.Value,"kind")=="inventoryImportCancelled")throw new DomainError(409,"operation_cancelled");var result=ImportReceipt(prior.Value,request);await ImportAuthority(db,tx,actor,ct);await tx.CommitAsync(ct);return result;}
        await OperationCancellation.EnsureNotCanceled(db,tx,actor,request,digest,ct);Revisions.Require(expected,revision);
        var stage=(await ReadImport(db,tx,actor,stageId,ct))?.Value??throw new DomainError(404,"not_found");
        if(String(stage,"kind")!="inventoryImportStage")throw new DomainError(404,"not_found");
        byte[] bytes=ImportBytes(String(stage,"originalBase64"));var stageReceipt=ImportReceipt(stage,stageId);
        if(ImportBytesHash(bytes)!=String(stageReceipt,"originalSha256"))throw new DomainError(409,"import_original_invalid");
        var prepared=PrepareImportSource(bytes,request,mapping);await RequireDocumentTransfer(db,tx,actor,prepared.Archive,ct);await ValidateDataCatalog(db,tx,prepared.Archive,ct);
        var counts=JsonSerializer.SerializeToNode(prepared.Archive.Counts,Json);
        var document=new JsonObject{["planId"]=request.ToString("D"),["stageId"]=stageId.ToString("D"),["actorId"]=actor.Id.ToString("D"),["houseId"]=actor.HouseId.ToString("D"),["expectedRevision"]=revision,["originalSha256"]=ImportBytesHash(bytes),["archiveSha256"]=prepared.Archive.Sha256,["mapping"]=mapping.DeepClone(),["counts"]=counts?.DeepClone(),["customers"]=prepared.CustomerPlan.DeepClone(),["identityMap"]=prepared.IdentityMap.DeepClone(),["format"]=prepared.Format};
        string planHash=ImportHash(document);Guid operation=Guid.NewGuid();
        var receipt=new JsonObject{["kind"]="inventoryImportPlan",["requestId"]=request.ToString("D"),["planId"]=request.ToString("D"),["stageId"]=stageId.ToString("D"),["operationId"]=operation.ToString("D"),["systemhausRevision"]=revision,["originalSha256"]=ImportBytesHash(bytes),["planSha256"]=planHash,["format"]=prepared.Format,["counts"]=counts,["customers"]=prepared.CustomerPlan.DeepClone(),["identityMap"]=prepared.IdentityMap.DeepClone()};
        var envelope=new JsonObject{["kind"]="inventoryImportPlan",["version"]=1,["receipt"]=receipt.DeepClone(),["document"]=document,["archiveBase64"]=Convert.ToBase64String(prepared.Archive.Bytes)};
        await SaveImport(db,tx,actor,request,digest,operation,"inventory.import.preview",envelope,new JsonObject{["stageId"]=stageId.ToString("D"),["planId"]=request.ToString("D"),["originalSha256"]=ImportBytesHash(bytes),["planSha256"]=planHash,["counts"]=receipt["counts"]?.DeepClone(),["sourceRevision"]=revision},ct);
        await ImportAuthority(db,tx,actor,ct);await tx.CommitAsync(ct);return receipt;
    }
    private static JsonObject ImportCommitIntent(JsonElement input,Guid planId,bool confirmation)
    {
        var body=Object(input);DataKeys(body,confirmation?["planSha256","originalSha256","confirmation"]:["planId","planSha256","originalSha256"]);
        if(confirmation&&String(body,"confirmation")!="IMPORT NEW CUSTOMERS")throw new DomainError(422,"confirmation_required");
        if(!confirmation&&Id(body,"planId")!=planId)throw new DomainError(422,"request_invalid");
        string plan=String(body,"planSha256"),original=String(body,"originalSha256");
        if(new[]{plan,original}.Any(h=>h.Length!=64||h.Any(c=>c is not(>='0' and <='9')and not(>='a' and <='f'))))throw new DomainError(422,"import_hash_invalid");
        return new JsonObject{["planId"]=planId.ToString("D"),["planSha256"]=plan,["originalSha256"]=original};
    }
    public async Task<JsonObject> CommitInventoryImport(Actor actor,Guid planId,JsonElement input,long expected,Guid request,CancellationToken ct)
    {
        var intent=ImportCommitIntent(input,planId,true);string digest=ImportDigest(actor,"commit",expected,intent);
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        await PostgresStore.LockOperation(db,tx,actor,request,ct,allowReport:true);
        long revision=await DataHouseRevision(db,tx,actor,true,ct);await ImportAuthority(db,tx,actor,ct);
        if(await ReadImport(db,tx,actor,request,ct)is {} prior)
        {
            if(prior.Digest!=digest)throw new DomainError(409,"request_id_reused");
            if(String(prior.Value,"kind")=="inventoryImportCancelled")throw new DomainError(409,"operation_cancelled");
            var stored=ImportReceipt(prior.Value,request);await ImportAuthority(db,tx,actor,ct);await tx.CommitAsync(ct);return stored;
        }
        await OperationCancellation.EnsureNotCanceled(db,tx,actor,request,digest,ct);Revisions.Require(expected,revision);
        var plan=(await ReadImport(db,tx,actor,planId,ct))?.Value??throw new DomainError(404,"not_found");
        if(String(plan,"kind")!="inventoryImportPlan"||plan["document"] is not JsonObject doc)throw new DomainError(404,"not_found");
        if(ImportHash(doc)!=String(intent,"planSha256")||String(doc,"originalSha256")!=String(intent,"originalSha256")||Id(doc,"planId")!=planId||Id(doc,"actorId")!=actor.Id||Id(doc,"houseId")!=actor.HouseId)throw new DomainError(409,"import_plan_invalid");
        if(doc["expectedRevision"]!.GetValue<long>()!=expected)throw new DomainError(412,"revision_conflict");
        Guid stageId=Id(doc,"stageId");var stage=(await ReadImport(db,tx,actor,stageId,ct))?.Value??throw new DomainError(409,"import_original_invalid");
        if(String(stage,"kind")!="inventoryImportStage"||ImportBytesHash(ImportBytes(String(stage,"originalBase64")))!=String(intent,"originalSha256"))throw new DomainError(409,"import_original_invalid");
        var archive=ParseInventoryData(ImportBytes(String(plan,"archiveBase64")));
        if(archive.Sha256!=String(doc,"archiveSha256"))throw new DomainError(409,"import_plan_invalid");
        if(revision>=InventoryDataMaximumRevision)throw new DomainError(409,"inventory_revision_exhausted");
        await ValidateDataCatalog(db,tx,archive,ct);await InsertInventoryData(db,tx,actor,archive,ct);
        long next=checked(revision+1);await Exec(db,tx,"UPDATE systemhaus SET revision=@n WHERE id=@h",ct,("n",next),("h",actor.HouseId));
        Guid operation=Guid.NewGuid();var receipt=new JsonObject{["kind"]="inventoryImport",["requestId"]=request.ToString("D"),["operationId"]=operation.ToString("D"),["planId"]=planId.ToString("D"),["stageId"]=stageId.ToString("D"),["systemhausRevision"]=next,["counts"]=JsonSerializer.SerializeToNode(archive.Counts,Json),["customers"]=doc["customers"]!.DeepClone(),["originalSha256"]=String(intent,"originalSha256"),["planSha256"]=String(intent,"planSha256")};
        var envelope=new JsonObject{["kind"]="inventoryImport",["version"]=1,["receipt"]=receipt.DeepClone()};
        await SaveImport(db,tx,actor,request,digest,operation,"inventory.import.commit",envelope,new JsonObject{["stageId"]=stageId.ToString("D"),["planId"]=planId.ToString("D"),["originalSha256"]=String(intent,"originalSha256"),["planSha256"]=String(intent,"planSha256"),["counts"]=receipt["counts"]!.DeepClone(),["sourceRevision"]=revision,["systemhausRevision"]=next},ct);
        await ConsentIssuer.CommitRestoreAsync(async token=>{await RequireDocumentTransfer(db,tx,actor,archive,token);await ImportAuthority(db,tx,actor,token);},token=>tx.CommitAsync(token),ct);return receipt;
    }
    public async Task<object> InventoryImportOperation(Actor actor,Guid request,CancellationToken ct)
    {
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        await PostgresStore.LockOperation(db,tx,actor,request,ct,allowReport:true);await ImportAuthority(db,tx,actor,ct);
        var row=await ReadImport(db,tx,actor,request,ct);string state=row is null?"notRecorded":String(row.Value.Value,"kind")=="inventoryImportCancelled"?"cancelled":"committed";
        JsonObject? receipt=state=="committed"?ImportReceipt(row!.Value.Value,request):null;
        await ImportAuthority(db,tx,actor,ct);await tx.CommitAsync(ct);return new{state,requestId=request,operation=receipt};
    }
    public async Task<object> CancelInventoryImport(Actor actor,Guid request,JsonElement input,long expected,CancellationToken ct)
    {
        var body=Object(input);string step;JsonObject intent;
        if(body.ContainsKey("step"))
        {
            step=String(body,"step");
            string Hash(string field)
            {
                string hash=String(body,field);
                if(hash.Length!=64||hash.Any(c=>c is not(>='0' and <='9')and not(>='a' and <='f')))throw new DomainError(422,"import_hash_invalid");
                return hash;
            }
            if(step=="stage"){DataKeys(body,"step","originalSha256");intent=new JsonObject{["sha256"]=Hash("originalSha256")};}
            else if(step=="preview"){DataKeys(body,"step","stageId","mappingSha256");intent=new JsonObject{["stageId"]=Id(body,"stageId").ToString("D"),["mappingSha256"]=Hash("mappingSha256")};}
            else throw new DomainError(422,"request_invalid");
        }
        else{step="commit";intent=ImportCommitIntent(input,Id(body,"planId"),false);}
        string digest=ImportDigest(actor,step,expected,intent);
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        await PostgresStore.LockOperation(db,tx,actor,request,ct,allowReport:true);long revision=await DataHouseRevision(db,tx,actor,true,ct);await ImportAuthority(db,tx,actor,ct);
        var row=await ReadImport(db,tx,actor,request,ct);JsonObject? receipt=null;string state;
        if(row is {} prior)
        {if(prior.Digest!=digest)throw new DomainError(409,"request_id_reused");state=String(prior.Value,"kind")=="inventoryImportCancelled"?"cancelled":"committed";if(state=="committed")receipt=ImportReceipt(prior.Value,request);}
        else
        {
            await OperationCancellation.EnsureNotCanceled(db,tx,actor,request,digest,ct);state="cancelled";Guid operation=Guid.NewGuid();
            var envelope=new JsonObject{["kind"]="inventoryImportCancelled",["version"]=1,["requestId"]=request.ToString("D")};
            await SaveImport(db,tx,actor,request,digest,operation,"inventory.import.cancel",envelope,new JsonObject{["step"]=step,["intent"]=intent.DeepClone(),["expectedRevision"]=expected,["systemhausRevision"]=revision},ct);
        }
        await ImportAuthority(db,tx,actor,ct);await tx.CommitAsync(ct);return new{state,requestId=request,operation=receipt};
    }
    public async Task<byte[]> ReadInventoryImportOriginal(Actor actor,Guid stageId,CancellationToken ct)
    {
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);await ImportAuthority(db,tx,actor,ct);
        var stage=(await ReadImport(db,tx,actor,stageId,ct))?.Value??throw new DomainError(404,"not_found");
        if(String(stage,"kind")!="inventoryImportStage")throw new DomainError(404,"not_found");
        var receipt=ImportReceipt(stage,stageId);var bytes=ImportBytes(String(stage,"originalBase64"));
        if(ImportBytesHash(bytes)!=String(receipt,"originalSha256"))throw new DomainError(409,"import_original_invalid");
        await ImportAuthority(db,tx,actor,ct);await tx.CommitAsync(ct);return bytes;
    }
}
