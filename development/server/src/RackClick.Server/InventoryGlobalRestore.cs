using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using static RackClick.Server.InventoryJson;

namespace RackClick.Server;

/// <summary>Actor-owned global inventory replacement plans, immutable native rescues and atomic commits.</summary>
public sealed partial class InventoryStore
{
    private static readonly string[] GlobalRestoreKinds=["inventoryGlobalRestorePlan","inventoryGlobalRestore","inventoryGlobalRestoreCancelled"];
    private static readonly string[] GlobalRestoreCapabilities=[Capabilities.HouseManage,Capabilities.SecurityManage,Capabilities.CustomerCreate,Capabilities.InventoryRead,Capabilities.InventoryEdit,Capabilities.InventoryDelete,Capabilities.ReportsExport];
    private static readonly string[] GlobalPlanFields=["kind","requestId","planId","operationId","systemhausRevision","archiveSha256","planSha256","incomingCounts","currentCounts","resultCounts","impact","rescue"];
    private static readonly string[] GlobalResultFields=["kind","requestId","operationId","planId","systemhausRevision","archiveSha256","planSha256","rescue","counts","customers"];
    private sealed record GlobalRestorePlan(ParsedInventoryData Incoming,ParsedInventoryData Rescue,InventoryDataArchive RescueArchive,JsonObject Document,JsonObject Receipt);

    private static async Task GlobalRestorePreauthorize(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,CancellationToken ct)
    {
        // Can checks current active actor and global grants without retaining actor/session row locks.
        // House and the complete ordered customer vector must precede those row locks.
        foreach(string capability in GlobalRestoreCapabilities)
            if(!await PostgresStore.Can(db,tx,actor,null,capability,ct))throw new DomainError(403,"forbidden");
    }
    private static async Task GlobalRestoreAuthority(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,CancellationToken ct)
    {
        await PostgresStore.RequireCurrentSession(db,tx,actor,ct);
        await GlobalRestorePreauthorize(db,tx,actor,ct);
        await PostgresStore.RequireCurrentSession(db,tx,actor,ct);
    }
    private static async Task<List<(Guid Id,string Name,long Revision)>> GlobalRestoreCustomers(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,bool writing,CancellationToken ct)
    {
        await using var q=Cmd(db,tx,"SELECT id,name,revision FROM customer WHERE systemhaus_id=@h ORDER BY id "+(writing?"FOR UPDATE":"FOR SHARE"),("h",actor.HouseId));
        await using var rows=await q.ExecuteReaderAsync(ct);var result=new List<(Guid,string,long)>();
        while(await rows.ReadAsync(ct))
        {
            result.Add((rows.GetGuid(0),rows.GetString(1),rows.GetInt64(2)));
        }
        return result;
    }
    private static JsonObject GlobalCounts(InventoryDataCounts counts)=>JsonSerializer.SerializeToNode(counts,Json)!.AsObject();
    private static JsonObject GlobalCustomerCounts(JsonNode? customer)
    {
        var counts=new JsonObject{["customers"]=customer is null?0:1};
        foreach(string collection in DataCollections)counts[collection]=customer?["inventory"]?[collection]?.AsArray().Count??0;
        return counts;
    }
    private static JsonArray GlobalVector(IEnumerable<(Guid Id,string Name,long Revision)> customers)=>new(customers.Select(c=>(JsonNode)new JsonObject{["customerId"]=c.Id.ToString("D"),["revision"]=c.Revision}).ToArray());
    private static List<(Guid Id,string Name,long Revision)> GlobalArchiveCustomers(ParsedInventoryData archive)=>archive.Customers.Select(c=>{var row=c!.AsObject();return(Id:Id(row,"id"),Name:String(row,"name"),Revision:DataRevision(row));}).OrderBy(c=>c.Id.ToString("D"),StringComparer.Ordinal).ToList();
    private static JsonObject GlobalRescueMetadata(InventoryDataArchive archive)=>new()
    {
        ["format"]=archive.Format,["filename"]=archive.Filename,["contentType"]=archive.ContentType,["encoding"]=archive.Encoding,["byteLength"]=archive.ByteLength,["sha256"]=archive.Sha256
    };
    private static InventoryDataArchive GlobalArchiveArtifact(ParsedInventoryData archive,Guid operation)=>new(DataArchiveFormat(archive),$"rackclick-inventory-backup-{operation:D}.json","application/json; charset=utf-8","utf-8",archive.Bytes.Length,archive.Sha256,Convert.ToBase64String(archive.Bytes));
    private static JsonArray GlobalImpact(ParsedInventoryData rescue,ParsedInventoryData incoming)
    {
        var before=rescue.Customers.ToDictionary(n=>Id(n!.AsObject(),"id"));var after=incoming.Customers.ToDictionary(n=>Id(n!.AsObject(),"id"));
        var ids=before.Keys.Union(after.Keys).OrderBy(id=>id.ToString("D"),StringComparer.Ordinal).ToArray();
        if(ids.Length>500)throw new DomainError(422,"inventory_archive_too_large");
        // The final inventory must remain portable through the same native parser, including empty retained customers.
        long finalRows=(long)ids.Length+incoming.Counts.Sites+incoming.Counts.Buildings+incoming.Counts.Rooms+incoming.Counts.Racks+incoming.Counts.Devices+incoming.Counts.PortGroups+incoming.Counts.Ports+incoming.Counts.Connections;
        if(finalRows>InventoryDataMaximumRows)throw new DomainError(422,"inventory_archive_too_large");
        var customerIds=ids.ToHashSet();
        if(incoming.Customers.Any(c=>DataCollections.Any(collection=>c!["inventory"]![collection]!.AsArray().Any(row=>customerIds.Contains(Id(row!.AsObject(),"id"))))))throw new DomainError(409,"inventory_global_restore_conflict");
        var result=new JsonArray();
        foreach(Guid id in ids)
        {
            var old=before.GetValueOrDefault(id);var next=after.GetValueOrDefault(id);long? revision=old is null?null:DataRevision(old.AsObject());
            if(revision>=InventoryDataMaximumRevision)throw new DomainError(409,"inventory_revision_exhausted");
            result.Add(new JsonObject{["customerId"]=id.ToString("D"),["disposition"]=old is null?"create":next is null?"empty":"replace",["nameBefore"]=old?["name"]?.DeepClone(),["nameAfter"]=(next??old)!["name"]!.DeepClone(),["revisionBefore"]=revision,["revisionAfter"]=revision is null?1:checked(revision.Value+1),["beforeCounts"]=GlobalCustomerCounts(old),["incomingCounts"]=GlobalCustomerCounts(next)});
            if(next?["documentProfile"] is not null)result[^1]!["writesDocumentProfile"]=true;
        }
        return result;
    }
    private static JsonObject GlobalResultCounts(ParsedInventoryData incoming,int customers)
    {var result=GlobalCounts(incoming.Counts);result["customers"]=customers;return result;}

    // At preview, incoming SQL timestamps/numerics/optional columns can still normalize.
    // The projected customer envelope and its effective profile are already exact.
    // Omitting inventory rows here gives a guaranteed lower bound, including when
    // a large old rack or document profile will be replaced and must not be counted.
    private static void CheckGlobalDocumentCapacity(ParsedInventoryData rescue,ParsedInventoryData incoming,JsonArray impact,int limit)
    {
        var old=rescue.Customers.ToDictionary(n=>Id(n!.AsObject(),"id"));
        var next=incoming.Customers.ToDictionary(n=>Id(n!.AsObject(),"id"));
        var empty=new JsonObject(DataCollections.Select(c=>KeyValuePair.Create(c,(JsonNode?)new JsonArray())));
        bool topology=incoming.Customers.Any(c=>c!["inventory"]!["devices"]!.AsArray().Any(d=>d!["properties"]!.AsObject().ContainsKey(InternalTopologyKey)));
        bool profiles=false;
        long bytes=Math.Max(0,impact.Count-1);
        foreach(var item in impact)
        {
            var change=item!.AsObject();Guid id=Id(change,"customerId");
            var row=new JsonObject{["id"]=id.ToString("D"),["name"]=String(change,"nameAfter"),["revision"]=change["revisionAfter"]!.DeepClone(),["inventory"]=empty.DeepClone()};
            var profile=next.GetValueOrDefault(id)?["documentProfile"]??old.GetValueOrDefault(id)?["documentProfile"];
            if(profile is not null){row["documentProfile"]=profile.DeepClone();profiles=true;}
            bytes+=JsonSerializer.SerializeToUtf8Bytes(row,Json).Length;
            if(bytes>limit)throw new DomainError(422,"inventory_archive_too_large");
        }
        if(bytes+SerializePortableArchive([],topology,profiles,DateTimeOffset.UtcNow.ToString("O")).Length>limit)throw new DomainError(422,"inventory_archive_too_large");
    }
    private static JsonObject GlobalPlanReceipt(JsonObject document)=>new()
    {
        ["kind"]="inventoryGlobalRestorePlan",["requestId"]=document["planId"]!.DeepClone(),["planId"]=document["planId"]!.DeepClone(),["operationId"]=document["operationId"]!.DeepClone(),["systemhausRevision"]=document["expectedRevision"]!.DeepClone(),["archiveSha256"]=document["archiveSha256"]!.DeepClone(),["planSha256"]=ImportHash(document),["incomingCounts"]=document["incomingCounts"]!.DeepClone(),["currentCounts"]=document["currentCounts"]!.DeepClone(),["resultCounts"]=document["resultCounts"]!.DeepClone(),["impact"]=document["impact"]!.DeepClone(),["rescue"]=document["rescue"]!.DeepClone()
    };
    private static JsonObject GlobalCommitReceipt(GlobalRestorePlan plan,Guid request,Guid operation)=>new()
    {
        ["kind"]="inventoryGlobalRestore",["requestId"]=request.ToString("D"),["operationId"]=operation.ToString("D"),["planId"]=plan.Receipt["planId"]!.DeepClone(),["systemhausRevision"]=checked(plan.Document["expectedRevision"]!.GetValue<long>()+1),["archiveSha256"]=plan.Receipt["archiveSha256"]!.DeepClone(),["planSha256"]=plan.Receipt["planSha256"]!.DeepClone(),["rescue"]=plan.Receipt["rescue"]!.DeepClone(),["counts"]=plan.Receipt["resultCounts"]!.DeepClone(),["customers"]=new JsonArray(plan.Receipt["impact"]!.AsArray().Select(c=>(JsonNode)new JsonObject{["customerId"]=c!["customerId"]!.DeepClone(),["revision"]=c["revisionAfter"]!.DeepClone(),["disposition"]=c["disposition"]!.DeepClone()}).ToArray())
    };
    private static JsonObject GlobalProject(JsonObject receipt,string[] fields)
    {
        if(fields.Any(key=>!receipt.ContainsKey(key)))throw new DomainError(409,"inventory_global_restore_plan_invalid");
        return new JsonObject(fields.Select(key=>KeyValuePair.Create(key,receipt[key]?.DeepClone())));
    }
    private static async Task<(string Digest,JsonObject Value)?> ReadGlobalRestore(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid request,CancellationToken ct)
    {
        await using var q=Cmd(db,tx,"SELECT request_hash,result_json::text FROM operation WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@r",("h",actor.HouseId),("a",actor.Id),("r",request));
        await using var rows=await q.ExecuteReaderAsync(ct);if(!await rows.ReadAsync(ct))return null;
        try
        {
            var value=JsonNode.Parse(rows.GetString(1)) as JsonObject;
            if(value is null||value["kind"] is not JsonValue kind||!kind.TryGetValue<string>(out string? text)||!GlobalRestoreKinds.Contains(text)||value["version"]?.GetValue<int>()!=1)throw new DomainError(404,"not_found");
            return(rows.GetString(0),value);
        }
        catch(Exception error)when(error is JsonException or InvalidOperationException or ArgumentException or FormatException){throw new DomainError(404,"not_found");}
    }
    private static GlobalRestorePlan ValidateGlobalPlan(JsonObject envelope,Actor actor,Guid planId)
    {
        try
        {
            if(String(envelope,"kind")!="inventoryGlobalRestorePlan"||envelope["document"] is not JsonObject doc||envelope["receipt"] is not JsonObject receipt)throw new DomainError(409,"inventory_global_restore_plan_invalid");
            DataKeys(doc,"version","houseId","actorId","planId","operationId","expectedRevision","archiveSha256","incomingCounts","currentCounts","resultCounts","currentVector","impact","rescue");
            if(doc.Any(field=>field.Value is null))throw new DomainError(409,"inventory_global_restore_plan_invalid");
            long expected=doc["expectedRevision"]!.GetValue<long>();Guid operation=Id(doc,"operationId");
            if(doc["version"]!.GetValue<int>()!=1||Id(doc,"houseId")!=actor.HouseId||Id(doc,"actorId")!=actor.Id||Id(doc,"planId")!=planId||expected is <1 or >=InventoryDataMaximumRevision)throw new DomainError(409,"inventory_global_restore_plan_invalid");
            var incoming=DecodeInventoryData(String(envelope,"archiveBase64"));var rescue=DecodeInventoryData(String(envelope,"rescueBase64"));var artifact=GlobalArchiveArtifact(rescue,operation);
            var impact=GlobalImpact(rescue,incoming);var expectedReceipt=GlobalPlanReceipt(doc);
            if(incoming.Sha256!=String(doc,"archiveSha256")||!JsonNode.DeepEquals(doc["incomingCounts"],GlobalCounts(incoming.Counts))||!JsonNode.DeepEquals(doc["currentCounts"],GlobalCounts(rescue.Counts))||!JsonNode.DeepEquals(doc["resultCounts"],GlobalResultCounts(incoming,impact.Count))||!JsonNode.DeepEquals(doc["currentVector"],GlobalVector(GlobalArchiveCustomers(rescue)))||!JsonNode.DeepEquals(doc["impact"],impact)||!JsonNode.DeepEquals(doc["rescue"],GlobalRescueMetadata(artifact))||!JsonNode.DeepEquals(GlobalProject(receipt,GlobalPlanFields),expectedReceipt))throw new DomainError(409,"inventory_global_restore_plan_invalid");
            return new(incoming,rescue,artifact,doc,expectedReceipt);
        }
        catch(Exception error)when(error is JsonException or InvalidOperationException or ArgumentException or FormatException or OverflowException or DomainError){throw new DomainError(409,"inventory_global_restore_plan_invalid");}
    }
    private static void ValidateGlobalFence(JsonObject envelope,Actor actor,Guid request)
    {
        try
        {
            if(String(envelope,"kind")!="inventoryGlobalRestoreCancelled"||Id(envelope,"requestId")!=request||Id(envelope,"actorId")!=actor.Id||Id(envelope,"houseId")!=actor.HouseId||Id(envelope,"operationId")==Guid.Empty)throw new DomainError(404,"not_found");
        }
        catch(Exception error)when(error is JsonException or InvalidOperationException or ArgumentException or DomainError){throw new DomainError(404,"not_found");}
    }
    private static async Task<JsonObject> GlobalPublicReceipt(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid request,JsonObject envelope,CancellationToken ct)
    {
        if(String(envelope,"kind")=="inventoryGlobalRestorePlan")return ValidateGlobalPlan(envelope,actor,request).Receipt;
        try
        {
            if(String(envelope,"kind")!="inventoryGlobalRestore"||envelope["receipt"] is not JsonObject receipt||envelope["document"] is not JsonObject doc)throw new DomainError(409,"inventory_global_restore_plan_invalid");
            DataKeys(doc,"houseId","actorId","requestId","operationId","planId","receiptSha256");Guid planId=Id(doc,"planId"),operation=Id(doc,"operationId");
            if(Id(doc,"houseId")!=actor.HouseId||Id(doc,"actorId")!=actor.Id||Id(doc,"requestId")!=request)throw new DomainError(409,"inventory_global_restore_plan_invalid");
            var plan=ValidateGlobalPlan((await ReadGlobalRestore(db,tx,actor,planId,ct))?.Value??throw new DomainError(404,"not_found"),actor,planId);
            var expected=GlobalCommitReceipt(plan,request,operation);
            if(operation==Id(plan.Document,"operationId")||ImportHash(expected)!=String(doc,"receiptSha256")||!JsonNode.DeepEquals(expected,GlobalProject(receipt,GlobalResultFields)))throw new DomainError(409,"inventory_global_restore_plan_invalid");
            return expected;
        }
        catch(Exception error)when(error is JsonException or InvalidOperationException or ArgumentException or FormatException or OverflowException or DomainError){throw new DomainError(409,"inventory_global_restore_plan_invalid");}
    }
    private static JsonObject GlobalPreviewIntent(string hash)=>new(){["archiveSha256"]=hash};
    private static JsonObject GlobalCommitIntent(Guid planId,JsonObject body)=>new(){["planId"]=planId.ToString("D"),["planSha256"]=ClientImportHashField(body,"planSha256"),["archiveSha256"]=ClientImportHashField(body,"archiveSha256"),["rescueSha256"]=ClientImportHashField(body,"rescueSha256")};
    private static string GlobalDigest(Actor actor,string step,long expected,JsonObject intent)=>ImportDigest(actor,"inventory.global.restore."+step,expected,intent);
    private static async Task CheckGlobalCollisions(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,ParsedInventoryData archive,CancellationToken ct)
    {
        foreach(var item in ClientImportTables.Prepend((Collection:"customers",Table:"customer")))
        {
            Guid[] ids=item.Table=="customer"?archive.Customers.Select(c=>Id(c!.AsObject(),"id")).ToArray():archive.Customers.SelectMany(c=>c!["inventory"]![item.Collection]!.AsArray()).Select(row=>Id(row!.AsObject(),"id")).ToArray();
            if(ids.Length==0)continue;
            await using var q=Cmd(db,tx,$"SELECT EXISTS(SELECT 1 FROM {item.Table} WHERE id=ANY(@ids) AND systemhaus_id<>@h)",("ids",ids),("h",actor.HouseId));
            if(await q.ExecuteScalarAsync(ct)is true)throw new DomainError(409,"inventory_global_restore_conflict");
        }
    }

    public async Task<JsonObject> PreviewGlobalInventoryRestore(Actor actor,JsonElement input,long expected,Guid request,CancellationToken ct)
    {
        if(request==Guid.Empty)throw new DomainError(422,"request_id_invalid");
        var body=Object(input);DataKeys(body,"contentBase64","archiveSha256");var incoming=DecodeInventoryData(String(body,"contentBase64"));string hash=ClientImportHashField(body,"archiveSha256");
        if(hash!=incoming.Sha256)throw new DomainError(422,"inventory_archive_hash_mismatch");string digest=GlobalDigest(actor,"preview",expected,GlobalPreviewIntent(hash));
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        await GlobalRestorePreauthorize(db,tx,actor,ct);await ClientInventoryAdmission(db,tx,ct);await PostgresStore.LockOperation(db,tx,actor,request,ct,allowReport:true);await GlobalRestorePreauthorize(db,tx,actor,ct);
        long revision=await DataHouseRevision(db,tx,actor,true,ct);var customers=await GlobalRestoreCustomers(db,tx,actor,false,ct);await GlobalRestoreAuthority(db,tx,actor,ct);
        if(await ReadGlobalRestore(db,tx,actor,request,ct)is {} prior)
        {
            if(prior.Digest!=digest)throw new DomainError(409,"request_id_reused");if(String(prior.Value,"kind")=="inventoryGlobalRestoreCancelled"){ValidateGlobalFence(prior.Value,actor,request);throw new DomainError(409,"operation_cancelled");}
            var stored=await GlobalPublicReceipt(db,tx,actor,request,prior.Value,ct);await GlobalRestoreAuthority(db,tx,actor,ct);await tx.CommitAsync(ct);return stored;
        }
        await OperationCancellation.EnsureNotCanceled(db,tx,actor,request,digest,ct);Revisions.Require(expected,revision);
        if(customers.Count>500)throw new DomainError(422,"inventory_archive_too_large");
        if(revision>=InventoryDataMaximumRevision)throw new DomainError(409,"inventory_revision_exhausted");
        await RequireDocumentTransfer(db,tx,actor,incoming,ct);
        await ValidateDataCatalog(db,tx,incoming,ct);await CheckGlobalCollisions(db,tx,actor,incoming,ct);Guid operation=Guid.NewGuid();var backup=await BuildInventoryDataBackup(db,tx,actor,customers,operation,ct,ProfileTargets(incoming));var impact=GlobalImpact(backup.Data,incoming);
        CheckGlobalDocumentCapacity(backup.Data,incoming,impact,InventoryDataMaximumBytes);
        var document=new JsonObject{["version"]=1,["houseId"]=actor.HouseId.ToString("D"),["actorId"]=actor.Id.ToString("D"),["planId"]=request.ToString("D"),["operationId"]=operation.ToString("D"),["expectedRevision"]=revision,["archiveSha256"]=hash,["incomingCounts"]=GlobalCounts(incoming.Counts),["currentCounts"]=GlobalCounts(backup.Data.Counts),["resultCounts"]=GlobalResultCounts(incoming,impact.Count),["currentVector"]=GlobalVector(customers),["impact"]=impact,["rescue"]=GlobalRescueMetadata(backup.Archive)};
        var receipt=GlobalPlanReceipt(document);var envelope=new JsonObject{["kind"]="inventoryGlobalRestorePlan",["version"]=1,["receipt"]=receipt.DeepClone(),["document"]=document,["archiveBase64"]=Convert.ToBase64String(incoming.Bytes),["rescueBase64"]=backup.Archive.ContentBase64};
        await SaveImport(db,tx,actor,request,digest,operation,"inventory.global.restore.preview",envelope,new JsonObject{["planId"]=request.ToString("D"),["sourceRevision"]=revision,["systemhausRevision"]=revision,["archiveSha256"]=hash,["planSha256"]=String(receipt,"planSha256"),["currentCounts"]=receipt["currentCounts"]!.DeepClone(),["resultCounts"]=receipt["resultCounts"]!.DeepClone(),["rescue"]=receipt["rescue"]!.DeepClone(),["impact"]=impact.DeepClone()},ct);
        await GlobalRestoreAuthority(db,tx,actor,ct);await tx.CommitAsync(ct);return receipt;
    }
    public Task<JsonObject> CommitGlobalInventoryRestore(Actor actor,Guid planId,JsonElement input,long expected,Guid request,CancellationToken ct)
        => CommitGlobalInventoryRestoreWithinLimit(actor,planId,input,expected,request,ct,InventoryDataMaximumBytes);

    internal async Task<JsonObject> CommitGlobalInventoryRestoreWithinLimit(Actor actor,Guid planId,JsonElement input,long expected,Guid request,CancellationToken ct,int resultLimit)
    {
        if(resultLimit<1||resultLimit>InventoryDataMaximumBytes)throw new ArgumentOutOfRangeException(nameof(resultLimit));
        if(request==Guid.Empty||planId==Guid.Empty)throw new DomainError(422,"request_id_invalid");var body=Object(input);DataKeys(body,"planSha256","archiveSha256","rescueSha256","confirmation");
        if(String(body,"confirmation")!="REPLACE GLOBAL INVENTORY")throw new DomainError(422,"confirmation_required");var intent=GlobalCommitIntent(planId,body);string digest=GlobalDigest(actor,"commit",expected,intent);
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        try
        {
            await GlobalRestorePreauthorize(db,tx,actor,ct);await ClientInventoryAdmission(db,tx,ct);await PostgresStore.LockOperation(db,tx,actor,request,ct,allowReport:true);await GlobalRestorePreauthorize(db,tx,actor,ct);
            long revision=await DataHouseRevision(db,tx,actor,true,ct);var customers=await GlobalRestoreCustomers(db,tx,actor,true,ct);await GlobalRestoreAuthority(db,tx,actor,ct);
            if(await ReadGlobalRestore(db,tx,actor,request,ct)is {} prior)
            {
                if(prior.Digest!=digest)throw new DomainError(409,"request_id_reused");if(String(prior.Value,"kind")=="inventoryGlobalRestoreCancelled"){ValidateGlobalFence(prior.Value,actor,request);throw new DomainError(409,"operation_cancelled");}
                var stored=await GlobalPublicReceipt(db,tx,actor,request,prior.Value,ct);await GlobalRestoreAuthority(db,tx,actor,ct);await tx.CommitAsync(ct);return stored;
            }
            await OperationCancellation.EnsureNotCanceled(db,tx,actor,request,digest,ct);Revisions.Require(expected,revision);
            if(customers.Count>500)throw new DomainError(422,"inventory_archive_too_large");
            var plan=ValidateGlobalPlan((await ReadGlobalRestore(db,tx,actor,planId,ct))?.Value??throw new DomainError(404,"not_found"),actor,planId);
            if(String(intent,"planSha256")!=String(plan.Receipt,"planSha256")||String(intent,"archiveSha256")!=plan.Incoming.Sha256||String(intent,"rescueSha256")!=plan.RescueArchive.Sha256)throw new DomainError(409,"inventory_global_restore_plan_invalid");
            Revisions.Require(expected,plan.Document["expectedRevision"]!.GetValue<long>());
            if(!JsonNode.DeepEquals(GlobalVector(customers),plan.Document["currentVector"]))throw new DomainError(412,"revision_conflict");
            if(revision>=InventoryDataMaximumRevision||customers.Any(c=>c.Revision>=InventoryDataMaximumRevision))throw new DomainError(409,"inventory_revision_exhausted");
            await RequireDocumentTransfer(db,tx,actor,plan.Incoming,ct);
            await ValidateDataCatalog(db,tx,plan.Incoming,ct);await CheckGlobalCollisions(db,tx,actor,plan.Incoming,ct);
            // Only the eight closed inventory tables are cleared; endpoints cascade from connections.
            await Exec(db,tx,"DELETE FROM inventory_connection WHERE systemhaus_id=@h",ct,("h",actor.HouseId));
            foreach(var item in ClientImportTables.Reverse().Where(item=>item.Table!="inventory_connection"))await Exec(db,tx,$"DELETE FROM {item.Table} WHERE systemhaus_id=@h",ct,("h",actor.HouseId));
            foreach(var item in plan.Receipt["impact"]!.AsArray())
            {
                var row=item!.AsObject();Guid customer=Id(row,"customerId");long next=row["revisionAfter"]!.GetValue<long>();string name=String(row,"nameAfter");
                if(String(row,"disposition")=="create")await Exec(db,tx,"INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,@name,@revision)",ct,("c",customer),("h",actor.HouseId),("name",name),("revision",next));
                else await Exec(db,tx,"UPDATE customer SET name=@name,revision=@revision WHERE systemhaus_id=@h AND id=@c",ct,("c",customer),("h",actor.HouseId),("name",name),("revision",next));
            }
            await InsertInventoryData(db,tx,actor,plan.Incoming,ct,createCustomers:false);await Exec(db,tx,"UPDATE systemhaus SET revision=@n WHERE id=@h",ct,("n",checked(revision+1)),("h",actor.HouseId));
            // Measure actual rows in this still-uncommitted transaction, under the same
            // house/customer locks, after every SQL normalization and before recording success.
            await MeasurePortableInventory(db,tx,actor,await DataCustomers(db,tx,actor,ct),ct,resultLimit);
            Guid operation=Guid.NewGuid();var receipt=GlobalCommitReceipt(plan,request,operation);var document=new JsonObject{["houseId"]=actor.HouseId.ToString("D"),["actorId"]=actor.Id.ToString("D"),["requestId"]=request.ToString("D"),["operationId"]=operation.ToString("D"),["planId"]=planId.ToString("D"),["receiptSha256"]=ImportHash(receipt)};
            var envelope=new JsonObject{["kind"]="inventoryGlobalRestore",["version"]=1,["receipt"]=receipt.DeepClone(),["document"]=document};
            await SaveImport(db,tx,actor,request,digest,operation,"inventory.global.restore.commit",envelope,new JsonObject{["sourceRevision"]=revision,["systemhausRevision"]=revision+1,["planId"]=planId.ToString("D"),["archiveSha256"]=plan.Incoming.Sha256,["planSha256"]=String(plan.Receipt,"planSha256"),["rescue"]=GlobalRescueMetadata(plan.RescueArchive),["counts"]=receipt["counts"]!.DeepClone(),["impact"]=plan.Receipt["impact"]!.DeepClone(),["customers"]=receipt["customers"]!.DeepClone()},ct);
            await ConsentIssuer.CommitRestoreAsync(async token=>{await RequireDocumentTransfer(db,tx,actor,plan.Incoming,token);await GlobalRestoreAuthority(db,tx,actor,token);},token=>tx.CommitAsync(token),ct);return receipt;
        }
        catch(PostgresException error)when(error.SqlState is "23503" or "23505" or "23514" or "22001" or "22003" or "22007" or "22P02"){throw new DomainError(409,"inventory_global_restore_conflict");}
    }

    public async Task<object> GlobalInventoryRestoreOperation(Actor actor,Guid request,CancellationToken ct)
    {
        if(request==Guid.Empty)throw new DomainError(422,"request_id_invalid");await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        await GlobalRestorePreauthorize(db,tx,actor,ct);await ClientInventoryAdmission(db,tx,ct);await PostgresStore.LockOperation(db,tx,actor,request,ct,allowReport:true);_=await DataHouseRevision(db,tx,actor,false,ct);await GlobalRestoreAuthority(db,tx,actor,ct);
        var row=await ReadGlobalRestore(db,tx,actor,request,ct);string state=row is null?"notRecorded":String(row.Value.Value,"kind")=="inventoryGlobalRestoreCancelled"?"cancelled":"committed";JsonObject? operation=null;
        if(row is {} stored){if(state=="cancelled")ValidateGlobalFence(stored.Value,actor,request);else operation=await GlobalPublicReceipt(db,tx,actor,request,stored.Value,ct);}
        await GlobalRestoreAuthority(db,tx,actor,ct);await tx.CommitAsync(ct);return new{state,requestId=request,operation};
    }
    public async Task<object> ReadGlobalInventoryRestoreRescue(Actor actor,Guid planId,CancellationToken ct)
    {
        if(planId==Guid.Empty)throw new DomainError(422,"request_id_invalid");await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        await GlobalRestorePreauthorize(db,tx,actor,ct);await ClientInventoryAdmission(db,tx,ct);await PostgresStore.LockOperation(db,tx,actor,planId,ct,allowReport:true);_=await DataHouseRevision(db,tx,actor,false,ct);await GlobalRestoreAuthority(db,tx,actor,ct);
        var plan=ValidateGlobalPlan((await ReadGlobalRestore(db,tx,actor,planId,ct))?.Value??throw new DomainError(404,"not_found"),actor,planId);
        await GlobalRestoreAuthority(db,tx,actor,ct);await tx.CommitAsync(ct);
        return new{kind="inventoryGlobalRestoreRescue",requestId=planId,operationId=Id(plan.Document,"operationId"),systemhausRevision=plan.Document["expectedRevision"]!.GetValue<long>(),counts=plan.Rescue.Counts,archive=plan.RescueArchive};
    }
    public async Task<object> CancelGlobalInventoryRestore(Actor actor,Guid request,JsonElement input,long expected,CancellationToken ct)
    {
        if(request==Guid.Empty)throw new DomainError(422,"request_id_invalid");var body=Object(input);DataKeys(body,"step","archiveSha256","planId","planSha256","rescueSha256");string step=String(body,"step");JsonObject intent;
        if(step=="preview")
        {
            if(body["planId"] is not null||body["planSha256"] is not null||body["rescueSha256"] is not null)throw new DomainError(422,"request_invalid");
            intent=GlobalPreviewIntent(ClientImportHashField(body,"archiveSha256"));
        }
        else if(step=="commit")intent=GlobalCommitIntent(Id(body,"planId"),body);
        else throw new DomainError(422,"request_invalid");
        string digest=GlobalDigest(actor,step,expected,intent);await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        await GlobalRestorePreauthorize(db,tx,actor,ct);await ClientInventoryAdmission(db,tx,ct);await PostgresStore.LockOperation(db,tx,actor,request,ct,allowReport:true);long revision=await DataHouseRevision(db,tx,actor,true,ct);await GlobalRestoreAuthority(db,tx,actor,ct);
        var row=await ReadGlobalRestore(db,tx,actor,request,ct);JsonObject? operation=null;string state;
        if(row is {} prior)
        {
            if(prior.Digest!=digest)throw new DomainError(409,"request_id_reused");state=String(prior.Value,"kind")=="inventoryGlobalRestoreCancelled"?"cancelled":"committed";
            if(state=="cancelled")ValidateGlobalFence(prior.Value,actor,request);else operation=await GlobalPublicReceipt(db,tx,actor,request,prior.Value,ct);
        }
        else
        {
            await OperationCancellation.EnsureNotCanceled(db,tx,actor,request,digest,ct);Guid id=Guid.NewGuid();state="cancelled";
            var fence=new JsonObject{["kind"]="inventoryGlobalRestoreCancelled",["version"]=1,["houseId"]=actor.HouseId.ToString("D"),["actorId"]=actor.Id.ToString("D"),["requestId"]=request.ToString("D"),["operationId"]=id.ToString("D")};
            await SaveImport(db,tx,actor,request,digest,id,"inventory.global.restore.cancel",fence,new JsonObject{["step"]=step,["expectedRevision"]=expected,["systemhausRevision"]=revision,["intent"]=intent.DeepClone()},ct);
        }
        await GlobalRestoreAuthority(db,tx,actor,ct);await tx.CommitAsync(ct);return new{state,requestId=request,operation};
    }
}
