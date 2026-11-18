using Npgsql;
using RackClick.Domain;
using System.Text.Json.Nodes;

namespace RackClick.Server;

public sealed partial class InventoryStore
{
    // Integration of the tested components. Receipt payloads and the v1 request
    // digest remain literal; the immutable server metadata selects new behavior.
    private static bool HasForwardCompensationProfile(string command)
    {
        try{return InventoryCompensationEffects.Get(command).Kind!=CompensationEffectKind.ResolveCausal;}
        catch(DomainError error)when(error.Code=="compensation_command_unknown"){return false;}
    }
    internal static async Task<CompensationOperationMetadata?> ForwardReplayMetadata(NpgsqlConnection db,NpgsqlTransaction tx,
        Actor actor,Guid customer,Guid request,CancellationToken ct)
    {
        await using(var query=Cmd(db,tx,"""
          SELECT EXISTS(SELECT 1 FROM inventory_compensation_operation_metadata
            WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@q)
          """,("h",actor.HouseId),("a",actor.Id),("q",request)))
            if(await query.ExecuteScalarAsync(ct)is true)
                return await CompensationOperationStore.ResolveOwnByRequestAsync(db,tx,actor.HouseId,customer,actor.Id,request,ct);
        // An incomplete new capture cannot pretend to be an old v1 receipt.
        await using var captured=Cmd(db,tx,"""
          SELECT EXISTS(SELECT 1 FROM inventory_compensation_journal_document WHERE systemhaus_id=@h AND customer_id=@c AND actor_id=@a AND request_id=@q)
            OR EXISTS(SELECT 1 FROM inventory_compensation_group_document WHERE systemhaus_id=@h AND customer_id=@c AND actor_id=@a AND source_request_id=@q)
            OR EXISTS(SELECT 1 FROM audit_event a JOIN operation o ON o.systemhaus_id=a.systemhaus_id AND o.actor_id=a.actor_id AND o.request_id=a.request_id
              WHERE a.systemhaus_id=@h AND a.actor_id=@a AND a.request_id=@q
                AND a.after_json->>'customerId'=@c::text AND a.action IN('inventory.operations.compensate','inventory.operations.redo')
                AND (a.action='inventory.operations.redo' OR o.result_json#>'{result,formatVersion}'='2'::jsonb
                  OR a.after_json#>'{data,formatVersion}'='2'::jsonb))
          """,("h",actor.HouseId),("c",customer),("a",actor.Id),("q",request));
        if(await captured.ExecuteScalarAsync(ct)is true)throw new DomainError(409,"compensation_operation_metadata_invalid");
        return null;
    }
    internal static async Task RequireLegacyControlSelection(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,
        string command,JsonObject payload,CancellationToken ct)
    {
        if(command=="operations.redo")throw new DomainError(409,"compensation_consent_required");
        if(command!="operations.compensate")return;
        // Only the established pure-v1 path may proceed without a consent header.
        // A new record or an eligibility supplement chooses v2 explicitly.
        if(payload.Count!=1||!payload.ContainsKey("operationId"))throw new DomainError(422,"payload_invalid");
        Guid operation=InventoryJson.Id(payload,"operationId");
        await using var query=Cmd(db,tx,"""
          SELECT EXISTS(SELECT 1 FROM inventory_compensation_operation_metadata WHERE operation_id=@op
            AND systemhaus_id=@h AND customer_id=@c AND actor_id=@a)
          OR EXISTS(SELECT 1 FROM inventory_compensation_journal_document WHERE operation_id=@op
            AND systemhaus_id=@h AND customer_id=@c AND actor_id=@a)
          OR EXISTS(SELECT 1 FROM inventory_compensation_group_document WHERE source_operation_id=@op
            AND systemhaus_id=@h AND customer_id=@c AND actor_id=@a)
          OR EXISTS(SELECT 1 FROM audit_event a JOIN operation o ON o.systemhaus_id=a.systemhaus_id AND o.actor_id=a.actor_id AND o.request_id=a.request_id
            WHERE a.id=@op AND a.systemhaus_id=@h AND a.actor_id=@a AND a.after_json->>'customerId'=@c::text
              AND a.action IN('inventory.operations.compensate','inventory.operations.redo')
              AND (a.action='inventory.operations.redo' OR o.result_json#>'{result,formatVersion}'='2'::jsonb
                OR a.after_json#>'{data,formatVersion}'='2'::jsonb))
          """,("op",operation),("h",actor.HouseId),("c",customer),("a",actor.Id));
        if(await query.ExecuteScalarAsync(ct)is true)throw new DomainError(409,"compensation_consent_required");
    }
    private static async Task PublishForwardCompensationEvidence(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,
        string command,Guid operation,Guid request,Change change,long before,long after,string requestHash,
        CompensationGroupEvidenceDraft? group,CompensationJournalCapture? journal,CancellationToken ct)
    {
        CompensationEvidenceContext identity;string root,kind;
        if(group is not null)
        {
            await CompensationGroupEvidenceRepository.CaptureAfterAsync(db,tx,group,ct);
            var result=await CompensationGroupEvidenceRepository.SealAsync(db,tx,group,actor.Id,operation,request,before,after,ct);
            identity=result.Identity;root=result.Document.RootSha256;kind="group";
        }
        else if(journal is not null)
        {
            var result=await CompensationJournalEvidenceRepository.CompleteAsync(db,tx,journal,change.ResourceId,before,after,async(id,token)=>
            {
                await using(var capture=Cmd(db,tx,"SELECT rc_comp_journal_capture_scope(@op)",("op",id)))await capture.ExecuteScalarAsync(token);
                await using var guard=Cmd(db,tx,"SELECT rc_comp_journal_scope_valid(@op) AND rc_comp_journal_effect_valid(@op)",("op",id));
                if(await guard.ExecuteScalarAsync(token)is not true)throw new DomainError(422,"compensation_journal_evidence_invalid");
            },ct);
            identity=result.Identity;root=result.Document.RootSha256;kind="journal";
        }
        else return;
        var metadata=new CompensationOperationMetadata(actor.HouseId,customer,actor.Id,operation,request,change.ResourceId,before,after,command,
            "original",operation,operation,identity.EvidenceId,kind,root,"inventory-request-v1",2,null,requestHash);
        await CompensationOperationStore.PublishAsync(db,tx,metadata,ct);
        await CompensationOperationSources.CaptureAsync(db,tx,actor,customer,operation,ct);
    }
}
