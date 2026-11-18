using Npgsql;
using NpgsqlTypes;
using RackClick.Domain;
using System.Data;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RackClick.Server;

public sealed record CompensationOperationSource(Guid OriginalOperationId,Guid SystemhausId,Guid CustomerId,Guid ActorId,
    Guid ResourceId,string SourceCommand,string Kind,string? Key,string? Version,string DefinitionSha256,string? Language,
    Guid? TemplateId,Guid? OwnerId,int? DefinitionVersion);

/// <summary>Compact historical source references, not an authorization grant.
/// Caller owns RC house/customer/session order, source metadata, evidence, fence
/// and commit. Replay/Undo require visibility; only a first creation/Redo requires
/// an active exact definition. No audit blob or definition is loaded for replay.</summary>
public static class CompensationOperationSources
{
    private static DomainError Invalid()=>new(409,"compensation_source_invalid");
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,PropertyNameCaseInsensitive=false};
    private sealed record Projection(string Kind,string? Key,string? Version,string? DefinitionSha256,string? Language,Guid? TemplateId,Guid? OwnerId,int? DefinitionVersion);
    private static string? Kind(string command)=>command switch
    {"device.createFromCatalog"=>"catalog","device.createFromPrivateTemplate"=>"private","device.createFromSharedTemplate"=>"shared",
        "device.createHardware"or"rack.createHardware"=>"hardware",_=>null};
    private static bool Hash(string? value)=>value is{Length:64}&&value.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f');
    private static void Active(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if(db.State!=ConnectionState.Open||!ReferenceEquals(tx.Connection,db)||tx.IsolationLevel!=IsolationLevel.ReadCommitted)
            throw new InvalidOperationException("Active ReadCommitted caller transaction required");
        if(actor is null||actor.Id==Guid.Empty||actor.HouseId==Guid.Empty||customer==Guid.Empty)throw Invalid();
    }
    private static void Own(Actor actor,Guid customer,CompensationOperationMetadata metadata)
    {
        if(metadata is null)throw Invalid();
        if(metadata.SystemhausId!=actor.HouseId||metadata.CustomerId!=customer||metadata.ActorId!=actor.Id)throw new DomainError(404,"not_found");
    }
    private static NpgsqlCommand Command(NpgsqlConnection db,NpgsqlTransaction tx,string sql,params(string,object)[]values)
    {var command=new NpgsqlCommand(sql,db,tx);foreach(var(name,value)in values)command.Parameters.AddWithValue(name,value);return command;}
    private static void Validate(CompensationOperationSource value)
    {
        if(value.Kind!=Kind(value.SourceCommand)||!Hash(value.DefinitionSha256))throw Invalid();
        bool named=value.Key is{Length:>=1 and <=128}&&value.Version is{Length:>=1 and <=128};
        bool plain=value.TemplateId is null&&value.OwnerId is null&&value.DefinitionVersion is null;
        bool template=value.Key is null&&value.Version is null&&value.Language is null&&value.TemplateId is Guid id&&id!=Guid.Empty&&value.DefinitionVersion==1;
        if(!(value.Kind switch
        {
            "catalog"=>named&&plain&&(value.Language is "en"or"de"or"es"),
            "hardware"=>named&&plain&&value.Language is null,
            "private"=>template&&value.OwnerId==value.ActorId,
            "shared"=>template&&value.OwnerId is null,
            _=>false
        }))throw Invalid();
    }
    private static async Task<CompensationOperationMetadata> Original(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,
        CompensationOperationMetadata metadata,CancellationToken ct)
    {
        Own(actor,customer,metadata);
        var actual=await CompensationOperationStore.ResolveOwnByOperationAsync(db,tx,actor.HouseId,customer,actor.Id,metadata.OperationId,ct);
        if(actual!=metadata)throw Invalid();
        var original=actual.Mode=="original"?actual:await CompensationOperationStore.ResolveOwnByOperationAsync(db,tx,actor.HouseId,customer,actor.Id,actual.OriginalOperationId,ct);
        if(original.Mode!="original"||original.SourceCommand!=actual.SourceCommand)throw Invalid();return original;
    }
    public static Task<CompensationOperationSource?> CaptureAsync(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,
        Guid customer,Guid originalOperation,CancellationToken ct)=>Capture(db,tx,actor,customer,originalOperation,ct);
    private static async Task<CompensationOperationSource?> Capture(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,
        Guid customer,Guid originalOperation,CancellationToken ct)
    {
        Active(db,tx,actor,customer,ct);
        var metadata=await CompensationOperationStore.ResolveOwnByOperationAsync(db,tx,actor.HouseId,customer,actor.Id,originalOperation,ct);
        if(metadata.Mode!="original")throw Invalid();await InventoryInverseAuthority.RequireReplayAsync(db,tx,actor,customer,metadata,ct);
        if(Kind(metadata.SourceCommand)is null)return null;
        string savepoint="rcc_source_"+Guid.NewGuid().ToString("N");await tx.SaveAsync(savepoint,ct);
        try
        {
            Projection projection;
            await using(var command=Command(db,tx,"""
              WITH projection AS MATERIALIZED(SELECT public.rc_comp_operation_source_projection(@id)AS p)
              SELECT CASE WHEN p IS NOT NULL AND octet_length(p::text)<=4096 THEN p::text ELSE NULL END FROM projection
              """,("id",originalOperation)))
            {
                if(await command.ExecuteScalarAsync(ct)is not string json)throw Invalid();
                try{projection=JsonSerializer.Deserialize<Projection>(json,Json)??throw Invalid();}
                catch(JsonException){throw Invalid();}
            }
            string hash=projection.DefinitionSha256??"";
            if(projection.Kind=="hardware")
            {
                var compiled=InventoryHardwareProfiles.Find(projection.Key,projection.Version)??throw new DomainError(409,"compensation_source_unavailable");
                hash=compiled.DefinitionSha256;
            }
            var value=new CompensationOperationSource(metadata.OperationId,metadata.SystemhausId,metadata.CustomerId,metadata.ActorId,metadata.ResourceId,
                metadata.SourceCommand,projection.Kind,projection.Key,projection.Version,hash,projection.Language,projection.TemplateId,projection.OwnerId,projection.DefinitionVersion);
            Validate(value);await Creation(db,tx,actor,customer,value,ct);
            await using(var insert=Command(db,tx,"""
              INSERT INTO public.inventory_compensation_operation_source(original_operation_id,systemhaus_id,customer_id,actor_id,resource_id,
                source_command,kind,source_key,source_version,definition_sha256,language,template_id,owner_id,definition_version)
              VALUES(@op,@h,@c,@actor,@resource,@command,@kind,@key,@version,@sha,@language,@template,@owner,@definitionVersion)
              """,("op",value.OriginalOperationId),("h",value.SystemhausId),("c",value.CustomerId),("actor",value.ActorId),
              ("resource",value.ResourceId),("command",value.SourceCommand),("kind",value.Kind),("sha",value.DefinitionSha256)))
            {
                Nullable(insert,"key",NpgsqlDbType.Text,value.Key);Nullable(insert,"version",NpgsqlDbType.Text,value.Version);
                Nullable(insert,"language",NpgsqlDbType.Text,value.Language);Nullable(insert,"template",NpgsqlDbType.Uuid,value.TemplateId);
                Nullable(insert,"owner",NpgsqlDbType.Uuid,value.OwnerId);Nullable(insert,"definitionVersion",NpgsqlDbType.Integer,value.DefinitionVersion);
                if(await insert.ExecuteNonQueryAsync(ct)!=1)throw Invalid();
            }
            var actual=await ReadOwnAsync(db,tx,actor,customer,metadata,ct);if(actual!=value)throw Invalid();
            await InventoryInverseAuthority.RequireReplayAsync(db,tx,actor,customer,metadata,ct);
            await tx.ReleaseAsync(savepoint,ct);return actual;
        }
        catch(Exception original)
        {
            try{await tx.RollbackAsync(savepoint,CancellationToken.None);await tx.ReleaseAsync(savepoint,CancellationToken.None);}
            catch(Exception cleanup){throw new AggregateException("Source savepoint rollback failed",original,cleanup);}
            if(original is PostgresException{SqlState:"23505"or"23514"})throw Invalid();throw;
        }
    }
    private static void Nullable(NpgsqlCommand command,string name,NpgsqlDbType type,object? value)=>command.Parameters.AddWithValue(name,type,value??DBNull.Value);
    public static Task<CompensationOperationSource?> ReadOwnAsync(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,
        Guid customer,CompensationOperationMetadata metadata,CancellationToken ct)=>Read(db,tx,actor,customer,metadata,ct);
    private static async Task<CompensationOperationSource?> Read(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,
        Guid customer,CompensationOperationMetadata metadata,CancellationToken ct)
    {
        Active(db,tx,actor,customer,ct);var original=await Original(db,tx,actor,customer,metadata,ct);
        if(Kind(original.SourceCommand)is null)return null;
        await using var command=Command(db,tx,"""
          SELECT s.original_operation_id,s.systemhaus_id,s.customer_id,s.actor_id,s.resource_id,s.source_command,s.kind,s.source_key,
            s.source_version,s.definition_sha256,s.language,s.template_id,s.owner_id,s.definition_version,public.rc_comp_operation_source_valid(s.original_operation_id)
          FROM public.inventory_compensation_operation_source s
          WHERE s.original_operation_id=@id AND s.systemhaus_id=@h AND s.customer_id=@c AND s.actor_id=@actor
          """,("id",original.OperationId),("h",actor.HouseId),("c",customer),("actor",actor.Id));
        await using var row=await command.ExecuteReaderAsync(ct);
        if(!await row.ReadAsync(ct))throw new DomainError(409,"compensation_source_missing");
        if(!row.GetBoolean(14))throw Invalid();
        var result=new CompensationOperationSource(row.GetGuid(0),row.GetGuid(1),row.GetGuid(2),row.GetGuid(3),row.GetGuid(4),row.GetString(5),row.GetString(6),
            row.IsDBNull(7)?null:row.GetString(7),row.IsDBNull(8)?null:row.GetString(8),row.GetString(9),row.IsDBNull(10)?null:row.GetString(10),
            row.IsDBNull(11)?null:row.GetGuid(11),row.IsDBNull(12)?null:row.GetGuid(12),row.IsDBNull(13)?null:row.GetInt32(13));
        Validate(result);return result; // No current preset/profile or definition lookup on this historical path.
    }
    public static Task AuthorizeAsync(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,
        CompensationOperationMetadata metadata,bool redo,bool replay,CancellationToken ct)
        =>AuthorizeCore(db,tx,actor,customer,metadata,redo,replay,false,ct);
    public static Task AuthorizeCancellationAsync(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,
        CompensationOperationMetadata metadata,bool redo,CancellationToken ct)
        =>AuthorizeCore(db,tx,actor,customer,metadata,redo,false,true,ct);
    private static async Task AuthorizeCore(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,
        CompensationOperationMetadata metadata,bool redo,bool replay,bool cancellation,CancellationToken ct)
    {
        Active(db,tx,actor,customer,ct);Own(actor,customer,metadata);
        await Authority(db,tx,actor,customer,metadata,redo,replay,ct);
        var reference=await ReadOwnAsync(db,tx,actor,customer,metadata,ct);
        if(reference is not null)
        {
            if(reference.Kind=="private")await PrivateDeviceTemplates.LockAggregate(db,tx,actor,true,ct);
            else if(reference.Kind=="shared")
            {
                await using var aggregate=Command(db,tx,"SELECT pg_advisory_xact_lock_shared(hashtextextended(@key,0))",("key",$"RackClick/customer-device-templates/{actor.HouseId:D}/{customer:D}"));
                await aggregate.ExecuteNonQueryAsync(ct);
            }
            // All five sources create an entity. Undo removes only the proven
            // created rows; replay returns an existing receipt. Neither needs a
            // live active/latest definition, or an additional edit/publish grant.
            if(replay||!redo||cancellation)await Visibility(db,tx,actor,customer,reference,ct);
            else await Creation(db,tx,actor,customer,reference,ct);
        }
        await Authority(db,tx,actor,customer,metadata,redo,replay,ct);
    }
    private static Task Authority(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,CompensationOperationMetadata metadata,bool redo,bool replay,CancellationToken ct)
        =>replay?InventoryInverseAuthority.RequireReplayAsync(db,tx,actor,customer,metadata,ct)
            :InventoryInverseAuthority.RequireEffectAsync(db,tx,actor,customer,metadata.SourceCommand,redo,ct);
    private static async Task Visibility(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,CompensationOperationSource value,CancellationToken ct)
    {
        if(value.Kind is "catalog"or"hardware")return; // Public source visibility is current inventory.read, already checked.
        string sql=value.Kind=="private"
            ?"SELECT EXISTS(SELECT 1 FROM user_device_template WHERE systemhaus_id=@h AND owner_id=@scope AND id=@id)"
            :"SELECT EXISTS(SELECT 1 FROM customer_device_template WHERE systemhaus_id=@h AND customer_id=@scope AND id=@id)";
        await using var query=Command(db,tx,sql,("h",actor.HouseId),("scope",value.Kind=="private"?actor.Id:customer),("id",value.TemplateId!.Value));
        if(await query.ExecuteScalarAsync(ct)is not true)throw new DomainError(404,"not_found");
    }
    private static async Task Creation(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,CompensationOperationSource value,CancellationToken ct)
    {
        switch(value.Kind)
        {
            case "catalog":
                try{_ =InventoryRc9Catalog.Preset(value.Key!,value.Version!,value.DefinitionSha256,value.Language!);}
                catch(DomainError error)when(error.Status==422){throw Invalid();}
                break;
            case "private":
                _ =await PrivateDeviceTemplates.ForCreation(db,tx,actor,customer,value.TemplateId!.Value,value.DefinitionVersion!.Value,value.DefinitionSha256,ct);break;
            case "shared":
                _ =await SharedDeviceTemplates.ForCreation(db,tx,actor,customer,value.TemplateId!.Value,value.DefinitionVersion!.Value,value.DefinitionSha256,ct);break;
            case "hardware":
                var profile=InventoryHardwareProfiles.Find(value.Key,value.Version)??throw new DomainError(409,"compensation_source_unavailable");
                if((value.SourceCommand=="rack.createHardware")!=(profile.Kind=="rackContainer"))throw Invalid();
                await InventoryStore.ValidateCompensationSourceHardwareAsync(db,tx,value.Key!,value.Version!,value.DefinitionSha256,ct);break;
            default:throw Invalid();
        }
    }
}

public sealed partial class InventoryStore
{
    internal static async Task ValidateCompensationSourceHardwareAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        string key,string revision,string sha256,CancellationToken ct)
    {
        var compiled=InventoryHardwareProfiles.Find(key,revision)??throw new DomainError(409,"compensation_source_unavailable");
        if(compiled.DefinitionSha256!=sha256)throw new DomainError(409,"compensation_source_changed");
        _ =await ReadHardwareDefinition(db,tx,compiled,ct);
    }
}
