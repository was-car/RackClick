using System.Diagnostics;
using System.Net;
using System.Text.Json.Nodes;
using Npgsql;
using Xunit;
using Harness = RackClick.Quality.Tests.InventoryDataAdministrationTests.Harness;

namespace RackClick.Quality.Tests;

[Collection("MfaHttp")]
public sealed class InventorySnapshotConcurrencyTests
{
    [Fact]
    public async Task SnapshotListRejectsInvalidOwnedReceiptMetadataInsteadOfReturningAnInvalidDto()
    {
        await using var h=await Harness.Create();Guid customer=Guid.NewGuid(),request=Guid.NewGuid();
        await h.Lab.Execute("INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'Snapshot metadata validation fixture',1)",("c",customer),("h",h.Lab.House));
        string path=$"/api/v1/customers/{customer:D}/snapshots";
        using(var created=await h.Send("POST",path,new{label="Metadata validation"},1,request))Assert.Equal(HttpStatusCode.OK,created.StatusCode);
        // Fault injection by the fixture owner, never a production mutation path.
        await h.Lab.Execute("UPDATE operation SET result_json=jsonb_set(result_json,'{archive,sha256}',to_jsonb('invalid-hash-fixture'::text)) WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@r",("h",h.Lab.House),("a",h.Lab.Admin.Id),("r",request));
        using var response=await h.Send("GET",path);
        Assert.Equal(HttpStatusCode.NotFound,response.StatusCode);
        Assert.DoesNotContain("invalid-hash-fixture",await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),StringComparison.Ordinal);
    }

    [Fact]
    public async Task SnapshotListCountAndPageObserveOneSqlStatementSnapshotDuringConcurrentCreate()
    {
        await using var h=await Harness.Create();
        Guid customer=Guid.NewGuid();
        await h.Lab.Execute("INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'Snapshot page race fixture',1)",("c",customer),("h",h.Lab.House));
        string path=$"/api/v1/customers/{customer:D}/snapshots";
        string database=new NpgsqlConnectionStringBuilder(h.Lab.RuntimeConnection).Database!;
        var reached=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var released=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int intercepted=0;Exception? callbackFailure=null;
        using var listener=new ActivityListener
        {
            ShouldListenTo=source=>source.Name=="Npgsql",
            Sample=(ref ActivityCreationOptions<ActivityContext> _)=>ActivitySamplingResult.AllDataAndRecorded,
            SampleUsingParentId=(ref ActivityCreationOptions<string> _)=>ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped=activity=>
            {
                // Npgsql10.0.3 emits db.query.text and db.namespace for sampled commands.
                // A stopped COUNT on the old implementation has its own statement snapshot;
                // on the corrected implementation this is the single count+page CTE instead.
                string? sql=activity.GetTagItem("db.query.text") as string;
                if(activity.GetTagItem("db.namespace") as string!=database||sql is null||
                    !sql.Contains("count(*)",StringComparison.OrdinalIgnoreCase)||
                    !sql.Contains("inventorySnapshot",StringComparison.Ordinal)||
                    Interlocked.CompareExchange(ref intercepted,1,0)!=0)return;
                reached.TrySetResult(true);
                try
                {
                    if(!released.Task.Wait(TimeSpan.FromSeconds(20)))callbackFailure=new TimeoutException("Snapshot creation did not release the completed list statement.");
                }
                catch(Exception error){callbackFailure=error;}
            }
        };
        ActivitySource.AddActivityListener(listener);
        var listing=h.Send("GET",path);
        Guid snapshot=Guid.NewGuid();
        try
        {
            await reached.Task.WaitAsync(TimeSpan.FromSeconds(20),TestContext.Current.CancellationToken);
            using var created=await h.Send("POST",path,new{label="Committed between count and page"},1,snapshot);
            Assert.Equal(HttpStatusCode.OK,created.StatusCode);
            var receipt=await h.Json(created);
            Assert.Equal(snapshot.ToString("D"),receipt["requestId"]!.GetValue<string>());
        }
        finally{released.TrySetResult(true);}
        using var response=await listing;
        Assert.Null(callbackFailure);Assert.Equal(1,intercepted);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var page=await h.Json(response);var items=page["items"]!.AsArray();
        Assert.Equal(customer.ToString("D"),page["customerId"]!.GetValue<string>());
        Assert.Equal(0,page["offset"]!.GetValue<int>());Assert.Equal(20,page["limit"]!.GetValue<int>());
        Assert.Equal(page["total"]!.GetValue<int>(),items.Count);
        Assert.Empty(items);Assert.Null(page["nextOffset"]);
        // The concurrent write really committed; only the earlier list statement excludes it.
        using var current=await h.Send("GET",path);
        Assert.Equal(HttpStatusCode.OK,current.StatusCode);
        var fresh=await h.Json(current);Assert.Equal(1,fresh["total"]!.GetValue<int>());
        Assert.Equal(snapshot.ToString("D"),Assert.Single(fresh["items"]!.AsArray())!["requestId"]!.GetValue<string>());
    }
}
