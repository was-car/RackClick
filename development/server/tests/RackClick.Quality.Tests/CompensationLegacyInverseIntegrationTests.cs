using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Historical v1 audit/operation receipts below are SYNTHETIC old-writer fixtures,
// not real originals executed by InventoryStore.Execute. Their schema and shapes
// reuse the approved ports/group adapter fixtures. New U/R commands use the real
// public v2 APIs, live sessions and the restricted runtime. No HTTP/GUI/VM claim.
public sealed class CompensationLegacyInverseIntegrationTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    private sealed class Fixture(object value):IAsyncDisposable
    {
        public object Value=>value;
        public T Get<T>(string name)=>(T)value.GetType().GetProperty(name,BindingFlags.Instance|BindingFlags.Public)!.GetValue(value)!;
        public Actor Actor=>Get<Actor>("Actor");public Guid C=>Get<Guid>("Customer");public Guid D=>Get<Guid[]>("Devices")[0];
        public InventoryStore Store=>Get<InventoryStore>("Store");public Guid G=>Get<Guid[]>("Groups")[0];
        public Guid P=>Get<Guid[][]>("Ports")[0][0];public Guid Q=>Get<Guid[][]>("Ports")[1][0];
        public object Oracle=>Activator.CreateInstance(typeof(CompensationInverseIntegrationTests).GetNestedType("OriginalFixture",BindingFlags.NonPublic)!,
            BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,[value],null)!;
        public ValueTask DisposeAsync()=>((IAsyncDisposable)value).DisposeAsync();
    }
    private sealed record Scenario(Fixture F,bool Groups,Guid O,Guid ORequest,Guid Causal,Guid CausalRequest,long Revision,
        string BeforeBody,string AfterBody,Guid Added,Dictionary<string,string[]> Before,Dictionary<string,string[]> After):IAsyncDisposable
    {public ValueTask DisposeAsync()=>F.DisposeAsync();}
    private static MethodInfo Forward(string name)=>typeof(CompensationForwardCaptureIntegrationTests).GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static)!;
    private static MethodInfo InverseOracle(string name)=>typeof(CompensationInverseIntegrationTests).GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static)!;
    private static async Task<Fixture> FixtureSeed()
    {var task=(Task)Forward("Seed").Invoke(null,null)!;await task;return new(task.GetType().GetProperty("Result")!.GetValue(task)!);}
    private static Task<Dictionary<string,string[]>> Native(Fixture f)=>(Task<Dictionary<string,string[]>>)InverseOracle("Native").Invoke(null,[f.Oracle])!;
    private static Task EqualNative(Fixture f,Dictionary<string,string[]> expected,long revision)
        =>(Task)InverseOracle("EqualNative").Invoke(null,[f.Oracle,expected,revision])!;
    private static async Task<NpgsqlConnection> Open(bool owner=false)
    {
        var key=owner?"RACKCLICK_TEST_COMPENSATION_OWNER_PG":"RACKCLICK_TEST_COMPENSATION_PG";
        var db=new NpgsqlConnection(Environment.GetEnvironmentVariable(key)??throw new InvalidOperationException("Isolated legacy integration fixture required"));await db.OpenAsync(Ct);
        await using var query=new NpgsqlCommand("SELECT current_user=pg_get_userbyid(datdba) FROM pg_database WHERE datname=current_database()",db);
        Assert.Equal(owner,(bool)(await query.ExecuteScalarAsync(Ct))!);return db;
    }
    private static async Task<object?> Sql(NpgsqlConnection db,NpgsqlTransaction? tx,Fixture f,string sql,params(string,object)[] extras)
    {
        await using var command=new NpgsqlCommand(sql,db,tx);
        foreach(var(n,v)in new[]{("h",f.Actor.HouseId),("a",f.Actor.Id),("c",f.C),("d",f.D),("g",f.G),("p",f.P),("q",f.Q)})command.Parameters.AddWithValue(n,v);
        foreach(var(n,v)in extras)command.Parameters.AddWithValue(n,v);return await command.ExecuteScalarAsync(Ct);
    }
    private static async Task Owner(Fixture f,string sql,params(string,object)[] extras)
    {await using var db=await Open(true);await Sql(db,null,f,sql,extras);}
    private const string Ports="SELECT jsonb_agg(to_jsonb(p) ORDER BY id)::text FROM inventory_port p WHERE p.systemhaus_id=@h AND p.customer_id=@c AND p.device_id=@d AND p.group_id=@g";
    private const string Groups="""
      SELECT jsonb_build_object('formatVersion',1,'complete',true,'systemhausId',@h,'customerId',@c,'deviceId',@d,
        'groups',(SELECT jsonb_agg(to_jsonb(g)ORDER BY id) FROM inventory_port_group g WHERE systemhaus_id=@h AND customer_id=@c AND device_id=@d),
        'ports',(SELECT jsonb_agg(to_jsonb(p)ORDER BY id) FROM inventory_port p WHERE systemhaus_id=@h AND customer_id=@c AND device_id=@d),
        'connections',(SELECT coalesce(jsonb_agg(to_jsonb(w)ORDER BY id),'[]') FROM inventory_connection w WHERE systemhaus_id=@h AND customer_id=@c AND EXISTS(
          SELECT 1 FROM inventory_connection_endpoint e JOIN inventory_port p ON p.id=e.port_id WHERE e.connection_id=w.id AND p.device_id=@d)),
        'connectionEndpoints',(SELECT coalesce(jsonb_agg(to_jsonb(e)ORDER BY connection_id,ordinal),'[]') FROM inventory_connection_endpoint e WHERE systemhaus_id=@h AND customer_id=@c AND EXISTS(
          SELECT 1 FROM inventory_connection_endpoint a JOIN inventory_port p ON p.id=a.port_id WHERE a.connection_id=e.connection_id AND p.device_id=@d)))::text
      """;
    private static Task<object?> Receipt(NpgsqlConnection db,NpgsqlTransaction tx,Fixture f,bool groups,Guid op,Guid request,Guid original,long before,
        string old,string next,Guid added,bool undo)
    {
        Guid[] changed=[];if(!groups){using var body=JsonDocument.Parse(old);changed=body.RootElement.EnumerateArray().Select(v=>v.GetProperty("id").GetGuid()).ToArray();}
        object result=groups?(undo?new{resourceId=f.D,compensatedOperationId=original,compensationKind="groupGrowth",removedPortIds=new[]{added},removedGroupIds=Array.Empty<Guid>()}
            :(object)new{resourceId=f.D,createdIds=new[]{added},removedIds=Array.Empty<Guid>()})
            :(undo?new{resourceId=f.D,compensatedOperationId=original,changedIds=changed}:(object)new{resourceId=f.D,changedIds=changed});
        return Sql(db,tx,f,"""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
          VALUES(@op,@h,@a,@request,@action,@d,
            jsonb_build_object('customerId',@c,'revision',@before,'data',CASE WHEN @groups THEN jsonb_build_object('groupEditEvidence',@old::jsonb)||
              CASE WHEN @undo THEN '{"kind":"groupGrowth"}'::jsonb ELSE '{}'::jsonb END ELSE @old::jsonb END),
            jsonb_build_object('customerId',@c,'revision',@after,'data',CASE WHEN @groups THEN jsonb_build_object('groupEditEvidence',@next::jsonb)||
              CASE WHEN @undo THEN '{"kind":"groupGrowth"}'::jsonb ELSE '{}'::jsonb END ELSE @next::jsonb END));
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
          VALUES(@h,@a,@request,@hash,jsonb_build_object('customerId',@c,'revision',@after,'operationId',@op,'requestId',@request,'result',@result::jsonb));
          UPDATE customer SET revision=@after WHERE systemhaus_id=@h AND id=@c
          """,("op",op),("request",request),("action",undo?"inventory.operations.compensate":groups?"inventory.device.editPortGroups":"inventory.ports.update"),
            ("before",before),("after",before+1),("groups",groups),("undo",undo),("old",old),("next",next),("hash",new string(groups?'a':'A',64)),("result",JsonSerializer.Serialize(result,Json)));
    }
    private static async Task<Scenario> Seed(bool groups,bool oldUndo=false)
    {
        var f=await FixtureSeed();Guid op=Guid.NewGuid(),request=Guid.NewGuid(),added=Guid.NewGuid();
        if(!groups)await Owner(f,"UPDATE inventory_port SET type='rj45_poe',poe=true,watts=0.123456789012345678901234567890123456789,properties='{\"literal\":\"東京\",\"nullable\":null}' WHERE id=@p");
        var nativeBefore=await Native(f);string before,after;
        await using(var db=await Open(true))await using(var tx=await db.BeginTransactionAsync(Ct))
        {
            before=(string)(await Sql(db,tx,f,groups?Groups:Ports))!;
            if(groups)await Sql(db,tx,f,"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label) VALUES(@added,@h,@c,@d,@g,'rj45',5,4,'')",("added",added));
            else await Sql(db,tx,f,"UPDATE inventory_port SET label='Synthetic old after Ω',color='#123456',watts=NULL WHERE systemhaus_id=@h AND customer_id=@c AND device_id=@d AND group_id=@g");
            after=(string)(await Sql(db,tx,f,groups?Groups:Ports))!;await Receipt(db,tx,f,groups,op,request,op,1,before,after,added,false);await tx.CommitAsync(Ct);
        }
        var nativeAfter=await Native(f);Guid causal=op,causalRequest=request;long revision=2;
        if(oldUndo)
        {
            await using var db=await Open(true);await using var tx=await db.BeginTransactionAsync(Ct);
            if(groups)await Sql(db,tx,f,"DELETE FROM inventory_port WHERE id=@added",("added",added));
            else await Sql(db,tx,f,"""
              UPDATE inventory_port p SET label=v.label,status=v.status,color=v.color,face=v.face,type=v.type,poe=v.poe,watts=v.watts
              FROM jsonb_populate_recordset(NULL::inventory_port,@old::jsonb)v WHERE p.id=v.id AND p.systemhaus_id=@h AND p.customer_id=@c
              """,("old",before));
            causal=Guid.NewGuid();causalRequest=Guid.NewGuid();revision=3;await Receipt(db,tx,f,groups,causal,causalRequest,op,2,after,before,added,true);await tx.CommitAsync(Ct);
        }
        return new(f,groups,op,request,causal,causalRequest,revision,before,after,added,nativeBefore,nativeAfter);
    }
    private static async Task<string> History(Scenario s)
    {
        await using var db=await Open();return(string)(await Sql(db,null,s.F,"""
          SELECT encode(sha256(convert_to(jsonb_agg(jsonb_build_object('audit',to_jsonb(a),'receipt',to_jsonb(o))ORDER BY a.id)::text,'UTF8')),'hex')
          FROM audit_event a JOIN operation o ON o.systemhaus_id=a.systemhaus_id AND o.actor_id=a.actor_id AND o.request_id=a.request_id
          WHERE a.systemhaus_id=@h AND a.actor_id=@a AND a.id=ANY(@ids)
          """,("ids",new[]{s.O,s.Causal}.Distinct().ToArray())))!;
    }
    private static async Task<CompensationOperationMetadata> Resolve(Scenario s,Actor? actor=null,Guid? customer=null,Guid? causal=null,long? current=null)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        if(actor is null&&customer is null)await InventoryInverseAuthority.AcquireAsync(db,tx,s.F.Actor,s.F.C,Guid.NewGuid(),Ct);
        var result=await InventoryStore.ResolveInverseCausalAsync(db,tx,actor??s.F.Actor,customer??s.F.C,causal??s.Causal,s.Causal!=s.O,current??s.Revision,Ct);
        await tx.CommitAsync(Ct);return result;
    }
    private static async Task<CompensationOperationMetadata> Metadata(Fixture f,Guid operation)
    {await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var m=await CompensationOperationStore.ResolveOwnByOperationAsync(db,tx,f.Actor.HouseId,f.C,f.Actor.Id,operation,Ct);await tx.CommitAsync(Ct);return m;}
    private static InventoryCommandRequest Request(Guid causal,bool redo)=>new(redo?"operations.redo":"operations.compensate",JsonSerializer.SerializeToElement(new{operationId=causal},Json));
    private static async Task<Guid> NewInverse(Scenario s,Guid causal,bool redo,long revision)
    {
        var f=s.F;var request=Request(causal,redo);var preview=await f.Store.PreviewCompensationV2(f.Actor,f.C,request,revision,Ct);
        Assert.Equal(s.O,preview.OriginalOperationId);Assert.Equal(causal,preview.CausalOperationId);
        Assert.Equal(s.Groups?"legacy_supplement":"legacy_audit_supplement",preview.EvidenceOrigin);
        using var bytes=new MemoryStream();await f.Store.WriteCompensationReservedPortsV2(f.Actor,f.C,preview.PreviewId,bytes,Ct);bytes.Position=0;
        Guid[] ids=(await JsonSerializer.DeserializeAsync<Guid[]>(bytes,Json,Ct))!;Assert.Equal(preview.ReservedCount,ids.LongLength);
        using var ack=new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(new{previewId=preview.PreviewId,expectedRevision=revision,acknowledgedImpact=true,reservedPortIds=ids,acknowledgedReserved=ids.Length>0},Json),false);
        var consent=await f.Store.AcknowledgeCompensationV2(f.Actor,f.C,preview.PreviewId,ack,Ct);Guid requestId=Guid.NewGuid();
        string text=await f.Store.ExecuteCompensationV2(f.Actor,f.C,request,revision,requestId,consent.ConsentId,Ct);using var body=JsonDocument.Parse(text);
        Assert.Equal(revision+1,body.RootElement.GetProperty("revision").GetInt64());Guid operation=body.RootElement.GetProperty("operationId").GetGuid();
        var m=await Metadata(f,operation);Assert.Equal(redo?"redo":"undo",m.Mode);Assert.Equal(s.O,m.OriginalOperationId);Assert.Equal(causal,m.CausalOperationId);
        Assert.Equal("inventory-request-v2-consent",m.DigestProfile);Assert.Equal(consent.ConsentId,m.ConsentId);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(text),JsonNode.Parse(await f.Store.ExecuteCompensationV2(f.Actor,f.C,request,revision,requestId,consent.ConsentId,Ct))));
        return operation;
    }
    [Theory][InlineData(false,false)][InlineData(true,false)][InlineData(false,true)][InlineData(true,true)]
    public async Task SyntheticLegacyOriginalOrOldUndoIntegratesWithNewTypedInverseAndRedo(bool groups,bool oldUndo)
    {
        await using var s=await Seed(groups,oldUndo);string history=await History(s);var causal=await Resolve(s);
        Assert.Equal(s.Causal,causal.OperationId);Assert.Equal(s.O,causal.OriginalOperationId);Assert.Equal(oldUndo?"undo":"original",causal.Mode);
        Assert.Equal(oldUndo?"inventory-request-v1-legacy-undo":"inventory-request-v1",causal.DigestProfile);
        if(oldUndo)
        {Guid r=await NewInverse(s,s.Causal,true,3);await EqualNative(s.F,s.After,4);await NewInverse(s,r,false,4);await EqualNative(s.F,s.Before,5);}
        else
        {Guid u=await NewInverse(s,s.O,false,2);await EqualNative(s.F,s.Before,3);await NewInverse(s,u,true,3);await EqualNative(s.F,s.After,4);}
        Assert.Equal(history,await History(s));
    }
    [Theory][InlineData("actor")][InlineData("customer")][InlineData("house")][InlineData("missing")]
    public async Task ForeignOrMissingOldReceiptIsHiddenWithoutPublishingEvidence(string fault)
    {
        await using var s=await Seed(false);var actor=fault=="actor"?s.F.Actor with{Id=Guid.NewGuid()}:fault=="house"?s.F.Actor with{HouseId=Guid.NewGuid()}:null;
        var error=await Assert.ThrowsAsync<DomainError>(()=>Resolve(s,actor,fault=="customer"?Guid.NewGuid():null,fault=="missing"?Guid.NewGuid():null));Assert.Equal(404,error.Status);
        await using var db=await Open();Assert.Equal(0L,await Sql(db,null,s.F,"SELECT count(*) FROM inventory_compensation_operation_metadata WHERE customer_id=@c"));
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task MissingEditCapabilityIsRejectedBeforeMalformedLegacyBodyCanBeImported(bool groups)
    {
        await using var s=await Seed(groups);
        await Owner(s.F,"DELETE FROM permission_grant WHERE systemhaus_id=@h AND customer_id=@c AND capability='inventory.edit'; UPDATE audit_event SET before_json=jsonb_set(before_json,'{data}','null') WHERE id=@op",("op",s.O));
        var error=await Assert.ThrowsAsync<DomainError>(()=>Resolve(s));Assert.Equal(403,error.Status);
        await using var db=await Open();Assert.Equal(0L,await Sql(db,null,s.F,"SELECT count(*) FROM inventory_compensation_operation_metadata WHERE customer_id=@c"));
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task IncompleteOrMalformedOldEvidenceCannotBeReconstructedFromCurrentRows(bool groups)
    {
        await using var s=await Seed(groups);
        await Owner(s.F,groups?"UPDATE audit_event SET before_json=jsonb_set(before_json,'{data,groupEditEvidence,complete}','false') WHERE id=@op":
            "UPDATE audit_event SET before_json=jsonb_set(before_json,'{data,0}',(before_json#>'{data,0}')||'{\"unknown\":1}') WHERE id=@op",("op",s.O));
        var error=await Assert.ThrowsAsync<DomainError>(()=>Resolve(s));Assert.Equal(422,error.Status);
        await using var db=await Open();Assert.Equal(0L,await Sql(db,null,s.F,"SELECT count(*) FROM inventory_compensation_operation_metadata WHERE customer_id=@c"));
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task LaterCommitCannotRenewTheHistoricalOriginalOrOldUndoFence(bool oldUndo)
    {
        await using var s=await Seed(false,oldUndo);await Owner(s.F,"UPDATE customer SET revision=revision+1 WHERE id=@c");
        var error=await Assert.ThrowsAsync<DomainError>(()=>Resolve(s,current:s.Revision+1));Assert.Equal(409,error.Status);
    }
    [Fact]
    public async Task ExistingValidOwnV2MetadataResolvesWithoutAnotherSupplement()
    {
        await using var f=await FixtureSeed();var payload=(JsonObject)Forward("Payload").Invoke(null,[f.Value,"ports.update"])!;
        var result=await(Task<JsonObject>)Forward("ExecuteOriginal").Invoke(null,[f.Value,"ports.update",payload])!;Guid op=result["operationId"]!.GetValue<Guid>();var original=await Metadata(f,op);
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.C,Guid.NewGuid(),Ct);
        Assert.Equal(original,await InventoryStore.ResolveInverseCausalAsync(db,tx,f.Actor,f.C,op,false,2,Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task CorruptOwnV2MetadataNeverFallsBackToItsLegacyAuditBody()
    {
        await using var f=await FixtureSeed();var payload=(JsonObject)Forward("Payload").Invoke(null,[f.Value,"ports.update"])!;
        var result=await(Task<JsonObject>)Forward("ExecuteOriginal").Invoke(null,[f.Value,"ports.update",payload])!;Guid op=result["operationId"]!.GetValue<Guid>();
        await Owner(f,"UPDATE inventory_compensation_operation_metadata SET metadata_sha256=repeat('0',64) WHERE operation_id=@op",("op",op));
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.C,Guid.NewGuid(),Ct);
        var error=await Assert.ThrowsAsync<DomainError>(()=>InventoryStore.ResolveInverseCausalAsync(db,tx,f.Actor,f.C,op,false,2,Ct));Assert.Equal(409,error.Status);await tx.RollbackAsync(Ct);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task NativeRawOrGroupMarkerWithoutMetadataCannotDowngradeToLegacy(bool groups)
    {
        await using var s=await Seed(groups);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await InventoryInverseAuthority.AcquireAsync(db,tx,s.F.Actor,s.F.C,Guid.NewGuid(),Ct);
        if(groups)
        {
            var import=await CompensationGroupLegacyAdapter.PrepareAsync(db,tx,s.F.Actor.HouseId,s.F.C,s.F.Actor.Id,s.O,s.O,2,Ct);
            await CompensationGroupEvidenceRepository.SealLegacyAsync(db,tx,import.Draft,s.F.Actor.Id,s.O,import.SourceRequest,import.BeforeRevision,import.AfterRevision,import.LegacyBinding,Ct);
        }
        else await CompensationJournalLegacyAdapter.PrepareAsync(db,tx,s.F.Actor.HouseId,s.F.C,s.F.Actor.Id,s.O,s.O,2,Ct);
        var error=await Assert.ThrowsAsync<DomainError>(()=>InventoryStore.ResolveInverseCausalAsync(db,tx,s.F.Actor,s.F.C,s.O,false,2,Ct));Assert.Equal(409,error.Status);
        await tx.RollbackAsync(Ct);
    }
}
