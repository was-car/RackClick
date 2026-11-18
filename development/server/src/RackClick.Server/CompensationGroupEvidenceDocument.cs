using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using RackClick.Domain;

namespace RackClick.Server;

public sealed record CompensationGroupEvidenceDocumentManifest(
    IReadOnlyList<CompensationEvidenceManifest> Sections, string RootSha256);

/// <summary>
/// Coherent metadata and hierarchical integrity for the twelve group evidence
/// sections. Create does not read bytes; VerifyAsync also verifies each section's
/// transport integrity and UTF-8. Neither operation parses JSON, observes semantic
/// row counts, validates relationships, authorizes an operation, or persists data.
/// </summary>
/// <remarks>
/// Public root framing is ASCII "I02/evidence/v2/document\n", then one line per
/// section in profile order: section:rowCount:byteLength:partCount:sectionRoot\n.
/// Numbers use invariant decimal and hashes use lowercase SHA-256. A section root
/// indirectly binds its full context and ordered part metadata; the document root
/// does not include itself. This is integrity evidence, not a MAC or authority.
/// </remarks>
public static class CompensationGroupEvidenceDocument
{
    private static readonly string[] SectionNames =
    [
        "beforeGroups", "afterGroups", "beforePorts", "afterPorts",
        "beforeConnections", "afterConnections", "beforeConnectionEndpoints", "afterConnectionEndpoints",
        "deviceAnchor", "externalPortAnchors", "externalGroupAnchors", "externalDeviceAnchors"
    ];

    public static CompensationGroupEvidenceDocumentManifest Create(IEnumerable<CompensationEvidenceManifest> sections)
    {
        Require(sections is not null);
        // Read no more than thirteen elements, even from an unbounded enumerable.
        // Do not trust Count or allocate from caller-declared lengths/counts.
        var input = new List<CompensationEvidenceManifest>(SectionNames.Length);
        foreach (var section in sections)
        {
            Require(input.Count < SectionNames.Length);
            input.Add(section);
        }
        Require(input.Count == SectionNames.Length);

        var ordered = new CompensationEvidenceManifest[SectionNames.Length];
        CompensationEvidenceContext? common = null;
        foreach (var section in input)
        {
            ValidateManifest(section);
            var context = section.Context;
            common ??= context;
            Require(context with { Section = common.Section, RowCount = common.RowCount } == common);
            int index = Array.IndexOf(SectionNames, context.Section);
            Require(index >= 0 && ordered[index] is null);
            ordered[index] = section;
        }

        using var root = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        root.AppendData("I02/evidence/v2/document\n"u8);
        foreach (var section in ordered)
            root.AppendData(Encoding.ASCII.GetBytes(FormattableString.Invariant(
                $"{section.Context.Section}:{section.Context.RowCount}:{section.ByteLength}:{section.PartCount}:{section.RootSha256}\n")));
        // The array is newly owned here; neither the caller's list nor an array
        // exposed through a mutable interface can change the published snapshot.
        return new(Array.AsReadOnly(ordered), Convert.ToHexStringLower(root.GetHashAndReset()));
    }

    public static async Task VerifyAsync(
        CompensationGroupEvidenceDocumentManifest manifest,
        Func<string, CancellationToken, IAsyncEnumerable<CompensationEvidencePart>> readParts,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Require(manifest is not null && readParts is not null);
        var validated = Create(manifest.Sections);
        Require(IsSha256(manifest.RootSha256)
            && string.Equals(validated.RootSha256, manifest.RootSha256, StringComparison.Ordinal));
        ct.ThrowIfCancellationRequested();
        foreach (var section in validated.Sections)
        {
            ct.ThrowIfCancellationRequested();
            // Only a canonical, validated name from the closed list reaches the
            // reader. A reader failure is never converted into successful proof.
            var parts = readParts(section.Context.Section, ct);
            ct.ThrowIfCancellationRequested();
            Require(parts is not null);
            try
            {
                await CompensationEvidenceTransport.VerifyAsync(section, parts, ct).ConfigureAwait(false);
            }
            catch (DomainError error) when (error.Code == "compensation_evidence_invalid") { throw Invalid(); }
            ct.ThrowIfCancellationRequested();
        }
        ct.ThrowIfCancellationRequested();
    }

    private static void ValidateManifest(CompensationEvidenceManifest manifest)
    {
        Require(manifest is not null);
        try { CompensationEvidenceTransport.ValidateContext(manifest.Context); }
        catch (DomainError error) when (error.Code == "compensation_evidence_invalid") { throw Invalid(); }
        var context = manifest.Context;
        Require(string.Equals(context.SourceCommand, "device.editPortGroups", StringComparison.Ordinal)
            && string.Equals(context.RowSchemaProfile, "inventory48", StringComparison.Ordinal));
        Require(context.Section != "deviceAnchor" || context.RowCount == 1);
        // Even a zero-row array requires at least []. No JSON is inspected here.
        Require(manifest.ByteLength >= 2 && manifest.PartCount > 0
            && manifest.PartCount <= manifest.ByteLength
            && manifest.ByteLength <= (long)manifest.PartCount * CompensationEvidenceTransport.PartMaxBytes
            && IsSha256(manifest.RootSha256));
    }

    private static bool IsSha256(string? value) => value is { Length: 64 }
        && value.All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');

    private static void Require([DoesNotReturnIf(false)] bool condition)
    {
        if (!condition) throw Invalid();
    }

    private static DomainError Invalid() => new(422, "compensation_evidence_document_invalid");
}
