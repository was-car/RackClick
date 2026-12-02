using RackClick.Domain;
using Npgsql;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RackClick.Server;

public sealed partial class InventoryStore
{
    /// <summary>Cancel an uncertain immutable intent; never compensate a commit.
    /// Expired consent/fence does not prevent its tombstone. Current authority
    /// and source visibility remain necessary; no candidate/import is executed.</summary>
    public async Task<string> CancelCompensationV2(Actor actor,Guid customer,InventoryCommandRequest request,long expected,
        Guid requestId,Guid consentId,CancellationToken ct)
    {
        var(causalId,redo)=InverseRequest(request);
        if(requestId==Guid.Empty)throw new DomainError(422,"request_id_invalid");
        string digest=CompensationRequestProtocol.Digest(actor.HouseId,actor.Id,customer,request,expected,consentId);
        // Schema003's cancellation hash storage is uppercase. Its bytes still
        // bind the explicit v2 digest profile and consent; do not rewrite003.
        string storedDigest=digest.ToUpperInvariant();
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        long revision=await InventoryInverseAuthority.AcquireAsync(db,tx,actor,customer,requestId,ct);
        var recorded=await ForwardReplayMetadata(db,tx,actor,customer,requestId,ct);
        if(recorded is not null)
        {
            await InventoryInverseAuthority.RequireReplayAsync(db,tx,actor,customer,recorded,ct);
            await CompensationOperationSources.AuthorizeAsync(db,tx,actor,customer,recorded,recorded.Mode=="redo",true,ct);
            if(recorded.DigestProfile!=CompensationRequestProtocol.DigestProfile||recorded.RequestSha256!=digest)throw new DomainError(409,"request_id_reused");
            await using var query=Cmd(db,tx,"SELECT result_json::text FROM public.operation WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@q AND request_hash=@hash",
                ("h",actor.HouseId),("a",actor.Id),("q",requestId),("hash",digest));
            string result=(string)(await query.ExecuteScalarAsync(ct)??throw InverseConflict());
            await PostgresStore.RequireCurrentSession(db,tx,actor,ct);await tx.CommitAsync(ct);
            return new JsonObject{["state"]="committed",["customerId"]=customer,["requestId"]=requestId,["revision"]=revision,["operation"]=JsonNode.Parse(result)}.ToJsonString();
        }
        var causal=await CompensationOperationStore.ResolveOwnByOperationAsync(db,tx,actor.HouseId,customer,actor.Id,causalId,ct);
        if(redo?causal.Mode!="undo":causal.Mode is not ("original" or "redo"))throw new DomainError(409,"compensation_causal_direction_invalid");
        var original=causal.Mode=="original"?causal:await CompensationOperationStore.ResolveOwnByOperationAsync(db,tx,actor.HouseId,customer,actor.Id,causal.OriginalOperationId,ct);
        await CompensationOperationSources.AuthorizeCancellationAsync(db,tx,actor,customer,original,redo,ct);
        string? prior=null;
        await using(var query=Cmd(db,tx,"""
          SELECT customer_id,request_hash,result_json::text FROM public.operation_cancellation
          WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@q
          """,("h",actor.HouseId),("a",actor.Id),("q",requestId)))
        await using(var row=await query.ExecuteReaderAsync(ct))if(await row.ReadAsync(ct))
        {
            if(row.GetGuid(0)!=customer||row.GetString(1)!=storedDigest)throw new DomainError(409,"request_id_reused");prior=row.GetString(2);
        }
        if(prior is not null)
        {await PostgresStore.RequireCurrentSession(db,tx,actor,ct);await tx.CommitAsync(ct);return prior;}
        // A receipt without coherent metadata must never become a cancellation
        // or be treated as an uncommitted operation under another digest profile.
        await using(var exists=Cmd(db,tx,"SELECT EXISTS(SELECT 1 FROM public.operation WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@q)",
            ("h",actor.HouseId),("a",actor.Id),("q",requestId)))
            if(await exists.ExecuteScalarAsync(ct)is true)throw new DomainError(409,"request_id_reused");
        Guid operationId=Guid.NewGuid();string cancelled=JsonSerializer.Serialize(new{state="cancelled",customerId=customer,requestId,revision,operationId,operation=(object?)null},Json);
        await Exec(db,tx,"""
          INSERT INTO public.operation_cancellation(systemhaus_id,actor_id,request_id,customer_id,request_hash,operation_id,result_json)
          VALUES(@h,@a,@q,@c,@hash,@op,CAST(@result AS jsonb))
          """,ct,("h",actor.HouseId),("a",actor.Id),("q",requestId),("c",customer),("hash",storedDigest),("op",operationId),("result",cancelled));
        await Exec(db,tx,"""
          INSERT INTO public.audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
          VALUES(@id,@h,@a,@q,'operation.cancel',@c,CAST(@before AS jsonb),CAST(@after AS jsonb))
          """,ct,("id",operationId),("h",actor.HouseId),("a",actor.Id),("q",requestId),("c",customer),
            ("before",JsonSerializer.Serialize(new{state="notRecorded",customerId=customer},Json)),
            ("after",JsonSerializer.Serialize(new{state="cancelled",customerId=customer,requestHash=digest,originalType=request.Type,
                digestProfile=CompensationRequestProtocol.DigestProfile,revision,intent=new{operationId=causalId}},Json)));
        await CompensationOperationSources.AuthorizeCancellationAsync(db,tx,actor,customer,original,redo,ct);
        await InventoryInverseAuthority.RequireEffectAsync(db,tx,actor,customer,original.SourceCommand,redo,ct);
        await tx.CommitAsync(ct);return cancelled;
    }
}
