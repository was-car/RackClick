using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using OtpNet;
using RackClick.Server;
using Xunit;
using H = RackClick.Quality.Tests.MfaHttpMatrixFixture;

namespace RackClick.Quality.Tests;

// Dedicated new databases/owner/runtime roles; TestServer does not establish TCP/TLS/browser coverage.
[Collection("MfaHttp")]
public sealed class A01MfaAttributionTests
{
    [Theory]
    [InlineData("verify")]
    [InlineData("enroll")]
    public async Task DeactivateThenReactivateCannotRedeemThePreviouslyIssuedMfaChallenge(string purpose)
    {
        await using var h = await H.Create();
        // A01 attribution is bound to the frozen candidate with complete migrations 001-051.
        Assert.Equal(51L, await h.Count("SELECT count(*) FROM schema_migration"));
        Assert.Equal(51L, await h.Count("SELECT max(version) FROM schema_migration"));
        var administrator = await h.Enroll();
        var user = await CreateTarget(h);
        var challenge = await TargetChallenge(h, user, "enroll");
        await h.StartEnrollment(challenge);
        if (purpose == "verify")
        {
            await h.Confirm(challenge);
            challenge = await TargetChallenge(h, user, "verify");
        }
        var hash = Secrets.Digest(challenge.Cookie.Split('=', 2)[1]);
        Assert.Equal(1, await OpenChallenge(h, hash));

        Guid disableRequest;
        using (var disabled = await State(h, administrator, user.Id, false, await HouseRevision(h)))
        {
            Assert.Equal(HttpStatusCode.OK, disabled.StatusCode);
            var data = await disabled.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
            disableRequest = data.GetProperty("requestId").GetGuid();
        }
        Assert.Equal(0, await TargetActive(h, user.Id));
        Assert.Equal(0, await TargetSessions(h, user.Id));
        Assert.Equal(0, await OpenChallenge(h, hash));
        // Do not attempt redemption while inactive: that would burn the challenge and conceal revival.
        using (var enabled = await State(h, administrator, user.Id, true, await HouseRevision(h)))
            Assert.Equal(HttpStatusCode.OK, enabled.StatusCode);
        Assert.Equal(1, await TargetActive(h, user.Id));

        var sessions = await TargetSessions(h, user.Id);
        var route = purpose == "verify" ? "/api/v1/auth/mfa/verify" : "/api/v1/auth/mfa/enroll/confirm";
        using var rejected = await h.Post(route, new { code = h.Code(purpose == "verify") }, challenge);
        Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
        Assert.Equal(sessions, await TargetSessions(h, user.Id));
        Assert.Equal(0, await OpenChallenge(h, hash));
        Assert.Equal(1, await h.Count("SELECT count(*) FROM audit_event WHERE request_id=@request AND action='user.state.set' AND resource_id=@user",
            ("request", disableRequest), ("user", user.Id)));
        Assert.Equal(1, await h.Count("SELECT count(*) FROM operation WHERE request_id=@request", ("request", disableRequest)));
    }

    [Theory]
    [InlineData("audit")]
    [InlineData("lateOperation")]
    public async Task FailedDeactivationRestoresTheWholeSecuritySnapshotAndTheSameRequestCanRetry(string stage)
    {
        await using var host = await LoggingHost.Create();
        var administrator = await host.Enroll();
        var h = host.Lab;
        var user = await CreateTarget(h);
        await host.Enroll(user);
        var challenge = await host.Login("verify", user);
        var hash = Secrets.Digest(challenge.Cookie.Split('=', 2)[1]);
        var revision = await HouseRevision(h);
        var request = Guid.NewGuid();
        var snapshot = await SecuritySnapshot(h, user.Id);
        await InstallStateFailure(h, stage);

        using (var failed = await host.Post("/api/v1/admin/users/" + user.Id + "/state", new { active = false },
            administrator.Session, revision, request))
            Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.True(snapshot == await SecuritySnapshot(h, user.Id),
            "A failed deactivation changed account, sessions, challenges, house revision, audit or operation rows.");

        await h.Execute("DROP TRIGGER a01_reject_write ON " + (stage == "audit" ? "audit_event" : "operation") + "; DROP FUNCTION a01_reject_write()");
        using (var retried = await host.Post("/api/v1/admin/users/" + user.Id + "/state", new { active = false },
            administrator.Session, revision, request))
            Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        Assert.Equal(0, await TargetActive(h, user.Id));
        Assert.Equal(0, await TargetSessions(h, user.Id));
        Assert.Equal(0, await OpenChallenge(h, hash));
        Assert.Equal(revision + 1, await HouseRevision(h));
        Assert.Equal(1, await h.Count("SELECT count(*) FROM audit_event WHERE request_id=@request AND action='user.state.set'", ("request", request)));
        Assert.Equal(1, await h.Count("SELECT count(*) FROM operation WHERE request_id=@request", ("request", request)));
    }

    [Fact]
    public async Task ReplayingCommittedDeactivationKeepsTheNewFullMfaSessionAndPendingChallenge()
    {
        await using var host = await LoggingHost.Create();
        var administrator = await host.Enroll();
        var h = host.Lab;
        var user = await CreateTarget(h);
        var original = await host.Enroll(user);
        var oldChallenge = await host.Login("verify", user);
        var oldHash = Secrets.Digest(oldChallenge.Cookie.Split('=', 2)[1]);
        var originalRevision = await HouseRevision(h);
        var request = Guid.NewGuid();
        string receipt;
        using (var disabled = await host.Post("/api/v1/admin/users/" + user.Id + "/state", new { active = false },
            administrator.Session, originalRevision, request))
        {
            Assert.Equal(HttpStatusCode.OK, disabled.StatusCode);
            receipt = await disabled.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        }
        Assert.Equal(0, await OpenChallenge(h, oldHash));
        using (var enabled = await host.Post("/api/v1/admin/users/" + user.Id + "/state", new { active = true },
            administrator.Session, await HouseRevision(h), Guid.NewGuid()))
            Assert.Equal(HttpStatusCode.OK, enabled.StatusCode);

        var freshChallenge = await host.Login("verify", user);
        using var verified = await host.Post("/api/v1/auth/mfa/verify",
            new { code = MfaTotp.Compute(original.Secret, DateTimeOffset.UtcNow.AddSeconds(MfaTotp.StepSeconds)) }, freshChallenge);
        Assert.Equal(HttpStatusCode.OK, verified.StatusCode);
        var freshSession = await H.Session(verified);
        var stillPending = await host.Login("verify", user);
        var pendingHash = Secrets.Digest(stillPending.Cookie.Split('=', 2)[1]);
        var snapshot = await SecuritySnapshot(h, user.Id);

        // Same intent/key and ORIGINAL revision: a recorded result must not apply revocation again.
        using (var replay = await host.Post("/api/v1/admin/users/" + user.Id + "/state", new { active = false },
            administrator.Session, originalRevision, request))
        {
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            // The first response is serializer text; the stored jsonb replay may reorder keys/whitespace.
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(receipt),
                JsonNode.Parse(await replay.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))),
                "Replay did not return the original public receipt fields, types and values.");
        }
        Assert.True(snapshot == await SecuritySnapshot(h, user.Id), "A committed replay changed later security state or duplicated its durable receipt/audit.");
        Assert.Equal(1, await OpenChallenge(h, pendingHash));
        using var me = await host.Get("/api/v1/me", freshSession);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        using var oldMe = await host.Get("/api/v1/me", original.Session);
        Assert.Equal(HttpStatusCode.Unauthorized, oldMe.StatusCode);
    }

    [Fact]
    public async Task RealHostLogsKeepMfaAndRecoverySecretsPrivateAcrossSuccessAndDatabaseErrors()
    {
        await using var host = await LoggingHost.Create();
        var markers = new List<SecretMarker> { new("password", H.Password) };
        var challenge = await host.Login("enroll");
        TrackAuth(markers, "enrollment challenge", challenge);
        var start = await host.StartEnrollment(challenge);
        markers.Add(new("MFA seed", start.Base32));
        markers.Add(new("otpauth URI", start.Uri));
        var invalidOtp = "A01-invalid-otp-" + Guid.NewGuid().ToString("N");
        markers.Add(new("invalid OTP input", invalidOtp));
        using (var invalid = await host.Post("/api/v1/auth/mfa/enroll/confirm", new { code = invalidOtp }, challenge))
            Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);

        var diagnostic = "A01-private-diagnostic-" + Guid.NewGuid().ToString("N");
        markers.Add(new("database exception message", diagnostic));
        await host.AuditFailure("auth.mfa.enrollment_confirmed", diagnostic);
        var otp = MfaTotp.Compute(start.Secret, DateTimeOffset.UtcNow);
        markers.Add(new("enrollment OTP", otp));
        using (var failed = await host.Post("/api/v1/auth/mfa/enroll/confirm", new { code = otp }, challenge))
            Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.Equal(0, await TargetSessions(host.Lab, host.Lab.Subject));
        await host.ClearAuditFailure();

        otp = MfaTotp.Compute(start.Secret, DateTimeOffset.UtcNow);
        markers.Add(new("retried enrollment OTP", otp));
        using var confirmed = await host.Post("/api/v1/auth/mfa/enroll/confirm", new { code = otp }, challenge);
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        var session = await H.Session(confirmed);
        TrackAuth(markers, "session after enrollment", session);
        using var generated = await host.Post("/api/v1/me/mfa/recovery-codes", new { password = H.Password }, session,
            await HouseRevision(host.Lab), Guid.NewGuid());
        Assert.Equal(HttpStatusCode.OK, generated.StatusCode);
        var codes = (await generated.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken))
            .GetProperty("codes").EnumerateArray().Select(value => value.GetString()!).ToArray();
        Assert.Equal(10, codes.Length);
        foreach (var code in codes) markers.Add(new("recovery code", code));
        var recovery = await host.Login("verify");
        TrackAuth(markers, "recovery challenge", recovery);
        await host.AuditFailure("auth.mfa.recovery_code_redeemed", diagnostic);
        using (var failedRecovery = await host.Post("/api/v1/auth/mfa/recover", new { code = codes[0] }, recovery))
            Assert.Equal(HttpStatusCode.ServiceUnavailable, failedRecovery.StatusCode);
        Assert.Equal(10, await host.Lab.Count("SELECT count(*) FROM app_mfa_recovery_code WHERE consumed_at IS NULL"));
        await host.ClearAuditFailure();

        var invalidCsrf = "A01-invalid-csrf-" + Guid.NewGuid().ToString("N");
        markers.Add(new("invalid CSRF input", invalidCsrf));
        using (var rejected = await host.Post("/api/v1/auth/mfa/recover", new { code = codes[0] }, recovery with { Csrf = invalidCsrf }))
            Assert.Equal(HttpStatusCode.Forbidden, rejected.StatusCode);
        using var recovered = await host.Post("/api/v1/auth/mfa/recover", new { code = codes[0] }, recovery);
        Assert.Equal(HttpStatusCode.Accepted, recovered.StatusCode);
        var recoveryData = await recovered.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var reenrollment = new H.Auth(H.Cookie(recovered, "RackClick.MfaChallenge"), recoveryData.GetProperty("csrf").GetString()!);
        TrackAuth(markers, "reenrollment challenge", reenrollment);
        using var revoked = await host.Get("/api/v1/me", session);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);

        Assert.True(host.Logs.Count > 0, "The real host logging provider captured no events.");
        Assert.True(host.Logs.ErrorCount >= 2, "The two real PostgreSQL failures did not reach the host logging provider.");
        foreach (var phase in new[] { "/api/v1/auth/login", "/api/v1/auth/mfa/enroll/start", "/api/v1/auth/mfa/enroll/confirm", "/api/v1/me/mfa/recovery-codes", "/api/v1/auth/mfa/recover" })
            Assert.True(host.Logs.Contains(phase), "No real host request event was captured for phase " + phase);
        foreach (var marker in markers)
            Assert.False(host.Logs.Contains(marker.Value), "Sensitive synthetic marker was found in real host logs: " + marker.Label);
    }

    [Theory]
    [InlineData("formatted")]
    [InlineData("structured")]
    [InlineData("scope")]
    [InlineData("exception")]
    public void LogScannerRejectsTheContaminatedControlForEveryCapturedChannel(string channel)
    {
        using var logs = new MemoryLogs();
        using var factory = LoggerFactory.Create(builder => builder.ClearProviders().AddProvider(logs).SetMinimumLevel(LogLevel.Trace));
        var logger = factory.CreateLogger("A01.ScannerControl");
        var marker = "A01-control-" + Guid.NewGuid().ToString("N");
        switch (channel)
        {
            case "formatted":
                logger.Log(LogLevel.Information, new EventId(8101), marker, null, static (state, _) => state);
                break;
            case "structured":
                logger.Log(LogLevel.Information, new EventId(8102), new Dictionary<string, object?> { ["private"] = marker }, null, static (_, _) => "safe formatted control");
                break;
            case "scope":
                using (logger.BeginScope(new Dictionary<string, object?> { ["private"] = marker }))
                    logger.LogInformation("Safe formatted scope control");
                break;
            case "exception":
                logger.Log(LogLevel.Error, new EventId(8103), "safe state", new InvalidOperationException(marker), static (_, _) => "safe formatted exception control");
                break;
            default: throw new InvalidOperationException("Closed logging channel required.");
        }
        Assert.True(logs.Contains(marker), "Secret scanner missed its contaminated " + channel + " control.");
    }

    private sealed record Target(Guid Id, string UserName, string Password)
    {
        public override string ToString() => "SyntheticTarget(redacted)";
    }

    private sealed record SecretMarker(string Label, string Value)
    {
        public override string ToString() => Label + "(redacted)";
    }

    private static void TrackAuth(List<SecretMarker> markers, string label, H.Auth auth)
    {
        markers.Add(new(label + " cookie", auth.Cookie));
        markers.Add(new(label + " token", auth.Cookie.Split('=', 2)[1]));
        markers.Add(new(label + " CSRF", auth.Csrf));
    }

    private static Task InstallStateFailure(H h, string stage)
    {
        var (table, guard) = stage switch
        {
            "audit" => ("audit_event", "IF NEW.action<>'user.state.set' THEN RETURN NEW; END IF;"),
            "lateOperation" => ("operation", ""),
            _ => throw new InvalidOperationException("Closed fault stage required.")
        };
        // All SQL identifiers/clauses are selected from the closed switch above.
        return h.Execute("CREATE FUNCTION a01_reject_write() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN " + guard +
            " RAISE EXCEPTION 'a01_synthetic_write_failure'; END $$; CREATE TRIGGER a01_reject_write BEFORE INSERT ON " + table +
            " FOR EACH ROW EXECUTE FUNCTION a01_reject_write()");
    }

    private static async Task<string> SecuritySnapshot(H h, Guid user)
    {
        await using var db = await h.OwnerSource.OpenConnectionAsync(TestContext.Current.CancellationToken);
        await using var query = new NpgsqlCommand("""
            SELECT jsonb_build_array(
              (SELECT to_jsonb(u) FROM app_user u WHERE id=@user),
              (SELECT COALESCE(jsonb_agg(to_jsonb(s) ORDER BY token_hash),'[]'::jsonb) FROM app_session s),
              (SELECT COALESCE(jsonb_agg(to_jsonb(c) ORDER BY token_hash),'[]'::jsonb) FROM app_mfa_challenge c),
              (SELECT revision FROM systemhaus WHERE id=@house),
              (SELECT COALESCE(jsonb_agg(to_jsonb(o) ORDER BY systemhaus_id,actor_id,request_id),'[]'::jsonb) FROM operation o),
              (SELECT COALESCE(jsonb_agg(to_jsonb(a) ORDER BY id),'[]'::jsonb) FROM audit_event a))::text
            """, db);
        query.Parameters.AddWithValue("user", user);
        query.Parameters.AddWithValue("house", h.House);
        return (string)(await query.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    private static async Task<Target> CreateTarget(H h)
    {
        var user = new Target(Guid.NewGuid(), "a01.target." + Guid.NewGuid().ToString("N"),
            "A01-target-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24)));
        await h.Execute("INSERT INTO app_user(id,systemhaus_id,username,password_hash) VALUES(@user,@house,@name,@hash)",
            ("user", user.Id), ("house", h.House), ("name", user.UserName), ("hash", Secrets.PasswordHash(user.UserName, user.Password)));
        await h.Execute("INSERT INTO app_mfa_user(systemhaus_id,user_id,mfa_required,enrollment_pending,revision) VALUES(@house,@user,true,false,1)",
            ("house", h.House), ("user", user.Id));
        return user;
    }

    private static async Task<H.Auth> TargetChallenge(H h, Target user, string purpose)
    {
        using var response = await h.Post("/api/v1/auth/login", new { username = user.UserName, password = user.Password });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var data = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal(purpose, data.GetProperty("purpose").GetString());
        return new(H.Cookie(response, "RackClick.MfaChallenge"), data.GetProperty("csrf").GetString()!);
    }

    private static Task<long> HouseRevision(H h) => h.Count("SELECT revision FROM systemhaus WHERE id=@house", ("house", h.House));
    private static Task<long> TargetSessions(H h, Guid user) => h.Count("SELECT count(*) FROM app_session WHERE user_id=@user", ("user", user));
    private static Task<long> TargetActive(H h, Guid user) => h.Count("SELECT count(*) FROM app_user WHERE id=@user AND active", ("user", user));
    private static Task<long> OpenChallenge(H h, string hash) => h.Count("SELECT count(*) FROM app_mfa_challenge WHERE token_hash=@hash AND consumed_at IS NULL", ("hash", hash));

    private static Task<HttpResponseMessage> State(H h, H.Auth administrator, Guid user, bool active, long revision) =>
        h.Post("/api/v1/admin/users/" + user + "/state", new { active }, administrator, revision: revision);

    private sealed record StartedEnrollment(byte[] Secret, string Base32, string Uri)
    {
        public override string ToString() => "SyntheticEnrollment(redacted)";
    }

    private sealed record Enrolled(H.Auth Session, byte[] Secret)
    {
        public override string ToString() => "SyntheticMfaSession(redacted)";
    }

    // Independent WAF is required because H.Start intentionally clears all logging providers.
    // PostgreSQL lifecycle, bootstrap and runtime restrictions still come from the established H fixture.
    private sealed class LoggingHost : IAsyncDisposable
    {
        internal H Lab = null!;
        internal readonly MemoryLogs Logs = new();
        private readonly Dictionary<string, string?> previous = [];
        private readonly List<byte[]> seeds = [];
        private WebApplicationFactory<Program>? factory;
        private HttpClient? client;
        private byte[] key = [];
        private bool auditFaultInstalled;

        internal static async Task<LoggingHost> Create()
        {
            var host = new LoggingHost();
            try
            {
                host.Lab = await H.Create(initialize: false);
                await new PostgresStore(host.Lab.OwnerSource).Bootstrap("A01 isolated HTTP laboratory", H.UserName, H.Password, TestContext.Current.CancellationToken);
                await host.Lab.FindSubject();
                await host.Lab.Execute("INSERT INTO app_mfa_user(systemhaus_id,user_id,mfa_required,enrollment_pending,revision) VALUES(@house,@user,true,false,1)",
                    ("house", host.Lab.House), ("user", host.Lab.Subject));
                await host.Lab.GrantRuntime();
                host.key = host.Lab.KeyCopy();
                host.Set("ConnectionStrings__RackClick", host.Lab.RuntimeConnection);
                host.Set("PublicOrigin", H.Origin);
                host.Set("MfaKeyStore__Enabled", "false");
                host.Set("DevelopmentLoopbackHttp", "false");
                host.factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Production");
                    builder.ConfigureLogging(logging => logging.ClearProviders().AddProvider(host.Logs)
                        .SetMinimumLevel(LogLevel.Trace).AddFilter<MemoryLogs>((_, level) => level != LogLevel.None));
                    builder.ConfigureTestServices(services => services.AddSingleton<IMfaKeyProvider>(new Keys(host.key)));
                });
                host.client = host.factory.CreateClient(new WebApplicationFactoryClientOptions
                {
                    BaseAddress = new Uri(H.Origin), HandleCookies = false
                });
                return host;
            }
            catch { await host.DisposeAsync(); throw; }
        }

        private void Set(string name, string value)
        {
            previous.TryAdd(name, Environment.GetEnvironmentVariable(name));
            Environment.SetEnvironmentVariable(name, value);
        }

        internal async Task<H.Auth> Login(string purpose, Target? user = null)
        {
            using var response = await Post("/api/v1/auth/login", new { username = user?.UserName ?? H.UserName, password = user?.Password ?? H.Password });
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
            Assert.Equal(purpose, body.GetProperty("purpose").GetString());
            Assert.DoesNotContain(response.Headers.GetValues("Set-Cookie"), value => value.StartsWith("RackClick.Session=", StringComparison.Ordinal));
            return new(H.Cookie(response, "RackClick.MfaChallenge"), body.GetProperty("csrf").GetString()!);
        }

        internal async Task<StartedEnrollment> StartEnrollment(H.Auth challenge)
        {
            using var response = await Post("/api/v1/auth/mfa/enroll/start", new { }, challenge);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
            var base32 = body.GetProperty("secret").GetString()!;
            var secret = Base32Encoding.ToBytes(base32);
            seeds.Add(secret);
            return new(secret, base32, body.GetProperty("otpauth").GetString()!);
        }

        internal async Task<Enrolled> Enroll(Target? user = null)
        {
            var challenge = await Login("enroll", user);
            var start = await StartEnrollment(challenge);
            using var response = await Post("/api/v1/auth/mfa/enroll/confirm",
                new { code = MfaTotp.Compute(start.Secret, DateTimeOffset.UtcNow) }, challenge);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return new(await H.Session(response), start.Secret);
        }

        internal async Task<HttpResponseMessage> Post(string path, object payload, H.Auth? auth = null,
            long? revision = null, Guid? request = null)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(payload) };
            message.Headers.Add("Origin", H.Origin);
            if (auth is not null)
            {
                message.Headers.Add("Cookie", auth.Cookie);
                message.Headers.Add("X-RackClick-CSRF", auth.Csrf);
                message.Headers.Add("X-RackClick-Actor", Lab.Subject.ToString());
            }
            if (revision.HasValue) message.Headers.Add("If-Match", "\"" + revision.Value + "\"");
            if (request.HasValue) message.Headers.Add("Idempotency-Key", request.Value.ToString());
            return await client!.SendAsync(message, TestContext.Current.CancellationToken);
        }

        internal async Task<HttpResponseMessage> Get(string path, H.Auth auth)
        {
            using var message = new HttpRequestMessage(HttpMethod.Get, path);
            message.Headers.Add("Cookie", auth.Cookie);
            return await client!.SendAsync(message, TestContext.Current.CancellationToken);
        }

        internal async Task AuditFailure(string action, string marker)
        {
            if (!auditFaultInstalled)
            {
                await Lab.Execute("CREATE TABLE a01_fault_marker(action text PRIMARY KEY,marker text NOT NULL); GRANT SELECT ON a01_fault_marker TO " + Lab.Runtime);
                await Lab.Execute("""
                    CREATE FUNCTION a01_audit_fault() RETURNS trigger LANGUAGE plpgsql AS $$
                    DECLARE diagnostic text;
                    BEGIN
                      SELECT marker INTO diagnostic FROM a01_fault_marker WHERE action=NEW.action;
                      IF FOUND THEN RAISE EXCEPTION USING MESSAGE=diagnostic; END IF;
                      RETURN NEW;
                    END $$;
                    CREATE TRIGGER a01_audit_fault BEFORE INSERT ON audit_event FOR EACH ROW EXECUTE FUNCTION a01_audit_fault()
                    """);
                auditFaultInstalled = true;
            }
            // External values, including synthetic diagnostics, remain SQL parameters.
            await Lab.Execute("INSERT INTO a01_fault_marker(action,marker) VALUES(@action,@marker) ON CONFLICT(action) DO UPDATE SET marker=EXCLUDED.marker",
                ("action", action), ("marker", marker));
        }

        internal Task ClearAuditFailure() => Lab.Execute("DELETE FROM a01_fault_marker");

        public async ValueTask DisposeAsync()
        {
            try
            {
                client?.Dispose();
                if (factory is not null) await factory.DisposeAsync();
            }
            finally
            {
                foreach (var (name, value) in previous) Environment.SetEnvironmentVariable(name, value);
                foreach (var seed in seeds) CryptographicOperations.ZeroMemory(seed);
                CryptographicOperations.ZeroMemory(key);
                if (Lab is not null) await Lab.DisposeAsync();
                Logs.Dispose();
            }
        }

        private sealed class Keys(byte[] material) : IMfaKeyProvider
        {
            public byte[] GetKey(int version) => (byte[])material.Clone();
            public (int Version, byte[] Key) GetActiveKey() => (1, (byte[])material.Clone());
        }
    }

    // Receives the real ILogger pipeline; no request/response secrets are written to test output or files.
    private sealed class MemoryLogs : ILoggerProvider, ISupportExternalScope
    {
        private readonly ConcurrentQueue<(LogLevel Level, string Text)> entries = new();
        private IExternalScopeProvider scopes = new LoggerExternalScopeProvider();
        internal int Count => entries.Count;
        internal int ErrorCount => entries.Count(entry => entry.Level >= LogLevel.Error);
        internal bool Contains(string value) => entries.Any(entry => entry.Text.Contains(value, StringComparison.Ordinal));
        public ILogger CreateLogger(string categoryName) => new Capture(this, categoryName);
        public void SetScopeProvider(IExternalScopeProvider scopeProvider) => scopes = scopeProvider;
        public void Dispose() => entries.Clear();

        private static string Render(object? value) => value is IEnumerable<KeyValuePair<string, object?>> properties
            ? string.Join("\n", properties.Select(property => property.Key + "=" + Render(property.Value)))
            : value?.ToString() ?? "";

        private sealed class Capture(MemoryLogs owner, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => owner.scopes.Push(state);
            public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                if (!IsEnabled(logLevel)) return;
                var parts = new List<string> { category, eventId.ToString(), formatter(state, exception), Render(state), exception?.ToString() ?? "" };
                owner.scopes.ForEachScope(static (scope, target) => target.Add(Render(scope)), parts);
                owner.entries.Enqueue((logLevel, string.Join("\n", parts)));
            }
        }
    }
}
