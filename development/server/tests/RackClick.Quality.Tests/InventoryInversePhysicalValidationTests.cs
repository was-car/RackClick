using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using System.Text.Json.Nodes;
using Xunit;

namespace RackClick.Quality.Tests;

// Native component fixtures only: no controller, Undo/Redo command, VM or QA.
// Every test owns a new synthetic customer; the runner owns schema48/components.
public sealed class InventoryInversePhysicalValidationTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private sealed record Fixture(Actor Actor,Guid Customer,Guid Site,Guid Building,Guid Room,
        Guid Rack,Guid Device,Guid OtherDevice,Guid Group,Guid OtherGroup,Guid Port,Guid OtherPort,Guid ThirdPort);
    private static async Task<NpgsqlConnection> Open(bool owner=false)
    {
        string key=owner?"RACKCLICK_TEST_COMPENSATION_OWNER_PG":"RACKCLICK_TEST_COMPENSATION_PG";
        var db=new NpgsqlConnection(Environment.GetEnvironmentVariable(key)
            ??throw new InvalidOperationException("Fresh isolated inverse physical fixture required"));
        await db.OpenAsync(Ct);
        await using var guard=new NpgsqlCommand("SELECT current_user=pg_get_userbyid(datdba) FROM pg_database WHERE datname=current_database()",db);
        Assert.Equal(owner,(bool)(await guard.ExecuteScalarAsync(Ct))!);return db;
    }
    private static async Task<object?> Scalar(NpgsqlConnection db,NpgsqlTransaction tx,string sql,params(string,object)[] args)
    {await using var query=new NpgsqlCommand(sql,db,tx);foreach(var(n,v)in args)query.Parameters.AddWithValue(n,v);return await query.ExecuteScalarAsync(Ct);}
    private static async Task<Fixture> Seed(int rackSize=42,int size=1)
    {
        await using var db=await Open(true);await using var tx=await db.BeginTransactionAsync(Ct);
        Guid house=(Guid)(await Scalar(db,tx,"SELECT id FROM systemhaus ORDER BY id LIMIT 1"))!;
        var f=new Fixture(new Actor(Guid.NewGuid(),house,"Synthetic inverse physical"),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),
            Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid());
        await Scalar(db,tx,"""
          INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'Synthetic inverse physical',1);
          INSERT INTO app_user(id,systemhaus_id,username,password_hash) VALUES(@a,@h,@username,'unusable synthetic fixture');
          INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES(@site,@h,@c,'Site');
          INSERT INTO inventory_building(id,systemhaus_id,customer_id,site_id,name) VALUES(@building,@h,@c,@site,'Building');
          INSERT INTO inventory_room(id,systemhaus_id,customer_id,building_id,name) VALUES(@room,@h,@c,@building,'Room');
          INSERT INTO inventory_rack(id,systemhaus_id,customer_id,room_id,name,size_u) VALUES(@rack,@h,@c,@room,'Rack',@rackSize);
          INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order)
            VALUES(@device,@h,@c,'rackEquipment',@rack,'Local',@size,0),(@other,@h,@c,'rackEquipment',@rack,'Other',1,1);
          INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,sort_order)
            VALUES(@g,@h,@c,@device,'rj45',0),(@og,@h,@c,@other,'rj45',0);
          INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,watts)
            VALUES(@p,@h,@c,@device,@g,'rj45',1,0,0.123456789012345678901234567890123456789),
                  (@op,@h,@c,@other,@og,'rj45',1,0,NULL),(@tp,@h,@c,@other,@og,'rj45',2,1,NULL);
          """,("h",house),("c",f.Customer),("a",f.Actor.Id),("username","inverse_physical_"+f.Actor.Id.ToString("N")),
            ("site",f.Site),("building",f.Building),("room",f.Room),("rack",f.Rack),("rackSize",rackSize),("size",size),
            ("device",f.Device),("other",f.OtherDevice),("g",f.Group),("og",f.OtherGroup),("p",f.Port),("op",f.OtherPort),("tp",f.ThirdPort));
        await tx.CommitAsync(Ct);return f;
    }
    private static async Task<Guid> Capture(NpgsqlConnection db,NpgsqlTransaction tx,Fixture f,string command,
        Func<Task> mutate,Guid? resource=null)
    {
        Guid operation=Guid.NewGuid(),request=Guid.NewGuid();
        var draft=await CompensationJournalEvidenceRepository.BeginAsync(db,tx,f.Actor.HouseId,f.Customer,f.Actor.Id,request,operation,command,Ct);
        await mutate();
        await Scalar(db,tx,"""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
            VALUES(@op,@h,@a,@q,@action,@d,jsonb_build_object('customerId',@c,'revision',1,'data','{}'::jsonb),
              jsonb_build_object('customerId',@c,'revision',2,'data','{}'::jsonb));
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
            VALUES(@h,@a,@q,repeat('A',64),jsonb_build_object('customerId',@c,'revision',2,'requestId',@q,'operationId',@op,
              'result',jsonb_build_object('resourceId',@d)));
          """,("op",operation),("q",request),("h",f.Actor.HouseId),("a",f.Actor.Id),("c",f.Customer),("d",resource??f.Device),("action","inventory."+command));
        await CompensationJournalEvidenceRepository.CompleteAsync(db,tx,draft,resource??f.Device,1,2,(_,ct)=>{ct.ThrowIfCancellationRequested();return Task.CompletedTask;},Ct);
        // Synthetic component tests introduce later live changes explicitly. This
        // never bypasses the production caller's identity/revision/anchor fence.
        await Scalar(db,tx,"SELECT set_config('rackclick.compensation_journal_context','',true)");return operation;
    }
    private static Task Validate(NpgsqlConnection db,NpgsqlTransaction tx,Fixture f,Guid operation,bool after=false)
        =>InventoryStore.ValidateInversePhysicalAsync(db,tx,f.Actor,f.Customer,operation,after,Ct);
    private static async Task Reject(string code,Func<Task> action)
    {var error=await Assert.ThrowsAsync<DomainError>(action);Assert.Equal(409,error.Status);Assert.Equal(code,error.Code);}
    private static async Task Cable(NpgsqlConnection db,NpgsqlTransaction tx,Fixture f,Guid id,Guid first,Guid second)
    {
        await Scalar(db,tx,"""
          INSERT INTO inventory_connection(id,systemhaus_id,customer_id) VALUES(@id,@h,@c);
          INSERT INTO inventory_connection_endpoint(systemhaus_id,customer_id,connection_id,ordinal,port_id)
            VALUES(@h,@c,@id,0,@first),(@h,@c,@id,1,@second);
          """,("id",id),("h",f.Actor.HouseId),("c",f.Customer),("first",first),("second",second));
    }
    [Fact]
    public async Task BeforeProjectionReplacesAllTouchedKeysWithoutMutatingLiveRowsOrRoundingNativeWatts()
    {
        var f=await Seed(3);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Guid op=await Capture(db,tx,f,"device.update",()=>Scalar(db,tx,"UPDATE inventory_device SET size_u=2 WHERE id=@id",("id",f.Device)));
        await Validate(db,tx,f,op);
        Assert.Equal(2,await Scalar(db,tx,"SELECT size_u FROM inventory_device WHERE id=@id",("id",f.Device)));
        Assert.Equal("0.123456789012345678901234567890123456789",await Scalar(db,tx,"SELECT watts::text FROM inventory_port WHERE id=@p",("p",f.Port)));
        Assert.Equal(1L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_journal_event WHERE operation_id=@op",("op",op)));
    }
    [Fact]
    public async Task RestoringLargerDeviceRejectsCurrentRackCapacityBeforeAnyDml()
    {
        var f=await Seed(3,2);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Guid op=await Capture(db,tx,f,"device.update",()=>Scalar(db,tx,"UPDATE inventory_device SET size_u=1 WHERE id=@id",("id",f.Device)));
        await Scalar(db,tx,"UPDATE inventory_rack SET size_u=2 WHERE id=@rack",("rack",f.Rack));
        await Reject("rack_capacity_exceeded",()=>Validate(db,tx,f,op));
        Assert.Equal(1,await Scalar(db,tx,"SELECT size_u FROM inventory_device WHERE id=@id",("id",f.Device)));
    }
    [Fact]
    public async Task AfterProjectionChecksItsOwnCapacityAndAcceptsTheExactAfterTarget()
    {
        var f=await Seed(3);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Guid op=await Capture(db,tx,f,"device.update",()=>Scalar(db,tx,"UPDATE inventory_device SET size_u=2 WHERE id=@id",("id",f.Device)));
        await Validate(db,tx,f,op,true);
        await Scalar(db,tx,"UPDATE inventory_rack SET size_u=2 WHERE id=@rack",("rack",f.Rack));
        await Reject("rack_capacity_exceeded",()=>Validate(db,tx,f,op,true));
    }
    [Fact]
    public async Task RestoredCableDoesNotDisplaceAnUnrelatedCurrentOccupant()
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Guid cable=Guid.NewGuid();await Cable(db,tx,f,cable,f.Port,f.OtherPort);
        Guid op=await Capture(db,tx,f,"connections.disconnect",()=>Scalar(db,tx,"DELETE FROM inventory_connection WHERE id=@id",("id",cable)),cable);
        Guid occupant=Guid.NewGuid();await Cable(db,tx,f,occupant,f.Port,f.ThirdPort);
        await Reject("port_occupied",()=>Validate(db,tx,f,op));
        Assert.Equal(occupant,await Scalar(db,tx,"SELECT connection_id FROM inventory_connection_endpoint WHERE port_id=@p",("p",f.Port)));
        Assert.Equal(2L,await Scalar(db,tx,"SELECT count(*) FROM inventory_connection_endpoint WHERE connection_id=@id",("id",occupant)));
    }
    [Theory]
    [InlineData("disabled")]
    [InlineData("faulty")]
    public async Task RestoredCableRejectsBlockedCurrentRemotePort(string status)
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Guid cable=Guid.NewGuid();await Cable(db,tx,f,cable,f.Port,f.OtherPort);
        Guid op=await Capture(db,tx,f,"connections.disconnect",()=>Scalar(db,tx,"DELETE FROM inventory_connection WHERE id=@id",("id",cable)),cable);
        await Scalar(db,tx,"UPDATE inventory_port SET status=@status WHERE id=@p",("status",status),("p",f.OtherPort));
        await Reject("port_blocked",()=>Validate(db,tx,f,op));
    }
    [Fact]
    public async Task PortStatusInverseCanRestoreDisabledOnAnIntactExistingCable()
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Guid cable=Guid.NewGuid();await Cable(db,tx,f,cable,f.Port,f.OtherPort);
        await Scalar(db,tx,"UPDATE inventory_port SET status='disabled' WHERE id=@p",("p",f.Port));
        Guid op=await Capture(db,tx,f,"ports.update",()=>Scalar(db,tx,"UPDATE inventory_port SET status='free' WHERE id=@p",("p",f.Port)));
        // Forward/V01 permit a disabled state on an already documented cable.
        // No endpoint is established or reconnected by this inverse candidate.
        await Validate(db,tx,f,op);
        Assert.Equal("free",await Scalar(db,tx,"SELECT status FROM inventory_port WHERE id=@p",("p",f.Port)));
        Assert.Equal(2L,await Scalar(db,tx,"SELECT count(*) FROM inventory_connection_endpoint WHERE connection_id=@id",("id",cable)));
    }
    [Fact]
    public async Task RestoredReservedCableLeavesExactConsentToCallerAndKeepsTheReservation()
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await Scalar(db,tx,"UPDATE inventory_port SET status='reserved' WHERE id=@p",("p",f.OtherPort));
        Guid cable=Guid.NewGuid();await Cable(db,tx,f,cable,f.Port,f.OtherPort);
        Guid op=await Capture(db,tx,f,"connections.disconnect",()=>Scalar(db,tx,"DELETE FROM inventory_connection WHERE id=@id",("id",cable)),cable);
        await Validate(db,tx,f,op);
        Assert.Equal("reserved",await Scalar(db,tx,"SELECT status FROM inventory_port WHERE id=@p",("p",f.OtherPort)));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_connection WHERE id=@id",("id",cable)));
    }
    [Fact]
    public async Task RemovingCreatedParentRejectsNewThirdPartyDescendants()
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Guid site=Guid.NewGuid();
        Guid op=await Capture(db,tx,f,"site.create",()=>Scalar(db,tx,"INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES(@id,@h,@c,'Created')",("id",site),("h",f.Actor.HouseId),("c",f.Customer)),site);
        Guid child=Guid.NewGuid();await Scalar(db,tx,"INSERT INTO inventory_building(id,systemhaus_id,customer_id,site_id,name) VALUES(@id,@h,@c,@site,'Later child')",("id",child),("h",f.Actor.HouseId),("c",f.Customer),("site",site));
        await Reject("inventory_dependency_changed",()=>Validate(db,tx,f,op));
        Assert.Equal(site,await Scalar(db,tx,"SELECT site_id FROM inventory_building WHERE id=@id",("id",child)));
    }
    [Theory]
    [InlineData("power","outlet",null)]
    [InlineData("power_dc","inlet","usb-pd")]
    public async Task RestoredCableRevalidatesAcRolesAndDcSystems(string type,string remoteRole,string? remoteSystem)
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await Scalar(db,tx,"UPDATE inventory_port_group SET type=@type WHERE id IN (@g,@og)",("type",type),("g",f.Group),("og",f.OtherGroup));
        await Scalar(db,tx,"""
          UPDATE inventory_port SET type=@type,power_role=CASE WHEN id=@p THEN 'outlet' ELSE 'inlet' END,
            properties=CASE WHEN @type='power_dc' THEN '{"declaredPowerSystem":"dc"}'::jsonb ELSE '{}'::jsonb END
            WHERE group_id IN (@g,@og)
          """,("type",type),("p",f.Port),("g",f.Group),("og",f.OtherGroup));
        Guid cable=Guid.NewGuid();await Cable(db,tx,f,cable,f.Port,f.OtherPort);
        Guid op=await Capture(db,tx,f,"connections.disconnect",()=>Scalar(db,tx,"DELETE FROM inventory_connection WHERE id=@id",("id",cable)),cable);
        if(remoteSystem is null)
            await Scalar(db,tx,"UPDATE inventory_port SET power_role=@role WHERE id=@p",("role",remoteRole),("p",f.OtherPort));
        else
            await Scalar(db,tx,"UPDATE inventory_port SET properties=jsonb_build_object('declaredPowerSystem',@system::text) WHERE id=@p",("system",remoteSystem),("p",f.OtherPort));
        await Reject("connection_incompatible",()=>Validate(db,tx,f,op));
    }
    [Theory]
    [InlineData("sfp56",false)]
    [InlineData("console",true)]
    public async Task RestoredCableUsesStrictNewFamiliesAndKeepsLegacyBroadPolicy(string remoteType,bool allowed)
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Guid cable=Guid.NewGuid();await Cable(db,tx,f,cable,f.Port,f.OtherPort);
        Guid op=await Capture(db,tx,f,"connections.disconnect",()=>Scalar(db,tx,"DELETE FROM inventory_connection WHERE id=@id",("id",cable)),cable);
        await Scalar(db,tx,"UPDATE inventory_port_group SET type=@type WHERE id=@g; UPDATE inventory_port SET type=@type WHERE group_id=@g",
            ("type",remoteType),("g",f.OtherGroup));
        if(allowed)await Validate(db,tx,f,op);else await Reject("connection_incompatible",()=>Validate(db,tx,f,op));
    }
    [Fact]
    public async Task TouchedPortWithNativePrecisionBeyondDecimalStillValidatesWithoutConversion()
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Guid cable=Guid.NewGuid();await Cable(db,tx,f,cable,f.Port,f.OtherPort);
        Guid op=await Capture(db,tx,f,"ports.update",()=>Scalar(db,tx,"UPDATE inventory_port SET label='After' WHERE id=@p",("p",f.Port)));
        await Validate(db,tx,f,op);await Validate(db,tx,f,op,true);
        Assert.Equal("0.123456789012345678901234567890123456789",await Scalar(db,tx,"SELECT watts::text FROM inventory_port WHERE id=@p",("p",f.Port)));
        Assert.Equal("After",await Scalar(db,tx,"SELECT label FROM inventory_port WHERE id=@p",("p",f.Port)));
    }
    private static Task<object?> Mounted(NpgsqlConnection db,NpgsqlTransaction tx,Fixture f,Guid id,string profile,string revision,
        int size,int order,Guid? parent=null,string? slot=null)
    {
        // Both optional values are SQL data, never identifiers.
        return Scalar(db,tx,"""
          INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order,hardware_profile_key,
            properties,mount_parent_id,mount_slot_key)
          VALUES(@id,@h,@c,'rackEquipment',@rack,'Synthetic mounted',@size,@order,@profile,
            jsonb_build_object('hardwareProfileVersion',@revision::text),NULLIF(@parent,'')::uuid,NULLIF(@slot,''))
          """,("id",id),("h",f.Actor.HouseId),("c",f.Customer),("rack",f.Rack),("size",size),("order",order),
            ("profile",profile),("revision",revision),("parent",parent?.ToString("D")??""),("slot",slot??""));
    }
    [Fact]
    public async Task RestoredDesktopCannotDisplaceANewOccupantOfItsExactSupportSlot()
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Guid support=Guid.NewGuid(),desktop=Guid.NewGuid();
        await Mounted(db,tx,f,support,"shelf-2u",InventoryHardwareProfiles.Version,2,2);
        await Mounted(db,tx,f,desktop,"desktop-firewall-6",InventoryHardwareProfiles.Version,0,3,support,"main");
        Guid op=await Capture(db,tx,f,"device.delete",()=>Scalar(db,tx,"DELETE FROM inventory_device WHERE id=@id",("id",desktop)),desktop);
        Guid occupant=Guid.NewGuid();await Mounted(db,tx,f,occupant,"desktop-firewall-6",InventoryHardwareProfiles.Version,0,3,support,"main");
        await Reject("mount_slot_occupied",()=>Validate(db,tx,f,op));
        Assert.Equal(occupant,await Scalar(db,tx,"SELECT id FROM inventory_device WHERE mount_parent_id=@support",("support",support)));
    }
    [Fact]
    public async Task RestoredVerticalZeroURevalidatesPhysicalHeightAgainstCurrentRack()
    {
        var profile=InventoryHardwareProfiles.All.First(p=>p.Kind=="vertical0U"&&p.HeightMm>88.9m);
        var f=await Seed(1000);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Guid device=Guid.NewGuid();await Mounted(db,tx,f,device,profile.Key,profile.Revision,0,2,null,"vertical-left");
        Guid op=await Capture(db,tx,f,"device.delete",()=>Scalar(db,tx,"DELETE FROM inventory_device WHERE id=@id",("id",device)),device);
        await Scalar(db,tx,"UPDATE inventory_rack SET size_u=2 WHERE id=@id",("id",f.Rack));
        await Reject("mount_dimensions_invalid",()=>Validate(db,tx,f,op));
    }
    [Fact]
    public async Task PhysicalValidationDoesNotExpandToAnUnrelatedLegacyRackAndIncompleteCable()
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Guid rack=Guid.NewGuid(),device=Guid.NewGuid(),group=Guid.NewGuid(),port=Guid.NewGuid(),cable=Guid.NewGuid();
        // Native NUMERIC/U checks do not have an aggregate-capacity DB constraint.
        // A legacy unrelated over-capacity rack must not enlarge this operation.
        await Scalar(db,tx,"""
          INSERT INTO inventory_rack(id,systemhaus_id,customer_id,room_id,name,size_u) VALUES(@rack,@h,@c,@room,'Unrelated legacy',1);
          INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order)
            VALUES(@id,@h,@c,'rackEquipment',@rack,'Unrelated legacy device',2,0);
          INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,sort_order) VALUES(@g,@h,@c,@id,'rj45',0);
          INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,status)
            VALUES(@p,@h,@c,@id,@g,'rj45',1,0,'faulty');
          INSERT INTO inventory_connection(id,systemhaus_id,customer_id) VALUES(@cable,@h,@c);
          INSERT INTO inventory_connection_endpoint(systemhaus_id,customer_id,connection_id,ordinal,port_id)
            VALUES(@h,@c,@cable,0,@p)
          """,("rack",rack),("h",f.Actor.HouseId),("c",f.Customer),("room",f.Room),("id",device),
            ("g",group),("p",port),("cable",cable));
        // The deferred pair guard permits this isolated pre-commit probe; no
        // incomplete cable is committed or presented as accepted application data.
        Guid op=await Capture(db,tx,f,"device.update",()=>Scalar(db,tx,"UPDATE inventory_device SET name='After' WHERE id=@id",("id",f.Device)));
        await Validate(db,tx,f,op);
        Assert.Equal(2,await Scalar(db,tx,"SELECT size_u FROM inventory_device WHERE rack_id=@rack",("rack",rack)));
        Assert.Equal(1L,await Scalar(db,tx,"SELECT count(*) FROM inventory_connection_endpoint WHERE connection_id=@cable",("cable",cable)));
        Assert.Equal("faulty",await Scalar(db,tx,"SELECT status FROM inventory_port WHERE id=@p",("p",port)));
    }
    [Fact]
    public async Task SealedHardwareFaceCannotBecomeAnEditableHistoricalPortField()
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        var profile=InventoryHardwareProfiles.Find("switch-24",InventoryHardwareProfiles.Version)!;var physical=profile.Groups[0];
        Guid device=Guid.NewGuid(),group=Guid.NewGuid(),port=Guid.NewGuid();
        await Mounted(db,tx,f,device,profile.Key,profile.Revision,profile.RackUnits,2);
        var properties=new JsonObject{["hardwareGroupKey"]=physical.Key,["hardwarePortKey"]=physical.Key+":1"};
        if(physical.PhysicalConnector is not null)properties["hardwarePhysicalConnector"]=physical.PhysicalConnector;
        if(physical.PhysicalFace is not null)properties["hardwarePhysicalFace"]=physical.PhysicalFace;
        if(physical.InterfaceRole is not null)properties["hardwareInterfaceRole"]=physical.InterfaceRole;
        if(physical.SignalRole is not null)properties["hardwareSignalRole"]=physical.SignalRole;
        if(physical.PowerSystem is not null)properties["hardwarePowerSystem"]=physical.PowerSystem;
        await Scalar(db,tx,"""
          INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,sort_order) VALUES(@g,@h,@c,@d,@type,0);
          INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,face,power_role,properties)
            VALUES(@p,@h,@c,@d,@g,@type,1,0,@face,@role,@properties::jsonb)
          """,("g",group),("h",f.Actor.HouseId),("c",f.Customer),("d",device),("p",port),("type",physical.Type),
            ("face",physical.Face=="front"?"rear":"front"),("role",physical.PowerRole),("properties",properties.ToJsonString()));
        Guid op=await Capture(db,tx,f,"ports.update",()=>Scalar(db,tx,"UPDATE inventory_port SET label='After' WHERE id=@p",("p",port)),device);
        await Reject("hardware_metadata_invalid",()=>Validate(db,tx,f,op));
    }
    private static async Task<CompensationGroupEvidencePublication> CaptureGroups(NpgsqlConnection db,NpgsqlTransaction tx,
        Fixture f,Func<Task> mutate)
    {
        var draft=await CompensationGroupEvidenceRepository.CaptureBeforeAsync(db,tx,f.Actor.HouseId,f.Customer,f.Device,Ct);
        await mutate();
        await CompensationGroupEvidenceRepository.CaptureAfterAsync(db,tx,draft,Ct);
        Guid operation=Guid.NewGuid(),request=Guid.NewGuid();
        await Scalar(db,tx,"""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
            VALUES(@op,@h,@a,@q,'inventory.device.editPortGroups',@d,
              jsonb_build_object('customerId',@c,'revision',1,'data','{}'::jsonb),
              jsonb_build_object('customerId',@c,'revision',2,'data','{}'::jsonb));
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
            VALUES(@h,@a,@q,repeat('A',64),jsonb_build_object('customerId',@c,'revision',2,'requestId',@q,'operationId',@op,
              'result',jsonb_build_object('resourceId',@d,
                'createdIds',COALESCE((SELECT jsonb_agg(r.row_id ORDER BY r.row_id) FROM inventory_compensation_group_row r
                  WHERE r.evidence_id=@ev AND r.section IN ('afterGroups','afterPorts') AND NOT EXISTS(
                    SELECT 1 FROM inventory_compensation_group_row b WHERE b.evidence_id=r.evidence_id
                      AND b.section=CASE r.section WHEN 'afterGroups' THEN 'beforeGroups' ELSE 'beforePorts' END AND b.row_id=r.row_id)),'[]'::jsonb),
                'removedIds',COALESCE((SELECT jsonb_agg(r.row_id ORDER BY r.row_id) FROM inventory_compensation_group_row r
                  WHERE r.evidence_id=@ev AND r.section='beforePorts' AND NOT EXISTS(
                    SELECT 1 FROM inventory_compensation_group_row b WHERE b.evidence_id=r.evidence_id AND b.section='afterPorts' AND b.row_id=r.row_id)),'[]'::jsonb))));
          UPDATE customer SET revision=2 WHERE id=@c;
          """,("op",operation),("q",request),("h",f.Actor.HouseId),("a",f.Actor.Id),("c",f.Customer),("d",f.Device),("ev",draft.EvidenceId));
        return await CompensationGroupEvidenceRepository.SealAsync(db,tx,draft,f.Actor.Id,operation,request,1,2,Ct);
    }
    private static Task ValidateGroup(NpgsqlConnection db,NpgsqlTransaction tx,Fixture f,Guid evidence,bool after=false)
        =>InventoryStore.ValidateGroupInversePhysicalAsync(db,tx,f.Actor,f.Customer,evidence,after,Ct);
    private static Task<object?> RemoveLocalGroupAndCable(NpgsqlConnection db,NpgsqlTransaction tx,Fixture f,Guid cable)
        =>Scalar(db,tx,"DELETE FROM inventory_connection WHERE id=@cable; DELETE FROM inventory_port WHERE group_id=@g; DELETE FROM inventory_port_group WHERE id=@g",("cable",cable),("g",f.Group));
    [Fact]
    public async Task GroupBeforeAndAfterProjectionUsesGroupEvidenceWithoutAJournalOrNativePrecisionLoss()
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        var ev=await CaptureGroups(db,tx,f,()=>Scalar(db,tx,"UPDATE inventory_port_group SET name='Group after' WHERE id=@g",("g",f.Group)));
        await ValidateGroup(db,tx,f,ev.Identity.EvidenceId);await ValidateGroup(db,tx,f,ev.Identity.EvidenceId,true);
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_journal_document WHERE operation_id=@op",("op",ev.Identity.SourceOperationId)));
        Assert.Equal("Group after",await Scalar(db,tx,"SELECT name FROM inventory_port_group WHERE id=@g",("g",f.Group)));
        Assert.Equal("0.123456789012345678901234567890123456789",await Scalar(db,tx,"SELECT watts::text FROM inventory_port WHERE id=@p",("p",f.Port)));
    }
    [Theory]
    [InlineData("disabled")]
    [InlineData("faulty")]
    public async Task GroupRestoringRemovedCableRejectsCurrentBlockedRemotePortWithoutDml(string status)
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Guid cable=Guid.NewGuid();await Cable(db,tx,f,cable,f.Port,f.OtherPort);
        var ev=await CaptureGroups(db,tx,f,()=>RemoveLocalGroupAndCable(db,tx,f,cable));
        await Scalar(db,tx,"UPDATE inventory_port SET status=@status WHERE id=@p",("status",status),("p",f.OtherPort));
        await Reject("port_blocked",()=>ValidateGroup(db,tx,f,ev.Identity.EvidenceId));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_port WHERE id=@p",("p",f.Port)));
    }
    [Fact]
    public async Task GroupRestoringRemovedCableRejectsCurrentRemoteConnectorMismatch()
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Guid cable=Guid.NewGuid();await Cable(db,tx,f,cable,f.Port,f.OtherPort);
        var ev=await CaptureGroups(db,tx,f,()=>RemoveLocalGroupAndCable(db,tx,f,cable));
        await Scalar(db,tx,"UPDATE inventory_port_group SET type='sfp56' WHERE id=@g; UPDATE inventory_port SET type='sfp56' WHERE group_id=@g",("g",f.OtherGroup));
        await Reject("connection_incompatible",()=>ValidateGroup(db,tx,f,ev.Identity.EvidenceId));
        Assert.Equal("sfp56",await Scalar(db,tx,"SELECT type FROM inventory_port WHERE id=@p",("p",f.OtherPort)));
    }
    [Fact]
    public async Task GroupRestoreDoesNotMakeRoomByRemovingAnUnrelatedCurrentRemoteCable()
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Guid cable=Guid.NewGuid();await Cable(db,tx,f,cable,f.Port,f.OtherPort);
        var ev=await CaptureGroups(db,tx,f,()=>RemoveLocalGroupAndCable(db,tx,f,cable));
        Guid occupant=Guid.NewGuid();await Cable(db,tx,f,occupant,f.OtherPort,f.ThirdPort);
        await Reject("port_occupied",()=>ValidateGroup(db,tx,f,ev.Identity.EvidenceId));
        Assert.Equal(occupant,await Scalar(db,tx,"SELECT connection_id FROM inventory_connection_endpoint WHERE port_id=@p",("p",f.OtherPort)));
    }
    [Fact]
    public async Task GroupRestoreLeavesReservedConsentToCallerAndDoesNotMutateTheStore()
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await Scalar(db,tx,"UPDATE inventory_port SET status='reserved' WHERE id=@p",("p",f.OtherPort));
        Guid cable=Guid.NewGuid();await Cable(db,tx,f,cable,f.Port,f.OtherPort);
        var ev=await CaptureGroups(db,tx,f,()=>RemoveLocalGroupAndCable(db,tx,f,cable));
        await ValidateGroup(db,tx,f,ev.Identity.EvidenceId);
        Assert.Equal("reserved",await Scalar(db,tx,"SELECT status FROM inventory_port WHERE id=@p",("p",f.OtherPort)));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_connection WHERE id=@id",("id",cable)));
    }
    [Fact]
    public async Task GroupRenamingKeepsHistoricalDisabledStateOnAnIntactCable()
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Guid cable=Guid.NewGuid();await Cable(db,tx,f,cable,f.Port,f.OtherPort);
        await Scalar(db,tx,"UPDATE inventory_port SET status='disabled' WHERE id=@p",("p",f.Port));
        var ev=await CaptureGroups(db,tx,f,()=>Scalar(db,tx,"UPDATE inventory_port_group SET name='After' WHERE id=@g",("g",f.Group)));
        await ValidateGroup(db,tx,f,ev.Identity.EvidenceId);await ValidateGroup(db,tx,f,ev.Identity.EvidenceId,true);
        Assert.Equal("disabled",await Scalar(db,tx,"SELECT status FROM inventory_port WHERE id=@p",("p",f.Port)));
    }
    [Fact]
    public async Task GroupProjectionHidesForeignCustomerBeforeReadingItsRows()
    {
        var f=await Seed();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        var ev=await CaptureGroups(db,tx,f,()=>Scalar(db,tx,"UPDATE inventory_port_group SET name='After' WHERE id=@g",("g",f.Group)));
        var error=await Assert.ThrowsAsync<DomainError>(()=>InventoryStore.ValidateGroupInversePhysicalAsync(db,tx,f.Actor,Guid.NewGuid(),ev.Identity.EvidenceId,false,Ct));
        Assert.Equal(404,error.Status);Assert.Equal("not_found",error.Code);
    }

}
