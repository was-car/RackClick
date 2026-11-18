using System.Diagnostics;
using System.Text.Json;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;
using Lab = RackClick.Quality.Tests.MfaAccountManagementTests.Laboratory;

namespace RackClick.Quality.Tests;

public sealed class MfaAdministrationConcurrencyTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NewGlobalGrantsOrGroupMembershipNeverUpgradeAPasswordOnlySession(bool byMembership)
    {
        await using var lab = await Lab.Create();
        var actor = await lab.AddUser("new.global");
        var target = await lab.AddUser("managed.target");
        var group = Guid.NewGuid();
        await lab.Execute("INSERT INTO user_group(id,systemhaus_id,name) VALUES(@group,@house,'New global group')",
            ("group", group), ("house", lab.House));
        long revision = 1;
        if (!byMembership)
            await lab.Store.SetOrCancelGroupMember(lab.Admin, group, new(actor.Id, true), false, revision++, Guid.NewGuid(), Ct);
        foreach (var capability in new[] { "security.manage", "systemhaus.manage" })
            await lab.Store.SetOrCancelGrant(lab.Admin, group,
                new(Guid.NewGuid(), capability, "systemhaus", null, true), false, revision++, Guid.NewGuid(), Ct);
        if (byMembership)
            await lab.Store.SetOrCancelGroupMember(lab.Admin, group, new(actor.Id, true), false, revision++, Guid.NewGuid(), Ct);

        var status = await lab.Store.ReadOwnMfaStatus(actor, true, Ct);
        Assert.True(status.GlobalAdministratorExempt);
        Assert.False(status.SessionMfaVerified);
        Assert.Equal(0, await lab.Count("SELECT count(*) FROM app_session WHERE user_id=@user AND mfa_verified_at IS NOT NULL", ("user", actor.Id)));
        var before = await lab.SnapshotAll();
        var denied = await Assert.ThrowsAsync<DomainError>(() =>
            lab.Store.ChangeUserMfa(actor, target.Id, "enable", revision, Guid.NewGuid(), true, Ct));
        Assert.Equal(403, denied.Status);
        Assert.Equal("mfa_verification_required", denied.Code);
        Assert.Equal(before, await lab.SnapshotAll());

        // A new verified fixture session is the positive control; grants alone did not provide it.
        var verified = await lab.Session(actor.Id, true);
        await lab.Store.ChangeUserMfa(verified, target.Id, "enable", revision, Guid.NewGuid(), true, Ct);
        Assert.Equal(1, await lab.Count("SELECT count(*) FROM app_mfa_user WHERE user_id=@user AND enrollment_pending", ("user", target.Id)));
        Assert.Equal(0, await lab.Count("SELECT count(*) FROM app_session WHERE token_hash=@token AND mfa_verified_at IS NOT NULL", ("token", actor.SessionTokenHash!)));
    }

    [Fact]
    public async Task DifferentConcurrentChangesAtTheSameRevisionCommitOnlyOneAndRevokeAllTargetAccess()
    {
        await using var lab = await Lab.Create();
        var target = await lab.AddUser("concurrent.target", factor: true, verified: true);
        await lab.Session(target.Id, false);
        await lab.Challenge(target.Id); await lab.Challenge(target.Id); await lab.RecoveryCode(target.Id);
        string app = "mfa-concurrency-" + Guid.NewGuid().ToString("N");
        await using var source = TaggedSource(lab, app);
        var store = new PostgresStore(source) { MfaAvailable = true };
        await using var blocker = await lab.RuntimeSource.OpenConnectionAsync(Ct);
        await using var held = await blocker.BeginTransactionAsync(Ct);
        await HoldHouse(blocker, held);
        var reset = Capture(() => store.ChangeUserMfa(lab.Admin, target.Id, "reset", 1, Guid.NewGuid(), true, Ct));
        var disable = Capture(() => store.ChangeUserMfa(lab.Admin, target.Id, "disable", 1, Guid.NewGuid(), true, Ct));
        try { await WaitForBlocked(lab, app, 2); }
        finally { await held.CommitAsync(Ct); }
        var results = await Task.WhenAll(reset, disable).WaitAsync(TimeSpan.FromSeconds(15), Ct);
        Assert.Single(results, r => r.Error is null);
        var conflict = Assert.IsType<DomainError>(Assert.Single(results, r => r.Error is not null).Error);
        Assert.Equal(412, conflict.Status);
        Assert.Equal(2, await lab.Count("SELECT revision FROM systemhaus"));
        Assert.Equal(1, await lab.Count("SELECT count(*) FROM operation"));
        Assert.Equal(1, await lab.Count("SELECT count(*) FROM audit_event WHERE action LIKE 'auth.mfa.user.%'"));
        await AssertRevoked(lab, target.Id);
        var result = JsonSerializer.Deserialize<JsonElement>(results.Single(r => r.Error is null).Json!);
        bool resetWon = result.GetProperty("action").GetString() == "reset";
        Assert.Equal(resetWon ? 1 : 0, await lab.Count("SELECT count(*) FROM app_mfa_user WHERE user_id=@user AND mfa_required AND enrollment_pending", ("user", target.Id)));
        Assert.Equal(1, await lab.Count("SELECT count(*) FROM app_mfa_factor WHERE user_id=@user AND state='disabled'", ("user", target.Id)));
        Assert.Equal(1, await lab.Count("SELECT count(*) FROM audit_event WHERE (after_json->>'revokedSessions')::int=2 AND (after_json->>'revokedChallenges')::int=2"));
    }

    [Fact]
    public async Task ConcurrentIdenticalRequestReturnsOneReceiptAndDoesNotRepeatRevocationOrAudit()
    {
        await using var lab = await Lab.Create();
        var target = await lab.AddUser("replay.target", factor: true, verified: true);
        await lab.Challenge(target.Id); await lab.RecoveryCode(target.Id);
        string app = "mfa-replay-" + Guid.NewGuid().ToString("N");
        await using var source = TaggedSource(lab, app);
        var store = new PostgresStore(source) { MfaAvailable = true };
        await using var blocker = await lab.RuntimeSource.OpenConnectionAsync(Ct);
        await using var held = await blocker.BeginTransactionAsync(Ct);
        await HoldHouse(blocker, held);
        var request = Guid.NewGuid();
        var first = store.ChangeUserMfa(lab.Admin, target.Id, "reset", 1, request, true, Ct);
        var second = store.ChangeUserMfa(lab.Admin, target.Id, "reset", 1, request, true, Ct);
        try { await WaitForBlocked(lab, app, 2); }
        finally { await held.CommitAsync(Ct); }
        var results = await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(15), Ct);
        Assert.Equal(results[0], results[1]);
        Assert.Equal(2, await lab.Count("SELECT revision FROM systemhaus"));
        Assert.Equal(2, await lab.Count("SELECT revision FROM app_mfa_user WHERE user_id=@user", ("user", target.Id)));
        Assert.Equal(1, await lab.Count("SELECT count(*) FROM operation"));
        Assert.Equal(1, await lab.Count("SELECT count(*) FROM audit_event WHERE action='auth.mfa.user.reset'"));
        await AssertRevoked(lab, target.Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AuthorityOrSessionRevokedWhileWaitingCannotAuthorizeTheQueuedChange(bool revokeSession)
    {
        await using var lab = await Lab.Create();
        var target = await lab.AddUser("waiting.target", factor: true, verified: true);
        await lab.Challenge(target.Id); await lab.RecoveryCode(target.Id);
        var before = await lab.Snapshot("app_user", "app_mfa_user", "app_mfa_factor", "app_mfa_recovery_code", "app_mfa_challenge", "systemhaus", "operation", "audit_event");
        string app = "mfa-revalidate-" + Guid.NewGuid().ToString("N");
        await using var source = TaggedSource(lab, app);
        var store = new PostgresStore(source) { MfaAvailable = true };
        await using var blocker = await lab.RuntimeSource.OpenConnectionAsync(Ct);
        await using var held = await blocker.BeginTransactionAsync(Ct);
        await HoldHouse(blocker, held);
        var pending = Capture(() => store.ChangeUserMfa(lab.Admin, target.Id, "reset", 1, Guid.NewGuid(), true, Ct));
        try
        {
            await WaitForBlocked(lab, app, 1);
            // Controlled fixture transaction models a revocation committed before the queued command acquires the lock.
            await using var revoke = new NpgsqlCommand(revokeSession
                ? "DELETE FROM app_session WHERE token_hash=@token"
                : "DELETE FROM permission_grant WHERE capability='security.manage'", blocker, held);
            if (revokeSession) revoke.Parameters.AddWithValue("token", lab.Admin.SessionTokenHash!);
            Assert.Equal(1, await revoke.ExecuteNonQueryAsync(Ct));
        }
        finally { await held.CommitAsync(Ct); }
        var result = await pending.WaitAsync(TimeSpan.FromSeconds(15), Ct);
        var error = Assert.IsType<DomainError>(result.Error);
        Assert.Equal(revokeSession ? 401 : 403, error.Status);
        Assert.Equal(before, await lab.Snapshot("app_user", "app_mfa_user", "app_mfa_factor", "app_mfa_recovery_code", "app_mfa_challenge", "systemhaus", "operation", "audit_event"));
        Assert.Equal(1, await lab.Count("SELECT count(*) FROM app_session WHERE user_id=@user", ("user", target.Id)));
    }

    [Fact]
    public async Task FailureInReceiptAfterAuditRollsBackEveryRevocationAndRevisionAndAllowsANewAttempt()
    {
        await using var lab = await Lab.Create();
        var target = await lab.AddUser("late.failure", factor: true, verified: true);
        await lab.Session(target.Id, false); await lab.Challenge(target.Id); await lab.RecoveryCode(target.Id);
        await lab.Execute("""
            CREATE FUNCTION reject_mfa_receipt_fixture() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN IF NEW.result_json->>'action'='reset' THEN RAISE EXCEPTION 'fixture_receipt_failure'; END IF; RETURN NEW; END $$;
            CREATE TRIGGER reject_mfa_receipt_fixture BEFORE INSERT ON operation FOR EACH ROW EXECUTE FUNCTION reject_mfa_receipt_fixture();
            """);
        var before = await lab.SnapshotAll(); var request = Guid.NewGuid();
        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            lab.Store.ChangeUserMfa(lab.Admin, target.Id, "reset", 1, request, true, Ct));
        Assert.Equal("P0001", error.SqlState);
        Assert.Equal(before, await lab.SnapshotAll());
        await lab.Execute("DROP TRIGGER reject_mfa_receipt_fixture ON operation; DROP FUNCTION reject_mfa_receipt_fixture()");
        await lab.Store.ChangeUserMfa(lab.Admin, target.Id, "reset", 1, request, true, Ct);
        await AssertRevoked(lab, target.Id);
        Assert.Equal(1, await lab.Count("SELECT count(*) FROM operation"));
        Assert.Equal(1, await lab.Count("SELECT count(*) FROM audit_event WHERE action='auth.mfa.user.reset'"));
        Assert.Equal(2, await lab.Count("SELECT revision FROM systemhaus"));
    }

    private static NpgsqlDataSource TaggedSource(Lab lab, string name) => NpgsqlDataSource.Create(
        new NpgsqlConnectionStringBuilder(lab.RuntimeConnection) { ApplicationName = name }.ConnectionString);

    private static async Task HoldHouse(NpgsqlConnection db, NpgsqlTransaction tx)
    {
        await using var hold = new NpgsqlCommand("SELECT id FROM systemhaus FOR UPDATE", db, tx);
        await hold.ExecuteScalarAsync(Ct);
    }

    private static async Task WaitForBlocked(Lab lab, string app, int count)
    {
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < TimeSpan.FromSeconds(10))
        {
            if (await lab.Count("SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND application_name=@app AND cardinality(pg_blocking_pids(pid))>0", ("app", app)) >= count) return;
            await Task.Delay(25, Ct);
        }
        Assert.Fail("Expected requests were not observed blocked in PostgreSQL.");
    }

    private static async Task<(string? Json, Exception? Error)> Capture(Func<Task<string>> action)
    {
        try { return (await action(), null); }
        catch (Exception error) { return (null, error); }
    }

    private static async Task AssertRevoked(Lab lab, Guid user)
    {
        Assert.Equal(0, await lab.Count("SELECT count(*) FROM app_session WHERE user_id=@user", ("user", user)));
        Assert.Equal(0, await lab.Count("SELECT count(*) FROM app_mfa_challenge WHERE user_id=@user AND consumed_at IS NULL", ("user", user)));
        Assert.Equal(0, await lab.Count("SELECT count(*) FROM app_mfa_recovery_code WHERE user_id=@user", ("user", user)));
    }
}
