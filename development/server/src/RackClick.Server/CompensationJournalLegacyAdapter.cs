using Npgsql;
using RackClick.Domain;
using System.Data;

namespace RackClick.Server;

/// <summary>Explicit post-hoc v1 audit supplement. The eligibility anchors are
/// observations made now, not proof that the old writer captured a row journal.
/// Context contains the unchanged fourteen-field native transport identity.</summary>
public sealed record CompensationJournalLegacyImport(CompensationEvidenceContext Identity,Guid EligibilityOperationId,
    Guid EligibilityRequestId,long EligibilityRevision,string LegacyAuditSha256)
{
    public const string CaptureKind="legacy_audit_supplement";
    public string Origin=>CaptureKind;
}

public static class CompensationJournalLegacyAdapter
{
    public static async Task<CompensationJournalLegacyImport> PrepareAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        Guid house,Guid customer,Guid actor,Guid originalOperation,Guid causalOperation,long currentRevision,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if(house==Guid.Empty||customer==Guid.Empty||actor==Guid.Empty||originalOperation==Guid.Empty||causalOperation==Guid.Empty
            ||currentRevision is <1 or long.MaxValue)throw new DomainError(422,"compensation_unsupported");
        if(db.State!=ConnectionState.Open||!ReferenceEquals(tx.Connection,db))throw new InvalidOperationException("Active caller transaction required");
        if(tx.IsolationLevel!=IsolationLevel.ReadCommitted)throw new DomainError(409,"compensation_isolation_invalid");
        string point="rcc_journal_legacy_"+Guid.NewGuid().ToString("N");await tx.SaveAsync(point,ct);
        try
        {
            CompensationJournalLegacyImport result;
            await using(var command=new NpgsqlCommand("""
              SELECT device_id,source_request_id,before_revision,after_revision,source_result_sha256,
                causal_request_id,eligibility_revision,legacy_audit_sha256
              FROM public.rc_comp_journal_legacy_ports_prepare(@h,@c,@a,@original,@causal,@revision)
              """,db,tx))
            {
                command.Parameters.AddWithValue("h",house);command.Parameters.AddWithValue("c",customer);command.Parameters.AddWithValue("a",actor);
                command.Parameters.AddWithValue("original",originalOperation);command.Parameters.AddWithValue("causal",causalOperation);
                command.Parameters.AddWithValue("revision",currentRevision);
                await using var row=await command.ExecuteReaderAsync(ct);
                if(!await row.ReadAsync(ct))throw new DomainError(422,"compensation_unsupported");
                // No old row, audit bundle, decimal conversion, assumed source
                // snapshot or browser provenance crosses this metadata boundary.
                var identity=new CompensationEvidenceContext(originalOperation,house,customer,actor,originalOperation,row.GetGuid(1),row.GetGuid(0),
                    "ports.update",CompensationEvidenceTransport.JournalRowSchemaProfile,row.GetInt64(2),row.GetInt64(3),row.GetString(4),"before.inventory_site",0);
                result=new(identity,causalOperation,row.GetGuid(5),row.GetInt64(6),row.GetString(7));
                if(await row.ReadAsync(ct))throw new DomainError(422,"compensation_unsupported");
            }
            await tx.ReleaseAsync(point,ct);return result;
        }
        catch(Exception original)
        {
            try{await tx.RollbackAsync(point,CancellationToken.None);await tx.ReleaseAsync(point,CancellationToken.None);}
            catch(Exception cleanup){throw new AggregateException("Legacy journal supplement rollback failed",original,cleanup);}
            if(original is PostgresException error)
            {
                if(error.SqlState=="P0002")throw new DomainError(404,"not_found");
                if(error.SqlState=="40001")throw new DomainError(409,error.MessageText switch
                {"compensation_not_latest"=>"compensation_not_latest","compensation_journal_capture_active"=>"compensation_journal_capture_active",
                    "compensation_evidence_exists"=>"compensation_evidence_exists",_=>"compensation_state_conflict"});
                if(error.SqlState=="23503")throw new DomainError(409,"compensation_state_conflict");
                if(error.SqlState is "23505" or "23514"||error.SqlState.StartsWith("22",StringComparison.Ordinal))
                    throw new DomainError(422,"compensation_unsupported");
            }
            throw;
        }
    }
}
