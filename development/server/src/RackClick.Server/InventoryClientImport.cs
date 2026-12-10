using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using static RackClick.Server.InventoryJson;

namespace RackClick.Server;

/// <summary>Existing-customer inventory import: immutable source plans, closed receipts and one atomic effect.</summary>
public sealed partial class InventoryStore
{
    private sealed record ClientImportFile(Guid StageId,string OriginalSha256,string MappingSha256,JsonObject Mapping);
    private static readonly string[] ClientImportKinds=["inventoryClientImportPlan","inventoryClientImport","inventoryClientImportCancelled"];
    private static readonly (string Collection,string Table)[] ClientImportTables=
    [
        ("sites","inventory_site"),("buildings","inventory_building"),("rooms","inventory_room"),("racks","inventory_rack"),
        ("devices","inventory_device"),("portGroups","inventory_port_group"),("ports","inventory_port"),("connections","inventory_connection")
    ];
    private static string ClientImportMode(JsonObject body)
    {
        string mode=String(body,"mode");
        return mode is "append" or "replace"?mode:throw new DomainError(422,"request_invalid");
    }
    private static long ClientImportRevision(JsonObject body)
    {
        if(body["customerRevision"] is not JsonValue value||!value.TryGetValue<long>(out long revision)||revision is <1 or >InventoryDataMaximumRevision)
            throw new DomainError(422,"revision_invalid");
        return revision;
    }
    private static string ClientImportHashField(JsonObject body,string key)
    {
        string hash=String(body,key);
        return hash.Length==64&&hash.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f')?hash:throw new DomainError(422,"import_hash_invalid");
    }
    private static JsonArray ClientImportSourceReferences(IEnumerable<ClientImportFile> files)=>new(files.Select(file=>(JsonNode)new JsonObject
    { ["stageId"]=file.StageId.ToString("D"),["originalSha256"]=file.OriginalSha256,["mappingSha256"]=file.MappingSha256 }).ToArray());
    private static JsonObject ClientImportPreviewIntent(Guid customer,string mode,long customerRevision,string sourcesHash)=>new()
    { ["customerId"]=customer.ToString("D"),["mode"]=mode,["customerRevision"]=customerRevision,["sourcesSha256"]=sourcesHash };
    private static string ClientImportDigest(Actor actor,string step,long expected,JsonObject intent)=>
        ImportDigest(actor,"customer."+step,expected,intent);

    // Per-file namespace is independent of identical legacy IDs in other staged files.
    // The target UUID is explicit; names never join customers or existing inventory rows.
    private static PreparedImport ProjectClientImportSource(byte[] bytes,Guid planId,Guid stageId,Guid customer,string mode,JsonObject mapping)
    {
        byte[] namespaceHash=SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new[]{"RackClickClientImport-v1",planId.ToString("D"),stageId.ToString("D")}));
        namespaceHash[6]=(byte)((namespaceHash[6]&15)|128);namespaceHash[8]=(byte)((namespaceHash[8]&63)|128);
        var prepared=PrepareImportSource(bytes,new Guid(namespaceHash.AsSpan(0,16),bigEndian:true),mapping);
        var identity=prepared.IdentityMap.DeepClone().AsArray();
        ParsedInventoryData projected=prepared.Archive;
        bool preserve=false;
        if(mode=="replace"&&prepared.Format.StartsWith("RackClickInventory",StringComparison.Ordinal))
        {
            var native=ImportNativeArchive(ImportObject(bytes),prepared.Format);
            preserve=native.Customers.Count==1&&Id(native.Customers[0]!.AsObject(),"id")==customer;
            if(preserve)projected=native;
        }
        var inventory=new JsonObject();foreach(string collection in DataCollections)inventory[collection]=new JsonArray();
        foreach(var sourceCustomer in projected.Customers)
            foreach(string collection in DataCollections)
                foreach(var row in sourceCustomer!["inventory"]![collection]!.AsArray())inventory[collection]!.AsArray().Add(row!.DeepClone());
        foreach(var item in identity)
        {
            var row=item!.AsObject();row["stageId"]=stageId.ToString("D");
            if(String(row,"kind")=="customers")row["targetId"]=customer.ToString("D");
            else if(preserve)
            {
                string original=String(row,"sourceId");
                row["targetId"]=String(row,"kind")=="topologyNodes"?original[(original.LastIndexOf('/')+1)..]:original;
            }
        }
        var customers=new JsonArray(new JsonObject{["id"]=customer.ToString("D"),["name"]="Selected customer",["revision"]=1,["inventory"]=inventory});
        if(mode=="replace")
        {
            // A native multi-customer backup cannot choose one identity for this target.
            // Offline profiles, when present, have already been selected by positional source key.
            var profiles=projected.Customers.Where(c=>c!["documentProfile"] is not null).ToList();
            if(profiles.Count>0 && (!prepared.Format.StartsWith("RackClickInventory",StringComparison.Ordinal) || projected.Customers.Count==1))
            {
                if(profiles.Count!=1)throw new DomainError(422,"import_mapping_invalid");
                customers[0]!["documentProfile"]=profiles[0]!["documentProfile"]!.DeepClone();
            }
        }
        var archive=ParseInventoryData(ImportArchiveBytes(customers,projected.HasTopology));
        return new(archive,new JsonArray(new JsonObject{["id"]=customer.ToString("D"),["identityPolicy"]=preserve?"preserveNativeTarget":"fresh"}),identity,prepared.Format);
    }

    private static async Task ClientImportAuthority(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,CancellationToken ct,bool replacing=false)
    {
        await ImportAuthority(db,tx,actor,ct);await RequireRead(db,tx,actor,customer,ct);
        if(!await PostgresStore.Can(db,tx,actor,customer,Capabilities.InventoryEdit,ct))throw new DomainError(403,"forbidden");
        if(replacing&&!await PostgresStore.Can(db,tx,actor,customer,Capabilities.InventoryDelete,ct))throw new DomainError(403,"forbidden");
        await PostgresStore.RequireCurrentSession(db,tx,actor,ct);
    }
    private static async Task ClientImportPreliminaryAuthority(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,CancellationToken ct,bool replacing=false)
    {
        // Avoid retaining actor/session row locks before the House/customer waits.
        foreach(string capability in new[]{Capabilities.HouseManage,Capabilities.SecurityManage,Capabilities.CustomerCreate,Capabilities.InventoryEdit,Capabilities.ReportsExport})
            if(!await PostgresStore.Can(db,tx,actor,null,capability,ct))throw new DomainError(403,"forbidden");
        await RequireRead(db,tx,actor,customer,ct);
        if(!await PostgresStore.Can(db,tx,actor,customer,Capabilities.InventoryEdit,ct))throw new DomainError(403,"forbidden");
        if(replacing&&!await PostgresStore.Can(db,tx,actor,customer,Capabilities.InventoryDelete,ct))throw new DomainError(403,"forbidden");
    }
    private static async Task<(string Digest,JsonObject Value)?> ReadClientImport(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,Guid request,CancellationToken ct)
    {
        await using var q=Cmd(db,tx,"SELECT request_hash,result_json::text FROM operation WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@r",("h",actor.HouseId),("a",actor.Id),("r",request));
        await using var rows=await q.ExecuteReaderAsync(ct);if(!await rows.ReadAsync(ct))return null;
        var value=JsonNode.Parse(rows.GetString(1)) as JsonObject;
        if(value is null||value["kind"] is not JsonValue kind||!kind.TryGetValue<string>(out string? text)||!ClientImportKinds.Contains(text)||
            value["customerId"]?.GetValue<string>()!=customer.ToString("D"))throw new DomainError(404,"not_found");
        return(rows.GetString(0),value);
    }
    private static JsonObject ClientImportReceipt(JsonObject envelope,Guid request)
    {
        string kind=String(envelope,"kind");
        if(kind=="inventoryClientImportCancelled"||envelope["receipt"] is not JsonObject receipt||Id(receipt,"requestId")!=request||String(receipt,"kind")!=kind)
            throw new DomainError(404,"not_found");
        string[] fields=["kind","requestId","planId","operationId","customerId","mode","systemhausRevision","customerRevision","sourcesSha256","planSha256","counts","impact","identityPolicy","sources","identityMap","rescue"];
        if(fields.Any(f=>!receipt.ContainsKey(f)))throw new DomainError(404,"not_found");
        return new JsonObject(fields.Select(f=>KeyValuePair.Create(f,receipt[f]?.DeepClone())));
    }
    private static async Task SaveClientInventoryOperation(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,Guid request,string digest,Guid operation,string action,JsonObject value,JsonObject metadata,CancellationToken ct,JsonObject? before=null)
    {
        await Exec(db,tx,"INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json) VALUES(@o,@h,@a,@r,@action,@c,CAST(@before AS jsonb),CAST(@m AS jsonb))",ct,("o",operation),("h",actor.HouseId),("a",actor.Id),("r",request),("action",action),("c",customer),("before",before?.ToJsonString()),("m",metadata.ToJsonString()));
        await Exec(db,tx,"INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json) VALUES(@h,@a,@r,@d,CAST(@v AS jsonb))",ct,("h",actor.HouseId),("a",actor.Id),("r",request),("d",digest),("v",value.ToJsonString()));
    }
    private static JsonObject ClientInventoryCounts(JsonObject snapshot)
    {var counts=new JsonObject(DataCollections.Select(name=>KeyValuePair.Create(name,(JsonNode?)JsonValue.Create(snapshot[name]!.AsArray().Count))));counts["customers"]=0;return counts;}
    private static async Task ClientInventoryAdmission(NpgsqlConnection db,NpgsqlTransaction tx,CancellationToken ct)
    {
        await using var q=Cmd(db,tx,"SELECT pg_catalog.pg_try_advisory_xact_lock_shared(81726202,pg_catalog.hashtext(pg_catalog.current_database()))");
        if(await q.ExecuteScalarAsync(ct)is not true)throw new DomainError(503,"inventory_maintenance_busy");
    }
    private static async Task CheckClientImportCollisions(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,ParsedInventoryData archive,bool replace,CancellationToken ct)
    {
        var inventory=archive.Customers[0]!["inventory"]!.AsObject();
        foreach(var item in ClientImportTables)
        {
            Guid[] ids=inventory[item.Collection]!.AsArray().Select(row=>Id(row!.AsObject(),"id")).ToArray();if(ids.Length==0)continue;
            await using var command=Cmd(db,tx,$"SELECT EXISTS(SELECT 1 FROM {item.Table} WHERE id=ANY(@ids)"+(replace?" AND (systemhaus_id<>@h OR customer_id<>@c)":"")+")",("ids",ids),("h",actor.HouseId),("c",customer));
            if(await command.ExecuteScalarAsync(ct)is true)throw new DomainError(409,"import_identity_collision");
        }
    }
    private static async Task<byte[]> ClientImportOriginal(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,ClientImportFile file,CancellationToken ct)
    {
        var stage=(await ReadImport(db,tx,actor,file.StageId,ct))?.Value??throw new DomainError(404,"not_found");
        if(String(stage,"kind")!="inventoryImportStage")throw new DomainError(404,"not_found");
        var receipt=ImportReceipt(stage,file.StageId);byte[] bytes=ImportBytes(String(stage,"originalBase64"));
        if(ImportBytesHash(bytes)!=file.OriginalSha256||String(receipt,"originalSha256")!=file.OriginalSha256)throw new DomainError(409,"import_original_invalid");
        return bytes;
    }

    public async Task<JsonObject> PreviewClientInventoryImport(Actor actor,Guid customer,JsonElement input,long expected,Guid request,CancellationToken ct)
    {
        if(request==Guid.Empty)throw new DomainError(422,"request_id_invalid");
        var body=Object(input);DataKeys(body,"mode","customerRevision","sources");string mode=ClientImportMode(body);long wanted=ClientImportRevision(body);
        var items=Array(body,"sources",32);if(items.Count<1||mode=="replace"&&items.Count!=1)throw new DomainError(422,"import_source_count_invalid");
        var files=new List<ClientImportFile>();var stages=new HashSet<Guid>();
        for(int i=0;i<items.Count;i++)
        {
            var row=items[i] as JsonObject??throw new DomainError(422,"request_invalid");DataKeys(row,"stageId","originalSha256","mapping");
            Guid stage=Id(row,"stageId");if(!stages.Add(stage))throw new DomainError(422,"import_source_duplicate");
            var mapping=row["mapping"] as JsonObject??throw new DomainError(422,"import_mapping_invalid");
            string mappingHash=Secrets.Digest(input.GetProperty("sources")[i].GetProperty("mapping").GetRawText()).ToLowerInvariant();
            files.Add(new(stage,ClientImportHashField(row,"originalSha256"),mappingHash,mapping));
        }
        string sourcesHash=ImportHash(ClientImportSourceReferences(files));var intent=ClientImportPreviewIntent(customer,mode,wanted,sourcesHash);
        string digest=ClientImportDigest(actor,"preview",expected,intent);
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        await ClientImportPreliminaryAuthority(db,tx,actor,customer,ct,replacing:mode=="replace");await ClientInventoryAdmission(db,tx,ct);await PostgresStore.LockOperation(db,tx,actor,request,ct,allowReport:true);
        long houseRevision=await DataHouseRevision(db,tx,actor,true,ct),customerRevision=await Revision(db,tx,actor,customer,true,ct);
        await ClientImportAuthority(db,tx,actor,customer,ct,replacing:mode=="replace");
        if(await ReadClientImport(db,tx,actor,customer,request,ct)is {} prior)
        {
            if(prior.Digest!=digest)throw new DomainError(409,"request_id_reused");
            if(String(prior.Value,"kind")=="inventoryClientImportCancelled")throw new DomainError(409,"operation_cancelled");
            var stored=ClientImportReceipt(prior.Value,request);await ClientImportAuthority(db,tx,actor,customer,ct,replacing:mode=="replace");await tx.CommitAsync(ct);return stored;
        }
        await OperationCancellation.EnsureNotCanceled(db,tx,actor,request,digest,ct);Revisions.Require(expected,houseRevision);Revisions.Require(wanted,customerRevision);
        var inventory=new JsonObject();foreach(string collection in DataCollections)inventory[collection]=new JsonArray();
        var identities=new JsonArray();var descriptions=new JsonArray();bool topology=false;string policy="fresh";long totalBytes=0;JsonNode? documentProfile=null;
        foreach(var file in files)
        {
            byte[] bytes=await ClientImportOriginal(db,tx,actor,file,ct);totalBytes+=bytes.Length;if(totalBytes>InventoryDataMaximumBytes)throw new DomainError(422,"inventory_archive_too_large");
            var prepared=ProjectClientImportSource(bytes,request,file.StageId,customer,mode,file.Mapping);topology|=prepared.Archive.HasTopology;
            if(String(prepared.CustomerPlan[0]!.AsObject(),"identityPolicy")=="preserveNativeTarget")policy="preserveNativeTarget";
            if(prepared.Archive.Customers[0]!["documentProfile"] is {} profile)documentProfile=profile.DeepClone();
            foreach(string collection in DataCollections)foreach(var row in prepared.Archive.Customers[0]!["inventory"]![collection]!.AsArray())inventory[collection]!.AsArray().Add(row!.DeepClone());
            foreach(var row in prepared.IdentityMap){if(identities.Count>=InventoryDataMaximumRows)throw new DomainError(422,"import_mapping_too_large");identities.Add(row!.DeepClone());}
            descriptions.Add(new JsonObject{["stageId"]=file.StageId.ToString("D"),["originalSha256"]=file.OriginalSha256,["mappingSha256"]=file.MappingSha256,["format"]=prepared.Format,["byteLength"]=bytes.Length});
            if(documentProfile is not null)descriptions[^1]!["writesDocumentProfile"]=true;
        }
        var customers=new JsonArray(new JsonObject{["id"]=customer.ToString("D"),["name"]="Selected customer",["revision"]=customerRevision,["inventory"]=inventory});
        if(documentProfile is not null)customers[0]!["documentProfile"]=documentProfile;
        var archive=ParseInventoryData(ImportArchiveBytes(customers,topology));await ValidateDataCatalog(db,tx,archive,ct);await CheckClientImportCollisions(db,tx,actor,customer,archive,mode=="replace",ct);
        await RequireDocumentTransfer(db,tx,actor,archive,ct);
        string current=await Snapshot(db,tx,actor,customer,ct);var currentNode=JsonNode.Parse(current)!.AsObject();
        var impact=mode=="replace"?ClientInventoryCounts(currentNode):new JsonObject(DataCollections.Select(name=>KeyValuePair.Create(name,(JsonNode?)JsonValue.Create(0))));impact["customers"]=0;
        CustomerDocumentProfile? storedProfile=mode=="replace"?await CustomerDocumentProfile.ReadStored(db,tx,actor.HouseId,customer,ct):null;
        byte[]? rescue=mode=="replace"?BuildInventoryJson(customer,customerRevision,current,out _,storedProfile??(documentProfile is null?null:CustomerDocumentProfile.Empty)):null;
        var rescueMetadata=new JsonObject{["available"]=rescue is not null,["sha256"]=rescue is null?null:ImportBytesHash(rescue),["byteLength"]=rescue?.Length??0};
        var counts=JsonSerializer.SerializeToNode(archive.Counts,Json)!;
        var document=new JsonObject{["version"]=1,["planId"]=request.ToString("D"),["houseId"]=actor.HouseId.ToString("D"),["actorId"]=actor.Id.ToString("D"),["customerId"]=customer.ToString("D"),["mode"]=mode,["expectedRevision"]=houseRevision,["customerRevision"]=customerRevision,["sourcesSha256"]=sourcesHash,["sources"]=descriptions.DeepClone(),["archiveSha256"]=archive.Sha256,["counts"]=counts.DeepClone(),["impact"]=impact.DeepClone(),["identityPolicy"]=policy,["identityMap"]=identities.DeepClone(),["rescue"]=rescueMetadata.DeepClone()};
        Guid operation=Guid.NewGuid();var receipt=new JsonObject{["kind"]="inventoryClientImportPlan",["requestId"]=request.ToString("D"),["planId"]=request.ToString("D"),["operationId"]=operation.ToString("D"),["customerId"]=customer.ToString("D"),["mode"]=mode,["systemhausRevision"]=houseRevision,["customerRevision"]=customerRevision,["sourcesSha256"]=sourcesHash,["planSha256"]=ImportHash(document),["counts"]=counts,["impact"]=impact,["identityPolicy"]=policy,["sources"]=descriptions,["identityMap"]=identities,["rescue"]=rescueMetadata};
        var envelope=new JsonObject{["kind"]="inventoryClientImportPlan",["version"]=1,["customerId"]=customer.ToString("D"),["receipt"]=receipt.DeepClone(),["document"]=document,["archiveBase64"]=Convert.ToBase64String(archive.Bytes),["rescueBase64"]=rescue is null?null:Convert.ToBase64String(rescue)};
        await SaveClientInventoryOperation(db,tx,actor,customer,request,digest,operation,"inventory.client.import.preview",envelope,new JsonObject{["planId"]=request.ToString("D"),["mode"]=mode,["sourcesSha256"]=sourcesHash,["planSha256"]=String(receipt,"planSha256"),["sourceRevision"]=customerRevision,["systemhausRevision"]=houseRevision,["counts"]=counts.DeepClone(),["impact"]=impact.DeepClone()},ct);
        await ClientImportAuthority(db,tx,actor,customer,ct,replacing:mode=="replace");await tx.CommitAsync(ct);return receipt;
    }

    private static JsonObject ClientImportCommitIntent(Guid customer,Guid plan,JsonObject body,bool confirm)
    {
        if(confirm)DataKeys(body,"planSha256","sourcesSha256","customerRevision","confirmation");
        string confirmation=confirm?String(body,"confirmation"):"";
        if(confirm&&confirmation is not ("APPEND CUSTOMER INVENTORY" or "REPLACE CUSTOMER INVENTORY"))throw new DomainError(422,"confirmation_required");
        var intent=new JsonObject{["customerId"]=customer.ToString("D"),["planId"]=plan.ToString("D"),["planSha256"]=ClientImportHashField(body,"planSha256"),["sourcesSha256"]=ClientImportHashField(body,"sourcesSha256"),["customerRevision"]=ClientImportRevision(body)};
        // The confirmation is part of the closed commit intent, so cancellation binds to the same mode.
        intent["mode"]=confirm?(confirmation=="APPEND CUSTOMER INVENTORY"?"append":"replace"):ClientImportMode(body);return intent;
    }
    public async Task<JsonObject> CommitClientInventoryImport(Actor actor,Guid customer,Guid planId,JsonElement input,long expected,Guid request,CancellationToken ct)
    {
        if(request==Guid.Empty)throw new DomainError(422,"request_id_invalid");var intent=ClientImportCommitIntent(customer,planId,Object(input),true);string digest=ClientImportDigest(actor,"commit",expected,intent);
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        try
        {
            await ClientImportPreliminaryAuthority(db,tx,actor,customer,ct,replacing:String(intent,"mode")=="replace");await ClientInventoryAdmission(db,tx,ct);await PostgresStore.LockOperation(db,tx,actor,request,ct,allowReport:true);
            long houseRevision=await DataHouseRevision(db,tx,actor,true,ct),customerRevision=await Revision(db,tx,actor,customer,true,ct);await ClientImportAuthority(db,tx,actor,customer,ct,replacing:String(intent,"mode")=="replace");
            if(await ReadClientImport(db,tx,actor,customer,request,ct)is {} prior)
            {
                if(prior.Digest!=digest)throw new DomainError(409,"request_id_reused");if(String(prior.Value,"kind")=="inventoryClientImportCancelled")throw new DomainError(409,"operation_cancelled");
                var stored=ClientImportReceipt(prior.Value,request);await ClientImportAuthority(db,tx,actor,customer,ct,replacing:String(intent,"mode")=="replace");await tx.CommitAsync(ct);return stored;
            }
            await OperationCancellation.EnsureNotCanceled(db,tx,actor,request,digest,ct);Revisions.Require(expected,houseRevision);Revisions.Require(intent["customerRevision"]!.GetValue<long>(),customerRevision);
            var plan=(await ReadClientImport(db,tx,actor,customer,planId,ct))?.Value??throw new DomainError(404,"not_found");
            if(String(plan,"kind")!="inventoryClientImportPlan"||plan["document"] is not JsonObject doc)throw new DomainError(404,"not_found");
            if(ImportHash(doc)!=String(intent,"planSha256")||String(doc,"sourcesSha256")!=String(intent,"sourcesSha256")||Id(doc,"planId")!=planId||Id(doc,"customerId")!=customer||Id(doc,"actorId")!=actor.Id||Id(doc,"houseId")!=actor.HouseId||String(doc,"mode")!=String(intent,"mode"))throw new DomainError(409,"import_plan_invalid");
            Revisions.Require(expected,doc["expectedRevision"]!.GetValue<long>());Revisions.Require(customerRevision,ClientImportRevision(doc));
            var references=new JsonArray();long totalBytes=0;
            foreach(var item in doc["sources"]!.AsArray())
            {
                var row=item!.AsObject();var file=new ClientImportFile(Id(row,"stageId"),String(row,"originalSha256"),String(row,"mappingSha256"),new JsonObject());
                totalBytes+=(await ClientImportOriginal(db,tx,actor,file,ct)).Length;if(totalBytes>InventoryDataMaximumBytes)throw new DomainError(422,"inventory_archive_too_large");
                references.Add(ClientImportSourceReferences([file])[0]!.DeepClone());
            }
            if(ImportHash(references)!=String(intent,"sourcesSha256"))throw new DomainError(409,"import_plan_invalid");
            var archive=ParseInventoryData(ImportBytes(String(plan,"archiveBase64")));
            if(archive.Sha256!=String(doc,"archiveSha256")||archive.Customers.Count!=1||Id(archive.Customers[0]!.AsObject(),"id")!=customer)throw new DomainError(409,"import_plan_invalid");
            if(houseRevision>=InventoryDataMaximumRevision||customerRevision>=InventoryDataMaximumRevision)throw new DomainError(409,"inventory_revision_exhausted");
            await RequireDocumentTransfer(db,tx,actor,archive,ct);
            string mode=String(doc,"mode");await ClientImportAuthority(db,tx,actor,customer,ct,replacing:mode=="replace");await ValidateDataCatalog(db,tx,archive,ct);await CheckClientImportCollisions(db,tx,actor,customer,archive,mode=="replace",ct);
            if(mode=="replace")
            {
                byte[] rescue=ImportBytes(String(plan,"rescueBase64"));
                if(ImportBytesHash(rescue)!=String(doc["rescue"]!.AsObject(),"sha256"))throw new DomainError(409,"import_plan_invalid");
                // Only these inventory tables are cleared. Customer/security/history and all other scopes remain intact.
                await Exec(db,tx,"DELETE FROM inventory_connection WHERE systemhaus_id=@h AND customer_id=@c",ct,("h",actor.HouseId),("c",customer));
                foreach(var item in ClientImportTables.Reverse().Where(item=>item.Table!="inventory_connection"))
                    await Exec(db,tx,$"DELETE FROM {item.Table} WHERE systemhaus_id=@h AND customer_id=@c",ct,("h",actor.HouseId),("c",customer));
            }
            await InsertInventoryData(db,tx,actor,archive,ct,createCustomers:false);
            long nextCustomer=checked(customerRevision+1),nextHouse=checked(houseRevision+1);
            await Exec(db,tx,"UPDATE customer SET revision=@n WHERE systemhaus_id=@h AND id=@c",ct,("n",nextCustomer),("h",actor.HouseId),("c",customer));
            await Exec(db,tx,"UPDATE systemhaus SET revision=@n WHERE id=@h",ct,("n",nextHouse),("h",actor.HouseId));
            var receipt=ClientImportReceipt(plan,planId);Guid operation=Guid.NewGuid();receipt["kind"]="inventoryClientImport";receipt["requestId"]=request.ToString("D");receipt["operationId"]=operation.ToString("D");receipt["customerRevision"]=nextCustomer;receipt["systemhausRevision"]=nextHouse;
            var envelope=new JsonObject{["kind"]="inventoryClientImport",["version"]=1,["customerId"]=customer.ToString("D"),["receipt"]=receipt.DeepClone()};
            await SaveClientInventoryOperation(db,tx,actor,customer,request,digest,operation,"inventory.client.import.commit",envelope,new JsonObject{["customerId"]=customer.ToString("D"),["revision"]=nextCustomer,["data"]=receipt["counts"]!.DeepClone(),["planId"]=planId.ToString("D"),["mode"]=mode,["sourcesSha256"]=String(intent,"sourcesSha256"),["planSha256"]=String(intent,"planSha256"),["sourceRevision"]=customerRevision,["customerRevision"]=nextCustomer,["systemhausRevision"]=nextHouse,["counts"]=receipt["counts"]!.DeepClone(),["impact"]=receipt["impact"]!.DeepClone()},ct,new JsonObject{["customerId"]=customer.ToString("D"),["revision"]=customerRevision});
            // House UPDATE excludes I02's House SHARE and the monotonically increased customer revision
            // invalidates old Undo/Redo/consents even when a native snapshot recreates the exact same UUID/values.
            await RequireDocumentTransfer(db,tx,actor,archive,ct);await ClientImportAuthority(db,tx,actor,customer,ct,replacing:mode=="replace");await tx.CommitAsync(ct);return receipt;
        }
        catch(PostgresException error)when(error.SqlState is "23503" or "23505" or "23514"){throw new DomainError(409,"import_conflict");}
    }
    public async Task<object> ClientInventoryImportOperation(Actor actor,Guid customer,Guid request,CancellationToken ct)
    {
        if(request==Guid.Empty)throw new DomainError(422,"request_id_invalid");
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        await ClientImportPreliminaryAuthority(db,tx,actor,customer,ct);await PostgresStore.LockOperation(db,tx,actor,request,ct,allowReport:true);_=await DataHouseRevision(db,tx,actor,false,ct);_=await RevisionForInventoryJsonExport(db,tx,actor,customer,ct);await ClientImportAuthority(db,tx,actor,customer,ct);
        var row=await ReadClientImport(db,tx,actor,customer,request,ct);string state=row is null?"notRecorded":String(row.Value.Value,"kind")=="inventoryClientImportCancelled"?"cancelled":"committed";
        JsonObject? operation=state=="committed"?ClientImportReceipt(row!.Value.Value,request):null;
        await ClientImportAuthority(db,tx,actor,customer,ct);await tx.CommitAsync(ct);return new{state,customerId=customer,requestId=request,operation};
    }
    public async Task<object> CancelClientInventoryImport(Actor actor,Guid customer,Guid request,JsonElement input,long expected,CancellationToken ct)
    {
        if(request==Guid.Empty)throw new DomainError(422,"request_id_invalid");var body=Object(input);string step=String(body,"step");JsonObject intent;
        if(step=="preview")
        {DataKeys(body,"step","mode","customerRevision","sourcesSha256");intent=ClientImportPreviewIntent(customer,ClientImportMode(body),ClientImportRevision(body),ClientImportHashField(body,"sourcesSha256"));}
        else if(step=="commit")
        {DataKeys(body,"step","planId","planSha256","sourcesSha256","customerRevision","mode");intent=ClientImportCommitIntent(customer,Id(body,"planId"),body,false);}
        else throw new DomainError(422,"request_invalid");
        string digest=ClientImportDigest(actor,step,expected,intent);
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        await ClientImportPreliminaryAuthority(db,tx,actor,customer,ct);await ClientInventoryAdmission(db,tx,ct);await PostgresStore.LockOperation(db,tx,actor,request,ct,allowReport:true);long revision=await DataHouseRevision(db,tx,actor,true,ct);_=await Revision(db,tx,actor,customer,true,ct);await ClientImportAuthority(db,tx,actor,customer,ct);
        var row=await ReadClientImport(db,tx,actor,customer,request,ct);JsonObject? operation=null;string state;
        if(row is {} prior)
        {if(prior.Digest!=digest)throw new DomainError(409,"request_id_reused");state=String(prior.Value,"kind")=="inventoryClientImportCancelled"?"cancelled":"committed";if(state=="committed")operation=ClientImportReceipt(prior.Value,request);}
        else
        {
            await OperationCancellation.EnsureNotCanceled(db,tx,actor,request,digest,ct);state="cancelled";Guid id=Guid.NewGuid();
            var fence=new JsonObject{["kind"]="inventoryClientImportCancelled",["version"]=1,["customerId"]=customer.ToString("D"),["requestId"]=request.ToString("D")};
            await SaveClientInventoryOperation(db,tx,actor,customer,request,digest,id,"inventory.client.import.cancel",fence,new JsonObject{["step"]=step,["intent"]=intent.DeepClone(),["expectedRevision"]=expected,["systemhausRevision"]=revision},ct);
        }
        await ClientImportAuthority(db,tx,actor,customer,ct);await tx.CommitAsync(ct);return new{state,customerId=customer,requestId=request,operation};
    }
    public async Task<byte[]> ReadClientInventoryImportRescue(Actor actor,Guid customer,Guid planId,CancellationToken ct)
    {
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        await ClientImportPreliminaryAuthority(db,tx,actor,customer,ct);_=await DataHouseRevision(db,tx,actor,false,ct);_=await RevisionForInventoryJsonExport(db,tx,actor,customer,ct);await ClientImportAuthority(db,tx,actor,customer,ct);
        var plan=(await ReadClientImport(db,tx,actor,customer,planId,ct))?.Value??throw new DomainError(404,"not_found");
        if(String(plan,"kind")!="inventoryClientImportPlan"||plan["document"] is not JsonObject doc||String(doc,"mode")!="replace"||plan["rescueBase64"] is null)throw new DomainError(404,"not_found");
        var receipt=ClientImportReceipt(plan,planId);byte[] bytes=ImportBytes(String(plan,"rescueBase64"));
        if(ImportHash(doc)!=String(receipt,"planSha256")||ImportBytesHash(bytes)!=String(doc["rescue"]!.AsObject(),"sha256")||bytes.Length!=doc["rescue"]!["byteLength"]!.GetValue<int>())throw new DomainError(409,"import_plan_invalid");
        await ClientImportAuthority(db,tx,actor,customer,ct);await tx.CommitAsync(ct);return bytes;
    }
}
