using System.Runtime.CompilerServices;
using System.Text.Json;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class CompensationJournalTransportTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static CompensationEvidenceContext Context()=>new(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),
        "rack.delete","inventory48-journal-v2",2,3,new string('a',64),"before.inventory_site",0);
    public static IEnumerable<object[]> Frames()
    {
        foreach(string phase in new[]{"before","after","beforeAnchor","afterAnchor"})
            foreach(string table in new[]{"inventory_site","inventory_building","inventory_room","inventory_rack","inventory_device","inventory_port_group","inventory_port","inventory_connection","inventory_connection_endpoint"})yield return new object[]{phase+"."+table};
    }
    private static async IAsyncEnumerable<CompensationEvidencePart> Parts(IEnumerable<CompensationEvidencePart> parts,[EnumeratorCancellation]CancellationToken ct)
    {foreach(var part in parts){ct.ThrowIfCancellationRequested();yield return part;await Task.Yield();}}
    [Theory][MemberData(nameof(Frames))]
    public async Task AllThirtySixNativeTableFramesUseTheBoundedTransport(string section)
    {
        var context=Context()with{Section=section};var parts=new List<CompensationEvidencePart>();using var input=new MemoryStream("[]"u8.ToArray());
        var manifest=await CompensationEvidenceTransport.WriteAsync(context,input,(part,_)=>{parts.Add(part);return Task.CompletedTask;},Ct);
        Assert.Equal(context,manifest.Context);Assert.Equal(2,manifest.ByteLength);Assert.Single(parts);
        await CompensationEvidenceTransport.VerifyAsync(manifest,Parts(parts,Ct),Ct);
    }
    [Fact]
    public async Task JournalRowCountIsInt64MetadataWithoutAllocatingFromTheDeclaredCount()
    {
        var options=new JsonSerializerOptions(JsonSerializerDefaults.Web);
        string json=JsonSerializer.Serialize(Context(),options).Replace("\"rowCount\":0","\"rowCount\":2147483648",StringComparison.Ordinal);
        var context=JsonSerializer.Deserialize<CompensationEvidenceContext>(json,options)!;
        using var input=new MemoryStream("[]"u8.ToArray());int parts=0;
        var manifest=await CompensationEvidenceTransport.WriteAsync(context,input,(_,_)=>{parts++;return Task.CompletedTask;},Ct);
        Assert.Equal(2147483648L,manifest.Context.RowCount);Assert.Equal(1,parts);
        // Transport validates metadata/integrity, not whether [] contains that
        // many rows. The journal row repository must independently establish it.
    }
    [Theory][InlineData("before.inventory_unknown")][InlineData("before.hardware_definition")][InlineData("BEFORE.inventory_port")][InlineData("beforeGroups")][InlineData("before.inventory_port ")]
    public void JournalProfileCannotExpandItsClosedTableOrPhaseVocabulary(string section)
        =>Assert.Throws<DomainError>(()=>CompensationEvidenceTransport.ValidateContext(Context()with{Section=section}));
    [Fact]
    public void NewFramesRequireTheirExplicitProfileAndDoNotRelaxTheExistingGroupLimits()
    {
        Assert.Throws<DomainError>(()=>CompensationEvidenceTransport.ValidateContext(Context()with{RowSchemaProfile="inventory48"}));
        Assert.Throws<DomainError>(()=>CompensationEvidenceTransport.ValidateContext(Context()with{RowSchemaProfile="inventory48",Section="beforePorts",RowCount=3073}));
        Assert.Throws<DomainError>(()=>CompensationEvidenceTransport.ValidateContext(Context()with{RowSchemaProfile="inventory48",Section="afterGroups",RowCount=33}));
        Assert.Throws<DomainError>(()=>CompensationEvidenceTransport.ValidateContext(Context()with{RowCount=-1}));
    }
}
