using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Npgsql;
using RackClick.Server;
using Xunit;
using H = RackClick.Quality.Tests.MfaHttpMatrixFixture;

namespace RackClick.Quality.Tests;

// A-03.02: raw durable attribution, not the public audit-detail projection. Fresh PG databases,
// restricted runtime and the existing WAF/DI host; this does not exercise TLS, DPAPI or a service.
[Collection("MfaHttp")]
public sealed class A03MfaAuditAttributionTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private const long HouseBefore = 101, PolicyBefore = 37;
    private static readonly string[] RevisionFields = ["revisionScope", "revisionBefore", "revisionAfter"];

    [Fact]
    public async Task AccountAndCodeGenerationCaptureObservedHouseRevisionsWithAtomicRetryAndSafeReplay()
    {
        await using var h = await H.Create();
        var session = await h.Enroll();
        await using var runtime = NpgsqlDataSource.Create(h.RuntimeConnection);
        var store = new PostgresStore(runtime) { MfaAvailable = true };
        var actor = (await store.Session(session.Cookie.Split('=', 2)[1], Ct))!.Actor;
        var target = Guid.NewGuid();
        await h.Execute("""
            INSERT INTO app_user(id,systemhaus_id,username,password_hash) VALUES(@user,@house,'a03.target',@hash);
            INSERT INTO app_mfa_user(systemhaus_id,user_id,mfa_required,enrollment_pending,revision)
              VALUES(@house,@user,false,false,37);
            UPDATE systemhaus SET revision=101 WHERE id=@house;
            """, ("user", target), ("house", h.House), ("hash", Secrets.PasswordHash("a03.target", H.Password)));
        await ChangeReturnedRevision(h, "systemhaus");
        var request = Guid.NewGuid();
        const string accountAction = "auth.mfa.user.enable";
        await FailAfterAudit(h, accountAction);
        var before = await Snapshot(h);
        await AuditException(() => store.ChangeUserMfa(actor, target, "enable", HouseBefore, request, true, Ct));
        Assert.True(before == await Snapshot(h), "Failed account audit changed durable security state.");
        await ClearFailure(h);
        var result = await store.ChangeUserMfa(actor, target, "enable", HouseBefore, request, true, Ct);
        var after = await House(h);
        var account = await Audit(h, accountAction, actor.Id, target, request);
        Pair(account.After, "systemhaus", HouseBefore, after,
            "required", "enrollmentPending", "factorState", "revokedSessions", "revokedChallenges");
        Assert.False(account.Before!.Value.GetProperty("required").GetBoolean());
        Assert.True(account.After.GetProperty("required").GetBoolean());
        before = await Snapshot(h);
        Assert.Equal(result, await store.ChangeUserMfa(actor, target, "enable", HouseBefore, request, true, Ct));
        Assert.True(before == await Snapshot(h), "Account replay changed state or duplicated its audit.");

        request = Guid.NewGuid();
        const string codesAction = "auth.mfa.recovery_codes.generated";
        await FailAfterAudit(h, codesAction);
        before = await Snapshot(h);
        await AuditException(() => store.GenerateOwnRecoveryCodes(actor, H.Password, after, request, true, Ct));
        Assert.True(before == await Snapshot(h), "Failed generation audit changed codes or its receipt.");
        await ClearFailure(h);
        var generated = await store.GenerateOwnRecoveryCodes(actor, H.Password, after, request, true, Ct);
        var codes = await Audit(h, codesAction, actor.Id, actor.Id, request);
        Pair(codes.After, "systemhaus", after, await House(h), "remaining", "invalidated");
        Assert.Null(codes.Before);
        Assert.Equal(10, codes.After.GetProperty("remaining").GetInt32());
        Assert.Equal(0, codes.After.GetProperty("invalidated").GetInt32());
        before = await Snapshot(h);
        var replay = await store.GenerateOwnRecoveryCodes(actor, H.Password, after, request, true, Ct);
        Assert.Null(replay.Codes); Assert.False(replay.CodesAvailable);
        Assert.True(before == await Snapshot(h), "Generation replay changed codes, revisions or audit.");
        var rawAudit = await Text(h, "SELECT jsonb_agg(to_jsonb(a))::text FROM audit_event a");
        foreach (var code in generated.Codes!) Assert.False(rawAudit.Contains(code, StringComparison.Ordinal), "Audit contains a recovery code.");
        Assert.False(rawAudit.Contains(H.Password, StringComparison.Ordinal), "Audit contains a password.");
    }

    [Fact]
    public async Task EnrollmentStartAndConfirmationCaptureTheLockedPolicyRevisionAndRollbackAfterAudit()
    {
        await using var h = await H.Create();
        await SetPolicyRevision(h);
        await ChangeReturnedRevision(h, "app_mfa_user");
        var challenge = await h.Login("enroll");
        await FailAfterAudit(h, "auth.mfa.enrollment_started");
        var before = await Snapshot(h);
        using (var failed = await h.Post("/api/v1/auth/mfa/enroll/start", new { }, challenge))
            Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.True(before == await Snapshot(h), "Failed enrollment-start audit retained factor material.");
        await ClearFailure(h);
        await h.StartEnrollment(challenge);
        var started = await Audit(h, "auth.mfa.enrollment_started", h.Subject, h.Subject);
        Pair(started.After, "mfaPolicy", PolicyBefore, PolicyBefore, "result");
        Assert.Null(started.Before); Assert.Equal("ok", started.After.GetProperty("result").GetString());

        await FailAfterAudit(h, "auth.mfa.enrollment_confirmed");
        before = await Snapshot(h);
        using (var failed = await h.Post("/api/v1/auth/mfa/enroll/confirm", new { code = h.Code() }, challenge))
            Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.True(before == await Snapshot(h), "Failed confirmation audit retained session, consumed challenge or revision.");
        await ClearFailure(h);
        var freshSession = await h.Confirm(challenge);
        var confirmed = await Audit(h, "auth.mfa.enrollment_confirmed", h.Subject, h.Subject);
        Pair(confirmed.After, "mfaPolicy", PolicyBefore, await Policy(h, h.Subject), "result");
        Assert.Null(confirmed.Before); Assert.Equal("ok", confirmed.After.GetProperty("result").GetString());
        Assert.Equal(HouseBefore, await House(h));
        using (var replay = await h.Post("/api/v1/auth/mfa/enroll/confirm", new { code = h.Code() }, challenge))
            Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal(1, await h.Count("SELECT count(*) FROM audit_event WHERE action='auth.mfa.enrollment_confirmed'"));
        using var me = await h.Get("/api/v1/me", freshSession.Cookie);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task RecoveryRedemptionCapturesPolicyRevisionAndCannotRetainPartialChangesOrRepeatAudit()
    {
        await using var h = await H.Create();
        var session = await h.Enroll();
        await SetPolicyRevision(h);
        await ChangeReturnedRevision(h, "app_mfa_user");
        await using var runtime = NpgsqlDataSource.Create(h.RuntimeConnection);
        var store = new PostgresStore(runtime) { MfaAvailable = true };
        var actor = (await store.Session(session.Cookie.Split('=', 2)[1], Ct))!.Actor;
        var generated = await store.GenerateOwnRecoveryCodes(actor, H.Password, HouseBefore, Guid.NewGuid(), true, Ct);
        var challenge = await h.Login("verify");
        const string action = "auth.mfa.recovery_code_redeemed";
        await FailAfterAudit(h, action);
        var before = await Snapshot(h);
        using (var failed = await h.Post("/api/v1/auth/mfa/recover", new { code = generated.Codes![0] }, challenge))
            Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.True(before == await Snapshot(h), "Failed redemption audit changed codes, factor, policy, sessions or challenges.");
        await ClearFailure(h);
        using (var recovered = await h.Post("/api/v1/auth/mfa/recover", new { code = generated.Codes![0] }, challenge))
        {
            Assert.Equal(HttpStatusCode.Accepted, recovered.StatusCode);
            Assert.DoesNotContain(recovered.Headers.GetValues("Set-Cookie"), c => c.StartsWith("RackClick.Session=", StringComparison.Ordinal) && !c.StartsWith("RackClick.Session=;", StringComparison.Ordinal));
        }
        var audit = await Audit(h, action, h.Subject, h.Subject);
        Pair(audit.After, "mfaPolicy", PolicyBefore, await Policy(h, h.Subject),
            "enrollmentPending", "retiredCodes", "revokedSessions", "revokedChallenges");
        Assert.Null(audit.Before); Assert.Equal(10, audit.After.GetProperty("retiredCodes").GetInt32());
        Assert.Equal(generated.SystemhausRevision, await House(h));
        using (var replay = await h.Post("/api/v1/auth/mfa/recover", new { code = generated.Codes![0] }, challenge))
            Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal(1, await h.Count("SELECT count(*) FROM audit_event WHERE action=@action", ("action", action)));
        Assert.Equal(0, await h.Count("SELECT count(*) FROM app_session WHERE user_id=@user", ("user", h.Subject)));
    }

    [Fact]
    public async Task GraceEnforcementCapturesObservedPolicyRevisionAndItsNoopDoesNotRewriteHistory()
    {
        await using var h = await Local();
        var user = Guid.NewGuid();
        await h.Execute("""
            INSERT INTO app_user(id,systemhaus_id,username,password_hash,created_at)
              VALUES(@user,@house,'a03.expired',@hash,NULL);
            INSERT INTO app_mfa_user(systemhaus_id,user_id,mfa_required,enrollment_pending,revision)
              VALUES(@house,@user,false,false,37);
            INSERT INTO app_mfa_policy(systemhaus_id,enabled,grace_days,activated_at)
              VALUES(@house,true,45,clock_timestamp()-interval '46 days');
            """, ("house", h.House), ("user", user), ("hash", Secrets.PasswordHash("a03.expired", H.Password)));
        await ChangeReturnedRevision(h, "app_mfa_user");
        await using var runtime = NpgsqlDataSource.Create(h.RuntimeConnection);
        var store = new PostgresStore(runtime) { MfaAvailable = true };
        const string action = "auth.mfa.grace_expired";
        await FailAfterAudit(h, action);
        var before = await Snapshot(h);
        await AuditException(() => store.AuthenticateForLogin("a03.expired", H.Password, Ct));
        Assert.True(before == await Snapshot(h), "Failed grace audit changed durable login/policy state.");
        await ClearFailure(h);
        var login = await store.AuthenticateForLogin("a03.expired", H.Password, Ct);
        Assert.Null(login.Session); Assert.Equal("enroll", login.ChallengePurpose);
        var audit = await Audit(h, action, user, user);
        Pair(audit.After, "mfaPolicy", PolicyBefore, await Policy(h, user), "required", "graceDays");
        Assert.Null(audit.Before); Assert.True(audit.After.GetProperty("required").GetBoolean());
        Assert.Equal(45, audit.After.GetProperty("graceDays").GetInt32());
        await store.AuthenticateForLogin("a03.expired", H.Password, Ct);
        Assert.Equal(audit.StableJson, (await Audit(h, action, user, user)).StableJson);
        Assert.Equal(HouseBefore, await House(h));
    }

    [Fact]
    public async Task LocalPolicyActivationCapturesHouseRevisionWithAtomicRetryAndNoop()
    {
        await using var h = await Local();
        await ChangeReturnedRevision(h, "systemhaus");
        var material = h.KeyCopy();
        try
        {
            var keys = new Keys(material);
            const string action = "auth.mfa.policy.require_all";
            await FailAfterAudit(h, action);
            var before = await Snapshot(h);
            await AuditException(() => MfaPolicyAdministration.RequireAll(h.OwnerConnection, h.Instance, h.Subject, keys, Ct));
            Assert.True(before == await Snapshot(h), "Failed local-policy audit changed users, sessions, challenges or revision.");
            await ClearFailure(h);
            var result = await MfaPolicyAdministration.RequireAll(h.OwnerConnection, h.Instance, h.Subject, keys, Ct);
            var audit = await Audit(h, action, h.Subject, h.House);
            Pair(audit.After, "systemhaus", HouseBefore, await House(h),
                "origin", "databaseInstanceId", "changedUserIds", "changedUsers", "revokedSessions", "revokedChallenges");
            Assert.Null(audit.Before); Assert.Equal("localMfaPolicy", audit.After.GetProperty("origin").GetString());
            Assert.Equal(h.Instance, audit.After.GetProperty("databaseInstanceId").GetGuid());
            Assert.Equal(1, result.ChangedUsers);
            before = await Snapshot(h);
            Assert.True((await MfaPolicyAdministration.RequireAll(h.OwnerConnection, h.Instance, h.Subject, keys, Ct)).Noop);
            Assert.True(before == await Snapshot(h), "Local-policy noop rewrote history or security state.");
        }
        finally { CryptographicOperations.ZeroMemory(material); }
    }

    [Fact]
    public async Task LocalRecoveryCapturesHouseRevisionWithoutGuessingAnOperatorAndRollsBackAfterAudit()
    {
        await using var h = await Local();
        await ChangeReturnedRevision(h, "systemhaus");
        string backup = new('a', 64), marker = $"RackClickRecoveryPending:{h.Instance:D}:{backup}";
        // Database/marker are fixture-owned closed ASCII identities, never external identifiers.
        await h.Execute($"COMMENT ON DATABASE {h.Database} IS '{marker}'");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Recovery:User"] = "a03.recovered", ["Recovery:ExpectedDatabase"] = h.Database,
            ["Recovery:BackupSha256"] = backup, ["ConnectionStrings:RackClick"] = h.OwnerConnection
        }).Build();
        const string action = "deployment.recover";
        await FailAfterAudit(h, action);
        var before = await Snapshot(h);
        using var failedOutput = new StringWriter();
        Assert.Equal(1, await RecoveryAdministrator.Run(configuration, new StringReader(H.Password + "\n"), failedOutput, Ct));
        Assert.Equal("recovery_failed", JsonDocument.Parse(failedOutput.ToString()).RootElement.GetProperty("error").GetString());
        Assert.True(before == await Snapshot(h), "Failed local recovery changed marker, identity, authorization or security state.");
        await ClearFailure(h);
        using var output = new StringWriter();
        Assert.Equal(0, await RecoveryAdministrator.Run(configuration, new StringReader(H.Password + "\n"), output, Ct));
        using var receipt = JsonDocument.Parse(output.ToString());
        var created = receipt.RootElement.GetProperty("createdUserId").GetGuid();
        var audit = await Audit(h, action, created, h.House, receipt.RootElement.GetProperty("requestId").GetGuid());
        Pair(audit.After, "systemhaus", HouseBefore, await House(h),
            "origin", "instanceId", "sourceBackupManifestSha256", "revokedSessions", "revokedChallenges", "createdUserId", "createdGroupId");
        Assert.Null(audit.Before); Assert.Equal("localRecovery", audit.After.GetProperty("origin").GetString());
        Assert.Equal(created, audit.After.GetProperty("createdUserId").GetGuid());
        before = await Snapshot(h);
        using var repeated = new StringWriter();
        Assert.Equal(1, await RecoveryAdministrator.Run(configuration, new StringReader(H.Password + "\n"), repeated, Ct));
        Assert.True(before == await Snapshot(h), "Rejected local-recovery repetition changed history.");
    }

    private static async Task<H> Local()
    {
        var h = await H.Create(initialize: false);
        try
        {
            await new PostgresStore(h.OwnerSource).Bootstrap("A03 attribution laboratory", H.UserName, H.Password, Ct);
            await h.FindSubject(); await h.GrantRuntime();
            await h.Execute("UPDATE systemhaus SET revision=101 WHERE id=@house", ("house", h.House));
            return h;
        }
        catch { await h.DisposeAsync(); throw; }
    }

    private static Task SetPolicyRevision(H h) => h.Execute("""
        UPDATE systemhaus SET revision=101 WHERE id=@house;
        UPDATE app_mfa_user SET revision=37 WHERE systemhaus_id=@house AND user_id=@user;
        """, ("house", h.House), ("user", h.Subject));

    // Controlled trigger proves both sides are observed: deriving before=after-1 or using the
    // requested next value would be false. No product schema/SQL files are modified.
    private static Task ChangeReturnedRevision(H h, string table)
    {
        Assert.Contains(table, new[] { "systemhaus", "app_mfa_user" });
        return h.Execute($"""
            CREATE FUNCTION a03_returned_revision() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN NEW.revision := NEW.revision+6; RETURN NEW; END $$;
            CREATE TRIGGER a03_returned_revision BEFORE UPDATE ON {table}
              FOR EACH ROW EXECUTE FUNCTION a03_returned_revision();
            """);
    }

    private static async Task FailAfterAudit(H h, string action)
    {
        await h.Execute($"CREATE TABLE a03_failure(action text NOT NULL); GRANT SELECT ON a03_failure TO {h.Runtime}");
        await h.Execute("INSERT INTO a03_failure(action) VALUES(@action)", ("action", action));
        await h.Execute("""
            CREATE FUNCTION a03_fail_after_audit() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
              IF EXISTS(SELECT 1 FROM a03_failure WHERE action=NEW.action) THEN RAISE EXCEPTION 'a03_after_audit'; END IF;
              RETURN NEW;
            END $$;
            CREATE TRIGGER a03_fail_after_audit AFTER INSERT ON audit_event
              FOR EACH ROW EXECUTE FUNCTION a03_fail_after_audit();
            """);
    }

    private static Task ClearFailure(H h) => h.Execute("DROP TRIGGER a03_fail_after_audit ON audit_event; DROP FUNCTION a03_fail_after_audit(); DROP TABLE a03_failure");
    private static async Task AuditException(Func<Task> operation)
    {
        var error = await Assert.ThrowsAsync<PostgresException>(operation);
        Assert.Equal("P0001", error.SqlState); Assert.Equal("a03_after_audit", error.MessageText);
    }
    private static Task<long> House(H h) => h.Count("SELECT revision FROM systemhaus WHERE id=@house", ("house", h.House));
    private static Task<long> Policy(H h, Guid user) => h.Count("SELECT revision FROM app_mfa_user WHERE systemhaus_id=@house AND user_id=@user", ("house", h.House), ("user", user));

    private sealed record RawAudit(string StableJson, JsonElement? Before, JsonElement After);
    private static async Task<RawAudit> Audit(H h, string action, Guid actor, Guid resource, Guid? request = null)
    {
        await using var db = await h.OwnerSource.OpenConnectionAsync(Ct);
        await using var query = new NpgsqlCommand("SELECT systemhaus_id,actor_id,request_id,resource_id,before_json::text,after_json::text,to_jsonb(a)::text FROM audit_event a WHERE action=@action", db);
        query.Parameters.AddWithValue("action", action);
        await using var row = await query.ExecuteReaderAsync(Ct);
        Assert.True(await row.ReadAsync(Ct), "Expected one durable audit row.");
        Assert.Equal(h.House, row.GetGuid(0)); Assert.Equal(actor, row.GetGuid(1)); Assert.NotEqual(Guid.Empty, row.GetGuid(2));
        if (request.HasValue) Assert.Equal(request.Value, row.GetGuid(2));
        Assert.Equal(resource, row.GetGuid(3));
        JsonElement? before = row.IsDBNull(4) ? null : JsonDocument.Parse(row.GetString(4)).RootElement.Clone();
        var result = new RawAudit(row.GetString(6), before, JsonDocument.Parse(row.GetString(5)).RootElement.Clone());
        Assert.False(await row.ReadAsync(Ct), "Writer duplicated its durable audit row.");
        return result;
    }

    private static void Pair(JsonElement after, string scope, long before, long observedAfter, params string[] preservedFields)
    {
        Assert.True(after.TryGetProperty("revisionScope", out var recordedScope), "Missing raw-audit revisionScope.");
        Assert.Equal(scope, recordedScope.GetString());
        Assert.Equal(before, after.GetProperty("revisionBefore").GetInt64());
        Assert.Equal(observedAfter, after.GetProperty("revisionAfter").GetInt64());
        Assert.Equal(preservedFields.Concat(RevisionFields).Order(), after.EnumerateObject().Select(p => p.Name).Order());
    }

    private static async Task<string> Snapshot(H h)
    {
        string[] tables = ["systemhaus", "app_user", "app_mfa_user", "app_mfa_factor", "app_mfa_recovery_code", "app_mfa_challenge", "app_session", "operation", "audit_event", "user_group", "user_group_member", "permission_grant", "app_mfa_policy"];
        // Only this internal closed table list supplies identifiers. No private contents are printed.
        var parts = new List<string>();
        foreach (var table in tables)
            parts.Add(await Text(h, $"SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]'::jsonb)::text FROM {table} t"));
        parts.Add(await Text(h, "SELECT COALESCE(shobj_description(oid,'pg_database'),'') FROM pg_database WHERE datname=current_database()"));
        return string.Join("\n", parts);
    }
    private static async Task<string> Text(H h, string sql)
    {
        await using var db = await h.OwnerSource.OpenConnectionAsync(Ct);
        await using var query = new NpgsqlCommand(sql, db);
        return (string)(await query.ExecuteScalarAsync(Ct))!;
    }
    private sealed class Keys(byte[] material) : IMfaKeyProvider
    {
        public byte[] GetKey(int version) => (byte[])material.Clone();
        public (int Version, byte[] Key) GetActiveKey() => (1, (byte[])material.Clone());
    }
}
