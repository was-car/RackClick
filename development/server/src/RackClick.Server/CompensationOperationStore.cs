using Npgsql;
using NpgsqlTypes;
using RackClick.Domain;
using System.Data;

namespace RackClick.Server;

/// <summary>Small server-owned operation metadata. No session, epoch, CSRF,
/// bearer credential, before/after payload or caller-supplied capability.</summary>
public sealed record CompensationOperationMetadata(Guid SystemhausId,Guid CustomerId,Guid ActorId,Guid OperationId,Guid RequestId,
    Guid ResourceId,long BeforeRevision,long AfterRevision,string SourceCommand,string Mode,Guid OriginalOperationId,
    Guid CausalOperationId,Guid EvidenceId,string EvidenceKind,string EvidenceRootSha256,string DigestProfile,int GuardProfile,
    Guid? ConsentId,string RequestSha256)
{
    public string RequiredInverseCapability(bool redo)=>InventoryCompensationEffects.Get(SourceCommand).RequiredCapability(redo);
    public string RequiredReplayCapability=>Mode switch
    {
        "undo"=>RequiredInverseCapability(false),"redo"=>RequiredInverseCapability(true),
        "original"=>InventoryCompensationEffects.Get(SourceCommand).Kind==CompensationEffectKind.DeleteEntity
            ?Capabilities.InventoryDelete:Capabilities.InventoryEdit,
        _=>throw new DomainError(409,"compensation_operation_metadata_invalid")
    };
}

/// <summary>Caller owns authority, locks, source evidence, receipt/audit and commit.
/// Resolvers inspect bounded metadata and SQL coherence, never materialize receipt
/// JSON or historical evidence to determine a replay's required capability.</summary>
public static class CompensationOperationStore
{
    private static DomainError Invalid(int status=409)=>new(status,"compensation_operation_metadata_invalid");
    private static bool Digest(string? value,bool historical=false)=>value is{Length:64}
        &&value.All(c=>(c is >= '0' and <= '9' or >= 'a' and <= 'f')||(historical&&c is >= 'A' and <= 'F'));
    private static void Validate(CompensationOperationMetadata metadata)
    {
        if(metadata is null)throw Invalid(422);
        CompensationEffectProfile effect;
        try{effect=InventoryCompensationEffects.Get(metadata.SourceCommand);}
        catch(DomainError){throw Invalid(422);}
        bool common=metadata.SystemhausId!=Guid.Empty&&metadata.CustomerId!=Guid.Empty&&metadata.ActorId!=Guid.Empty
            &&metadata.OperationId!=Guid.Empty&&metadata.RequestId!=Guid.Empty&&metadata.ResourceId!=Guid.Empty
            &&metadata.OriginalOperationId!=Guid.Empty&&metadata.CausalOperationId!=Guid.Empty&&metadata.EvidenceId!=Guid.Empty
            &&metadata.BeforeRevision is >=1 and <long.MaxValue&&metadata.AfterRevision==metadata.BeforeRevision+1
            &&metadata.GuardProfile==2&&Digest(metadata.EvidenceRootSha256)
            &&Digest(metadata.RequestSha256,metadata.DigestProfile is "inventory-request-v1" or "inventory-request-v1-legacy-undo")
            &&effect.Kind!=CompensationEffectKind.ResolveCausal
            &&metadata.EvidenceKind==(metadata.SourceCommand=="device.editPortGroups"?"group":"journal");
        bool original=metadata.Mode=="original"&&metadata.OriginalOperationId==metadata.OperationId&&metadata.CausalOperationId==metadata.OperationId
            &&metadata.DigestProfile=="inventory-request-v1"&&metadata.ConsentId is null;
        bool inverse=(metadata.Mode is "undo" or "redo")&&metadata.OriginalOperationId!=metadata.OperationId&&metadata.CausalOperationId!=metadata.OperationId
            &&metadata.DigestProfile=="inventory-request-v2-consent"&&metadata.ConsentId is Guid consent&&consent!=Guid.Empty;
        bool legacy=metadata.Mode=="undo"&&metadata.OriginalOperationId!=metadata.OperationId&&metadata.CausalOperationId==metadata.OriginalOperationId
            &&(metadata.SourceCommand is "ports.update" or "device.editPortGroups")&&metadata.DigestProfile=="inventory-request-v1-legacy-undo"&&metadata.ConsentId is null;
        if(!common||!(original||inverse||legacy))throw Invalid(422);
    }
    private static void Active(NpgsqlConnection db,NpgsqlTransaction tx,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if(db.State!=ConnectionState.Open||!ReferenceEquals(tx.Connection,db))throw new InvalidOperationException("Active caller transaction required");
    }
    private static NpgsqlCommand Command(NpgsqlConnection db,NpgsqlTransaction tx,string sql,params(string,object)[]values)
    {var command=new NpgsqlCommand(sql,db,tx);foreach(var(name,value)in values)command.Parameters.AddWithValue(name,value);return command;}
    public static Task<CompensationOperationMetadata> PublishAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationOperationMetadata metadata,CancellationToken ct)=>Publish(db,tx,metadata,ct);
    private static async Task<CompensationOperationMetadata> Publish(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationOperationMetadata metadata,CancellationToken ct)
    {
        Active(db,tx,ct);Validate(metadata);string name="rcc_metadata_"+Guid.NewGuid().ToString("N");await tx.SaveAsync(name,ct);
        try
        {
            await using(var command=Command(db,tx,"""
              INSERT INTO public.inventory_compensation_operation_metadata(systemhaus_id,customer_id,actor_id,operation_id,request_id,resource_id,
                before_revision,after_revision,source_command,mode,original_operation_id,causal_operation_id,evidence_id,evidence_kind,
                evidence_root_sha256,digest_profile,guard_profile,consent_id,request_sha256)
              VALUES(@h,@c,@actor,@operation,@request,@resource,@before,@after,@source,@mode,@original,@causal,@evidence,@kind,@root,@profile,@guard,@consent,@digest)
              """,("h",metadata.SystemhausId),("c",metadata.CustomerId),("actor",metadata.ActorId),("operation",metadata.OperationId),
              ("request",metadata.RequestId),("resource",metadata.ResourceId),("before",metadata.BeforeRevision),("after",metadata.AfterRevision),
              ("source",metadata.SourceCommand),("mode",metadata.Mode),("original",metadata.OriginalOperationId),("causal",metadata.CausalOperationId),
              ("evidence",metadata.EvidenceId),("kind",metadata.EvidenceKind),("root",metadata.EvidenceRootSha256),("profile",metadata.DigestProfile),
              ("guard",metadata.GuardProfile),("digest",metadata.RequestSha256)))
            {
                command.Parameters.AddWithValue("consent",NpgsqlDbType.Uuid,(object?)metadata.ConsentId??DBNull.Value);
                if(await command.ExecuteNonQueryAsync(ct)!=1)throw Invalid();
            }
            var actual=await Resolve(db,tx,metadata.SystemhausId,metadata.CustomerId,metadata.ActorId,metadata.OperationId,false,ct);
            if(actual!=metadata)throw Invalid();await tx.ReleaseAsync(name,ct);return actual;
        }
        catch(Exception original)
        {
            try{await tx.RollbackAsync(name,CancellationToken.None);await tx.ReleaseAsync(name,CancellationToken.None);}
            catch(Exception cleanup){throw new AggregateException("Metadata savepoint rollback failed",original,cleanup);}
            if(original is PostgresException{SqlState:"23505" or "23514"})throw Invalid();
            throw;
        }
    }
    public static Task<CompensationOperationMetadata> ResolveOwnByOperationAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        Guid house,Guid customer,Guid actor,Guid operation,CancellationToken ct)=>Resolve(db,tx,house,customer,actor,operation,false,ct);
    public static Task<CompensationOperationMetadata> ResolveOwnByRequestAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        Guid house,Guid customer,Guid actor,Guid request,CancellationToken ct)=>Resolve(db,tx,house,customer,actor,request,true,ct);
    private static async Task<CompensationOperationMetadata> Resolve(NpgsqlConnection db,NpgsqlTransaction tx,
        Guid house,Guid customer,Guid actor,Guid key,bool byRequest,CancellationToken ct)
    {
        Active(db,tx,ct);
        if(house==Guid.Empty||customer==Guid.Empty||actor==Guid.Empty||key==Guid.Empty)throw Invalid(422);
        // The selector is a closed internal literal, never a browser identifier.
        string selector=byRequest?"m.request_id=@id":"m.operation_id=@id";
        await using var command=Command(db,tx,"""
          SELECT m.systemhaus_id,m.customer_id,m.actor_id,m.operation_id,m.request_id,m.resource_id,m.before_revision,m.after_revision,
            m.source_command,m.mode,m.original_operation_id,m.causal_operation_id,m.evidence_id,m.evidence_kind,m.evidence_root_sha256,
            m.digest_profile,m.guard_profile,m.consent_id,m.request_sha256,public.rc_comp_operation_metadata_valid(m.operation_id)
          FROM public.inventory_compensation_operation_metadata m
          WHERE m.systemhaus_id=@h AND m.customer_id=@c AND m.actor_id=@actor AND
          """+" "+selector,("h",house),("c",customer),("actor",actor),("id",key));
        await using var row=await command.ExecuteReaderAsync(ct);
        if(!await row.ReadAsync(ct))throw new DomainError(404,"not_found");
        if(!row.GetBoolean(19))throw Invalid();
        var result=new CompensationOperationMetadata(row.GetGuid(0),row.GetGuid(1),row.GetGuid(2),row.GetGuid(3),row.GetGuid(4),row.GetGuid(5),
            row.GetInt64(6),row.GetInt64(7),row.GetString(8),row.GetString(9),row.GetGuid(10),row.GetGuid(11),row.GetGuid(12),row.GetString(13),
            row.GetString(14),row.GetString(15),row.GetInt32(16),row.IsDBNull(17)?null:row.GetGuid(17),row.GetString(18));
        try{Validate(result);}catch(DomainError){throw Invalid();}return result;
    }
}
