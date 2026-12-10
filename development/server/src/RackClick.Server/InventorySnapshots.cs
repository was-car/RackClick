using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using static RackClick.Server.InventoryJson;

namespace RackClick.Server;

/// <summary>Immutable actor-owned SQL inventory snapshots and append-only retirement metadata.</summary>
public sealed partial class InventoryStore
{
    private static string SnapshotDigest(Actor actor,Guid customer,string action,long expected,JsonObject intent)=>
        ImportDigest(actor,"snapshot."+action,expected,new JsonObject{["customerId"]=customer.ToString("D"),["intent"]=intent.DeepClone()});
    private static async Task<JsonObject?> ReadInventorySnapshotOperation(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,Guid request,string? digest,CancellationToken ct)
    {
        await using var q=Cmd(db,tx,"SELECT request_hash,result_json::text FROM operation WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@r",("h",actor.HouseId),("a",actor.Id),("r",request));
        await using var rows=await q.ExecuteReaderAsync(ct);if(!await rows.ReadAsync(ct))return null;
        if(digest is not null&&rows.GetString(0)!=digest)throw new DomainError(409,"request_id_reused");
        var value=JsonNode.Parse(rows.GetString(1)) as JsonObject;
        if(value is null||value["kind"] is not JsonValue kind||!kind.TryGetValue<string>(out string? text)||text is not ("inventorySnapshot" or "inventorySnapshotRetirement")||
            value["customerId"]?.GetValue<string>()!=customer.ToString("D")||value["requestId"]?.GetValue<string>()!=request.ToString("D"))throw new DomainError(404,"not_found");
        return SnapshotReceipt(value,customer,request);
    }
    private static JsonObject SnapshotReceipt(JsonObject value,Guid customer,Guid request)
    {
        if(Id(value,"customerId")!=customer||Id(value,"requestId")!=request)throw new DomainError(404,"not_found");
        string kind=String(value,"kind");
        string[] fields=kind switch
        {
            "inventorySnapshot"=>["kind","customerId","revision","requestId","operationId","label","createdAt","archive","retired"],
            "inventorySnapshotRetirement"=>["kind","customerId","requestId","snapshotRequestId","operationId","retired"],
            _=>throw new DomainError(404,"not_found")
        };
        if(fields.Any(field=>!value.ContainsKey(field)))throw new DomainError(404,"not_found");
        if(kind=="inventorySnapshot")
        {
            var archive=value["archive"] as JsonObject??throw new DomainError(404,"not_found");
            var validation=new JsonObject{["kind"]="inventoryExport",["customerId"]=customer.ToString("D"),["revision"]=value["revision"]!.DeepClone(),["requestId"]=request.ToString("D"),["operationId"]=value["operationId"]!.DeepClone(),["archive"]=archive.DeepClone()};
            var exported=StoredInventoryJsonExport(validation.ToJsonString(),customer,request);
            byte[] bytes=ImportBytes(exported.Archive.ContentBase64);
            if(bytes.Length!=exported.Archive.ByteLength||ImportBytesHash(bytes)!=exported.Archive.Sha256)throw new DomainError(409,"snapshot_archive_invalid");
            // Validate native scope and every row, including topology, without restoring a historical revision.
            var original=ImportObject(bytes);var parsed=ImportNativeArchive(original,ImportFormat(original));
            if(Id(original,"customerId")!=customer||DataRevision(original)!=exported.Revision||parsed.Counts.Customers!=1)throw new DomainError(409,"snapshot_archive_invalid");
        }
        return new JsonObject(fields.Select(field=>KeyValuePair.Create(field,value[field]?.DeepClone())));
    }
    private static async Task<bool> InventorySnapshotRetired(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,Guid snapshot,CancellationToken ct)
    {
        await using var command=Cmd(db,tx,"SELECT EXISTS(SELECT 1 FROM operation WHERE systemhaus_id=@h AND actor_id=@a AND result_json->>'kind'='inventorySnapshotRetirement' AND result_json->>'customerId'=@c AND result_json->>'snapshotRequestId'=@s)",("h",actor.HouseId),("a",actor.Id),("c",customer.ToString("D")),("s",snapshot.ToString("D")));
        return await command.ExecuteScalarAsync(ct)is true;
    }
    private static JsonObject ValidatedInventorySnapshotListItem(JsonObject item)
    {
        try
        {
            DataKeys(item,"requestId","operationId","label","createdAt","revision","sha256","byteLength","retired");
            foreach(string field in new[]{"requestId","operationId"})
                if(String(item,field)!=Id(item,field).ToString("D"))throw new DomainError(404,"not_found");
            string label=String(item,"label");if(Names.Validate(label,200)!=label)throw new DomainError(404,"not_found");
            if(!DateTimeOffset.TryParse(String(item,"createdAt"),CultureInfo.InvariantCulture,DateTimeStyles.None,out var created)||created.Offset!=TimeSpan.Zero)
                throw new DomainError(404,"not_found");
            _=DataRevision(item);_=ClientImportHashField(item,"sha256");_=Integer(item,"byteLength",1,InventoryJsonMaximumBytes);
            if(item["retired"] is not JsonValue retired||!retired.TryGetValue<bool>(out _))throw new DomainError(404,"not_found");
            return item;
        }
        catch(Exception error)when(error is DomainError or InvalidOperationException or FormatException or OverflowException or ArgumentException)
        {throw new DomainError(404,"not_found");}
    }
    public async Task<JsonObject> CreateInventorySnapshot(Actor actor,Guid customer,JsonElement input,long expected,Guid request,CancellationToken ct)
    {
        if(request==Guid.Empty)throw new DomainError(422,"request_id_invalid");var body=Object(input);DataKeys(body,"label");string label=Names.Validate(String(body,"label"),200);
        string digest=SnapshotDigest(actor,customer,"create",expected,new JsonObject{["label"]=label});
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        try
        {
            await ClientInventoryAdmission(db,tx,ct);await PostgresStore.LockOperation(db,tx,actor,request,ct,allowReport:true);await RequireRead(db,tx,actor,customer,ct);
            long revision=await RevisionForInventoryJsonExport(db,tx,actor,customer,ct);await RequireReportAuthorization(db,tx,actor,customer,ct);
            if(await ReadInventorySnapshotOperation(db,tx,actor,customer,request,digest,ct)is {} prior)
            {
                if(String(prior,"kind")!="inventorySnapshot")throw new DomainError(409,"request_id_reused");
                prior["retired"]=await InventorySnapshotRetired(db,tx,actor,customer,request,ct);
                await RequireReportAuthorization(db,tx,actor,customer,ct);await tx.CommitAsync(ct);return prior;
            }
            await OperationCancellation.EnsureNotCanceled(db,tx,actor,request,digest,ct);Revisions.Require(expected,revision);
            var profile=await CustomerDocumentProfile.ReadStored(db,tx,actor.HouseId,customer,ct);
            byte[] bytes=BuildInventoryJson(customer,revision,await Snapshot(db,tx,actor,customer,ct),out int rows,profile);
            string format="RackClickInventory-v"+JsonNode.Parse(bytes)!["formatVersion"]!.GetValue<int>();
            var artifact=new InventoryJsonArchive(format,"customer",InventoryJsonFilename(customer,revision),InventoryJsonContentType,"utf-8",rows,bytes.Length,Convert.ToHexStringLower(SHA256.HashData(bytes)),Convert.ToBase64String(bytes));
            Guid operation=Guid.NewGuid();var receipt=new JsonObject{["kind"]="inventorySnapshot",["customerId"]=customer.ToString("D"),["revision"]=revision,["requestId"]=request.ToString("D"),["operationId"]=operation.ToString("D"),["label"]=label,["createdAt"]=DateTimeOffset.UtcNow.ToString("O",CultureInfo.InvariantCulture),["archive"]=JsonSerializer.SerializeToNode(artifact,Json),["retired"]=false};
            await SaveClientInventoryOperation(db,tx,actor,customer,request,digest,operation,"inventory.snapshot.create",receipt,new JsonObject{["customerId"]=customer.ToString("D"),["sourceRevision"]=revision,["label"]=label,["format"]=format,["rowCount"]=rows,["byteLength"]=bytes.Length,["sha256"]=artifact.Sha256},ct);
            await RequireReportAuthorization(db,tx,actor,customer,ct);await tx.CommitAsync(ct);return receipt;
        }
        catch(PostgresException error)when(error.SqlState is "23503" or "23505" or "23514"){throw new DomainError(409,"snapshot_conflict");}
    }
    public async Task<object> ListInventorySnapshots(Actor actor,Guid customer,int offset,int limit,CancellationToken ct)
    {
        if(offset<0||limit is <1 or >20)throw new DomainError(422,"request_invalid");
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        await RequireRead(db,tx,actor,customer,ct);_=await RevisionForInventoryJsonExport(db,tx,actor,customer,ct);await RequireReportAuthorization(db,tx,actor,customer,ct);
        int total=0;bool haveTotal=false;var items=new List<JsonObject>();
        // One statement snapshot covers the total, page and retirement flags. ReadCommitted is
        // retained so the final authority checks can observe revocations after this statement.
        // Project metadata inside PostgreSQL; original bytes never cross this list boundary.
        const string pageSql="""
            WITH owned AS MATERIALIZED (
                SELECT o.request_id,o.result_json->>'operationId' AS operation_id,
                    o.result_json->>'label' AS label,o.result_json->>'createdAt' AS created_at,
                    (o.result_json->'revision')::text AS revision_json,
                    o.result_json->'archive'->>'sha256' AS sha256,
                    (o.result_json->'archive'->'byteLength')::text AS byte_length_json
                FROM operation o WHERE o.systemhaus_id=@h AND o.actor_id=@a
                    AND o.result_json->>'kind'='inventorySnapshot' AND o.result_json->>'customerId'=@c
            ), totals AS (SELECT count(*) AS total FROM owned), page AS (
                SELECT o.*,EXISTS(SELECT 1 FROM operation r WHERE r.systemhaus_id=@h AND r.actor_id=@a
                    AND r.result_json->>'kind'='inventorySnapshotRetirement' AND r.result_json->>'customerId'=@c
                    AND r.result_json->>'snapshotRequestId'=o.request_id::text) AS retired
                FROM owned o ORDER BY o.created_at DESC,o.request_id DESC OFFSET @offset LIMIT @limit
            )
            SELECT totals.total,page.request_id,page.operation_id,page.label,page.created_at,
                page.revision_json,page.sha256,page.byte_length_json,page.retired
            FROM totals LEFT JOIN page ON TRUE ORDER BY page.created_at DESC,page.request_id DESC
            """;
        await using(var q=Cmd(db,tx,pageSql,("h",actor.HouseId),("a",actor.Id),("c",customer.ToString("D")),("offset",offset),("limit",limit)))
        await using(var rows=await q.ExecuteReaderAsync(ct))
            while(await rows.ReadAsync(ct))
            {
                long count=rows.GetInt64(0);if(count is <0 or >int.MaxValue)throw new DomainError(422,"report_too_large");
                if(haveTotal&&total!=count)throw new DomainError(409,"snapshot_list_invalid");total=(int)count;haveTotal=true;
                if(rows.IsDBNull(1))continue; // totals still returns one row for an empty/out-of-range page.
                JsonNode? TextCell(int column)=>rows.IsDBNull(column)?null:JsonValue.Create(rows.GetString(column));
                JsonNode? JsonCell(int column)=>rows.IsDBNull(column)?null:JsonNode.Parse(rows.GetString(column));
                items.Add(ValidatedInventorySnapshotListItem(new JsonObject{["requestId"]=rows.GetGuid(1).ToString("D"),["operationId"]=TextCell(2),["label"]=TextCell(3),["createdAt"]=TextCell(4),["revision"]=JsonCell(5),["sha256"]=TextCell(6),["byteLength"]=JsonCell(7),["retired"]=rows.GetBoolean(8)}));
            }
        if(!haveTotal||items.Count!=(offset>=total?0:Math.Min(limit,total-offset)))throw new DomainError(409,"snapshot_list_invalid");
        await RequireReportAuthorization(db,tx,actor,customer,ct);await tx.CommitAsync(ct);
        int? nextOffset=(long)offset+items.Count<total?checked(offset+items.Count):null;
        return new{customerId=customer,offset,limit,total,nextOffset,items};
    }
    public async Task<object> InventorySnapshotOperation(Actor actor,Guid customer,Guid request,CancellationToken ct)
    {
        if(request==Guid.Empty)throw new DomainError(422,"request_id_invalid");
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        await PostgresStore.LockOperation(db,tx,actor,request,ct,allowReport:true);await RequireRead(db,tx,actor,customer,ct);_=await RevisionForInventoryJsonExport(db,tx,actor,customer,ct);await RequireReportAuthorization(db,tx,actor,customer,ct);
        var receipt=await ReadInventorySnapshotOperation(db,tx,actor,customer,request,null,ct);
        if(receipt is not null&&String(receipt,"kind")=="inventorySnapshot")receipt["retired"]=await InventorySnapshotRetired(db,tx,actor,customer,request,ct);
        await RequireReportAuthorization(db,tx,actor,customer,ct);await tx.CommitAsync(ct);return new{state=receipt is null?"notRecorded":"committed",customerId=customer,requestId=request,operation=receipt};
    }
    public async Task<JsonObject> RetireInventorySnapshot(Actor actor,Guid customer,Guid snapshotRequest,JsonElement input,long expected,Guid request,CancellationToken ct)
    {
        if(request==Guid.Empty||snapshotRequest==Guid.Empty)throw new DomainError(422,"request_id_invalid");var body=Object(input);DataKeys(body,"confirmation");if(String(body,"confirmation")!="RETIRE SNAPSHOT")throw new DomainError(422,"confirmation_required");
        string digest=SnapshotDigest(actor,customer,"retire",expected,new JsonObject{["snapshotRequestId"]=snapshotRequest.ToString("D")});
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        await ClientInventoryAdmission(db,tx,ct);await PostgresStore.LockOperation(db,tx,actor,request,ct,allowReport:true);await RequireRead(db,tx,actor,customer,ct);
        long revision=await RevisionForInventoryJsonExport(db,tx,actor,customer,ct);await RequireReportAuthorization(db,tx,actor,customer,ct);
        if(await ReadInventorySnapshotOperation(db,tx,actor,customer,request,digest,ct)is {} prior)
        {if(String(prior,"kind")!="inventorySnapshotRetirement")throw new DomainError(409,"request_id_reused");await RequireReportAuthorization(db,tx,actor,customer,ct);await tx.CommitAsync(ct);return prior;}
        await OperationCancellation.EnsureNotCanceled(db,tx,actor,request,digest,ct);Revisions.Require(expected,revision);
        var snapshot=await ReadInventorySnapshotOperation(db,tx,actor,customer,snapshotRequest,null,ct)??throw new DomainError(404,"not_found");
        if(String(snapshot,"kind")!="inventorySnapshot")throw new DomainError(404,"not_found");
        Guid operation=Guid.NewGuid();var receipt=new JsonObject{["kind"]="inventorySnapshotRetirement",["customerId"]=customer.ToString("D"),["requestId"]=request.ToString("D"),["snapshotRequestId"]=snapshotRequest.ToString("D"),["operationId"]=operation.ToString("D"),["retired"]=true};
        await SaveClientInventoryOperation(db,tx,actor,customer,request,digest,operation,"inventory.snapshot.retire",receipt,new JsonObject{["customerId"]=customer.ToString("D"),["snapshotRequestId"]=snapshotRequest.ToString("D"),["sourceRevision"]=snapshot["revision"]!.DeepClone(),["sha256"]=snapshot["archive"]!["sha256"]!.DeepClone(),["retired"]=true},ct);
        await RequireReportAuthorization(db,tx,actor,customer,ct);await tx.CommitAsync(ct);return receipt;
    }
}
