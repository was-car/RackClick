using System.Data;
using System.Text.Json;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Synthetic old-writer receipts, deliberately without a journal GUC. Large JSON
// strings below are fixture oracles only; the production adapter must stay SQL.
public sealed class CompensationJournalLegacyAdapterTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private sealed record Case(Guid H,Guid A,Guid C,Guid Device,Guid Remote,Guid Group,Guid RemoteGroup,Guid Port,Guid RemotePort,
        Guid Site,Guid Building,Guid Room,Guid Rack,Guid Wire);
    private sealed record Scenario(Case Case,Guid O,Guid Request,Guid Causal,Guid CausalRequest,long Eligibility,string Before,string After);
    private static async Task<NpgsqlConnection> Open(bool owner=false)
    {
        var db=new NpgsqlConnection(Environment.GetEnvironmentVariable(owner?"RACKCLICK_TEST_COMPENSATION_OWNER_PG":"RACKCLICK_TEST_COMPENSATION_PG"));await db.OpenAsync(Ct);
        await using var check=new NpgsqlCommand("SELECT current_user=pg_get_userbyid(datdba) FROM pg_database WHERE datname=current_database()",db);
        Assert.Equal(owner,(bool)(await check.ExecuteScalarAsync(Ct))!);return db;
    }
    private static async Task<object?> Sql(NpgsqlConnection db,NpgsqlTransaction? tx,Case c,string sql,params(string,object)[]extra)
    {
        await using var command=new NpgsqlCommand(sql,db,tx);
        foreach(var(n,v)in new[]{("h",c.H),("a",c.A),("c",c.C),("device",c.Device),("remote",c.Remote),("g",c.Group),("rg",c.RemoteGroup),
            ("p",c.Port),("q",c.RemotePort),("site",c.Site),("building",c.Building),("room",c.Room),("rack",c.Rack),("wire",c.Wire)})command.Parameters.AddWithValue(n,v);
        foreach(var(n,v)in extra)command.Parameters.AddWithValue(n,v);return await command.ExecuteScalarAsync(Ct);
    }
    private static async Task<Case> Seed(NpgsqlConnection db,NpgsqlTransaction tx,int ports=3)
    {
        Guid h,a;
        await using(var query=new NpgsqlCommand("SELECT h.id,u.id FROM systemhaus h JOIN app_user u ON u.systemhaus_id=h.id ORDER BY u.id LIMIT 1",db,tx))
        await using(var row=await query.ExecuteReaderAsync(Ct)){Assert.True(await row.ReadAsync(Ct));h=row.GetGuid(0);a=row.GetGuid(1);}
        var c=new Case(h,a,Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),
            Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid());
        await Sql(db,tx,c,"""
          INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'Synthetic legacy ports',1);
          INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES(@site,@h,@c,'Site');
          INSERT INTO inventory_building(id,systemhaus_id,customer_id,site_id,name) VALUES(@building,@h,@c,@site,'Building');
          INSERT INTO inventory_room(id,systemhaus_id,customer_id,building_id,name) VALUES(@room,@h,@c,@building,'Room');
          INSERT INTO inventory_rack(id,systemhaus_id,customer_id,room_id,name,size_u) VALUES(@rack,@h,@c,@room,'Rack',42);
          INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order)
            VALUES(@device,@h,@c,'rackEquipment',@rack,'Legacy local',1,0),(@remote,@h,@c,'rackEquipment',@rack,'Remote',1,1);
          INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order)
            VALUES(@g,@h,@c,@device,'rj45','LAN','',0),(@rg,@h,@c,@remote,'rj45','Remote','',0);
          INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,poe,watts,face,properties)
            SELECT CASE WHEN n=1 THEN @p ELSE gen_random_uuid() END,@h,@c,@device,@g,
              CASE WHEN n=1 THEN 'rj45_poe' ELSE 'rj45' END,n,n-1,'Before Ω',false,
              CASE WHEN n=1 THEN 0.123456789012345678901234567890123456789 WHEN n=2 THEN 0 ELSE NULL END,
              'rear','{"literal":"東京","order":1}'::jsonb FROM generate_series(1,@count)n;
          INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order)
            VALUES(@q,@h,@c,@remote,@rg,'rj45',1,0);
          INSERT INTO inventory_connection(id,systemhaus_id,customer_id,note,created_at)
            VALUES(@wire,@h,@c,'Boundary Ω','2026-11-18T00:00:00.123456Z');
          INSERT INTO inventory_connection_endpoint(systemhaus_id,customer_id,connection_id,ordinal,port_id)
            VALUES(@h,@c,@wire,0,@p),(@h,@c,@wire,1,@q);
          """,("count",ports));return c;
    }
    private static async Task<string> Ports(NpgsqlConnection db,NpgsqlTransaction tx,Case c)
        =>(string)(await Sql(db,tx,c,"SELECT coalesce(jsonb_agg(to_jsonb(p) ORDER BY id),'[]'::jsonb)::text FROM inventory_port p WHERE systemhaus_id=@h AND customer_id=@c AND device_id=@device"))!;
    private static Task<object?> Receipt(NpgsqlConnection db,NpgsqlTransaction tx,Case c,Guid op,Guid request,Guid original,long before,string old,string next,bool undo=false)
        =>Sql(db,tx,c,"""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
            VALUES(@op,@h,@a,@request,@action,@device,jsonb_build_object('customerId',@c,'revision',@before,'data',@old::jsonb),
              jsonb_build_object('customerId',@c,'revision',@after,'data',@next::jsonb));
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
            VALUES(@h,@a,@request,repeat('A',64),jsonb_build_object('customerId',@c,'revision',@after,'operationId',@op,'requestId',@request,
              'result',jsonb_build_object('resourceId',@device,'changedIds',(SELECT jsonb_agg(value->'id') FROM jsonb_array_elements(@old::jsonb)))
                ||CASE WHEN @undo THEN jsonb_build_object('compensatedOperationId',@original) ELSE '{}'::jsonb END));
          UPDATE customer SET revision=@after WHERE systemhaus_id=@h AND id=@c;
          """,("op",op),("request",request),("action",undo?"inventory.operations.compensate":"inventory.ports.update"),("before",before),("after",before+1),
            ("old",old),("next",next),("original",original),("undo",undo));
    private static async Task<Scenario> Original(NpgsqlConnection db,NpgsqlTransaction tx,int ports=3,bool undo=false)
    {
        var c=await Seed(db,tx,ports);string old=await Ports(db,tx,c);
        await Sql(db,tx,c,"UPDATE inventory_port SET label='After Ω',color='#123456',watts=NULL WHERE device_id=@device");string next=await Ports(db,tx,c);
        Guid op=Guid.NewGuid(),request=Guid.NewGuid();await Receipt(db,tx,c,op,request,op,1,old,next);
        var s=new Scenario(c,op,request,op,request,2,old,next);if(!undo)return s;
        await Sql(db,tx,c,"""
          UPDATE inventory_port p SET label=v.label,status=v.status,color=v.color,face=v.face,type=v.type,poe=v.poe,watts=v.watts
          FROM jsonb_populate_recordset(NULL::inventory_port,@old::jsonb)v WHERE p.id=v.id AND p.systemhaus_id=@h AND p.customer_id=@c
          """,("old",old));Guid u=Guid.NewGuid(),ur=Guid.NewGuid();await Receipt(db,tx,c,u,ur,op,2,next,old,true);
        return s with{Causal=u,CausalRequest=ur,Eligibility=3};
    }
    private static Task<CompensationJournalLegacyImport> Prepare(NpgsqlConnection db,NpgsqlTransaction tx,Scenario s)
        =>CompensationJournalLegacyAdapter.PrepareAsync(db,tx,s.Case.H,s.Case.C,s.Case.A,s.O,s.Causal,s.Eligibility,Ct);
    private static Task<CompensationJournalEvidencePublication> Seal(NpgsqlConnection db,NpgsqlTransaction tx,CompensationJournalLegacyImport p)
        =>CompensationJournalEvidenceRepository.SealLegacyAsync(db,tx,p,Ct);
    private static async Task<string> Audit(NpgsqlConnection db,NpgsqlTransaction tx,Scenario s)
        =>(string)(await Sql(db,tx,s.Case,"SELECT jsonb_build_object('before',a.before_json,'after',a.after_json,'result',o.result_json)::text FROM audit_event a JOIN operation o ON o.systemhaus_id=a.systemhaus_id AND o.actor_id=a.actor_id AND o.request_id=a.request_id WHERE a.id=@op",("op",s.O)))!;
    [Fact]
    public async Task OriginalV1PublishesAnExplicitSupplementAndPreservesEveryOriginalReceiptByte()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx);string before=await Audit(db,tx,s);
        var p=await Prepare(db,tx,s);Assert.Equal("legacy_audit_supplement",p.Origin);Assert.Equal(s.O,p.Identity.EvidenceId);
        Assert.Equal(s.Request,p.Identity.SourceRequestId);Assert.Equal(s.Causal,p.EligibilityOperationId);Assert.Equal(s.Eligibility,p.EligibilityRevision);
        var publication=await Seal(db,tx,p);Assert.Equal(36,publication.Document.Sections.Count);
        Assert.Equal("legacy_audit_supplement",await Sql(db,tx,s.Case,"SELECT capture_kind FROM inventory_compensation_journal_document WHERE operation_id=@op",("op",s.O)));
        Assert.Equal(true,await Sql(db,tx,s.Case,"SELECT capture_xid=pg_current_xact_id() FROM inventory_compensation_journal_document WHERE operation_id=@op",("op",s.O)));
        Assert.Equal(3L,await Sql(db,tx,s.Case,"SELECT count(*) FROM inventory_compensation_journal_event WHERE operation_id=@op AND table_name='inventory_port' AND event_kind='U'",("op",s.O)));
        Assert.Equal(before,await Audit(db,tx,s));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task PureOldUndoAllowsNativeRedoAndUndoWithoutRoundingDecimalsOrNormalizingAliases()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx,undo:true);var p=await Prepare(db,tx,s);
        Assert.Equal(s.CausalRequest,p.EligibilityRequestId);var publication=await Seal(db,tx,p);
        await CompensationJournalTransition.ApplyAsync(db,tx,publication.Identity,true,_=>Task.CompletedTask,(_,_)=>Task.CompletedTask,_=>Task.CompletedTask,Ct);
        Assert.Equal(s.After,await Ports(db,tx,s.Case));
        await CompensationJournalTransition.ApplyAsync(db,tx,publication.Identity,false,_=>Task.CompletedTask,(_,_)=>Task.CompletedTask,_=>Task.CompletedTask,Ct);
        Assert.Equal(s.Before,await Ports(db,tx,s.Case));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task TheTwoAnchorSidesAreCurrentObservationsRatherThanInventedOriginalRemoteHistory()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx,undo:true);
        await Sql(db,tx,s.Case,"UPDATE inventory_port SET label='Observed now Ω' WHERE id=@q");var p=await Prepare(db,tx,s);await Seal(db,tx,p);
        Assert.Equal(2L,await Sql(db,tx,s.Case,"SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id=@op AND phase IN('beforeAnchor','afterAnchor') AND table_name='inventory_port' AND row_id=@q AND row_data->>'label'='Observed now Ω'",("op",s.O)));
        await tx.RollbackAsync(Ct);
    }
    [Theory][InlineData("actor")][InlineData("customer")][InlineData("original")][InlineData("causal")]
    public async Task ForeignOrMissingSourceIdentityIsHiddenBeforeCreatingAnySupplement(string fault)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx);
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationJournalLegacyAdapter.PrepareAsync(db,tx,s.Case.H,
            fault=="customer"?Guid.NewGuid():s.Case.C,fault=="actor"?Guid.NewGuid():s.Case.A,
            fault=="original"?Guid.NewGuid():s.O,fault=="causal"?Guid.NewGuid():s.Causal,s.Eligibility,Ct));
        Assert.Equal(404,error.Status);Assert.Equal(0L,await Sql(db,tx,s.Case,"SELECT count(*) FROM inventory_compensation_journal_document WHERE operation_id=@op",("op",s.O)));await tx.RollbackAsync(Ct);
    }
    [Theory][InlineData("extraColumn")][InlineData("missingProperties")][InlineData("wrongType")][InlineData("role")][InlineData("properties")]
    [InlineData("physicalGn")][InlineData("changedIds")][InlineData("order")][InlineData("empty")][InlineData("count257")][InlineData("alias")]
    public async Task MalformedOrNonV01ChangesCannotBePromotedToNativeEvidence(string fault)
    {
        await using var db=await Open(true);await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx,fault=="count257"?257:3);
        string? expression=fault switch
        {
            "extraColumn"=>"jsonb_set(after_json,'{data,0}',after_json#>'{data,0}'||'{\"unknown\":1}')",
            "missingProperties"=>"jsonb_set(after_json,'{data,0}',(after_json#>'{data,0}')-'properties')",
            "wrongType"=>"jsonb_set(after_json,'{data,0,watts}','\"literal\"')",
            "role"=>"jsonb_set(after_json,'{data,0,power_role}','\"outlet\"')",
            "properties"=>"jsonb_set(after_json,'{data,0,properties}','{\"new\":true}')",
            "physicalGn"=>"jsonb_set(after_json,'{data,0,gn}','42')",
            "empty"=>"jsonb_set(after_json,'{data}','[]')",
            "order"=>"jsonb_set(after_json,'{data}',(SELECT jsonb_agg(value ORDER BY ord DESC) FROM jsonb_array_elements(after_json->'data') WITH ORDINALITY rows(value,ord)))",
            "alias"=>"jsonb_set(jsonb_set(after_json,'{data,0,type}','\"rj45\"'),'{data,0,poe}','true')",
            _=>null
        };
        if(expression is not null)await Sql(db,tx,s.Case,$"UPDATE audit_event SET after_json={expression} WHERE id=@op",("op",s.O));
        if(fault=="changedIds")await Sql(db,tx,s.Case,"UPDATE operation SET result_json=jsonb_set(result_json,'{result,changedIds}','[]') WHERE request_id=@request",("request",s.Request));
        var error=await Assert.ThrowsAsync<DomainError>(()=>Prepare(db,tx,s));Assert.Equal(422,error.Status);
        Assert.Equal(0L,await Sql(db,tx,s.Case,"SELECT count(*) FROM inventory_compensation_journal_event WHERE operation_id=@op",("op",s.O)));await tx.RollbackAsync(Ct);
    }
    [Theory][InlineData("link")][InlineData("mixedProperties")][InlineData("kind")]
    public async Task OnlyTheActualPurePortsUndoCanSupplyTheRedoEligibilityFence(string fault)
    {
        await using var db=await Open(true);await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx,undo:true);
        if(fault=="mixedProperties")await Sql(db,tx,s.Case,"UPDATE audit_event SET after_json=jsonb_set(after_json,'{data,0,properties}','{\"mixed\":true}') WHERE id=@undo",("undo",s.Causal));
        else await Sql(db,tx,s.Case,fault=="link"?"UPDATE operation SET result_json=jsonb_set(result_json,'{result,compensatedOperationId}',to_jsonb(gen_random_uuid())) WHERE request_id=@request":
            "UPDATE operation SET result_json=jsonb_set(result_json,'{result}',result_json->'result'||'{\"compensationKind\":\"groupGrowth\"}') WHERE request_id=@request",("request",s.CausalRequest));
        var error=await Assert.ThrowsAsync<DomainError>(()=>Prepare(db,tx,s));Assert.Equal(422,error.Status);await tx.RollbackAsync(Ct);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task ANewCustomerRevisionCannotRenewTheOriginalOrOldUndoFence(bool advanceCaller)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx,undo:true);
        await Sql(db,tx,s.Case,"UPDATE customer SET revision=revision+1 WHERE id=@c");if(advanceCaller)s=s with{Eligibility=s.Eligibility+1};
        var error=await Assert.ThrowsAsync<DomainError>(()=>Prepare(db,tx,s));Assert.Equal(409,error.Status);await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ChangedOldAuditInvalidatesTheSealedSupplementEvenWhenItsRowsAndRootStayIntact()
    {
        await using var db=await Open(true);await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx);var p=await Prepare(db,tx,s);var value=await Seal(db,tx,p);
        await Sql(db,tx,s.Case,"UPDATE audit_event SET before_json=before_json||'{\"changed\":1}' WHERE id=@op",("op",s.O));
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationJournalEvidenceRepository.VerifyAsync(db,tx,value.Identity,Ct));Assert.Equal(422,error.Status);await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task APreparedSupplementWithoutItsNativeFrameCannotCommit()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx);await Prepare(db,tx,s);
        var error=await Assert.ThrowsAsync<PostgresException>(()=>tx.CommitAsync(Ct));Assert.Equal("23514",error.SqlState);Assert.Equal("compensation_legacy_frame_missing",error.MessageText);
    }
    [Fact]
    public async Task TheOldMonolithicAuditCeilingDoesNotPermitAnOversizedV1Bundle()
    {
        await using var db=await Open(true);await using var tx=await db.BeginTransactionAsync(Ct);var s=await Original(db,tx);
        await Sql(db,tx,s.Case,"UPDATE audit_event SET before_json=before_json||jsonb_build_object('large',repeat('x',8388609)) WHERE id=@op",("op",s.O));
        var error=await Assert.ThrowsAsync<DomainError>(()=>Prepare(db,tx,s));Assert.Equal(422,error.Status);await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task CallerRollbackRetiresPreparedEventsAndSealedNativeRowsTogether()
    {
        Guid operation;Case c;
        await using(var db=await Open())await using(var tx=await db.BeginTransactionAsync(Ct))
        {var s=await Original(db,tx);c=s.Case;operation=s.O;var p=await Prepare(db,tx,s);await Seal(db,tx,p);await tx.RollbackAsync(Ct);}
        await using var check=await Open();Assert.Equal(0L,await Sql(check,null,c,"SELECT count(*) FROM inventory_compensation_journal_document WHERE operation_id=@op",("op",operation)));
        Assert.Equal(0L,await Sql(check,null,c,"SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id=@op",("op",operation)));
    }
}
