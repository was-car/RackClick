using Npgsql;
using System.Data;
using System.Text.Json;
using RackClick.Domain;

namespace RackClick.Server;

public sealed record CompensationGroupEvidenceDraft(Guid EvidenceId,Guid SystemhausId,Guid CustomerId,Guid DeviceId);
public sealed record CompensationGroupEvidencePublication(CompensationEvidenceContext Identity,CompensationGroupEvidenceDocumentManifest Document);
public sealed record CompensationGroupLegacyBinding(Guid CausalOperationId,Guid CausalRequestId,long EligibilityRevision,string LegacyAuditSha256);

/// <summary>Server-owned canonical row capture and bounded section transport.
/// Caller owns authorization, locking, original mutation, receipt and transaction.</summary>
public static class CompensationGroupEvidenceRepository
{
    public static Task<CompensationGroupEvidencePublication> SealLegacyAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationGroupEvidenceDraft draft,Guid actor,Guid operation,Guid request,long beforeRevision,long afterRevision,
        CompensationGroupLegacyBinding binding,CancellationToken ct)
    {
        Require(binding is not null&&binding.CausalOperationId!=Guid.Empty&&binding.CausalRequestId!=Guid.Empty
            &&binding.EligibilityRevision>=afterRevision&&binding.EligibilityRevision<long.MaxValue
            &&binding.LegacyAuditSha256 is{Length:64}&&binding.LegacyAuditSha256.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f'));
        return SealCore(db,tx,draft,actor,operation,request,beforeRevision,afterRevision,binding,ct);
    }
    private static readonly string[] Sections=["beforeGroups","afterGroups","beforePorts","afterPorts","beforeConnections","afterConnections",
        "beforeConnectionEndpoints","afterConnectionEndpoints","deviceAnchor","externalPortAnchors","externalGroupAnchors","externalDeviceAnchors"];
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow};
    private static DomainError Invalid()=>new(422,"compensation_group_evidence_invalid");
    private static void Require(bool value){if(!value)throw Invalid();}
    private static void Transaction(NpgsqlConnection db,NpgsqlTransaction tx,CancellationToken ct)
    {ct.ThrowIfCancellationRequested();if(db.State!=ConnectionState.Open||!ReferenceEquals(tx.Connection,db))throw new InvalidOperationException("Active caller transaction required");}
    private static NpgsqlCommand Command(NpgsqlConnection db,NpgsqlTransaction tx,string sql,params(string,object)[]values)
    {var command=new NpgsqlCommand(sql,db,tx);foreach(var (name,value)in values)command.Parameters.AddWithValue(name,value);return command;}
    private static async Task<T> Savepoint<T>(NpgsqlConnection db,NpgsqlTransaction tx,CancellationToken ct,Func<Task<T>> action)
    {
        Transaction(db,tx,ct);string name="rcc_group_"+Guid.NewGuid().ToString("N");await tx.SaveAsync(name,ct);
        try{var value=await action();await tx.ReleaseAsync(name,ct);return value;}
        catch(Exception original)
        {
            try{await tx.RollbackAsync(name,CancellationToken.None);await tx.ReleaseAsync(name,CancellationToken.None);}
            catch(Exception cleanup){throw new AggregateException("Group evidence rollback failed",original,cleanup);}
            if(original is PostgresException{SqlState:"23505"})throw new DomainError(409,"compensation_evidence_exists");
            throw;
        }
    }
    public static Task<CompensationGroupEvidenceDraft> CaptureBeforeAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        Guid house,Guid customer,Guid device,CancellationToken ct)=>Savepoint(db,tx,ct,async()=>
    {
        Require(house!=Guid.Empty&&customer!=Guid.Empty&&device!=Guid.Empty);
        await using(var exists=Command(db,tx,"SELECT EXISTS(SELECT 1 FROM inventory_device WHERE systemhaus_id=@h AND customer_id=@c AND id=@d)",("h",house),("c",customer),("d",device)))
            if(await exists.ExecuteScalarAsync(ct)is not true)throw new DomainError(404,"not_found");
        var draft=new CompensationGroupEvidenceDraft(Guid.NewGuid(),house,customer,device);
        foreach(string section in new[]{"beforeGroups","beforePorts","beforeConnections","beforeConnectionEndpoints","deviceAnchor","externalPortAnchors","externalGroupAnchors","externalDeviceAnchors"})
            await CaptureSection(db,tx,draft,section,ct);
        return draft;
    });
    public static async Task CaptureAfterAsync(NpgsqlConnection db,NpgsqlTransaction tx,CompensationGroupEvidenceDraft draft,
        CancellationToken ct)=>await Savepoint(db,tx,ct,async()=>
    {
        foreach(string section in new[]{"afterGroups","afterPorts","afterConnections","afterConnectionEndpoints"})await CaptureSection(db,tx,draft,section,ct);
        return true;
    });
    private static string IncidentConnections=>"""
       EXISTS(SELECT 1 FROM inventory_connection_endpoint e JOIN inventory_port p
         ON p.systemhaus_id=e.systemhaus_id AND p.customer_id=e.customer_id AND p.id=e.port_id
         WHERE e.systemhaus_id=@h AND e.customer_id=@c AND e.connection_id=t.id AND p.device_id=@d)
       """;
    private static async Task CaptureSection(NpgsqlConnection db,NpgsqlTransaction tx,CompensationGroupEvidenceDraft draft,string section,CancellationToken ct)
    {
        // Every identifier/expression below is a closed internal literal; only UUID
        // and section values become parameters. No table comes from request data.
        string table,where,body="to_jsonb(t)",key="t.id",ordinal="(-1)::smallint";
        string scope="t.systemhaus_id=@h AND t.customer_id=@c";
        switch(section)
        {
            case "beforeGroups":case "afterGroups":table="inventory_port_group";where=scope+" AND t.device_id=@d";break;
            case "beforePorts":case "afterPorts":table="inventory_port";where=scope+" AND t.device_id=@d";break;
            case "beforeConnections":case "afterConnections":
                table="inventory_connection";where=scope+" AND "+IncidentConnections;
                body="to_jsonb(t)||jsonb_build_object('created_at',to_char(t.created_at AT TIME ZONE 'UTC','YYYY-MM-DD\"T\"HH24:MI:SS.US\"+00:00\"'))";break;
            case "beforeConnectionEndpoints":case "afterConnectionEndpoints":
                table="inventory_connection_endpoint";key="t.connection_id";ordinal="t.ordinal";
                where=scope+" "+"""
                   AND EXISTS(SELECT 1 FROM inventory_connection_endpoint e JOIN inventory_port p
                     ON p.systemhaus_id=e.systemhaus_id AND p.customer_id=e.customer_id AND p.id=e.port_id
                     WHERE e.systemhaus_id=@h AND e.customer_id=@c AND e.connection_id=t.connection_id AND p.device_id=@d)
                   """;break;
            case "deviceAnchor":table="inventory_device";where=scope+" AND t.id=@d";break;
            case "externalPortAnchors":table="inventory_port";where=scope+" "+"""
                  AND t.device_id<>@d AND EXISTS(SELECT 1 FROM inventory_compensation_group_row e
                    WHERE e.evidence_id=@ev AND e.section='beforeConnectionEndpoints' AND (e.row_data->>'port_id')::uuid=t.id)
                  """;break;
            case "externalGroupAnchors":table="inventory_port_group";where=scope+" "+"""
                  AND t.device_id<>@d AND EXISTS(SELECT 1 FROM inventory_compensation_group_row e
                    WHERE e.evidence_id=@ev AND e.section='externalPortAnchors' AND (e.row_data->>'group_id')::uuid=t.id)
                  """;break;
            case "externalDeviceAnchors":table="inventory_device";where=scope+" "+"""
                  AND t.id<>@d AND EXISTS(SELECT 1 FROM inventory_compensation_group_row e
                    WHERE e.evidence_id=@ev AND e.section='externalGroupAnchors' AND (e.row_data->>'device_id')::uuid=t.id)
                  """;break;
            default:throw Invalid();
        }
        await using(var countProbe=Command(db,tx,$"SELECT count(*) FROM {table} t WHERE {where}",
            ("ev",draft.EvidenceId),("h",draft.SystemhausId),("c",draft.CustomerId),("d",draft.DeviceId)))
            Require((long)(await countProbe.ExecuteScalarAsync(ct))!<=MaximumRows(section));
        await using(var insert=Command(db,tx,$"""
          WITH captured AS MATERIALIZED(SELECT {body} AS body,{key} AS row_key,{ordinal} AS ord FROM {table} t WHERE {where}),
          sized AS(SELECT (row_number()OVER(ORDER BY row_key,ord)-1)::integer AS idx,row_key,ord,body,
             octet_length(convert_to(body::text,'UTF8'))::bigint AS bytes FROM captured)
          INSERT INTO inventory_compensation_group_row(evidence_id,section,row_index,row_id,row_ordinal,row_data,row_byte_length,row_part_count)
          SELECT @ev,@section,idx,row_key,ord,body,bytes,((bytes+65535)/65536)::integer FROM sized
          """,("ev",draft.EvidenceId),("section",section),("h",draft.SystemhausId),("c",draft.CustomerId),("d",draft.DeviceId)))
            await insert.ExecuteNonQueryAsync(ct);
        int count=await RowCount(db,tx,draft.EvidenceId,section,ct);
        // One canonical row at a time: never materialize all row values/bytes in a
        // common CTE or convert a large row again for each of its fragments.
        for(int row=0;row<count;row++)
        {
            await using var parts=Command(db,tx,"""
              WITH canonical AS MATERIALIZED(SELECT row_part_count,convert_to(row_data::text,'UTF8') AS bytes
                FROM inventory_compensation_group_row WHERE evidence_id=@ev AND section=@section AND row_index=@row)
              INSERT INTO inventory_compensation_group_row_part(evidence_id,section,row_index,part_index,data)
              SELECT @ev,@section,@row,n,substring(bytes,n*65536+1,65536) FROM canonical CROSS JOIN LATERAL generate_series(0,row_part_count-1)n
              """,("ev",draft.EvidenceId),("section",section),("row",row));
            await parts.ExecuteNonQueryAsync(ct);
        }
    }
    private static async Task<int> RowCount(NpgsqlConnection db,NpgsqlTransaction tx,Guid evidence,string section,CancellationToken ct)
    {
        await using var command=Command(db,tx,"SELECT count(*) FROM inventory_compensation_group_row WHERE evidence_id=@ev AND section=@section",("ev",evidence),("section",section));
        long count=(long)(await command.ExecuteScalarAsync(ct))!;
        int maximum=MaximumRows(section);
        Require(count>=0&&count<=maximum);return(int)count;
    }
    private static int MaximumRows(string section)=>section switch
    {"beforeGroups"or"afterGroups"=>32,"deviceAnchor"=>1,"beforeConnectionEndpoints"or"afterConnectionEndpoints"=>6144,_=>3072};
    private static async Task RequireSource(NpgsqlConnection db,NpgsqlTransaction tx,CompensationGroupEvidenceDraft draft,CancellationToken ct)
    {
        await using var command=Command(db,tx,"SELECT rc_comp_group_source_valid(@ev,@h,@c,@d)",("ev",draft.EvidenceId),("h",draft.SystemhausId),("c",draft.CustomerId),("d",draft.DeviceId));
        Require(await command.ExecuteScalarAsync(ct)is true);
    }
    public static Task<CompensationGroupEvidencePublication> SealAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationGroupEvidenceDraft draft,Guid actor,Guid operation,Guid request,long beforeRevision,long afterRevision,
        CancellationToken ct)=>SealCore(db,tx,draft,actor,operation,request,beforeRevision,afterRevision,null,ct);
    private static Task<CompensationGroupEvidencePublication> SealCore(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationGroupEvidenceDraft draft,Guid actor,Guid operation,Guid request,long beforeRevision,long afterRevision,
        CompensationGroupLegacyBinding? legacy,CancellationToken ct)=>Savepoint(db,tx,ct,async()=>
    {
        await RequireSource(db,tx,draft,ct);
        string digest;
        await using(var original=Command(db,tx,"""
           SELECT encode(sha256(convert_to(o.result_json::text,'UTF8')),'hex') FROM operation o JOIN audit_event a
             ON a.systemhaus_id=o.systemhaus_id AND a.actor_id=o.actor_id AND a.request_id=o.request_id
           WHERE o.systemhaus_id=@h AND o.actor_id=@actor AND o.request_id=@request AND a.id=@operation
             AND a.resource_id=@d AND a.action='inventory.device.editPortGroups'
           """,("h",draft.SystemhausId),("actor",actor),("request",request),("operation",operation),("d",draft.DeviceId)))
            digest=await original.ExecuteScalarAsync(ct)is string value?value:throw new DomainError(404,"not_found");
        var identity=new CompensationEvidenceContext(draft.EvidenceId,draft.SystemhausId,draft.CustomerId,actor,operation,request,draft.DeviceId,
            "device.editPortGroups","inventory48",beforeRevision,afterRevision,digest,"beforeGroups",0);
        var manifests=new List<CompensationEvidenceManifest>(12);
        foreach(string section in Sections)
        {
            int count=await RowCount(db,tx,draft.EvidenceId,section,ct);var context=identity with{Section=section,RowCount=count};
            await using var stream=new SourceRowsStream(db,tx,draft.EvidenceId,section,count);
            manifests.Add(await CompensationEvidenceStore.WriteAsync(db,tx,context,stream,ct));
        }
        var document=CompensationGroupEvidenceDocument.Create(manifests);
        string bindingColumns=legacy is null?"":",eligibility_revision,legacy_audit_sha256,eligibility_operation_id,eligibility_request_id";
        string bindingValues=legacy is null?"":",@eligibility,@legacyDigest,@causal,@causalRequest";
        var parameters=new List<(string,object)>{("ev",draft.EvidenceId),("h",draft.SystemhausId),("c",draft.CustomerId),("actor",actor),("d",draft.DeviceId),
          ("operation",operation),("request",request),("before",beforeRevision),("after",afterRevision),("digest",digest),("root",document.RootSha256),("kind",legacy is null?"original":"legacy_supplement")};
        if(legacy is not null)parameters.AddRange([("eligibility",legacy.EligibilityRevision),("legacyDigest",legacy.LegacyAuditSha256),("causal",legacy.CausalOperationId),("causalRequest",legacy.CausalRequestId)]);
        await using(var publish=Command(db,tx,$"""
          INSERT INTO inventory_compensation_group_document(evidence_id,systemhaus_id,customer_id,actor_id,resource_id,
            source_operation_id,source_request_id,source_command,row_schema_profile,before_revision,after_revision,
            source_result_sha256,root_sha256,capture_kind{bindingColumns})
          VALUES(@ev,@h,@c,@actor,@d,@operation,@request,'device.editPortGroups','inventory48',@before,@after,@digest,@root,@kind{bindingValues})
          """,parameters.ToArray()))
            await publish.ExecuteNonQueryAsync(ct);
        return await VerifyAsync(db,tx,document.Sections[0].Context,ct);
    });

    public static async Task<CompensationGroupEvidencePublication> VerifyAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationEvidenceContext expected,CancellationToken ct)
    {
        Transaction(db,tx,ct);CompensationEvidenceTransport.ValidateContext(expected);
        string root,kind;
        await using(var query=Command(db,tx,"""
          SELECT root_sha256,capture_kind FROM inventory_compensation_group_document
          WHERE evidence_id=@ev AND systemhaus_id=@h AND customer_id=@c AND actor_id=@actor AND resource_id=@d
           AND source_operation_id=@operation AND source_request_id=@request AND source_result_sha256=@digest
           AND before_revision=@before AND after_revision=@after AND source_command=@command AND row_schema_profile=@profile
          """,("ev",expected.EvidenceId),("h",expected.SystemhausId),("c",expected.CustomerId),("actor",expected.ActorId),("d",expected.ResourceId),
          ("operation",expected.SourceOperationId),("request",expected.SourceRequestId),("digest",expected.SourceResultSha256),
          ("before",expected.BeforeRevision),("after",expected.AfterRevision),("command",expected.SourceCommand),("profile",expected.RowSchemaProfile)))
        await using(var row=await query.ExecuteReaderAsync(ct))
        {
            if(!await row.ReadAsync(ct))throw new DomainError(404,"not_found");root=row.GetString(0);kind=row.GetString(1);
        }
        await using(var guard=Command(db,tx,"SELECT rc_comp_group_storage_valid(@ev)",("ev",expected.EvidenceId)))
            Require(await guard.ExecuteScalarAsync(ct)is true);
        await using(var graph=Command(db,tx,"SELECT rc_comp_group_graph_valid(@ev)",("ev",expected.EvidenceId)))
            Require(await graph.ExecuteScalarAsync(ct)is true);
        if(kind=="legacy_supplement")
        {
            await using var legacy=Command(db,tx,"SELECT rc_comp_group_legacy_binding_valid(@ev)",("ev",expected.EvidenceId));
            Require(await legacy.ExecuteScalarAsync(ct)is true);
        }
        else Require(kind=="original");
        var manifests=new List<CompensationEvidenceManifest>(12);
        foreach(string section in Sections)
        {
            CompensationEvidenceManifest manifest;
            await using(var query=Command(db,tx,"SELECT context_json::text,byte_length,part_count,root_sha256 FROM inventory_compensation_evidence_manifest WHERE evidence_id=@ev AND section=@s",("ev",expected.EvidenceId),("s",section)))
            await using(var row=await query.ExecuteReaderAsync(ct))
            {
                Require(await row.ReadAsync(ct));
                var context=JsonSerializer.Deserialize<CompensationEvidenceContext>(row.GetString(0),Json)??throw Invalid();
                Require(context with{Section=expected.Section,RowCount=expected.RowCount}==expected);
                manifest=new(context,row.GetInt64(1),row.GetInt32(2),row.GetString(3));
            }
            CompensationEvidenceTransport.ValidateContext(manifest.Context);
            await using var stream=new SourceRowsStream(db,tx,expected.EvidenceId,section,checked((int)manifest.Context.RowCount));
            var regenerated=await CompensationEvidenceTransport.WriteAsync(manifest.Context,stream,(_,_)=>Task.CompletedTask,ct);
            Require(regenerated==manifest);manifests.Add(manifest);
        }
        var document=new CompensationGroupEvidenceDocumentManifest(manifests.AsReadOnly(),root);
        await CompensationGroupEvidenceDocument.VerifyAsync(document,(section,token)=>ReadParts(db,tx,expected.EvidenceId,section,token),ct);
        return new(document.Sections[0].Context,document);
    }
    private static async IAsyncEnumerable<CompensationEvidencePart> ReadParts(NpgsqlConnection db,NpgsqlTransaction tx,Guid evidence,string section,
        [System.Runtime.CompilerServices.EnumeratorCancellation]CancellationToken ct)
    {
        int index=0;
        while(true)
        {
            CompensationEvidencePart? part=null;
            await using(var query=Command(db,tx,"SELECT data,part_sha256 FROM inventory_compensation_evidence_part WHERE evidence_id=@ev AND section=@s AND part_index=@i",("ev",evidence),("s",section),("i",index)))
            await using(var row=await query.ExecuteReaderAsync(ct))
                if(await row.ReadAsync(ct))part=new(index,row.GetFieldValue<byte[]>(0),row.GetString(1));
            if(part is null)yield break;
            Require(part.Data.Length is>=1 and<=65536);yield return part;index=checked(index+1);
        }
    }
    private sealed class SourceRowsStream(NpgsqlConnection db,NpgsqlTransaction tx,Guid evidence,string section,int rows):Stream
    {
        private byte[] current=[];private int position,rowIndex,partIndex,partCount;private bool started,finished;
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken cancellationToken=default)
        {
            cancellationToken.ThrowIfCancellationRequested();int written=0;
            while(written<buffer.Length)
            {
                if(position<current.Length)
                {int take=Math.Min(buffer.Length-written,current.Length-position);current.AsMemory(position,take).CopyTo(buffer[written..]);written+=take;position+=take;continue;}
                if(finished)break;
                position=0;
                if(!started){started=true;current=[(byte)'['];continue;}
                if(partCount>0&&partIndex==partCount)
                {rowIndex++;partIndex=partCount=0;current=[(byte)(rowIndex<rows?',':']')];if(rowIndex==rows)finished=true;continue;}
                if(rowIndex==rows){current=[(byte)']'];finished=true;continue;}
                await using(var query=Command(db,tx,"""
                  SELECT p.data,r.row_part_count FROM inventory_compensation_group_row_part p
                   JOIN inventory_compensation_group_row r USING(evidence_id,section,row_index)
                   WHERE p.evidence_id=@ev AND p.section=@s AND p.row_index=@row AND p.part_index=@part
                  """,("ev",evidence),("s",section),("row",rowIndex),("part",partIndex)))
                await using(var record=await query.ExecuteReaderAsync(cancellationToken))
                {
                    Require(await record.ReadAsync(cancellationToken));current=record.GetFieldValue<byte[]>(0);
                    Require(current.Length is>=1 and<=65536);int count=record.GetInt32(1);Require(count>0&&(partCount==0||partCount==count));partCount=count;partIndex++;
                } // Reader closed before a transport callback can write on this connection.
            }
            return written;
        }
        public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;
        public override long Length=>throw new NotSupportedException();public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
        public override void Flush()=>throw new NotSupportedException();public override int Read(byte[] b,int o,int c)=>throw new NotSupportedException();
        public override long Seek(long o,SeekOrigin s)=>throw new NotSupportedException();public override void SetLength(long v)=>throw new NotSupportedException();public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();
    }
}
