using Npgsql;
using System.Data;
using System.Text.Json;
using RackClick.Domain;

namespace RackClick.Server;

public sealed class CompensationJournalCapture
{
    internal CompensationJournalCapture(NpgsqlTransaction transaction,string savepoint,Guid house,Guid customer,Guid actor,Guid request,Guid operation,string command)
    {Transaction=transaction;Savepoint=savepoint;House=house;Customer=customer;Actor=actor;Request=request;Operation=operation;Command=command;}
    internal NpgsqlTransaction Transaction { get; }
    internal string Savepoint { get; }
    internal Guid House { get; }
    internal Guid Customer { get; }
    internal Guid Actor { get; }
    internal Guid Request { get; }
    internal Guid Operation { get; }
    internal string Command { get; }
    internal bool Finished { get; set; }
}
public sealed record CompensationJournalEvidencePublication(CompensationEvidenceContext Identity,CompensationJournalEvidenceDocumentManifest Document);

/// <summary>Original-operation capture and bounded transport only. Authority,
/// semantic scope selection, inverse eligibility and commit belong to the caller.</summary>
public static class CompensationJournalEvidenceRepository
{
    public static async Task<CompensationJournalEvidencePublication> SealLegacyAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationJournalLegacyImport import,CancellationToken ct)
    {
        Transaction(db,tx);ct.ThrowIfCancellationRequested();Require(import is not null);
        var identity=import.Identity;CompensationEvidenceTransport.ValidateContext(identity);
        Require(identity.EvidenceId==identity.SourceOperationId&&identity.SourceCommand=="ports.update"
            &&identity.RowSchemaProfile==CompensationEvidenceTransport.JournalRowSchemaProfile
            &&import.Origin==CompensationJournalLegacyImport.CaptureKind&&import.EligibilityOperationId!=Guid.Empty
            &&import.EligibilityRequestId!=Guid.Empty&&import.EligibilityRevision>=identity.AfterRevision
            &&import.EligibilityRevision<long.MaxValue&&import.LegacyAuditSha256 is{Length:64}
            &&import.LegacyAuditSha256.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f'));
        await using(var ambient=Cmd(db,tx,"SELECT coalesce(current_setting(@guc,true),'')=''",("guc",Guc)))
            if(await ambient.ExecuteScalarAsync(ct)is not true)throw new DomainError(409,"compensation_journal_capture_active");
        string point="rcc_legacy_seal_"+Guid.NewGuid().ToString("N");await tx.SaveAsync(point,ct);
        try
        {
            await using(var binding=Cmd(db,tx,"""
              SELECT 1 FROM inventory_compensation_journal_document j WHERE j.operation_id=@op
                AND j.systemhaus_id=@h AND j.customer_id=@c AND j.actor_id=@a AND j.request_id=@q AND j.resource_id=@resource
                AND j.command='ports.update' AND j.capture_kind='legacy_audit_supplement' AND j.capture_xid=pg_current_xact_id()
                AND j.before_revision=@before AND j.after_revision=@after AND j.source_result_sha256=@digest
                AND j.eligibility_operation_id=@causal AND j.eligibility_request_id=@causalRequest
                AND j.eligibility_revision=@fence AND j.legacy_audit_sha256=@legacy
              """,("op",identity.EvidenceId),("h",identity.SystemhausId),("c",identity.CustomerId),("a",identity.ActorId),
                ("q",identity.SourceRequestId),("resource",identity.ResourceId),("before",identity.BeforeRevision),("after",identity.AfterRevision),
                ("digest",identity.SourceResultSha256),("causal",import.EligibilityOperationId),("causalRequest",import.EligibilityRequestId),
                ("fence",import.EligibilityRevision),("legacy",import.LegacyAuditSha256)))
                if(await binding.ExecuteScalarAsync(ct)is not int)throw new DomainError(404,"not_found");
            var result=await SealPrepared(db,tx,identity,async(operation,token)=>
            {
                await using(var capture=Cmd(db,tx,"SELECT rc_comp_journal_capture_scope(@op)",("op",operation)))await capture.ExecuteScalarAsync(token);
                await using var valid=Cmd(db,tx,"SELECT rc_comp_journal_scope_valid(@op)",("op",operation));Require(await valid.ExecuteScalarAsync(token)is true);
            },ct);
            await tx.ReleaseAsync(point,ct);return result;
        }
        catch(Exception original)
        {
            try{await tx.RollbackAsync(point,CancellationToken.None);await tx.ReleaseAsync(point,CancellationToken.None);}
            catch(Exception cleanup){throw new AggregateException("Legacy evidence seal rollback failed",original,cleanup);}
            throw;
        }
    }
    private const string Guc="rackclick.compensation_journal_context";
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow};
    private static DomainError Invalid()=>new(422,"compensation_journal_evidence_invalid");
    private static void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)]bool condition){if(!condition)throw Invalid();}
    private static void Transaction(NpgsqlConnection db,NpgsqlTransaction tx)
    {
        if(db.State!=ConnectionState.Open||!ReferenceEquals(tx.Connection,db))throw new InvalidOperationException("Active caller transaction required");
        if(tx.IsolationLevel!=IsolationLevel.ReadCommitted)throw new DomainError(409,"compensation_isolation_invalid");
    }
    private static NpgsqlCommand Cmd(NpgsqlConnection db,NpgsqlTransaction tx,string sql,params(string,object)[]values)
    {var command=new NpgsqlCommand(sql,db,tx);foreach(var(n,v)in values)command.Parameters.AddWithValue(n,v);return command;}
    private static void Draft(NpgsqlConnection db,NpgsqlTransaction tx,CompensationJournalCapture draft)
    {Transaction(db,tx);Require(draft is not null&&ReferenceEquals(draft.Transaction,tx)&&!draft.Finished);}
    public static async Task<CompensationJournalCapture> BeginAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        Guid house,Guid customer,Guid actor,Guid request,Guid operation,string command,CancellationToken ct)
    {
        Transaction(db,tx);ct.ThrowIfCancellationRequested();
        Require(house!=Guid.Empty&&customer!=Guid.Empty&&actor!=Guid.Empty&&request!=Guid.Empty&&operation!=Guid.Empty);
        Require(InventoryCompensationEffects.Get(command).Kind!=CompensationEffectKind.ResolveCausal);
        await using(var active=Cmd(db,tx,"SELECT coalesce(current_setting(@guc,true),'')",("guc",Guc)))
            if(await active.ExecuteScalarAsync(ct)is not "")throw new DomainError(409,"compensation_capture_active");
        string savepoint="rcc_journal_"+Guid.NewGuid().ToString("N");await tx.SaveAsync(savepoint,ct);
        var draft=new CompensationJournalCapture(tx,savepoint,house,customer,actor,request,operation,command);
        try
        {
            await using var configure=Cmd(db,tx,"""
              SELECT set_config(@guc,jsonb_build_object('systemhausId',@h,'customerId',@c,'actorId',@a,'requestId',@q,
                'operationId',@op,'command',@command,'direction','original','transactionId',pg_current_xact_id()::text)::text,true)
              """,("guc",Guc),("h",house),("c",customer),("a",actor),("q",request),("op",operation),("command",command));
            await configure.ExecuteScalarAsync(ct);return draft;
        }
        catch{await Rollback(db,tx,draft);throw;}
    }
    public static async Task<CompensationJournalEvidencePublication> CompleteAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationJournalCapture draft,Guid resource,long beforeRevision,long afterRevision,
        Func<Guid,CancellationToken,Task> captureAnchors,CancellationToken ct)
    {
        Draft(db,tx,draft);
        try
        {
            ct.ThrowIfCancellationRequested();Require(captureAnchors is not null&&resource!=Guid.Empty&&beforeRevision>=1&&beforeRevision<long.MaxValue&&afterRevision==beforeRevision+1);
            string digest;
            await using(var receipt=Cmd(db,tx,"""
              SELECT encode(sha256(convert_to(o.result_json::text,'UTF8')),'hex') FROM operation o JOIN audit_event a
                ON a.systemhaus_id=o.systemhaus_id AND a.actor_id=o.actor_id AND a.request_id=o.request_id
              WHERE o.systemhaus_id=@h AND o.actor_id=@a AND o.request_id=@q AND a.id=@op AND a.resource_id=@resource
                AND a.action='inventory.'||@command AND a.before_json->'customerId'=to_jsonb(@c::uuid)
                AND a.after_json->'customerId'=to_jsonb(@c::uuid) AND a.before_json->'revision'=to_jsonb(@before::bigint)
                AND a.after_json->'revision'=to_jsonb(@after::bigint)
              """,("h",draft.House),("a",draft.Actor),("q",draft.Request),("op",draft.Operation),("resource",resource),
                ("command",draft.Command),("c",draft.Customer),("before",beforeRevision),("after",afterRevision)))
                digest=await receipt.ExecuteScalarAsync(ct)is string value?value:throw new DomainError(404,"not_found");
            await using(var header=Cmd(db,tx,"""
              INSERT INTO inventory_compensation_journal_document(operation_id,systemhaus_id,customer_id,actor_id,request_id,
                command,direction,context_json,row_schema_profile,resource_id,before_revision,after_revision,source_result_sha256,
                original_operation_id,causal_operation_id)
              VALUES(@op,@h,@c,@a,@q,@command,'original',current_setting(@guc)::jsonb,'inventory48',@resource,@before,@after,@digest,@op,@op)
              """,("op",draft.Operation),("h",draft.House),("c",draft.Customer),("a",draft.Actor),("q",draft.Request),
                ("command",draft.Command),("guc",Guc),("resource",resource),("before",beforeRevision),("after",afterRevision),("digest",digest)))
                await header.ExecuteNonQueryAsync(ct);
            await using(var valid=Cmd(db,tx,"SELECT rc_comp_journal_storage_valid(@op)",("op",draft.Operation)))Require(await valid.ExecuteScalarAsync(ct)is true);
            var identity=new CompensationEvidenceContext(draft.Operation,draft.House,draft.Customer,draft.Actor,draft.Operation,draft.Request,resource,
                draft.Command,CompensationEvidenceTransport.JournalRowSchemaProfile,beforeRevision,afterRevision,digest,"before.inventory_site",0);
            var result=await SealPrepared(db,tx,identity,captureAnchors,ct);
            // Keep SET LOCAL context: published raw header rejects any later inventory
            // mutation in this transaction; commit/rollback restores the connection.
            await tx.ReleaseAsync(draft.Savepoint,ct);draft.Finished=true;return result;
        }
        catch(Exception original)
        {
            try{await Rollback(db,tx,draft);}catch(Exception cleanup){throw new AggregateException("Journal capture rollback failed",original,cleanup);}
            throw;
        }
    }
    public static async Task AbortAsync(NpgsqlConnection db,NpgsqlTransaction tx,CompensationJournalCapture draft,CancellationToken ct)
    {Draft(db,tx,draft);await Rollback(db,tx,draft);ct.ThrowIfCancellationRequested();}
    private static async Task Rollback(NpgsqlConnection db,NpgsqlTransaction tx,CompensationJournalCapture draft)
    {Transaction(db,tx);await tx.RollbackAsync(draft.Savepoint,CancellationToken.None);await tx.ReleaseAsync(draft.Savepoint,CancellationToken.None);draft.Finished=true;}

    // Compare the complete native post-image for every touched typed key. Global
    // keys detect a replacement in a different scope without exposing its data.
    private static async Task RequireLive(NpgsqlConnection db,NpgsqlTransaction tx,Guid operation,CancellationToken ct)
    {
        await using var query=Cmd(db,tx,"SELECT rc_comp_journal_live_valid(@op)",("op",operation));Require(await query.ExecuteScalarAsync(ct)is true);
    }
    private static async Task<CompensationJournalEvidencePublication> SealPrepared(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationEvidenceContext identity,Func<Guid,CancellationToken,Task> captureAnchors,CancellationToken ct)
    {
        Guid operation=identity.SourceOperationId;await RequireLive(db,tx,operation,ct);
        await using(var capture=Cmd(db,tx,"SELECT rc_comp_journal_capture_rows(@op)",("op",operation)))await capture.ExecuteScalarAsync(ct);
        await captureAnchors(operation,ct);await RequireLive(db,tx,operation,ct);
        await using(var source=Cmd(db,tx,"SELECT rc_comp_journal_rows_source_valid(@op)",("op",operation)))Require(await source.ExecuteScalarAsync(ct)is true);
        var manifests=new List<CompensationEvidenceManifest>(36);
        foreach(string section in CompensationEvidenceTransport.JournalSections)
        {
            long count=await RowCount(db,tx,operation,section,ct);var context=identity with{Section=section,RowCount=count};
            await using var stream=new RowsStream(db,tx,operation,section,count);
            manifests.Add(await CompensationEvidenceStore.WriteAsync(db,tx,context,stream,ct));
        }
        var document=CompensationJournalEvidenceDocument.Create(manifests);
        await using(var publish=Cmd(db,tx,"""
          INSERT INTO inventory_compensation_journal_rows_document(evidence_id,source_operation_id,systemhaus_id,customer_id,actor_id,
            source_request_id,resource_id,source_command,before_revision,after_revision,source_result_sha256,row_schema_profile,root_sha256)
          VALUES(@op,@op,@h,@c,@a,@q,@resource,@command,@before,@after,@digest,'inventory48-journal-v2',@root)
          """,("op",operation),("h",identity.SystemhausId),("c",identity.CustomerId),("a",identity.ActorId),("q",identity.SourceRequestId),
            ("resource",identity.ResourceId),("command",identity.SourceCommand),("before",identity.BeforeRevision),("after",identity.AfterRevision),
            ("digest",identity.SourceResultSha256),("root",document.RootSha256)))await publish.ExecuteNonQueryAsync(ct);
        return await VerifyAsync(db,tx,document.Sections[0].Context,ct);
    }
    public static async Task<CompensationJournalEvidencePublication> VerifyAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationEvidenceContext expected,CancellationToken ct)
    {
        Transaction(db,tx);ct.ThrowIfCancellationRequested();CompensationEvidenceTransport.ValidateContext(expected);
        Require(expected.RowSchemaProfile==CompensationEvidenceTransport.JournalRowSchemaProfile);
        string root;
        await using(var query=Cmd(db,tx,"""
          SELECT root_sha256 FROM inventory_compensation_journal_rows_document WHERE evidence_id=@op AND source_operation_id=@source
            AND systemhaus_id=@h AND customer_id=@c AND actor_id=@a AND source_request_id=@q AND resource_id=@resource
            AND source_command=@command AND before_revision=@before AND after_revision=@after AND source_result_sha256=@digest
            AND row_schema_profile=@profile
          """,("op",expected.EvidenceId),("source",expected.SourceOperationId),("h",expected.SystemhausId),("c",expected.CustomerId),("a",expected.ActorId),
            ("q",expected.SourceRequestId),("resource",expected.ResourceId),("command",expected.SourceCommand),("before",expected.BeforeRevision),
            ("after",expected.AfterRevision),("digest",expected.SourceResultSha256),("profile",expected.RowSchemaProfile)))
            root=await query.ExecuteScalarAsync(ct)is string value?value:throw new DomainError(404,"not_found");
        await using(var valid=Cmd(db,tx,"SELECT rc_comp_journal_rows_storage_valid(@op)",("op",expected.EvidenceId)))Require(await valid.ExecuteScalarAsync(ct)is true);
        var manifests=new List<CompensationEvidenceManifest>(36);
        foreach(string section in CompensationEvidenceTransport.JournalSections)
        {
            CompensationEvidenceManifest manifest;
            await using(var query=Cmd(db,tx,"SELECT context_json::text,byte_length,part_count,root_sha256 FROM inventory_compensation_evidence_manifest WHERE evidence_id=@op AND section=@section",("op",expected.EvidenceId),("section",section)))
            await using(var row=await query.ExecuteReaderAsync(ct))
            {
                Require(await row.ReadAsync(ct));var context=JsonSerializer.Deserialize<CompensationEvidenceContext>(row.GetString(0),Json)??throw Invalid();
                Require(context with{Section=expected.Section,RowCount=expected.RowCount}==expected);
                manifest=new(context,row.GetInt64(1),row.GetInt32(2),row.GetString(3));
            }
            CompensationEvidenceTransport.ValidateContext(manifest.Context);
            await using var stream=new RowsStream(db,tx,expected.EvidenceId,section,manifest.Context.RowCount);
            var regenerated=await CompensationEvidenceTransport.WriteAsync(manifest.Context,stream,(_,_)=>Task.CompletedTask,ct);
            Require(regenerated==manifest);manifests.Add(manifest);
        }
        var document=new CompensationJournalEvidenceDocumentManifest(manifests.AsReadOnly(),root);
        await CompensationJournalEvidenceDocument.VerifyAsync(document,(section,token)=>ReadParts(db,tx,expected.EvidenceId,section,token),ct);
        return new(document.Sections[0].Context,document);
    }
    private static async Task<long> RowCount(NpgsqlConnection db,NpgsqlTransaction tx,Guid operation,string section,CancellationToken ct)
    {await using var query=Cmd(db,tx,"SELECT count(*) FROM inventory_compensation_journal_rows_row WHERE evidence_id=@op AND section=@section",("op",operation),("section",section));return(long)(await query.ExecuteScalarAsync(ct))!;}
    private static async IAsyncEnumerable<CompensationEvidencePart> ReadParts(NpgsqlConnection db,NpgsqlTransaction tx,Guid operation,string section,
        [System.Runtime.CompilerServices.EnumeratorCancellation]CancellationToken ct)
    {
        int index=0;
        while(true)
        {
            CompensationEvidencePart? part=null;
            await using(var query=Cmd(db,tx,"SELECT data,part_sha256 FROM inventory_compensation_evidence_part WHERE evidence_id=@op AND section=@section AND part_index=@i",("op",operation),("section",section),("i",index)))
            await using(var row=await query.ExecuteReaderAsync(ct))if(await row.ReadAsync(ct))part=new(index,row.GetFieldValue<byte[]>(0),row.GetString(1));
            if(part is null)yield break;Require(part.Data.Length is>=1 and<=65536);yield return part;index=checked(index+1);
        }
    }
    private sealed class RowsStream(NpgsqlConnection db,NpgsqlTransaction tx,Guid operation,string section,long rows):Stream
    {
        private byte[] current=[];private int position,partIndex,partCount;private long rowIndex;private bool started,finished;
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken cancellationToken=default)
        {
            cancellationToken.ThrowIfCancellationRequested();int written=0;
            while(written<buffer.Length)
            {
                if(position<current.Length){int n=Math.Min(buffer.Length-written,current.Length-position);current.AsMemory(position,n).CopyTo(buffer[written..]);position+=n;written+=n;continue;}
                if(finished)break;position=0;
                if(!started){started=true;current=[(byte)'['];continue;}
                if(partCount>0&&partIndex==partCount){rowIndex=checked(rowIndex+1);partIndex=partCount=0;current=[(byte)(rowIndex<rows?',':']')];finished=rowIndex==rows;continue;}
                if(rowIndex==rows){current=[(byte)']'];finished=true;continue;}
                await using(var query=Cmd(db,tx,"""
                  SELECT p.data,r.part_count FROM inventory_compensation_journal_rows_part p
                  JOIN inventory_compensation_journal_rows_row r USING(evidence_id,phase,table_name,row_index)
                  WHERE p.evidence_id=@op AND r.section=@section AND p.row_index=@row AND p.part_index=@part
                  """,("op",operation),("section",section),("row",rowIndex),("part",partIndex)))
                await using(var row=await query.ExecuteReaderAsync(cancellationToken))
                {Require(await row.ReadAsync(cancellationToken));current=row.GetFieldValue<byte[]>(0);Require(current.Length is>=1 and<=65536);int n=row.GetInt32(1);Require(n>0&&(partCount==0||partCount==n));partCount=n;partIndex=checked(partIndex+1);}
            }
            return written;
        }
        public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;
        public override long Length=>throw new NotSupportedException();public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
        public override int Read(byte[] b,int o,int c)=>throw new NotSupportedException();public override void Flush()=>throw new NotSupportedException();
        public override long Seek(long o,SeekOrigin s)=>throw new NotSupportedException();public override void SetLength(long v)=>throw new NotSupportedException();public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();
    }
}
