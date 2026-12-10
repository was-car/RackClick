using System.Data;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Server.Kestrel.Core.Features;
using RackClick.Domain;

namespace RackClick.Server;

/// <summary>Public identity of the server leaf negotiated on this request's TLS connection.</summary>
internal sealed record PublicTlsCertificate(string Subject, string Issuer, DateTimeOffset NotBeforeUtc,
    DateTimeOffset NotAfterUtc, string FingerprintSha256, string KeyAlgorithm);

internal sealed record HttpsCertificateStatus(string Origin, string Status, PublicTlsCertificate? Certificate,
    bool LabOperatorAvailable)
{
    public bool CertificateUploadAvailable { get; init; }
    // The local Windows certificate operator manages only this laboratory origin.
    private const string LocalOperatorOrigin = "https://127.0.0.1:43872";

    internal static HttpsCertificateStatus FromRequest(HttpRequest request, Uri configuredOrigin, bool localOperatorEnabled)
    {
        string publicOrigin = configuredOrigin.GetLeftPart(UriPartial.Authority);
        if (!request.IsHttps) return new(publicOrigin, "http", null, false);
        bool localOperator = LocalOperatorAllowed(request, configuredOrigin, localOperatorEnabled);
        // HTTP/3 and hosts without an SslStream cannot report the negotiated server leaf here.
        // A client certificate, proxy header or PFX on disk would describe a different identity.
        var stream = request.HttpContext.Features.Get<ISslStreamFeature>()?.SslStream;
        try
        {
            if (stream?.LocalCertificate is { } local)
            {
                using var leaf = X509CertificateLoader.LoadCertificate(local.GetRawCertData());
                return FromLeaf(publicOrigin, leaf, DateTimeOffset.UtcNow, localOperator);
            }
        }
        catch (InvalidOperationException) { } // Connection closed during observation.
        catch (CryptographicException) { } // The public leaf is no longer available.
        return new(publicOrigin, "unavailable", null, localOperator);
    }

    internal static bool LocalOperatorAllowed(HttpRequest request, Uri origin, bool enabled)
    {
        var peer = request.HttpContext.Connection.RemoteIpAddress;
        return enabled && request.IsHttps && origin.GetLeftPart(UriPartial.Authority) == LocalOperatorOrigin
            && peer is not null && IPAddress.IsLoopback(peer.IsIPv4MappedToIPv6 ? peer.MapToIPv4() : peer);
    }

    internal static HttpsCertificateStatus FromLeaf(string origin, X509Certificate2 leaf, DateTimeOffset now, bool localOperator)
    {
        DateTimeOffset start = leaf.NotBefore.ToUniversalTime(), end = leaf.NotAfter.ToUniversalTime();
        string status = now < start ? "notYetValid" : now > end ? "expired" : "valid";
        string algorithm = leaf.GetKeyAlgorithm() switch
        {
            "1.2.840.113549.1.1.1" or "1.2.840.113549.1.1.10" => "RSA",
            "1.2.840.10045.2.1" => "EC",
            "1.2.840.10040.4.1" => "DSA",
            var oid => oid
        };
        return new(origin, status, new(leaf.Subject, leaf.Issuer, start, end,
            leaf.GetCertHashString(HashAlgorithmName.SHA256), algorithm), localOperator);
    }
}

public sealed partial class PostgresStore
{
    internal async Task RequireHttpsCertificateAdmin(Actor actor, CancellationToken ct)
    {
        await using var db = await source.OpenConnectionAsync(ct);
        await using var tx = await db.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await RequireSecurity(db, tx, actor, ct);
        if (!await Can(db, tx, actor, null, Capabilities.HouseManage, ct))
            throw new DomainError(403, "forbidden");
        await tx.CommitAsync(ct);
    }
}
