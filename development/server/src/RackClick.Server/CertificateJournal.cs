using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Npgsql;
using RackClick.Domain;

namespace RackClick.Server;

internal sealed record SavedCertificateOperation(string Intent, CertificateReceipt? Result);

internal interface ICertificateJournal
{
    Task<bool> Reserve(Actor actor, Guid id, string intent, string active, string candidate, CancellationToken ct);
    Task<SavedCertificateOperation?> Find(Actor actor, Guid id, CancellationToken ct);
    Task Finish(Actor actor, CertificateReceipt receipt, CancellationToken ct);
}

internal sealed class CertificateJournal(NpgsqlDataSource source, string publicOrigin) : ICertificateJournal
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // Domain-separated keys give both immutable audit rows an indexed lookup without modifying the schema.
    private static Guid EventId(Actor actor, Guid request, string stage)
    {
        var identity = $"RackClick/https-certificate/v1/{actor.HouseId:D}/{actor.Id:D}/{request:D}/{stage}";
        return new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(identity)).AsSpan(0,16));
    }

    public Task<bool> Reserve(Actor actor, Guid id, string intent, string active, string candidate, CancellationToken ct) =>
        Append(actor, id, "start", "https.certificate.requested", new
        {origin = publicOrigin, intent, previousSha256 = active, candidateSha256 = candidate}, ct);

    public async Task Finish(Actor actor, CertificateReceipt receipt, CancellationToken ct)
    {
        bool inserted = await Append(actor, receipt.OperationId, "finish", receipt.Status == "applied"
            ? "https.certificate.applied" : "https.certificate.failed", new {origin = publicOrigin, receipt}, ct);
        if (!inserted) throw new InvalidOperationException("Certificate outcome already recorded.");
    }

    private async Task<bool> Append(Actor actor, Guid id, string stage, string action, object data, CancellationToken ct)
    {
        await using var cmd = source.CreateCommand("""
            INSERT INTO audit_event (id,systemhaus_id,actor_id,request_id,action,resource_id,after_json)
            VALUES (@event,@house,@actor,@request,@action,@house,CAST(@data AS jsonb))
            ON CONFLICT (id) DO NOTHING
            """);
        cmd.Parameters.AddWithValue("event",EventId(actor,id,stage));
        cmd.Parameters.AddWithValue("house",actor.HouseId);
        cmd.Parameters.AddWithValue("actor",actor.Id);
        cmd.Parameters.AddWithValue("request",id);
        cmd.Parameters.AddWithValue("action",action);
        cmd.Parameters.AddWithValue("data",JsonSerializer.Serialize(data,Json));
        return await cmd.ExecuteNonQueryAsync(ct) == 1;
    }

    public async Task<SavedCertificateOperation?> Find(Actor actor, Guid id, CancellationToken ct)
    {
        await using var cmd = source.CreateCommand("""
            SELECT s.after_json->>'intent',(f.after_json->'receipt')::text
            FROM audit_event s LEFT JOIN audit_event f ON f.id=@finish AND f.systemhaus_id=s.systemhaus_id
                AND f.actor_id=s.actor_id AND f.request_id=s.request_id
                AND f.action IN ('https.certificate.applied','https.certificate.failed')
            WHERE s.id=@start AND s.systemhaus_id=@house AND s.actor_id=@actor AND s.request_id=@request
                AND s.action='https.certificate.requested'
            """);
        cmd.Parameters.AddWithValue("start", EventId(actor,id,"start"));
        cmd.Parameters.AddWithValue("finish", EventId(actor,id,"finish"));
        cmd.Parameters.AddWithValue("house",actor.HouseId);
        cmd.Parameters.AddWithValue("actor",actor.Id);
        cmd.Parameters.AddWithValue("request",id);
        await using var row = await cmd.ExecuteReaderAsync(ct);
        if (!await row.ReadAsync(ct)) return null;
        return new(row.GetString(0), row.IsDBNull(1) ? null : JsonSerializer.Deserialize<CertificateReceipt>(row.GetString(1),Json));
    }
}
