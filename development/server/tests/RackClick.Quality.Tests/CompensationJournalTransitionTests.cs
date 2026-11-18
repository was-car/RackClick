using System.Data;
using System.Text.Json;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Mechanical native-row tests, not HTTP command admission, authorization or a
// committed O-U-R receipt chain. Every case has its own synthetic customer; O is
// committed through the journal repository before another transaction applies it.
public sealed class CompensationJournalTransitionTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static Guid Fixture(string name)
    {using var doc=JsonDocument.Parse(File.ReadAllText(Environment.GetEnvironmentVariable("RACKCLICK_GROUP_REPOSITORY_FIXTURE")!));return doc.RootElement.GetProperty(name).GetGuid();}
    private sealed record Case(Guid House,Guid Actor,Guid Customer,Guid Site,Guid Building,Guid Room,Guid Rack,Guid Device,Guid Remote,
        Guid Group,Guid RemoteGroup,Guid Port,Guid RemotePort,Guid ThirdPort,Guid Connection,Guid NewRoot,Guid NewGroup,Guid NewPort);
    private sealed record Captured(Case Case,CompensationJournalEvidencePublication Publication,string Before,string After);
    private static async Task<NpgsqlConnection> Open()
    {
        var db=new NpgsqlConnection(Environment.GetEnvironmentVariable("RACKCLICK_TEST_COMPENSATION_PG")??throw new InvalidOperationException("Isolated journal transition fixture required"));await db.OpenAsync(Ct);
        await using var cmd=new NpgsqlCommand("SELECT NOT rolsuper AND current_user<>pg_get_userbyid(datdba) AND NOT has_schema_privilege(current_user,'public','CREATE') FROM pg_roles CROSS JOIN pg_database WHERE rolname=current_user AND datname=current_database()",db);
        Assert.True((bool)(await cmd.ExecuteScalarAsync(Ct))!);return db;
    }
    private static async Task<object?> Sql(NpgsqlConnection db,NpgsqlTransaction tx,Case c,string sql,params(string,object)[]extra)
    {
        await using var command=new NpgsqlCommand(sql,db,tx);
        foreach(var(name,value)in new[]{("h",c.House),("a",c.Actor),("c",c.Customer),("site",c.Site),("building",c.Building),("room",c.Room),("rack",c.Rack),
            ("device",c.Device),("remote",c.Remote),("g",c.Group),("rg",c.RemoteGroup),("p",c.Port),("q",c.RemotePort),("third",c.ThirdPort),
            ("wire",c.Connection),("new",c.NewRoot),("ng",c.NewGroup),("np",c.NewPort)})command.Parameters.AddWithValue(name,value);
        foreach(var(name,value)in extra)command.Parameters.AddWithValue(name,value);
        return await command.ExecuteScalarAsync(Ct);
    }
    private static async Task<Case> Seed()
    {
        var c=new Case(Fixture("house"),Fixture("actor"),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),
            Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid());
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await Sql(db,tx,c,"""
          INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'Synthetic transition',1);
          INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES(@site,@h,@c,'Site Ω');
          INSERT INTO inventory_building(id,systemhaus_id,customer_id,site_id,name) VALUES(@building,@h,@c,@site,'Building');
          INSERT INTO inventory_room(id,systemhaus_id,customer_id,building_id,name) VALUES(@room,@h,@c,@building,'Room');
          INSERT INTO inventory_rack(id,systemhaus_id,customer_id,room_id,name,size_u) VALUES(@rack,@h,@c,@room,'Rack',42);
          INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order)
           VALUES(@device,@h,@c,'rackEquipment',@rack,'Local',1,0),(@remote,@h,@c,'rackEquipment',@rack,'Remote',1,1);
          INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order)
           VALUES(@g,@h,@c,@device,'rj45','LAN','',0),(@rg,@h,@c,@remote,'rj45','Remote','',0);
          INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,poe,watts,face,properties)
           VALUES(@p,@h,@c,@device,@g,'rj45_poe',7,3,'literal Ω',false,0.123456789012345678901234567890123456789,'rear','{"exact":"東京"}'),
                 (@q,@h,@c,@remote,@rg,'rj45',1,0,'',false,NULL,'auto','{}'),(@third,@h,@c,@device,@g,'rj45',9,8,'',false,NULL,'auto','{}');
          INSERT INTO inventory_connection(id,systemhaus_id,customer_id,note,created_at) VALUES(@wire,@h,@c,'Native cable Ω','2026-11-18T00:00:00.123456Z');
          INSERT INTO inventory_connection_endpoint(systemhaus_id,customer_id,connection_id,ordinal,port_id) VALUES(@h,@c,@wire,0,@p),(@h,@c,@wire,1,@q);
          """);await tx.CommitAsync(Ct);return c;
    }
    private static async Task<string> State(NpgsqlConnection db,NpgsqlTransaction tx,Case c)
    {
        // Fixture oracle only: the production applicator never aggregates these
        // JSON values in C# or PostgreSQL; it reads the stored native row maps.
        string[] tables=["inventory_site","inventory_building","inventory_room","inventory_rack","inventory_device","inventory_port_group","inventory_port","inventory_connection","inventory_connection_endpoint"];
        string fields=string.Join(',',tables.Select(t=>$"'{t}',(SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY "+(t.EndsWith("endpoint",StringComparison.Ordinal)?"connection_id,ordinal":"id")+$"),'[]') FROM {t} t WHERE systemhaus_id=@h AND customer_id=@c)"));
        return (string)(await Sql(db,tx,c,$"SELECT encode(sha256(convert_to(jsonb_build_object({fields})::text,'UTF8')),'hex')"))!;
    }
    private static readonly string DeleteRack="""
      DELETE FROM inventory_connection WHERE systemhaus_id=@h AND customer_id=@c;
      DELETE FROM inventory_port WHERE systemhaus_id=@h AND customer_id=@c;
      DELETE FROM inventory_port_group WHERE systemhaus_id=@h AND customer_id=@c;
      DELETE FROM inventory_device WHERE systemhaus_id=@h AND customer_id=@c;
      DELETE FROM inventory_rack WHERE id=@rack;
      """;
    private static async Task<Captured> Capture(string kind,bool large=false,bool largeRack=false)
    {
        var c=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        if(largeRack)await Sql(db,tx,c,"""
          WITH devices AS(INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order)
            SELECT gen_random_uuid(),@h,@c,'rackEquipment',@rack,'Synthetic large '||n,1,n+2 FROM generate_series(0,32)n RETURNING id),
          groups AS(INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order)
            SELECT gen_random_uuid(),@h,@c,id,'rj45','LAN','',0 FROM devices RETURNING id,device_id)
          INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order)
            SELECT gen_random_uuid(),@h,@c,g.device_id,g.id,'rj45',n,n-1 FROM groups g CROSS JOIN generate_series(1,96)n;
          """);
        string before=await State(db,tx,c);Guid operation=Guid.NewGuid(),request=Guid.NewGuid();
        var draft=await CompensationJournalEvidenceRepository.BeginAsync(db,tx,c.House,c.Customer,c.Actor,request,operation,kind,Ct);
        string mutation=kind switch
        {
            "site.create"=>"INSERT INTO inventory_site(id,systemhaus_id,customer_id,name,properties) VALUES(@new,@h,@c,'New site','{\"literal\":\"Ω\"}')",
            "building.create"=>"INSERT INTO inventory_building(id,systemhaus_id,customer_id,site_id,name) VALUES(@new,@h,@c,@site,'New building')",
            "room.create"=>"INSERT INTO inventory_room(id,systemhaus_id,customer_id,building_id,name) VALUES(@new,@h,@c,@building,'New room')",
            "rack.create"=>"INSERT INTO inventory_rack(id,systemhaus_id,customer_id,room_id,name,size_u) VALUES(@new,@h,@c,@room,'New rack',12)",
            "device.create"=>"""
              INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order) VALUES(@new,@h,@c,'rackEquipment',@rack,'New device',1,2);
              INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order) VALUES(@ng,@h,@c,@new,'rj45','LAN','',0);
              INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order) VALUES(@np,@h,@c,@new,@ng,'rj45',1,0);
              """,
            "device.editPortGroups"=>"""
              INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order) VALUES(@ng,@h,@c,@device,'rj45','New group','',1);
              INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order) VALUES(@np,@h,@c,@device,@ng,'rj45',1,0);
              """,
            "ports.update"=>"UPDATE inventory_port SET label='Changed Ω',color='#123456' WHERE id=@p",
            "connections.reconnect"=>"UPDATE inventory_connection_endpoint SET port_id=@third WHERE connection_id=@wire AND ordinal=0",
            "connections.update"=>large?"UPDATE inventory_connection SET note=repeat('x',9437184)||' 😀 Ω 東京' WHERE id=@wire":"UPDATE inventory_connection SET note='Changed cable Ω',color='#234567' WHERE id=@wire",
            "connections.disconnect"=>"DELETE FROM inventory_connection WHERE id=@wire",
            "rack.delete"=>DeleteRack,
            _=>throw new InvalidOperationException()
        };
        await Sql(db,tx,c,mutation);
        Guid resource=kind is "site.create"or"building.create"or"room.create"or"rack.create"or"device.create"?c.NewRoot:kind=="rack.delete"?c.Rack:kind.StartsWith("connections.",StringComparison.Ordinal)?c.Connection:c.Device;
        await Sql(db,tx,c,"""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
           VALUES(@op,@h,@a,@request,@action,@resource,jsonb_build_object('customerId',@c,'revision',1,'data','{}'::jsonb),
             jsonb_build_object('customerId',@c,'revision',2,'data','{}'::jsonb));
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
           VALUES(@h,@a,@request,repeat('A',64),jsonb_build_object('customerId',@c,'revision',2,'requestId',@request,'operationId',@op,'result',jsonb_build_object('resourceId',@resource)));
          UPDATE customer SET revision=2 WHERE id=@c;
          """,("op",operation),("request",request),("action","inventory."+kind),("resource",resource));
        var publication=await CompensationJournalEvidenceRepository.CompleteAsync(db,tx,draft,resource,1,2,(_,token)=>{token.ThrowIfCancellationRequested();return Task.CompletedTask;},Ct);
        string after=await State(db,tx,c);await tx.CommitAsync(Ct);return new(c,publication,before,after);
    }
    private static Task Apply(NpgsqlConnection db,NpgsqlTransaction tx,Captured c,bool redo=false,
        Func<CancellationToken,Task>? locks=null,Func<bool,CancellationToken,Task>? scope=null,Func<CancellationToken,Task>? target=null,CancellationToken? ct=null)
        =>CompensationJournalTransition.ApplyAsync(db,tx,c.Publication.Identity,redo,locks??(_=>Task.CompletedTask),scope??((_,_)=>Task.CompletedTask),target??(_=>Task.CompletedTask),ct??Ct);
    [Theory]
    [InlineData("site.create")][InlineData("building.create")][InlineData("room.create")][InlineData("rack.create")]
    [InlineData("device.create")][InlineData("device.editPortGroups")][InlineData("ports.update")]
    [InlineData("connections.reconnect")][InlineData("connections.update")][InlineData("connections.disconnect")][InlineData("rack.delete")]
    public async Task AllNativeTablesAndEndpointOrdinalsSurviveExactUndoRedo(string command)
    {
        var c=await Capture(command);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await Apply(db,tx,c);Assert.Equal(c.Before,await State(db,tx,c.Case));await Apply(db,tx,c,true);Assert.Equal(c.After,await State(db,tx,c.Case));
        await Apply(db,tx,c);Assert.Equal(c.Before,await State(db,tx,c.Case));
    }
    [Fact]public async Task MoreThan3072RowsInOneRackHaveNoGroupSpecificGlobalCeiling()
    {
        var c=await Capture("rack.delete",largeRack:true);Assert.True(c.Publication.Document.Sections.Single(s=>s.Context.Section=="before.inventory_port").Context.RowCount>3072);
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await Apply(db,tx,c);Assert.Equal(c.Before,await State(db,tx,c.Case));
        await Apply(db,tx,c,true);Assert.Equal(c.After,await State(db,tx,c.Case));
    }
    [Fact]public async Task NineMiBUtf8NativeValueIsRestoredWithoutDotNetMaterializationOrOldLimit()
    {
        var c=await Capture("connections.update",large:true);Assert.True(c.Publication.Document.Sections.Single(s=>s.Context.Section=="after.inventory_connection").ByteLength>8388608);
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await Apply(db,tx,c);Assert.Equal(c.Before,await State(db,tx,c.Case));await Apply(db,tx,c,true);Assert.Equal(c.After,await State(db,tx,c.Case));
    }
    [Fact]public async Task CurrentPayloadRowChangedAfterOriginalIsConflictWithoutOverwrite()
    {
        var c=await Capture("ports.update");await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await Sql(db,tx,c.Case,"UPDATE inventory_port SET label='Unrecorded later change' WHERE id=@p");string state=await State(db,tx,c.Case);
        var error=await Assert.ThrowsAsync<DomainError>(()=>Apply(db,tx,c));Assert.Equal(409,error.Status);Assert.Equal(state,await State(db,tx,c.Case));
    }
    [Fact]public async Task ReusedIdentityInAnotherCustomerCannotBeAdoptedOnRestore()
    {
        var c=await Capture("rack.delete");var foreign=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await Sql(db,tx,foreign,"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order) VALUES(@old,@h,@c,@device,@g,'rj45',42,42)",("old",c.Case.Port));
        string state=await State(db,tx,c.Case);var error=await Assert.ThrowsAsync<DomainError>(()=>Apply(db,tx,c));Assert.Equal(409,error.Status);Assert.Equal(state,await State(db,tx,c.Case));
        Assert.Equal(foreign.Customer,await Sql(db,tx,foreign,"SELECT customer_id FROM inventory_port WHERE id=@old",("old",c.Case.Port)));
    }
    [Fact]public async Task ScopeAndPhysicalCallbacksRunInOrderAndFailureRollsBackTheWholeDelta()
    {
        var c=await Capture("rack.delete");await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var calls=new List<string>();
        await Assert.ThrowsAsync<DomainError>(()=>Apply(db,tx,c,locks:_=>{calls.Add("locks");return Task.CompletedTask;},
            scope:(after,_)=>{calls.Add(after?"after":"before");return Task.CompletedTask;},target:_=>{calls.Add("physical");throw new DomainError(409,"synthetic_physical_conflict");}));
        Assert.Equal(new[]{"locks","after","before","physical"},calls);Assert.Equal(c.After,await State(db,tx,c.Case));Assert.Equal(1,await Sql(db,tx,c.Case,"SELECT 1"));
    }
    [Fact]public async Task ScopeMismatchIsCheckedBeforeAnyMutation()
    {
        var c=await Capture("ports.update");await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await Assert.ThrowsAsync<DomainError>(()=>Apply(db,tx,c,scope:(_,_)=>throw new DomainError(409,"synthetic_scope_conflict")));
        Assert.Equal(c.After,await State(db,tx,c.Case));
    }
    [Fact]public async Task AmbientCaptureIsRejectedWithoutClearingItOrStartingAnotherJournal()
    {
        var c=await Capture("ports.update");await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await Sql(db,tx,c.Case,"SELECT set_config('rackclick.compensation_journal_context','controlled-active-fixture',true)");
        var error=await Assert.ThrowsAsync<DomainError>(()=>Apply(db,tx,c));Assert.Equal(409,error.Status);
        Assert.Equal("controlled-active-fixture",await Sql(db,tx,c.Case,"SELECT current_setting('rackclick.compensation_journal_context')"));Assert.Equal(c.After,await State(db,tx,c.Case));
    }
    [Fact]public async Task RepeatableReadIsRejectedBeforeScopeCallbacksOrDataChanges()
    {
        var c=await Capture("ports.update");await using var db=await Open();await using var tx=await db.BeginTransactionAsync(IsolationLevel.RepeatableRead,Ct);bool called=false;
        var error=await Assert.ThrowsAsync<DomainError>(()=>Apply(db,tx,c,locks:_=>{called=true;return Task.CompletedTask;}));Assert.Equal(409,error.Status);Assert.False(called);Assert.Equal(c.After,await State(db,tx,c.Case));
    }
    [Fact]public async Task ForeignIdentityIsHiddenAndCannotReachScopeCallbacks()
    {
        var c=await Capture("ports.update");await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);bool called=false;
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationJournalTransition.ApplyAsync(db,tx,c.Publication.Identity with{ActorId=Guid.NewGuid()},false,
            _=>{called=true;return Task.CompletedTask;},(_,_)=>Task.CompletedTask,_=>Task.CompletedTask,Ct));Assert.Equal(404,error.Status);Assert.False(called);Assert.Equal(c.After,await State(db,tx,c.Case));
    }
    [Fact]public async Task PreCancelledTransitionDoesNotLockOrMutate()
    {
        var c=await Capture("ports.update");await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);using var stopped=new CancellationTokenSource();await stopped.CancelAsync();bool called=false;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>Apply(db,tx,c,locks:_=>{called=true;return Task.CompletedTask;},ct:stopped.Token));Assert.False(called);Assert.Equal(c.After,await State(db,tx,c.Case));
    }
    [Fact]public async Task OuterRollbackDoesNotChangeTheCommittedOriginalOrItsRoot()
    {
        var c=await Capture("rack.delete");await using var db=await Open();
        await using(var tx=await db.BeginTransactionAsync(Ct)){await Apply(db,tx,c);Assert.Equal(c.Before,await State(db,tx,c.Case));await tx.RollbackAsync(Ct);}
        await using var check=await db.BeginTransactionAsync(Ct);Assert.Equal(c.After,await State(db,check,c.Case));Assert.Equal(c.Publication.Document.RootSha256,(await CompensationJournalEvidenceRepository.VerifyAsync(db,check,c.Publication.Identity,Ct)).Document.RootSha256);
    }
}
