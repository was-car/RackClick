using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using RackClick.Domain;

namespace RackClick.Server;

internal sealed class CertificateUpload : IDisposable
{
    internal const int MaximumPfxBytes = 1 << 20;
    internal const int MaximumBodyBytes = 1_430_000;
    private static readonly JsonSerializerOptions Input = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false, AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 2
    };

    public byte[]? PfxBase64 { get; set; }
    public string? Password { get; set; }
    public string? AccountPassword { get; set; }
    public string? ExpectedActiveSha256 { get; set; }
    public string? ExpectedCandidateSha256 { get; set; }
    public Guid? OperationId { get; set; }

    public static async Task<CertificateUpload> Read(Stream body, bool apply, CancellationToken ct)
    {
        CertificateUpload? data;
        try { data = await JsonSerializer.DeserializeAsync<CertificateUpload>(body, Input, ct); }
        catch (JsonException) { throw new DomainError(422, "certificate_upload_invalid"); }
        if (data is null) throw new DomainError(422, "certificate_upload_invalid");
        if (data.PfxBase64?.Length > MaximumPfxBytes)
        {
            data.Dispose();
            throw new DomainError(413, "request_too_large");
        }
        bool actionValid = apply
            ? ValidPin(data.ExpectedActiveSha256) && ValidPin(data.ExpectedCandidateSha256)
                && data.OperationId is { } id && id != Guid.Empty && data.AccountPassword?.Length is >= 1 and <= 1024
            : data.ExpectedActiveSha256 is null && data.ExpectedCandidateSha256 is null &&
                data.OperationId is null && data.AccountPassword is null;
        if (data.PfxBase64?.Length is not > 0 || data.Password?.Length is not (>= 1 and <= 1024) || !actionValid)
        {
            data.Dispose();
            throw new DomainError(422, "certificate_upload_invalid");
        }
        return data;
    }

    internal static bool ValidPin(string? pin) => pin is { Length: 64 } && pin.All(char.IsAsciiHexDigit);

    public void Dispose()
    {
        if (PfxBase64 is not null) CryptographicOperations.ZeroMemory(PfxBase64);
        PfxBase64 = null;
        Password = null;
        AccountPassword = null;
    }
}

internal sealed record CertificatePreview(string ActiveSha256, string CandidateSha256,
    DateTimeOffset ExpiresUtc, string? Subject, string? Issuer, DateTimeOffset? NotBeforeUtc);
internal sealed record CertificateReceipt(Guid OperationId, string Status, string? Code, string? ActiveSha256);

internal static class HttpsCertificateImport
{
    internal const string Route = "/api/v1/admin/https-certificate";
    internal sealed class BodyLimit;

    internal static void MapCertificateImports(this WebApplication app, PostgresStore store, Uri origin,
        bool localOperator, LabCertificateOperator certificateOperator, ICertificateJournal journal)
    {
        var jobs = new CertificateOperations(certificateOperator,journal);
        foreach (bool apply in new[] { false, true })
        {
            app.MapPost(Route + (apply ? "/apply" : "/preview"), async Task<IResult> (HttpContext http) =>
            {
                var actor = ((SessionIdentity)http.Items["session"]!).Actor;
                await Authorize(http, actor);
                if (!http.Request.HasJsonContentType() || http.Request.Headers.ContentEncoding.Count > 0)
                    throw new DomainError(415, "content_type_invalid");
                var data = await CertificateUpload.Read(http.Request.Body, apply, http.RequestAborted);
                try
                {
                    if (!apply) return Results.Ok(await jobs.Preview(data, http.RequestAborted));
                    await store.CheckHttpsCertificatePassword(actor, data.AccountPassword!, http.RequestAborted);
                    data.AccountPassword = null;
                    var receipt = await jobs.Start(actor, data, http.RequestAborted);
                    // The running operation owns this payload even when the response is lost.
                    data = null;
                    return Results.Accepted(Route + "/operations/" + receipt.OperationId.ToString("D"), receipt);
                }
                finally { data?.Dispose(); }
            }).WithMetadata(new BodyLimit()).RequireRateLimiting("certificateUpload");
        }
        app.MapGet(Route + "/operations/{operationId:guid}", async (HttpContext http, Guid operationId) =>
        {
            var actor = ((SessionIdentity)http.Items["session"]!).Actor;
            await Authorize(http, actor);
            return Results.Ok(await jobs.Get(actor, operationId, http.RequestAborted));
        });

        async Task Authorize(HttpContext http, Actor actor)
        {
            await store.RequireHttpsCertificateAdmin(actor, http.RequestAborted);
            if (!certificateOperator.Available || !HttpsCertificateStatus.LocalOperatorAllowed(http.Request, origin, localOperator))
                throw new DomainError(503, "https_certificate_operator_unavailable");
        }
    }
}

public sealed partial class PostgresStore
{
    internal async Task CheckHttpsCertificatePassword(Actor actor, string password, CancellationToken ct)
    {
        await using var db = await source.OpenConnectionAsync(ct);
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        await RequireSecurity(db, tx, actor, ct);
        if (!await Can(db, tx, actor, null, Capabilities.HouseManage, ct)) throw new DomainError(403, "forbidden");
        await using var query = Command(db, tx, """
            SELECT u.username,u.password_hash,EXISTS(SELECT 1 FROM app_mfa_factor f
                WHERE f.systemhaus_id=u.systemhaus_id AND f.user_id=u.id AND f.state='active')
            FROM app_user u WHERE u.systemhaus_id=@house AND u.id=@user AND u.active
            """, ("house", actor.HouseId), ("user", actor.Id));
        bool mfaRequired;
        await using (var row = await query.ExecuteReaderAsync(ct))
        {
            if (!await row.ReadAsync(ct) || !Secrets.PasswordValid(row.GetString(0), row.GetString(1), password))
                throw new DomainError(401, "https_certificate_reauthentication_required");
            mfaRequired = row.GetBoolean(2);
        }
        if (mfaRequired && !await MfaSessionVerified(db, tx, actor, ct))
            throw new DomainError(403, "mfa_verification_required");
        await tx.CommitAsync(ct);
    }
}
