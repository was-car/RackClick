using System.Runtime.CompilerServices;
using RackClick.Domain;
using RackClick.Server;
using Xunit;
namespace RackClick.Quality.Tests;
public sealed class CompensationJournalEvidenceDocumentTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static readonly string[] Names=(from phase in new[]{"before","after","beforeAnchor","afterAnchor"}
        from table in new[]{"inventory_site","inventory_building","inventory_room","inventory_rack","inventory_device","inventory_port_group","inventory_port","inventory_connection","inventory_connection_endpoint"}select phase+"."+table).ToArray();
    private static CompensationEvidenceContext Context(string section)=>new(
        Guid.Parse("10000000-0000-0000-0000-000000000001"),Guid.Parse("20000000-0000-0000-0000-000000000002"),
        Guid.Parse("30000000-0000-0000-0000-000000000003"),Guid.Parse("40000000-0000-0000-0000-000000000004"),
        Guid.Parse("50000000-0000-0000-0000-000000000005"),Guid.Parse("60000000-0000-0000-0000-000000000006"),
        Guid.Parse("70000000-0000-0000-0000-000000000007"),"rack.delete","inventory48-journal-v2",2,3,new string('a',64),section,0);
    private static async Task<CompensationEvidenceManifest[]> Frames()
    {
        var result=new List<CompensationEvidenceManifest>();foreach(string name in Names)
        {using var source=new MemoryStream("[]"u8.ToArray());result.Add(await CompensationEvidenceTransport.WriteAsync(Context(name),source,(_,_)=>Task.CompletedTask,Ct));}
        return result.ToArray();
    }
    private static async IAsyncEnumerable<CompensationEvidencePart> Read(string section,[EnumeratorCancellation]CancellationToken ct)
    {ct.ThrowIfCancellationRequested();yield return new(0,"[]"u8.ToArray(),"4f53cda18c2baa0c0354bb5f9a3ecbe5ed12ab4d8e11ba873c2f11161202b945");await Task.Yield();}
    [Fact]public async Task AllFramesHaveOneIndependentLiteralRootAndVerifyTheirActualBytes()
    {
        var document=CompensationJournalEvidenceDocument.Create(await Frames());Assert.Equal("821dd9c5b1378e874c87b9519db63a8e2545ec3a703a92b77237e36472e47e7e",document.RootSha256);
        Assert.Equal(Names,document.Sections.Select(x=>x.Context.Section));await CompensationJournalEvidenceDocument.VerifyAsync(document,Read,Ct);
    }
    [Fact]public async Task OrderIsCanonicalAndTheInputArrayCannotRewriteThePublishedManifest()
    {
        var input=await Frames();var document=CompensationJournalEvidenceDocument.Create(input.Reverse());
        input[0]=input[0]with{RootSha256=new string('b',64)};Assert.Equal("821dd9c5b1378e874c87b9519db63a8e2545ec3a703a92b77237e36472e47e7e",document.RootSha256);Assert.Equal(Names,document.Sections.Select(x=>x.Context.Section));
        await CompensationJournalEvidenceDocument.VerifyAsync(document,Read,Ct);
    }
    [Fact]public async Task EveryMissingOrDuplicatedFrameIsRejected()
    {
        var frames=await Frames();for(int i=0;i<36;i++)
        {Assert.Throws<DomainError>(()=>CompensationJournalEvidenceDocument.Create(frames.Where((_,n)=>n!=i)));var bad=frames.ToArray();bad[i]=frames[(i+1)%36];Assert.Throws<DomainError>(()=>CompensationJournalEvidenceDocument.Create(bad));}
    }
    [Fact]public async Task AnUnboundedEnumerableIsStoppedBeforeItCanAllocateWithoutLimit()
    {
        var frame=(await Frames())[0];int visited=0;IEnumerable<CompensationEvidenceManifest> Infinite()
        {while(true){if(++visited>37)throw new InvalidOperationException("Unbounded input enumerated past its contract");yield return frame;}}
        Assert.Throws<DomainError>(()=>CompensationJournalEvidenceDocument.Create(Infinite()));Assert.InRange(visited,1,37);
    }
    [Fact]public async Task AFrameCannotChangeItsOwnerSourceRevisionOrSchemaInsideTheDocument()
    {
        var frames=await Frames();var c=frames[0].Context;
        foreach(var changed in new[]{c with{ActorId=Guid.NewGuid()},c with{SourceOperationId=Guid.NewGuid()},c with{CustomerId=Guid.NewGuid()},c with{BeforeRevision=3,AfterRevision=4},c with{RowSchemaProfile="inventory48"}})
        {var bad=frames.ToArray();bad[0]=bad[0]with{Context=changed};Assert.Throws<DomainError>(()=>CompensationJournalEvidenceDocument.Create(bad));}
    }
    [Fact]public async Task MetadataAndContentTamperingAreRejectedSeparately()
    {
        var frames=await Frames();var document=CompensationJournalEvidenceDocument.Create(frames);
        await Assert.ThrowsAsync<DomainError>(()=>CompensationJournalEvidenceDocument.VerifyAsync(document with{RootSha256=new string('b',64)},Read,Ct));
        var altered=frames.ToArray();altered[0]=altered[0]with{RootSha256=new string('b',64)};var consistentMetadata=CompensationJournalEvidenceDocument.Create(altered);
        await Assert.ThrowsAsync<DomainError>(()=>CompensationJournalEvidenceDocument.VerifyAsync(consistentMetadata,Read,Ct));
    }
    [Fact]public async Task CancellationBeforeVerificationPerformsNoPartRead()
    {
        var document=CompensationJournalEvidenceDocument.Create(await Frames());using var stopped=new CancellationTokenSource();await stopped.CancelAsync();int reads=0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>CompensationJournalEvidenceDocument.VerifyAsync(document,(name,ct)=>{reads++;return Read(name,ct);},stopped.Token));Assert.Equal(0,reads);
    }
}
