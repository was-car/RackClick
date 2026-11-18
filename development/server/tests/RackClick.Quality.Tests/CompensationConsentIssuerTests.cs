using System.Security.Cryptography;
using System.Text;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class CompensationConsentIssuerTests
{
    private static Actor Actor(Guid? house=null,Guid? user=null,string? hash=null)=>new(user??Guid.Parse("22222222-2222-4222-8222-222222222222"),house??Guid.Parse("11111111-1111-4111-8111-111111111111"),"Synthetic issuer user"){SessionTokenHash=hash??new string('A',64)};
    [Fact]
    public void ANewProcessIssuerDoesNotAcceptTheOtherEpoch()
    {
        var first=new CompensationConsentIssuer();var second=new CompensationConsentIssuer();Assert.NotEqual(Guid.Empty,first.Epoch);Assert.NotEqual(first.Epoch,second.Epoch);
        var error=Assert.Throws<DomainError>(()=>second.RequireEpoch(first.Epoch));Assert.Equal(409,error.Status);
    }
    [Fact]
    public void RestoreRotatesOnceAndInvalidatesAlreadyIssuedContexts()
    {
        var issuer=new CompensationConsentIssuer();var previous=issuer.Epoch;issuer.RequireEpoch(previous);issuer.RotateAfterRestore();
        Assert.NotEqual(previous,issuer.Epoch);Assert.NotEqual(Guid.Empty,issuer.Epoch);Assert.Throws<DomainError>(()=>issuer.RequireEpoch(previous));issuer.RequireEpoch(issuer.Epoch);
    }
    [Fact]
    public void OrdinaryReadsDoNotRenewOrChangeTheEpoch()
    {var issuer=new CompensationConsentIssuer();Guid epoch=issuer.Epoch;for(int i=0;i<1000;i++){Assert.Equal(epoch,issuer.Epoch);issuer.RequireEpoch(epoch);}}
    [Fact]
    public void BindingHasAnIndependentDomainAndPreservesTheLiteralSessionDigest()
    {
        var actor=Actor();string text=$"I02/consent/session/v2\n{actor.HouseId:D}\n{actor.Id:D}\n{actor.SessionTokenHash}\n";
        string expected=Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        Assert.Equal(expected,CompensationConsentIssuer.SessionBinding(actor));Assert.NotEqual(actor.SessionTokenHash,expected);
        Assert.NotEqual(expected,CompensationConsentIssuer.SessionBinding(Actor(hash:new string('a',64))));
    }
    [Fact]
    public void BindingSeparatesUserHouseAndSession()
    {
        string original=CompensationConsentIssuer.SessionBinding(Actor());
        Assert.NotEqual(original,CompensationConsentIssuer.SessionBinding(Actor(house:Guid.NewGuid())));
        Assert.NotEqual(original,CompensationConsentIssuer.SessionBinding(Actor(user:Guid.NewGuid())));
        Assert.NotEqual(original,CompensationConsentIssuer.SessionBinding(Actor(hash:new string('B',64))));
    }
    [Theory]
    [InlineData("")]
    [InlineData("not a session digest")]
    [InlineData("GGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGG")]
    public void MissingOrMalformedSessionBindingIsRejected(string hash)
    {Assert.Throws<DomainError>(()=>CompensationConsentIssuer.SessionBinding(Actor(hash:hash)));}
    [Fact]
    public void MissingIdentityIsRejected()
    {
        Assert.Throws<DomainError>(()=>CompensationConsentIssuer.SessionBinding(Actor(house:Guid.Empty)));
        Assert.Throws<DomainError>(()=>CompensationConsentIssuer.SessionBinding(Actor(user:Guid.Empty)));
    }
    [Fact]
    public void ConcurrentRotationsNeverPublishATornOrEmptyGuid()
    {
        var issuer=new CompensationConsentIssuer();Parallel.For(0,2000,i=>{if((i&3)==0)issuer.RotateAfterRestore();Assert.NotEqual(Guid.Empty,issuer.Epoch);});
    }
}
