using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Real original and inverse API calls. Owner only changes synthetic grants or
// reads an independent SQL oracle. No private store/transaction is substituted.
public sealed class CompensationControlIntegrationTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    private sealed class Fixture(object value):IAsyncDisposable
    {
        public object Value=>value;
        public T Get<T>(string name)=>(T)value.GetType().GetProperty(name)!.GetValue(value)!;
        public Actor Actor=>Get<Actor>("Actor");public Guid Customer=>Get<Guid>("Customer");public InventoryStore Store=>Get<InventoryStore>("Store");
        public ValueTask DisposeAsync()=>((IAsyncDisposable)value).DisposeAsync();
    }
    private static MethodInfo Method(string name)=>typeof(CompensationForwardCaptureIntegrationTests).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic)!;
    private static async Task<Fixture> Seed()
    {var task=(Task)Method("Seed").Invoke(null,null)!;await task;return new(task.GetType().GetProperty("Result")!.GetValue(task)!);}
    private static async Task<object?> Sql(bool owner,string sql,params(string,object)[] values)
    {
        await using var db=new NpgsqlConnection(Environment.GetEnvironmentVariable(owner?"RACKCLICK_TEST_COMPENSATION_OWNER_PG":"RACKCLICK_TEST_COMPENSATION_PG"));
        await db.OpenAsync(Ct);await using var command=new NpgsqlCommand(sql,db);foreach(var(name,value)in values)command.Parameters.AddWithValue(name,value);
        return await command.ExecuteScalarAsync(Ct);
    }
    private sealed record Plan(InventoryCommandRequest Request,CompensationV2Preview Preview,Guid Consent,Guid RequestId);
    private static async Task<Plan> PlanUndo(Fixture f,string command="device.create")
    {
        var payload=(JsonObject)Method("Payload").Invoke(null,[f.Value,command])!;
        var original=await(Task<JsonObject>)Method("ExecuteOriginal").Invoke(null,[f.Value,command,payload])!;
        var request=new InventoryCommandRequest("operations.compensate",JsonSerializer.SerializeToElement(new{operationId=original["operationId"]!.GetValue<Guid>()},Json));
        return await PreparePlan(f,request,2);
    }
    private static async Task<Plan> PreparePlan(Fixture f,InventoryCommandRequest request,long expected)
    {
        var preview=await f.Store.PreviewCompensationV2(f.Actor,f.Customer,request,expected,Ct);
        using var ids=new MemoryStream();await f.Store.WriteCompensationReservedPortsV2(f.Actor,f.Customer,preview.PreviewId,ids,Ct);ids.Position=0;
        var reserved=await JsonSerializer.DeserializeAsync<Guid[]>(ids,Json,Ct)??throw new InvalidOperationException();
        using var body=new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(new{previewId=preview.PreviewId,expectedRevision=expected,
            acknowledgedImpact=true,reservedPortIds=reserved,acknowledgedReserved=reserved.Length>0},Json));
        var consent=await f.Store.AcknowledgeCompensationV2(f.Actor,f.Customer,preview.PreviewId,body,Ct);
        return new(request,preview,consent.ConsentId,Guid.NewGuid());
    }
    private static async Task<long> Count(Fixture f,string table)=>
        (long)(await Sql(false,$"SELECT count(*) FROM public.{table} WHERE systemhaus_id=@h AND actor_id=@a",("h",f.Actor.HouseId),("a",f.Actor.Id)))!;
    private static async Task<long> Revision(Fixture f)=>(long)(await Sql(false,"SELECT revision FROM customer WHERE systemhaus_id=@h AND id=@c",("h",f.Actor.HouseId),("c",f.Customer)))!;
    private static async Task Cancelled(Fixture f,Plan p)
    {
        string result=await f.Store.CancelCompensationV2(f.Actor,f.Customer,p.Request,2,p.RequestId,p.Consent,Ct);
        using var doc=JsonDocument.Parse(result);Assert.Equal("cancelled",doc.RootElement.GetProperty("state").GetString());Assert.Equal(2L,await Revision(f));
        Assert.Equal(1L,await Count(f,"operation_cancellation"));Assert.Equal(1L,await Count(f,"inventory_compensation_operation_metadata"));
        var error=await Assert.ThrowsAsync<DomainError>(()=>f.Store.ExecuteCompensationV2(f.Actor,f.Customer,p.Request,2,p.RequestId,p.Consent,Ct));
        Assert.Equal(409,error.Status);Assert.Equal("operation_cancelled",error.Code);
    }
    [Fact]public async Task CancelBeforeInverseCreatesTombstoneWithoutInventingCommit()
    {await using var f=await Seed();var p=await PlanUndo(f);await Cancelled(f,p);}
    [Fact]public async Task CancelReplayDoesNotInsertAnotherAuditOrCancellation()
    {
        await using var f=await Seed();var p=await PlanUndo(f);await Cancelled(f,p);long audit=await Count(f,"audit_event");
        await Cancelled(f,p);Assert.Equal(audit,await Count(f,"audit_event"));
    }
    [Fact]public async Task CancelAfterCommitReturnsReceiptInsteadOfReversingIt()
    {
        await using var f=await Seed();var p=await PlanUndo(f);string receipt=await f.Store.ExecuteCompensationV2(f.Actor,f.Customer,p.Request,2,p.RequestId,p.Consent,Ct);
        string result=await f.Store.CancelCompensationV2(f.Actor,f.Customer,p.Request,2,p.RequestId,p.Consent,Ct);
        using var actual=JsonDocument.Parse(result);Assert.Equal("committed",actual.RootElement.GetProperty("state").GetString());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(receipt),JsonNode.Parse(actual.RootElement.GetProperty("operation").GetRawText())));
        Assert.Equal(3L,await Revision(f));Assert.Equal(0L,await Count(f,"operation_cancellation"));
    }
    [Fact]public async Task CancelSameRequestDifferentConsentIsRejected()
    {
        await using var f=await Seed();var p=await PlanUndo(f);await Cancelled(f,p);
        var error=await Assert.ThrowsAsync<DomainError>(()=>f.Store.CancelCompensationV2(f.Actor,f.Customer,p.Request,2,p.RequestId,Guid.NewGuid(),Ct));
        Assert.Equal("request_id_reused",error.Code);Assert.Equal(1L,await Count(f,"operation_cancellation"));
    }
    [Fact]public async Task CancelRequiresInverseEffectCapabilityBeforeWriting()
    {
        await using var f=await Seed();var p=await PlanUndo(f);
        await Sql(true,"DELETE FROM permission_grant p USING user_group_member m WHERE p.systemhaus_id=@h AND p.customer_id=@c AND p.user_group_id=m.group_id AND m.user_id=@a AND p.capability=@cap",
            ("h",f.Actor.HouseId),("c",f.Customer),("a",f.Actor.Id),("cap",Capabilities.InventoryDelete));
        var error=await Assert.ThrowsAsync<DomainError>(()=>f.Store.CancelCompensationV2(f.Actor,f.Customer,p.Request,2,p.RequestId,p.Consent,Ct));
        Assert.Equal(403,error.Status);Assert.Equal(0L,await Count(f,"operation_cancellation"));Assert.Equal(2L,await Revision(f));
    }
    [Fact]public async Task ResultQueryKeepsReadButReplayAndCancellationRequireCurrentWrite()
    {
        await using var f=await Seed();var p=await PlanUndo(f);string receipt=await f.Store.ExecuteCompensationV2(f.Actor,f.Customer,p.Request,2,p.RequestId,p.Consent,Ct);
        await Sql(true,"DELETE FROM permission_grant p USING user_group_member m WHERE p.systemhaus_id=@h AND p.customer_id=@c AND p.user_group_id=m.group_id AND m.user_id=@a AND p.capability=@cap",
            ("h",f.Actor.HouseId),("c",f.Customer),("a",f.Actor.Id),("cap",Capabilities.InventoryDelete));
        // Contract52 explicitly distinguishes a result query from resubmission.
        using var status=JsonDocument.Parse(await f.Store.Operation(f.Actor,f.Customer,p.RequestId,Ct));
        Assert.Equal("committed",status.RootElement.GetProperty("state").GetString());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(receipt),JsonNode.Parse(status.RootElement.GetProperty("operation").GetRawText())));
        var replay=await Assert.ThrowsAsync<DomainError>(()=>f.Store.ExecuteCompensationV2(f.Actor,f.Customer,p.Request,2,p.RequestId,p.Consent,Ct));Assert.Equal(403,replay.Status);
        var cancel=await Assert.ThrowsAsync<DomainError>(()=>f.Store.CancelCompensationV2(f.Actor,f.Customer,p.Request,2,p.RequestId,p.Consent,Ct));Assert.Equal(403,cancel.Status);
    }
    [Fact]public async Task EpochChangeInvalidatesPendingButPreservesConfirmedReplay()
    {
        await using var f=await Seed();var p=await PlanUndo(f);string receipt=await f.Store.ExecuteCompensationV2(f.Actor,f.Customer,p.Request,2,p.RequestId,p.Consent,Ct);
        f.Store.InvalidateCompensationConsentsAfterRestore();
        string replay=await f.Store.ExecuteCompensationV2(f.Actor,f.Customer,p.Request,2,p.RequestId,p.Consent,Ct);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(receipt),JsonNode.Parse(replay)));Assert.Equal(3L,await Revision(f));
    }
    [Fact]public async Task PendingConsentIsInvalidAfterEpochChange()
    {
        await using var f=await Seed();var p=await PlanUndo(f);f.Store.InvalidateCompensationConsentsAfterRestore();
        var error=await Assert.ThrowsAsync<DomainError>(()=>f.Store.ExecuteCompensationV2(f.Actor,f.Customer,p.Request,2,p.RequestId,p.Consent,Ct));
        Assert.Equal(404,error.Status);Assert.Equal(2L,await Revision(f));Assert.Equal(0L,await Count(f,"inventory_compensation_consent_use"));
    }
    [Fact]public async Task ImpactListsEveryCreatedNativeIdentityAndItsUndoDirection()
    {
        await using var f=await Seed();var p=await PlanUndo(f);
        Guid original=p.Preview.OriginalOperationId;
        Guid device=(Guid)(await Sql(false,"SELECT resource_id FROM inventory_compensation_operation_metadata WHERE operation_id=@op",("op",original)))!;
        string expected=(string)(await Sql(false,"""
          SELECT jsonb_agg(jsonb_build_object('table',t,'id',id) ORDER BY t,id)::text FROM(
            SELECT 'inventory_device' t,id FROM inventory_device WHERE id=@d
            UNION ALL SELECT 'inventory_port_group',id FROM inventory_port_group WHERE device_id=@d
            UNION ALL SELECT 'inventory_port',id FROM inventory_port WHERE device_id=@d) x
          """,("d",device)))!;
        using var output=new MemoryStream();await f.Store.WriteCompensationImpactV2(f.Actor,f.Customer,p.Preview.PreviewId,output,Ct);output.Position=0;
        using var doc=await JsonDocument.ParseAsync(output,cancellationToken:Ct);
        Assert.Equal(2,doc.RootElement.GetProperty("formatVersion").GetInt32());Assert.Equal("undoV2",doc.RootElement.GetProperty("direction").GetString());
        var changes=doc.RootElement.GetProperty("changes");Assert.Equal(p.Preview.ImpactCount,changes.GetArrayLength());
        using var wanted=JsonDocument.Parse(expected);
        var actualKeys=changes.EnumerateArray().Select(x=>x.GetProperty("table").GetString()+"/"+x.GetProperty("id").GetGuid().ToString("D")).Order().ToArray();
        var expectedKeys=wanted.RootElement.EnumerateArray().Select(x=>x.GetProperty("table").GetString()+"/"+x.GetProperty("id").GetGuid().ToString("D")).Order().ToArray();
        Assert.Equal(expectedKeys,actualKeys);
        foreach(var row in changes.EnumerateArray())
        {Assert.Equal("delete",row.GetProperty("effect").GetString());Assert.Equal(JsonValueKind.Object,row.GetProperty("before").ValueKind);Assert.Equal(JsonValueKind.Null,row.GetProperty("after").ValueKind);}
        Assert.Equal(2L,await Revision(f));Assert.Equal(0L,await Count(f,"inventory_compensation_consent_use"));
    }
    [Fact]public async Task EligibilityReconstructsOriginalUndoRedoFromServerWithoutPublishingAnotherPreview()
    {
        await using var f=await Seed();var p=await PlanUndo(f);long previews=await Count(f,"inventory_compensation_preview");
        var first=await f.Store.ReadCompensationEligibilityV2(f.Actor,f.Customer,Ct);
        Assert.Equal(2,first.FormatVersion);Assert.True(first.CanUndo);Assert.False(first.CanRedo);Assert.Equal(p.Preview.CausalOperationId,first.CausalOperationId);
        Assert.Equal(previews,await Count(f,"inventory_compensation_preview"));
        using var undo=JsonDocument.Parse(await f.Store.ExecuteCompensationV2(f.Actor,f.Customer,p.Request,2,p.RequestId,p.Consent,Ct));
        Guid undoId=undo.RootElement.GetProperty("operationId").GetGuid();
        var next=await f.Store.ReadCompensationEligibilityV2(f.Actor,f.Customer,Ct);
        Assert.False(next.CanUndo);Assert.True(next.CanRedo);Assert.Equal(undoId,next.CausalOperationId);Assert.Equal(p.Preview.OriginalOperationId,next.OriginalOperationId);
        Assert.Equal(previews,await Count(f,"inventory_compensation_preview"));
        var request=new InventoryCommandRequest("operations.redo",JsonSerializer.SerializeToElement(new{operationId=undoId},Json));
        var plan=await PreparePlan(f,request,3);
        using var redo=JsonDocument.Parse(await f.Store.ExecuteCompensationV2(f.Actor,f.Customer,request,3,plan.RequestId,plan.Consent,Ct));
        var last=await f.Store.ReadCompensationEligibilityV2(f.Actor,f.Customer,Ct);
        Assert.True(last.CanUndo);Assert.False(last.CanRedo);Assert.Equal(redo.RootElement.GetProperty("operationId").GetGuid(),last.CausalOperationId);
        Assert.Equal(4,last.Revision);
    }
    [Fact]public async Task EligibilityRemainsReadableButUnavailableWhenWriteIsRevoked()
    {
        await using var f=await Seed();var p=await PlanUndo(f);
        await Sql(true,"DELETE FROM permission_grant p USING user_group_member m WHERE p.systemhaus_id=@h AND p.customer_id=@c AND p.user_group_id=m.group_id AND m.user_id=@a AND p.capability=@cap",
            ("h",f.Actor.HouseId),("c",f.Customer),("a",f.Actor.Id),("cap",Capabilities.InventoryDelete));
        long previews=await Count(f,"inventory_compensation_preview");
        var result=await f.Store.ReadCompensationEligibilityV2(f.Actor,f.Customer,Ct);
        Assert.False(result.CanUndo);Assert.False(result.CanRedo);Assert.Equal("forbidden",result.UnavailableCode);
        Assert.Equal(previews,await Count(f,"inventory_compensation_preview"));Assert.Equal(2,result.Revision);
    }
}
