using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Component fixtures reproduce the five real audit producer shapes. They do not
// claim HTTP/forward/inverse execution. All sessions/templates/data are synthetic.
public sealed class CompensationOperationSourceTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private sealed record Fixture(Actor Actor,Guid Customer,Guid Group,CompensationOperationMetadata Metadata,Guid? Template,
        string? Key,string? Version,string Sha256,string? Language,CompensationOperationSource? Source);
    private static async Task<NpgsqlConnection> Open(bool owner=false)
    {
        string variable=owner?"RACKCLICK_TEST_COMPENSATION_OWNER_PG":"RACKCLICK_TEST_COMPENSATION_PG";
        var db=new NpgsqlConnection(Environment.GetEnvironmentVariable(variable)??throw new InvalidOperationException("Isolated sources fixture required"));await db.OpenAsync(Ct);
        await using var guard=new NpgsqlCommand("SELECT current_user=pg_get_userbyid(datdba) FROM pg_database WHERE datname=current_database()",db);
        Assert.Equal(owner,(bool)(await guard.ExecuteScalarAsync(Ct))!);return db;
    }
    private static async Task<object?> Scalar(NpgsqlConnection db,NpgsqlTransaction? tx,string sql,params(string,object)[]values)
    {
        await using var command=new NpgsqlCommand(sql,db,tx);foreach(var(name,value)in values)command.Parameters.AddWithValue(name,value);return await command.ExecuteScalarAsync(Ct);
    }
    private static async Task Owner(string sql,params(string,object)[]values)
    {await using var db=await Open(true);await Scalar(db,null,sql,values);}
    private static async Task<Fixture> Seed(string command="device.createFromPrivateTemplate",bool capture=true)
    {
        Guid house,actor=Guid.NewGuid(),customer=Guid.NewGuid(),group=Guid.NewGuid(),operation=Guid.NewGuid(),request=Guid.NewGuid(),resource=Guid.NewGuid();
        string binding=(Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N")).ToUpperInvariant();
        await using(var owner=await Open(true))house=(Guid)(await Scalar(owner,null,"SELECT id FROM systemhaus LIMIT 1"))!;
        var metadata=new CompensationOperationMetadata(house,customer,actor,operation,request,resource,1,2,command,"original",operation,operation,
            Guid.NewGuid(),"journal",new string('b',64),"inventory-request-v1",2,null,new string('A',64));
        Guid? template=command is "device.createFromPrivateTemplate" or "device.createFromSharedTemplate"?Guid.NewGuid():null;
        string? key=null,version=null,language=null;string hash=new string('b',64),definition="";
        var entity=new JsonObject{["id"]=resource,["systemhaus_id"]=house,["customer_id"]=customer,["properties"]=new JsonObject()};
        JsonNode data=new JsonObject{["device"]=entity,["createdIds"]=new JsonArray(JsonValue.Create(resource))};
        if(command=="device.createFromCatalog")
        {
            var catalog=InventoryRc9Catalog.Snapshot(customer,2,"en");key=catalog.Presets[0].Key;version=catalog.CatalogVersion;hash=catalog.CatalogSha256;language="en";
            entity["properties"]!["catalog"]=new JsonObject{["presetKey"]=key,["version"]=version,["sha256"]=hash,["language"]=language};
            data["presetKey"]=key;data["catalogVersion"]=version;data["catalogSha256"]=hash;
        }
        else if(template.HasValue)
        {
            definition=JsonSerializer.Serialize(new PrivateTemplateDefinition("rackEquipment",1,null,"[]","#112233","panel",[]),new JsonSerializerOptions(JsonSerializerDefaults.Web));
            hash=Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(definition)));
            data["templateId"]=template.Value;data["definitionVersion"]=1;data["definitionSha256"]=hash;
        }
        else if(command is "device.createHardware" or "rack.createHardware")
        {
            var profile=InventoryHardwareProfiles.All.First(p=>p.Kind==(command=="rack.createHardware"?"rackContainer":"shelf"));
            key=profile.Key;version=profile.Revision;hash=profile.DefinitionSha256;entity["hardware_profile_key"]=key;
            entity["properties"]!["hardwareProfileVersion"]=version;
            if(command=="rack.createHardware")data=entity.DeepClone();
        }
        await using(var owner=await Open(true))await using(var seed=await owner.BeginTransactionAsync(Ct))
        {
            await Scalar(owner,seed,"""
              INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'Synthetic source customer',2);
              INSERT INTO app_user(id,systemhaus_id,username,password_hash) VALUES(@a,@h,@name,'unusable synthetic fixture');
              INSERT INTO user_group(id,systemhaus_id,name) VALUES(@g,@h,'Synthetic source group');
              INSERT INTO user_group_member(systemhaus_id,user_id,group_id) VALUES(@h,@a,@g);
              INSERT INTO app_session(token_hash,user_id,csrf_hash,expires_at,mfa_verified_at) VALUES(@binding,@a,@binding,clock_timestamp()+interval '1 hour',clock_timestamp());
              INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
                VALUES(@op,@h,@a,@request,@action,@resource,jsonb_build_object('customerId',@c,'revision',1,'data',NULL),
                  jsonb_build_object('customerId',@c,'revision',2,'data',CAST(@data AS jsonb)));
              INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
                VALUES(@h,@a,@request,@digest,jsonb_build_object('customerId',@c,'revision',2,'requestId',@request,'operationId',@op,'result',jsonb_build_object('resourceId',@resource)))
              """,("c",customer),("h",house),("a",actor),("name","synthetic_source_"+actor.ToString("N")),("g",group),("binding",binding),
              ("op",operation),("request",request),("action","inventory."+command),("resource",resource),("data",data.ToJsonString()),("digest",metadata.RequestSha256));
            foreach(string capability in new[]{Capabilities.InventoryRead,Capabilities.InventoryEdit,Capabilities.InventoryDelete})
                await Scalar(owner,seed,"INSERT INTO permission_grant(id,systemhaus_id,user_group_id,customer_id,capability) VALUES(@id,@h,@g,@c,@cap)",("id",Guid.NewGuid()),("h",house),("g",group),("c",customer),("cap",capability));
            if(command=="device.createFromPrivateTemplate")
                await Scalar(owner,seed,"""
                  INSERT INTO user_device_templates(systemhaus_id,owner_id,revision) VALUES(@h,@a,0);
                  INSERT INTO user_device_template(id,systemhaus_id,owner_id,name,definition_version,definition_sha256,definition_json)
                    VALUES(@id,@h,@a,'Synthetic private source',1,@hash,@definition)
                  """,("h",house),("a",actor),("id",template!.Value),("hash",hash),("definition",definition));
            else if(command=="device.createFromSharedTemplate")
                await Scalar(owner,seed,"""
                  INSERT INTO customer_device_templates(systemhaus_id,customer_id,revision) VALUES(@h,@c,0);
                  INSERT INTO customer_device_template(id,systemhaus_id,customer_id,published_by_id,published_by_name,name,definition_version,definition_sha256,definition_json)
                    VALUES(@id,@h,@c,@a,'Synthetic publisher','Synthetic shared source',1,@hash,@definition)
                  """,("h",house),("c",customer),("a",actor),("id",template!.Value),("hash",hash),("definition",definition));
            await seed.CommitAsync(Ct);
        }
        var authenticated=new Actor(actor,house,"Synthetic source actor"){SessionTokenHash=binding};CompensationOperationSource? source=null;
        await using(var db=await Open())await using(var tx=await db.BeginTransactionAsync(Ct))
        {
            await InventoryInverseAuthority.AcquireAsync(db,tx,authenticated,customer,Guid.NewGuid(),Ct);await CompensationOperationStore.PublishAsync(db,tx,metadata,Ct);
            if(capture)source=await CompensationOperationSources.CaptureAsync(db,tx,authenticated,customer,operation,Ct);await tx.CommitAsync(Ct);
        }
        return new(authenticated,customer,group,metadata,template,key,version,hash,language,source);
    }
    private static async Task InTransaction(Fixture f,Func<NpgsqlConnection,NpgsqlTransaction,Task> action)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.Customer,Guid.NewGuid(),Ct);
        await action(db,tx);await tx.RollbackAsync(Ct);
    }
    private static async Task Reject(int status,Func<Task> action,string? code=null)
    {var error=await Assert.ThrowsAsync<DomainError>(action);Assert.Equal(status,error.Status);if(code is not null)Assert.Equal(code,error.Code);}
    [Theory]
    [InlineData("device.createFromCatalog","catalog")]
    [InlineData("device.createFromPrivateTemplate","private")]
    [InlineData("device.createFromSharedTemplate","shared")]
    [InlineData("device.createHardware","hardware")]
    [InlineData("rack.createHardware","hardware")]
    public async Task FiveForwardAuditShapesCaptureCompactOwnedReferences(string command,string kind)
    {
        var f=await Seed(command);var source=Assert.IsType<CompensationOperationSource>(f.Source);
        Assert.Equal(f.Metadata.OperationId,source.OriginalOperationId);Assert.Equal(f.Actor.Id,source.ActorId);Assert.Equal(f.Actor.HouseId,source.SystemhausId);
        Assert.Equal(f.Customer,source.CustomerId);Assert.Equal(f.Metadata.ResourceId,source.ResourceId);Assert.Equal(kind,source.Kind);
        Assert.Equal(f.Key,source.Key);Assert.Equal(f.Version,source.Version);Assert.Equal(f.Sha256,source.DefinitionSha256);Assert.Equal(f.Language,source.Language);
        Assert.Equal(f.Template,source.TemplateId);Assert.Equal(kind=="private"?f.Actor.Id:(Guid?)null,source.OwnerId);Assert.Equal(f.Template.HasValue?1:(int?)null,source.DefinitionVersion);
        await InTransaction(f,async(db,tx)=>Assert.Equal(source,await CompensationOperationSources.ReadOwnAsync(db,tx,f.Actor,f.Customer,f.Metadata,Ct)));
    }
    [Fact]
    public async Task CommandsWithoutAnExternalSourceRequireNoReferenceRow()
    {
        var f=await Seed("site.create");Assert.Null(f.Source);
        await InTransaction(f,async(db,tx)=>{Assert.Null(await CompensationOperationSources.ReadOwnAsync(db,tx,f.Actor,f.Customer,f.Metadata,Ct));await CompensationOperationSources.AuthorizeAsync(db,tx,f.Actor,f.Customer,f.Metadata,false,false,Ct);});
    }
    [Fact]
    public async Task ASourceCommandCannotFallBackWhenItsReferenceIsMissing()
    {
        foreach(string command in new[]{"device.createFromCatalog","device.createFromPrivateTemplate","device.createFromSharedTemplate","device.createHardware","rack.createHardware"})
        {var f=await Seed(command,false);await InTransaction(f,(db,tx)=>Reject(409,()=>CompensationOperationSources.ReadOwnAsync(db,tx,f.Actor,f.Customer,f.Metadata,Ct),"compensation_source_missing"));}
    }
    [Fact]
    public async Task ForeignActorHouseAndCustomerMetadataAreHidden()
    {
        var f=await Seed();await InTransaction(f,async(db,tx)=>
        {foreach(var wrong in new[]{f.Metadata with{ActorId=Guid.NewGuid()},f.Metadata with{SystemhausId=Guid.NewGuid()},f.Metadata with{CustomerId=Guid.NewGuid()}})
            await Reject(404,()=>CompensationOperationSources.ReadOwnAsync(db,tx,f.Actor,f.Customer,wrong,Ct),"not_found");});
    }
    [Fact]
    public async Task AlteringTheSourceChecksumOrTheBoundAuditProjectionIsRejected()
    {
        var f=await Seed();await using var owner=await Open(true);await using var tx=await owner.BeginTransactionAsync(Ct);
        await Scalar(owner,tx,"UPDATE inventory_compensation_operation_source SET definition_sha256=repeat('9',64) WHERE original_operation_id=@id",("id",f.Metadata.OperationId));
        await Reject(409,()=>CompensationOperationSources.ReadOwnAsync(owner,tx,f.Actor,f.Customer,f.Metadata,Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task RecomputingChecksumDoesNotMakeAWrongTemplateIdMatchTheOriginalAudit()
    {
        var f=await Seed();await using var owner=await Open(true);await using var tx=await owner.BeginTransactionAsync(Ct);
        await Scalar(owner,tx,"UPDATE inventory_compensation_operation_source SET template_id=@template WHERE original_operation_id=@id",("template",Guid.NewGuid()),("id",f.Metadata.OperationId));
        await Scalar(owner,tx,"UPDATE inventory_compensation_operation_source s SET source_checksum_sha256=rc_comp_operation_source_checksum(s) WHERE original_operation_id=@id",("id",f.Metadata.OperationId));
        await Reject(409,()=>CompensationOperationSources.ReadOwnAsync(owner,tx,f.Actor,f.Customer,f.Metadata,Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task UndoOfPrivateCreationNeedsReadDeleteAndAllowsARetiredSourceWithoutEdit()
    {
        var f=await Seed();await Owner("UPDATE user_device_template SET active=false WHERE id=@id; DELETE FROM permission_grant WHERE systemhaus_id=@h AND user_group_id=@g AND capability='inventory.edit'",
            ("id",f.Template!.Value),("h",f.Actor.HouseId),("g",f.Group));
        await InTransaction(f,(db,tx)=>CompensationOperationSources.AuthorizeAsync(db,tx,f.Actor,f.Customer,f.Metadata,false,false,Ct));
    }
    [Fact]
    public async Task FirstRedoOfPrivateCreationUsesTheActiveExactValidatedDefinition()
    {
        var f=await Seed();await Owner("DELETE FROM permission_grant WHERE systemhaus_id=@h AND user_group_id=@g AND capability='inventory.delete'",("h",f.Actor.HouseId),("g",f.Group));
        await InTransaction(f,(db,tx)=>CompensationOperationSources.AuthorizeAsync(db,tx,f.Actor,f.Customer,f.Metadata,true,false,Ct));
    }
    [Fact]
    public async Task FirstRedoRejectsARetiredPrivateSource()
    {
        var f=await Seed();await Owner("UPDATE user_device_template SET active=false WHERE id=@id",("id",f.Template!.Value));
        await InTransaction(f,(db,tx)=>Reject(409,()=>CompensationOperationSources.AuthorizeAsync(db,tx,f.Actor,f.Customer,f.Metadata,true,false,Ct)));
    }
    [Fact]
    public async Task FirstRedoRejectsAChangedTemplatePin()
    {
        var f=await Seed();string changed=JsonSerializer.Serialize(new PrivateTemplateDefinition("rackEquipment",1,null,"[]","#445566","panel",[]),new JsonSerializerOptions(JsonSerializerDefaults.Web));
        string hash=Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(changed)));
        await Owner("UPDATE user_device_template SET definition_sha256=@hash,definition_json=@definition WHERE id=@id",("hash",hash),("definition",changed),("id",f.Template!.Value));
        await InTransaction(f,(db,tx)=>Reject(409,()=>CompensationOperationSources.AuthorizeAsync(db,tx,f.Actor,f.Customer,f.Metadata,true,false,Ct)));
    }
    [Fact]
    public async Task ConfirmedReplayOnlyNeedsVisibilityAndDoesNotLoadTheChangedDefinition()
    {
        var f=await Seed();await Owner("UPDATE user_device_template SET active=false,definition_sha256=repeat('9',64),definition_json='{}' WHERE id=@id",("id",f.Template!.Value));
        await InTransaction(f,(db,tx)=>CompensationOperationSources.AuthorizeAsync(db,tx,f.Actor,f.Customer,f.Metadata,false,true,Ct));
    }
    [Fact]
    public async Task SharedFirstRedoRequiresEditWithoutRequiringTemplatesPublish()
    {
        var f=await Seed("device.createFromSharedTemplate");await InTransaction(f,(db,tx)=>CompensationOperationSources.AuthorizeAsync(db,tx,f.Actor,f.Customer,f.Metadata,true,false,Ct));
    }
    [Fact]
    public async Task APrivateTemplateMovedToAnotherOwnerIsNotVisibleToTheOriginalActor()
    {
        var f=await Seed();Guid other=Guid.NewGuid();await Owner("""
          INSERT INTO app_user(id,systemhaus_id,username,password_hash) VALUES(@other,@h,@name,'unusable synthetic fixture');
          INSERT INTO user_device_templates(systemhaus_id,owner_id,revision) VALUES(@h,@other,0);
          UPDATE user_device_template SET owner_id=@other WHERE id=@id
          """,("other",other),("h",f.Actor.HouseId),("name","other_source_"+other.ToString("N")),("id",f.Template!.Value));
        await InTransaction(f,(db,tx)=>Reject(404,()=>CompensationOperationSources.AuthorizeAsync(db,tx,f.Actor,f.Customer,f.Metadata,false,false,Ct),"not_found"));
    }
    [Fact]
    public async Task SharedReplayAllowsAChangedPinButNeverACrossCustomerLookup()
    {
        var f=await Seed("device.createFromSharedTemplate");await Owner("UPDATE customer_device_template SET active=false,definition_sha256=repeat('9',64),definition_json='{}' WHERE id=@id",("id",f.Template!.Value));
        await InTransaction(f,(db,tx)=>CompensationOperationSources.AuthorizeAsync(db,tx,f.Actor,f.Customer,f.Metadata,false,true,Ct));
        Guid other=Guid.NewGuid();await Owner("""
          INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@other,@h,'Other synthetic customer',1);
          INSERT INTO customer_device_templates(systemhaus_id,customer_id,revision) VALUES(@h,@other,0);
          UPDATE customer_device_template SET customer_id=@other WHERE id=@id
          """,("other",other),("h",f.Actor.HouseId),("id",f.Template!.Value));
        await InTransaction(f,(db,tx)=>Reject(404,()=>CompensationOperationSources.AuthorizeAsync(db,tx,f.Actor,f.Customer,f.Metadata,false,true,Ct),"not_found"));
    }
    [Fact]
    public async Task CaptureRejectsAnUnverifiedCatalogPinFromTheArchive()
    {
        var f=await Seed("device.createFromCatalog",false);await Owner("""
          UPDATE audit_event SET after_json=jsonb_set(jsonb_set(after_json,'{data,catalogSha256}',to_jsonb(repeat('9',64))),
            '{data,device,properties,catalog,sha256}',to_jsonb(repeat('9',64))) WHERE id=@id
          """,("id",f.Metadata.OperationId));
        await InTransaction(f,(db,tx)=>Reject(409,()=>CompensationOperationSources.CaptureAsync(db,tx,f.Actor,f.Customer,f.Metadata.OperationId,Ct)));
    }
    [Fact]
    public async Task FirstRedoRequiresTheCompiledHardwarePinWhileUndoOnlyRequiresVisibility()
    {
        var f=await Seed("device.createHardware");
        // Owner-written synthetic archive pin: not an integrity acceptance claim.
        // Live hardware rows are sealed; do not disable their triggers to test it.
        await Owner("""
          UPDATE inventory_compensation_operation_source SET definition_sha256=repeat('9',64) WHERE original_operation_id=@id;
          UPDATE inventory_compensation_operation_source s SET source_checksum_sha256=rc_comp_operation_source_checksum(s) WHERE original_operation_id=@id
          """,("id",f.Metadata.OperationId));
        await InTransaction(f,(db,tx)=>CompensationOperationSources.AuthorizeAsync(db,tx,f.Actor,f.Customer,f.Metadata,false,false,Ct));
        await InTransaction(f,(db,tx)=>Reject(409,()=>CompensationOperationSources.AuthorizeAsync(db,tx,f.Actor,f.Customer,f.Metadata,true,false,Ct)));
    }
    [Fact]
    public async Task SourceAuthorizationStillRejectsAnEditorTryingToUndoCreationWithoutDelete()
    {
        var f=await Seed();await Owner("DELETE FROM permission_grant WHERE systemhaus_id=@h AND user_group_id=@g AND capability='inventory.delete'",("h",f.Actor.HouseId),("g",f.Group));
        await InTransaction(f,(db,tx)=>Reject(403,()=>CompensationOperationSources.AuthorizeAsync(db,tx,f.Actor,f.Customer,f.Metadata,false,false,Ct),"forbidden"));
    }
    [Fact]
    public async Task PrivateAggregateWaitUsesTheEstablishedKeyAndRevalidatesTheSourceAfterWait()
    {
        var f=await Seed();string key=$"RackClick/private-device-templates/{f.Actor.HouseId:D}/{f.Actor.Id:D}";
        await using var owner=await Open(true);await Scalar(owner,null,"SELECT pg_advisory_lock(hashtextextended(@key,0))",("key",key));
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await InventoryInverseAuthority.AcquireAsync(db,tx,f.Actor,f.Customer,Guid.NewGuid(),Ct);Task? pending=null;
        try
        {
            pending=CompensationOperationSources.AuthorizeAsync(db,tx,f.Actor,f.Customer,f.Metadata,true,false,Ct);await using var observer=await Open();var clock=Stopwatch.StartNew();bool waited=false;
            while(clock.Elapsed<TimeSpan.FromSeconds(5))
            {
                if(pending.IsCompleted){await pending;Assert.Fail("Source lookup did not wait for the private aggregate");}
                if(await Scalar(observer,null,"SELECT EXISTS(SELECT 1 FROM pg_stat_activity WHERE pid=@pid AND wait_event_type='Lock')",("pid",db.ProcessID))is true){waited=true;break;}
                await Task.Delay(20,Ct);
            }
            Assert.True(waited);await Scalar(owner,null,"UPDATE user_device_template SET active=false WHERE id=@id",("id",f.Template!.Value));
            await Scalar(owner,null,"SELECT pg_advisory_unlock(hashtextextended(@key,0))",("key",key));await Reject(409,()=>pending);await tx.RollbackAsync(Ct);
        }
        finally
        {
            await Scalar(owner,null,"SELECT pg_advisory_unlock(hashtextextended(@key,0))",("key",key));
            if(pending is not null)try{await pending.WaitAsync(TimeSpan.FromSeconds(5),Ct);}catch(Exception){/* Cleanup only. */}
        }
    }
}
