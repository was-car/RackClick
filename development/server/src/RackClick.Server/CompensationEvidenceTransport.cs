using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RackClick.Domain;

namespace RackClick.Server;

public sealed record CompensationEvidenceContext(
    Guid EvidenceId,
    Guid SystemhausId,
    Guid CustomerId,
    Guid ActorId,
    Guid SourceOperationId,
    Guid SourceRequestId,
    Guid ResourceId,
    string SourceCommand,
    string RowSchemaProfile,
    long BeforeRevision,
    long AfterRevision,
    string SourceResultSha256,
    string Section,
    long RowCount);

public sealed record CompensationEvidencePart(int Index, byte[] Data, string Sha256);

public sealed record CompensationEvidenceManifest(
    CompensationEvidenceContext Context, long ByteLength, int PartCount, string RootSha256);

/// <summary>
/// Integrity transport for ONE section, not a row/schema validator, an authorization
/// check, or proof of completeness of all twelve evidence sections. RowCount is a
/// bounded declaration; it is not compared with semantic rows in the UTF-8 payload.
/// Empty streams are rejected even when RowCount is zero: a JSON section needs at
/// least a representation such as []. The transport does not parse that JSON.
/// </summary>
/// <remarks>
/// Public SHA-256 root framing, all framing text ASCII and invariant decimal:
/// "I02/evidence/v2\n" + headerByteLength + ":" + headerUtf8 + "\n";
/// then, for each ordered part: index + ":" + byteLength + ":" + sha256lower + "\n";
/// finally: "end:" + totalByteLength + ":" + partCount + "\n".
/// The length prefix makes the header boundary unambiguous. Part hashes have
/// exactly 64 lowercase hexadecimal characters; indices and lengths have no signs
/// or leading zeroes. The header is a compact Utf8JsonWriter object, default JSON
/// escaping, with exactly the camelCase names in CompensationEvidenceContext's
/// declared order, UUIDs in lowercase D format, and numeric revisions/counts.
/// The root is integrity/coherence evidence, not a MAC against a malicious DB owner.
/// No root/manifest is returned until EOF, UTF-8 flush, and all callbacks succeed.
/// The caller must keep the callbacks and manifest in its own SQL transaction.
/// Codec-owned payload memory is one part array (65536 bytes) and a discarded
/// 1024-char decoder buffer (2048 bytes), plus runtime decoder carry and bounded
/// header/hash metadata. Trimming a final partial array temporarily allocates up
/// to 65535 additional bytes. Arrays retained by persist belong to the caller.
/// </remarks>
public static class CompensationEvidenceTransport
{
    public const int PartMaxBytes = 65536;
    public const string JournalRowSchemaProfile="inventory48-journal-v2";
    internal static readonly IReadOnlyList<string> JournalSections=Array.AsReadOnly(
        (from phase in new[]{"before","after","beforeAnchor","afterAnchor"}
         from table in new[]{"inventory_site","inventory_building","inventory_room","inventory_rack","inventory_device","inventory_port_group","inventory_port","inventory_connection","inventory_connection_endpoint"}
         select phase+"."+table).ToArray());

    public static void ValidateContext(CompensationEvidenceContext context)
    {
        Require(context is not null);
        Require(context.EvidenceId != Guid.Empty && context.SystemhausId != Guid.Empty
            && context.CustomerId != Guid.Empty && context.ActorId != Guid.Empty
            && context.SourceOperationId != Guid.Empty && context.SourceRequestId != Guid.Empty
            && context.ResourceId != Guid.Empty);
        // Check the predecessor first so addition cannot wrap even in an
        // unchecked caller/project; long.MaxValue is a valid AFTER revision.
        Require(context.BeforeRevision >= 1 && context.BeforeRevision < long.MaxValue
            && context.AfterRevision == context.BeforeRevision + 1);
        Require(context.RowSchemaProfile is { Length: >= 1 and <= 64 }
            && context.RowSchemaProfile.All(character => character is >= ' ' and <= '~'));
        Require(IsSha256(context.SourceResultSha256));
        Require(context.SourceCommand is not null);
        try { _ = InventoryCompensationEffects.Get(context.SourceCommand); }
        catch (DomainError error) when (error.Code == "compensation_command_unknown") { throw Invalid(); }
        // Large native rack subgraphs have no forward row cap. Keep their
        // explicit profile separate from the existing group limits; no buffer
        // allocation is based on this 64-bit metadata count.
        if(context.RowSchemaProfile==JournalRowSchemaProfile)
        {
            Require(context.RowCount>=0&&JournalSections.Contains(context.Section,StringComparer.Ordinal));return;
        }
        int maximum = context.Section switch
        {
            "beforeGroups" or "afterGroups" => 32,
            "beforePorts" or "afterPorts" or "beforeConnections" or "afterConnections"
                or "externalPortAnchors" or "externalGroupAnchors" or "externalDeviceAnchors" => 3072,
            "beforeConnectionEndpoints" or "afterConnectionEndpoints" => 6144,
            "deviceAnchor" => 1,
            _ => -1
        };
        Require(context.RowCount >= 0 && context.RowCount <= maximum);
    }

    public static async Task<CompensationEvidenceManifest> WriteAsync(
        CompensationEvidenceContext context,
        Stream source,
        Func<CompensationEvidencePart, CancellationToken, Task> persist,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        ValidateContext(context);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(persist);
        Require(source.CanRead);
        using var root = BeginRoot(context);
        var decoder = new UTF8Encoding(false, true).GetDecoder();
        var characters = new char[1024];
        long totalBytes = 0;
        int partCount = 0;
        bool eof = false;
        while (!eof)
        {
            // This array becomes this part's independent storage. It is never
            // pooled/reused while a persist callback might retain its reference.
            var data = new byte[PartMaxBytes];
            int length = 0;
            while (length < PartMaxBytes)
            {
                ct.ThrowIfCancellationRequested();
                int read = await source.ReadAsync(data.AsMemory(length, PartMaxBytes - length), ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                Require(read >= 0 && read <= PartMaxBytes - length);
                if (read == 0) { eof = true; break; }
                Decode(decoder, data.AsSpan(length, read), characters, flush: false);
                length += read;
            }
            if (length == 0) break;
            if (length != data.Length) Array.Resize(ref data, length);
            string sha256 = Convert.ToHexStringLower(SHA256.HashData(data));
            long nextBytes = AddBytes(totalBytes, length);
            int nextCount = AddPart(partCount);
            AppendPart(root, partCount, length, sha256);
            await persist(new(partCount, data, sha256), ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            totalBytes = nextBytes;
            partCount = nextCount;
        }
        Decode(decoder, ReadOnlySpan<byte>.Empty, characters, flush: true);
        Require(totalBytes > 0);
        ct.ThrowIfCancellationRequested();
        string rootSha256 = EndRoot(root, totalBytes, partCount);
        ct.ThrowIfCancellationRequested();
        return new(context, totalBytes, partCount, rootSha256);
    }

    public static async Task VerifyAsync(
        CompensationEvidenceManifest manifest,
        IAsyncEnumerable<CompensationEvidencePart> parts,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Require(manifest is not null && parts is not null);
        ValidateContext(manifest.Context);
        Require(manifest.ByteLength > 0 && manifest.PartCount > 0 && IsSha256(manifest.RootSha256));
        // Each part has at least one and at most PartMaxBytes bytes. The product
        // uses long arithmetic and is bounded by the API's positive int count.
        Require(manifest.PartCount <= manifest.ByteLength
            && manifest.ByteLength <= (long)manifest.PartCount * PartMaxBytes);
        using var root = BeginRoot(manifest.Context);
        var decoder = new UTF8Encoding(false, true).GetDecoder();
        var characters = new char[1024];
        long totalBytes = 0;
        int partCount = 0;
        await foreach (var part in parts.WithCancellation(ct).ConfigureAwait(false))
        {
            ct.ThrowIfCancellationRequested();
            Require(part is not null && part.Index == partCount && partCount < manifest.PartCount
                && part.Data is { Length: >= 1 and <= PartMaxBytes } && IsSha256(part.Sha256));
            string sha256 = Convert.ToHexStringLower(SHA256.HashData(part.Data));
            Require(string.Equals(sha256, part.Sha256, StringComparison.Ordinal));
            totalBytes = AddBytes(totalBytes, part.Data.Length);
            partCount = AddPart(partCount);
            Require(totalBytes <= manifest.ByteLength);
            Decode(decoder, part.Data, characters, flush: false);
            AppendPart(root, part.Index, part.Data.Length, sha256);
        }
        ct.ThrowIfCancellationRequested();
        Decode(decoder, ReadOnlySpan<byte>.Empty, characters, flush: true);
        Require(totalBytes == manifest.ByteLength && partCount == manifest.PartCount);
        string rootSha256 = EndRoot(root, totalBytes, partCount);
        Require(string.Equals(rootSha256, manifest.RootSha256, StringComparison.Ordinal));
        ct.ThrowIfCancellationRequested();
    }

    private static void Decode(Decoder decoder, ReadOnlySpan<byte> bytes, Span<char> characters, bool flush)
    {
        try
        {
            while (true)
            {
                decoder.Convert(bytes, characters, flush, out int bytesUsed, out int charsUsed, out bool completed);
                bytes = bytes[bytesUsed..];
                if (completed) return;
                Require(bytesUsed != 0 || charsUsed != 0);
            }
        }
        catch (DecoderFallbackException) { throw Invalid(); }
    }

    private static IncrementalHash BeginRoot(CompensationEvidenceContext c)
    {
        var buffer = new ArrayBufferWriter<byte>(1024);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("evidenceId", c.EvidenceId);
            writer.WriteString("systemhausId", c.SystemhausId);
            writer.WriteString("customerId", c.CustomerId);
            writer.WriteString("actorId", c.ActorId);
            writer.WriteString("sourceOperationId", c.SourceOperationId);
            writer.WriteString("sourceRequestId", c.SourceRequestId);
            writer.WriteString("resourceId", c.ResourceId);
            writer.WriteString("sourceCommand", c.SourceCommand);
            writer.WriteString("rowSchemaProfile", c.RowSchemaProfile);
            writer.WriteNumber("beforeRevision", c.BeforeRevision);
            writer.WriteNumber("afterRevision", c.AfterRevision);
            writer.WriteString("sourceResultSha256", c.SourceResultSha256);
            writer.WriteString("section", c.Section);
            writer.WriteNumber("rowCount", c.RowCount);
            writer.WriteEndObject();
        }
        var root = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        root.AppendData("I02/evidence/v2\n"u8);
        root.AppendData(Encoding.ASCII.GetBytes(buffer.WrittenCount.ToString(CultureInfo.InvariantCulture) + ":"));
        root.AppendData(buffer.WrittenSpan);
        root.AppendData("\n"u8);
        return root;
    }

    private static void AppendPart(IncrementalHash root, int index, int length, string sha256) =>
        root.AppendData(Encoding.ASCII.GetBytes(FormattableString.Invariant($"{index}:{length}:{sha256}\n")));

    private static string EndRoot(IncrementalHash root, long length, int count)
    {
        root.AppendData(Encoding.ASCII.GetBytes(FormattableString.Invariant($"end:{length}:{count}\n")));
        return Convert.ToHexStringLower(root.GetHashAndReset());
    }

    private static long AddBytes(long current, int length)
    {
        try { return checked(current + length); }
        catch (OverflowException) { throw Invalid(); }
    }

    private static int AddPart(int current)
    {
        try { return checked(current + 1); }
        catch (OverflowException) { throw Invalid(); }
    }

    private static bool IsSha256(string? value) => value is { Length: 64 }
        && value.All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');

    private static void Require([DoesNotReturnIf(false)] bool condition)
    {
        if (!condition) throw Invalid();
    }

    private static DomainError Invalid() => new(422, "compensation_evidence_invalid");
}
