using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Boundary integration over the real original-command fixture. Each test owns
// its synthetic customer. Owner access only seeds/reads inventory; all commands
// use the existing restricted runtime/live session. No VM or historical receipt
// is modified, and no hand-made operation/evidence stands in for the original.
public sealed class CompensationGroupBoundaryIntegrationTests
{
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static readonly string[] Tables=["inventory_site","inventory_building","inventory_room","inventory_rack","inventory_device",
        "inventory_port_group","inventory_port","inventory_connection","inventory_connection_endpoint"];
    private static MethodInfo Forward(string name)=>typeof(CompensationForwardCaptureIntegrationTests)
        .GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic)??throw new InvalidOperationException("Frozen forward fixture unavailable");
    private sealed class Fixture(object value):IAsyncDisposable
    {
        public object Value=>value;
        public T Get<T>(string name)=>(T)(value.GetType().GetProperty(name)!.GetValue(value)!);
        public Actor Actor=>Get<Actor>("Actor");public Guid Customer=>Get<Guid>("Customer");
        public Guid Device=>Get<Guid[]>("Devices")[0];public InventoryStore Store=>Get<InventoryStore>("Store");
        public Guid[] Groups { get; }=Enumerable.Range(0,32).Select(_=>Guid.NewGuid()).ToArray();
        public Guid[] Ports { get; }=Enumerable.Range(0,3072).Select(_=>Guid.NewGuid()).ToArray();
        public Guid[] Cables { get; }=Enumerable.Range(0,32).Select(_=>Guid.NewGuid()).ToArray();
        public ValueTask DisposeAsync()=>((IAsyncDisposable)value).DisposeAsync();
    }
    private static async Task<NpgsqlConnection> Open(bool owner=false)
    {
        string name=owner?"RACKCLICK_TEST_COMPENSATION_OWNER_PG":"RACKCLICK_TEST_COMPENSATION_PG";
        var db=new NpgsqlConnection(Environment.GetEnvironmentVariable(name)??throw new InvalidOperationException("Isolated boundary fixture required"));
        await db.OpenAsync(Ct);
        Assert.Equal(owner,await Scalar(db,null,"SELECT current_user=pg_get_userbyid(datdba) FROM pg_database WHERE datname=current_database()"));
        if(!owner)Assert.Equal(false,await Scalar(db,null,"SELECT rolsuper OR has_schema_privilege(current_user,'public','CREATE') FROM pg_roles WHERE rolname=current_user"));
        return db;
    }
    private static async Task<object?> Scalar(NpgsqlConnection db,NpgsqlTransaction? tx,string sql,params(string,object)[] args)
    {
        await using var query=new NpgsqlCommand(sql,db,tx);query.CommandTimeout=120;
        foreach(var(name,value)in args)query.Parameters.AddWithValue(name,value);
        return await query.ExecuteScalarAsync(Ct);
    }
    private static async Task<Fixture> Seed(bool empty=false,bool largeNote=false)
    {
        var task=(Task)Forward("Seed").Invoke(null,null)!;await task;
        var f=new Fixture(task.GetType().GetProperty("Result")!.GetValue(task)!);
        await using var db=await Open(true);await using var tx=await db.BeginTransactionAsync(Ct);
        await Scalar(db,tx,"""
          DELETE FROM inventory_connection WHERE id=ANY(@cables);
          DELETE FROM inventory_port WHERE device_id=@d;
          DELETE FROM inventory_port_group WHERE device_id=@d;
          """,("cables",new[]{f.Get<Guid>("Connection"),f.Get<Guid>("InternalConnection")}), ("d",f.Device));
        if(!empty)
        {
            await Scalar(db,tx,"""
              INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order)
                SELECT id,@h,@c,@d,'rj45','Boundary group '||n::text,'LAN ',(n-1)::integer
                  FROM unnest(@groups::uuid[]) WITH ORDINALITY AS g(id,n);
              INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,watts,properties)
                SELECT p.id,@h,@c,@d,(@groups::uuid[])[((p.n-1)/96+1)::integer],
                  CASE WHEN p.n%2=0 THEN 'rj45_poe' ELSE 'rj45' END,
                  ((p.n-1)%96+1)::integer,((p.n-1)%96)::integer,'Boundary port',
                  CASE WHEN p.n%96=5 THEN 'reserved' ELSE 'free' END,p.n%2=0,
                  CASE WHEN p.n%96=1 THEN 0.123456789012345678901234567890123456789::numeric
                    WHEN p.n%96=3 THEN 0::numeric ELSE NULL END,
                  jsonb_build_object('synthetic',true,'precision','native')
                FROM unnest(@ports::uuid[]) WITH ORDINALITY AS p(id,n);
              INSERT INTO inventory_connection(id,systemhaus_id,customer_id,note,created_at)
                SELECT id,@h,@c,'Boundary cable','2026-11-01T01:23:45.123456+02:00'
                FROM unnest(@links::uuid[]) AS links(id);
              INSERT INTO inventory_connection_endpoint(systemhaus_id,customer_id,connection_id,ordinal,port_id)
                SELECT @h,@c,l.id,e.ord,(@ports::uuid[])[((l.n-1)*96+CASE WHEN e.ord=0 THEN 1 ELSE 96 END)::integer]
                FROM unnest(@links::uuid[]) WITH ORDINALITY AS l(id,n) CROSS JOIN(VALUES(0::smallint),(1::smallint))e(ord);
              """,("h",f.Actor.HouseId),("c",f.Customer),("d",f.Device),("groups",f.Groups),("ports",f.Ports),("links",f.Cables));
            if(largeNote)await Scalar(db,tx,"UPDATE inventory_connection SET note=repeat('x',9*1024*1024)||' Î© ðŸ˜€' WHERE id=@id",("id",f.Cables[0]));
        }
        await tx.CommitAsync(Ct);return f;
    }
    private static JsonObject J(object value)=>JsonSerializer.SerializeToNode(value,Json)!.AsObject();
    private static JsonObject Payload(Fixture f,string mode)
    {
        Guid[] removed=[];var groups=new JsonArray();
        if(mode=="remove")removed=f.Ports;
        else if(mode is "replace"or"add")
        {
            if(mode=="replace")removed=f.Ports;
            for(int g=0;g<32;g++)groups.Add(J(new{type="rj45",name="New boundary group "+g,prefix="N ",retainedPortIds=Array.Empty<Guid>(),addCount=96}));
        }
        else if(mode=="mixed")
        {
            removed=Enumerable.Range(0,32).SelectMany(g=>f.Ports.Skip(g*96+48).Take(48)).ToArray();
            for(int g=0;g<32;g++)groups.Add(J(new{id=f.Groups[g],type="rj45",name="Mixed boundary group "+g,prefix="M ",
                retainedPortIds=f.Ports.Skip(g*96).Take(48).Reverse().ToArray(),addCount=48}));
        }
        else if(mode=="reorder")
            for(int g=31;g>=0;g--)groups.Add(J(new{id=f.Groups[g],type="rj45",name="Reordered boundary group "+g,prefix="R ",
                retainedPortIds=f.Ports.Skip(g*96).Take(96).Reverse().ToArray(),addCount=0}));
        else throw new InvalidOperationException("Closed synthetic boundary mode expected");
        return new JsonObject{["deviceId"]=f.Device,["groups"]=groups,["removedPortIds"]=JsonSerializer.SerializeToNode(removed,Json)};
    }
    private static async Task<Dictionary<string,string[]>> Native(Fixture f)
    {
        await using var db=await Open(true);await using var tx=await db.BeginTransactionAsync(Ct);
        await Scalar(db,tx,"SET TRANSACTION READ ONLY; SET LOCAL TIME ZONE 'UTC'");
        var result=new Dictionary<string,string[]>(StringComparer.Ordinal);
        foreach(string table in Tables)
        {
            string key=table=="inventory_connection_endpoint"?"t.connection_id,t.ordinal":"t.id";
            await using var query=new NpgsqlCommand($"SELECT to_jsonb(t)::text FROM public.{table} t WHERE t.systemhaus_id=@h AND t.customer_id=@c ORDER BY {key}",db,tx);
            query.Parameters.AddWithValue("h",f.Actor.HouseId);query.Parameters.AddWithValue("c",f.Customer);
            await using var rows=await query.ExecuteReaderAsync(Ct);var values=new List<string>();
            while(await rows.ReadAsync(Ct))values.Add(rows.GetString(0));result.Add(table,values.ToArray());
        }
        await tx.CommitAsync(Ct);return result;
    }
    private static async Task EqualNative(Fixture f,IReadOnlyDictionary<string,string[]> expected,long revision)
    {
        var actual=await Native(f);foreach(string table in Tables)Assert.Equal(expected[table],actual[table]);
        await using var db=await Open();Assert.Equal(revision,await Scalar(db,null,"SELECT revision FROM customer WHERE id=@c",("c",f.Customer)));
    }
    private static async Task<(Guid Operation,string Receipt,InventoryCommandRequest Request,Guid RequestId,Guid Consent)> Inverse(Fixture f,Guid causal,bool redo,long revision)
    {
        var request=new InventoryCommandRequest(redo?"operations.redo":"operations.compensate",JsonSerializer.SerializeToElement(new{operationId=causal},Json));
        var preview=await f.Store.PreviewCompensationV2(f.Actor,f.Customer,request,revision,Ct);
        Assert.Equal("group",preview.EvidenceKind);Assert.Equal("group-array-v2",preview.ReservedProfile);
        using var reservedBytes=new MemoryStream();await f.Store.WriteCompensationReservedPortsV2(f.Actor,f.Customer,preview.PreviewId,reservedBytes,Ct);
        reservedBytes.Position=0;var reserved=(await JsonSerializer.DeserializeAsync<Guid[]>(reservedBytes,Json,Ct))!;
        Assert.Equal(preview.ReservedCount,reserved.LongLength);
        using var ack=new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(new{previewId=preview.PreviewId,expectedRevision=revision,
            acknowledgedImpact=true,reservedPortIds=reserved,acknowledgedReserved=reserved.Length>0},Json),false);
        var consent=await f.Store.AcknowledgeCompensationV2(f.Actor,f.Customer,preview.PreviewId,ack,Ct);
        Guid q=Guid.NewGuid();string receipt=await f.Store.ExecuteCompensationV2(f.Actor,f.Customer,request,revision,q,consent.ConsentId,Ct);
        using var doc=JsonDocument.Parse(receipt);Assert.Equal(revision+1,doc.RootElement.GetProperty("revision").GetInt64());
        return(doc.RootElement.GetProperty("operationId").GetGuid(),receipt,request,q,consent.ConsentId);
    }
    [Theory]
    [InlineData("remove")]
    [InlineData("replace")]
    [InlineData("mixed")]
    [InlineData("reorder")]
    [InlineData("add")]
    public async Task MaximumThirtyTwoByNinetySixOriginalUndoRedoPreservesEveryNativeRowAndUuid(string mode)
    {
        await using var f=await Seed(empty:mode=="add");var before=await Native(f);var payload=Payload(f,mode);
        var original=await (Task<JsonObject>)Forward("ExecuteOriginal").Invoke(null,[f.Value,"device.editPortGroups",payload])!;
        Guid operation=original["operationId"]!.GetValue<Guid>();var after=await Native(f);
        Assert.Equal(mode=="remove"?0:32,after["inventory_port_group"].Length-before["inventory_port_group"].Length+(mode=="add"?0:32));
        var undo=await Inverse(f,operation,false,2);await EqualNative(f,before,3);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(undo.Receipt),JsonNode.Parse(await f.Store.ExecuteCompensationV2(f.Actor,f.Customer,undo.Request,2,undo.RequestId,undo.Consent,Ct))));
        await EqualNative(f,before,3);
        var redo=await Inverse(f,undo.Operation,true,3);await EqualNative(f,after,4);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(redo.Receipt),JsonNode.Parse(await f.Store.ExecuteCompensationV2(f.Actor,f.Customer,redo.Request,3,redo.RequestId,redo.Consent,Ct))));
        await EqualNative(f,after,4);
    }
    [Fact]
    public async Task NineMiBCableCanMakeLegacySupplementUnavailableWithoutBlockingCompleteNativeGroupEvidence()
    {
        await using var f=await Seed(largeNote:true);var before=await Native(f);var payload=Payload(f,"reorder");
        var original=await (Task<JsonObject>)Forward("ExecuteOriginal").Invoke(null,[f.Value,"device.editPortGroups",payload])!;
        Guid operation=original["operationId"]!.GetValue<Guid>();await using var db=await Open();
        Assert.Equal(false,await Scalar(db,null,"SELECT (before_json->'data'->'groupEditEvidence'->>'complete')::boolean FROM audit_event WHERE id=@id",("id",operation)));
        Assert.Equal(false,await Scalar(db,null,"SELECT (after_json->'data'->'groupEditEvidence'->>'complete')::boolean FROM audit_event WHERE id=@id",("id",operation)));
        Assert.Equal(12L,await Scalar(db,null,"""
          SELECT count(*) FROM inventory_compensation_evidence_manifest m JOIN inventory_compensation_operation_metadata o ON o.evidence_id=m.evidence_id
          WHERE o.operation_id=@id
          """,("id",operation)));
        Assert.Equal(true,await Scalar(db,null,"""
          SELECT m.byte_length>8388608 AND m.part_count>128
          FROM inventory_compensation_evidence_manifest m JOIN inventory_compensation_operation_metadata o ON o.evidence_id=m.evidence_id
          WHERE o.operation_id=@id AND m.section='beforeConnections'
          """,("id",operation)));
        var after=await Native(f);var undo=await Inverse(f,operation,false,2);await EqualNative(f,before,3);
        await Inverse(f,undo.Operation,true,3);await EqualNative(f,after,4);
    }
    [Fact]
    public async Task ImpactPreviewFailsClosedDuringExclusiveMaintenanceWithoutCreatingATokenOrEffects()
    {
        await using var f=await Seed(empty:true);var before=await Native(f);var payload=Payload(f,"add");
        var request=new InventoryCommandRequest("device.editPortGroups",JsonSerializer.SerializeToElement(payload,Json));
        await using var blocker=await Open(true);
        Assert.Equal(true,await Scalar(blocker,null,"SELECT pg_catalog.pg_try_advisory_lock(81726202,pg_catalog.hashtext(pg_catalog.current_database()))"));
        try
        {
            var error=await Assert.ThrowsAsync<DomainError>(()=>f.Store.Preview(f.Actor,f.Customer,request,1,Ct));
            Assert.Equal(503,error.Status);Assert.Equal("inventory_maintenance_busy",error.Code);
        }
        finally
        {
            Assert.Equal(true,await Scalar(blocker,null,"SELECT pg_catalog.pg_advisory_unlock(81726202,pg_catalog.hashtext(pg_catalog.current_database()))"));
        }
        await EqualNative(f,before,1);await using var db=await Open();
        Assert.Equal(0L,await Scalar(db,null,"SELECT count(*) FROM audit_event WHERE systemhaus_id=@h AND actor_id=@a",("h",f.Actor.HouseId),("a",f.Actor.Id)));
        Assert.Equal(0L,await Scalar(db,null,"SELECT count(*) FROM operation WHERE systemhaus_id=@h AND actor_id=@a",("h",f.Actor.HouseId),("a",f.Actor.Id)));
    }

}
