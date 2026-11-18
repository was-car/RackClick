using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Issuer serialization only. PostgreSQL/Restore admission is tested separately;
// these barriers prove callback order without a sleep or a fabricated DB clock.
public sealed class CompensationConsentCommitTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static TaskCompletionSource Signal()=>new(TaskCreationOptions.RunContinuationsAsynchronously);
    [Fact]public async Task RestoreRotatesOnlyAfterTheActualCommitReturns()
    {
        var issuer=new CompensationConsentIssuer();Guid before=issuer.Epoch;var order=new List<string>();
        await issuer.CommitRestoreAsync(_=>{Assert.Equal(before,issuer.Epoch);order.Add("validate");return Task.CompletedTask;},
            _=>{Assert.Equal(before,issuer.Epoch);order.Add("commit");return Task.CompletedTask;},Ct);
        Assert.NotEqual(before,issuer.Epoch);Assert.Equal(new[]{"validate","commit"},order);
    }
    [Fact]public async Task FailedRestoreCommitDoesNotInvalidateExistingEpoch()
    {
        var issuer=new CompensationConsentIssuer();Guid before=issuer.Epoch;
        await Assert.ThrowsAsync<InvalidOperationException>(()=>issuer.CommitRestoreAsync(_=>Task.CompletedTask,
            _=>throw new InvalidOperationException("Synthetic commit failure"),Ct));Assert.Equal(before,issuer.Epoch);
    }
    [Fact]public async Task AStalePendingCommitNeverValidatesOrCommits()
    {
        var issuer=new CompensationConsentIssuer();Guid before=issuer.Epoch;issuer.RotateAfterRestore();int calls=0;
        var error=await Assert.ThrowsAsync<DomainError>(()=>issuer.CommitAsync(before,_=>{calls++;return Task.CompletedTask;},_=>{calls++;return Task.CompletedTask;},Ct));
        Assert.Equal("compensation_consent_epoch_changed",error.Code);Assert.Equal(0,calls);
    }
    [Fact]public async Task AWaitingPendingCommitCannotSlipBetweenRestoreCommitAndRotation()
    {
        var issuer=new CompensationConsentIssuer();Guid before=issuer.Epoch;var entered=Signal();var release=Signal();int pending=0;
        Task restore=issuer.CommitRestoreAsync(async _=>{entered.SetResult();await release.Task.WaitAsync(Ct);},_=>Task.CompletedTask,Ct);
        await entered.Task.WaitAsync(Ct);
        Task waiting=issuer.CommitAsync(before,_=>{pending++;return Task.CompletedTask;},_=>{pending++;return Task.CompletedTask;},Ct);
        Assert.False(waiting.IsCompleted);release.SetResult();await restore;
        var error=await Assert.ThrowsAsync<DomainError>(async()=>await waiting);Assert.Equal("compensation_consent_epoch_changed",error.Code);Assert.Equal(0,pending);
    }
    [Fact]public async Task ValidationOccursAfterTheCommitGateWaitNotBeforeIt()
    {
        var issuer=new CompensationConsentIssuer();var entered=Signal();var release=Signal();bool expired=false;int commits=0;
        Task first=issuer.CommitAsync(issuer.Epoch,async _=>{entered.SetResult();await release.Task.WaitAsync(Ct);},_=>Task.CompletedTask,Ct);
        await entered.Task.WaitAsync(Ct);
        Task second=issuer.CommitAsync(issuer.Epoch,_=>{Assert.True(expired);throw new DomainError(409,"synthetic_expired");},_=>{commits++;return Task.CompletedTask;},Ct);
        Assert.False(second.IsCompleted);expired=true;release.SetResult();await first;
        var error=await Assert.ThrowsAsync<DomainError>(async()=>await second);Assert.Equal("synthetic_expired",error.Code);Assert.Equal(0,commits);
    }
    [Fact]public async Task ValidationFailureReleasesTheGateForTheNextValidCommit()
    {
        var issuer=new CompensationConsentIssuer();int commits=0;
        await Assert.ThrowsAsync<DomainError>(()=>issuer.CommitAsync(issuer.Epoch,_=>throw new DomainError(409,"synthetic_expired"),_=>Task.CompletedTask,Ct));
        await issuer.CommitAsync(issuer.Epoch,_=>Task.CompletedTask,_=>{commits++;return Task.CompletedTask;},Ct);Assert.Equal(1,commits);
    }
}
