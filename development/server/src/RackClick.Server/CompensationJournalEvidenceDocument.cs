using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using RackClick.Domain;

namespace RackClick.Server;

public sealed record CompensationJournalEvidenceDocumentManifest(IReadOnlyList<CompensationEvidenceManifest> Sections,string RootSha256);

/// <summary>Integrity of the 36 native-row frames. No row semantics, authority,
/// current-state comparison or inverse eligibility is inferred from this root.</summary>
public static class CompensationJournalEvidenceDocument
{
    public static CompensationJournalEvidenceDocumentManifest Create(IEnumerable<CompensationEvidenceManifest> sections)
    {
        Require(sections is not null);var names=CompensationEvidenceTransport.JournalSections;
        var ordered=new CompensationEvidenceManifest[names.Count];int count=0;CompensationEvidenceContext? common=null;
        foreach(var section in sections)
        {
            Require(++count<=names.Count);Validate(section);var context=section.Context;
            common??=context;Require(context with{Section=common.Section,RowCount=common.RowCount}==common);
            int index=-1;for(int i=0;i<names.Count;i++)if(names[i]==context.Section){index=i;break;}
            Require(index>=0&&ordered[index]is null);ordered[index]=section;
        }
        Require(count==names.Count);
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData("I02/evidence/v2/journal-document\n"u8);
        foreach(var frame in ordered)hash.AppendData(Encoding.ASCII.GetBytes(FormattableString.Invariant(
            $"{frame.Context.Section}:{frame.Context.RowCount}:{frame.ByteLength}:{frame.PartCount}:{frame.RootSha256}\n")));
        return new(Array.AsReadOnly(ordered),Convert.ToHexStringLower(hash.GetHashAndReset()));
    }
    public static async Task VerifyAsync(CompensationJournalEvidenceDocumentManifest manifest,
        Func<string,CancellationToken,IAsyncEnumerable<CompensationEvidencePart>> readParts,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();Require(manifest is not null&&readParts is not null);
        var canonical=Create(manifest.Sections);Require(canonical.RootSha256==manifest.RootSha256);
        foreach(var frame in canonical.Sections)
        {
            ct.ThrowIfCancellationRequested();var parts=readParts(frame.Context.Section,ct);Require(parts is not null);
            try{await CompensationEvidenceTransport.VerifyAsync(frame,parts,ct).ConfigureAwait(false);}
            catch(DomainError e)when(e.Code=="compensation_evidence_invalid"){throw Invalid();}
        }
        ct.ThrowIfCancellationRequested();
    }
    private static void Validate(CompensationEvidenceManifest section)
    {
        Require(section is not null);
        try{CompensationEvidenceTransport.ValidateContext(section.Context);}
        catch(DomainError e)when(e.Code=="compensation_evidence_invalid"){throw Invalid();}
        Require(section.Context.RowSchemaProfile==CompensationEvidenceTransport.JournalRowSchemaProfile
            &&section.ByteLength>=2&&section.PartCount>0&&section.PartCount<=section.ByteLength
            &&section.ByteLength<=(long)section.PartCount*CompensationEvidenceTransport.PartMaxBytes
            &&section.RootSha256 is{Length:64}&&section.RootSha256.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f'));
    }
    private static DomainError Invalid()=>new(422,"compensation_journal_document_invalid");
    private static void Require([DoesNotReturnIf(false)]bool condition){if(!condition)throw Invalid();}
}
