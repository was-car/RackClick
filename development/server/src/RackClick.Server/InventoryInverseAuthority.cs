using Npgsql;
using RackClick.Domain;
using System.Data;

namespace RackClick.Server;

/// <summary>Shared inverse authority protocol, not a mutation or bearer grant.
/// Reuses PostgresStore session/current-capability checks, operation lock and the
/// MfaMaintenanceAdmission two-int key81726202/database. PG17 advisory transaction
/// shared admission coordinates with existing session-level exclusive maintenance.
/// https://www.postgresql.org/docs/17/explicit-locking.html
/// Caller owns the transaction, source-specific authorization, evidence, causal
/// fence and commit. Reuse the effect/replay check immediately before commit.</summary>
public static class InventoryInverseAuthority
{
    private static void Active(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if(db.State!=ConnectionState.Open||!ReferenceEquals(tx.Connection,db))throw new InvalidOperationException("Active caller transaction required");
        // A snapshot captured before the house wait must not retain revoked
        // permissions. All three entries require the protocol's ReadCommitted.
        if(tx.IsolationLevel!=IsolationLevel.ReadCommitted)throw new InvalidOperationException("ReadCommitted inverse transaction required");
        if(actor is null||actor.Id==Guid.Empty||actor.HouseId==Guid.Empty||customer==Guid.Empty)throw new DomainError(422,"inventory_inverse_authority_invalid");
    }
    private static NpgsqlCommand Command(NpgsqlConnection db,NpgsqlTransaction tx,string sql,params(string,object)[]values)
    {var command=new NpgsqlCommand(sql,db,tx);foreach(var(name,value)in values)command.Parameters.AddWithValue(name,value);return command;}
    private static async Task RequireRead(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,CancellationToken ct)
    {
        // SessionTokenHash is the authenticated literal, including the uppercase
        // representation of Secrets.Digest. Never case-fold a session identity.
        await PostgresStore.RequireCurrentSession(db,tx,actor,ct);
        if(!await PostgresStore.Can(db,tx,actor,customer,Capabilities.InventoryRead,ct))throw new DomainError(404,"not_found");
    }
    public static async Task<long> AcquireAsync(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,
        Guid request,CancellationToken ct)
    {
        Active(db,tx,actor,customer,ct);if(request==Guid.Empty)throw new DomainError(422,"request_id_invalid");
        // Same two-int key/namespace as MfaMaintenanceAdmission. A transaction-
        // level shared lock cannot leak into the pool after commit or rollback.
        await using(var admission=Command(db,tx,"SELECT pg_catalog.pg_try_advisory_xact_lock_shared(81726202,pg_catalog.hashtext(pg_catalog.current_database()))"))
            if(await admission.ExecuteScalarAsync(ct)is not true)throw new DomainError(503,"inventory_maintenance_busy");
        await PostgresStore.LockOperation(db,tx,actor,request,ct);
        await using(var house=Command(db,tx,"SELECT id FROM public.systemhaus WHERE id=@house FOR SHARE",("house",actor.HouseId)))
            if(await house.ExecuteScalarAsync(ct)is not Guid)throw new DomainError(404,"not_found");
        long revision;
        await using(var scope=Command(db,tx,"SELECT revision FROM public.customer WHERE systemhaus_id=@house AND id=@customer FOR UPDATE",("house",actor.HouseId),("customer",customer)))
            revision=await scope.ExecuteScalarAsync(ct)is long value?value:throw new DomainError(404,"not_found");
        await RequireRead(db,tx,actor,customer,ct);return revision;
    }
    public static async Task RequireEffectAsync(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,
        string sourceCommand,bool redo,CancellationToken ct)
    {
        Active(db,tx,actor,customer,ct);await RequireRead(db,tx,actor,customer,ct);
        string required=InventoryCompensationEffects.Get(sourceCommand).RequiredCapability(redo);
        if(!await PostgresStore.Can(db,tx,actor,customer,required,ct))throw new DomainError(403,"forbidden");
        // Permissions were checked under the retained house SHARE; check the
        // session clock again after permission queries and all preceding waits.
        await PostgresStore.RequireCurrentSession(db,tx,actor,ct);
    }
    public static async Task RequireReplayAsync(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,
        CompensationOperationMetadata metadata,CancellationToken ct)
    {
        Active(db,tx,actor,customer,ct);await RequireRead(db,tx,actor,customer,ct);
        if(metadata is null)throw new DomainError(422,"compensation_operation_metadata_invalid");
        if(metadata.SystemhausId!=actor.HouseId||metadata.CustomerId!=customer||metadata.ActorId!=actor.Id)throw new DomainError(404,"not_found");
        if(metadata.GuardProfile!=2)throw new DomainError(409,"compensation_operation_metadata_invalid");
        if(InventoryCompensationEffects.Get(metadata.SourceCommand).Kind==CompensationEffectKind.ResolveCausal)
            throw new DomainError(409,"compensation_effect_unresolved");
        // The resolver already proved immutable metadata. Its stored mode chooses
        // the replay capability; replay does not apply the inverse again.
        if(!await PostgresStore.Can(db,tx,actor,customer,metadata.RequiredReplayCapability,ct))throw new DomainError(403,"forbidden");
        await PostgresStore.RequireCurrentSession(db,tx,actor,ct);
    }
}
