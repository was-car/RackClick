using Npgsql;
using NpgsqlTypes;
using RackClick.Domain;
using System.Data;

namespace RackClick.Server;

/// <summary>Trusted caller-resolved context. Not an HTTP DTO or an authorization grant.
/// Session binding and epoch are internal and must not be copied into the journal.</summary>
public sealed record CompensationConsentContext(Guid SystemhausId,Guid CustomerId,Guid ActorId,Guid ResourceId,
    Guid OriginalOperationId,Guid CausalOperationId,Guid Epoch,string SessionBindingSha256,string Direction,
    long ExpectedRevision,Guid EvidenceId,string EvidenceRootSha256,string CandidateSha256,string ImpactSha256,string ReservedStateSha256);
public sealed record CompensationConsentPreview(Guid PreviewId,DateTime IssuedAtUtc,DateTime ExpiresAtUtc,IReadOnlyList<Guid> ReservedPortIds);
public sealed record CompensationConsentAcknowledgement(Guid PreviewId,long ExpectedRevision,bool AcknowledgedImpact,
    IReadOnlyCollection<Guid> ReservedPortIds,bool AcknowledgedReserved);
public sealed record CompensationConsentIssued(Guid ConsentId,Guid PreviewId,DateTime ExpiresAtUtc);

/// <summary>Consent persistence only. Caller supplies the authorized candidate, owns locks,
/// inventory mutation, receipt/audit, replay, precommit revalidation and commit.</summary>
public static partial class CompensationConsentStore
{
    public const int MaximumReservedPorts=9216;
    private static DomainError Invalid()=>new(422,"compensation_consent_invalid");
    private static DomainError Stale()=>new(409,"compensation_consent_stale_or_used");
    private static void Require(bool value){if(!value)throw Invalid();}
    private static bool Digest(string? value)=>value is{Length:64}&&value.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f');
    private static void Validate(CompensationConsentContext context)
    {
        if(context is null)throw Invalid();
        Require(context.SystemhausId!=Guid.Empty&&context.CustomerId!=Guid.Empty&&context.ActorId!=Guid.Empty
            &&context.ResourceId!=Guid.Empty&&context.OriginalOperationId!=Guid.Empty&&context.CausalOperationId!=Guid.Empty
            &&context.Epoch!=Guid.Empty&&context.EvidenceId!=Guid.Empty&&context.ExpectedRevision is >=1 and <long.MaxValue
            &&(context.Direction is "undoV2" or "redoV2")&&Digest(context.SessionBindingSha256)&&Digest(context.EvidenceRootSha256)
            &&Digest(context.CandidateSha256)&&Digest(context.ImpactSha256)&&Digest(context.ReservedStateSha256));
    }
    private static Guid[] Reserved(IReadOnlyCollection<Guid> values)
    {
        if(values is null)throw Invalid();
        Require(values.Count is >=0 and <=MaximumReservedPorts);
        var copy=new HashSet<Guid>();
        foreach(var id in values)
        {Require(id!=Guid.Empty&&copy.Count<MaximumReservedPorts&&copy.Add(id));}
        Require(copy.Count==values.Count);
        return copy.OrderBy(id=>id.ToString("D"),StringComparer.Ordinal).ToArray();
    }
    private static NpgsqlCommand Command(NpgsqlConnection db,NpgsqlTransaction tx,string sql,params(string,object)[]values)
    {
        var command=new NpgsqlCommand(sql,db,tx);foreach(var (name,value)in values)command.Parameters.AddWithValue(name,value);return command;
    }
    private static void Scope(NpgsqlCommand command,CompensationConsentContext context)
    {
        command.Parameters.AddWithValue("h",context.SystemhausId);command.Parameters.AddWithValue("c",context.CustomerId);
        command.Parameters.AddWithValue("actor",context.ActorId);command.Parameters.AddWithValue("session",context.SessionBindingSha256);
        command.Parameters.AddWithValue("epoch",context.Epoch);
    }
    private static void Expected(NpgsqlCommand command,CompensationConsentContext context)
    {
        command.Parameters.AddWithValue("resource",context.ResourceId);command.Parameters.AddWithValue("original",context.OriginalOperationId);
        command.Parameters.AddWithValue("causal",context.CausalOperationId);command.Parameters.AddWithValue("direction",context.Direction);
        command.Parameters.AddWithValue("revision",context.ExpectedRevision);command.Parameters.AddWithValue("evidence",context.EvidenceId);
        command.Parameters.AddWithValue("root",context.EvidenceRootSha256);command.Parameters.AddWithValue("candidate",context.CandidateSha256);
        command.Parameters.AddWithValue("impact",context.ImpactSha256);command.Parameters.AddWithValue("reserved",context.ReservedStateSha256);
    }
    private const string ContextMatches="""
      p.resource_id=@resource AND p.original_operation_id=@original AND p.causal_operation_id=@causal
       AND p.direction=@direction AND p.expected_revision=@revision AND p.evidence_id=@evidence
       AND p.evidence_root_sha256=@root AND p.candidate_sha256=@candidate AND p.impact_sha256=@impact
       AND p.reserved_state_sha256=@reserved
      """;
    private static async Task<T> Savepoint<T>(NpgsqlConnection db,NpgsqlTransaction tx,CompensationConsentContext context,
        CancellationToken ct,Func<Task<T>> action)
    {
        ct.ThrowIfCancellationRequested();Validate(context);
        if(db.State!=ConnectionState.Open||!ReferenceEquals(tx.Connection,db))throw new InvalidOperationException("Active caller transaction required");
        string name="rcc_consent_"+Guid.NewGuid().ToString("N");await tx.SaveAsync(name,ct);
        try{var result=await action();await tx.ReleaseAsync(name,ct);return result;}
        catch(Exception original)
        {
            try{await tx.RollbackAsync(name,CancellationToken.None);await tx.ReleaseAsync(name,CancellationToken.None);}
            catch(Exception cleanup){throw new AggregateException("Consent savepoint rollback failed",original,cleanup);}
            if(original is PostgresException{SqlState:"23505" or "23514"})throw Stale();
            throw;
        }
    }
    private static async Task Lock(NpgsqlConnection db,NpgsqlTransaction tx,CompensationConsentContext context,string kind,Guid id,CancellationToken ct)
    {
        await using var command=Command(db,tx,"SELECT public.rc_comp_consent_lock(@kind,@id,@h,@c,@actor,@session,@epoch)",("kind",kind),("id",id));Scope(command,context);
        if(await command.ExecuteScalarAsync(ct)is not true)throw new DomainError(404,"not_found");
    }
    private const string GroupProfile="group-array-v2";
    private sealed record PreviewState(DateTime Issued,DateTime Expires,Guid[] Reserved,string Profile,long Count);
    private static async Task<PreviewState> Preview(NpgsqlConnection db,NpgsqlTransaction tx,CompensationConsentContext context,Guid id,CancellationToken ct)
    {
        await Lock(db,tx,context,"preview",id,ct);
        await using var command=Command(db,tx,"SELECT "+ContextMatches+"""
          ,clock_timestamp()<p.expires_at,p.issued_at,p.expires_at,p.reserved_port_ids,p.reserved_profile,p.reserved_count
          FROM public.inventory_compensation_preview p WHERE p.preview_id=@id AND p.systemhaus_id=@h
            AND p.customer_id=@c AND p.actor_id=@actor AND p.session_binding_sha256=@session AND p.epoch=@epoch
          """,("id",id));Scope(command,context);Expected(command,context);
        await using var row=await command.ExecuteReaderAsync(ct);
        if(!await row.ReadAsync(ct))throw new DomainError(404,"not_found");
        if(!row.GetBoolean(0)||!row.GetBoolean(1))throw Stale();
        return new(row.GetDateTime(2),row.GetDateTime(3),row.GetFieldValue<Guid[]>(4),row.GetString(5),row.GetInt64(6));
    }
    private static async Task Consent(NpgsqlConnection db,NpgsqlTransaction tx,CompensationConsentContext context,Guid id,CancellationToken ct)
    {
        await Lock(db,tx,context,"consent",id,ct);
        // The separate statement samples clock_timestamp after the lock completed.
        // No transaction-start now(), browser clock, or pre-lock timestamp is used.
        await using var command=Command(db,tx,"SELECT "+ContextMatches+"""
          ,clock_timestamp()<c.expires_at,c.expires_at=p.expires_at,public.rc_comp_consent_reservations_valid(c.consent_id)
          FROM public.inventory_compensation_consent c JOIN public.inventory_compensation_preview p ON p.preview_id=c.preview_id
          WHERE c.consent_id=@id AND c.systemhaus_id=@h AND c.customer_id=@c AND c.actor_id=@actor
            AND c.session_binding_sha256=@session AND c.epoch=@epoch
            AND p.systemhaus_id=c.systemhaus_id AND p.customer_id=c.customer_id AND p.actor_id=c.actor_id
            AND p.session_binding_sha256=c.session_binding_sha256 AND p.epoch=c.epoch
          """,("id",id));Scope(command,context);Expected(command,context);
        await using var row=await command.ExecuteReaderAsync(ct);
        if(!await row.ReadAsync(ct))throw new DomainError(404,"not_found");
        if(!row.GetBoolean(0)||!row.GetBoolean(1)||!row.GetBoolean(2)||!row.GetBoolean(3))throw Stale();
        await row.DisposeAsync();
        // Native validation can itself wait for the set-sealing advisory lock.
        // Sample the database clock again after all such work has completed.
        await using var clock=Command(db,tx,"SELECT clock_timestamp()<expires_at FROM public.inventory_compensation_consent WHERE consent_id=@id",("id",id));
        if(await clock.ExecuteScalarAsync(ct)is not true)throw Stale();
    }
    public static Task<CompensationConsentPreview> IssuePreviewAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationConsentContext context,IReadOnlyCollection<Guid> reservedPortIds,CancellationToken ct)=>Savepoint(db,tx,context,ct,async()=>
    {
        Guid[] reserved=Reserved(reservedPortIds);Guid id=Guid.NewGuid();
        var stamp=await IssueHeader(db,tx,context,id,GroupProfile,reserved.LongLength,reserved,ct);
        return new CompensationConsentPreview(id,stamp.Issued,stamp.Expires,Array.AsReadOnly(reserved));
    });
    private static async Task<(DateTime Issued,DateTime Expires)> IssueHeader(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationConsentContext context,Guid id,string profile,long count,Guid[] reserved,CancellationToken ct)
    {
        await using var command=Command(db,tx,"""
          WITH issued AS MATERIALIZED(SELECT clock_timestamp()AS value)
          INSERT INTO public.inventory_compensation_preview(preview_id,systemhaus_id,customer_id,actor_id,resource_id,
            original_operation_id,causal_operation_id,epoch,session_binding_sha256,direction,expected_revision,evidence_id,
            evidence_root_sha256,candidate_sha256,impact_sha256,reserved_state_sha256,reserved_profile,reserved_count,reserved_port_ids,issued_at,expires_at)
          SELECT @id,@h,@c,@actor,@resource,@original,@causal,@epoch,@session,@direction,@revision,@evidence,@root,@candidate,
            @impact,@reserved,@profile,@count,@ports,value,value+interval '300 seconds' FROM issued RETURNING issued_at,expires_at
          """,("id",id),("profile",profile),("count",count));Scope(command,context);Expected(command,context);
        command.Parameters.AddWithValue("ports",NpgsqlDbType.Array|NpgsqlDbType.Uuid,reserved);
        await using var row=await command.ExecuteReaderAsync(ct);
        if(!await row.ReadAsync(ct))throw Stale();
        return(row.GetDateTime(0),row.GetDateTime(1));
    }
    public static Task<CompensationConsentIssued> AcknowledgeAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationConsentContext context,CompensationConsentAcknowledgement acknowledgement,CancellationToken ct)=>Savepoint(db,tx,context,ct,async()=>
    {
        if(acknowledgement is null)throw Invalid();
        Require(acknowledgement.PreviewId!=Guid.Empty&&acknowledgement.AcknowledgedImpact);
        Guid[] reserved=Reserved(acknowledgement.ReservedPortIds);
        Require(acknowledgement.AcknowledgedReserved==(reserved.Length!=0));
        if(acknowledgement.ExpectedRevision!=context.ExpectedRevision)throw Stale();
        var preview=await Preview(db,tx,context,acknowledgement.PreviewId,ct);
        Require(preview.Profile==GroupProfile);
        Require(preview.Reserved.SequenceEqual(reserved));Guid consent=Guid.NewGuid();
        return await AcknowledgeHeader(db,tx,acknowledgement.PreviewId,consent,reserved,ct);
    });
    private static async Task<CompensationConsentIssued> AcknowledgeHeader(NpgsqlConnection db,NpgsqlTransaction tx,
        Guid preview,Guid consent,Guid[] reserved,CancellationToken ct)
    {
        await using var command=Command(db,tx,"""
          INSERT INTO public.inventory_compensation_consent(consent_id,preview_id,systemhaus_id,customer_id,actor_id,epoch,
            session_binding_sha256,reserved_profile,reserved_count,acknowledged_impact,acknowledged_reserved,acknowledged_reserved_port_ids,acknowledged_at,expires_at)
          SELECT @id,preview_id,systemhaus_id,customer_id,actor_id,epoch,session_binding_sha256,reserved_profile,reserved_count,true,reserved_count>0,@ports,clock_timestamp(),expires_at
          FROM public.inventory_compensation_preview WHERE preview_id=@preview RETURNING expires_at
          """,("id",consent),("preview",preview));
        command.Parameters.AddWithValue("ports",NpgsqlDbType.Array|NpgsqlDbType.Uuid,reserved);
        return await command.ExecuteScalarAsync(ct)is DateTime expires
            ?new CompensationConsentIssued(consent,preview,expires):throw Stale();
    }
    public static Task ConsumeAsync(NpgsqlConnection db,NpgsqlTransaction tx,CompensationConsentContext context,
        Guid consentId,Guid requestId,Guid operationId,string requestSha256,CancellationToken ct)=>Savepoint(db,tx,context,ct,async()=>
    {
        Require(consentId!=Guid.Empty&&requestId!=Guid.Empty&&operationId!=Guid.Empty&&Digest(requestSha256));
        await Consent(db,tx,context,consentId,ct);
        await using(var existing=Command(db,tx,"SELECT EXISTS(SELECT 1 FROM public.inventory_compensation_consent_use WHERE consent_id=@id)",("id",consentId)))
            if(await existing.ExecuteScalarAsync(ct)is true)throw Stale();
        await using var insert=Command(db,tx,"""
          INSERT INTO public.inventory_compensation_consent_use(consent_id,systemhaus_id,customer_id,actor_id,request_id,operation_id,request_sha256)
          VALUES(@id,@h,@c,@actor,@request,@operation,@digest)
          """,("id",consentId),("h",context.SystemhausId),("c",context.CustomerId),("actor",context.ActorId),
          ("request",requestId),("operation",operationId),("digest",requestSha256));
        if(await insert.ExecuteNonQueryAsync(ct)!=1)throw Stale();return true;
    });
    public static Task ValidateBeforeCommitAsync(NpgsqlConnection db,NpgsqlTransaction tx,CompensationConsentContext context,
        Guid consentId,Guid requestId,Guid operationId,CancellationToken ct)=>Savepoint(db,tx,context,ct,async()=>
    {
        Require(consentId!=Guid.Empty&&requestId!=Guid.Empty&&operationId!=Guid.Empty);
        await Consent(db,tx,context,consentId,ct);
        await using var query=Command(db,tx,"""
          SELECT EXISTS(SELECT 1 FROM public.inventory_compensation_consent_use
            WHERE consent_id=@id AND systemhaus_id=@h AND customer_id=@c AND actor_id=@actor AND request_id=@request AND operation_id=@operation)
          """,("id",consentId),("h",context.SystemhausId),("c",context.CustomerId),("actor",context.ActorId),("request",requestId),("operation",operationId));
        if(await query.ExecuteScalarAsync(ct)is not true)throw Stale();return true;
    });
}
