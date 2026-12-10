using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Npgsql;
using Xunit;
using Harness = RackClick.Quality.Tests.InventoryDataAdministrationTests.Harness;

namespace RackClick.Quality.Tests;

[Collection("MfaHttp")]
public sealed class InventoryToolsFlowTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private sealed record Fixture(Guid Customer, Guid Other, Guid Rack, Guid First, Guid Second);
    private sealed record Staged(JsonObject Receipt, byte[] Bytes);
    private static string S(JsonNode n,string key)=>n[key]!.GetValue<string>();
    private static string Hash(byte[] bytes)=>Convert.ToHexStringLower(SHA256.HashData(bytes));
    private static string Base(Guid customer)=>$"/api/v1/customers/{customer:D}";
    private static JsonObject Mapping()=>new()
    {
        ["customers"]=new JsonArray(new JsonObject{["key"]="chosen",["name"]="Source choice"}),
        ["assignments"]=new JsonArray(new JsonObject{["sourceKey"]="rc9rack:0",["customerKey"]="chosen",["site"]="Imported site",["building"]="Imported building",["room"]="Imported room",["rackName"]="Imported rack"})
    };
    private static async Task<Fixture> Seed(Harness h)
    {
        var target=Guid.NewGuid();var other=Guid.NewGuid();var rack=Guid.NewGuid();var first=Guid.NewGuid();var second=Guid.NewGuid();
        await h.Lab.Execute("INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@target,@h,'Target client',1),(@other,@h,'Other client',1)",("target",target),("other",other),("h",h.Lab.House));
        await h.Lab.Execute("INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,location,size_u,properties) VALUES(@r,@h,@c,'Existing rack','',24,'{}')",("r",rack),("h",h.Lab.House),("c",target));
        foreach(var item in new[]{(Name:"Switch A",Port:first,Order:0),(Name:"Switch B",Port:second,Order:1)})
        {
            var device=Guid.NewGuid();var group=Guid.NewGuid();
            await h.Lab.Execute("INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order,properties) VALUES(@d,@h,@c,'rackEquipment',@r,@n,1,@o,'{}')",("d",device),("h",h.Lab.House),("c",target),("r",rack),("n",item.Name),("o",item.Order));
            await h.Lab.Execute("INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order) VALUES(@g,@h,@c,@d,'rj45','Main','',0)",("g",group),("h",h.Lab.House),("c",target),("d",device));
            await h.Lab.Execute("INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,face,power_role,properties) VALUES(@p,@h,@c,@d,@g,'rj45',1,0,'','free',false,'front','unspecified','{}')",("p",item.Port),("h",h.Lab.House),("c",target),("d",device),("g",group));
        }
        return new(target,other,rack,first,second);
    }
    private static async Task<Staged> Stage(Harness h,string? text=null)
    {
        byte[] bytes=Encoding.UTF8.GetBytes(text??"{\"version\":\"0.8-rack\",\"note\":\"Source\",\"rackSize\":24,\"devs\":[],\"conns\":[]}");
        using var r=await h.Send("POST","/api/v1/imports/stage",new{contentBase64=Convert.ToBase64String(bytes)},await h.Revision());
        Assert.Equal(HttpStatusCode.OK,r.StatusCode);return new(await h.Json(r),bytes);
    }
    private static object PreviewBody(Staged stage,string mode="append",long customerRevision=1)=>new
    {mode,customerRevision,sources=new[]{new{stageId=S(stage.Receipt,"stageId"),originalSha256=Hash(stage.Bytes),mapping=Mapping()}}};

    [Theory]
    [InlineData("append")]
    [InlineData("replace")]
    public async Task ExistingCustomerImportPreviewsAreScopedAndDoNotWriteInventory(string mode)
    {
        await using var h=await Harness.Create();var f=await Seed(h);var stage=await Stage(h);
        using var r=await h.Send("POST",Base(f.Customer)+"/imports/preview",PreviewBody(stage,mode),await h.Revision());
        Assert.True(r.StatusCode==HttpStatusCode.OK,await r.Content.ReadAsStringAsync(Ct));
        var plan=await h.Json(r);Assert.Equal("inventoryClientImportPlan",S(plan,"kind"));Assert.Equal(mode,S(plan,"mode"));
        Assert.Equal(f.Customer.ToString(),S(plan,"customerId"));Assert.Equal(1,plan["customerRevision"]!.GetValue<long>());
        Assert.Equal(1,await h.Lab.Count("SELECT count(*) FROM inventory_rack WHERE customer_id=@c",("c",f.Customer)));
        Assert.Equal(2,await h.Lab.Count("SELECT count(*) FROM customer"));
    }
    [Fact]
    public async Task NamedSnapshotsArePersistedOnTheServerWithoutAnInventoryMutation()
    {
        await using var h=await Harness.Create();var f=await Seed(h);Guid key=Guid.NewGuid();
        using var r=await h.Send("POST",Base(f.Customer)+"/snapshots",new{label="Before append Ω"},1,key);
        Assert.True(r.StatusCode==HttpStatusCode.OK,await r.Content.ReadAsStringAsync(Ct));
        var saved=await h.Json(r);Assert.Equal("inventorySnapshot",S(saved,"kind"));Assert.Equal("Before append Ω",S(saved,"label"));
        Assert.Equal(1,await h.Lab.Count("SELECT revision FROM customer WHERE id=@c",("c",f.Customer)));
        using var list=await h.Send("GET",Base(f.Customer)+"/snapshots?offset=0&limit=20");Assert.Equal(HttpStatusCode.OK,list.StatusCode);
        Assert.Contains((await h.Json(list))["items"]!.AsArray(),item=>S(item!,"requestId")==key.ToString());
    }
    [Fact]
    public async Task CsvPreviewResolvesTheTwoPhysicalPortsWithoutCreatingACable()
    {
        await using var h=await Harness.Create();var f=await Seed(h);
        var stage=await Stage(h,"From Device,From Port#,From Type,To Device,To Port#,To Type,Cable/Note\r\nSwitch A,1,rj45,Switch B,1,rj45,CSV cable\r\n");
        using var r=await h.Send("GET",Base(f.Customer)+$"/racks/{f.Rack:D}/imports/csv/{S(stage.Receipt,"stageId")}/preview?originalSha256={Hash(stage.Bytes)}",revision:1);
        Assert.True(r.StatusCode==HttpStatusCode.OK,await r.Content.ReadAsStringAsync(Ct));
        var preview=await h.Json(r);Assert.Equal("inventoryCsvPreview",S(preview,"kind"));Assert.Equal(1,preview["rowCount"]!.GetValue<int>());
        Assert.Equal(f.First.ToString(),S(preview["pairs"]![0]!,"fromPortId"));Assert.Equal(f.Second.ToString(),S(preview["pairs"]![0]!,"toPortId"));
        Assert.Equal(0,await h.Lab.Count("SELECT count(*) FROM inventory_connection"));
    }

    private static async Task<JsonObject> Project(Harness h,Guid customer)
    {using var r=await h.Send("GET",Base(customer)+"/project");Assert.Equal(HttpStatusCode.OK,r.StatusCode);return await h.Json(r);}
    private static async Task<long> Rev(Harness h,Guid customer)=>(await Project(h,customer))["revision"]!.GetValue<long>();
    private static async Task<JsonObject> Preview(Harness h,Fixture f,Staged stage,string mode="append",Guid? key=null)
    {
        using var r=await h.Send("POST",Base(f.Customer)+"/imports/preview",PreviewBody(stage,mode,await Rev(h,f.Customer)),await h.Revision(),key);
        Assert.True(r.StatusCode==HttpStatusCode.OK,await r.Content.ReadAsStringAsync(Ct));return await h.Json(r);
    }
    private static object CommitBody(JsonObject plan)=>new{planSha256=S(plan,"planSha256"),sourcesSha256=S(plan,"sourcesSha256"),customerRevision=plan["customerRevision"]!.GetValue<long>(),confirmation=S(plan,"mode")=="append"?"APPEND CUSTOMER INVENTORY":"REPLACE CUSTOMER INVENTORY"};
    private static Task<HttpResponseMessage> Commit(Harness h,Fixture f,JsonObject plan,Guid? key=null)=>h.Send("POST",Base(f.Customer)+"/imports/"+S(plan,"planId")+"/commit",CommitBody(plan),plan["systemhausRevision"]!.GetValue<long>(),key);
    private static async Task<JsonObject> Command(Harness h,Fixture f,string type,object payload,long? expected=null,Guid? key=null)
    {using var r=await h.Send("POST",Base(f.Customer)+"/commands",new{type,payload},expected??await Rev(h,f.Customer),key);Assert.True(r.StatusCode==HttpStatusCode.OK,await r.Content.ReadAsStringAsync(Ct));return await h.Json(r);}
    private static async Task<string> State(Harness h)
    {
        var values=new List<string>();await using var db=await h.Lab.RuntimeSource.OpenConnectionAsync(Ct);
        foreach(string table in new[]{"systemhaus","customer","inventory_site","inventory_building","inventory_room","inventory_rack","inventory_device","inventory_port_group","inventory_port","inventory_connection","inventory_connection_endpoint","operation","audit_event","inventory_compensation_operation_metadata","inventory_compensation_consent_use"})
        {await using var q=new NpgsqlCommand("SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]'::jsonb)::text FROM "+table+" t",db);values.Add(table+":"+await q.ExecuteScalarAsync(Ct));}
        return Hash(Encoding.UTF8.GetBytes(string.Join("\n",values)));
    }
    private static async Task<Staged> Csv(Harness h,string note="CSV cable")=>await Stage(h,"From Device,From Port#,From Type,To Device,To Port#,To Type,Cable/Note\r\nSwitch A,1,rj45,Switch B,1,rj45,"+note+"\r\n");
    private static object CsvPayload(Fixture f,Staged stage,params Guid[] reserved)=>new{rackId=f.Rack,stageId=S(stage.Receipt,"stageId"),originalSha256=Hash(stage.Bytes),confirmedReservedPortIds=reserved};
    private static async Task<JsonObject> Snapshot(Harness h,Fixture f,string label="Before replacement")
    {using var r=await h.Send("POST",Base(f.Customer)+"/snapshots",new{label},await Rev(h,f.Customer));Assert.True(r.StatusCode==HttpStatusCode.OK,await r.Content.ReadAsStringAsync(Ct));return await h.Json(r);}

    [Fact]
    public async Task MultipleIdenticalFilesAppendAtomicallyWithSeparateIdentitiesAndReplayDoesNotDuplicate()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var first=await Stage(h);var second=await Stage(h);
        string other=(await Project(h,f.Other)).ToJsonString(),security=await h.Security();long house=await h.Revision();
        object Source(Staged s)=>new{stageId=S(s.Receipt,"stageId"),originalSha256=Hash(s.Bytes),mapping=Mapping()};
        using var preview=await h.Send("POST",Base(f.Customer)+"/imports/preview",new{mode="append",customerRevision=1,sources=new[]{Source(first),Source(second)}},house);
        Assert.True(preview.StatusCode==HttpStatusCode.OK,await preview.Content.ReadAsStringAsync(Ct));var plan=await h.Json(preview);
        Assert.Equal(2,plan["sources"]!.AsArray().Count);Assert.Equal("fresh",S(plan,"identityPolicy"));
        var identities=plan["identityMap"]!.AsArray().Where(x=>S(x!,"kind")=="racks").ToArray();Assert.Equal(2,identities.Length);Assert.NotEqual(S(identities[0]!,"targetId"),S(identities[1]!,"targetId"));
        Guid key=Guid.NewGuid();using var committed=await Commit(h,f,plan,key);Assert.True(committed.StatusCode==HttpStatusCode.OK,await committed.Content.ReadAsStringAsync(Ct));var result=await h.Json(committed);
        Assert.Equal(2,result["customerRevision"]!.GetValue<long>());Assert.Equal(house+1,result["systemhausRevision"]!.GetValue<long>());
        Assert.Equal(3,await h.Lab.Count("SELECT count(*) FROM inventory_rack WHERE customer_id=@c",("c",f.Customer)));
        Assert.Equal(other,(await Project(h,f.Other)).ToJsonString());Assert.Equal(security,await h.Security());
        string after=await State(h);using var replay=await Commit(h,f,plan,key);Assert.Equal(HttpStatusCode.OK,replay.StatusCode);Assert.True(JsonNode.DeepEquals(result,await h.Json(replay)));Assert.Equal(after,await State(h));
        using var query=await h.Send("GET",Base(f.Customer)+"/imports/operations/"+key);Assert.Equal("committed",S(await h.Json(query),"state"));
    }
    [Fact]
    public async Task TargetRevisionChangeInvalidatesThePlanEvenWhenTheHouseRevisionDidNotChange()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var stage=await Stage(h);var plan=await Preview(h,f,stage,"replace");long house=await h.Revision();
        await Command(h,f,"rack.update",new{id=f.Rack,name="Foreign technical edit"});Assert.Equal(house,await h.Revision());
        string before=await State(h);using var stale=await Commit(h,f,plan);Assert.Equal(HttpStatusCode.PreconditionFailed,stale.StatusCode);Assert.Equal(before,await State(h));
    }
    [Fact]
    public async Task HouseRevisionChangeInvalidatesAnOtherwiseUnchangedTargetPlan()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var plan=await Preview(h,f,await Stage(h));
        await h.Lab.Execute("UPDATE systemhaus SET revision=revision+1");string before=await State(h);
        using var stale=await Commit(h,f,plan);Assert.Equal(HttpStatusCode.PreconditionFailed,stale.StatusCode);Assert.Equal(before,await State(h));
    }
    [Fact]
    public async Task ReplacementRequiresExactConfirmationAndItsBeforeRescueRemainsImmutable()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var before=await Project(h,f.Customer);var plan=await Preview(h,f,await Stage(h),"replace");
        using var rescue=await h.Send("GET",Base(f.Customer)+"/imports/"+S(plan,"planId")+"/rescue");Assert.Equal(HttpStatusCode.OK,rescue.StatusCode);byte[] bytes=await rescue.Content.ReadAsByteArrayAsync(Ct);
        Assert.Equal(S(plan["rescue"]!,"sha256"),Hash(bytes));Assert.Equal(plan["rescue"]!["byteLength"]!.GetValue<int>(),bytes.Length);
        var parsed=JsonNode.Parse(bytes)!;Assert.Equal(f.Customer.ToString(),S(parsed,"customerId"));Assert.True(JsonNode.DeepEquals(before["devices"],parsed["inventory"]!["devices"]));
        string state=await State(h);using var denied=await h.Send("POST",Base(f.Customer)+"/imports/"+S(plan,"planId")+"/commit",new{planSha256=S(plan,"planSha256"),sourcesSha256=S(plan,"sourcesSha256"),customerRevision=1,confirmation="yes"},plan["systemhausRevision"]!.GetValue<long>());
        Assert.Equal(HttpStatusCode.UnprocessableEntity,denied.StatusCode);Assert.Equal(state,await State(h));
        using var committed=await Commit(h,f,plan);Assert.Equal(HttpStatusCode.OK,committed.StatusCode);
        using var historical=await h.Send("GET",Base(f.Customer)+"/imports/"+S(plan,"planId")+"/rescue");Assert.Equal(bytes,await historical.Content.ReadAsByteArrayAsync(Ct));
        Assert.Equal(0,await h.Lab.Count("SELECT count(*) FROM inventory_device WHERE customer_id=@c",("c",f.Customer)));
        Assert.Equal(2,await h.Lab.Count("SELECT count(*) FROM customer"));
    }
    [Theory]
    [InlineData("append")]
    [InlineData("replace")]
    public async Task ACommitAuditFailureRestoresRowsRevisionsAndReceiptAtomically(string mode)
    {
        await using var h=await Harness.Create();var f=await Seed(h);var plan=await Preview(h,f,await Stage(h),mode);
        await h.Lab.Execute("CREATE FUNCTION p05_audit_fail() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.action='inventory.client.import.commit' THEN RAISE EXCEPTION 'p05 fixture'; END IF; RETURN NEW; END $$; CREATE TRIGGER p05_audit_fail BEFORE INSERT ON audit_event FOR EACH ROW EXECUTE FUNCTION p05_audit_fail()");
        string before=await State(h);Guid key=Guid.NewGuid();using var failed=await Commit(h,f,plan,key);Assert.Equal(HttpStatusCode.ServiceUnavailable,failed.StatusCode);Assert.Equal(before,await State(h));
        Assert.Equal(0,await h.Lab.Count("SELECT count(*) FROM operation WHERE request_id=@r",("r",key)));
    }
    [Fact]
    public async Task CommitCancellationIsADurableFenceNotDeletionOfTheStagedOriginal()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var staged=await Stage(h);var plan=await Preview(h,f,staged,"replace");Guid key=Guid.NewGuid();
        var cancel=new{step="commit",planId=S(plan,"planId"),planSha256=S(plan,"planSha256"),sourcesSha256=S(plan,"sourcesSha256"),customerRevision=1,mode="replace"};
        using var cancelled=await h.Send("POST",Base(f.Customer)+"/imports/operations/"+key+"/cancel",cancel,plan["systemhausRevision"]!.GetValue<long>(),key);Assert.True(cancelled.StatusCode==HttpStatusCode.OK,await cancelled.Content.ReadAsStringAsync(Ct));Assert.Equal("cancelled",S(await h.Json(cancelled),"state"));
        string before=await State(h);using var late=await Commit(h,f,plan,key);Assert.Equal(HttpStatusCode.Conflict,late.StatusCode);Assert.Equal(before,await State(h));
        using var original=await h.Send("GET","/api/v1/imports/"+S(staged.Receipt,"stageId")+"/original");Assert.Equal(staged.Bytes,await original.Content.ReadAsByteArrayAsync(Ct));
    }
    [Fact]
    public async Task PreviewCancellationBlocksALateIdenticalPreviewRequest()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var staged=await Stage(h);var known=await Preview(h,f,staged);Guid key=Guid.NewGuid();
        using var cancelled=await h.Send("POST",Base(f.Customer)+"/imports/operations/"+key+"/cancel",new{step="preview",mode="append",customerRevision=1,sourcesSha256=S(known,"sourcesSha256")},known["systemhausRevision"]!.GetValue<long>(),key);
        Assert.True(cancelled.StatusCode==HttpStatusCode.OK,await cancelled.Content.ReadAsStringAsync(Ct));string before=await State(h);
        using var late=await h.Send("POST",Base(f.Customer)+"/imports/preview",PreviewBody(staged),known["systemhausRevision"]!.GetValue<long>(),key);Assert.Equal(HttpStatusCode.Conflict,late.StatusCode);Assert.Equal(before,await State(h));
    }
    [Fact]
    public async Task ACommittedImportWinsOverALateCancellationAndNeverRepeatsItsEffect()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var plan=await Preview(h,f,await Stage(h));Guid key=Guid.NewGuid();using var committed=await Commit(h,f,plan,key);Assert.Equal(HttpStatusCode.OK,committed.StatusCode);string before=await State(h);
        using var cancelled=await h.Send("POST",Base(f.Customer)+"/imports/operations/"+key+"/cancel",new{step="commit",planId=S(plan,"planId"),planSha256=S(plan,"planSha256"),sourcesSha256=S(plan,"sourcesSha256"),customerRevision=1,mode="append"},plan["systemhausRevision"]!.GetValue<long>(),key);
        Assert.Equal(HttpStatusCode.OK,cancelled.StatusCode);Assert.Equal("committed",S(await h.Json(cancelled),"state"));Assert.Equal(before,await State(h));
    }
    [Fact]
    public async Task CsvCommitCreatesOneBatchAndReplayAndSourceHashMismatchRemainSafe()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var source=await Csv(h);Guid key=Guid.NewGuid();
        var receipt=await Command(h,f,"connections.importCsv",CsvPayload(f,source),1,key);Assert.Equal(2,receipt["revision"]!.GetValue<long>());
        Assert.Equal(1,await h.Lab.Count("SELECT count(*) FROM inventory_connection"));Assert.Equal(2,await h.Lab.Count("SELECT count(*) FROM inventory_connection_endpoint"));
        string before=await State(h);await Command(h,f,"connections.importCsv",CsvPayload(f,source),1,key);Assert.Equal(before,await State(h));
        using var wrong=await h.Send("POST",Base(f.Customer)+"/commands",new{type="connections.importCsv",payload=new{rackId=f.Rack,stageId=S(source.Receipt,"stageId"),originalSha256=new string('0',64),confirmedReservedPortIds=Array.Empty<Guid>()}},2);
        Assert.Equal(HttpStatusCode.Conflict,wrong.StatusCode);Assert.Equal(before,await State(h));
    }
    [Fact]
    public async Task CsvAllOrNothingRejectsOneBadRowAndReservedPortsNeedExactConfirmation()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var bad=await Csv(h,"one\r\nNo such switch,1,rj45,Switch B,1,rj45,two");
        string before=await State(h);using var rejected=await h.Send("POST",Base(f.Customer)+"/commands",new{type="connections.importCsv",payload=CsvPayload(f,bad)},1);Assert.Equal(HttpStatusCode.UnprocessableEntity,rejected.StatusCode);Assert.Equal(before,await State(h));
        await h.Lab.Execute("UPDATE inventory_port SET status='reserved' WHERE id=@p",("p",f.First));var source=await Csv(h);before=await State(h);
        using var missing=await h.Send("POST",Base(f.Customer)+"/commands",new{type="connections.importCsv",payload=CsvPayload(f,source)},1);Assert.Equal(HttpStatusCode.Conflict,missing.StatusCode);Assert.Equal(before,await State(h));
        await Command(h,f,"connections.importCsv",CsvPayload(f,source,f.First));Assert.Equal(1,await h.Lab.Count("SELECT count(*) FROM inventory_connection"));
    }
    [Fact]
    public async Task CsvAuditFailureLeavesNoFirstCableRevisionOrReceipt()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var source=await Csv(h);
        await h.Lab.Execute("CREATE FUNCTION p05_csv_fail() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.action='inventory.connections.createBatch' THEN RAISE EXCEPTION 'p05 fixture'; END IF; RETURN NEW; END $$; CREATE TRIGGER p05_csv_fail BEFORE INSERT ON audit_event FOR EACH ROW EXECUTE FUNCTION p05_csv_fail()");
        string before=await State(h);using var failed=await h.Send("POST",Base(f.Customer)+"/commands",new{type="connections.importCsv",payload=CsvPayload(f,source)},1);Assert.Equal(HttpStatusCode.ServiceUnavailable,failed.StatusCode);Assert.Equal(before,await State(h));
    }
    [Fact]
    public async Task SnapshotRetirementMarksItsListEntryAndPreservesTheHistoricalReceiptAndInventory()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var saved=await Snapshot(h,f);string original=(await Project(h,f.Customer)).ToJsonString();Guid key=Guid.NewGuid();
        using var retired=await h.Send("POST",Base(f.Customer)+"/snapshots/"+S(saved,"requestId")+"/retire",new{confirmation="RETIRE SNAPSHOT"},1,key);Assert.True(retired.StatusCode==HttpStatusCode.OK,await retired.Content.ReadAsStringAsync(Ct));
        using var list=await h.Send("GET",Base(f.Customer)+"/snapshots?offset=0&limit=20");Assert.True(Assert.Single((await h.Json(list))["items"]!.AsArray())!["retired"]!.GetValue<bool>());
        using var historical=await h.Send("GET",Base(f.Customer)+"/snapshots/operations/"+S(saved,"requestId"));Assert.Equal(HttpStatusCode.OK,historical.StatusCode);var recovered=(await h.Json(historical))["operation"]!;
        Assert.True(JsonNode.DeepEquals(saved["archive"],recovered["archive"]));Assert.Equal(original,(await Project(h,f.Customer)).ToJsonString());
        string before=await State(h);using var replay=await h.Send("POST",Base(f.Customer)+"/snapshots/"+S(saved,"requestId")+"/retire",new{confirmation="RETIRE SNAPSHOT"},1,key);Assert.Equal(HttpStatusCode.OK,replay.StatusCode);Assert.Equal(before,await State(h));
    }
    [Fact]
    public async Task GenericOperationRoutesCannotExtractImportPlansRescuesOrSnapshotArtifacts()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var plan=await Preview(h,f,await Stage(h),"replace");var snapshot=await Snapshot(h,f);
        foreach(var key in new[]{S(plan,"requestId"),S(snapshot,"requestId")})
        foreach(var path in new[]{"/api/v1/operations/"+key,Base(f.Customer)+"/operations/"+key})
        {using var r=await h.Send("GET",path);Assert.Equal(HttpStatusCode.NotFound,r.StatusCode);Assert.DoesNotContain("contentBase64",await r.Content.ReadAsStringAsync(Ct));}
    }
    [Fact]
    public async Task NativeSnapshotRestorationKeepsIdsButIncrementsRevisionAndInvalidatesAnOldUndoEvenForIdenticalValues()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var p=(await Project(h,f.Customer))["ports"]![0]!;
        var changed=await Command(h,f,"ports.update",new{deviceId=S(p,"deviceId"),groupId=S(p,"groupId"),groupType="rj45",portIds=new[]{S(p,"id")},changes=new{label="Edited before snapshot"}});
        Guid operation=Guid.Parse(S(changed,"operationId"));var saved=await Snapshot(h,f);byte[] bytes=Convert.FromBase64String(S(saved["archive"]!,"contentBase64"));
        var staged=await Stage(h,Encoding.UTF8.GetString(bytes));string same=(await Project(h,f.Customer))["ports"]!.ToJsonString();var plan=await PreviewNative(h,f,staged);
        Assert.Equal("preserveNativeTarget",S(plan,"identityPolicy"));using var restored=await Commit(h,f,plan);Assert.True(restored.StatusCode==HttpStatusCode.OK,await restored.Content.ReadAsStringAsync(Ct));
        Assert.Equal(3,await Rev(h,f.Customer));Assert.Equal(same,(await Project(h,f.Customer))["ports"]!.ToJsonString());
        using var eligibility=await h.Send("GET",Base(f.Customer)+"/compensation/eligibility");var value=await h.Json(eligibility);Assert.False(value["canUndo"]!.GetValue<bool>());Assert.False(value["canRedo"]!.GetValue<bool>());
        string before=await State(h);using var old=await h.Send("POST",Base(f.Customer)+"/commands/preview",new{type="operations.compensate",payload=new{operationId=operation}},3);Assert.Equal(HttpStatusCode.Conflict,old.StatusCode);Assert.Equal(before,await State(h));
    }
    private static async Task<JsonObject> PreviewNative(Harness h,Fixture f,Staged source)
    {
        var mapping=new JsonObject{["customers"]=new JsonArray(new JsonObject{["key"]="chosen",["name"]="Explicit snapshot target"}),["assignments"]=new JsonArray(new JsonObject{["sourceKey"]="nativecustomer:"+f.Customer.ToString("D"),["customerKey"]="chosen"})};
        using var r=await h.Send("POST",Base(f.Customer)+"/imports/preview",new{mode="replace",customerRevision=await Rev(h,f.Customer),sources=new[]{new{stageId=S(source.Receipt,"stageId"),originalSha256=Hash(source.Bytes),mapping}}},await h.Revision());Assert.True(r.StatusCode==HttpStatusCode.OK,await r.Content.ReadAsStringAsync(Ct));return await h.Json(r);
    }

    [Fact]
    public async Task DocumentProfileScopedRestoreRequiresAnExplicitOfflineMappingAndRescuesPreviousProfile()
    {
        await using var h=await Harness.Create();var f=await Seed(h);
        await h.Lab.Execute("INSERT INTO customer_document_profile(systemhaus_id,customer_id,technician,project_title,notes) VALUES(@h,@c,'Prior','',''),(@h,@other,'Other customer','','')",("h",h.Lab.House),("c",f.Customer),("other",f.Other));
        var source=await Stage(h,"""{"version":"0.8","name":"Root secret","technician":"Do not assign","rackclickClientMeta":[{"client":"Same","technician":"Wrong"},{"client":"Same","technician":"Chosen"}],"racks":[{"id":"r","name":"One","size":24,"devs":[],"conns":[]}]}""");
        Assert.Equal(2,source.Receipt["documentSources"]!.AsArray().Count);
        var appended=await Preview(h,f,source,"append");
        using var appendResult=await Commit(h,f,appended);Assert.Equal(HttpStatusCode.OK,appendResult.StatusCode);
        Assert.Equal(1,await h.Lab.Count("SELECT count(*) FROM customer_document_profile WHERE customer_id=@c AND technician='Prior'",("c",f.Customer)));

        var mapping=Mapping();mapping["customers"]![0]!["documentSource"]="meta:1";
        using var preview=await h.Send("POST",Base(f.Customer)+"/imports/preview",new{mode="replace",customerRevision=await Rev(h,f.Customer),sources=new[]{new{stageId=S(source.Receipt,"stageId"),originalSha256=Hash(source.Bytes),mapping}}},await h.Revision());
        Assert.True(preview.IsSuccessStatusCode,await preview.Content.ReadAsStringAsync(Ct));
        var plan=await h.Json(preview);Assert.True(plan["sources"]![0]!["writesDocumentProfile"]!.GetValue<bool>());
        using var rescue=await h.Send("GET",Base(f.Customer)+"/imports/"+S(plan,"planId")+"/rescue");Assert.Equal(HttpStatusCode.OK,rescue.StatusCode);
        var old=JsonNode.Parse(await rescue.Content.ReadAsByteArrayAsync(Ct))!;
        Assert.Equal("Prior",S(old["documentProfile"]!,"technician"));
        using var result=await Commit(h,f,plan);Assert.True(result.IsSuccessStatusCode,await result.Content.ReadAsStringAsync(Ct));
        Assert.Equal(1,await h.Lab.Count("SELECT count(*) FROM customer_document_profile WHERE customer_id=@c AND technician='Chosen'",("c",f.Customer)));
        Assert.Equal(1,await h.Lab.Count("SELECT count(*) FROM customer_document_profile WHERE customer_id=@c AND technician='Other customer'",("c",f.Other)));
    }

    [Theory]
    [InlineData("systemhaus.manage")]
    [InlineData("security.manage")]
    [InlineData("customer.create")]
    [InlineData("inventory.edit")]
    [InlineData("reports.export")]
    public async Task EveryImportCapabilityMustRemainGlobalNotOnlyGrantedForTheTarget(string capability)
    {
        await using var h=await Harness.Create();var f=await Seed(h);var source=await Stage(h);var plan=await Preview(h,f,source,"replace");var csv=await Csv(h);long house=await h.Revision();
        await h.Lab.Execute("UPDATE permission_grant SET customer_id=@c WHERE capability=@cap AND customer_group_id IS NULL",("c",f.Customer),("cap",capability));
        string before=await State(h);
        using(var preview=await h.Send("POST",Base(f.Customer)+"/imports/preview",PreviewBody(source),house))Assert.Equal(HttpStatusCode.Forbidden,preview.StatusCode);
        using(var commit=await Commit(h,f,plan))Assert.Equal(HttpStatusCode.Forbidden,commit.StatusCode);
        using(var csvPreview=await h.Send("GET",Base(f.Customer)+$"/racks/{f.Rack:D}/imports/csv/{S(csv.Receipt,"stageId")}/preview?originalSha256={Hash(csv.Bytes)}",revision:1))Assert.Equal(HttpStatusCode.Forbidden,csvPreview.StatusCode);
        using(var csvCommit=await h.Send("POST",Base(f.Customer)+"/commands",new{type="connections.importCsv",payload=CsvPayload(f,csv)},1))Assert.Equal(HttpStatusCode.Forbidden,csvCommit.StatusCode);
        Assert.Equal(before,await State(h));
    }
    [Fact]
    public async Task ReplacementRequiresDeleteButAppendDoesNot()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var source=await Stage(h);var replacement=await Preview(h,f,source,"replace");
        await h.Lab.Execute("DELETE FROM permission_grant WHERE capability='inventory.delete'");string before=await State(h);
        using(var denied=await Commit(h,f,replacement))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        using(var denied=await h.Send("POST",Base(f.Customer)+"/imports/preview",PreviewBody(source,"replace"),await h.Revision()))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        Assert.Equal(before,await State(h));var append=await Preview(h,f,source);using var added=await Commit(h,f,append);Assert.Equal(HttpStatusCode.OK,added.StatusCode);
    }
    [Fact]
    public async Task AnotherGlobalAdministratorCannotReadOwnedPlansRescuesSnapshotsOrStagedBytes()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var stage=await Stage(h);var plan=await Preview(h,f,stage,"replace");var snap=await Snapshot(h,f);
        var user=await h.Lab.AddUser("p05.another.global");
        await h.Lab.Execute("INSERT INTO user_group_member(systemhaus_id,user_id,group_id) SELECT systemhaus_id,@u,group_id FROM user_group_member WHERE user_id=@a",("u",user.Id),("a",h.Lab.Admin.Id));
        using var login=await h.Send("POST","/api/v1/auth/login",new{username=user.UserName,password=MfaAccountManagementTests.Laboratory.Password});Assert.Equal(HttpStatusCode.OK,login.StatusCode);
        string cookie=login.Headers.GetValues("Set-Cookie").Single(v=>v.StartsWith("RackClick.Session=",StringComparison.Ordinal)).Split(';')[0];
        async Task<JsonObject> Read(string path,HttpStatusCode expected)
        {using var request=new HttpRequestMessage(HttpMethod.Get,path);request.Headers.Add("Cookie",cookie);using var response=await h.Client.SendAsync(request,Ct);Assert.Equal(expected,response.StatusCode);return await h.Json(response);}
        var operation=await Read(Base(f.Customer)+"/imports/operations/"+S(plan,"requestId"),HttpStatusCode.OK);Assert.Equal("notRecorded",S(operation,"state"));Assert.Null(operation["operation"]);
        await Read(Base(f.Customer)+"/imports/"+S(plan,"planId")+"/rescue",HttpStatusCode.NotFound);
        var snapshot=await Read(Base(f.Customer)+"/snapshots/operations/"+S(snap,"requestId"),HttpStatusCode.OK);Assert.Equal("notRecorded",S(snapshot,"state"));
        Assert.Empty((await Read(Base(f.Customer)+"/snapshots",HttpStatusCode.OK))["items"]!.AsArray());
        await Read("/api/v1/imports/"+S(stage.Receipt,"stageId")+"/original",HttpStatusCode.NotFound);
    }
    [Fact]
    public async Task MutationRoutesRejectForeignOriginWrongCsrfAndActorWithoutWriting()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var stage=await Stage(h);var plan=await Preview(h,f,stage);var snap=await Snapshot(h,f);var csv=await Csv(h);
        var writes=new (string Path,object Body,long Revision)[]{
            (Base(f.Customer)+"/imports/preview",PreviewBody(stage),await h.Revision()),
            (Base(f.Customer)+"/imports/"+S(plan,"planId")+"/commit",CommitBody(plan),plan["systemhausRevision"]!.GetValue<long>()),
            (Base(f.Customer)+"/snapshots",new{label="Rejected snapshot"},1),
            (Base(f.Customer)+"/snapshots/"+S(snap,"requestId")+"/retire",new{confirmation="RETIRE SNAPSHOT"},1),
            (Base(f.Customer)+"/commands",new{type="connections.importCsv",payload=CsvPayload(f,csv)},1)};
        string before=await State(h);
        foreach(var write in writes)
        {
            using(var rejected=await h.Send("POST",write.Path,write.Body,write.Revision,origin:"https://foreign.invalid"))Assert.Equal(HttpStatusCode.Forbidden,rejected.StatusCode);
            using(var rejected=await h.Send("POST",write.Path,write.Body,write.Revision,csrf:"wrong"))Assert.Equal(HttpStatusCode.Forbidden,rejected.StatusCode);
            using(var rejected=await h.Send("POST",write.Path,write.Body,write.Revision,actor:Guid.NewGuid()))Assert.Equal(HttpStatusCode.Conflict,rejected.StatusCode);
        }
        Assert.Equal(before,await State(h));
    }
    [Fact]
    public async Task SnapshotPagesDoNotDiscardTheTwentyFirstReceiptAndOldRevisionCannotCreateAnother()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var all=new HashSet<string>();
        for(int i=0;i<21;i++)all.Add(S(await Snapshot(h,f,"Named snapshot "+i),"requestId"));
        using var a=await h.Send("GET",Base(f.Customer)+"/snapshots?offset=0&limit=20");var first=await h.Json(a);Assert.Equal(21,first["total"]!.GetValue<int>());Assert.Equal(20,first["items"]!.AsArray().Count);Assert.Equal(20,first["nextOffset"]!.GetValue<int>());
        using var b=await h.Send("GET",Base(f.Customer)+"/snapshots?offset=20&limit=20");var last=await h.Json(b);Assert.Null(last["nextOffset"]);Assert.Single(last["items"]!.AsArray());
        Assert.True(all.SetEquals(first["items"]!.AsArray().Concat(last["items"]!.AsArray()).Select(x=>S(x!,"requestId"))));
        await Command(h,f,"rack.update",new{id=f.Rack,name="Edited revision"});string before=await State(h);
        using var stale=await h.Send("POST",Base(f.Customer)+"/snapshots",new{label="Stale"},1);Assert.Equal(HttpStatusCode.PreconditionFailed,stale.StatusCode);Assert.Equal(before,await State(h));
    }
    [Fact]
    public async Task MaintenanceExclusiveAdmissionRejectsNewImportAndSnapshotWithoutWriting()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var stage=await Stage(h);string before=await State(h);
        await using var db=await h.Lab.RuntimeSource.OpenConnectionAsync(Ct);await using var tx=await db.BeginTransactionAsync(Ct);
        await using(var gate=new NpgsqlCommand("SELECT pg_advisory_xact_lock(81726202,hashtext(current_database()))",db,tx))await gate.ExecuteNonQueryAsync(Ct);
        using(var import=await h.Send("POST",Base(f.Customer)+"/imports/preview",PreviewBody(stage),await h.Revision()))Assert.Equal(HttpStatusCode.ServiceUnavailable,import.StatusCode);
        using(var snapshot=await h.Send("POST",Base(f.Customer)+"/snapshots",new{label="During maintenance"},1))Assert.Equal(HttpStatusCode.ServiceUnavailable,snapshot.StatusCode);
        Assert.Equal(before,await State(h));
    }

    private static async Task<JsonObject> PreparedInverseConsent(Harness h,Fixture f,Guid operation,long revision,bool redo=false)
    {
        string runtime=new NpgsqlConnectionStringBuilder(h.Lab.RuntimeConnection).Username!;
        await h.Lab.Execute($"GRANT EXECUTE ON FUNCTION public.rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) TO {runtime}");
        string type=redo?"operations.redo":"operations.compensate";using var planned=await h.Send("POST",Base(f.Customer)+"/commands/preview",new{type,payload=new{operationId=operation}},revision);Assert.True(planned.StatusCode==HttpStatusCode.OK,await planned.Content.ReadAsStringAsync(Ct));var preview=await h.Json(planned);
        using var acknowledged=await h.Send("POST",Base(f.Customer)+"/compensation/previews/"+S(preview,"previewId")+"/ack",new{previewId=S(preview,"previewId"),expectedRevision=revision,acknowledgedImpact=true,reservedPortIds=Array.Empty<Guid>(),acknowledgedReserved=false},revision);Assert.True(acknowledged.StatusCode==HttpStatusCode.OK,await acknowledged.Content.ReadAsStringAsync(Ct));return await h.Json(acknowledged);
    }
    [Fact]
    public async Task APreparedUndoConsentBeforeNativeReplacementCannotAbaOverwriteTheRestoredInventory()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var p=(await Project(h,f.Customer))["ports"]![0]!;
        var edited=await Command(h,f,"ports.update",new{deviceId=S(p,"deviceId"),groupId=S(p,"groupId"),groupType="rj45",portIds=new[]{S(p,"id")},changes=new{label="Before consent"}});Guid operation=Guid.Parse(S(edited,"operationId"));
        var consent=await PreparedInverseConsent(h,f,operation,2);var saved=await Snapshot(h,f);var stage=await Stage(h,Encoding.UTF8.GetString(Convert.FromBase64String(S(saved["archive"]!,"contentBase64"))));var plan=await PreviewNative(h,f,stage);using(var restored=await Commit(h,f,plan))Assert.Equal(HttpStatusCode.OK,restored.StatusCode);
        h.Client.DefaultRequestHeaders.Add("X-RackClick-Consent-Id",S(consent,"consentId"));
        try{string before=await State(h);using var stale=await h.Send("POST",Base(f.Customer)+"/commands",new{type="operations.compensate",payload=new{operationId=operation}},2);Assert.Equal(HttpStatusCode.PreconditionFailed,stale.StatusCode);Assert.Equal(before,await State(h));}
        finally{h.Client.DefaultRequestHeaders.Remove("X-RackClick-Consent-Id");}
    }
    [Fact]
    public async Task ARedoPreparedBeforeNativeReplacementCannotRecreateOldInventoryAfterRestore()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var p=(await Project(h,f.Customer))["ports"]![0]!;
        var edited=await Command(h,f,"ports.update",new{deviceId=S(p,"deviceId"),groupId=S(p,"groupId"),groupType="rj45",portIds=new[]{S(p,"id")},changes=new{label="Before undo"}});Guid operation=Guid.Parse(S(edited,"operationId"));var consent=await PreparedInverseConsent(h,f,operation,2);
        JsonObject undone;h.Client.DefaultRequestHeaders.Add("X-RackClick-Consent-Id",S(consent,"consentId"));
        try{undone=await Command(h,f,"operations.compensate",new{operationId=operation},2);}finally{h.Client.DefaultRequestHeaders.Remove("X-RackClick-Consent-Id");}
        Guid undoId=Guid.Parse(S(undone,"operationId"));using(var available=await h.Send("GET",Base(f.Customer)+"/compensation/eligibility"))Assert.True((await h.Json(available))["canRedo"]!.GetValue<bool>());
        var saved=await Snapshot(h,f);var stage=await Stage(h,Encoding.UTF8.GetString(Convert.FromBase64String(S(saved["archive"]!,"contentBase64"))));var plan=await PreviewNative(h,f,stage);using(var restored=await Commit(h,f,plan))Assert.Equal(HttpStatusCode.OK,restored.StatusCode);
        Assert.Equal(4,await Rev(h,f.Customer));string before=await State(h);using var denied=await h.Send("POST",Base(f.Customer)+"/commands/preview",new{type="operations.redo",payload=new{operationId=undoId}},4);Assert.Equal(HttpStatusCode.Conflict,denied.StatusCode);Assert.Equal(before,await State(h));
    }
    [Fact]
    public async Task ImportPermissionRevokedWhileWaitingForHouseLockPreventsAllEffectsAfterTheWait()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var plan=await Preview(h,f,await Stage(h),"replace");
        await using var db=await h.Lab.RuntimeSource.OpenConnectionAsync(Ct);await using var tx=await db.BeginTransactionAsync(Ct);
        await using(var hold=new NpgsqlCommand("SELECT id FROM systemhaus WHERE id=@h FOR UPDATE",db,tx)){hold.Parameters.AddWithValue("h",h.Lab.House);await hold.ExecuteScalarAsync(Ct);}
        var pending=Commit(h,f,plan);
        try
        {
            bool waiting=false;
            for(int i=0;i<200;i++)
            {
                await using var observed=new NpgsqlCommand("SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND pg_backend_pid()=ANY(pg_blocking_pids(pid))",db,tx);
                waiting=Convert.ToInt64(await observed.ExecuteScalarAsync(Ct))>0;
                if(waiting)break;await Task.Delay(20,Ct);
            }
            Assert.True(waiting,"The client import must actually be waiting for the retained House lock");
            await h.Lab.Execute("DELETE FROM permission_grant WHERE capability='reports.export'");
        }
        finally{await tx.RollbackAsync(Ct);}
        string before=await State(h);using var denied=await pending;Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);Assert.Equal(before,await State(h));
    }

    [Fact]
    public async Task CommittedReplacementReplayRequiresCurrentDeleteButHistoricalReceiptReadDoesNotRepeatItsEffect()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var plan=await Preview(h,f,await Stage(h),"replace");Guid key=Guid.NewGuid();
        using(var done=await Commit(h,f,plan,key))Assert.Equal(HttpStatusCode.OK,done.StatusCode);
        await h.Lab.Execute("DELETE FROM permission_grant WHERE capability='inventory.delete'");string before=await State(h);
        using(var denied=await Commit(h,f,plan,key))Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        using var historical=await h.Send("GET",Base(f.Customer)+"/imports/operations/"+key);Assert.Equal(HttpStatusCode.OK,historical.StatusCode);Assert.Equal("committed",S(await h.Json(historical),"state"));Assert.Equal(before,await State(h));
    }
    [Fact]
    public async Task RevokedTargetReadHidesCustomerPlansSnapshotsAndCsvWithoutChangingData()
    {
        await using var h=await Harness.Create();var f=await Seed(h);var plan=await Preview(h,f,await Stage(h));var snap=await Snapshot(h,f);var csv=await Csv(h);
        await h.Lab.Execute("DELETE FROM permission_grant WHERE capability='inventory.read'");string before=await State(h);
        foreach(string path in new[]{Base(f.Customer)+"/imports/operations/"+S(plan,"requestId"),Base(f.Customer)+"/imports/"+S(plan,"planId")+"/rescue",Base(f.Customer)+"/snapshots",Base(f.Customer)+"/snapshots/operations/"+S(snap,"requestId"),Base(f.Customer)+$"/racks/{f.Rack:D}/imports/csv/{S(csv.Receipt,"stageId")}/preview?originalSha256={Hash(csv.Bytes)}"})
        {using var denied=await h.Send("GET",path,revision:1);Assert.Equal(HttpStatusCode.NotFound,denied.StatusCode);}
        Assert.Equal(before,await State(h));
    }
}
