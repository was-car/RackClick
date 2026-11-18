using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class CompensationEvidenceTransportTests
{
    private const int PartBytes = 65536;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly string EmptyArraySha256 = "4f53cda18c2baa0c0354bb5f9a3ecbe5ed12ab4d8e11ba873c2f11161202b945";

    private static CompensationEvidenceContext Context() => new(
        Guid.Parse("10000000-0000-0000-0000-000000000001"),
        Guid.Parse("20000000-0000-0000-0000-000000000002"),
        Guid.Parse("30000000-0000-0000-0000-000000000003"),
        Guid.Parse("40000000-0000-0000-0000-000000000004"),
        Guid.Parse("50000000-0000-0000-0000-000000000005"),
        Guid.Parse("60000000-0000-0000-0000-000000000006"),
        Guid.Parse("70000000-0000-0000-0000-000000000007"),
        "device.editPortGroups", "group-rows-v2", 1, 2, new string('a', 64), "beforePorts", 0);

    [Fact]
    public async Task EmptyArrayHasStablePublicRootAndLiteralBytes()
    {
        var context = Context();
        var (manifest, parts) = await Write(context, "[]"u8.ToArray());
        Assert.Equal(context, manifest.Context);
        Assert.Equal(2, manifest.ByteLength);
        Assert.Equal(1, manifest.PartCount);
        var part = Assert.Single(parts);
        Assert.Equal(0, part.Index);
        Assert.Equal("[]"u8.ToArray(), part.Data);
        Assert.Equal(EmptyArraySha256, part.Sha256);
        // Independent literal vector; never computed with the production codec.
        Assert.Equal("6657435db00d9a6970696b682df84b4ac1586c34a1d9b2caa4b950ac184d8057", manifest.RootSha256);
        await CompensationEvidenceTransport.VerifyAsync(manifest, Enumerate(parts, Ct), Ct);
    }

    [Fact]
    public async Task MoreThanEightMiBStreamsWithoutCollectingThePayload()
    {
        const long length = 8L * 1024 * 1024 + 163;
        using var source = new GeneratedStream(length, 7777);
        long persisted = 0;
        int count = 0;
        byte[]? previous = null;
        var manifest = await CompensationEvidenceTransport.WriteAsync(Context() with { RowCount = 3072 }, source, (part, token) =>
        {
            token.ThrowIfCancellationRequested();
            Assert.Equal(count++, part.Index);
            Assert.InRange(part.Data.Length, 1, PartBytes);
            Assert.NotSame(previous, part.Data);
            for (int i = 0; i < part.Data.Length; i++) Assert.Equal(GeneratedStream.ByteAt(persisted + i, length), part.Data[i]);
            Assert.Equal(Hash(part.Data), part.Sha256);
            persisted += part.Data.Length;
            previous = part.Data;
            return Task.CompletedTask;
        }, Ct);
        Assert.Equal(length, persisted);
        Assert.Equal(length, manifest.ByteLength);
        Assert.Equal(129, count);
        Assert.Equal(count, manifest.PartCount);
        Assert.InRange(source.MaximumRequestedBytes, 1, PartBytes);
        await CompensationEvidenceTransport.VerifyAsync(manifest, GeneratedParts(length, Ct), Ct);
    }

    [Fact]
    public async Task ShortReadsDoNotChangeChunkingOrRoot()
    {
        const long length = PartBytes * 2L + 39;
        using var shortSource = new GeneratedStream(length, 3);
        using var fullSource = new GeneratedStream(length, PartBytes);
        var shortParts = new List<CompensationEvidencePart>();
        var fullParts = new List<CompensationEvidencePart>();
        var a = await CompensationEvidenceTransport.WriteAsync(Context(), shortSource, (part, _) => { shortParts.Add(part); return Task.CompletedTask; }, Ct);
        var b = await CompensationEvidenceTransport.WriteAsync(Context(), fullSource, (part, _) => { fullParts.Add(part); return Task.CompletedTask; }, Ct);
        Assert.Equal(a, b);
        Assert.Equal(new[] { PartBytes, PartBytes, 39 }, shortParts.Select(p => p.Data.Length).ToArray());
        for (int i = 0; i < shortParts.Count; i++) Assert.Equal(fullParts[i].Data, shortParts[i].Data);
    }

    [Fact]
    public async Task PersistedPartsOwnIndependentArraysAfterBufferReuse()
    {
        const long length = PartBytes * 3L + 5;
        using var source = new GeneratedStream(length, PartBytes);
        var parts = new List<CompensationEvidencePart>();
        await CompensationEvidenceTransport.WriteAsync(Context(), source, (part, _) => { parts.Add(part); return Task.CompletedTask; }, Ct);
        for (int p = 0; p < parts.Count; p++)
        {
            Assert.All(parts.Where((_, index) => index != p), other => Assert.NotSame(parts[p].Data, other.Data));
            for (int i = 0; i < parts[p].Data.Length; i++) Assert.Equal(GeneratedStream.ByteAt((long)p * PartBytes + i, length), parts[p].Data[i]);
        }
    }

    [Fact]
    public async Task FourByteUnicodeCanCrossBothReadAndPartBoundaries()
    {
        byte[] bytes = Encoding.UTF8.GetBytes(new string('x', PartBytes - 1) + "😀ä終");
        using var source = new ShortReadStream(bytes, 1);
        var parts = new List<CompensationEvidencePart>();
        var manifest = await CompensationEvidenceTransport.WriteAsync(Context(), source, (part, _) => { parts.Add(part); return Task.CompletedTask; }, Ct);
        Assert.Equal(2, parts.Count);
        Assert.Equal(0xf0, parts[0].Data[^1]);
        Assert.Equal(0x9f, parts[1].Data[0]);
        Assert.Equal(bytes.Length, manifest.ByteLength);
        await CompensationEvidenceTransport.VerifyAsync(manifest, Enumerate(parts, Ct), Ct);
    }

    public static IEnumerable<object[]> InvalidUtf8()
    {
        yield return [new byte[] { 0x80 }];
        yield return [new byte[] { 0xc0, 0xaf }];
        yield return [new byte[] { 0xed, 0xa0, 0x80 }];
        yield return [new byte[] { 0xf4, 0x90, 0x80, 0x80 }];
        yield return [new byte[] { 0xf0, 0x9f, 0x98 }];
        yield return [Enumerable.Repeat((byte)'x', PartBytes - 1).Concat(new byte[] { 0xe2, 0x28, 0xa1 }).ToArray()];
    }

    [Theory]
    [MemberData(nameof(InvalidUtf8))]
    public async Task InvalidOrTruncatedUtf8FailsWriteAndVerifyWithSanitizedError(byte[] data)
    {
        await Invalid(() => Write(Context(), data));
        var parts = Split(data);
        await Invalid(() => CompensationEvidenceTransport.VerifyAsync(ReferenceManifest(Context(), parts), Enumerate(parts, Ct), Ct));
    }

    [Fact]
    public async Task EmptyStreamIsInvalidEvenForZeroDeclaredRows()
    {
        await Invalid(() => Write(Context(), []));
        await Invalid(() => CompensationEvidenceTransport.VerifyAsync(new(Context(), 0, 0, new string('a', 64)), Enumerate([], Ct), Ct));
    }

    [Fact]
    public async Task Utf8TransportDoesNotClaimToValidateJsonOrDeclaredSemanticRows()
    {
        var (manifest, parts) = await Write(Context() with { RowCount = 3072 }, "not json: 😀"u8.ToArray());
        Assert.Equal(3072, manifest.Context.RowCount);
        await CompensationEvidenceTransport.VerifyAsync(manifest, Enumerate(parts, Ct), Ct);
    }

    public static IEnumerable<object[]> InvalidContexts()
    {
        var c = Context();
        yield return [c with { EvidenceId = Guid.Empty }];
        yield return [c with { SystemhausId = Guid.Empty }];
        yield return [c with { CustomerId = Guid.Empty }];
        yield return [c with { ActorId = Guid.Empty }];
        yield return [c with { SourceOperationId = Guid.Empty }];
        yield return [c with { SourceRequestId = Guid.Empty }];
        yield return [c with { ResourceId = Guid.Empty }];
        yield return [c with { BeforeRevision = 0, AfterRevision = 1 }];
        yield return [c with { BeforeRevision = -1, AfterRevision = 0 }];
        yield return [c with { AfterRevision = 3 }];
        yield return [c with { BeforeRevision = long.MaxValue, AfterRevision = long.MinValue }];
        foreach (var value in new[] { null, "", new string('x', 65), "profile\nsecret", "x\u007f", "révision", "x\0" })
            yield return [c with { RowSchemaProfile = value! }];
        foreach (var value in new[] { null, "", new string('A', 64), new string('a', 63), new string('a', 65), new string('g', 64) })
            yield return [c with { SourceResultSha256 = value! }];
        foreach (var value in new[] { null, "", "Device.editPortGroups", "device.editPortGroups ", "operations.notInCatalog" })
            yield return [c with { SourceCommand = value! }];
        foreach (var value in new[] { null, "", "BeforePorts", "not-a-section" })
            yield return [c with { Section = value! }];
        yield return [c with { RowCount = -1 }];
    }

    [Theory]
    [MemberData(nameof(InvalidContexts))]
    public async Task InvalidContextFailsAllEntrypointsBeforeReadingOrPersisting(CompensationEvidenceContext context)
    {
        AssertInvalid(Assert.Throws<DomainError>(() => CompensationEvidenceTransport.ValidateContext(context)));
        using var source = new UntouchedStream();
        await Invalid(() => CompensationEvidenceTransport.WriteAsync(context, source, (_, _) => throw new InvalidOperationException("persist should not run"), Ct));
        await Invalid(() => CompensationEvidenceTransport.VerifyAsync(new(context, 2, 1, new string('a', 64)), MustNotEnumerate(), Ct));
    }

    [Fact]
    public async Task NullContextFailsWithTheSameSanitizedDomainError()
    {
        AssertInvalid(Assert.Throws<DomainError>(() => CompensationEvidenceTransport.ValidateContext(null!)));
        await Invalid(() => Write(null!, "[]"u8.ToArray()));
        await Invalid(() => CompensationEvidenceTransport.VerifyAsync(new(null!, 2, 1, new string('a', 64)), MustNotEnumerate(), Ct));
    }

    public static IEnumerable<object[]> SectionBounds()
    {
        yield return ["beforeGroups", 32];
        yield return ["afterGroups", 32];
        yield return ["beforePorts", 3072];
        yield return ["afterPorts", 3072];
        yield return ["beforeConnections", 3072];
        yield return ["afterConnections", 3072];
        yield return ["beforeConnectionEndpoints", 6144];
        yield return ["afterConnectionEndpoints", 6144];
        yield return ["deviceAnchor", 1];
        yield return ["externalPortAnchors", 3072];
        yield return ["externalGroupAnchors", 3072];
        yield return ["externalDeviceAnchors", 3072];
    }

    [Theory]
    [MemberData(nameof(SectionBounds))]
    public async Task EachSectionAllowsItsFullBoundAndRejectsTheNextRow(string section, int maximum)
    {
        var context = Context() with { Section = section, RowCount = maximum };
        CompensationEvidenceTransport.ValidateContext(context);
        var (manifest, parts) = await Write(context, "[]"u8.ToArray());
        await CompensationEvidenceTransport.VerifyAsync(manifest, Enumerate(parts, Ct), Ct);
        var tooMany = context with { RowCount = maximum + 1 };
        AssertInvalid(Assert.Throws<DomainError>(() => CompensationEvidenceTransport.ValidateContext(tooMany)));
        await Invalid(() => Write(tooMany, "[]"u8.ToArray()));
    }

    [Fact]
    public async Task HighestAdjacentRevisionsAndMaximumPrintableAsciiProfileAreAccepted()
    {
        var context = Context() with { BeforeRevision = long.MaxValue - 1, AfterRevision = long.MaxValue, RowSchemaProfile = new string('x', 64) };
        CompensationEvidenceTransport.ValidateContext(context);
        var (manifest, parts) = await Write(context, "[]"u8.ToArray());
        await CompensationEvidenceTransport.VerifyAsync(manifest, Enumerate(parts, Ct), Ct);
    }

    public static IEnumerable<object[]> ChangedContexts()
    {
        var c = Context();
        yield return [c with { EvidenceId = Guid.NewGuid() }];
        yield return [c with { SystemhausId = Guid.NewGuid() }];
        yield return [c with { CustomerId = Guid.NewGuid() }];
        yield return [c with { ActorId = Guid.NewGuid() }];
        yield return [c with { SourceOperationId = Guid.NewGuid() }];
        yield return [c with { SourceRequestId = Guid.NewGuid() }];
        yield return [c with { ResourceId = Guid.NewGuid() }];
        yield return [c with { SourceCommand = "ports.update" }];
        yield return [c with { RowSchemaProfile = "other-rows-v2" }];
        yield return [c with { BeforeRevision = 2, AfterRevision = 3 }];
        yield return [c with { SourceResultSha256 = new string('b', 64) }];
        yield return [c with { Section = "afterPorts" }];
        yield return [c with { RowCount = 1 }];
    }

    [Theory]
    [MemberData(nameof(ChangedContexts))]
    public async Task RootBindsEveryContextField(CompensationEvidenceContext changed)
    {
        var (manifest, parts) = await Write(Context(), "[]"u8.ToArray());
        await Invalid(() => CompensationEvidenceTransport.VerifyAsync(manifest with { Context = changed }, Enumerate(parts, Ct), Ct));
        var (other, _) = await Write(changed, "[]"u8.ToArray());
        Assert.NotEqual(manifest.RootSha256, other.RootSha256);
    }

    [Theory]
    [InlineData("negativeLength")]
    [InlineData("zeroLength")]
    [InlineData("shortLength")]
    [InlineData("longLength")]
    [InlineData("maxLength")]
    [InlineData("negativeCount")]
    [InlineData("zeroCount")]
    [InlineData("extraCount")]
    [InlineData("maxCount")]
    [InlineData("changedRoot")]
    [InlineData("uppercaseRoot")]
    [InlineData("shortRoot")]
    public async Task ManifestLengthCountAndRootCannotBeTrusted(string change)
    {
        var (manifest, parts) = await Write(Context(), "[]"u8.ToArray());
        var modified = change switch
        {
            "negativeLength" => manifest with { ByteLength = -1 },
            "zeroLength" => manifest with { ByteLength = 0 },
            "shortLength" => manifest with { ByteLength = 1 },
            "longLength" => manifest with { ByteLength = 3 },
            "maxLength" => manifest with { ByteLength = long.MaxValue },
            "negativeCount" => manifest with { PartCount = -1 },
            "zeroCount" => manifest with { PartCount = 0 },
            "extraCount" => manifest with { PartCount = 2 },
            "maxCount" => manifest with { PartCount = int.MaxValue },
            "changedRoot" => manifest with { RootSha256 = new string('b', 64) },
            "uppercaseRoot" => manifest with { RootSha256 = manifest.RootSha256.ToUpperInvariant() },
            _ => manifest with { RootSha256 = "abc" }
        };
        await Invalid(() => CompensationEvidenceTransport.VerifyAsync(modified, Enumerate(parts, Ct), Ct));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("extra")]
    [InlineData("duplicate")]
    [InlineData("gap")]
    [InlineData("negativeIndex")]
    [InlineData("maxIndex")]
    [InlineData("outOfOrder")]
    [InlineData("emptyPart")]
    [InlineData("oversizePart")]
    [InlineData("nullData")]
    [InlineData("changedData")]
    [InlineData("changedHash")]
    [InlineData("uppercaseHash")]
    [InlineData("invalidHash")]
    [InlineData("nullHash")]
    [InlineData("nullPart")]
    public async Task AlteredMissingExtraOrDisorderedPartsAreRejected(string change)
    {
        byte[] data = Encoding.UTF8.GetBytes(new string('x', PartBytes) + "tail");
        var (manifest, original) = await Write(Context(), data);
        var parts = original.ToList();
        switch (change)
        {
            case "missing": parts.RemoveAt(1); break;
            case "extra": parts.Add(new(2, "x"u8.ToArray(), Hash("x"u8))); break;
            case "duplicate": parts[1] = parts[0]; break;
            case "gap": parts[1] = parts[1] with { Index = 2 }; break;
            case "negativeIndex": parts[0] = parts[0] with { Index = -1 }; break;
            case "maxIndex": parts[1] = parts[1] with { Index = int.MaxValue }; break;
            case "outOfOrder": parts.Reverse(); break;
            case "emptyPart": parts[1] = new(1, [], Hash([])); break;
            case "oversizePart": parts[1] = new(1, new byte[PartBytes + 1], Hash(new byte[PartBytes + 1])); break;
            case "nullData": parts[1] = parts[1] with { Data = null! }; break;
            case "changedData": parts[1] = parts[1] with { Data = "evil"u8.ToArray() }; break;
            case "changedHash": parts[1] = parts[1] with { Sha256 = new string('b', 64) }; break;
            case "uppercaseHash": parts[0] = parts[0] with { Sha256 = parts[0].Sha256.ToUpperInvariant() }; break;
            case "invalidHash": parts[1] = parts[1] with { Sha256 = "secret-not-a-sha" }; break;
            case "nullHash": parts[1] = parts[1] with { Sha256 = null! }; break;
            case "nullPart": parts[1] = null!; break;
        }
        // These malformed metadata fixtures have a matching root: rejecting them
        // must enforce part shape/order, rather than just notice a stale digest.
        var expected = change is "duplicate" or "gap" or "negativeIndex" or "maxIndex" or "outOfOrder" or "emptyPart" or "oversizePart" or "uppercaseHash" or "invalidHash"
            ? ReferenceManifest(Context(), parts) : manifest;
        await Invalid(() => CompensationEvidenceTransport.VerifyAsync(expected, Enumerate(parts, Ct), Ct));
    }

    [Fact]
    public async Task RehashingAlteredBytesStillFailsTheOriginalRoot()
    {
        var (manifest, parts) = await Write(Context(), "[]"u8.ToArray());
        var changed = new[] { new CompensationEvidencePart(0, "{}"u8.ToArray(), Hash("{}"u8)) };
        await Invalid(() => CompensationEvidenceTransport.VerifyAsync(manifest, Enumerate(changed, Ct), Ct));
        Assert.Equal(EmptyArraySha256, Assert.Single(parts).Sha256);
    }

    [Fact]
    public async Task PersistenceFailureReturnsNoManifestAndStopsReading()
    {
        using var source = new GeneratedStream(PartBytes * 3L, PartBytes);
        var failure = new IOException("private-callback-failure");
        int calls = 0;
        var caught = await Assert.ThrowsAsync<IOException>(() => CompensationEvidenceTransport.WriteAsync(Context(), source, (_, _) => { calls++; throw failure; }, Ct));
        Assert.Same(failure, caught);
        Assert.Equal(1, calls);
        Assert.Equal(PartBytes, source.Position);
    }

    [Fact]
    public async Task SourceFailureAfterAPartReturnsNoManifest()
    {
        var failure = new IOException("private-source-failure");
        using var source = new ThrowingStream(failure);
        int calls = 0;
        var caught = await Assert.ThrowsAsync<IOException>(() => CompensationEvidenceTransport.WriteAsync(Context(), source, (_, _) => { calls++; return Task.CompletedTask; }, Ct));
        Assert.Same(failure, caught);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task CancellationBeforeWorkTouchesNeitherSourceNorParts()
    {
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        canceled.Cancel();
        using var source = new UntouchedStream();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CompensationEvidenceTransport.WriteAsync(Context(), source, (_, _) => throw new InvalidOperationException("persist should not run"), canceled.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CompensationEvidenceTransport.VerifyAsync(new(Context(), 2, 1, new string('a', 64)), MustNotEnumerate(), canceled.Token));
    }

    [Fact]
    public async Task CancellationInLastCallbackCannotPublishAManifest()
    {
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var source = new MemoryStream("[]"u8.ToArray());
        int calls = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CompensationEvidenceTransport.WriteAsync(Context(), source, (_, token) =>
        {
            Assert.Equal(canceled.Token, token);
            calls++;
            canceled.Cancel();
            return Task.CompletedTask;
        }, canceled.Token));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task CancellationDuringVerificationCannotReportSuccess()
    {
        var (manifest, parts) = await Write(Context(), "[]"u8.ToArray());
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        async IAsyncEnumerable<CompensationEvidencePart> CancelAfterPart([EnumeratorCancellation] CancellationToken token = default)
        {
            Assert.Equal(canceled.Token, token);
            yield return parts[0];
            canceled.Cancel();
            await Task.CompletedTask;
        }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CompensationEvidenceTransport.VerifyAsync(manifest, CancelAfterPart(canceled.Token), canceled.Token));
    }

    private static async Task<(CompensationEvidenceManifest Manifest, List<CompensationEvidencePart> Parts)> Write(CompensationEvidenceContext context, byte[] data)
    {
        using var source = new MemoryStream(data, writable: false);
        var parts = new List<CompensationEvidencePart>();
        var manifest = await CompensationEvidenceTransport.WriteAsync(context, source, (part, _) => { parts.Add(part); return Task.CompletedTask; }, Ct);
        return (manifest, parts);
    }

    private static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    private static async Task Invalid(Func<Task> action) => AssertInvalid(await Assert.ThrowsAsync<DomainError>(action));
    private static void AssertInvalid(DomainError error)
    {
        Assert.Equal(422, error.Status);
        Assert.Equal("compensation_evidence_invalid", error.Code);
        Assert.Equal(error.Code, error.Message);
        Assert.Null(error.InnerException);
    }

    private static async IAsyncEnumerable<CompensationEvidencePart> Enumerate(IEnumerable<CompensationEvidencePart> parts, [EnumeratorCancellation] CancellationToken token = default)
    {
        foreach (var part in parts) { token.ThrowIfCancellationRequested(); yield return part; }
        await Task.CompletedTask;
    }

    private static async IAsyncEnumerable<CompensationEvidencePart> MustNotEnumerate()
    {
        yield return await Task.FromException<CompensationEvidencePart>(new InvalidOperationException("parts should not be enumerated"));
    }

    private static CompensationEvidencePart[] Split(byte[] bytes)
    {
        var parts = new List<CompensationEvidencePart>();
        for (int offset = 0; offset < bytes.Length; offset += PartBytes)
        {
            var data = bytes.AsSpan(offset, Math.Min(PartBytes, bytes.Length - offset)).ToArray();
            parts.Add(new(parts.Count, data, Hash(data)));
        }
        return parts.ToArray();
    }

    // A test-side encoder creates forged manifests with correct hashes so UTF-8
    // rejection cannot pass merely because a root/hash happened to be invalid.
    private static CompensationEvidenceManifest ReferenceManifest(CompensationEvidenceContext c, IReadOnlyList<CompensationEvidencePart> parts)
    {
        byte[] header = JsonSerializer.SerializeToUtf8Bytes(new
        {
            evidenceId = c.EvidenceId, systemhausId = c.SystemhausId, customerId = c.CustomerId,
            actorId = c.ActorId, sourceOperationId = c.SourceOperationId, sourceRequestId = c.SourceRequestId,
            resourceId = c.ResourceId, sourceCommand = c.SourceCommand, rowSchemaProfile = c.RowSchemaProfile,
            beforeRevision = c.BeforeRevision, afterRevision = c.AfterRevision, sourceResultSha256 = c.SourceResultSha256,
            section = c.Section, rowCount = c.RowCount
        });
        using var root = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        root.AppendData(Encoding.ASCII.GetBytes("I02/evidence/v2\n" + header.Length.ToString(CultureInfo.InvariantCulture) + ":"));
        root.AppendData(header);
        root.AppendData("\n"u8);
        long length = 0;
        foreach (var part in parts)
        {
            length += part.Data.Length;
            root.AppendData(Encoding.ASCII.GetBytes(FormattableString.Invariant($"{part.Index}:{part.Data.Length}:{part.Sha256}\n")));
        }
        root.AppendData(Encoding.ASCII.GetBytes(FormattableString.Invariant($"end:{length}:{parts.Count}\n")));
        return new(c, length, parts.Count, Convert.ToHexStringLower(root.GetHashAndReset()));
    }

    private static async IAsyncEnumerable<CompensationEvidencePart> GeneratedParts(long length, [EnumeratorCancellation] CancellationToken token = default)
    {
        long offset = 0;
        int index = 0;
        while (offset < length)
        {
            token.ThrowIfCancellationRequested();
            var data = new byte[(int)Math.Min(PartBytes, length - offset)];
            for (int i = 0; i < data.Length; i++) data[i] = GeneratedStream.ByteAt(offset + i, length);
            yield return new(index++, data, Hash(data));
            offset += data.Length;
        }
        await Task.CompletedTask;
    }

    private class GeneratedStream(long length, int readMaximum) : Stream
    {
        private long position;
        public int MaximumRequestedBytes { get; private set; }
        public static byte ByteAt(long offset, long total) => offset == 0 ? (byte)'[' : offset == total - 1 ? (byte)']' : (byte)('a' + offset % 23);
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException("Do not rely on source length.");
        public override long Position { get => position; set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => Fill(buffer.AsSpan(offset, count));
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(Fill(buffer.Span));
        }
        private int Fill(Span<byte> buffer)
        {
            MaximumRequestedBytes = Math.Max(MaximumRequestedBytes, buffer.Length);
            int count = (int)Math.Min(Math.Min(buffer.Length, readMaximum), length - position);
            for (int i = 0; i < count; i++) buffer[i] = ByteAt(position + i, length);
            position += count;
            return count;
        }
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class ShortReadStream(byte[] data, int maximum) : MemoryStream(data, writable: false)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => base.ReadAsync(buffer[..Math.Min(maximum, buffer.Length)], cancellationToken);
    }

    private sealed class ThrowingStream(IOException failure) : GeneratedStream(PartBytes * 3L, PartBytes)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            Position >= PartBytes ? ValueTask.FromException<int>(failure) : base.ReadAsync(buffer, cancellationToken);
    }

    private sealed class UntouchedStream() : GeneratedStream(2, 2)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => throw new InvalidOperationException("source should not be read");
        public override int Read(byte[] buffer, int offset, int count) => throw new InvalidOperationException("source should not be read");
    }
}
