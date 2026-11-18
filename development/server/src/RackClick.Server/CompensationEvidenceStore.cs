using Npgsql;
using NpgsqlTypes;
using RackClick.Domain;
using System.Data;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace RackClick.Server;

/// <summary>
/// Transactional storage/transport integrity for ONE section. Not a row parser,
/// authorization decision, complete evidence root, or inverse executor.
/// The caller supplies its authenticated, server-resolved expected context and
/// owns the transaction/commit. Normal deferred component constraints are required.
/// These component tables are not yet registered in product migrations/installers.
/// </summary>
public static class CompensationEvidenceStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<CompensationEvidenceManifest> WriteAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationEvidenceContext context,Stream source,CancellationToken ct)
    {
        RequireTransaction(db,tx); CompensationEvidenceTransport.ValidateContext(context);
        string savepoint="rcc_evidence_"+Guid.NewGuid().ToString("N");
        await tx.SaveAsync(savepoint,ct);
        try
        {
            // Deliberately global by typed evidence key: never adopt or rewrite another context.
            await using(var exists=new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM inventory_compensation_evidence_manifest WHERE evidence_id=@id AND section=@section)",db,tx))
            {
                Key(exists,context);
                if(await exists.ExecuteScalarAsync(ct)is true)throw new DomainError(409,"compensation_evidence_exists");
            }
            var manifest=await CompensationEvidenceTransport.WriteAsync(context,source,async(part,cancellation)=>
            {
                await using var insert=new NpgsqlCommand("""
                  INSERT INTO inventory_compensation_evidence_part(evidence_id,section,part_index,data,part_sha256)
                  VALUES(@id,@section,@index,@data,@sha)
                  """,db,tx);
                Key(insert,context);insert.Parameters.AddWithValue("index",part.Index);
                insert.Parameters.AddWithValue("data",NpgsqlDbType.Bytea,part.Data);
                insert.Parameters.AddWithValue("sha",part.Sha256);
                if(await insert.ExecuteNonQueryAsync(cancellation)!=1)throw new DomainError(409,"compensation_evidence_conflict");
            },ct);
            await using(var publish=new NpgsqlCommand("""
              INSERT INTO inventory_compensation_evidence_manifest(evidence_id,section,systemhaus_id,customer_id,actor_id,
                source_operation_id,source_request_id,context_json,byte_length,part_count,root_sha256)
              VALUES(@id,@section,@house,@customer,@actor,@operation,@request,@context,@bytes,@count,@root)
              """,db,tx))
            {
                Key(publish,context);Scope(publish,context);
                publish.Parameters.AddWithValue("operation",context.SourceOperationId);
                publish.Parameters.AddWithValue("request",context.SourceRequestId);
                publish.Parameters.AddWithValue("context",NpgsqlDbType.Jsonb,JsonSerializer.Serialize(context,Json));
                publish.Parameters.AddWithValue("bytes",manifest.ByteLength);publish.Parameters.AddWithValue("count",manifest.PartCount);
                publish.Parameters.AddWithValue("root",manifest.RootSha256);
                if(await publish.ExecuteNonQueryAsync(ct)!=1)throw new DomainError(409,"compensation_evidence_conflict");
            }
            // Re-read through the same scoped reader, not just the producer's in-memory digest.
            var verified=await VerifyAsync(db,tx,context,ct);
            if(verified!=manifest)throw new DomainError(409,"compensation_evidence_conflict");
            await tx.ReleaseAsync(savepoint,ct);
            return manifest; // Not a transaction commit or a client-visible saved confirmation.
        }
        catch(Exception original)
        {
            try
            {
                await tx.RollbackAsync(savepoint,CancellationToken.None);
                await tx.ReleaseAsync(savepoint,CancellationToken.None);
            }
            catch(Exception cleanup)
            {throw new AggregateException("Evidence savepoint rollback failed",original,cleanup);}
            if(original is PostgresException{SqlState:"23505"})throw new DomainError(409,"compensation_evidence_exists");
            throw;
        }
    }

    public static async Task<CompensationEvidenceManifest> VerifyAsync(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationEvidenceContext expected,CancellationToken ct)
    {
        RequireTransaction(db,tx);CompensationEvidenceTransport.ValidateContext(expected);
        CompensationEvidenceManifest manifest;
        await using(var command=new NpgsqlCommand("""
          SELECT byte_length,part_count,root_sha256 FROM inventory_compensation_evidence_manifest
          WHERE evidence_id=@id AND section=@section AND systemhaus_id=@house AND customer_id=@customer AND actor_id=@actor
            AND context_json=@context
          """,db,tx))
        {
            Key(command,expected);Scope(command,expected);
            command.Parameters.AddWithValue("context",NpgsqlDbType.Jsonb,JsonSerializer.Serialize(expected,Json));
            await using var row=await command.ExecuteReaderAsync(ct);
            if(!await row.ReadAsync(ct))throw new DomainError(404,"not_found");
            manifest=new(expected,row.GetInt64(0),row.GetInt32(1),row.GetString(2));
        }
        await CompensationEvidenceTransport.VerifyAsync(manifest,ReadParts(db,tx,expected,ct),ct);
        return manifest;
    }

    private static async IAsyncEnumerable<CompensationEvidencePart> ReadParts(NpgsqlConnection db,NpgsqlTransaction tx,
        CompensationEvidenceContext expected,[EnumeratorCancellation]CancellationToken ct)
    {
        await using var command=new NpgsqlCommand("""
          SELECT p.part_index,p.data,p.part_sha256 FROM inventory_compensation_evidence_part p
          JOIN inventory_compensation_evidence_manifest m USING(evidence_id,section)
          WHERE m.evidence_id=@id AND m.section=@section AND m.systemhaus_id=@house AND m.customer_id=@customer AND m.actor_id=@actor
            AND m.context_json=@context ORDER BY p.part_index
          """,db,tx);
        Key(command,expected);Scope(command,expected);
        command.Parameters.AddWithValue("context",NpgsqlDbType.Jsonb,JsonSerializer.Serialize(expected,Json));
        await using var rows=await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess,ct);
        while(await rows.ReadAsync(ct))yield return new(rows.GetInt32(0),rows.GetFieldValue<byte[]>(1),rows.GetString(2));
    }
    private static void Key(NpgsqlCommand command,CompensationEvidenceContext context)
    {command.Parameters.AddWithValue("id",context.EvidenceId);command.Parameters.AddWithValue("section",context.Section);}
    private static void Scope(NpgsqlCommand command,CompensationEvidenceContext context)
    {command.Parameters.AddWithValue("house",context.SystemhausId);command.Parameters.AddWithValue("customer",context.CustomerId);command.Parameters.AddWithValue("actor",context.ActorId);}
    private static void RequireTransaction(NpgsqlConnection db,NpgsqlTransaction tx)
    {
        ArgumentNullException.ThrowIfNull(db);ArgumentNullException.ThrowIfNull(tx);
        if(db.State!=ConnectionState.Open||!ReferenceEquals(tx.Connection,db))throw new InvalidOperationException("Active caller transaction required");
    }
}
