using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;
using Harness = RackClick.Quality.Tests.InventoryDataAdministrationTests.Harness;

namespace RackClick.Quality.Tests;

[Collection("MfaHttp")]
public sealed class InventoryGlobalRestoreFlowTests
{
    private const string Root = "/api/v1/admin/inventory-data/replacement";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static string S(JsonNode node,string field) => node[field]!.GetValue<string>();
    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    private sealed record Fixture(Guid Matching,Guid Absent,Guid Added,Guid MatchingRack,Guid AbsentRack,JsonObject Archive,Guid History);
    private static readonly string[] Collections = ["sites","buildings","rooms","racks","devices","portGroups","ports","connections"];

    private static async Task<Fixture> Seed(Harness h)
    {
        Guid a=Guid.NewGuid(),b=Guid.NewGuid(),c=Guid.NewGuid(),ar=Guid.NewGuid(),br=Guid.NewGuid();
        await h.Lab.Execute("INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@a,@h,'Current A',7),(@b,@h,'Current B',11)",("a",a),("b",b),("h",h.Lab.House));
        Guid customerGroup=Guid.NewGuid();
        await h.Lab.Execute("INSERT INTO customer_group(id,systemhaus_id,name) VALUES(@g,@h,'Restore security sentinel'); INSERT INTO customer_group_member(systemhaus_id,group_id,customer_id) VALUES(@h,@g,@a),(@h,@g,@b); INSERT INTO permission_grant(id,systemhaus_id,user_group_id,capability,customer_id) SELECT @grant,@h,group_id,'inventory.read',@b FROM user_group_member WHERE user_id=@actor LIMIT 1",("g",customerGroup),("h",h.Lab.House),("a",a),("b",b),("grant",Guid.NewGuid()),("actor",h.Lab.Admin.Id));
        await h.Lab.Execute("INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,location,size_u,properties) VALUES(@a,@h,@ac,'Old A rack','',24,'{}'),(@b,@h,@bc,'Old B rack','',24,'{}')",("a",ar),("b",br),("ac",a),("bc",b),("h",h.Lab.House));
        Guid device=Guid.NewGuid(),group=Guid.NewGuid(),p1=Guid.NewGuid(),p2=Guid.NewGuid(),wire=Guid.NewGuid();
        await h.Lab.Execute("INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order,properties) VALUES(@d,@h,@c,'rackEquipment',@r,'A switch',1,0,'{}')",("d",device),("h",h.Lab.House),("c",a),("r",ar));
        await h.Lab.Execute("INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order) VALUES(@g,@h,@c,@d,'rj45','Main','',0)",("g",group),("h",h.Lab.House),("c",a),("d",device));
        await h.Lab.Execute("INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,face,power_role,properties) VALUES(@p,@h,@c,@d,@g,'rj45',1,0,'First','free',false,'front','unspecified','{}'),(@q,@h,@c,@d,@g,'rj45',2,1,'Second','free',false,'front','unspecified','{}')",("p",p1),("q",p2),("h",h.Lab.House),("c",a),("d",device),("g",group));
        await h.Lab.Execute("BEGIN; INSERT INTO inventory_connection(id,systemhaus_id,customer_id,note,color,patch,properties) VALUES(@w,@h,@c,'Original cable Ω',NULL,'none','{}'); INSERT INTO inventory_connection_endpoint(systemhaus_id,customer_id,connection_id,ordinal,port_id) VALUES(@h,@c,@w,0,@p),(@h,@c,@w,1,@q); COMMIT",("w",wire),("h",h.Lab.House),("c",a),("p",p1),("q",p2));
        Guid history=Guid.NewGuid();using(var snapshot=await h.Send("POST",$"/api/v1/customers/{b:D}/snapshots",new{label="B historical rescue"},11,history)) Assert.True(snapshot.StatusCode==HttpStatusCode.OK,await snapshot.Content.ReadAsStringAsync(Ct));
        using var backup=await h.Send("POST","/backup",new{},await h.Revision());Assert.True(backup.StatusCode==HttpStatusCode.OK,await backup.Content.ReadAsStringAsync(Ct));
        var archive=JsonNode.Parse(Convert.FromBase64String(S((await h.Json(backup))["archive"]!,"contentBase64")))!.AsObject();
        var customers=archive["customers"]!.AsArray();customers.Remove(customers.Single(n=>S(n!,"id")==b.ToString("D")));
        var matching=customers.Single()!;matching["name"]="Backup A <script>";matching["revision"]=2;matching["inventory"]!["racks"]![0]!["name"]="Restored A rack";
        var inventory=new JsonObject();foreach(string name in Collections)inventory[name]=new JsonArray();
        inventory["racks"]!.AsArray().Add(new JsonObject{["id"]=Guid.NewGuid().ToString("D"),["roomId"]=null,["name"]="New C rack",["location"]="",["sizeU"]=24,["properties"]=new JsonObject()});
        customers.Add(new JsonObject{["id"]=c.ToString("D"),["name"]="Backup C",["revision"]=999,["inventory"]=inventory});
        return new(a,b,c,ar,br,archive,history);
    }
    private static object PreviewBody(Fixture f)
    {byte[] bytes=Encoding.UTF8.GetBytes(f.Archive.ToJsonString());return new{contentBase64=Convert.ToBase64String(bytes),archiveSha256=Hash(bytes)};}
    private static async Task<JsonObject> Preview(Harness h,Fixture f,Guid? key=null)
    {using var r=await h.Send("POST",Root+"/preview",PreviewBody(f),await h.Revision(),key);Assert.True(r.StatusCode==HttpStatusCode.OK,await r.Content.ReadAsStringAsync(Ct));return await h.Json(r);}
    private static object CommitBody(JsonObject p,string confirmation="REPLACE GLOBAL INVENTORY",string? rescue=null) => new{planSha256=S(p,"planSha256"),archiveSha256=S(p,"archiveSha256"),rescueSha256=rescue??S(p["rescue"]!,"sha256"),confirmation};
    private static Task<HttpResponseMessage> Commit(Harness h,JsonObject p,Guid? key=null) => h.Send("POST",Root+"/plans/"+S(p,"planId")+"/commit",CommitBody(p),p["systemhausRevision"]!.GetValue<long>(),key);
    private static object CancelBody(JsonObject p,string step) => new{step,archiveSha256=S(p,"archiveSha256"),planId=step=="preview"?null:S(p,"planId"),planSha256=step=="preview"?null:S(p,"planSha256"),rescueSha256=step=="preview"?null:S(p["rescue"]!,"sha256")};
    private static async Task<string> Rows(Harness h,params string[] tables)
    {
        var values=new List<string>();await using var db=await h.Lab.RuntimeSource.OpenConnectionAsync(Ct);
        foreach(string table in tables){await using var q=new NpgsqlCommand("SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]'::jsonb)::text FROM "+table+" t",db);values.Add(table+":"+await q.ExecuteScalarAsync(Ct));}
        return string.Join("\n",values);
    }
    private static Task<string> Inventory(Harness h) => Rows(h,"systemhaus","customer","inventory_site","inventory_building","inventory_room","inventory_rack","inventory_device","inventory_port_group","inventory_port","inventory_connection","inventory_connection_endpoint");
    private static async Task<string> All(Harness h) => await Inventory(h)+"\n"+await Rows(h,"operation","audit_event","inventory_compensation_operation_metadata","inventory_compensation_consent_use");
    private static void Fields(JsonObject value,params string[] names) => Assert.Equal(names.Order(StringComparer.Ordinal),value.Select(x=>x.Key).Order(StringComparer.Ordinal));

    [Fact]
    public async Task GlobalDocumentProfileCapacityChecksExactFinalBytesAndRollsBackBeforeRecording()
    {
        await using var h=await Harness.Create();var f=await Seed(h);
        // Old B survives the restore. A and C receive new profiles. Either original
        // file fits our smaller test boundary; their effective combination does not.
        await h.Lab.Execute("INSERT INTO customer_document_profile(systemhaus_id,customer_id,technician,project_title,notes) VALUES(@h,@c,'','',@notes)",("h",h.Lab.House),("c",f.Absent),("notes",new string('b',1800)));
        f.Archive["formatVersion"]=3;f.Archive["schemaVersion"]=52;f.Archive["features"]=new JsonArray("customerDocumentProfileV1");
        foreach(var c in f.Archive["customers"]!.AsArray())
            c!["documentProfile"]=new JsonObject{["technician"]="Ω",["projectTitle"]="",["notes"]=new string('x',1800),["logoPngBase64"]=null};
        var plan=await Preview(h,f);
        var store=new InventoryStore(h.Lab.RuntimeSource);
        async Task Apply(JsonObject p,int limit)
        {
            await store.CommitGlobalInventoryRestoreWithinLimit(h.Lab.Admin,Guid.Parse(S(p,"planId")),
                JsonSerializer.SerializeToElement(CommitBody(p)),p["systemhausRevision"]!.GetValue<long>(),Guid.NewGuid(),Ct,limit);
        }
        async Task AssertRejected(JsonObject p,int limit)
        {
            string before=await All(h)+"\n"+await Rows(h,"customer_document_profile");
            var error=await Assert.ThrowsAsync<DomainError>(()=>Apply(p,limit));
            Assert.Equal(422,error.Status);Assert.Equal("inventory_archive_too_large",error.Code);
            Assert.Equal(before,await All(h)+"\n"+await Rows(h,"customer_document_profile"));
        }
        int rescueLength=plan["rescue"]!["byteLength"]!.GetValue<int>();
        await AssertRejected(plan,Math.Max(Encoding.UTF8.GetByteCount(f.Archive.ToJsonString()),rescueLength));
        using var commit=await Commit(h,plan);Assert.True(commit.IsSuccessStatusCode,await commit.Content.ReadAsStringAsync(Ct));
        using var backup=await h.Send("POST","/backup",new{},await h.Revision());
        int expectedBytes=(await h.Json(backup))["archive"]!["byteLength"]!.GetValue<int>();
        // These large outgoing sites belong to A and disappear on replacement. The
        // rescue grows, while the actual projected backup keeps exactly the same length.
        await h.Lab.Execute("INSERT INTO inventory_site(id,systemhaus_id,customer_id,name,properties) SELECT gen_random_uuid(),@h,@c,'Outgoing '||n,jsonb_build_object('literal',repeat('q',512)) FROM generate_series(1,20) n",("h",h.Lab.House),("c",f.Matching));
        var again=await Preview(h,f);
        Assert.True(again["rescue"]!["byteLength"]!.GetValue<int>()>expectedBytes);
        await AssertRejected(again,expectedBytes-1);
        await Apply(again,expectedBytes);
        using var finalBackup=await h.Send("POST","/backup",new{},await h.Revision());
        Assert.Equal(expectedBytes,(await h.Json(finalBackup))["archive"]!["byteLength"]!.GetValue<int>());
    }

    [Fact]
    public async Task DocumentProfilesRestoreByUuidPreserveAbsentCustomersAndRoundTripThroughScopedAndGlobalExports()
    {
        await using var h=await Harness.Create();
        var f=await Seed(h);
        const string logo="iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGMQMgn7DwAClAGcHVtGXwAAAABJRU5ErkJggg==";
        JsonObject Profile(string technician)=>new(){["technician"]=technician,["projectTitle"]="Projekt Ω",["notes"]="line 1\nline 2",["logoPngBase64"]=logo};
        await h.Lab.Execute("INSERT INTO customer_document_profile(systemhaus_id,customer_id,technician,project_title,notes) VALUES(@h,@c,'Untouched','','')",("h",h.Lab.House),("c",f.Absent));
        f.Archive["formatVersion"]=3;f.Archive["schemaVersion"]=52;f.Archive["features"]=new JsonArray("customerDocumentProfileV1");
        foreach(var customer in f.Archive["customers"]!.AsArray())
            customer!["documentProfile"]=Profile(S(customer,"id")==f.Matching.ToString("D")?"A literal":"C literal");
        var plan=await Preview(h,f);
        Assert.Equal(2,plan["impact"]!.AsArray().Count(c=>c!["writesDocumentProfile"]?.GetValue<bool>()==true));
        using var rescued=await h.Send("GET",Root+"/plans/"+S(plan,"planId")+"/rescue");
        var rescuedDoc=await ArchiveDocument(rescued);
        var rescuedA=rescuedDoc["customers"]!.AsArray().Single(c=>S(c!,"id")==f.Matching.ToString("D"))!;
        Assert.Equal("",S(rescuedA["documentProfile"]!,"technician"));
        Guid request=Guid.NewGuid();
        using var commit=await Commit(h,plan,request);Assert.Equal(HttpStatusCode.OK,commit.StatusCode);
        using var replay=await Commit(h,plan,request);Assert.True(JsonNode.DeepEquals(await h.Json(commit),await h.Json(replay)));
        using var backup=await h.Send("POST","/backup",new{},await h.Revision());
        var actual=await ArchiveDocument(backup);Assert.Equal(3,actual["formatVersion"]!.GetValue<int>());
        var profiles=actual["customers"]!.AsArray().ToDictionary(c=>Guid.Parse(S(c!,"id")),c=>c!["documentProfile"]!);
        Assert.True(JsonNode.DeepEquals(Profile("A literal"),profiles[f.Matching]));
        Assert.True(JsonNode.DeepEquals(Profile("C literal"),profiles[f.Added]));
        Assert.Equal("Untouched",S(profiles[f.Absent],"technician"));
        using var one=await h.Send("POST",$"/api/v1/customers/{f.Matching}/exports/inventory-json",new{formatVersion=1,scope="customer"},8);
        var scoped=await ArchiveDocument(one);Assert.True(JsonNode.DeepEquals(profiles[f.Matching],scoped["documentProfile"]));
        Assert.DoesNotContain("C literal",scoped.ToJsonString());

        var staleAuthority=await Preview(h,f);
        await h.Lab.Execute("DELETE FROM permission_grant WHERE systemhaus_id=@h AND capability='customer.manage'",("h",h.Lab.House));
        var before=await Rows(h,"customer_document_profile","customer","inventory_rack");
        using var rejectedCommit=await Commit(h,staleAuthority);Assert.Equal(HttpStatusCode.Forbidden,rejectedCommit.StatusCode);
        Assert.Equal(before,await Rows(h,"customer_document_profile","customer","inventory_rack"));
        using var denied=await h.Send("POST",Root+"/preview",PreviewBody(f),await h.Revision());
        Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);

        async Task<JsonObject> ArchiveDocument(HttpResponseMessage response)
        {
            Assert.True(response.IsSuccessStatusCode,await response.Content.ReadAsStringAsync(Ct));
            var body=await h.Json(response);return JsonNode.Parse(Convert.FromBase64String(S(body["archive"]!,"contentBase64")))!.AsObject();
        }
    }

    [Fact]
    public async Task PreviewListsReplacementEmptyAndNewCustomersAndCapturesExactGlobalRescueWithoutMutation()
    {
        await using var h=await Harness.Create();var f=await Seed(h);string before=await Inventory(h),security=await h.Security();long rev=await h.Revision();Guid key=Guid.NewGuid();var p=await Preview(h,f,key);
        Fields(p,"kind","requestId","planId","operationId","systemhausRevision","archiveSha256","planSha256","incomingCounts","currentCounts","resultCounts","impact","rescue");
        Assert.Equal("inventoryGlobalRestorePlan",S(p,"kind"));Assert.Equal(key.ToString("D"),S(p,"planId"));Assert.Equal(rev,p["systemhausRevision"]!.GetValue<long>());
        Assert.Equal(2,p["incomingCounts"]!["customers"]!.GetValue<int>());Assert.Equal(2,p["currentCounts"]!["customers"]!.GetValue<int>());Assert.Equal(3,p["resultCounts"]!["customers"]!.GetValue<int>());
        var impact=p["impact"]!.AsArray();Assert.Equal(impact.Select(n=>S(n!,"customerId")).Order(StringComparer.Ordinal),impact.Select(n=>S(n!,"customerId")));
        foreach(var n in impact)Fields(n!.AsObject(),"customerId","disposition","nameBefore","nameAfter","revisionBefore","revisionAfter","beforeCounts","incomingCounts");
        var a=impact.Single(n=>S(n!,"customerId")==f.Matching.ToString("D"))!;Assert.Equal("replace",S(a,"disposition"));Assert.Equal("Current A",S(a,"nameBefore"));Assert.Equal("Backup A <script>",S(a,"nameAfter"));Assert.Equal(8,a["revisionAfter"]!.GetValue<long>());
        var b=impact.Single(n=>S(n!,"customerId")==f.Absent.ToString("D"))!;Assert.Equal("empty",S(b,"disposition"));Assert.Equal("Current B",S(b,"nameAfter"));Assert.Equal(12,b["revisionAfter"]!.GetValue<long>());
        var c=impact.Single(n=>S(n!,"customerId")==f.Added.ToString("D"))!;Assert.Equal("create",S(c,"disposition"));Assert.Null(c["nameBefore"]);Assert.Null(c["revisionBefore"]);Assert.Equal(1,c["revisionAfter"]!.GetValue<long>());
        Fields(p["rescue"]!.AsObject(),"format","filename","contentType","encoding","byteLength","sha256");
        using var rescue=await h.Send("GET",Root+"/plans/"+key+"/rescue");Assert.Equal(HttpStatusCode.OK,rescue.StatusCode);var rescued=await h.Json(rescue);
        Fields(rescued,"kind","requestId","operationId","systemhausRevision","counts","archive");Assert.Equal("inventoryGlobalRestoreRescue",S(rescued,"kind"));
        byte[] bytes=Convert.FromBase64String(S(rescued["archive"]!,"contentBase64"));Assert.Equal(S(p["rescue"]!,"sha256"),Hash(bytes));Assert.Equal(bytes.Length,p["rescue"]!["byteLength"]!.GetValue<int>());
        Assert.Equal(new[]{f.Matching,f.Absent}.Order(),JsonNode.Parse(bytes)!["customers"]!.AsArray().Select(n=>Guid.Parse(S(n!,"id"))).Order());
        Assert.Equal(before,await Inventory(h));Assert.Equal(security,await h.Security());
    }

    [Fact]
    public async Task CommitAtomicallyPreservesCustomerSecurityHistoryAndAllCablesWhileAdvancingCausalRevisions()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var sentinel=await h.Lab.AddUser("global.restore.sentinel",factor:true);await h.Lab.Challenge(sentinel.Id);await h.Lab.RecoveryCode(sentinel.Id);
        string security=await h.Security();string history=await Rows(h,"operation","audit_event");var p=await Preview(h,f);long rev=await h.Revision();
        using var rescue=await h.Send("GET",Root+"/plans/"+S(p,"planId")+"/rescue");string rescueBefore=await rescue.Content.ReadAsStringAsync(Ct);
        using var r=await Commit(h,p);Assert.True(r.StatusCode==HttpStatusCode.OK,await r.Content.ReadAsStringAsync(Ct));var result=await h.Json(r);
        Fields(result,"kind","requestId","operationId","planId","systemhausRevision","archiveSha256","planSha256","rescue","counts","customers");Assert.Equal("inventoryGlobalRestore",S(result,"kind"));Assert.Equal(rev+1,result["systemhausRevision"]!.GetValue<long>());
        foreach(var n in result["customers"]!.AsArray())Fields(n!.AsObject(),"customerId","revision","disposition");
        Assert.Equal(3,await h.Lab.Count("SELECT count(*) FROM customer"));Assert.Equal(8,await h.Lab.Count("SELECT revision FROM customer WHERE id=@c",("c",f.Matching)));Assert.Equal(12,await h.Lab.Count("SELECT revision FROM customer WHERE id=@c",("c",f.Absent)));Assert.Equal(1,await h.Lab.Count("SELECT revision FROM customer WHERE id=@c",("c",f.Added)));
        Assert.Equal(0,await h.Lab.Count("SELECT count(*) FROM inventory_rack WHERE customer_id=@c",("c",f.Absent)));Assert.Equal(1,await h.Lab.Count("SELECT count(*) FROM customer WHERE id=@c AND name='Current B'",("c",f.Absent)));Assert.Equal(1,await h.Lab.Count("SELECT count(*) FROM customer WHERE id=@c AND name='Backup A <script>'",("c",f.Matching)));
        Assert.Equal(1,await h.Lab.Count("SELECT count(*) FROM inventory_connection"));Assert.Equal(2,await h.Lab.Count("SELECT count(*) FROM inventory_connection_endpoint"));Assert.Equal(security,await h.Security());
        Assert.Equal(1,await h.Lab.Count("SELECT count(*) FROM operation WHERE request_id=@r",("r",f.History)));Assert.Contains(f.History.ToString("D"),history);
        using var oldSnapshot=await h.Send("GET",$"/api/v1/customers/{f.Absent:D}/snapshots/operations/{f.History:D}");Assert.Equal(HttpStatusCode.OK,oldSnapshot.StatusCode);
        using var historical=await h.Send("GET",Root+"/plans/"+S(p,"planId")+"/rescue");Assert.Equal(rescueBefore,await historical.Content.ReadAsStringAsync(Ct));
        using var backup=await h.Send("POST","/backup",new{},rev+1);Assert.Equal(HttpStatusCode.OK,backup.StatusCode);var final=JsonNode.Parse(Convert.FromBase64String(S((await h.Json(backup))["archive"]!,"contentBase64")))!;
        foreach(var customer in f.Archive["customers"]!.AsArray())Assert.True(JsonNode.DeepEquals(customer!["inventory"],final["customers"]!.AsArray().Single(n=>S(n!,"id")==S(customer,"id"))!["inventory"]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnyCustomerRevisionChangeInvalidatesTheWholeVectorEvenWhenHouseDidNotChange(bool matching)
    {
        await using var h=await Harness.Create();var f=await Seed(h);var p=await Preview(h,f);long house=await h.Revision();Guid customer=matching?f.Matching:f.Absent,rack=matching?f.MatchingRack:f.AbsentRack;long revision=matching?7:11;
        using var edit=await h.Send("POST",$"/api/v1/customers/{customer:D}/commands",new{type="rack.update",payload=new{id=rack,name="Foreign technical edit"}},revision);Assert.Equal(HttpStatusCode.OK,edit.StatusCode);Assert.Equal(house,await h.Revision());
        string before=await All(h);using var stale=await Commit(h,p);Assert.Equal(HttpStatusCode.PreconditionFailed,stale.StatusCode);Assert.Equal(before,await All(h));
    }

    [Theory]
    [InlineData("preview")]
    [InlineData("commit")]
    public async Task CancellationIsADurableFenceWithItsExactIntentAndLeavesAllArtifacts(string step)
    {
        await using var h=await Harness.Create();var f=await Seed(h);var p=await Preview(h,f);Guid key=Guid.NewGuid();long rev=p["systemhausRevision"]!.GetValue<long>();
        using var cancelled=await h.Send("POST",Root+"/operations/"+key+"/cancel",CancelBody(p,step),rev,key);Assert.True(cancelled.StatusCode==HttpStatusCode.OK,await cancelled.Content.ReadAsStringAsync(Ct));Assert.Equal("cancelled",S(await h.Json(cancelled),"state"));string before=await All(h);
        using var late=step=="preview"?await h.Send("POST",Root+"/preview",PreviewBody(f),rev,key):await Commit(h,p,key);Assert.Equal(HttpStatusCode.Conflict,late.StatusCode);Assert.Equal(before,await All(h));
        using var query=await h.Send("GET",Root+"/operations/"+key);Assert.Equal("cancelled",S(await h.Json(query),"state"));
        using var rescue=await h.Send("GET",Root+"/plans/"+S(p,"planId")+"/rescue");Assert.Equal(HttpStatusCode.OK,rescue.StatusCode);
    }

    [Fact]
    public async Task HistoricalReplayAndLateCancelReturnTheOneReceiptAndRecoveryNeverLeaksPrivateBytes()
    {
        await using var h=await Harness.Create();var f=await Seed(h);Guid previewKey=Guid.NewGuid();var p=await Preview(h,f,previewKey);Guid key=Guid.NewGuid();using var commit=await Commit(h,p,key);Assert.Equal(HttpStatusCode.OK,commit.StatusCode);var result=await h.Json(commit);string state=await All(h);
        using var replay=await Commit(h,p,key);Assert.Equal(HttpStatusCode.OK,replay.StatusCode);Assert.True(JsonNode.DeepEquals(result,await h.Json(replay)));Assert.Equal(state,await All(h));
        using var cancel=await h.Send("POST",Root+"/operations/"+key+"/cancel",CancelBody(p,"commit"),p["systemhausRevision"]!.GetValue<long>(),key);Assert.Equal(HttpStatusCode.OK,cancel.StatusCode);Assert.Equal("committed",S(await h.Json(cancel),"state"));Assert.Equal(state,await All(h));
        foreach(var request in new[]{previewKey,key})
        {
            using var query=await h.Send("GET",Root+"/operations/"+request);Assert.Equal(HttpStatusCode.OK,query.StatusCode);var status=await h.Json(query);Fields(status,"state","requestId","operation");Assert.Equal("committed",S(status,"state"));
            string json=status.ToJsonString();Assert.DoesNotContain("contentBase64",json);Assert.DoesNotContain("archiveBase64",json);Assert.DoesNotContain("rescueBase64",json);Assert.DoesNotContain("actorId",json);
            using var generic=await h.Send("GET",$"/api/v1/customers/{f.Matching:D}/operations/{request:D}");Assert.Equal(HttpStatusCode.NotFound,generic.StatusCode);
        }
    }

    [Theory]
    [InlineData("systemhaus.manage")]
    [InlineData("security.manage")]
    [InlineData("customer.create")]
    [InlineData("inventory.read")]
    [InlineData("inventory.edit")]
    [InlineData("inventory.delete")]
    [InlineData("reports.export")]
    public async Task EveryGlobalCapabilityIsRequiredForPreviewCommitRescueAndRecovery(string capability)
    {
        await using var h=await Harness.Create();var f=await Seed(h);var p=await Preview(h,f);long rev=await h.Revision();await h.Lab.Execute("DELETE FROM permission_grant WHERE capability=@cap",("cap",capability));string before=await All(h);
        using var preview=await h.Send("POST",Root+"/preview",PreviewBody(f),rev);Assert.Equal(HttpStatusCode.Forbidden,preview.StatusCode);
        using var commit=await Commit(h,p);Assert.Equal(HttpStatusCode.Forbidden,commit.StatusCode);
        using var rescue=await h.Send("GET",Root+"/plans/"+S(p,"planId")+"/rescue");Assert.Equal(HttpStatusCode.Forbidden,rescue.StatusCode);
        using var query=await h.Send("GET",Root+"/operations/"+S(p,"planId"));Assert.Equal(HttpStatusCode.Forbidden,query.StatusCode);Assert.Equal(before,await All(h));
    }

    [Fact]
    public async Task ConfirmationRescueAcknowledgementCsrfActorAndBodyBoundariesAreEnforced()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var p=await Preview(h,f);long rev=await h.Revision();string before=await All(h);string path=Root+"/plans/"+S(p,"planId")+"/commit";
        using var confirmation=await h.Send("POST",path,CommitBody(p,"RESTORE INVENTORY"),rev);Assert.Equal(HttpStatusCode.UnprocessableEntity,confirmation.StatusCode);
        using var hash=await h.Send("POST",path,CommitBody(p,rescue:new string('0',64)),rev);Assert.Equal(HttpStatusCode.Conflict,hash.StatusCode);
        using var csrf=await h.Send("POST",Root+"/preview",PreviewBody(f),rev,csrf:"wrong");Assert.Equal(HttpStatusCode.Forbidden,csrf.StatusCode);
        using var origin=await h.Send("POST",Root+"/preview",PreviewBody(f),rev,origin:"https://foreign.invalid");Assert.Equal(HttpStatusCode.Forbidden,origin.StatusCode);
        using var actor=await h.Send("POST",Root+"/preview",PreviewBody(f),rev,actor:Guid.NewGuid());Assert.Equal(HttpStatusCode.Conflict,actor.StatusCode);
        using var largeCommit=await h.Send("POST",path,new{unexpected=new string('x',17000)},rev);Assert.Equal(HttpStatusCode.RequestEntityTooLarge,largeCommit.StatusCode);
        using var largerPreview=await h.Send("POST",Root+"/preview",new{contentBase64=new string('x',17000),archiveSha256=new string('0',64)},rev);Assert.Equal(HttpStatusCode.UnprocessableEntity,largerPreview.StatusCode);Assert.Equal(before,await All(h));
    }

    [Fact]
    public async Task AuditFailureRollsBackAllEightCollectionsCustomerChangesRevisionsAndReceipt()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var p=await Preview(h,f);
        await h.Lab.Execute("CREATE FUNCTION p05_global_audit_fail() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.action='inventory.global.restore.commit' THEN RAISE EXCEPTION 'p05 global fixture'; END IF; RETURN NEW; END $$; CREATE TRIGGER p05_global_audit_fail BEFORE INSERT ON audit_event FOR EACH ROW EXECUTE FUNCTION p05_global_audit_fail()");
        string before=await All(h),security=await h.Security();Guid key=Guid.NewGuid();using var failed=await Commit(h,p,key);Assert.Equal(HttpStatusCode.ServiceUnavailable,failed.StatusCode);Assert.Equal(before,await All(h));Assert.Equal(security,await h.Security());
        using var query=await h.Send("GET",Root+"/operations/"+key);Assert.Equal("notRecorded",S(await h.Json(query),"state"));
    }

    [Fact]
    public async Task CorruptPrivateRescueCannotBeDownloadedOrAppliedAndQueriesProjectOnlyKnownFields()
    {
        await using var h=await Harness.Create();var f=await Seed(h);Guid key=Guid.NewGuid();var p=await Preview(h,f,key);
        await h.Lab.Execute("UPDATE operation SET result_json=jsonb_set(result_json,'{receipt,unexpectedSecret}',to_jsonb('private'::text),true)||jsonb_build_object('unexpectedSecret','private') WHERE request_id=@r",("r",key));
        using var query=await h.Send("GET",Root+"/operations/"+key);Assert.Equal(HttpStatusCode.OK,query.StatusCode);Assert.DoesNotContain("unexpectedSecret",await query.Content.ReadAsStringAsync(Ct));
        await h.Lab.Execute("UPDATE operation SET result_json=jsonb_set(result_json,'{rescueBase64}',to_jsonb('e30='::text),true) WHERE request_id=@r",("r",key));string before=await All(h);
        using var rescue=await h.Send("GET",Root+"/plans/"+key+"/rescue");Assert.Equal(HttpStatusCode.Conflict,rescue.StatusCode);using var commit=await Commit(h,p);Assert.Equal(HttpStatusCode.Conflict,commit.StatusCode);Assert.Equal(before,await All(h));
    }

    [Fact]
    public async Task NullPrivatePlanMetadataIsRejectedWithoutAServiceFailureOrInventoryEffect()
    {
        await using var h=await Harness.Create();var f=await Seed(h);Guid key=Guid.NewGuid();var p=await Preview(h,f,key);
        await h.Lab.Execute("UPDATE operation SET result_json=jsonb_set(result_json,'{document,expectedRevision}','null'::jsonb,false) WHERE request_id=@r",("r",key));string before=await All(h);
        using var query=await h.Send("GET",Root+"/operations/"+key);Assert.Equal(HttpStatusCode.Conflict,query.StatusCode);
        using var rescue=await h.Send("GET",Root+"/plans/"+key+"/rescue");Assert.Equal(HttpStatusCode.Conflict,rescue.StatusCode);
        using var commit=await Commit(h,p);Assert.Equal(HttpStatusCode.Conflict,commit.StatusCode);Assert.Equal(before,await All(h));
    }

    [Fact]
    public async Task HistoricalReplayStillPrecedesTheCustomerLimitAfterLaterCustomerCreation()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var p=await Preview(h,f);Guid key=Guid.NewGuid();using var applied=await Commit(h,p,key);Assert.Equal(HttpStatusCode.OK,applied.StatusCode);var receipt=await h.Json(applied);
        await h.Lab.Execute("INSERT INTO customer(id,systemhaus_id,name,revision) SELECT gen_random_uuid(),@h,'Later client '||n,1 FROM generate_series(1,499) n",("h",h.Lab.House));string before=await All(h);
        using var replay=await Commit(h,p,key);Assert.Equal(HttpStatusCode.OK,replay.StatusCode);Assert.True(JsonNode.DeepEquals(receipt,await h.Json(replay)));Assert.Equal(before,await All(h));
    }

    [Fact]
    public async Task PreviousGlobalRestoreStillRejectsPopulatedInventoryAndClientRestoreRoutesRemainAvailable()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var body=(JsonObject)JsonSerializerNode(PreviewBody(f));body["confirmation"]="RESTORE INVENTORY";string before=await All(h);
        using var old=await h.Send("POST","/restore",body,await h.Revision());Assert.Equal(HttpStatusCode.Conflict,old.StatusCode);Assert.Equal("inventory_not_empty",S(await h.Json(old),"error"));Assert.Equal(before,await All(h));
        using var client=await h.Send("POST",$"/api/v1/customers/{f.Matching:D}/imports/preview",new{mode="replace",customerRevision=7,sources=Array.Empty<object>()},await h.Revision());Assert.Equal(HttpStatusCode.UnprocessableEntity,client.StatusCode);
    }
    private static JsonNode JsonSerializerNode(object value) => System.Text.Json.JsonSerializer.SerializeToNode(value)!;
}
