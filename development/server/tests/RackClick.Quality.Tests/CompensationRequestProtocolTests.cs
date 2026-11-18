using System.Text;
using System.Text.Json;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class CompensationRequestProtocolTests
{
    private static JsonElement Element(string value)=>JsonDocument.Parse(value).RootElement.Clone();
    private static InventoryCommandRequest Request(Guid operation)=>new("operations.compensate",Element("{\"operationId\":\""+operation+"\"}"));
    private static byte[] Ack(Guid[] ports)=>JsonSerializer.SerializeToUtf8Bytes(new{previewId=Guid.NewGuid(),expectedRevision=17L,acknowledgedImpact=true,reservedPortIds=ports,acknowledgedReserved=ports.Length!=0});
    [Fact]public void HeaderIsAbsentOrOneNonemptyUuidReferenceNeverAnIgnoredInvalidValue()
    {
        Assert.Null(CompensationRequestProtocol.ReadConsentReference([]));var id=Guid.NewGuid();Assert.Equal(id,CompensationRequestProtocol.ReadConsentReference([id.ToString("D")]));
        foreach(var values in new[]{new[]{""},new[]{" "},new[]{"invalid"},new[]{Guid.Empty.ToString()},new[]{id+","+id},new[]{id.ToString(),id.ToString()}})
            Assert.Equal(422,Assert.Throws<DomainError>(()=>CompensationRequestProtocol.ReadConsentReference(values)).Status);
    }
    [Fact]public void DigestIncludesEveryPublicIdempotentFieldAndNeverPrivateSessionState()
    {
        var h=Guid.NewGuid();var a=Guid.NewGuid();var c=Guid.NewGuid();var operation=Guid.NewGuid();var consent=Guid.NewGuid();var request=Request(operation);
        string digest=CompensationRequestProtocol.Digest(h,a,c,request,17,consent);Assert.Matches("^[0-9a-f]{64}$",digest);
        string[] others=[CompensationRequestProtocol.Digest(Guid.NewGuid(),a,c,request,17,consent),CompensationRequestProtocol.Digest(h,Guid.NewGuid(),c,request,17,consent),
            CompensationRequestProtocol.Digest(h,a,Guid.NewGuid(),request,17,consent),CompensationRequestProtocol.Digest(h,a,c,Request(Guid.NewGuid()),17,consent),
            CompensationRequestProtocol.Digest(h,a,c,request,18,consent),CompensationRequestProtocol.Digest(h,a,c,request,17,Guid.NewGuid()),
            CompensationRequestProtocol.Digest(h,a,c,request with{Type="operations.redo"},17,consent)];
        Assert.All(others,x=>Assert.NotEqual(digest,x));
        Assert.Equal(digest,CompensationRequestProtocol.Digest(h,a,c,request with{Payload=Element("{  \"operationId\" : \""+operation+"\" }")},17,consent));
    }
    [Theory][InlineData("ports.update")][InlineData("operations.cancel")][InlineData("unknown")]
    public void V2DigestCannotAuthorizeAnotherCommandFamily(string command)
        =>Assert.Throws<DomainError>(()=>CompensationRequestProtocol.Digest(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Request(Guid.NewGuid())with{Type=command},1,Guid.NewGuid()));
    [Theory][InlineData("{}")][InlineData("{\"operationId\":null}")][InlineData("{\"operationId\":42}")]
    [InlineData("{\"operationId\":\"invalid\"}")][InlineData("{\"operationId\":\"00000000-0000-0000-0000-000000000000\"}")]
    [InlineData("{\"operationId\":\"11111111-1111-1111-1111-111111111111\",\"extra\":true}")]
    [InlineData("{\"operationId\":\"11111111-1111-1111-1111-111111111111\",\"operationId\":\"11111111-1111-1111-1111-111111111111\"}")]
    public void V2PayloadIsOneIdentityAndNoSnapshotsOrAmbiguity(string payload)
        =>Assert.Throws<DomainError>(()=>CompensationRequestProtocol.Digest(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),new("operations.compensate",Element(payload)),1,Guid.NewGuid()));
    [Theory][InlineData("ports.update")][InlineData("device.create")][InlineData("operations.compensate")][InlineData("operations.redo")][InlineData("unknown")]
    public void EveryOrdinaryCommandKeepsItsOwnSixteenKiBQuota(string command)
    {
        CompensationRequestProtocol.RequireCommandBody(command,16384,true);
        Assert.Equal(413,Assert.Throws<DomainError>(()=>CompensationRequestProtocol.RequireCommandBody(command,16385,true)).Status);
    }
    [Fact]public void OnlyAnAdmittedGroupV2MayUseTheLargerBodyQuota()
    {
        CompensationRequestProtocol.RequireCommandBody("device.editPortGroups",262144,true);
        Assert.Equal(413,Assert.Throws<DomainError>(()=>CompensationRequestProtocol.RequireCommandBody("device.editPortGroups",262145,true)).Status);
        Assert.Equal(413,Assert.Throws<DomainError>(()=>CompensationRequestProtocol.RequireCommandBody("device.editPortGroups",16385,false)).Status);
    }
    [Fact]public void AcknowledgementCarriesAll9216DistinctIdsWithinItsMeasuredUtf8Quota()
    {
        var ports=Enumerable.Range(0,9216).Select(_=>Guid.NewGuid()).ToArray();byte[] wire=Ack(ports);Assert.True(wire.Length<524288);
        var value=CompensationRequestProtocol.ReadAcknowledgement(wire);Assert.Equal(17,value.ExpectedRevision);Assert.True(value.AcknowledgedImpact);Assert.True(value.AcknowledgedReserved);Assert.Equal(ports,value.ReservedPortIds);
        Assert.Throws<DomainError>(()=>CompensationRequestProtocol.ReadAcknowledgement(Ack([..ports,Guid.NewGuid()])));
        Assert.Equal(413,Assert.Throws<DomainError>(()=>CompensationRequestProtocol.ReadAcknowledgement(new byte[524289])).Status);
    }
    [Fact]public void AcknowledgementRejectsDuplicateEmptySurplusAndUnknownFields()
    {
        var id=Guid.NewGuid();foreach(var ports in new[]{new[]{id,id},new[]{Guid.Empty}})Assert.Throws<DomainError>(()=>CompensationRequestProtocol.ReadAcknowledgement(Ack(ports)));
        string good=Encoding.UTF8.GetString(Ack([]));
        foreach(string malformed in new[]{"{}","{",good.Replace("\"acknowledgedImpact\":true","\"acknowledgedImpact\":false"),good.Replace("\"acknowledgedReserved\":false","\"acknowledgedReserved\":true"),
            good[..^1]+",\"extra\":true}",good[..^1]+",\"acknowledgedImpact\":true}",good.Replace("\"expectedRevision\":17","\"expectedRevision\":17.5")})
            Assert.Throws<DomainError>(()=>CompensationRequestProtocol.ReadAcknowledgement(Encoding.UTF8.GetBytes(malformed)));
    }
    [Fact]public void GroupIdsHaveTheirOwn3072BoundWithoutChangingOrdinaryIdReaders()
    {
        var ports=Enumerable.Range(0,3072).Select(_=>Guid.NewGuid()).ToArray();var data=JsonSerializer.SerializeToElement(ports);
        Assert.Equal(ports,CompensationRequestProtocol.ReadGroupPortIds(data));Assert.Empty(CompensationRequestProtocol.ReadGroupPortIds(Element("[]")));
        foreach(var invalid in new[]{Element("{}"),Element("[null]"),Element("[42]"),Element("[\"invalid\"]"),JsonSerializer.SerializeToElement(new[]{ports[0],ports[0]}),JsonSerializer.SerializeToElement(new[]{Guid.Empty}),JsonSerializer.SerializeToElement(ports.Append(Guid.NewGuid()))})
            Assert.Throws<DomainError>(()=>CompensationRequestProtocol.ReadGroupPortIds(invalid));
    }
}
