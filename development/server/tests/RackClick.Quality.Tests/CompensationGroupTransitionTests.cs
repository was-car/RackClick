using System.Text.Json;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class CompensationGroupTransitionTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static Guid Id(string name)
    {using var doc=JsonDocument.Parse(File.ReadAllText(Environment.GetEnvironmentVariable("RACKCLICK_GROUP_REPOSITORY_FIXTURE")!));return doc.RootElement.GetProperty(name).GetGuid();}
    private static async Task<NpgsqlConnection> Open()
    {var db=new NpgsqlConnection(Environment.GetEnvironmentVariable("RACKCLICK_TEST_COMPENSATION_PG"));await db.OpenAsync(Ct);return db;}
    private static async Task<string> Sql(NpgsqlConnection db,NpgsqlTransaction tx,string sql,params(string,object)[]extra)
    {
        await using var cmd=new NpgsqlCommand(sql,db,tx);
        foreach(string name in new[]{"house","actor","customer","device","group","port","ext_port","connection"})cmd.Parameters.AddWithValue(name,Id(name));
        foreach(var(name,value)in extra)cmd.Parameters.AddWithValue(name,value);
        return Convert.ToString(await cmd.ExecuteScalarAsync(Ct),System.Globalization.CultureInfo.InvariantCulture)!;
    }
    private static Task<string> State(NpgsqlConnection db,NpgsqlTransaction tx)=>Sql(db,tx,"""
        SELECT jsonb_build_object('groups',(SELECT coalesce(jsonb_agg(to_jsonb(t)ORDER BY id),'[]')FROM inventory_port_group t WHERE customer_id=@customer),
          'ports',(SELECT coalesce(jsonb_agg(to_jsonb(t)ORDER BY id),'[]')FROM inventory_port t WHERE customer_id=@customer),
          'connections',(SELECT coalesce(jsonb_agg(to_jsonb(t)ORDER BY id),'[]')FROM inventory_connection t WHERE customer_id=@customer),
          'endpoints',(SELECT coalesce(jsonb_agg(to_jsonb(t)ORDER BY connection_id,ordinal),'[]')FROM inventory_connection_endpoint t WHERE customer_id=@customer))::text
        """);
    private static Task Apply(NpgsqlConnection db,NpgsqlTransaction tx,CompensationGroupEvidencePublication p,bool redo=false,Guid[]? reserved=null,Func<CancellationToken,Task>? validate=null)
        =>CompensationGroupTransition.ApplyAsync(db,tx,p.Identity,redo,reserved??[],validate??(_=>Task.CompletedTask),Ct);
    private static async Task<(CompensationGroupEvidencePublication P,string Before,string After)> Scenario(NpgsqlConnection db,NpgsqlTransaction tx,string mode)
    {
        // The generic editor cannot silently disconnect a retained port for a
        // retype. This scenario starts disconnected before the original capture.
        if(mode=="retype")await Sql(db,tx,"DELETE FROM inventory_connection WHERE id=@connection");
        await Sql(db,tx,"UPDATE inventory_port SET type='rj45_poe',poe=false,label='literal Ω',watts=0.125,face='rear',properties='{\"exact\":\"東京\"}' WHERE id=@port");
        string before=await State(db,tx);
        var draft=await CompensationGroupEvidenceRepository.CaptureBeforeAsync(db,tx,Id("house"),Id("customer"),Id("device"),Ct);
        string mutation=mode switch
        {
            "metadata"=>"UPDATE inventory_port_group SET name='Name Ω',prefix='P',sort_order=0 WHERE id=@group",
            "retype"=>"UPDATE inventory_port_group SET type='sfp' WHERE id=@group; UPDATE inventory_port SET type='sfp',poe=false WHERE id=@port",
            "mixed"=>"""
              DELETE FROM inventory_connection WHERE id=@connection;
              DELETE FROM inventory_port WHERE id=@port; DELETE FROM inventory_port_group WHERE id=@group;
              INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order)
               VALUES(@newgroup,@house,@customer,@device,'rj45','Replacement','NEW',0);
              INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order)
               VALUES(@newport,@house,@customer,@device,@newgroup,'rj45',1,0);
              """,
            _=>throw new InvalidOperationException()
        };
        await Sql(db,tx,mutation,("newgroup",Guid.NewGuid()),("newport",Guid.NewGuid()));
        await CompensationGroupEvidenceRepository.CaptureAfterAsync(db,tx,draft,Ct);
        var op=Guid.NewGuid();var request=Guid.NewGuid();long revision=long.Parse(await Sql(db,tx,"SELECT revision FROM customer WHERE id=@customer"),System.Globalization.CultureInfo.InvariantCulture);
        await Sql(db,tx,"""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
           VALUES(@op,@house,@actor,@request,'inventory.device.editPortGroups',@device,
             jsonb_build_object('customerId',@customer,'revision',@revision),jsonb_build_object('customerId',@customer,'revision',@next));
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
           VALUES(@house,@actor,@request,repeat('a',64),jsonb_build_object('customerId',@customer,'revision',@next,
             'requestId',@request,'operationId',@op,'result',jsonb_build_object('resourceId',@device,
             'createdIds',(SELECT coalesce(jsonb_agg(x.id),'[]'::jsonb)FROM
               (SELECT row_id id FROM inventory_compensation_group_row WHERE evidence_id=@ev AND section IN ('afterGroups','afterPorts')
                EXCEPT ALL SELECT row_id FROM inventory_compensation_group_row WHERE evidence_id=@ev AND section IN ('beforeGroups','beforePorts'))x),
             'removedIds',(SELECT coalesce(jsonb_agg(row_id),'[]'::jsonb)FROM inventory_compensation_group_row x WHERE evidence_id=@ev AND section='beforePorts'
               AND NOT EXISTS(SELECT 1 FROM inventory_compensation_group_row y WHERE y.evidence_id=x.evidence_id AND y.section='afterPorts' AND y.row_id=x.row_id)))));
          UPDATE customer SET revision=@next WHERE id=@customer;
          """,("op",op),("request",request),("revision",revision),("next",revision+1),("ev",draft.EvidenceId));
        var publication=await CompensationGroupEvidenceRepository.SealAsync(db,tx,draft,Id("actor"),op,request,revision,revision+1,Ct);
        return(publication,before,await State(db,tx));
    }
    [Theory][InlineData("metadata")][InlineData("mixed")][InlineData("retype")]
    public async Task UndoRedoRestoresEveryLiteralRowAndOriginalIdentities(string mode)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await Scenario(db,tx,mode);
        await Apply(db,tx,s.P);Assert.Equal(s.Before,await State(db,tx));await Apply(db,tx,s.P,true);Assert.Equal(s.After,await State(db,tx));
        await Apply(db,tx,s.P);Assert.Equal(s.Before,await State(db,tx));
    }
    [Fact]public async Task ChangedRemoteAnchorIsConflictAndWritesNothing()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await Scenario(db,tx,"mixed");
        await Sql(db,tx,"UPDATE inventory_port SET label='changed outside original' WHERE id=@ext_port");string state=await State(db,tx);
        var e=await Assert.ThrowsAsync<DomainError>(()=>Apply(db,tx,s.P));Assert.Equal(409,e.Status);Assert.Equal(state,await State(db,tx));
    }
    [Fact]public async Task UnrecordedLocalPortIsConflictAndIsPreserved()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await Scenario(db,tx,"metadata");
        await Sql(db,tx,"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order) SELECT @new,systemhaus_id,customer_id,device_id,group_id,type,99,99 FROM inventory_port WHERE id=@port",("new",Guid.NewGuid()));
        string state=await State(db,tx);var e=await Assert.ThrowsAsync<DomainError>(()=>Apply(db,tx,s.P));Assert.Equal(409,e.Status);Assert.Equal(state,await State(db,tx));
    }
    [Fact]public async Task RestoredUuidOccupiedOutsideDeviceIsConflictWithoutAdoption()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await Scenario(db,tx,"mixed");
        await Sql(db,tx,"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order) SELECT @port,systemhaus_id,customer_id,device_id,group_id,type,100,100 FROM inventory_port WHERE id=@ext_port");
        string state=await State(db,tx);var e=await Assert.ThrowsAsync<DomainError>(()=>Apply(db,tx,s.P));Assert.Equal(409,e.Status);Assert.Equal(state,await State(db,tx));
    }
    [Fact]public async Task ReservedAbsentLocalAndRemoteNeedExactNewAcknowledgement()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await Sql(db,tx,"UPDATE inventory_port SET status='reserved' WHERE id IN (@port,@ext_port)");var s=await Scenario(db,tx,"mixed");string state=await State(db,tx);
        foreach(var ack in new[]{Array.Empty<Guid>(),new[]{Id("port")},new[]{Id("port"),Id("ext_port"),Guid.NewGuid()},new[]{Id("port"),Id("port"),Id("ext_port")}})
        {var e=await Assert.ThrowsAsync<DomainError>(()=>Apply(db,tx,s.P,reserved:ack));Assert.Equal(409,e.Status);Assert.Equal(state,await State(db,tx));}
        await Apply(db,tx,s.P,reserved:[Id("ext_port"),Id("port")]);Assert.Equal(s.Before,await State(db,tx));
    }
    [Fact]public async Task TargetValidationFailureRollsBackRowsAndLeavesCallerTransactionUsable()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await Scenario(db,tx,"mixed");
        await Assert.ThrowsAsync<DomainError>(()=>Apply(db,tx,s.P,validate:_=>throw new DomainError(409,"synthetic_physical_conflict")));
        Assert.Equal(s.After,await State(db,tx));Assert.Equal("1",await Sql(db,tx,"SELECT 1"));
    }
}
