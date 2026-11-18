using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// One compatibility regression only. Historical O/U are the existing explicitly
// SYNTHETIC old-writer fixture, not real forward executions. Its placeholder U
// request hash is replaced with the exact v1 intent hash BEFORE import; this does
// not rewrite a real history or change metadata after publication. The importer
// and cancellation/recovery are the actual server methods under runtime grants.
public sealed class LegacyCommittedCancellationRegressionTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static T Get<T>(object value,string name)=>(T)value.GetType().GetProperty(name)!.GetValue(value)!;
    private static MethodInfo Legacy(string name)=>typeof(CompensationLegacyInverseIntegrationTests).GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static)!;
    [Fact]
    public async Task CancellingTheSameImportedConfirmedV1UndoReturnsItsReceiptWithoutNewConsent()
    {
        var seed=(Task)Legacy("Seed").Invoke(null,[false,true])!;await seed;
        object scenario=seed.GetType().GetProperty("Result")!.GetValue(seed)!;
        await using var disposal=(IAsyncDisposable)scenario;
        object f=Get<object>(scenario,"F"),originalFixture=Get<object>(f,"Value");
        var actor=Get<Actor>(f,"Actor");Guid customer=Get<Guid>(f,"C"),original=Get<Guid>(scenario,"O"),undo=Get<Guid>(scenario,"Causal"),requestId=Get<Guid>(scenario,"CausalRequest");
        var source=Get<NpgsqlDataSource>(originalFixture,"Source");
        var request=new InventoryCommandRequest("operations.compensate",JsonSerializer.SerializeToElement(new{operationId=original}));
        string hash=InventoryStore.RequestDigest(customer,request,2);
        await using var owner=new NpgsqlConnection(Environment.GetEnvironmentVariable("RACKCLICK_TEST_COMPENSATION_OWNER_PG"));await owner.OpenAsync(Ct);
        await using(var intent=new NpgsqlCommand("UPDATE operation SET request_hash=@hash WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@q",owner))
        {
            intent.Parameters.AddWithValue("hash",hash);intent.Parameters.AddWithValue("h",actor.HouseId);intent.Parameters.AddWithValue("a",actor.Id);intent.Parameters.AddWithValue("q",requestId);
            Assert.Equal(1,await intent.ExecuteNonQueryAsync(Ct));
        }
        // This imports the own O + already confirmed old U and publishes their
        // typed metadata/supplement. A new inverse is never executed here.
        var imported=(Task)Legacy("Resolve").Invoke(null,[scenario,null,null,null,null])!;await imported;
        var cancellation=new OperationCancellation(source);
        var result=JsonNode.Parse(await cancellation.Cancel(actor,customer,request,2,requestId,Ct))!;
        Assert.Equal("committed",result["state"]!.GetValue<string>());
        Assert.Equal(undo,result["operation"]!["operationId"]!.GetValue<Guid>());
        Assert.Equal(3,result["revision"]!.GetValue<long>());
        await using var count=new NpgsqlCommand("SELECT count(*) FROM operation_cancellation WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@q",owner);
        count.Parameters.AddWithValue("h",actor.HouseId);count.Parameters.AddWithValue("a",actor.Id);count.Parameters.AddWithValue("q",requestId);
        Assert.Equal(0L,await count.ExecuteScalarAsync(Ct));
    }
}
