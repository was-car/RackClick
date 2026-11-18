using Npgsql;
using RackClick.Domain;
using System.Data;
using System.Globalization;

namespace RackClick.Server;

public sealed partial class InventoryStore
{
    // Research: reuse the approved v1 ports/group SQL adapters, metadata store,
    // authority protocol and PG17 JSONB/transaction constraints. No dependency,
    // historical rewrite, browser evidence or exception-driven downgrade.
    // https://www.postgresql.org/docs/17/functions-json.html
    // https://www.postgresql.org/docs/17/tutorial-transactions.html
    // Parent observed RED17 at this seam and one independently diagnosed test
    // fixture error (added group port label must have AddPort's empty default).
    private sealed record LegacyInverseHeader(Guid Operation,Guid Request,Guid Resource,string Action,
        long BeforeRevision,long AfterRevision,string RequestHash,Guid? CompensatedOriginal,string? CompensationKind);
    private static DomainError LegacyInverseInvalid()=>new(422,"compensation_unsupported");
    private static DomainError LegacyInverseMetadataMissing()=>new(409,"compensation_operation_metadata_missing");
    internal static async Task<CompensationOperationMetadata> ResolveInverseCausalAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        Actor actor,Guid customer,Guid causal,bool redo,long currentRevision,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if(db.State!=ConnectionState.Open||!ReferenceEquals(tx.Connection,db))throw new InvalidOperationException("Active caller transaction required");
        if(tx.IsolationLevel!=IsolationLevel.ReadCommitted)throw new DomainError(409,"compensation_isolation_invalid");
        if(actor is null||actor.Id==Guid.Empty||actor.HouseId==Guid.Empty||customer==Guid.Empty||causal==Guid.Empty||currentRevision is <1 or long.MaxValue)
            throw LegacyInverseInvalid();
        string point="rcc_legacy_causal_"+Guid.NewGuid().ToString("N");await tx.SaveAsync(point,ct);
        try
        {
            bool ownMetadata;
            await using(var known=Cmd(db,tx,"""
              SELECT EXISTS(SELECT 1 FROM inventory_compensation_operation_metadata
                WHERE operation_id=@op AND systemhaus_id=@h AND customer_id=@c AND actor_id=@a)
              """,("op",causal),("h",actor.HouseId),("c",customer),("a",actor.Id)))
                ownMetadata=await known.ExecuteScalarAsync(ct)is true;
            if(ownMetadata)
            {
                // A damaged or missing modern reference is never caught and
                // reinterpreted as an old writer. The validated resolver owns it.
                var modern=await CompensationOperationStore.ResolveOwnByOperationAsync(db,tx,actor.HouseId,customer,actor.Id,causal,ct);
                await InventoryInverseAuthority.RequireEffectAsync(db,tx,actor,customer,modern.SourceCommand,redo,ct);
                await tx.ReleaseAsync(point,ct);return modern;
            }

            // These queries project ONLY bounded header fields. Neither old
            // before/after rows nor receipt bodies enter managed memory.
            var immediate=await ReadLegacyInverseHeader(db,tx,actor,customer,causal,ct);
            if(await HasLegacyInverseMarker(db,tx,actor,customer,causal,ct))throw LegacyInverseMetadataMissing();
            LegacyInverseHeader original=immediate;
            if(immediate.Action=="inventory.operations.compensate")
            {
                if(!redo)throw new DomainError(409,"compensation_causal_direction_invalid");
                if(immediate.CompensatedOriginal is not Guid originalId||originalId==Guid.Empty||originalId==causal)throw LegacyInverseInvalid();
                original=await ReadLegacyInverseHeader(db,tx,actor,customer,originalId,ct);
                if(original.Resource!=immediate.Resource||original.AfterRevision!=immediate.BeforeRevision)throw LegacyInverseInvalid();
                if(await HasLegacyInverseMarker(db,tx,actor,customer,originalId,ct))throw LegacyInverseMetadataMissing();
            }
            else if(redo)throw new DomainError(409,"compensation_causal_direction_invalid");

            string source=original.Action switch
            {"inventory.ports.update"=>"ports.update","inventory.device.editPortGroups"=>"device.editPortGroups",_=>throw LegacyInverseInvalid()};
            if(original.CompensatedOriginal is not null)throw LegacyInverseInvalid();
            if(immediate.Operation!=original.Operation && (source=="ports.update"
                ?immediate.CompensationKind is not null
                :immediate.CompensationKind is not ("groupGrowth" or "groupReduction")))throw LegacyInverseInvalid();

            // Permission is current and effect-derived BEFORE either adapter is
            // allowed to parse/import its bounded historical JSON in PostgreSQL.
            await InventoryInverseAuthority.RequireEffectAsync(db,tx,actor,customer,source,redo,ct);
            await using(var fence=Cmd(db,tx,"SELECT revision FROM customer WHERE systemhaus_id=@h AND id=@c",("h",actor.HouseId),("c",customer)))
                if(await fence.ExecuteScalarAsync(ct)is not long revision||revision!=currentRevision||immediate.AfterRevision!=currentRevision)
                    throw new DomainError(409,"compensation_not_latest");

            CompensationEvidenceContext identity;string root;
            if(source=="device.editPortGroups")
            {
                var import=await CompensationGroupLegacyAdapter.PrepareAsync(db,tx,actor.HouseId,customer,actor.Id,original.Operation,causal,currentRevision,ct);
                var publication=await CompensationGroupEvidenceRepository.SealLegacyAsync(db,tx,import.Draft,actor.Id,original.Operation,
                    import.SourceRequest,import.BeforeRevision,import.AfterRevision,import.LegacyBinding,ct);
                identity=publication.Identity;root=publication.Document.RootSha256;
            }
            else
            {
                var import=await CompensationJournalLegacyAdapter.PrepareAsync(db,tx,actor.HouseId,customer,actor.Id,original.Operation,causal,currentRevision,ct);
                var publication=await CompensationJournalEvidenceRepository.SealLegacyAsync(db,tx,import,ct);
                identity=publication.Identity;root=publication.Document.RootSha256;
            }
            if(identity.SystemhausId!=actor.HouseId||identity.CustomerId!=customer||identity.ActorId!=actor.Id
                ||identity.SourceOperationId!=original.Operation||identity.SourceRequestId!=original.Request||identity.ResourceId!=original.Resource
                ||identity.SourceCommand!=source||identity.BeforeRevision!=original.BeforeRevision||identity.AfterRevision!=original.AfterRevision)
                throw LegacyInverseInvalid();
            var originalMetadata=new CompensationOperationMetadata(actor.HouseId,customer,actor.Id,original.Operation,original.Request,
                original.Resource,original.BeforeRevision,original.AfterRevision,source,"original",original.Operation,original.Operation,
                identity.EvidenceId,source=="device.editPortGroups"?"group":"journal",root,"inventory-request-v1",2,null,original.RequestHash);
            var result=await CompensationOperationStore.PublishAsync(db,tx,originalMetadata,ct);
            if(immediate.Operation!=original.Operation)
                result=await CompensationOperationStore.PublishAsync(db,tx,new(actor.HouseId,customer,actor.Id,immediate.Operation,immediate.Request,
                    immediate.Resource,immediate.BeforeRevision,immediate.AfterRevision,source,"undo",original.Operation,original.Operation,
                    identity.EvidenceId,originalMetadata.EvidenceKind,root,"inventory-request-v1-legacy-undo",2,null,immediate.RequestHash),ct);
            await tx.ReleaseAsync(point,ct);return result;
        }
        catch(Exception original)
        {
            try{await tx.RollbackAsync(point,CancellationToken.None);await tx.ReleaseAsync(point,CancellationToken.None);}
            catch(Exception cleanup){throw new AggregateException("Legacy causal import rollback failed",original,cleanup);}
            throw;
        }
    }
    private static async Task<bool> HasLegacyInverseMarker(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,Guid operation,CancellationToken ct)
    {
        // The audit header already proves this is the actor's own scoped UUID.
        // A metadata collision is a conflict, not permission to overwrite it.
        await using var query=Cmd(db,tx,"""
          SELECT EXISTS(SELECT 1 FROM inventory_compensation_operation_metadata WHERE operation_id=@op)
            OR EXISTS(SELECT 1 FROM inventory_compensation_journal_document
              WHERE operation_id=@op AND systemhaus_id=@h AND customer_id=@c AND actor_id=@a)
            OR EXISTS(SELECT 1 FROM inventory_compensation_group_document
              WHERE source_operation_id=@op AND systemhaus_id=@h AND customer_id=@c AND actor_id=@a)
          """,("op",operation),("h",actor.HouseId),("c",customer),("a",actor.Id));
        return await query.ExecuteScalarAsync(ct)is true;
    }
    private static async Task<LegacyInverseHeader> ReadLegacyInverseHeader(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,Guid operation,CancellationToken ct)
    {
        await using var query=Cmd(db,tx,"""
          SELECT a.request_id,a.resource_id,
            CASE WHEN octet_length(a.action)<=80 THEN a.action END,
            CASE WHEN jsonb_typeof(a.before_json->'revision')='number' AND (a.before_json->>'revision')~'^[0-9]{1,19}$' THEN a.before_json->>'revision' END,
            CASE WHEN jsonb_typeof(a.after_json->'revision')='number' AND (a.after_json->>'revision')~'^[0-9]{1,19}$' THEN a.after_json->>'revision' END,
            CASE WHEN octet_length(o.request_hash)=64 THEN o.request_hash END,
            CASE WHEN jsonb_typeof(o.result_json#>'{result,compensatedOperationId}')='string'
              AND octet_length(o.result_json#>>'{result,compensatedOperationId}')<=36 THEN o.result_json#>>'{result,compensatedOperationId}' END,
            CASE WHEN jsonb_typeof(o.result_json#>'{result,compensationKind}')='string'
              AND octet_length(o.result_json#>>'{result,compensationKind}')<=32 THEN o.result_json#>>'{result,compensationKind}' END,
            coalesce(jsonb_typeof(a.before_json)='object' AND jsonb_typeof(a.after_json)='object' AND jsonb_typeof(o.result_json)='object'
              AND o.result_json->'customerId'=to_jsonb(@c::uuid) AND o.result_json->'operationId'=to_jsonb(a.id)
              AND o.result_json->'requestId'=to_jsonb(a.request_id) AND o.result_json->'revision'=a.after_json->'revision'
              AND jsonb_typeof(o.result_json->'result')='object'
              AND o.result_json#>'{result,resourceId}'=to_jsonb(a.resource_id),false)
          FROM audit_event a JOIN operation o ON o.systemhaus_id=a.systemhaus_id AND o.actor_id=a.actor_id AND o.request_id=a.request_id
          WHERE a.id=@op AND a.systemhaus_id=@h AND a.actor_id=@a
            AND a.before_json->'customerId'=to_jsonb(@c::uuid) AND a.after_json->'customerId'=to_jsonb(@c::uuid)
          """,("op",operation),("h",actor.HouseId),("c",customer),("a",actor.Id));
        await using var row=await query.ExecuteReaderAsync(ct);
        if(!await row.ReadAsync(ct))throw new DomainError(404,"not_found");
        if(row.IsDBNull(0)||row.IsDBNull(1)||row.IsDBNull(2)||row.IsDBNull(3)||row.IsDBNull(4)||row.IsDBNull(5)||!row.GetBoolean(8))throw LegacyInverseInvalid();
        Guid request=row.GetGuid(0),resource=row.GetGuid(1);
        if(request==Guid.Empty||resource==Guid.Empty
            ||!long.TryParse(row.GetString(3),NumberStyles.None,CultureInfo.InvariantCulture,out long before)||before is <1 or long.MaxValue
            ||!long.TryParse(row.GetString(4),NumberStyles.None,CultureInfo.InvariantCulture,out long after)||after!=before+1)
            throw LegacyInverseInvalid();
        string hash=row.GetString(5);
        if(!hash.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F'))throw LegacyInverseInvalid();
        Guid? original=null;
        if(!row.IsDBNull(6))
        {if(!Guid.TryParseExact(row.GetString(6),"D",out Guid parsed)||parsed==Guid.Empty)throw LegacyInverseInvalid();original=parsed;}
        return new(operation,request,resource,row.GetString(2),before,after,hash,original,row.IsDBNull(7)?null:row.GetString(7));
    }
}
