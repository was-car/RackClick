using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class HttpsCertificateStatusTests
{
    [Fact]
    public void ContractOnlyAdvertisesAuthenticatedRead()
    {
        var spec = JsonSerializer.SerializeToElement(OpenApiDocument.Create());
        var methods = spec.GetProperty("paths").GetProperty("/api/v1/admin/https-certificate");
        Assert.Equal(["get"], methods.EnumerateObject().Select(property => property.Name));
        var get = methods.GetProperty("get");
        Assert.True(get.GetProperty("security")[0].TryGetProperty("sessionCookie", out _));
        foreach (var status in new[] { "200", "401", "403" })
            Assert.True(get.GetProperty("responses").TryGetProperty(status, out _));
    }

    [Theory]
    [InlineData("https", "unavailable")]
    [InlineData("http", "http")]
    public void MissingTransportCertificateCannotBeSuppliedByRequestHeaders(string scheme, string status)
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = scheme;
        context.Request.Headers["X-Forwarded-Client-Cert"] = "spoofed";
        context.Request.Headers["X-Forwarded-Proto"] = "https";
        context.Request.Host = new HostString("different.example");
        var origin = scheme + "://localhost:7443";
        var result = HttpsCertificateStatus.FromRequest(context.Request, new Uri(origin), false);
        Assert.Equal(status, result.Status);
        Assert.Equal(origin, result.Origin);
        Assert.Null(result.Certificate);
        Assert.False(result.LabOperatorAvailable);
    }

    [Theory]
    [InlineData(true, "https://127.0.0.1:43872", "https", "127.0.0.1", true)]
    [InlineData(true, "https://127.0.0.1:43872", "https", "::1", true)]
    [InlineData(true, "https://127.0.0.1:43872", "https", "::ffff:127.0.0.1", true)]
    [InlineData(true, "https://127.0.0.1:7443", "https", "127.0.0.1", false)]
    [InlineData(true, "https://localhost:43872", "https", "127.0.0.1", false)]
    [InlineData(false, "https://127.0.0.1:43872", "https", "127.0.0.1", false)]
    [InlineData(true, "https://rackclick.example:43872", "https", "127.0.0.1", false)]
    [InlineData(true, "https://127.0.0.1:43872", "https", "192.0.2.9", false)]
    [InlineData(true, "https://127.0.0.1:43872", "https", null, false)]
    [InlineData(true, "https://127.0.0.1:43872", "http", "127.0.0.1", false)]
    [InlineData(true, "http://127.0.0.1:43872", "https", "127.0.0.1", false)]
    public void LocalOperatorRequiresItsExactOriginAndLoopbackPeer(bool enabled, string configuredOrigin,
        string scheme, string? peer, bool expected)
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = scheme;
        context.Connection.RemoteIpAddress = peer is null ? null : IPAddress.Parse(peer);
        context.Request.Headers["X-Forwarded-For"] = "127.0.0.1";
        context.Request.Headers["X-Forwarded-Host"] = "localhost";
        var result = HttpsCertificateStatus.FromRequest(context.Request, new Uri(configuredOrigin), enabled);
        Assert.Equal(expected, result.LabOperatorAvailable);
        Assert.Equal(configuredOrigin, result.Origin);
        Assert.Equal(scheme == "http" ? "http" : "unavailable", result.Status);
    }

    [Theory]
    [InlineData(-1, "notYetValid")]
    [InlineData(0, "valid")]
    [InlineData(1, "valid")]
    [InlineData(2, "valid")]
    [InlineData(3, "expired")]
    public void ValidityUsesUtcAndExposesOnlyPublicLeafFields(int days, string expected)
    {
        using var key = ECDsa.Create();
        var request = new CertificateRequest("CN=Test", key, HashAlgorithmName.SHA256);
        var start = new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);
        using var leaf = request.CreateSelfSigned(start, start.AddDays(2));
        var result = HttpsCertificateStatus.FromLeaf("https://localhost", leaf, start.AddDays(days), false);
        Assert.Equal(expected, result.Status);
        var certificate = Assert.IsType<PublicTlsCertificate>(result.Certificate);
        Assert.Equal("EC", certificate.KeyAlgorithm);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(leaf.RawData)), certificate.FingerprintSha256);
        Assert.Equal(start, certificate.NotBeforeUtc);
        Assert.Equal(start.AddDays(2), certificate.NotAfterUtc);
        Assert.Equal(leaf.Subject, certificate.Subject);
        Assert.Equal(leaf.Issuer, certificate.Issuer);
        var json = JsonSerializer.SerializeToElement(certificate, JsonSerializerOptions.Web);
        Assert.Equal(["fingerprintSha256", "issuer", "keyAlgorithm", "notAfterUtc", "notBeforeUtc", "subject"],
            json.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
    }
}
