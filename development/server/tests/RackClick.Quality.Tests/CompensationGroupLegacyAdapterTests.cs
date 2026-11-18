using System.Text.Json;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class CompensationGroupLegacyAdapterTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static Guid Id(string name)
    {using var doc=JsonDocument.Parse(File.ReadAllText(Environment.GetEnvironmentVariable("RACKCLICK_GROUP_REPOSITORY_FIXTURE")!));return doc.RootElement.GetProperty(name).GetGuid();}
    private static async Task<NpgsqlConnection> Open(bool owner=false)
    {
        var db=new NpgsqlConnection(Environment.GetEnvironmentVariable(owner?"RACKCLICK_TEST_COMPENSATION_OWNER_PG":"RACKCLICK_TEST_COMPENSATION_PG"));await db.OpenAsync(Ct);
        await using var check=new NpgsqlCommand("SELECT current_user=pg_get_userbyid(datdba) FROM pg_database WHERE datname=current_database()",db);
        Assert.Equal(owner,(bool)(await check.ExecuteScalarAsync(Ct))!);return db;
    }
    private static async Task<string> Sql(NpgsqlConnection db,NpgsqlTransaction tx,string sql,params(string,object)[]extra)
    {
        await using var cmd=new NpgsqlCommand(sql,db,tx);
        foreach(string name in new[]{"house","actor","customer","device","group","port","ext_port","connection"})cmd.Parameters.AddWithValue(name,Id(name));
        foreach(var(name,value)in extra)cmd.Parameters.AddWithValue(name,value);
        return Convert.ToString(await cmd.ExecuteScalarAsync(Ct),System.Globalization.CultureInfo.InvariantCulture)!;
    }
    private const string LegacyState="""
      SELECT jsonb_build_object('formatVersion',1,'complete',true,'systemhausId',@house,'customerId',@customer,'deviceId',@device,
       'groups',(SELECT coalesce(jsonb_agg(to_jsonb(t)ORDER BY id),'[]')FROM inventory_port_group t WHERE device_id=@device),
       'ports',(SELECT coalesce(jsonb_agg(to_jsonb(t)ORDER BY id),'[]')FROM inventory_port t WHERE device_id=@device),
       'connections',(SELECT coalesce(jsonb_agg(to_jsonb(t)ORDER BY id),'[]')FROM inventory_connection t WHERE EXISTS(
          SELECT 1 FROM inventory_connection_endpoint e JOIN inventory_port p ON p.id=e.port_id WHERE e.connection_id=t.id AND p.device_id=@device)),
       'connectionEndpoints',(SELECT coalesce(jsonb_agg(to_jsonb(e)ORDER BY connection_id,ordinal),'[]')FROM inventory_connection_endpoint e WHERE EXISTS(
          SELECT 1 FROM inventory_connection_endpoint endpoint JOIN inventory_port p ON p.id=endpoint.port_id
           WHERE endpoint.connection_id=e.connection_id AND p.device_id=@device)))::text
      """;
    private sealed record Scenario(Guid Original,Guid OriginalRequest,Guid Causal,Guid CausalRequest,long BeforeRevision,long AfterRevision,long EligibleRevision,string Before,string After,Guid? AddedPort);
    private static async Task<Scenario> Original(NpgsqlConnection db,NpgsqlTransaction tx,string kind="metadata",bool large=false)
    {
        if(large)await Sql(db,tx,"UPDATE inventory_connection SET note=repeat('x',8388609) WHERE id=@connection");
        string before=await Sql(db,tx,LegacyState);
        Guid added=Guid.NewGuid();
        await Sql(db,tx,kind switch
        {
            "metadata"=>"UPDATE inventory_port_group SET name='Legacy Ω',prefix='NEW' WHERE id=@group",
            "reduction"=>"DELETE FROM inventory_connection WHERE id=@connection; DELETE FROM inventory_port WHERE id=@port; DELETE FROM inventory_port_group WHERE id=@group",
            "growth"=>"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order) VALUES(@added,@house,@customer,@device,@group,'rj45',2,1)",
            _=>throw new InvalidOperationException()
        },("added",added));
        string after=await Sql(db,tx,LegacyState);long revision=long.Parse(await Sql(db,tx,"SELECT revision FROM customer WHERE id=@customer"),System.Globalization.CultureInfo.InvariantCulture);
        Guid original=Guid.NewGuid(),request=Guid.NewGuid();
        string body=JsonSerializer.Serialize(new{resourceId=Id("device"),createdIds=kind=="growth"?new[]{added}:Array.Empty<Guid>(),removedIds=kind=="reduction"?new[]{Id("port")}:Array.Empty<Guid>()});
        await Receipt(db,tx,original,request,"device.editPortGroups",revision,before,after,body);
        return new(original,request,original,request,revision,revision+1,revision+1,before,after,kind=="growth"?added:null);
    }
    private static Task<string> Receipt(NpgsqlConnection db,NpgsqlTransaction tx,Guid operation,Guid request,string command,long revision,string before,string after,string result)
        =>Sql(db,tx,"""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
           VALUES(@op,@house,@actor,@request,@action,@device,
            jsonb_build_object('customerId',@customer,'revision',@revision,'data',jsonb_build_object('groupEditEvidence',@old::jsonb)||
              CASE WHEN @action='inventory.operations.compensate' THEN jsonb_build_object('kind',@result::jsonb->'compensationKind') ELSE '{}'::jsonb END),
            jsonb_build_object('customerId',@customer,'revision',@next,'data',jsonb_build_object('groupEditEvidence',@new::jsonb)||
              CASE WHEN @action='inventory.operations.compensate' THEN jsonb_build_object('kind',@result::jsonb->'compensationKind') ELSE '{}'::jsonb END));
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
           VALUES(@house,@actor,@request,repeat('a',64),jsonb_build_object('customerId',@customer,'requestId',@request,
            'operationId',@op,'revision',@next,'result',@result::jsonb));
          UPDATE customer SET revision=@next WHERE id=@customer;
          """,("op",operation),("request",request),("action","inventory."+command),("revision",revision),("next",revision+1),("old",before),("new",after),("result",result));
    private static async Task<Scenario> LegacyUndo(NpgsqlConnection db,NpgsqlTransaction tx,string kind)
    {
        var s=await Original(db,tx,kind);
        if(kind=="growth")await Sql(db,tx,"DELETE FROM inventory_port WHERE id=@added",("added",s.AddedPort!.Value));
        else await Sql(db,tx,"""
          INSERT INTO inventory_port_group SELECT * FROM jsonb_populate_recordset(NULL::inventory_port_group,@old::jsonb->'groups');
          INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,watts,color,face,power_role,properties)
           SELECT id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,watts,color,face,power_role,properties
           FROM jsonb_populate_recordset(NULL::inventory_port,@old::jsonb->'ports');
          INSERT INTO inventory_connection SELECT * FROM jsonb_populate_recordset(NULL::inventory_connection,@old::jsonb->'connections');
          INSERT INTO inventory_connection_endpoint SELECT * FROM jsonb_populate_recordset(NULL::inventory_connection_endpoint,@old::jsonb->'connectionEndpoints');
          """,("old",s.Before));
        Guid undo=Guid.NewGuid(),request=Guid.NewGuid();
        string result=kind=="growth"?JsonSerializer.Serialize(new{resourceId=Id("device"),compensationKind="groupGrowth",removedPortIds=new[]{s.AddedPort!.Value},removedGroupIds=Array.Empty<Guid>(),compensatedOperationId=s.Original}):
            JsonSerializer.Serialize(new{resourceId=Id("device"),compensationKind="groupReduction",restoredPortIds=new[]{Id("port")},restoredGroupIds=new[]{Id("group")},restoredConnectionIds=new[]{Id("connection")},compensatedOperationId=s.Original});
        await Receipt(db,tx,undo,request,"operations.compensate",s.AfterRevision,s.After,s.Before,result);
        return s with{Causal=undo,CausalRequest=request,EligibleRevision=s.AfterRevision+1};
    }
    private static Task<CompensationGroupLegacyImport> Prepare(NpgsqlConnection db,NpgsqlTransaction tx,Scenario s)
        =>CompensationGroupLegacyAdapter.PrepareAsync(db,tx,Id("house"),Id("customer"),Id("actor"),s.Original,s.Causal,s.EligibleRevision,Ct);
    private static Task<CompensationGroupEvidencePublication> Seal(NpgsqlConnection db,NpgsqlTransaction tx,Scenario s,CompensationGroupLegacyImport p)
        =>CompensationGroupEvidenceRepository.SealLegacyAsync(db,tx,p.Draft,Id("actor"),s.Original,p.SourceRequest,p.BeforeRevision,p.AfterRevision,p.LegacyBinding,Ct);
    private static Task<string> AuditBytes(NpgsqlConnection db,NpgsqlTransaction tx,Scenario s)=>Sql(db,tx,"""
      SELECT jsonb_build_object('before',a.before_json,'after',a.after_json,'result',o.result_json)::text FROM audit_event a
       JOIN operation o ON o.systemhaus_id=a.systemhaus_id AND o.actor_id=a.actor_id AND o.request_id=a.request_id WHERE a.id=@original
      """,("original",s.Original));
    [Fact]public async Task OriginalV1BecomesExplicitSupplementWithoutChangingAnyOriginalBytes()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx);string old=await AuditBytes(db,tx,s);
        var p=await Prepare(db,tx,s);var value=await Seal(db,tx,s,p);
        Assert.Equal(s.OriginalRequest,p.SourceRequest);Assert.Equal(s.BeforeRevision,p.BeforeRevision);Assert.Equal(s.AfterRevision,p.AfterRevision);
        Assert.Equal(s.EligibleRevision,p.LegacyBinding.EligibilityRevision);Assert.Equal(s.Causal,p.LegacyBinding.CausalOperationId);
        Assert.Equal("legacy_supplement",await Sql(db,tx,"SELECT capture_kind FROM inventory_compensation_group_document WHERE evidence_id=@ev",("ev",p.Draft.EvidenceId)));
        Assert.Equal(old,await AuditBytes(db,tx,s));Assert.Equal(12,value.Document.Sections.Count);
    }
    [Theory][InlineData("growth")][InlineData("reduction")]
    public async Task OwnPureLegacyUndoCanSupplyTheImmediateRedoFence(string kind)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await LegacyUndo(db,tx,kind);
        var p=await Prepare(db,tx,s);await Seal(db,tx,s,p);Assert.Equal(s.Causal,p.LegacyBinding.CausalOperationId);Assert.Equal(s.CausalRequest,p.LegacyBinding.CausalRequestId);
        Assert.Equal(s.EligibleRevision,p.LegacyBinding.EligibilityRevision);
    }
    [Fact]public async Task ForeignActorAndOriginalAreHiddenBeforeEvidenceMaterialization()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx);
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationGroupLegacyAdapter.PrepareAsync(db,tx,Id("house"),Id("customer"),Guid.NewGuid(),s.Original,s.Causal,s.EligibleRevision,Ct));Assert.Equal(404,error.Status);
        error=await Assert.ThrowsAsync<DomainError>(()=>Prepare(db,tx,s with{Original=Guid.NewGuid()}));Assert.Equal(404,error.Status);
        Assert.Equal("0",await Sql(db,tx,"SELECT count(*) FROM inventory_compensation_group_row WHERE evidence_id NOT IN (SELECT evidence_id FROM inventory_compensation_group_document)"));
    }
    [Theory][InlineData("incomplete")][InlineData("extra")][InlineData("wrong_scope")][InlineData("wrong_row_type")]
    public async Task InvalidLegacyEvidenceCannotBeReconstructedOrPartiallyPublished(string failure)
    {
        await using var db=await Open(true);await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx);
        string mutation=failure switch
        {
            "incomplete"=>"jsonb_set(before_json,'{data,groupEditEvidence,complete}','false')",
            "extra"=>"jsonb_set(before_json,'{data,groupEditEvidence}',(before_json#>'{data,groupEditEvidence}')||'{\"unexpected\":1}')",
            "wrong_scope"=>"jsonb_set(before_json,'{data,groupEditEvidence,customerId}',to_jsonb(gen_random_uuid()))",
            _=>"jsonb_set(before_json,'{data,groupEditEvidence,ports,0,gn}','\"one\"')"
        };
        await Sql(db,tx,$"UPDATE audit_event SET before_json={mutation} WHERE id=@original",("original",s.Original));
        var error=await Assert.ThrowsAsync<DomainError>(async()=>{var p=await Prepare(db,tx,s);await Seal(db,tx,s,p);});Assert.Equal(422,error.Status);
        Assert.Equal("0",await Sql(db,tx,"SELECT count(*) FROM inventory_compensation_group_document"));
    }
    [Fact]public async Task LaterCustomerCommitCannotRenewTheOriginalEligibilityFence()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx);
        await Sql(db,tx,"UPDATE customer SET revision=revision+1 WHERE id=@customer");var error=await Assert.ThrowsAsync<DomainError>(()=>Prepare(db,tx,s));Assert.Equal(409,error.Status);
        error=await Assert.ThrowsAsync<DomainError>(()=>Prepare(db,tx,s with{EligibleRevision=s.EligibleRevision+1}));Assert.Equal(409,error.Status);
    }
    [Fact]public async Task ArbitraryCausalReceiptOrForgedUndoLinkIsRejected()
    {
        await using var db=await Open(true);await using var tx=await db.BeginTransactionAsync(Ct);var s=await LegacyUndo(db,tx,"reduction");
        await Sql(db,tx,"UPDATE operation SET result_json=jsonb_set(result_json,'{result,compensatedOperationId}',to_jsonb(gen_random_uuid())) WHERE request_id=@request",("request",s.CausalRequest));
        var error=await Assert.ThrowsAsync<DomainError>(()=>Prepare(db,tx,s));Assert.Equal(422,error.Status);
    }
    [Fact]public async Task CurrentRemoteAnchorIsLabelledAsObservationNotInventedHistory()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx,"reduction");
        await Sql(db,tx,"UPDATE inventory_port SET label='observed now Ω' WHERE id=@ext_port");var p=await Prepare(db,tx,s);await Seal(db,tx,s,p);
        Assert.Equal("observed now Ω",await Sql(db,tx,"SELECT row_data->>'label' FROM inventory_compensation_group_row WHERE evidence_id=@ev AND section='externalPortAnchors'",("ev",p.Draft.EvidenceId)));
        Assert.Equal(s.EligibleRevision,p.LegacyBinding.EligibilityRevision);
    }
    [Fact]public async Task TamperedOldAuditBundleInvalidatesThePersistedSupplement()
    {
        await using var db=await Open(true);await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx);var p=await Prepare(db,tx,s);var sealedValue=await Seal(db,tx,s,p);
        await Sql(db,tx,"UPDATE audit_event SET before_json=before_json||'{\"unexpected\":1}' WHERE id=@original",("original",s.Original));
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationGroupEvidenceRepository.VerifyAsync(db,tx,sealedValue.Identity,Ct));Assert.Equal(422,error.Status);
    }
    [Fact]public async Task MonolithicV1BeyondItsNativeEightMiBCeilingIsRejected()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx,large:true);
        var error=await Assert.ThrowsAsync<DomainError>(()=>Prepare(db,tx,s));Assert.Equal(422,error.Status);
    }
    [Fact]public async Task OuterRollbackRetiresPreparedRowsAndRootTogether()
    {
        Guid evidence;
        await using(var db=await Open())await using(var tx=await db.BeginTransactionAsync(Ct))
        {var s=await Original(db,tx);var p=await Prepare(db,tx,s);evidence=p.Draft.EvidenceId;await Seal(db,tx,s,p);await tx.RollbackAsync(Ct);}
        await using var check=await Open();await using var read=await check.BeginTransactionAsync(Ct);
        Assert.Equal("0",await Sql(check,read,"SELECT count(*) FROM inventory_compensation_group_row WHERE evidence_id=@ev",("ev",evidence)));
        Assert.Equal("0",await Sql(check,read,"SELECT count(*) FROM inventory_compensation_group_document WHERE evidence_id=@ev",("ev",evidence)));
    }
}
