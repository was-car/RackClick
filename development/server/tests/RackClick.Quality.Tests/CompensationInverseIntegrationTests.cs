using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Real original -> preview -> exact reserved ACK -> inverse -> typed redo.
// Reuses the coordinator-observed GREEN40 original fixture without editing it.
// The small native-row oracle may materialize these synthetic fixtures; product
// evidence/ACK code must retain its own streaming bounds. No HTTP/GUI/VM claims.
public sealed class CompensationInverseIntegrationTests
{
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static readonly string[] NativeTables=["inventory_site","inventory_building","inventory_room","inventory_rack","inventory_device",
        "inventory_port_group","inventory_port","inventory_connection","inventory_connection_endpoint"];
    private static MethodInfo ForwardMethod(string name)=>typeof(CompensationForwardCaptureIntegrationTests)
        .GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static)??throw new InvalidOperationException("Frozen original fixture method missing");
    private sealed class OriginalFixture(object value):IAsyncDisposable
    {
        public object Value=>value;
        public T Get<T>(string name)=>(T)(value.GetType().GetProperty(name,BindingFlags.Public|BindingFlags.Instance)
            ?.GetValue(value)??throw new InvalidOperationException("Frozen original fixture property missing"));
        public Actor Actor=>Get<Actor>("Actor");
        public Guid Customer=>Get<Guid>("Customer");
        public InventoryStore Store=>Get<InventoryStore>("Store");
        public ValueTask DisposeAsync()=>((IAsyncDisposable)value).DisposeAsync();
    }
    private static async Task<OriginalFixture> Seed()
    {
        var task=(Task)ForwardMethod("Seed").Invoke(null,null)!;await task;
        return new(task.GetType().GetProperty("Result")!.GetValue(task)!);
    }
    private static JsonObject J(object value)=>JsonSerializer.SerializeToNode(value,Json)!.AsObject();
    private static InventoryCommandRequest Request(string type,Guid operation)
        =>new(type,JsonSerializer.SerializeToElement(new{operationId=operation},Json));
    private static async Task<NpgsqlConnection> Open(bool owner=false)
    {
        string key=owner?"RACKCLICK_TEST_COMPENSATION_OWNER_PG":"RACKCLICK_TEST_COMPENSATION_PG";
        var db=new NpgsqlConnection(Environment.GetEnvironmentVariable(key)??throw new InvalidOperationException("Isolated inverse integration fixture required"));
        await db.OpenAsync(Ct);
        Assert.Equal(owner,await Scalar(db,null,"SELECT current_user=pg_get_userbyid(datdba) FROM pg_database WHERE datname=current_database()"));
        if(!owner)Assert.Equal(false,await Scalar(db,null,"SELECT rolsuper OR has_schema_privilege(current_user,'public','CREATE') FROM pg_roles WHERE rolname=current_user"));
        return db;
    }
    private static async Task<object?> Scalar(NpgsqlConnection db,NpgsqlTransaction? tx,string sql,params(string,object)[] values)
    {
        await using var command=new NpgsqlCommand(sql,db,tx);foreach(var(name,value)in values)command.Parameters.AddWithValue(name,value);
        return await command.ExecuteScalarAsync(Ct);
    }
    private static async Task<Dictionary<string,string[]>> Native(OriginalFixture f)
    {
        // Owner is used only as an independent read-only oracle, never to run
        // an original or inverse command or to manufacture audit/evidence.
        await using var db=await Open(true);await using var tx=await db.BeginTransactionAsync(Ct);
        await Scalar(db,tx,"SET TRANSACTION READ ONLY; SET LOCAL TIME ZONE 'UTC'");
        var snapshot=new Dictionary<string,string[]>(StringComparer.Ordinal);
        foreach(string table in NativeTables)
        {
            string order=table=="inventory_connection_endpoint"?"t.connection_id,t.ordinal":"t.id";
            await using var command=new NpgsqlCommand($"SELECT to_jsonb(t)::text FROM public.{table} t WHERE t.systemhaus_id=@h AND t.customer_id=@c ORDER BY {order}",db,tx);
            command.Parameters.AddWithValue("h",f.Actor.HouseId);command.Parameters.AddWithValue("c",f.Customer);
            await using var rows=await command.ExecuteReaderAsync(Ct);var values=new List<string>();
            while(await rows.ReadAsync(Ct))values.Add(rows.GetString(0));snapshot.Add(table,values.ToArray());
        }
        await tx.CommitAsync(Ct);return snapshot;
    }
    private static async Task EqualNative(OriginalFixture f,IReadOnlyDictionary<string,string[]> expected,long revision)
    {
        var actual=await Native(f);foreach(string table in NativeTables)Assert.Equal(expected[table],actual[table]);
        await using var db=await Open();Assert.Equal(revision,await Scalar(db,null,"SELECT revision FROM customer WHERE systemhaus_id=@h AND id=@c",("h",f.Actor.HouseId),("c",f.Customer)));
    }
    private static async Task<CompensationOperationMetadata> Metadata(OriginalFixture f,Guid operation)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        var value=await CompensationOperationStore.ResolveOwnByOperationAsync(db,tx,f.Actor.HouseId,f.Customer,f.Actor.Id,operation,Ct);
        await tx.CommitAsync(Ct);return value;
    }
    private static async Task<string> OriginalDigest(OriginalFixture f,Guid operation)
    {
        await using var db=await Open();
        return (string)(await Scalar(db,null,"""
          SELECT encode(sha256(convert_to(jsonb_build_object('audit',to_jsonb(a),'operation',to_jsonb(o))::text,'UTF8')),'hex')
          FROM audit_event a JOIN operation o ON o.systemhaus_id=a.systemhaus_id AND o.actor_id=a.actor_id AND o.request_id=a.request_id
          WHERE a.id=@op AND a.systemhaus_id=@h AND a.actor_id=@a
          """,("op",operation),("h",f.Actor.HouseId),("a",f.Actor.Id)))!;
    }
    private sealed record Step(InventoryCommandRequest Request,long Expected,Guid RequestId,Guid ConsentId,string Receipt,Guid Operation);
    private static async Task<Step> Inverse(OriginalFixture f,CompensationOperationMetadata original,Guid causal,bool redo,long expected)
    {
        var request=Request(redo?"operations.redo":"operations.compensate",causal);
        string direction=redo?"redoV2":"undoV2";
        var preview=await f.Store.PreviewCompensationV2(f.Actor,f.Customer,request,expected,Ct);
        Assert.Equal(2,preview.FormatVersion);Assert.Equal(f.Customer,preview.CustomerId);Assert.Equal(expected,preview.Revision);
        Assert.NotEqual(Guid.Empty,preview.PreviewId);Assert.Equal(DateTimeKind.Utc,preview.ExpiresAtUtc.Kind);
        Assert.Equal(direction,preview.Direction);Assert.Equal(original.OperationId,preview.OriginalOperationId);Assert.Equal(causal,preview.CausalOperationId);
        Assert.Equal(original.EvidenceKind,preview.EvidenceKind);Assert.Equal("original",preview.EvidenceOrigin);Assert.Equal(original.EvidenceRootSha256,preview.EvidenceRootSha256);
        Assert.Equal(original.EvidenceKind=="group"?"group-array-v2":"native-uuid-stream-v1",preview.ReservedProfile);
        using var reservedBytes=new MemoryStream();
        await f.Store.WriteCompensationReservedPortsV2(f.Actor,f.Customer,preview.PreviewId,reservedBytes,Ct);reservedBytes.Position=0;
        var reserved=await JsonSerializer.DeserializeAsync<Guid[]>(reservedBytes,Json,Ct)??throw new InvalidOperationException("Reserved array missing");
        Assert.Equal(preview.ReservedCount,reserved.LongLength);Assert.DoesNotContain(Guid.Empty,reserved);
        Assert.Equal(reserved.Length,reserved.Distinct().Count());Assert.Equal(reserved.Order().ToArray(),reserved);
        using var acknowledgement=new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(new{previewId=preview.PreviewId,expectedRevision=expected,
            acknowledgedImpact=true,reservedPortIds=reserved,acknowledgedReserved=reserved.Length>0},Json),false);
        var consent=await f.Store.AcknowledgeCompensationV2(f.Actor,f.Customer,preview.PreviewId,acknowledgement,Ct);
        Assert.NotEqual(Guid.Empty,consent.ConsentId);Assert.Equal(preview.PreviewId,consent.PreviewId);Assert.True(consent.ExpiresAtUtc<=preview.ExpiresAtUtc);
        Guid requestId=Guid.NewGuid();string receipt=await f.Store.ExecuteCompensationV2(f.Actor,f.Customer,request,expected,requestId,consent.ConsentId,Ct);
        using var committed=JsonDocument.Parse(receipt);var root=committed.RootElement;
        Assert.Equal(f.Customer,root.GetProperty("customerId").GetGuid());Assert.Equal(expected+1,root.GetProperty("revision").GetInt64());
        Assert.Equal(requestId,root.GetProperty("requestId").GetGuid());Guid operation=root.GetProperty("operationId").GetGuid();Assert.NotEqual(Guid.Empty,operation);
        Assert.NotEqual(causal,operation);Assert.NotEqual(original.OperationId,operation);
        var control=root.GetProperty("result");Assert.Equal(2,control.GetProperty("formatVersion").GetInt32());Assert.Equal(direction,control.GetProperty("direction").GetString());
        Assert.Equal(original.OperationId,control.GetProperty("originalOperationId").GetGuid());Assert.Equal(causal,control.GetProperty("causalOperationId").GetGuid());
        Assert.Equal(original.EvidenceId,control.GetProperty("evidenceId").GetGuid());Assert.Equal(original.EvidenceRootSha256,control.GetProperty("evidenceRootSha256").GetString());
        Assert.Equal(consent.ConsentId,control.GetProperty("consentId").GetGuid());Assert.Equal(original.ResourceId,control.GetProperty("resourceId").GetGuid());
        var metadata=await Metadata(f,operation);
        Assert.Equal(redo?"redo":"undo",metadata.Mode);Assert.Equal(original.SourceCommand,metadata.SourceCommand);Assert.Equal(original.OperationId,metadata.OriginalOperationId);
        Assert.Equal(causal,metadata.CausalOperationId);Assert.Equal(original.ResourceId,metadata.ResourceId);Assert.Equal(requestId,metadata.RequestId);
        Assert.Equal(original.EvidenceId,metadata.EvidenceId);Assert.Equal(original.EvidenceRootSha256,metadata.EvidenceRootSha256);Assert.Equal(original.EvidenceKind,metadata.EvidenceKind);
        Assert.Equal(expected,metadata.BeforeRevision);Assert.Equal(expected+1,metadata.AfterRevision);Assert.Equal(consent.ConsentId,metadata.ConsentId);
        Assert.Equal("inventory-request-v2-consent",metadata.DigestProfile);Assert.Equal(2,metadata.GuardProfile);
        return new(request,expected,requestId,consent.ConsentId,receipt,operation);
    }
    private static async Task Replay(OriginalFixture f,Step step,IReadOnlyDictionary<string,string[]> expected,long revision)
    {
        string replay=await f.Store.ExecuteCompensationV2(f.Actor,f.Customer,step.Request,step.Expected,step.RequestId,step.ConsentId,Ct);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(step.Receipt),JsonNode.Parse(replay)));
        await EqualNative(f,expected,revision);
        await using var db=await Open();Assert.Equal(1L,await Scalar(db,null,"SELECT count(*) FROM operation WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@q",
            ("h",f.Actor.HouseId),("a",f.Actor.Id),("q",step.RequestId)));
    }
    private static async Task<(string Command,JsonObject Payload)> Variant(OriginalFixture f,string variant)
    {
        Guid[] devices=f.Get<Guid[]>("Devices"),groups=f.Get<Guid[]>("Groups"),powerPorts=f.Get<Guid[]>("PowerPorts");Guid[][] ports=f.Get<Guid[][]>("Ports");Guid powerGroup=f.Get<Guid>("PowerGroup");
        if(variant=="V01")return("ports.update",J(new{deviceId=devices[0],groupId=groups[0],groupType="rj45",portIds=new[]{ports[0][1]},
            changes=new{status="reserved",label="Synthetic port \u00e9",color="#123456",face="rear",poe=true,watts=12.34567890123456789m}}));
        if(variant=="V02")return("ports.update",J(new{deviceId=devices[0],groupId=powerGroup,groupType="power",portIds=new[]{powerPorts[0]},
            changes=new{powerRole="outlet",properties=new{syntheticRoleNote="Explicit generic socket",nested=new{preserved=true}}}}));
        Guid[] kept=ports[0],removed=[];int add=0;
        if(variant=="V03")add=1;
        if(variant is "V04"or"V05"){kept=ports[0][..3];removed=[ports[0][3]];add=variant=="V05"?2:0;}
        if(variant=="V08")
        {
            await using var owner=await Open(true);await Scalar(owner,null,"UPDATE inventory_port SET status='reserved' WHERE id=@p",("p",ports[1][0]));
            kept=ports[0][1..];removed=[ports[0][0]];
        }
        var lan=J(new{id=groups[0],type="rj45",name="LAN",prefix="P",retainedPortIds=kept,addCount=add});
        var power=J(new{id=powerGroup,type=variant=="V07"?"sfp":"power",name="Power",prefix="",retainedPortIds=powerPorts,addCount=0});
        if(variant=="V06")
        {
            lan["name"]="Renamed synthetic LAN";lan["prefix"]="LAN ";lan["retainedPortIds"]=JsonSerializer.SerializeToNode(kept.Reverse().ToArray(),Json);
            power["name"]="Renamed synthetic second group";power["prefix"]="PWR ";power["retainedPortIds"]=JsonSerializer.SerializeToNode(powerPorts.Reverse().ToArray(),Json);
        }
        var desired=variant=="V06"?new JsonArray(power,lan):new JsonArray(lan,power);
        return("device.editPortGroups",new JsonObject{["deviceId"]=devices[0].ToString("D"),["groups"]=desired,["removedPortIds"]=JsonSerializer.SerializeToNode(removed,Json)});
    }
    private static async Task Flow(string commandOrVariant,bool repeatUndo=false)
    {
        await using var f=await Seed();string command;JsonObject payload;
        if(commandOrVariant.StartsWith('V'))(command,payload)=await Variant(f,commandOrVariant);
        else{command=commandOrVariant;payload=(JsonObject)ForwardMethod("Payload").Invoke(null,[f.Value,command])!;}
        var before=await Native(f);
        var originalReceipt=await (Task<JsonObject>)ForwardMethod("ExecuteOriginal").Invoke(null,[f.Value,command,payload])!;
        Guid originalId=originalReceipt["operationId"]!.GetValue<Guid>();var original=await Metadata(f,originalId);
        var after=await Native(f);string originalDigest=await OriginalDigest(f,originalId);
        // Initial RED must occur in the new Preview stub only AFTER the real
        // original command has committed and its complete GREEN40 checks ran.
        var undo=await Inverse(f,original,originalId,false,2);await EqualNative(f,before,3);await Replay(f,undo,before,3);
        Assert.Equal(originalDigest,await OriginalDigest(f,originalId));
        var redo=await Inverse(f,original,undo.Operation,true,3);await EqualNative(f,after,4);await Replay(f,redo,after,4);
        Assert.Equal(originalDigest,await OriginalDigest(f,originalId));
        // Historical replay remains a receipt lookup even after the next typed
        // control commits. It must not re-run its effect or renew eligibility.
        await Replay(f,undo,after,4);
        if(repeatUndo)
        {
            var undoAgain=await Inverse(f,original,redo.Operation,false,4);await EqualNative(f,before,5);await Replay(f,undoAgain,before,5);
            await Replay(f,redo,before,5);Assert.Equal(originalDigest,await OriginalDigest(f,originalId));
        }
        await using var db=await Open();
        Assert.Equal(repeatUndo?4L:3L,await Scalar(db,null,"SELECT count(*) FROM inventory_compensation_operation_metadata WHERE systemhaus_id=@h AND customer_id=@c AND actor_id=@a",
            ("h",f.Actor.HouseId),("c",f.Customer),("a",f.Actor.Id)));
        string docTable=original.EvidenceKind=="group"?"inventory_compensation_group_document":"inventory_compensation_journal_rows_document";
        Assert.Equal(1L,await Scalar(db,null,$"SELECT count(*) FROM {docTable} WHERE systemhaus_id=@h AND customer_id=@c AND actor_id=@a",
            ("h",f.Actor.HouseId),("c",f.Customer),("a",f.Actor.Id)));
    }
    [Theory]
    [InlineData("building.create")]
    [InlineData("building.delete")]
    [InlineData("building.update")]
    [InlineData("connections.create")]
    [InlineData("connections.createBatch")]
    [InlineData("connections.disconnect")]
    [InlineData("connections.reconnect")]
    [InlineData("connections.update")]
    [InlineData("device.create")]
    [InlineData("device.createFromCatalog")]
    [InlineData("device.createFromPrivateTemplate")]
    [InlineData("device.createFromSharedTemplate")]
    [InlineData("device.createHardware")]
    [InlineData("device.delete")]
    [InlineData("device.editPortGroups")]
    [InlineData("device.move")]
    [InlineData("device.reorder")]
    [InlineData("device.update")]
    [InlineData("devices.delete")]
    [InlineData("ports.update")]
    [InlineData("rack.assignRoom")]
    [InlineData("rack.create")]
    [InlineData("rack.createHardware")]
    [InlineData("rack.delete")]
    [InlineData("rack.duplicate")]
    [InlineData("rack.update")]
    [InlineData("room.create")]
    [InlineData("room.delete")]
    [InlineData("room.update")]
    [InlineData("site.create")]
    [InlineData("site.delete")]
    [InlineData("site.update")]
    public Task All32RealOriginalsUndoRedoExactNativeRowsWithNewConsent(string command)=>Flow(command);
    [Theory]
    [InlineData("V01")]
    [InlineData("V02")]
    [InlineData("V03")]
    [InlineData("V04")]
    [InlineData("V05")]
    [InlineData("V06")]
    [InlineData("V07")]
    [InlineData("V08")]
    public Task AllEightPortAndGroupVariantsUndoRedoExactNativeRows(string variant)=>Flow(variant);
    [Fact]
    public Task C20TypedControlReceiptsSupportOriginalUndoRedoUndoAndHistoricalReplay()=>Flow("ports.update",true);
}
