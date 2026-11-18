using RackClick.Domain;
using System.Text.Json;

namespace RackClick.Server;

/// <summary>Read-only server reconstruction after reload/login. It neither
/// issues consent nor promises eligibility beyond this observed revision.</summary>
public sealed record CompensationV2Eligibility(int FormatVersion,Guid CustomerId,long Revision,Guid? CausalOperationId,
    Guid? OriginalOperationId,string? SourceCommand,bool CanUndo,bool CanRedo,bool RequiresLegacyPreview,string? UnavailableCode);

public sealed partial class InventoryStore
{
    public async Task<CompensationV2Eligibility> ReadCompensationEligibilityV2(Actor actor,Guid customer,CancellationToken ct)
    {
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        long revision=await InventoryInverseAuthority.AcquireAsync(db,tx,actor,customer,Guid.NewGuid(),ct);
        var result=new CompensationV2Eligibility(2,customer,revision,null,null,null,false,false,false,"compensation_no_own_current_operation");
        // Authority locks precede this point. Source validation may take locks or
        // initialize an auxiliary aggregate, so roll it back even on success:
        // this GET must not publish evidence, previews, consents or source rows.
        string point="rcc_eligibility_"+Guid.NewGuid().ToString("N");await tx.SaveAsync(point,ct);
        try
        {
            var operations=new List<Guid>(2);
            await using(var query=Cmd(db,tx,"""
              SELECT operation_id FROM public.inventory_compensation_operation_metadata
              WHERE systemhaus_id=@h AND customer_id=@c AND actor_id=@a AND after_revision=@r
              ORDER BY operation_id LIMIT 2
              """,("h",actor.HouseId),("c",customer),("a",actor.Id),("r",revision)))
            await using(var rows=await query.ExecuteReaderAsync(ct))while(await rows.ReadAsync(ct))operations.Add(rows.GetGuid(0));
            if(operations.Count>1)throw new DomainError(409,"compensation_operation_metadata_invalid");
            if(operations.Count==1)
            {
                var causal=await CompensationOperationStore.ResolveOwnByOperationAsync(db,tx,actor.HouseId,customer,actor.Id,operations[0],ct);
                bool redo=causal.Mode=="undo";
                result=result with{CausalOperationId=causal.OperationId,OriginalOperationId=causal.OriginalOperationId,SourceCommand=causal.SourceCommand};
                var request=new InventoryCommandRequest(redo?"operations.redo":"operations.compensate",
                    JsonSerializer.SerializeToElement(new{operationId=causal.OperationId},Json));
                _=await PrepareInverse(db,tx,actor,customer,request,revision,revision,ct);
                result=result with{CanUndo=!redo,CanRedo=redo,UnavailableCode=null};
            }
            else
            {
                // Legacy headers can point the operator to a fresh POST preview,
                // but this read never imports historical evidence as a side effect.
                var legacy=new List<(Guid Operation,Guid Request)>(2);
                await using(var query=Cmd(db,tx,"""
                  SELECT id,request_id FROM public.audit_event
                  WHERE systemhaus_id=@h AND actor_id=@a AND after_json->>'customerId'=@c::text
                    AND after_json->>'revision'=@r::text AND action LIKE 'inventory.%'
                  ORDER BY id LIMIT 2
                  """,("h",actor.HouseId),("c",customer),("a",actor.Id),("r",revision)))
                await using(var rows=await query.ExecuteReaderAsync(ct))while(await rows.ReadAsync(ct))legacy.Add((rows.GetGuid(0),rows.GetGuid(1)));
                if(legacy.Count==1)
                {
                    _=await ForwardReplayMetadata(db,tx,actor,customer,legacy[0].Request,ct);
                    var header=await ReadLegacyInverseHeader(db,tx,actor,customer,legacy[0].Operation,ct);
                    bool redo=header.Action=="inventory.operations.compensate";
                    var original=redo&&header.CompensatedOriginal is Guid id
                        ?await ReadLegacyInverseHeader(db,tx,actor,customer,id,ct):header;
                    string? command=original.Action switch{"inventory.ports.update"=>"ports.update","inventory.device.editPortGroups"=>"device.editPortGroups",_=>null};
                    if(command is not null)
                    {
                        await InventoryInverseAuthority.RequireEffectAsync(db,tx,actor,customer,command,redo,ct);
                        result=result with{CausalOperationId=header.Operation,OriginalOperationId=original.Operation,SourceCommand=command,
                            RequiresLegacyPreview=true,UnavailableCode="compensation_legacy_preview_required"};
                    }
                }
            }
        }
        catch(DomainError error)when(error.Status is 403 or 404 or 409 or 412 or 422)
        {result=result with{CanUndo=false,CanRedo=false,UnavailableCode=error.Code};}
        finally{await tx.RollbackAsync(point,CancellationToken.None);await tx.ReleaseAsync(point,CancellationToken.None);}
        // A permission/session change is not an unavailable candidate: preserve
        // the ordinary 401/404 contract before returning any scoped identifiers.
        await PostgresStore.RequireCurrentSession(db,tx,actor,ct);await RequireRead(db,tx,actor,customer,ct);
        await tx.CommitAsync(ct);return result;
    }
}
