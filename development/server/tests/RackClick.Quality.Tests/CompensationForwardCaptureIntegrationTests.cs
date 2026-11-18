using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Public original-command integration, not a reconstruction of before/after bodies.
// Owner only seeds fresh synthetic fixtures. All product calls use the restricted
// runtime, a live session and customer grants. The coordinator supplies PG17/schema
// and component DDL. No VM, HTTP or inverse admission is claimed by these tests.
public sealed class CompensationForwardCaptureIntegrationTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private sealed class Fixture : IAsyncDisposable
    {
        public required Actor Actor { get; init; }
        public Guid Customer { get; } = Guid.NewGuid();
        public Guid Site { get; } = Guid.NewGuid();
        public Guid EmptySite { get; } = Guid.NewGuid();
        public Guid Building { get; } = Guid.NewGuid();
        public Guid EmptyBuilding { get; } = Guid.NewGuid();
        public Guid Room { get; } = Guid.NewGuid();
        public Guid OtherRoom { get; } = Guid.NewGuid();
        public Guid EmptyRoom { get; } = Guid.NewGuid();
        public Guid Rack { get; } = Guid.NewGuid();
        public Guid OtherRack { get; } = Guid.NewGuid();
        public Guid[] Devices { get; } = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        public Guid[] Groups { get; } = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        public Guid[][] Ports { get; } = Enumerable.Range(0,3).Select(_ => Enumerable.Range(0,4).Select(_ => Guid.NewGuid()).ToArray()).ToArray();
        public Guid PowerGroup { get; } = Guid.NewGuid();
        public Guid[] PowerPorts { get; } = [Guid.NewGuid(), Guid.NewGuid()];
        public Guid Connection { get; } = Guid.NewGuid();
        public Guid InternalConnection { get; } = Guid.NewGuid();
        public Guid PrivateTemplate { get; } = Guid.NewGuid();
        public Guid SharedTemplate { get; } = Guid.NewGuid();
        public required string TemplateHash { get; init; }
        public required NpgsqlDataSource Source { get; init; }
        public InventoryStore Store => new(Source);
        public ValueTask DisposeAsync() => Source.DisposeAsync();
    }
    private static string ConnectionString(bool owner = false) => Environment.GetEnvironmentVariable(owner
        ? "RACKCLICK_TEST_COMPENSATION_OWNER_PG" : "RACKCLICK_TEST_COMPENSATION_PG")
        ?? throw new InvalidOperationException("Isolated forward-capture fixture required");
    private static async Task<NpgsqlConnection> Open(bool owner = false)
    {
        var db = new NpgsqlConnection(ConnectionString(owner)); await db.OpenAsync(Ct);
        Assert.Equal(owner, await Scalar(db,null,"SELECT current_user=pg_get_userbyid(datdba) FROM pg_database WHERE datname=current_database()"));
        if(!owner)
            Assert.Equal(false,await Scalar(db,null,"SELECT rolsuper OR has_schema_privilege(current_user,'public','CREATE') FROM pg_roles WHERE rolname=current_user"));
        return db;
    }
    private static async Task<object?> Scalar(NpgsqlConnection db,NpgsqlTransaction? tx,string sql,params (string,object)[] values)
    {
        await using var command = new NpgsqlCommand(sql,db,tx);
        foreach(var (key,value) in values) command.Parameters.AddWithValue(key,value);
        return await command.ExecuteScalarAsync(Ct);
    }
    private static JsonObject J(object value) => JsonSerializer.SerializeToNode(value,Json)!.AsObject();
    private static InventoryCommandRequest Request(string command,JsonObject payload)
        => new(command,JsonSerializer.SerializeToElement(payload,Json));
    private static async Task<Fixture> Seed()
    {
        await using var owner = await Open(true); await using var tx = await owner.BeginTransactionAsync(Ct);
        Guid house = (Guid)(await Scalar(owner,tx,"SELECT id FROM systemhaus LIMIT 1"))!, actor = Guid.NewGuid(), group = Guid.NewGuid();
        string name = "synthetic_forward_"+actor.ToString("N");
        string session = (Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N")).ToUpperInvariant();
        var definition = new PrivateTemplateDefinition("rackEquipment",1,null,"[]","#112233","switch",
            [new("g1","rj45","Synthetic ports","LAN ",0,[new(1,0,"rj45","A",false,null,"front","unspecified"),new(2,1,"rj45","B",false,null,"rear","unspecified")])]);
        string definitionJson = JsonSerializer.Serialize(definition,Json);
        var f = new Fixture { Actor = new Actor(actor,house,name) { SessionTokenHash = session },
            TemplateHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(definitionJson))),
            Source = NpgsqlDataSource.Create(ConnectionString()) };
        await Scalar(owner,tx,"""
            INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'Synthetic forward capture',1);
            INSERT INTO app_user(id,systemhaus_id,username,password_hash) VALUES(@a,@h,@name,'unusable synthetic fixture');
            INSERT INTO user_group(id,systemhaus_id,name) VALUES(@g,@h,'Synthetic forward grants');
            INSERT INTO user_group_member(systemhaus_id,user_id,group_id) VALUES(@h,@a,@g);
            INSERT INTO app_session(token_hash,user_id,csrf_hash,expires_at,mfa_verified_at)
              VALUES(@session,@a,@session,clock_timestamp()+interval '1 hour',clock_timestamp());
            INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES(@site,@h,@c,'Synthetic site'),(@emptySite,@h,@c,'Synthetic empty site');
            INSERT INTO inventory_building(id,systemhaus_id,customer_id,site_id,name)
              VALUES(@building,@h,@c,@site,'Synthetic building'),(@emptyBuilding,@h,@c,@site,'Synthetic empty building');
            INSERT INTO inventory_room(id,systemhaus_id,customer_id,building_id,name)
              VALUES(@room,@h,@c,@building,'Synthetic room'),(@otherRoom,@h,@c,@building,'Synthetic other room'),(@emptyRoom,@h,@c,@building,'Synthetic empty room');
            INSERT INTO inventory_rack(id,systemhaus_id,customer_id,room_id,name,size_u)
              VALUES(@rack,@h,@c,@room,'Synthetic rack',42),(@otherRack,@h,@c,@otherRoom,'Synthetic destination',42);
            INSERT INTO user_device_templates(systemhaus_id,owner_id) VALUES(@h,@a);
            INSERT INTO user_device_template(id,systemhaus_id,owner_id,name,definition_version,definition_sha256,definition_json)
              VALUES(@private,@h,@a,'Synthetic private',1,@hash,@definition);
            INSERT INTO customer_device_templates(systemhaus_id,customer_id) VALUES(@h,@c);
            INSERT INTO customer_device_template(id,systemhaus_id,customer_id,published_by_id,published_by_name,name,definition_version,definition_sha256,definition_json)
              VALUES(@shared,@h,@c,@a,'Synthetic publisher','Synthetic shared',1,@hash,@definition)
            """,("c",f.Customer),("h",house),("a",actor),("name",name),("g",group),("session",session),
            ("site",f.Site),("emptySite",f.EmptySite),("building",f.Building),("emptyBuilding",f.EmptyBuilding),
            ("room",f.Room),("otherRoom",f.OtherRoom),("emptyRoom",f.EmptyRoom),("rack",f.Rack),("otherRack",f.OtherRack),
            ("private",f.PrivateTemplate),("shared",f.SharedTemplate),("hash",f.TemplateHash),("definition",definitionJson));
        foreach(string capability in new[]{Capabilities.InventoryRead,Capabilities.InventoryEdit,Capabilities.InventoryDelete})
            await Scalar(owner,tx,"INSERT INTO permission_grant(id,systemhaus_id,user_group_id,customer_id,capability) VALUES(@id,@h,@g,@c,@cap)",
                ("id",Guid.NewGuid()),("h",house),("g",group),("c",f.Customer),("cap",capability));
        for(int d=0;d<3;d++)
        {
            await Scalar(owner,tx,"""
                INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order)
                  VALUES(@d,@h,@c,'rackEquipment',@rack,'Synthetic generic device',1,@order);
                INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order)
                  VALUES(@g,@h,@c,@d,'rj45','LAN','P',0)
                """,("d",f.Devices[d]),("h",house),("c",f.Customer),("rack",d==1?f.OtherRack:f.Rack),("order",d==2?1:0),("g",f.Groups[d]));
            for(int p=0;p<4;p++)
                await Scalar(owner,tx,"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label) VALUES(@p,@h,@c,@d,@g,'rj45',@gn,@order,'Synthetic port')",
                    ("p",f.Ports[d][p]),("h",house),("c",f.Customer),("d",f.Devices[d]),("g",f.Groups[d]),("gn",p+1),("order",p));
        }
        await Scalar(owner,tx,"INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,sort_order) VALUES(@g,@h,@c,@d,'power','Power',1)",
            ("g",f.PowerGroup),("h",house),("c",f.Customer),("d",f.Devices[0]));
        for(int p=0;p<2;p++) await Scalar(owner,tx,"INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order) VALUES(@p,@h,@c,@d,@g,'power',@gn,@order)",
            ("p",f.PowerPorts[p]),("h",house),("c",f.Customer),("d",f.Devices[0]),("g",f.PowerGroup),("gn",p+1),("order",p));
        foreach(var link in new[]{(f.Connection,f.Ports[0][0],f.Ports[1][0]),(f.InternalConnection,f.Ports[0][2],f.Ports[2][0])})
            await Scalar(owner,tx,"""
                INSERT INTO inventory_connection(id,systemhaus_id,customer_id,note,created_at) VALUES(@id,@h,@c,'Synthetic existing cable','2026-11-01T00:00:00.123456+02:00');
                INSERT INTO inventory_connection_endpoint(systemhaus_id,customer_id,connection_id,ordinal,port_id)
                  VALUES(@h,@c,@id,0,@left),(@h,@c,@id,1,@right)
                """,("id",link.Item1),("h",house),("c",f.Customer),("left",link.Item2),("right",link.Item3));
        await tx.CommitAsync(Ct);
        return f;
    }
    private static JsonObject Groups(Fixture f,int add=1) => J(new { deviceId=f.Devices[0],
        groups=new object[]{new{id=f.Groups[0],type="rj45",name="Updated LAN",prefix="L",retainedPortIds=f.Ports[0],addCount=add},
            new{id=f.PowerGroup,type="power",name="Power",prefix="AC",retainedPortIds=f.PowerPorts,addCount=0}},removedPortIds=Array.Empty<Guid>() });
    private static JsonObject Payload(Fixture f,string command)
    {
        switch(command)
        {
            case "site.create": return J(new{name="Created synthetic site"});
            case "site.update": return J(new{id=f.Site,name="Updated synthetic site",properties=new{test="site"}});
            case "site.delete": return J(new{id=f.EmptySite});
            case "building.create": return J(new{name="Created synthetic building",siteId=f.Site});
            case "building.update": return J(new{id=f.Building,name="Updated synthetic building",properties=new{test="building"}});
            case "building.delete": return J(new{id=f.EmptyBuilding});
            case "room.create": return J(new{name="Created synthetic room",buildingId=f.Building});
            case "room.update": return J(new{id=f.Room,name="Updated synthetic room",properties=new{test="room"}});
            case "room.delete": return J(new{id=f.EmptyRoom});
            case "rack.create": return J(new{name="Created synthetic rack",roomId=f.Room,sizeU=42});
            case "rack.update": return J(new{id=f.Rack,name="Updated synthetic rack",location="Synthetic location",sizeU=44,properties=new{test="rack"}});
            case "rack.assignRoom": return J(new{id=f.Rack,roomId=f.OtherRoom});
            case "rack.delete": return J(new{id=f.Rack});
            case "rack.duplicate": return J(new{id=f.Rack,name="Synthetic copy",includeConnections=true});
            case "device.create": return J(new{name="Created synthetic generic",kind="rackEquipment",rackId=f.Rack,sizeU=1,portGroups=new[]{new{type="rj45",count=3}}});
            case "device.update": return J(new{id=f.Devices[0],name="Updated synthetic generic",properties=new{notes=new{text="Synthetic description"}}});
            case "device.move": return J(new{id=f.Devices[0],rackId=f.OtherRack});
            case "device.reorder": return J(new{rackId=f.Rack,deviceIds=new[]{f.Devices[2],f.Devices[0]}});
            case "device.delete": return J(new{id=f.Devices[0]});
            case "devices.delete": return J(new{deviceIds=new[]{f.Devices[0],f.Devices[2]}});
            case "device.editPortGroups": return Groups(f);
            case "ports.update": return J(new{deviceId=f.Devices[0],groupId=f.Groups[0],groupType="rj45",portIds=new[]{f.Ports[0][1]},changes=new{label="Updated synthetic port",face="rear",properties=new{test="port"}}});
            case "connections.create": return J(new{fromPortId=f.Ports[0][1],toPortId=f.Ports[1][1],note="Synthetic new cable",patch="planned",properties=new{test="new"}});
            case "connections.createBatch": return J(new{pairs=new[]{new{fromPortId=f.Ports[0][1],toPortId=f.Ports[1][1]},new{fromPortId=f.Ports[0][3],toPortId=f.Ports[1][3]}}});
            case "connections.update": return J(new{connectionId=f.Connection,note="Updated synthetic cable",color="#112233",patch="tested",properties=new{test="connection"}});
            case "connections.disconnect": return J(new{connectionId=f.Connection});
            case "connections.reconnect": return J(new{connectionId=f.Connection,keepPortId=f.Ports[0][0],newPortId=f.Ports[1][1]});
            case "device.createHardware": return J(new{profileKey="switch-24",profileVersion="hw-reference-v1",rackId=f.Rack,name="Synthetic known hardware"});
            case "rack.createHardware": return J(new{profileKey="selected-apc-ar3100",profileVersion="selected506l-20261101-v1",roomId=f.Room,name="Synthetic known container"});
            case "device.createFromCatalog":
            {
                var catalog=InventoryRc9Catalog.Snapshot(f.Customer,1,"en");var preset=catalog.Presets.First(p=>p.Key!="ap"&&p.SizeU<=2);
                return J(new{presetKey=preset.Key,catalogVersion=catalog.CatalogVersion,catalogSha256=catalog.CatalogSha256,language="en",kind="rackEquipment",
                    rackId=f.Rack,roomId=(Guid?)null,name="Synthetic from real catalog",color=preset.Color,poeBudget=(decimal?)null,notes=new{sn="",model="",ip="",firmware="",text=""}});
            }
            case "device.createFromPrivateTemplate": case "device.createFromSharedTemplate":
                return J(new{templateId=command=="device.createFromPrivateTemplate"?f.PrivateTemplate:f.SharedTemplate,definitionVersion=1,definitionSha256=f.TemplateHash,
                    kind="rackEquipment",rackId=f.Rack,roomId=(Guid?)null,name="Synthetic from real template",color="#112233",poeBudget=(decimal?)null,notes=new{sn="",model="",ip="",firmware="",text=""}});
            default: throw new InvalidOperationException("The literal forward-command matrix is incomplete");
        }
    }
    private static async Task<JsonObject> ExecuteOriginal(Fixture f,string command,JsonObject payload)
    {
        if(command is "rack.delete" or "device.delete" or "devices.delete" || command=="device.editPortGroups" && payload["removedPortIds"]!.AsArray().Count>0)
        {
            using var preview=JsonDocument.Parse(await f.Store.Preview(f.Actor,f.Customer,Request(command,payload),1,Ct));
            payload["confirmationToken"]=preview.RootElement.GetProperty("confirmationToken").GetString();
        }
        Guid request=Guid.NewGuid();
        string committed=await f.Store.Execute(f.Actor,f.Customer,Request(command,payload),1,request,Ct);
        var result=JsonNode.Parse(committed)!.AsObject();
        Assert.Equal(f.Customer,result["customerId"]!.GetValue<Guid>());
        Assert.Equal(2,result["revision"]!.GetValue<long>());
        Assert.Equal(request,result["requestId"]!.GetValue<Guid>());
        Guid operation=result["operationId"]!.GetValue<Guid>();Assert.NotEqual(Guid.Empty,operation);
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Assert.Equal(2L,await Scalar(db,tx,"SELECT revision FROM customer WHERE systemhaus_id=@h AND id=@c",("h",f.Actor.HouseId),("c",f.Customer)));
        Assert.Equal(1L,await Scalar(db,tx,"SELECT count(*) FROM audit_event WHERE id=@op AND systemhaus_id=@h AND actor_id=@a AND request_id=@q AND action=@action",
            ("op",operation),("h",f.Actor.HouseId),("a",f.Actor.Id),("q",request),("action","inventory."+command)));
        Assert.Equal(true,await Scalar(db,tx,"SELECT result_json=CAST(@receipt AS jsonb) FROM operation WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@q",
            ("receipt",committed),("h",f.Actor.HouseId),("a",f.Actor.Id),("q",request)));
        // This is the intended baseline RED: a successful ORIGINAL currently has
        // no bound v2 metadata/evidence. No stub, hand-built audit or receipt can
        // satisfy it. Everything below reads what the actual command committed.
        Assert.Equal(1L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_operation_metadata WHERE systemhaus_id=@h AND customer_id=@c AND actor_id=@a AND operation_id=@op",
            ("h",f.Actor.HouseId),("c",f.Customer),("a",f.Actor.Id),("op",operation)));
        var metadata=await CompensationOperationStore.ResolveOwnByOperationAsync(db,tx,f.Actor.HouseId,f.Customer,f.Actor.Id,operation,Ct);
        Assert.Equal(command,metadata.SourceCommand);Assert.Equal("original",metadata.Mode);Assert.Equal(operation,metadata.OriginalOperationId);Assert.Equal(operation,metadata.CausalOperationId);
        Assert.Equal(request,metadata.RequestId);Assert.Equal(1,metadata.BeforeRevision);Assert.Equal(2,metadata.AfterRevision);
        Assert.Equal("inventory-request-v1",metadata.DigestProfile);Assert.Equal(2,metadata.GuardProfile);Assert.Null(metadata.ConsentId);
        Assert.Equal(command=="device.editPortGroups"?"group":"journal",metadata.EvidenceKind);
        string contextJson=(string)(await Scalar(db,tx,"SELECT context_json::text FROM inventory_compensation_evidence_manifest WHERE evidence_id=@id ORDER BY section LIMIT 1",("id",metadata.EvidenceId)))!;
        var context=JsonSerializer.Deserialize<CompensationEvidenceContext>(contextJson,Json)!;
        Assert.Equal(metadata.EvidenceId,context.EvidenceId);
        Assert.Equal(f.Actor.HouseId,context.SystemhausId);Assert.Equal(f.Customer,context.CustomerId);Assert.Equal(f.Actor.Id,context.ActorId);
        Assert.Equal(operation,context.SourceOperationId);Assert.Equal(request,context.SourceRequestId);Assert.Equal(command,context.SourceCommand);
        Assert.Equal(metadata.ResourceId,context.ResourceId);Assert.Equal(1,context.BeforeRevision);Assert.Equal(2,context.AfterRevision);
        Assert.Equal(metadata.EvidenceKind=="group"?"inventory48":"inventory48-journal-v2",context.RowSchemaProfile);
        if(metadata.EvidenceKind=="group")
        {
            var publication=await CompensationGroupEvidenceRepository.VerifyAsync(db,tx,context,Ct);
            Assert.Equal(metadata.EvidenceRootSha256,publication.Document.RootSha256);
            Assert.Equal(12,publication.Document.Sections.Count);
        }
        else
        {
            var publication=await CompensationJournalEvidenceRepository.VerifyAsync(db,tx,context,Ct);
            Assert.Equal(metadata.EvidenceRootSha256,publication.Document.RootSha256);
            Assert.Equal(36,publication.Document.Sections.Count);
            Assert.Equal(operation,metadata.EvidenceId);
        }
        var source=await CompensationOperationSources.ReadOwnAsync(db,tx,f.Actor,f.Customer,metadata,Ct);
        string? sourceKind=command switch{"device.createFromCatalog"=>"catalog","device.createFromPrivateTemplate"=>"private","device.createFromSharedTemplate"=>"shared","device.createHardware"or"rack.createHardware"=>"hardware",_=>null};
        if(sourceKind is null)Assert.Null(source);else Assert.Equal(sourceKind,Assert.IsType<CompensationOperationSource>(source).Kind);
        await tx.CommitAsync(Ct);
        // Replay must return the existing receipt and must not recapture a new
        // document or perform the original effect again despite expected=1.
        Assert.True(JsonNode.DeepEquals(result,JsonNode.Parse(await f.Store.Execute(f.Actor,f.Customer,Request(command,payload),1,request,Ct))));
        await using var check=await Open();
        Assert.Equal(1L,await Scalar(check,null,"SELECT count(*) FROM inventory_compensation_operation_metadata WHERE systemhaus_id=@h AND customer_id=@c AND actor_id=@a AND request_id=@q",
            ("h",f.Actor.HouseId),("c",f.Customer),("a",f.Actor.Id),("q",request)));
        return result;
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
    public async Task EveryLiteralOriginalCommandCommitsItsBoundNativeEvidenceAndMetadata(string command)
    {
        await using var fixture=await Seed();
        await ExecuteOriginal(fixture,command,Payload(fixture,command));
    }
    [Theory]
    [InlineData("V01")]
    [InlineData("V02")]
    [InlineData("V03")]
    [InlineData("V04")]
    [InlineData("V05")]
    [InlineData("V06")]
    [InlineData("V07")]
    [InlineData("V08")]
    public async Task EightCatalogVariantsCaptureTheirActualForwardDelta(string variant)
    {
        await using var f=await Seed();string command;JsonObject payload;
        if(variant=="V01")
        {
            command="ports.update";
            payload=J(new{deviceId=f.Devices[0],groupId=f.Groups[0],groupType="rj45",portIds=new[]{f.Ports[0][1]},
                changes=new{status="reserved",label="Synthetic port \u00e9",color="#123456",face="rear",poe=true,watts=12.34567890123456789m}});
        }
        else if(variant=="V02")
        {
            command="ports.update";
            payload=J(new{deviceId=f.Devices[0],groupId=f.PowerGroup,groupType="power",portIds=new[]{f.PowerPorts[0]},
                changes=new{powerRole="outlet",properties=new{syntheticRoleNote="Explicit generic socket",nested=new{preserved=true}}}});
        }
        else
        {
            command="device.editPortGroups";
            Guid[] kept=f.Ports[0],removed=[];int add=0;
            if(variant=="V03")add=1;
            if(variant is "V04" or "V05"){kept=f.Ports[0][..3];removed=[f.Ports[0][3]];add=variant=="V05"?2:0;}
            if(variant=="V08")
            {
                // Current reserved state is a real source/anchor fact. This only
                // proves ORIGINAL capture; restoration still needs new consent.
                await using var owner=await Open(true);
                await Scalar(owner,null,"UPDATE inventory_port SET status='reserved' WHERE id=@p",("p",f.Ports[1][0]));
                kept=f.Ports[0][1..];removed=[f.Ports[0][0]];
            }
            var lan=J(new{id=f.Groups[0],type="rj45",name="LAN",prefix="P",retainedPortIds=kept,addCount=add});
            var power=J(new{id=f.PowerGroup,type=variant=="V07"?"sfp":"power",name="Power",prefix="",retainedPortIds=f.PowerPorts,addCount=0});
            if(variant=="V06")
            {
                lan["name"]="Renamed synthetic LAN";lan["prefix"]="LAN ";
                lan["retainedPortIds"]=JsonSerializer.SerializeToNode(kept.Reverse().ToArray(),Json);
                power["name"]="Renamed synthetic second group";power["prefix"]="PWR ";
                power["retainedPortIds"]=JsonSerializer.SerializeToNode(f.PowerPorts.Reverse().ToArray(),Json);
            }
            var groups=variant=="V06"?new JsonArray(power,lan):new JsonArray(lan,power);
            payload=new JsonObject{["deviceId"]=f.Devices[0].ToString("D"),["groups"]=groups,["removedPortIds"]=JsonSerializer.SerializeToNode(removed,Json)};
        }
        var result=await ExecuteOriginal(f,command,payload);
        await using var db=await Open();
        Guid operation=result["operationId"]!.GetValue<Guid>();
        Guid evidence=(Guid)(await Scalar(db,null,"SELECT evidence_id FROM inventory_compensation_operation_metadata WHERE operation_id=@op",("op",operation)))!;
        // Only closed literals determine the two internal SQL profiles below.
        if(variant=="V01")
            Assert.Equal(true,await Scalar(db,null,"SELECT row_data->>'type'='rj45_poe' AND row_data->>'status'='reserved' AND row_data->>'watts'='12.34567890123456789' FROM inventory_compensation_journal_rows_row WHERE evidence_id=@e AND phase='after' AND table_name='inventory_port' AND row_id=@p",("e",evidence),("p",f.Ports[0][1])));
        else if(variant=="V02")
            Assert.Equal(true,await Scalar(db,null,"SELECT row_data->>'power_role'='outlet' AND row_data->'properties'->>'syntheticRoleNote'='Explicit generic socket' FROM inventory_compensation_journal_rows_row WHERE evidence_id=@e AND phase='after' AND table_name='inventory_port' AND row_id=@p",("e",evidence),("p",f.PowerPorts[0])));
        else if(variant is "V03" or "V04" or "V05")
        {
            long before=(long)(await Scalar(db,null,"SELECT count(*) FROM inventory_compensation_group_row WHERE evidence_id=@e AND section='beforePorts'",("e",evidence)))!;
            long after=(long)(await Scalar(db,null,"SELECT count(*) FROM inventory_compensation_group_row WHERE evidence_id=@e AND section='afterPorts'",("e",evidence)))!;
            Assert.Equal(6,before);Assert.Equal(variant=="V04"?5:7,after);
        }
        else if(variant=="V06")
            Assert.Equal(true,await Scalar(db,null,"SELECT row_data->>'sort_order'='0' AND row_data->>'name'='Renamed synthetic second group' FROM inventory_compensation_group_row WHERE evidence_id=@e AND section='afterGroups' AND row_id=@g",("e",evidence),("g",f.PowerGroup)));
        else if(variant=="V07")
            Assert.Equal(true,await Scalar(db,null,"SELECT bool_and(row_data->>'type'='sfp') FROM inventory_compensation_group_row WHERE evidence_id=@e AND section='afterPorts' AND row_id=ANY(@ids)",("e",evidence),("ids",f.PowerPorts)));
        else if(variant=="V08")
            Assert.Equal(true,await Scalar(db,null,"SELECT row_data->>'status'='reserved' FROM inventory_compensation_group_row WHERE evidence_id=@e AND section='externalPortAnchors' AND row_id=@p",("e",evidence),("p",f.Ports[1][0])));
    }

}
