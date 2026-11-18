using Npgsql;
using RackClick.Domain;
using System.Data;

namespace RackClick.Server;

/// <summary>Legacy rows plus an explicitly current eligibility observation.
/// Not an authorization grant or a browser-supplied inventory snapshot.</summary>
public sealed record CompensationGroupLegacyImport(CompensationGroupEvidenceDraft Draft,Guid SourceRequest,
    long BeforeRevision,long AfterRevision,CompensationGroupLegacyBinding LegacyBinding);

public static class CompensationGroupLegacyAdapter
{
    public static async Task<CompensationGroupLegacyImport> PrepareAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        Guid house,Guid customer,Guid actor,Guid originalOperation,Guid causalOperation,long currentRevision,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if(house==Guid.Empty||customer==Guid.Empty||actor==Guid.Empty||originalOperation==Guid.Empty||causalOperation==Guid.Empty
            ||currentRevision is <1 or long.MaxValue)throw new DomainError(422,"compensation_unsupported");
        if(db.State!=ConnectionState.Open||!ReferenceEquals(tx.Connection,db))throw new InvalidOperationException("Active caller transaction required");
        Guid evidence=Guid.NewGuid();string point="rcc_group_legacy_"+Guid.NewGuid().ToString("N");await tx.SaveAsync(point,ct);
        try
        {
            CompensationGroupLegacyImport value;
            await using(var command=new NpgsqlCommand("""
              SELECT device_id,source_request_id,before_revision,after_revision,causal_request_id,legacy_audit_sha256
                FROM public.rc_comp_group_legacy_prepare(@evidence,@house,@customer,@actor,@original,@causal,@revision)
              """,db,tx))
            {
                command.Parameters.AddWithValue("evidence",evidence);command.Parameters.AddWithValue("house",house);
                command.Parameters.AddWithValue("customer",customer);command.Parameters.AddWithValue("actor",actor);
                command.Parameters.AddWithValue("original",originalOperation);command.Parameters.AddWithValue("causal",causalOperation);
                command.Parameters.AddWithValue("revision",currentRevision);
                await using var row=await command.ExecuteReaderAsync(ct);
                if(!await row.ReadAsync(ct))throw new DomainError(422,"compensation_unsupported");
                value=new(new(evidence,house,customer,row.GetGuid(0)),row.GetGuid(1),row.GetInt64(2),row.GetInt64(3),
                    new(causalOperation,row.GetGuid(4),currentRevision,row.GetString(5)));
                if(await row.ReadAsync(ct))throw new DomainError(422,"compensation_unsupported");
            }
            await tx.ReleaseAsync(point,ct);return value;
        }
        catch(Exception original)
        {
            try{await tx.RollbackAsync(point,CancellationToken.None);await tx.ReleaseAsync(point,CancellationToken.None);}
            catch(Exception cleanup){throw new AggregateException("Legacy supplement rollback failed",original,cleanup);}
            if(original is PostgresException error)
            {
                if(error.SqlState=="P0002")throw new DomainError(404,"not_found");
                if(error.SqlState=="40001")throw new DomainError(409,error.MessageText=="compensation_not_latest"?"compensation_not_latest":"compensation_state_conflict");
                if(error.SqlState is "23503")throw new DomainError(409,"compensation_state_conflict");
                if(error.SqlState is "23505" or "23514"||error.SqlState.StartsWith("22",StringComparison.Ordinal))
                    throw new DomainError(422,"compensation_unsupported");
            }
            throw;
        }
    }
}
