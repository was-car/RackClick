using RackClick.Domain;
using Npgsql;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using static RackClick.Server.InventoryJson;

namespace RackClick.Server;

public sealed record CompensationV2Preview(int FormatVersion,Guid CustomerId,long Revision,Guid PreviewId,DateTime ExpiresAtUtc,
    string Direction,Guid OriginalOperationId,Guid CausalOperationId,string EvidenceKind,string EvidenceOrigin,
    string EvidenceRootSha256,long ReservedCount,string ReservedProfile)
{public long ImpactCount{get;init;}}

public sealed partial class InventoryStore
{
    // Reuse the established component contracts. Epoch belongs to the host's
    // data source, not a transient InventoryStore wrapper or a customer revision.
    private static readonly ConditionalWeakTable<NpgsqlDataSource,CompensationConsentIssuer> ConsentIssuers=new();
    private CompensationConsentIssuer ConsentIssuer=>ConsentIssuers.GetValue(source,_=>new());
    internal void InvalidateCompensationConsentsAfterRestore()=>ConsentIssuer.RotateAfterRestore();
    private sealed record InverseCandidate(CompensationOperationMetadata Original,CompensationOperationMetadata Causal,
        CompensationEvidenceContext Evidence,CompensationConsentContext Consent,bool Redo,string Origin,long ReservedCount,Guid[] GroupReserved)
    {public long ImpactCount{get;init;}}
    private sealed record StoredInversePreview(CompensationConsentContext Context,Guid Id,DateTime Expires,string Profile,long ReservedCount);
    private static DomainError InverseConflict()=>new(409,"compensation_state_conflict");
    private static (Guid Causal,bool Redo) InverseRequest(InventoryCommandRequest request)
    {
        if(request.Type is not ("operations.compensate" or "operations.redo"))throw new DomainError(422,"compensation_request_invalid");
        var payload=Object(request.Payload);
        if(payload.Count!=1||!payload.ContainsKey("operationId"))throw new DomainError(422,"compensation_request_invalid");
        return(Id(payload,"operationId"),request.Type=="operations.redo");
    }
    private static void HashLine(IncrementalHash hash,string value)=>hash.AppendData(Encoding.UTF8.GetBytes(value+"\n"));
    private static string Finish(IncrementalHash hash)=>Convert.ToHexStringLower(hash.GetHashAndReset());
    private static async Task<CompensationEvidenceContext> ReadInverseEvidence(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationOperationMetadata original,CancellationToken ct)
    {
        // One bounded manifest identity precedes the streaming root verification.
        string section=original.EvidenceKind=="group"?"beforeGroups":"before.inventory_site";
        await using var query=Cmd(db,tx,"""
          SELECT context_json::text FROM public.inventory_compensation_evidence_manifest
          WHERE evidence_id=@ev AND section=@section AND systemhaus_id=@h AND customer_id=@c AND actor_id=@a
            AND octet_length(context_json::text)<=4096
          """,("ev",original.EvidenceId),("section",section),("h",original.SystemhausId),("c",original.CustomerId),("a",original.ActorId));
        if(await query.ExecuteScalarAsync(ct)is not string json)throw new DomainError(409,"compensation_evidence_missing");
        CompensationEvidenceContext identity;
        try{identity=JsonSerializer.Deserialize<CompensationEvidenceContext>(json,Json)??throw InverseConflict();}
        catch(JsonException){throw InverseConflict();}
        if(identity.EvidenceId!=original.EvidenceId||identity.SourceOperationId!=original.OperationId||identity.SourceRequestId!=original.RequestId
            ||identity.SystemhausId!=original.SystemhausId||identity.CustomerId!=original.CustomerId||identity.ActorId!=original.ActorId
            ||identity.ResourceId!=original.ResourceId||identity.SourceCommand!=original.SourceCommand||identity.BeforeRevision!=original.BeforeRevision
            ||identity.AfterRevision!=original.AfterRevision)throw InverseConflict();
        string root=original.EvidenceKind=="group"
            ?(await CompensationGroupEvidenceRepository.VerifyAsync(db,tx,identity,ct)).Document.RootSha256
            :(await CompensationJournalEvidenceRepository.VerifyAsync(db,tx,identity,ct)).Document.RootSha256;
        if(root!=original.EvidenceRootSha256)throw InverseConflict();return identity;
    }
    private static async Task LockInverseScope(NpgsqlConnection db,NpgsqlTransaction tx,CompensationOperationMetadata original,CancellationToken ct)
    {
        string function=original.EvidenceKind=="group"?"rc_comp_group_lock_scope":"rc_comp_journal_lock_scope";
        await using var query=Cmd(db,tx,$"SELECT public.{function}(@ev)",("ev",original.EvidenceId));await query.ExecuteScalarAsync(ct);
    }
    private static async Task ValidateInverseCurrent(NpgsqlConnection db,NpgsqlTransaction tx,InverseCandidate candidate,bool afterOriginal,CancellationToken ct)
    {
        if(candidate.Original.EvidenceKind=="group")
        {
            // ValidateCurrent's redo selects the BEFORE original source; here
            // afterOriginal denotes the actual state which must be present.
            await CompensationGroupTransition.ValidateCurrentAsync(db,tx,candidate.Evidence,!afterOriginal,ct);return;
        }
        await using var query=Cmd(db,tx,"SELECT public.rc_comp_journal_scope_current_valid(@op,@before)",
            ("op",candidate.Original.OperationId),("before",!afterOriginal));
        if(await query.ExecuteScalarAsync(ct)is not true)throw InverseConflict();
    }
    private static Task ValidateInversePhysical(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,
        InverseCandidate candidate,CancellationToken ct)=>candidate.Original.EvidenceKind=="group"
        ?ValidateGroupInversePhysicalAsync(db,tx,actor,customer,candidate.Evidence.EvidenceId,candidate.Redo,ct)
        :ValidateInversePhysicalAsync(db,tx,actor,customer,candidate.Original.OperationId,candidate.Redo,ct);
    private static string ReservationFunction(CompensationOperationMetadata original)
        =>original.EvidenceKind=="group"?"rc_comp_group_reserved_candidates":"rc_comp_journal_reserved_candidates";
    private async Task<InverseCandidate> PrepareInverse(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,
        InventoryCommandRequest request,long expected,long revision,CancellationToken ct)
    {
        var (causalId,redo)=InverseRequest(request);
        bool recorded;
        await using(var metadata=Cmd(db,tx,"SELECT EXISTS(SELECT 1 FROM public.inventory_compensation_operation_metadata WHERE operation_id=@op AND systemhaus_id=@h AND customer_id=@c AND actor_id=@a)",
            ("op",causalId),("h",actor.HouseId),("c",customer),("a",actor.Id)))recorded=await metadata.ExecuteScalarAsync(ct)is true;
        var causal=recorded?await CompensationOperationStore.ResolveOwnByOperationAsync(db,tx,actor.HouseId,customer,actor.Id,causalId,ct)
            :await ResolveInverseCausalAsync(db,tx,actor,customer,causalId,redo,revision,ct);
        if(redo?causal.Mode!="undo":causal.Mode is not ("original" or "redo"))throw new DomainError(409,"compensation_causal_direction_invalid");
        var original=causal.Mode=="original"?causal:await CompensationOperationStore.ResolveOwnByOperationAsync(db,tx,actor.HouseId,customer,actor.Id,causal.OriginalOperationId,ct);
        await InventoryInverseAuthority.RequireEffectAsync(db,tx,actor,customer,original.SourceCommand,redo,ct);
        await CompensationOperationSources.AuthorizeAsync(db,tx,actor,customer,original,redo,false,ct);
        Revisions.Require(expected,revision);if(causal.AfterRevision!=revision)throw InverseConflict();
        var evidence=await ReadInverseEvidence(db,tx,original,ct);
        string origin;
        string originSql=original.EvidenceKind=="group"
            ?"SELECT capture_kind FROM public.inventory_compensation_group_document WHERE evidence_id=@ev"
            :"SELECT capture_kind FROM public.inventory_compensation_journal_document WHERE operation_id=@ev";
        await using(var query=Cmd(db,tx,originSql,("ev",original.EvidenceId)))origin=(string)(await query.ExecuteScalarAsync(ct)??throw InverseConflict());
        var issuer=ConsentIssuer;Guid epoch=issuer.Epoch;
        // The candidate digest identifies the direction and causal fence, not an
        // authorization grant. Exact typed impact and live reserved states have
        // independent domain-separated streaming hashes.
        using var candidateHash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach(string line in new[]{"I02/inverse/candidate/v2",original.EvidenceRootSha256,original.EvidenceId.ToString("D"),causal.OperationId.ToString("D"),
            redo?"redoV2":"undoV2",revision.ToString(CultureInfo.InvariantCulture)})HashLine(candidateHash,line);
        string candidateDigest=Finish(candidateHash);
        await LockInverseScope(db,tx,original,ct);
        var dummy=new CompensationConsentContext(actor.HouseId,customer,actor.Id,original.ResourceId,original.OperationId,causal.OperationId,epoch,
            CompensationConsentIssuer.SessionBinding(actor),redo?"redoV2":"undoV2",revision,original.EvidenceId,original.EvidenceRootSha256,candidateDigest,candidateDigest,candidateDigest);
        var prepared=new InverseCandidate(original,causal,evidence,dummy,redo,origin,0,[]);
        await ValidateInverseCurrent(db,tx,prepared,!redo,ct);
        await ValidateInversePhysical(db,tx,actor,customer,prepared,ct);
        string impactSql="SELECT table_name,row_id,row_ordinal,"+
            "CASE WHEN first_old IS NULL THEN NULL ELSE encode(sha256(convert_to(first_old::text,'UTF8')),'hex') END,"+
            "CASE WHEN last_new IS NULL THEN NULL ELSE encode(sha256(convert_to(last_new::text,'UTF8')),'hex') END FROM ("+
            InverseDeltaSql(original.EvidenceKind=="group")+") delta WHERE first_old IS DISTINCT FROM last_new ORDER BY table_name,row_id,row_ordinal";
        using var impactHash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);HashLine(impactHash,"I02/inverse/impact/v2");long changed=0;
        await using(var query=Cmd(db,tx,impactSql,("ev",original.EvidenceId)))
        await using(var rows=await query.ExecuteReaderAsync(ct))while(await rows.ReadAsync(ct))
        {
            checked{changed++;}HashLine(impactHash,rows.GetString(0));HashLine(impactHash,rows.GetGuid(1).ToString("D"));
            HashLine(impactHash,rows.GetInt16(2).ToString(CultureInfo.InvariantCulture));HashLine(impactHash,rows.IsDBNull(3)?"absent":rows.GetString(3));
            HashLine(impactHash,rows.IsDBNull(4)?"absent":rows.GetString(4));
        }
        if(changed==0)throw new DomainError(409,"compensation_no_effect");
        using var reservedHash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);HashLine(reservedHash,"I02/inverse/reserved/v2");
        long reservedCount=0;var groupReserved=new List<Guid>();string selector=ReservationFunction(original);
        await using(var query=Cmd(db,tx,$"SELECT * FROM public.{selector}(@ev,@after) ORDER BY port_id",("ev",original.EvidenceId),("after",redo)))
        await using(var rows=await query.ExecuteReaderAsync(ct))while(await rows.ReadAsync(ct))
        {
            Guid id=rows.GetGuid(0);HashLine(reservedHash,id.ToString("D"));
            for(int i=1;i<=4;i++)HashLine(reservedHash,rows.GetBoolean(i)?"1":"0");
            HashLine(reservedHash,rows.IsDBNull(5)?"absent":rows.GetString(5));HashLine(reservedHash,rows.IsDBNull(6)?"absent":rows.GetString(6));
            if(rows.GetBoolean(3)||rows.GetBoolean(4))
            {
                reservedCount=checked(reservedCount+1);
                if(original.EvidenceKind=="group")
                {if(reservedCount>CompensationConsentStore.MaximumReservedPorts)throw InverseConflict();groupReserved.Add(id);}
            }
        }
        issuer.RequireEpoch(epoch);
        return prepared with{Consent=dummy with{ImpactSha256=Finish(impactHash),ReservedStateSha256=Finish(reservedHash)},
            ReservedCount=reservedCount,GroupReserved=groupReserved.ToArray(),ImpactCount=changed};
    }
    private static async Task<StoredInversePreview> ReadStoredInversePreview(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,
        Guid key,bool byConsent,CompensationConsentIssuer issuer,CancellationToken ct)
    {
        if(key==Guid.Empty)throw new DomainError(422,"compensation_consent_invalid");
        string from=byConsent?"public.inventory_compensation_consent c JOIN public.inventory_compensation_preview p ON p.preview_id=c.preview_id":"public.inventory_compensation_preview p";
        string select=byConsent?"c.consent_id=@key":"p.preview_id=@key";
        await using var query=Cmd(db,tx,$"""
          SELECT p.resource_id,p.original_operation_id,p.causal_operation_id,p.epoch,p.session_binding_sha256,p.direction,p.expected_revision,
            p.evidence_id,p.evidence_root_sha256,p.candidate_sha256,p.impact_sha256,p.reserved_state_sha256,p.preview_id,p.expires_at,p.reserved_profile,p.reserved_count,
            clock_timestamp()<p.expires_at
          FROM {from} WHERE {select} AND p.systemhaus_id=@h AND p.customer_id=@c AND p.actor_id=@a
            AND p.session_binding_sha256=@session AND p.epoch=@epoch
          """,("key",key),("h",actor.HouseId),("c",customer),("a",actor.Id),("session",CompensationConsentIssuer.SessionBinding(actor)),("epoch",issuer.Epoch));
        await using var row=await query.ExecuteReaderAsync(ct);
        if(!await row.ReadAsync(ct))throw new DomainError(404,"not_found");
        if(!row.GetBoolean(16))throw new DomainError(409,"compensation_consent_stale_or_used");
        var context=new CompensationConsentContext(actor.HouseId,customer,actor.Id,row.GetGuid(0),row.GetGuid(1),row.GetGuid(2),row.GetGuid(3),row.GetString(4),
            row.GetString(5),row.GetInt64(6),row.GetGuid(7),row.GetString(8),row.GetString(9),row.GetString(10),row.GetString(11));
        return new(context,row.GetGuid(12),row.GetDateTime(13),row.GetString(14),row.GetInt64(15));
    }
    private async Task<InverseCandidate> RevalidatePreview(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,
        StoredInversePreview stored,long revision,CancellationToken ct)
    {
        var request=new InventoryCommandRequest(stored.Context.Direction=="redoV2"?"operations.redo":"operations.compensate",
            JsonSerializer.SerializeToElement(new{operationId=stored.Context.CausalOperationId},Json));
        var prepared=await PrepareInverse(db,tx,actor,customer,request,stored.Context.ExpectedRevision,revision,ct);
        if(prepared.Consent!=stored.Context||prepared.ReservedCount!=stored.ReservedCount
            ||stored.Profile!=(prepared.Original.EvidenceKind=="group"?"group-array-v2":CompensationNativeConsentStore.Profile))throw InverseConflict();
        return prepared;
    }
    private Task CommitInversePreview(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,Guid customer,
        InverseCandidate candidate,Guid previewId,CancellationToken ct)=>ConsentIssuer.CommitAsync(candidate.Consent.Epoch,async token=>
    {
        await CompensationOperationSources.AuthorizeAsync(db,tx,actor,customer,candidate.Original,candidate.Redo,false,token);
        await InventoryInverseAuthority.RequireEffectAsync(db,tx,actor,customer,candidate.Original.SourceCommand,candidate.Redo,token);
        _=await ReadStoredInversePreview(db,tx,actor,customer,previewId,false,ConsentIssuer,token);
    },token=>tx.CommitAsync(token),ct);
    public async Task<CompensationV2Preview> PreviewCompensationV2(Actor actor,Guid customer,InventoryCommandRequest request,long expected,CancellationToken ct)
    {
        _=InverseRequest(request);await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        long revision=await InventoryInverseAuthority.AcquireAsync(db,tx,actor,customer,Guid.NewGuid(),ct);
        var candidate=await PrepareInverse(db,tx,actor,customer,request,expected,revision,ct);Guid id;DateTime expires;
        string profile=candidate.Original.EvidenceKind=="group"?"group-array-v2":CompensationNativeConsentStore.Profile;
        if(candidate.Original.EvidenceKind=="group")
        {var preview=await CompensationConsentStore.IssuePreviewAsync(db,tx,candidate.Consent,candidate.GroupReserved,ct);id=preview.PreviewId;expires=preview.ExpiresAtUtc;}
        else
        {
            var preview=await CompensationNativeConsentStore.IssuePreviewAsync(db,tx,candidate.Consent,async(connection,transaction,previewId,token)=>
            {
                await using var insert=Cmd(connection,transaction,"""
                  INSERT INTO public.inventory_compensation_native_reserved(preview_id,port_id)
                  SELECT @preview,port_id FROM public.rc_comp_journal_reserved_candidates(@ev,@after) WHERE current_reserved OR target_reserved ORDER BY port_id
                  """,("preview",previewId),("ev",candidate.Evidence.EvidenceId),("after",candidate.Redo));await insert.ExecuteNonQueryAsync(token);
            },ct);id=preview.PreviewId;expires=preview.ExpiresAtUtc;
            if(preview.ReservedCount!=candidate.ReservedCount)throw InverseConflict();
        }
        await CommitInversePreview(db,tx,actor,customer,candidate,id,ct);
        return new(2,customer,revision,id,expires,candidate.Consent.Direction,candidate.Original.OperationId,candidate.Causal.OperationId,
            candidate.Original.EvidenceKind,candidate.Origin,candidate.Original.EvidenceRootSha256,candidate.ReservedCount,profile){ImpactCount=candidate.ImpactCount};
    }
    public async Task<CompensationConsentIssued> AcknowledgeCompensationV2(Actor actor,Guid customer,Guid previewId,Stream utf8Acknowledgement,CancellationToken ct)
    {
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        long revision=await InventoryInverseAuthority.AcquireAsync(db,tx,actor,customer,Guid.NewGuid(),ct);
        var stored=await ReadStoredInversePreview(db,tx,actor,customer,previewId,false,ConsentIssuer,ct);
        var candidate=await RevalidatePreview(db,tx,actor,customer,stored,revision,ct);CompensationConsentIssued issued;
        if(stored.Profile==CompensationNativeConsentStore.Profile)
            issued=await CompensationNativeConsentStore.AcknowledgeAsync(db,tx,candidate.Consent,previewId,utf8Acknowledgement,ct);
        else
        {
            using var buffer=new MemoryStream();byte[] part=new byte[8192];int read;
            while((read=await utf8Acknowledgement.ReadAsync(part,ct))!=0)
            {if(buffer.Length+read>CompensationRequestProtocol.AcknowledgementBodyBytes)throw new DomainError(413,"request_too_large");await buffer.WriteAsync(part.AsMemory(0,read),ct);}
            var ack=CompensationRequestProtocol.ReadAcknowledgement(buffer.ToArray());
            if(ack.PreviewId!=previewId)throw new DomainError(422,"compensation_consent_invalid");
            issued=await CompensationConsentStore.AcknowledgeAsync(db,tx,candidate.Consent,ack,ct);
        }
        await CommitInversePreview(db,tx,actor,customer,candidate,previewId,ct);return issued;
    }
    public async Task WriteCompensationReservedPortsV2(Actor actor,Guid customer,Guid previewId,Stream destination,CancellationToken ct)
    {
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        long revision=await InventoryInverseAuthority.AcquireAsync(db,tx,actor,customer,Guid.NewGuid(),ct);
        var stored=await ReadStoredInversePreview(db,tx,actor,customer,previewId,false,ConsentIssuer,ct);
        var candidate=await RevalidatePreview(db,tx,actor,customer,stored,revision,ct);
        await using var writer=new Utf8JsonWriter(destination);writer.WriteStartArray();
        string sql=stored.Profile==CompensationNativeConsentStore.Profile
            ?"SELECT port_id FROM public.inventory_compensation_native_reserved WHERE preview_id=@id ORDER BY port_id"
            :"SELECT unnest(reserved_port_ids) FROM public.inventory_compensation_preview WHERE preview_id=@id ORDER BY 1";
        long count=0;
        await using(var query=Cmd(db,tx,sql,("id",previewId)))
        await using(var rows=await query.ExecuteReaderAsync(ct))while(await rows.ReadAsync(ct))
        {writer.WriteStringValue(rows.GetGuid(0));count=checked(count+1);if(writer.BytesPending>=32768)await writer.FlushAsync(ct);}
        if(count!=stored.ReservedCount)throw InverseConflict();
        await CommitInversePreview(db,tx,actor,customer,candidate,previewId,ct);writer.WriteEndArray();await writer.FlushAsync(ct);
    }
    public async Task<string> ExecuteCompensationV2(Actor actor,Guid customer,InventoryCommandRequest request,long expected,Guid requestId,Guid consentId,CancellationToken ct)
    {
        _=InverseRequest(request);if(requestId==Guid.Empty)throw new DomainError(422,"request_id_invalid");
        string digest=CompensationRequestProtocol.Digest(actor.HouseId,actor.Id,customer,request,expected,consentId);
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        long revision=await InventoryInverseAuthority.AcquireAsync(db,tx,actor,customer,requestId,ct);
        var replay=await ForwardReplayMetadata(db,tx,actor,customer,requestId,ct);
        if(replay is not null)
        {
            await InventoryInverseAuthority.RequireReplayAsync(db,tx,actor,customer,replay,ct);
            await CompensationOperationSources.AuthorizeAsync(db,tx,actor,customer,replay,replay.Mode=="redo",true,ct);
            if(replay.RequestSha256!=digest||replay.DigestProfile!=CompensationRequestProtocol.DigestProfile)throw new DomainError(409,"request_id_reused");
            await using var lookup=Cmd(db,tx,"SELECT result_json::text FROM public.operation WHERE systemhaus_id=@h AND actor_id=@a AND request_id=@q AND request_hash=@hash",
                ("h",actor.HouseId),("a",actor.Id),("q",requestId),("hash",digest));
            string receipt=(string)(await lookup.ExecuteScalarAsync(ct)??throw InverseConflict());
            await PostgresStore.RequireCurrentSession(db,tx,actor,ct);await tx.CommitAsync(ct);return receipt;
        }
        await OperationCancellation.EnsureNotCanceled(db,tx,actor,requestId,digest,ct);
        var stored=await ReadStoredInversePreview(db,tx,actor,customer,consentId,true,ConsentIssuer,ct);
        var candidate=await PrepareInverse(db,tx,actor,customer,request,expected,revision,ct);
        if(candidate.Consent!=stored.Context||candidate.ReservedCount!=stored.ReservedCount)throw InverseConflict();
        Guid operation=Guid.NewGuid();await CompensationConsentStore.ConsumeAsync(db,tx,candidate.Consent,consentId,requestId,operation,digest,ct);
        if(candidate.Original.EvidenceKind=="group")
            await CompensationGroupTransition.ApplyAsync(db,tx,candidate.Evidence,candidate.Redo,candidate.GroupReserved,
                token=>ValidateInversePhysical(db,tx,actor,customer,candidate,token),ct);
        else
            await CompensationJournalTransition.ApplyAsync(db,tx,candidate.Evidence,candidate.Redo,
                token=>LockInverseScope(db,tx,candidate.Original,token),
                (after,token)=>ValidateInverseCurrent(db,tx,candidate,after,token),
                token=>ValidateInversePhysical(db,tx,actor,customer,candidate,token),ct);
        long next=checked(revision+1);var control=new{formatVersion=2,direction=candidate.Consent.Direction,originalOperationId=candidate.Original.OperationId,
            causalOperationId=candidate.Causal.OperationId,evidenceId=candidate.Evidence.EvidenceId,evidenceRootSha256=candidate.Original.EvidenceRootSha256,
            consentId,resourceId=candidate.Original.ResourceId};
        string result=JsonSerializer.Serialize(new{customerId=customer,revision=next,requestId,operationId=operation,result=control},Json);
        await Exec(db,tx,"UPDATE public.customer SET revision=@next WHERE systemhaus_id=@h AND id=@c",ct,("next",next),("h",actor.HouseId),("c",customer));
        await Exec(db,tx,"""
          INSERT INTO public.audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
          VALUES(@id,@h,@a,@q,@action,@resource,CAST(@before AS jsonb),CAST(@after AS jsonb))
          """,ct,("id",operation),("h",actor.HouseId),("a",actor.Id),("q",requestId),("action","inventory."+request.Type),("resource",candidate.Original.ResourceId),
            ("before",JsonSerializer.Serialize(new{customerId=customer,revision,data=control},Json)),
            ("after",JsonSerializer.Serialize(new{customerId=customer,revision=next,data=control},Json)));
        await Exec(db,tx,"INSERT INTO public.operation(systemhaus_id,actor_id,request_id,request_hash,result_json) VALUES(@h,@a,@q,@hash,CAST(@result AS jsonb))",ct,
            ("h",actor.HouseId),("a",actor.Id),("q",requestId),("hash",digest),("result",result));
        await CompensationOperationStore.PublishAsync(db,tx,new(actor.HouseId,customer,actor.Id,operation,requestId,candidate.Original.ResourceId,revision,next,
            candidate.Original.SourceCommand,candidate.Redo?"redo":"undo",candidate.Original.OperationId,candidate.Causal.OperationId,candidate.Evidence.EvidenceId,
            candidate.Original.EvidenceKind,candidate.Original.EvidenceRootSha256,CompensationRequestProtocol.DigestProfile,2,consentId,digest),ct);
        await ConsentIssuer.CommitAsync(candidate.Consent.Epoch,async token=>
        {
            await CompensationOperationSources.AuthorizeAsync(db,tx,actor,customer,candidate.Original,candidate.Redo,false,token);
            await InventoryInverseAuthority.RequireEffectAsync(db,tx,actor,customer,candidate.Original.SourceCommand,candidate.Redo,token);
            await CompensationConsentStore.ValidateBeforeCommitAsync(db,tx,candidate.Consent,consentId,requestId,operation,token);
        },token=>tx.CommitAsync(token),ct);return result;
    }
}
