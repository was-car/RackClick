using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Independent controller review. Reuses only the fresh synthetic forward seed;
// all O/preview/ACK/U/R/status/cancel calls use public InventoryStore methods.
// Owner changes are deliberate corruption/expiry/revocation fixtures. No audit,
// operation, consent or evidence body is supplied by this test as fake history.
public sealed class InverseControllerReviewTests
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
    private static MethodInfo Forward(string name)=>typeof(CompensationForwardCaptureIntegrationTests).GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static)!;
    private static async Task<Fixture> Seed()
    {var task=(Task)Forward("Seed").Invoke(null,null)!;await task;return new(task.GetType().GetProperty("Result")!.GetValue(task)!);}
    private static async Task<object?> Owner(string sql,params(string,object)[] values)
    {
        await using var db=new NpgsqlConnection(Environment.GetEnvironmentVariable("RACKCLICK_TEST_COMPENSATION_OWNER_PG")??throw new InvalidOperationException("Isolated fixture required"));
        await db.OpenAsync(Ct);await using var query=new NpgsqlCommand(sql,db);foreach(var(name,value)in values)query.Parameters.AddWithValue(name,value);return await query.ExecuteScalarAsync(Ct);
    }
    private sealed record Original(string Command,JsonObject Payload,JsonObject Receipt)
    {public Guid Operation=>Receipt["operationId"]!.GetValue<Guid>();public Guid Request=>Receipt["requestId"]!.GetValue<Guid>();}
    private sealed record Plan(InventoryCommandRequest Request,long Expected,CompensationV2Preview Preview,Guid Consent,Guid RequestId);
    private static async Task<Original> CreateOriginal(Fixture f,string command)
    {
        var payload=(JsonObject)Forward("Payload").Invoke(null,[f.Value,command])!;
        var receipt=await(Task<JsonObject>)Forward("ExecuteOriginal").Invoke(null,[f.Value,command,payload])!;
        return new(command,payload,receipt);
    }
    private static async Task<Plan> Prepare(Fixture f,Guid causal,bool redo,long expected,bool acknowledge=true)
    {
        var request=new InventoryCommandRequest(redo?"operations.redo":"operations.compensate",JsonSerializer.SerializeToElement(new{operationId=causal},Json));
        var preview=await f.Store.PreviewCompensationV2(f.Actor,f.Customer,request,expected,Ct);
        if(!acknowledge)return new(request,expected,preview,Guid.Empty,Guid.NewGuid());
        using var output=new MemoryStream();await f.Store.WriteCompensationReservedPortsV2(f.Actor,f.Customer,preview.PreviewId,output,Ct);output.Position=0;
        var ids=await JsonSerializer.DeserializeAsync<Guid[]>(output,Json,Ct)??throw new InvalidOperationException();
        using var body=new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(new{previewId=preview.PreviewId,expectedRevision=expected,acknowledgedImpact=true,reservedPortIds=ids,acknowledgedReserved=ids.Length>0},Json));
        var consent=await f.Store.AcknowledgeCompensationV2(f.Actor,f.Customer,preview.PreviewId,body,Ct);
        return new(request,expected,preview,consent.ConsentId,Guid.NewGuid());
    }
    private static Task<string> Execute(Fixture f,Plan p)=>f.Store.ExecuteCompensationV2(f.Actor,f.Customer,p.Request,p.Expected,p.RequestId,p.Consent,Ct);
    private static Task Revoke(Fixture f,string capability)=>Owner("DELETE FROM permission_grant p USING user_group_member m WHERE p.systemhaus_id=@h AND p.customer_id=@c AND p.user_group_id=m.group_id AND m.user_id=@a AND p.capability=@cap",
        ("h",f.Actor.HouseId),("c",f.Customer),("a",f.Actor.Id),("cap",capability));
    private static async Task Status(Fixture f,Guid request,Guid operation)
    {
        var result=JsonNode.Parse(await f.Store.Operation(f.Actor,f.Customer,request,Ct))!;
        Assert.Equal("committed",result["state"]!.GetValue<string>());
        Assert.Equal(operation,result["operation"]!["operationId"]!.GetValue<Guid>());
    }
    private static async Task Domain(Task<string> task,int status,string? code=null)
    {var error=await Assert.ThrowsAsync<DomainError>(async()=>await task);Assert.Equal(status,error.Status);if(code is not null)Assert.Equal(code,error.Code);}
    private static async Task Expire(Fixture f,Plan p)
    {
        await Owner("WITH stamp AS MATERIALIZED(SELECT clock_timestamp()-interval '600 seconds' v) UPDATE inventory_compensation_preview SET issued_at=stamp.v,expires_at=stamp.v+interval '300 seconds' FROM stamp WHERE preview_id=@id",("id",p.Preview.PreviewId));
        await Owner("UPDATE inventory_compensation_consent c SET expires_at=p.expires_at,acknowledged_at=p.issued_at+interval '1 second' FROM inventory_compensation_preview p WHERE c.preview_id=p.preview_id AND p.preview_id=@id",("id",p.Preview.PreviewId));
    }
    [Fact]public async Task OriginalStatusStillReadableWithReadAfterEditRevocation()
    {
        await using var f=await Seed();var o=await CreateOriginal(f,"site.update");await Revoke(f,Capabilities.InventoryEdit);
        await Status(f,o.Request,o.Operation);
    }
    [Fact]public async Task OwnInverseStatusUsesReadWhileReplayAndCancelStillRequireItsWriteEffect()
    {
        await using var f=await Seed();var o=await CreateOriginal(f,"device.create");var p=await Prepare(f,o.Operation,false,2);
        var receipt=JsonNode.Parse(await Execute(f,p))!;await Revoke(f,Capabilities.InventoryDelete);
        await Status(f,p.RequestId,receipt["operationId"]!.GetValue<Guid>());
        await Domain(Execute(f,p),403,"forbidden");
        await Domain(f.Store.CancelCompensationV2(f.Actor,f.Customer,p.Request,2,p.RequestId,p.Consent,Ct),403,"forbidden");
    }
    [Fact]public async Task OwnCommittedStatusDoesNotRequireThePrivateSourceToRemainPresent()
    {
        await using var f=await Seed();var o=await CreateOriginal(f,"device.createFromPrivateTemplate");
        await Owner("DELETE FROM user_device_template WHERE systemhaus_id=@h AND owner_id=@a AND id=@id",("h",f.Actor.HouseId),("a",f.Actor.Id),("id",f.Get<Guid>("PrivateTemplate")));
        await Status(f,o.Request,o.Operation);
        await Domain(f.Store.Execute(f.Actor,f.Customer,new(o.Command,JsonSerializer.SerializeToElement(o.Payload,Json)),1,o.Request,Ct),404,"not_found");
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task ACommittedV2ReceiptWithoutItsMetadataCannotMasqueradeAsLegacyStatus(bool redo)
    {
        await using var f=await Seed();var o=await CreateOriginal(f,"device.create");var p=await Prepare(f,o.Operation,false,2);
        var receipt=JsonNode.Parse(await Execute(f,p))!;
        if(redo){p=await Prepare(f,receipt["operationId"]!.GetValue<Guid>(),true,3);receipt=JsonNode.Parse(await Execute(f,p))!;}
        await Owner("DELETE FROM inventory_compensation_operation_metadata WHERE operation_id=@op",("op",receipt["operationId"]!.GetValue<Guid>()));
        await Domain(f.Store.Operation(f.Actor,f.Customer,p.RequestId,Ct),409);
    }
    [Fact]public async Task ExpiredUncertainConsentCanStillBeCancelledWithoutApplyingOrConsumingIt()
    {
        await using var f=await Seed();var o=await CreateOriginal(f,"device.create");var p=await Prepare(f,o.Operation,false,2);await Expire(f,p);
        var cancelled=JsonNode.Parse(await f.Store.CancelCompensationV2(f.Actor,f.Customer,p.Request,2,p.RequestId,p.Consent,Ct))!;
        Assert.Equal("cancelled",cancelled["state"]!.GetValue<string>());
        Assert.Equal(0L,await Owner("SELECT count(*) FROM inventory_compensation_consent_use WHERE consent_id=@id",("id",p.Consent)));
        await Domain(Execute(f,p),409,"operation_cancelled");
    }
    [Fact]public async Task ConfirmedReplaySurvivesConsumedConsentExpiryAndIssuerRotation()
    {
        await using var f=await Seed();var o=await CreateOriginal(f,"device.create");var p=await Prepare(f,o.Operation,false,2);
        string committed=await Execute(f,p);await Expire(f,p);f.Store.InvalidateCompensationConsentsAfterRestore();
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(committed),JsonNode.Parse(await Execute(f,p))));
    }
    private sealed class SlowBody(byte[] bytes):MemoryStream(bytes)
    {
        public bool ReadStarted{get;private set;}
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken token=default)
        {if(!ReadStarted){ReadStarted=true;await Task.Delay(TimeSpan.FromSeconds(4),token);}return await base.ReadAsync(buffer,token);}
    }
    [Theory][InlineData("device.create")][InlineData("device.editPortGroups")]
    public async Task AcknowledgementMustStillBeUnexpiredAfterReadingItsCompleteBody(string command)
    {
        await using var f=await Seed();var o=await CreateOriginal(f,command);var p=await Prepare(f,o.Operation,false,2,false);
        Assert.Equal(0,p.Preview.ReservedCount);
        await Owner("WITH stamp AS MATERIALIZED(SELECT clock_timestamp()+interval '3 seconds' v) UPDATE inventory_compensation_preview SET issued_at=stamp.v-interval '300 seconds',expires_at=stamp.v FROM stamp WHERE preview_id=@id",("id",p.Preview.PreviewId));
        using var body=new SlowBody(JsonSerializer.SerializeToUtf8Bytes(new{previewId=p.Preview.PreviewId,expectedRevision=2,acknowledgedImpact=true,reservedPortIds=Array.Empty<Guid>(),acknowledgedReserved=false},Json));
        var error=await Assert.ThrowsAsync<DomainError>(()=>f.Store.AcknowledgeCompensationV2(f.Actor,f.Customer,p.Preview.PreviewId,body,Ct));
        Assert.True(body.ReadStarted);Assert.Equal(409,error.Status);
        Assert.Equal(0L,await Owner("SELECT count(*) FROM inventory_compensation_consent WHERE preview_id=@id",("id",p.Preview.PreviewId)));
    }
    [Fact]public async Task NativeRestoreRejectsItsUuidOccupiedInAnotherCustomerBeforeConsumingConsent()
    {
        await using var f=await Seed();var o=await CreateOriginal(f,"device.delete");var p=await Prepare(f,o.Operation,false,2);
        Guid otherCustomer=Guid.NewGuid(),otherRack=Guid.NewGuid(),device=f.Get<Guid[]>("Devices")[0];
        await Owner("INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'Isolated UUID collision',1); INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,size_u) VALUES(@r,@h,@c,'Isolated rack',42); INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order) VALUES(@d,@h,@c,'rackEquipment',@r,'Isolated occupant',1,0)",
            ("h",f.Actor.HouseId),("c",otherCustomer),("r",otherRack),("d",device));
        await Domain(Execute(f,p),409);
        Assert.Equal(0L,await Owner("SELECT count(*) FROM inventory_compensation_consent_use WHERE consent_id=@id",("id",p.Consent)));
        Assert.Equal(otherCustomer,await Owner("SELECT customer_id FROM inventory_device WHERE id=@d",("d",device)));
        Assert.Equal(2L,await Owner("SELECT revision FROM customer WHERE id=@c",("c",f.Customer)));
    }
}
