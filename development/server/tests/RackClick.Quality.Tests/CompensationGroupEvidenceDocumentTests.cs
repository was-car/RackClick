using System.Collections;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class CompensationGroupEvidenceDocumentTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly string[] SectionNames =
    [
        "beforeGroups", "afterGroups", "beforePorts", "afterPorts",
        "beforeConnections", "afterConnections", "beforeConnectionEndpoints", "afterConnectionEndpoints",
        "deviceAnchor", "externalPortAnchors", "externalGroupAnchors", "externalDeviceAnchors"
    ];

    private static CompensationEvidenceContext Context(string section) => new(
        Guid.Parse("10000000-0000-0000-0000-000000000001"),
        Guid.Parse("20000000-0000-0000-0000-000000000002"),
        Guid.Parse("30000000-0000-0000-0000-000000000003"),
        Guid.Parse("40000000-0000-0000-0000-000000000004"),
        Guid.Parse("50000000-0000-0000-0000-000000000005"),
        Guid.Parse("60000000-0000-0000-0000-000000000006"),
        Guid.Parse("70000000-0000-0000-0000-000000000007"),
        "device.editPortGroups", "inventory48", 1, 2, new string('a', 64), section, section == "deviceAnchor" ? 1 : 0);

    // Deliberately only coherent metadata: Create must not pretend it verified bytes.
    private static CompensationEvidenceManifest[] Metadata() => SectionNames
        .Select(section => new CompensationEvidenceManifest(Context(section), 2, 1, new string('a', 64))).ToArray();

    public static IEnumerable<object[]> Sections() => SectionNames.Select(name => new object[] { name });

    [Fact]
    public void PublicRootHasAnIndependentLiteralVectorAndCanonicalOrder()
    {
        var sections = Metadata();
        var forward = CompensationGroupEvidenceDocument.Create(sections);
        var reverse = CompensationGroupEvidenceDocument.Create(sections.Reverse());
        // Python hashlib over the public ASCII framing, independent of production.
        Assert.Equal("dcf4109aca60e3a6bb15e97c03f0a12cb2fed286b86a36fa9d3d9b7dce7b3dc5", forward.RootSha256);
        Assert.Equal(forward.RootSha256, reverse.RootSha256);
        Assert.Equal(SectionNames, forward.Sections.Select(section => section.Context.Section));
        Assert.Equal(forward.Sections, reverse.Sections);
    }

    [Fact]
    public void CreateTakesAnImmutableSnapshotWithoutAnAliasToTheInput()
    {
        var input = Metadata().ToList();
        var originalFirst = input[0];
        var document = CompensationGroupEvidenceDocument.Create(input);
        input[0] = input[0] with { RootSha256 = new string('b', 64) };
        input.Clear();
        Assert.Equal(12, document.Sections.Count);
        Assert.Equal(originalFirst, document.Sections[0]);
        var collection = Assert.IsType<ReadOnlyCollection<CompensationEvidenceManifest>>(document.Sections);
        var mutableInterface = Assert.IsAssignableFrom<IList<CompensationEvidenceManifest>>(collection);
        Assert.True(mutableInterface.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => mutableInterface[0] = Metadata()[1]);
        Assert.Throws<NotSupportedException>(() => mutableInterface.Clear());
    }

    [Fact]
    public void CreateOnlyChecksMetadataAndAllowsDifferentRowCountsAndLongLengths()
    {
        var sections = Metadata();
        sections[0] = sections[0] with { Context = sections[0].Context with { RowCount = 32 } };
        sections[2] = sections[2] with { ByteLength = (long)int.MaxValue * 65536, PartCount = int.MaxValue };
        var document = CompensationGroupEvidenceDocument.Create(sections);
        Assert.Equal(32, document.Sections[0].Context.RowCount);
        Assert.Equal((long)int.MaxValue * 65536, document.Sections[2].ByteLength);
    }

    [Theory]
    [MemberData(nameof(Sections))]
    public void EachRequiredSectionMustBePresent(string section) => Invalid(() =>
        CompensationGroupEvidenceDocument.Create(Metadata().Where(item => item.Context.Section != section)));

    [Theory]
    [MemberData(nameof(Sections))]
    public void EachSectionMustBeUnique(string section)
    {
        var input = Metadata();
        int duplicateIndex = Array.FindIndex(input, item => item.Context.Section == section);
        input[(duplicateIndex + 1) % input.Length] = input[duplicateIndex];
        Invalid(() => CompensationGroupEvidenceDocument.Create(input));
    }

    [Theory]
    [MemberData(nameof(Sections))]
    public void AnExtraCopyOfAnySectionIsRejected(string section) => Invalid(() =>
        CompensationGroupEvidenceDocument.Create(Metadata().Append(Metadata().Single(item => item.Context.Section == section))));

    [Fact]
    public void AThirteenthUnknownSectionIsRejected() => Invalid(() =>
        CompensationGroupEvidenceDocument.Create(Metadata().Append(new(Context("unknownSection"), 2, 1, new string('a', 64)))));

    [Fact]
    public void CreateRejectsNullAndEmptyInputsAndNullManifestOrContext()
    {
        Invalid(() => CompensationGroupEvidenceDocument.Create(null!));
        Invalid(() => CompensationGroupEvidenceDocument.Create([]));
        var input = Metadata();
        input[0] = null!;
        Invalid(() => CompensationGroupEvidenceDocument.Create(input));
        input[0] = Metadata()[0] with { Context = null! };
        Invalid(() => CompensationGroupEvidenceDocument.Create(input));
    }

    [Fact]
    public void CreateConsumesAtMostThirteenElementsAndDisposesTheEnumerator()
    {
        var bounded = new ThirteenThenThrow(Metadata());
        Invalid(() => CompensationGroupEvidenceDocument.Create(bounded));
        Assert.Equal(13, bounded.ReadCount);
        Assert.True(bounded.Disposed);
    }

    [Fact]
    public void CreateEnumeratesAValidInputOnlyOnce()
    {
        int enumerations = 0;
        IEnumerable<CompensationEvidenceManifest> Once()
        {
            Assert.Equal(1, ++enumerations);
            foreach (var section in Metadata()) yield return section;
        }
        Assert.Equal(12, CompensationGroupEvidenceDocument.Create(Once()).Sections.Count);
        Assert.Equal(1, enumerations);
    }

    public static IEnumerable<object[]> CommonFields()
    {
        foreach (string field in new[] { "evidenceId", "systemhausId", "customerId", "actorId", "sourceOperationId", "sourceRequestId", "resourceId", "sourceCommand", "rowSchemaProfile", "beforeRevision", "afterRevision", "sourceResultSha256" })
            yield return [field];
    }

    [Theory]
    [MemberData(nameof(CommonFields))]
    public void ContextCannotBeMixedBetweenSectionsInAnyCommonField(string field)
    {
        var input = Metadata();
        var c = input[^1].Context;
        var differentId = Guid.Parse("80000000-0000-0000-0000-000000000008");
        var changed = field switch
        {
            "evidenceId" => c with { EvidenceId = differentId },
            "systemhausId" => c with { SystemhausId = differentId },
            "customerId" => c with { CustomerId = differentId },
            "actorId" => c with { ActorId = differentId },
            "sourceOperationId" => c with { SourceOperationId = differentId },
            "sourceRequestId" => c with { SourceRequestId = differentId },
            "resourceId" => c with { ResourceId = differentId },
            "sourceCommand" => c with { SourceCommand = "ports.update" },
            "rowSchemaProfile" => c with { RowSchemaProfile = "inventory49" },
            "beforeRevision" or "afterRevision" => c with { BeforeRevision = 2, AfterRevision = 3 },
            _ => c with { SourceResultSha256 = new string('b', 64) }
        };
        input[^1] = input[^1] with { Context = changed };
        Invalid(() => CompensationGroupEvidenceDocument.Create(input));
    }

    public static IEnumerable<object[]> InvalidContexts()
    {
        var c = Context("beforeGroups");
        yield return [c with { EvidenceId = Guid.Empty }];
        yield return [c with { SystemhausId = Guid.Empty }];
        yield return [c with { CustomerId = Guid.Empty }];
        yield return [c with { ActorId = Guid.Empty }];
        yield return [c with { SourceOperationId = Guid.Empty }];
        yield return [c with { SourceRequestId = Guid.Empty }];
        yield return [c with { ResourceId = Guid.Empty }];
        yield return [c with { BeforeRevision = 0, AfterRevision = 1 }];
        yield return [c with { BeforeRevision = -1, AfterRevision = 0 }];
        yield return [c with { BeforeRevision = long.MaxValue, AfterRevision = long.MinValue }];
        yield return [c with { AfterRevision = 1 }];
        yield return [c with { AfterRevision = 3 }];
        foreach (var value in new[] { null, "", "inventory49", "Inventory48", "inventory48 ", "inventory48\n", "group-rows-v2" })
            yield return [c with { RowSchemaProfile = value! }];
        foreach (var value in new[] { null, "", "ports.update", "Device.editPortGroups", "device.editPortGroups ", "device.editPortGroups\n", "unknown" })
            yield return [c with { SourceCommand = value! }];
        foreach (var value in new[] { null, "", new string('A', 64), new string('a', 63), new string('a', 65), new string('g', 64) })
            yield return [c with { SourceResultSha256 = value! }];
        foreach (var value in new[] { null, "", "BeforeGroups", "unknown" })
            yield return [c with { Section = value! }];
        yield return [c with { RowCount = -1 }];
        yield return [c with { RowCount = 33 }];
    }

    [Theory]
    [MemberData(nameof(InvalidContexts))]
    public void EverySectionContextIsValidatedWithASanitizedDocumentError(CompensationEvidenceContext invalidContext)
    {
        var input = Metadata();
        input[0] = input[0] with { Context = invalidContext };
        Invalid(() => CompensationGroupEvidenceDocument.Create(input));
    }

    [Theory]
    [InlineData("inventory49", "device.editPortGroups")]
    [InlineData("group-rows-v2", "device.editPortGroups")]
    [InlineData("inventory48", "ports.update")]
    public void AnEntireDocumentCannotAgreeOnAnUnknownProfileOrAnotherCommand(string profile, string command) => Invalid(() =>
        CompensationGroupEvidenceDocument.Create(Metadata().Select(item => item with { Context = item.Context with { RowSchemaProfile = profile, SourceCommand = command } })));

    [Fact]
    public void DeviceAnchorMustDeclareExactlyOneRow()
    {
        var input = Metadata();
        input[8] = input[8] with { Context = input[8].Context with { RowCount = 0 } };
        Invalid(() => CompensationGroupEvidenceDocument.Create(input));
    }

    public static IEnumerable<object[]> SectionBounds()
    {
        foreach (var section in SectionNames)
            yield return [section, section is "beforeGroups" or "afterGroups" ? 32
                : section is "beforeConnectionEndpoints" or "afterConnectionEndpoints" ? 6144
                : section == "deviceAnchor" ? 1 : 3072];
    }

    [Theory]
    [MemberData(nameof(SectionBounds))]
    public void AllDeclaredRowsRespectTheProfileBounds(string section, int maximum)
    {
        var input = Metadata();
        int index = Array.FindIndex(input, item => item.Context.Section == section);
        input[index] = input[index] with { Context = input[index].Context with { RowCount = maximum } };
        Assert.Equal(maximum, CompensationGroupEvidenceDocument.Create(input).Sections[index].Context.RowCount);
        input[index] = input[index] with { Context = input[index].Context with { RowCount = maximum + 1 } };
        Invalid(() => CompensationGroupEvidenceDocument.Create(input));
    }

    [Theory]
    [InlineData("negativeLength")]
    [InlineData("zeroLength")]
    [InlineData("oneByteLength")]
    [InlineData("maxLength")]
    [InlineData("moreBytesThanCapacity")]
    [InlineData("negativeCount")]
    [InlineData("zeroCount")]
    [InlineData("morePartsThanBytes")]
    [InlineData("nullRoot")]
    [InlineData("emptyRoot")]
    [InlineData("uppercaseRoot")]
    [InlineData("shortRoot")]
    [InlineData("longRoot")]
    [InlineData("nonHexRoot")]
    public void SectionManifestMetadataIsNotTrusted(string change)
    {
        var input = Metadata();
        var item = input[0];
        input[0] = change switch
        {
            "negativeLength" => item with { ByteLength = -1 },
            "zeroLength" => item with { ByteLength = 0 },
            "oneByteLength" => item with { ByteLength = 1 },
            "maxLength" => item with { ByteLength = long.MaxValue },
            "moreBytesThanCapacity" => item with { ByteLength = 65537 },
            "negativeCount" => item with { PartCount = -1 },
            "zeroCount" => item with { PartCount = 0 },
            "morePartsThanBytes" => item with { PartCount = 3 },
            "nullRoot" => item with { RootSha256 = null! },
            "emptyRoot" => item with { RootSha256 = "" },
            "uppercaseRoot" => item with { RootSha256 = new string('A', 64) },
            "shortRoot" => item with { RootSha256 = new string('a', 63) },
            "longRoot" => item with { RootSha256 = new string('a', 65) },
            _ => item with { RootSha256 = new string('g', 64) }
        };
        Invalid(() => CompensationGroupEvidenceDocument.Create(input));
    }

    [Fact]
    public void RootFormattingIsInvariantAndSupportsTheHighestAdjacentRevisions()
    {
        var input = Metadata().Select(item => item with { Context = item.Context with { BeforeRevision = long.MaxValue - 1, AfterRevision = long.MaxValue } }).ToArray();
        var previous = CultureInfo.CurrentCulture;
        string root;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ar-SA");
            root = CompensationGroupEvidenceDocument.Create(input).RootSha256;
            Assert.Equal("dcf4109aca60e3a6bb15e97c03f0a12cb2fed286b86a36fa9d3d9b7dce7b3dc5", root);
        }
        finally { CultureInfo.CurrentCulture = previous; }
        Assert.Equal(root, CompensationGroupEvidenceDocument.Create(input).RootSha256);
    }

    [Fact]
    public async Task RealTransportSectionsVerifyInCanonicalOrderUsingOnlyClosedSectionNames()
    {
        var (sections, parts) = await RealSections();
        var document = CompensationGroupEvidenceDocument.Create(sections.Reverse());
        var visited = new List<string>();
        await CompensationGroupEvidenceDocument.VerifyAsync(document, (section, token) =>
        {
            Assert.Equal(Ct, token);
            visited.Add(section);
            return Enumerate(parts[section], token);
        }, Ct);
        Assert.Equal(SectionNames, visited);
    }

    [Theory]
    [MemberData(nameof(Sections))]
    public async Task EverySectionRootBindsItsOwnContextAndPartsIntoTheDocument(string section)
    {
        var (sections, parts) = await RealSections();
        var document = CompensationGroupEvidenceDocument.Create(sections);
        int index = Array.FindIndex(sections, item => item.Context.Section == section);
        sections[index] = sections[index] with { RootSha256 = new string('b', 64) };
        var altered = CompensationGroupEvidenceDocument.Create(sections);
        Assert.NotEqual(document.RootSha256, altered.RootSha256);
        await InvalidAsync(() => CompensationGroupEvidenceDocument.VerifyAsync(altered, (name, token) => Enumerate(parts[name], token), Ct));
    }

    [Theory]
    [MemberData(nameof(Sections))]
    public async Task ChangedBytesInAnySingleSectionPreventDocumentVerification(string section)
    {
        var (sections, parts) = await RealSections();
        var document = CompensationGroupEvidenceDocument.Create(sections);
        var part = parts[section][0];
        var changedBytes = part.Data.ToArray();
        changedBytes[0] = (byte)'!';
        parts[section][0] = part with { Data = changedBytes };
        await InvalidAsync(() => CompensationGroupEvidenceDocument.VerifyAsync(document, (name, token) => Enumerate(parts[name], token), Ct));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("extra")]
    [InlineData("duplicate")]
    [InlineData("wrongIndex")]
    [InlineData("wrongHash")]
    [InlineData("rehashedChangedBytes")]
    [InlineData("nullPart")]
    public async Task AlteredPartsInTheLastSectionAreNotAccepted(string change)
    {
        var (sections, parts) = await RealSections();
        var document = CompensationGroupEvidenceDocument.Create(sections);
        var target = parts["externalDeviceAnchors"];
        var part = target[0];
        switch (change)
        {
            case "missing": target.Clear(); break;
            case "extra": target.Add(part with { Index = 1 }); break;
            case "duplicate": target.Add(part); break;
            case "wrongIndex": target[0] = part with { Index = 1 }; break;
            case "wrongHash": target[0] = part with { Sha256 = new string('b', 64) }; break;
            case "rehashedChangedBytes":
                byte[] bytes = "{}"u8.ToArray();
                target[0] = part with { Data = bytes, Sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)) };
                break;
            default: target[0] = null!; break;
        }
        await InvalidAsync(() => CompensationGroupEvidenceDocument.VerifyAsync(document, (name, token) => Enumerate(parts[name], token), Ct));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("BAD")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb")]
    public async Task AChangedOrMalformedDocumentRootFailsBeforeReadingParts(string? root)
    {
        var document = CompensationGroupEvidenceDocument.Create(Metadata()) with { RootSha256 = root! };
        await InvalidAsync(() => CompensationGroupEvidenceDocument.VerifyAsync(document, MustNotRead, Ct));
    }

    [Theory]
    [InlineData("nullDocument")]
    [InlineData("nullSections")]
    [InlineData("missing")]
    [InlineData("unknownSection")]
    [InlineData("crossContext")]
    [InlineData("invalidMetadata")]
    [InlineData("alteredSectionRoot")]
    public async Task VerifyRevalidatesUntrustedMetadataBeforeCallingTheReader(string change)
    {
        var sections = Metadata();
        var document = CompensationGroupEvidenceDocument.Create(sections);
        document = change switch
        {
            "nullDocument" => null!,
            "nullSections" => document with { Sections = null! },
            "missing" => document with { Sections = sections[..^1] },
            "unknownSection" => document with { Sections = Replace(sections, sections[0] with { Context = sections[0].Context with { Section = "unknown" } }) },
            "crossContext" => document with { Sections = Replace(sections, sections[0] with { Context = sections[0].Context with { ActorId = Guid.NewGuid() } }) },
            "invalidMetadata" => document with { Sections = Replace(sections, sections[0] with { ByteLength = long.MaxValue }) },
            _ => document with { Sections = Replace(sections, sections[0] with { RootSha256 = new string('b', 64) }) }
        };
        await InvalidAsync(() => CompensationGroupEvidenceDocument.VerifyAsync(document, MustNotRead, Ct));
    }

    [Fact]
    public async Task NullReaderAndNullPartStreamFailWithoutSuccess()
    {
        var document = CompensationGroupEvidenceDocument.Create(Metadata());
        await InvalidAsync(() => CompensationGroupEvidenceDocument.VerifyAsync(document, null!, Ct));
        await InvalidAsync(() => CompensationGroupEvidenceDocument.VerifyAsync(document, (_, _) => null!, Ct));
    }

    [Fact]
    public async Task ReaderFailureIsPropagatedAndStopsLaterSections()
    {
        var (sections, parts) = await RealSections();
        var document = CompensationGroupEvidenceDocument.Create(sections);
        var failure = new IOException("isolated test reader failure");
        var visited = new List<string>();
        var observed = await Assert.ThrowsAsync<IOException>(() => CompensationGroupEvidenceDocument.VerifyAsync(document, (section, token) =>
        {
            visited.Add(section);
            return section == "afterGroups" ? throw failure : Enumerate(parts[section], token);
        }, Ct));
        Assert.Same(failure, observed);
        Assert.Equal(new[] { "beforeGroups", "afterGroups" }, visited);
    }

    [Fact]
    public async Task PartEnumerationFailureIsPropagated()
    {
        var document = CompensationGroupEvidenceDocument.Create(Metadata());
        var failure = new IOException("isolated test enumeration failure");
        var observed = await Assert.ThrowsAsync<IOException>(() => CompensationGroupEvidenceDocument.VerifyAsync(document, (_, _) => FailedEnumeration(failure), Ct));
        Assert.Same(failure, observed);
    }

    [Fact]
    public async Task PreCancellationPreventsAnyReaderInvocation()
    {
        var document = CompensationGroupEvidenceDocument.Create(Metadata());
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CompensationGroupEvidenceDocument.VerifyAsync(document, MustNotRead, cancellation.Token));
    }

    [Fact]
    public async Task CancellationInsideReaderPreventsReadingAndLaterSections()
    {
        var document = CompensationGroupEvidenceDocument.Create(Metadata());
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        int calls = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CompensationGroupEvidenceDocument.VerifyAsync(document, (_, _) =>
        {
            calls++;
            cancellation.Cancel();
            return MustNotEnumerate();
        }, cancellation.Token));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task CancellationAtTheEndOfTheLastSectionCannotReturnSuccess()
    {
        var (sections, parts) = await RealSections();
        var document = CompensationGroupEvidenceDocument.Create(sections);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        var visited = new List<string>();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CompensationGroupEvidenceDocument.VerifyAsync(document, (name, token) =>
        {
            visited.Add(name);
            return name == "externalDeviceAnchors" ? CancelAfter(parts[name], cancellation) : Enumerate(parts[name], token);
        }, cancellation.Token));
        Assert.Equal(SectionNames, visited);
    }

    [Fact]
    public async Task VerifyDoesNotClaimToParseJsonOrObserveDeclaredRows()
    {
        var (sections, parts) = await RealSections("not JSON but valid UTF8 😀");
        var document = CompensationGroupEvidenceDocument.Create(sections);
        await CompensationGroupEvidenceDocument.VerifyAsync(document, (name, token) => Enumerate(parts[name], token), Ct);
        Assert.Equal(0, document.Sections[0].Context.RowCount);
    }

    private static CompensationEvidenceManifest[] Replace(CompensationEvidenceManifest[] input, CompensationEvidenceManifest first) => [first, .. input.Skip(1)];

    private static async Task<(CompensationEvidenceManifest[] Sections, Dictionary<string, List<CompensationEvidencePart>> Parts)> RealSections(string? overridePayload = null)
    {
        var sections = new List<CompensationEvidenceManifest>();
        var parts = new Dictionary<string, List<CompensationEvidencePart>>(StringComparer.Ordinal);
        foreach (var section in SectionNames)
        {
            var stored = new List<CompensationEvidencePart>();
            parts.Add(section, stored);
            using var source = new MemoryStream(Encoding.UTF8.GetBytes(overridePayload ?? (section == "deviceAnchor" ? "[{}]" : "[]")));
            sections.Add(await CompensationEvidenceTransport.WriteAsync(Context(section), source, (part, token) =>
            {
                token.ThrowIfCancellationRequested();
                stored.Add(part);
                return Task.CompletedTask;
            }, Ct));
        }
        return (sections.ToArray(), parts);
    }

    private static void Invalid(Action action) => AssertInvalid(Assert.Throws<DomainError>(action));
    private static async Task InvalidAsync(Func<Task> action) => AssertInvalid(await Assert.ThrowsAsync<DomainError>(action));
    private static void AssertInvalid(DomainError error)
    {
        Assert.Equal(422, error.Status);
        Assert.Equal("compensation_evidence_document_invalid", error.Code);
        Assert.Equal(error.Code, error.Message);
        Assert.Null(error.InnerException);
    }

    private static IAsyncEnumerable<CompensationEvidencePart> MustNotRead(string _, CancellationToken __) =>
        throw new InvalidOperationException("reader must not be invoked");

    private static async IAsyncEnumerable<CompensationEvidencePart> MustNotEnumerate()
    {
        yield return await Task.FromException<CompensationEvidencePart>(new InvalidOperationException("parts must not be enumerated"));
    }

    private static async IAsyncEnumerable<CompensationEvidencePart> FailedEnumeration(Exception failure)
    {
        yield return await Task.FromException<CompensationEvidencePart>(failure);
    }

    private static async IAsyncEnumerable<CompensationEvidencePart> Enumerate(IEnumerable<CompensationEvidencePart> parts, [EnumeratorCancellation] CancellationToken token)
    {
        foreach (var part in parts) { token.ThrowIfCancellationRequested(); yield return part; }
        await Task.CompletedTask;
    }

    private static async IAsyncEnumerable<CompensationEvidencePart> CancelAfter(IEnumerable<CompensationEvidencePart> parts, CancellationTokenSource cancellation)
    {
        foreach (var part in parts) yield return part;
        cancellation.Cancel();
        await Task.CompletedTask;
    }

    private sealed class ThirteenThenThrow(CompensationEvidenceManifest[] sections) : IEnumerable<CompensationEvidenceManifest>
    {
        public int ReadCount { get; private set; }
        public bool Disposed { get; private set; }
        public IEnumerator<CompensationEvidenceManifest> GetEnumerator()
        {
            try
            {
                for (int i = 0; i < 13; i++) { ReadCount++; yield return sections[i % sections.Length]; }
                throw new InvalidOperationException("a fourteenth element must not be requested");
            }
            finally { Disposed = true; }
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
