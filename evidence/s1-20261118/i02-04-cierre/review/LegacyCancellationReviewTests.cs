using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Separate negative: the public legacy cancellation method used by HTTP when
// no consent header is supplied must not reinterpret a captured-v2 source.
public sealed class LegacyCancellationReviewTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static MethodInfo Method(string name)=>typeof(CompensationForwardCaptureIntegrationTests).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic)!;
    private static T Property<T>(object fixture,string name)=>(T)fixture.GetType().GetProperty(name)!.GetValue(fixture)!;
    [Fact]
    public async Task LegacyCancellationCannotAdmitModernUndoWithEditWhenTheEffectRequiresDelete()
    {
        var task=(Task)Method("Seed").Invoke(null,null)!;await task;object fixture=task.GetType().GetProperty("Result")!.GetValue(task)!;
        await using var disposal=(IAsyncDisposable)fixture;
        var actor=Property<Actor>(fixture,"Actor");Guid customer=Property<Guid>(fixture,"Customer");
        var payload=(JsonObject)Method("Payload").Invoke(null,[fixture,"device.create"])!;
        var original=await(Task<JsonObject>)Method("ExecuteOriginal").Invoke(null,[fixture,"device.create",payload])!;
        await using var owner=new NpgsqlConnection(Environment.GetEnvironmentVariable("RACKCLICK_TEST_COMPENSATION_OWNER_PG"));await owner.OpenAsync(Ct);
        await using(var revoke=new NpgsqlCommand("DELETE FROM permission_grant p USING user_group_member m WHERE p.systemhaus_id=@h AND p.customer_id=@c AND p.user_group_id=m.group_id AND m.user_id=@a AND p.capability=@cap",owner))
        {
            revoke.Parameters.AddWithValue("h",actor.HouseId);revoke.Parameters.AddWithValue("c",customer);
            revoke.Parameters.AddWithValue("a",actor.Id);revoke.Parameters.AddWithValue("cap",Capabilities.InventoryDelete);await revoke.ExecuteNonQueryAsync(Ct);
        }
        var undo=new InventoryCommandRequest("operations.compensate",JsonSerializer.SerializeToElement(new{operationId=original["operationId"]!.GetValue<Guid>()}));
        Guid request=Guid.NewGuid();
        var cancellation=new OperationCancellation(Property<NpgsqlDataSource>(fixture,"Source"));
        await Assert.ThrowsAsync<DomainError>(()=>cancellation.Cancel(actor,customer,undo,2,request,Ct));
        await using var count=new NpgsqlCommand("SELECT count(*) FROM operation_cancellation WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@q",owner);
        count.Parameters.AddWithValue("h",actor.HouseId);count.Parameters.AddWithValue("a",actor.Id);count.Parameters.AddWithValue("q",request);
        Assert.Equal(0L,await count.ExecuteScalarAsync(Ct));
    }
}
