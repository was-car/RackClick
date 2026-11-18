using System.Text.Json;
using RackClick.Domain;
using RackClick.Server;
using Xunit;
using AccountLab = RackClick.Quality.Tests.MfaAccountManagementTests.Laboratory;

namespace RackClick.Quality.Tests;

[Collection("MfaHttp")]
public sealed class MfaAdministrationClosureTests
{
    [Fact]
    public async Task OwnResetRequiresPasswordAndVerifiedMfaAndPreservesDeadlineWhileForcingEnrollment()
    {
        await using var lab = await AccountLab.Create();
        await lab.Policy(10);
        var user = await lab.AddUser("closure.self.reset", factor: true, verified: true);
        await lab.Legacy(user.Id);
        await lab.Challenge(user.Id);
        await lab.RecoveryCode(user.Id);
        var before = await lab.Store.ReadOwnMfaStatus(user, true, TestContext.Current.CancellationToken);
        string snapshot = await lab.SnapshotAll();
        var denied = await Assert.ThrowsAsync<DomainError>(() => lab.Store.ChangeOwnMfa(user, "reset",
            new string('x', 32), before.Revision, Guid.NewGuid(), true, TestContext.Current.CancellationToken));
        Assert.Equal("mfa_reauthentication_required", denied.Code);
        Assert.Equal(snapshot, await lab.SnapshotAll());

        var request = Guid.NewGuid();
        string result = await lab.Store.ChangeOwnMfa(user, "reset", AccountLab.Password,
            before.Revision, request, true, TestContext.Current.CancellationToken);
        using var receipt = JsonDocument.Parse(result);
        Assert.Equal("reset", receipt.RootElement.GetProperty("action").GetString());
        Assert.True(receipt.RootElement.GetProperty("signInRequired").GetBoolean());
        var state = receipt.RootElement.GetProperty("resource");
        Assert.True(state.GetProperty("required").GetBoolean());
        Assert.True(state.GetProperty("enrollmentPending").GetBoolean());
        Assert.Equal(before.DeadlineUtc, state.GetProperty("deadlineUtc").GetDateTimeOffset());
        Assert.Equal(0, await lab.Count("SELECT count(*) FROM app_session WHERE user_id=@user", ("user", user.Id)));
        Assert.Equal(0, await lab.Count("SELECT count(*) FROM app_mfa_challenge WHERE user_id=@user AND consumed_at IS NULL", ("user", user.Id)));
        Assert.Equal(0, await lab.Count("SELECT count(*) FROM app_mfa_recovery_code WHERE user_id=@user", ("user", user.Id)));
        Assert.Equal(1, await lab.Count("SELECT count(*) FROM audit_event WHERE request_id=@request AND action='auth.mfa.user.reset'", ("request", request)));
        var login = await lab.Store.AuthenticateForLogin(user.UserName, AccountLab.Password, TestContext.Current.CancellationToken);
        Assert.Null(login.Session);
        Assert.NotNull(login.Challenge);
        Assert.Equal("enroll", login.ChallengePurpose);
    }

    [Fact]
    public async Task AdminMayDisableAnotherFactorWithinGraceWithoutExtendingDeadlineAndReplayIsExact()
    {
        await using var lab = await AccountLab.Create();
        await lab.Policy(10);
        var user = await lab.AddUser("closure.admin.disable", factor: true, verified: true);
        await lab.Legacy(user.Id);
        await lab.Challenge(user.Id);
        await lab.RecoveryCode(user.Id);
        var before = await lab.Store.ReadUserMfaStatus(lab.Admin, user.Id, true, TestContext.Current.CancellationToken);
        var request = Guid.NewGuid();
        string result = await lab.Store.ChangeUserMfa(lab.Admin, user.Id, "disable",
            before.Revision, request, true, TestContext.Current.CancellationToken);
        string after = await lab.SnapshotAll();
        string replay = await lab.Store.ChangeUserMfa(lab.Admin, user.Id, "disable",
            before.Revision, request, true, TestContext.Current.CancellationToken);
        Assert.Equal(result, replay);
        Assert.Equal(after, await lab.SnapshotAll());
        using var receipt = JsonDocument.Parse(result);
        Assert.Equal(user.Id, receipt.RootElement.GetProperty("userId").GetGuid());
        Assert.False(receipt.RootElement.GetProperty("signInRequired").GetBoolean());
        var state = receipt.RootElement.GetProperty("resource");
        Assert.False(state.GetProperty("required").GetBoolean());
        Assert.False(state.GetProperty("enrollmentPending").GetBoolean());
        Assert.Equal("disabled", state.GetProperty("factorState").GetString());
        Assert.Equal(before.DeadlineUtc, state.GetProperty("deadlineUtc").GetDateTimeOffset());
        Assert.False(state.TryGetProperty("secret", out _));
        Assert.False(state.TryGetProperty("secretCiphertext", out _));
        Assert.Equal(0, await lab.Count("SELECT count(*) FROM app_session WHERE user_id=@user", ("user", user.Id)));
        Assert.Equal(0, await lab.Count("SELECT count(*) FROM app_mfa_challenge WHERE user_id=@user AND consumed_at IS NULL", ("user", user.Id)));
        Assert.Equal(0, await lab.Count("SELECT count(*) FROM app_mfa_recovery_code WHERE user_id=@user", ("user", user.Id)));
        Assert.Equal(1, await lab.Count("SELECT count(*) FROM operation WHERE request_id=@request", ("request", request)));
        Assert.Equal(1, await lab.Count("SELECT count(*) FROM audit_event WHERE request_id=@request AND action='auth.mfa.user.disable'", ("request", request)));
        var login = await lab.Store.AuthenticateForLogin(user.UserName, AccountLab.Password, TestContext.Current.CancellationToken);
        Assert.NotNull(login.Session);
        Assert.Null(login.Challenge);
    }
}
