using Npgsql;
using RackClick.Domain;
using System.Data;

namespace RackClick.Server;

/// <summary>Exact native-row transition, not inverse admission. The caller owns
/// authority, causal revision, consent/reservations and the complete scope union.
/// lockScope locks that union before delta locks; validateScope must not add locks.
/// Its bool denotes afterOriginal (Undo true→false, Redo false→true).</summary>
public static class CompensationJournalTransition
{
    public static async Task ApplyAsync(NpgsqlConnection db,NpgsqlTransaction tx,CompensationEvidenceContext identity,bool redo,
        Func<CancellationToken,Task> lockScope,Func<bool,CancellationToken,Task> validateScope,
        Func<CancellationToken,Task> validateTarget,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();ArgumentNullException.ThrowIfNull(lockScope);
        ArgumentNullException.ThrowIfNull(validateScope);ArgumentNullException.ThrowIfNull(validateTarget);
        if(db.State!=ConnectionState.Open||!ReferenceEquals(tx.Connection,db)||tx.IsolationLevel!=IsolationLevel.ReadCommitted)
            throw new DomainError(409,"compensation_transaction_invalid");
        CompensationEvidenceTransport.ValidateContext(identity);
        if(identity.RowSchemaProfile!=CompensationEvidenceTransport.JournalRowSchemaProfile||identity.EvidenceId!=identity.SourceOperationId)
            throw new DomainError(422,"compensation_journal_transition_evidence_invalid");
        await using(var ambient=new NpgsqlCommand("SELECT coalesce(current_setting('rackclick.compensation_journal_context',true),'')=''",db,tx))
            if(await ambient.ExecuteScalarAsync(ct)is not true)throw new DomainError(409,"compensation_journal_capture_active");
        string point="rcc_journal_apply_"+Guid.NewGuid().ToString("N");await tx.SaveAsync(point,ct);
        try
        {
            await CompensationJournalEvidenceRepository.VerifyAsync(db,tx,identity,ct);
            await lockScope(ct);
            await using(var locks=Command(db,tx,identity,"SELECT public.rc_comp_journal_transition_lock(@op,@h,@c,@a)"))
                await locks.ExecuteNonQueryAsync(ct);
            await validateScope(!redo,ct);
            await using(var apply=Command(db,tx,identity,"SELECT public.rc_comp_journal_transition_apply(@op,@h,@c,@a,@redo)"))
            {apply.Parameters.AddWithValue("redo",redo);await apply.ExecuteNonQueryAsync(ct);}
            await validateScope(redo,ct);await validateTarget(ct);
            // The physical validator is read-only. Still compare payload again
            // before returning; success is not inferred from a callback result.
            await using(var after=Command(db,tx,identity,"SELECT public.rc_comp_journal_transition_match(@op,@h,@c,@after)"))
            {
                after.Parameters.AddWithValue("after",redo);
                if(await after.ExecuteScalarAsync(ct)is not true)throw new DomainError(409,"compensation_state_conflict");
            }
            await tx.ReleaseAsync(point,ct);
        }
        catch(Exception original)
        {
            try{await tx.RollbackAsync(point,CancellationToken.None);await tx.ReleaseAsync(point,CancellationToken.None);}
            catch(Exception cleanup){throw new AggregateException("Journal transition rollback failed",original,cleanup);}
            if(original is PostgresException error)
            {
                if(error.SqlState=="P0002")throw new DomainError(404,"not_found");
                if(error.SqlState=="23514"&&error.MessageText=="compensation_journal_transition_evidence_invalid")
                    throw new DomainError(422,"compensation_journal_transition_evidence_invalid");
                if(error.SqlState=="40001")throw new DomainError(409,error.MessageText switch
                {"compensation_transaction_invalid"=>"compensation_transaction_invalid","compensation_journal_capture_active"=>"compensation_journal_capture_active",_=>"compensation_state_conflict"});
                if(error.SqlState is "23503" or "23505" or "23514")throw new DomainError(409,"compensation_state_conflict");
            }
            throw;
        }
    }
    private static NpgsqlCommand Command(NpgsqlConnection db,NpgsqlTransaction tx,CompensationEvidenceContext identity,string sql)
    {
        // sql is one of the three closed literals above. All external UUIDs and
        // direction values are parameters; native row values stay in PostgreSQL.
        var command=new NpgsqlCommand(sql,db,tx);command.Parameters.AddWithValue("op",identity.SourceOperationId);
        command.Parameters.AddWithValue("h",identity.SystemhausId);command.Parameters.AddWithValue("c",identity.CustomerId);
        command.Parameters.AddWithValue("a",identity.ActorId);return command;
    }
}
