using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;
using Lab = RackClick.Quality.Tests.MfaAccountManagementTests.Laboratory;

namespace RackClick.Quality.Tests;

[Collection("MfaHttp")]
public sealed class MfaGraceTransitionTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RealSchema14MigrationPreservesUnknownCreationAndDoesNotActivateOrRestartGrace()
    {
        await using var old = await LegacyDatabase.Create();
        Assert.Equal(14, await old.Number("SELECT count(*) FROM schema_migration"));
        Assert.Equal(0, await old.Number("SELECT count(*) FROM information_schema.columns WHERE table_name='app_user' AND column_name='created_at'"));
        string identity = await old.Text("SELECT (to_jsonb(u)-'created_at')::text FROM app_user u");
        string customer = await old.Text("SELECT to_jsonb(c)::text FROM customer c");
        await new PostgresStore(old.Owner).Migrate(Ct);
        Assert.Equal(SchemaMigrations.LatestVersion, await old.Number("SELECT count(*) FROM schema_migration"));
        Assert.Equal(1, await old.Number("SELECT count(*) FROM app_user WHERE created_at IS NULL"));
        Assert.Equal(0, await old.Number("SELECT count(*) FROM app_mfa_policy"));
        Assert.Equal(identity, await old.Text("SELECT (to_jsonb(u)-'created_at')::text FROM app_user u"));
        Assert.Equal(customer, await old.Text("SELECT to_jsonb(c)::text FROM customer c"));
        await old.GrantRuntime();
        var store = new PostgresStore(old.Runtime) { MfaAvailable = true };
        await store.EnsureMfaGracePolicy(Ct);
        var status = await store.ReadOwnMfaStatus(old.Actor, true, Ct);
        Assert.Equal(45, status.DaysRemaining); Assert.False(status.Required);
        Assert.Equal(1, await old.Number("SELECT count(*) FROM app_mfa_policy WHERE enabled AND grace_days=45"));
        Assert.Equal(1, await old.Number("SELECT count(*) FROM app_user WHERE created_at IS NULL"));
        string policy = await old.Text("SELECT to_jsonb(p)::text FROM app_mfa_policy p");
        await new PostgresStore(old.Owner).Migrate(Ct);
        await using var nextSource = NpgsqlDataSource.Create(old.RuntimeConnection);
        var nextStore = new PostgresStore(nextSource) { MfaAvailable = true };
        await nextStore.EnsureMfaGracePolicy(Ct);
        Assert.Equal(policy, await old.Text("SELECT to_jsonb(p)::text FROM app_mfa_policy p"));
        Assert.Equal(status.DeadlineUtc, (await nextStore.ReadOwnMfaStatus(old.Actor, true, Ct)).DeadlineUtc);
        Assert.Equal(identity, await old.Text("SELECT (to_jsonb(u)-'created_at')::text FROM app_user u"));
        Assert.Equal(customer, await old.Text("SELECT to_jsonb(c)::text FROM customer c"));
    }

    [Fact]
    public async Task HttpAccountsBeforeAndAfterRolloutUsePersistedDatesAndReplayNeverRenewsThem()
    {
        await using var lab = await Lab.Create();
        await using var http = await CreationHost.Create(lab);
        var first = await http.CreateUser("before.rollout", 1, Guid.NewGuid());
        var earlier = await Times(lab, first);
        Assert.NotNull(earlier.Created); Assert.Null(earlier.Activated);
        await lab.Store.EnsureMfaGracePolicy(Ct);
        earlier = await Times(lab, first);
        Assert.True(earlier.Created <= earlier.Activated);
        var existingStatus = await lab.Store.ReadOwnMfaStatus(await lab.Session(first, false), true, Ct);
        Assert.Equal(earlier.Activated!.Value.AddDays(45), existingStatus.DeadlineUtc);
        // Move only the fixture rollout to the past, so the second account cannot inherit its deadline.
        await lab.Execute("UPDATE app_mfa_policy SET activated_at=clock_timestamp()-interval '10 days'");
        var request = Guid.NewGuid();
        var second = await http.CreateUser("after.rollout", 2, request);
        var later = await Times(lab, second);
        Assert.True(later.Created > later.Activated);
        var actor = await lab.Session(second, false);
        var status = await lab.Store.ReadOwnMfaStatus(actor, true, Ct);
        Assert.Equal(later.Created!.Value.AddDays(45), status.DeadlineUtc);
        Assert.Equal(45, status.DaysRemaining);
        string before = await lab.SnapshotAll();
        Assert.Equal(second, await http.CreateUser("after.rollout", 2, request));
        Assert.Equal(before, await lab.SnapshotAll());
        Assert.Equal(later, await Times(lab, second));
        Assert.Equal(status.DeadlineUtc, (await lab.Store.ReadOwnMfaStatus(actor, true, Ct)).DeadlineUtc);
        Assert.Equal(2, await lab.Count("SELECT count(*) FROM audit_event WHERE action='user.create'"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DisablingAnOldOrNewFactorAndRecomposingTheStoreNeverRestartsItsDeadline(bool legacy)
    {
        await using var lab = await Lab.Create();
        var user = await lab.AddUser("disable.transition", factor: true, verified: true);
        await lab.Policy(10);
        if (legacy) await lab.Legacy(user.Id);
        else await lab.Execute("UPDATE app_user SET created_at=clock_timestamp()-interval '5 days' WHERE id=@id", ("id", user.Id));
        var times = await Times(lab, user.Id);
        var before = await lab.Store.ReadOwnMfaStatus(user, true, Ct);
        Assert.Equal(legacy ? 35 : 40, before.DaysRemaining);
        Assert.Equal((legacy ? times.Activated : times.Created)!.Value.AddDays(45), before.DeadlineUtc);
        await lab.Store.ChangeOwnMfa(user, "disable", Lab.Password, before.Revision, Guid.NewGuid(), true, Ct);
        await using var source = NpgsqlDataSource.Create(lab.RuntimeConnection);
        var next = new PostgresStore(source) { MfaAvailable = true };
        await next.EnsureMfaGracePolicy(Ct);
        var login = await next.AuthenticateForLogin(user.UserName, Lab.Password, Ct);
        Assert.NotNull(login.Session); Assert.Null(login.Challenge);
        var session = await next.Session(login.Session.Value.Token, Ct);
        Assert.NotNull(session);
        var after = await next.ReadOwnMfaStatus(session.Actor, true, Ct);
        Assert.False(after.Required); Assert.False(after.EnrollmentPending);
        Assert.Equal(before.DeadlineUtc, after.DeadlineUtc);
        Assert.Equal(before.DaysRemaining, after.DaysRemaining);
        Assert.Equal(times, await Times(lab, user.Id));
        Assert.Equal(1, await lab.Count("SELECT count(*) FROM audit_event WHERE action='auth.mfa.user.disable'"));
    }

    [Fact]
    public async Task GlobalExemptionHasNoTemporaryExpiryAndEndsWhenOneGlobalCapabilityIsRemoved()
    {
        await using var lab = await Lab.Create();
        await lab.Policy(500); await lab.Legacy(lab.Admin.Id); await lab.Factor(lab.Admin.Id);
        string policy = await lab.Snapshot("app_mfa_policy");
        var before = await lab.Store.ReadOwnMfaStatus(lab.Admin, true, Ct);
        Assert.True(before.DeadlineReached); Assert.True(before.GlobalAdministratorExempt); Assert.True(before.CanDisable);
        await lab.Store.ChangeOwnMfa(lab.Admin, "disable", Lab.Password, 1, Guid.NewGuid(), true, Ct);
        var login = await lab.Store.AuthenticateForLogin(lab.Admin.UserName, Lab.Password, Ct);
        Assert.NotNull(login.Session); Assert.Null(login.Challenge);
        var session = await lab.Store.Session(login.Session.Value.Token, Ct); Assert.NotNull(session);
        var after = await lab.Store.ReadOwnMfaStatus(session.Actor, true, Ct);
        Assert.True(after.GlobalAdministratorExempt); Assert.True(after.GlobalPolicyEnabled); Assert.False(after.Required);
        Assert.Equal(before.DeadlineUtc, after.DeadlineUtc);
        Assert.Equal(policy, await lab.Snapshot("app_mfa_policy"));
        var group = await GroupWithCapability(lab, "systemhaus.manage");
        var grant = await GrantId(lab, group, "systemhaus.manage");
        // Current authority, not a user/group label or a historical QA exception, determines exemption.
        await lab.Store.SetOrCancelGrant(session.Actor, group, new(grant, "systemhaus.manage", "systemhaus", null, false), false, 2, Guid.NewGuid(), Ct);
        Assert.Null(await lab.Store.Session(login.Session.Value.Token, Ct));
        var restricted = await lab.Store.AuthenticateForLogin(lab.Admin.UserName, Lab.Password, Ct);
        Assert.Null(restricted.Session); Assert.NotNull(restricted.Challenge); Assert.Equal("enroll", restricted.ChallengePurpose);
        Assert.Equal(policy, await lab.Snapshot("app_mfa_policy"));
    }

    private static async Task<(DateTimeOffset? Created, DateTimeOffset? Activated)> Times(Lab lab, Guid user)
    {
        await using var db = await lab.RuntimeSource.OpenConnectionAsync(Ct);
        await using var cmd = new NpgsqlCommand("SELECT u.created_at,p.activated_at FROM app_user u LEFT JOIN app_mfa_policy p ON p.systemhaus_id=u.systemhaus_id WHERE u.id=@id", db);
        cmd.Parameters.AddWithValue("id", user); await using var row = await cmd.ExecuteReaderAsync(Ct);
        Assert.True(await row.ReadAsync(Ct));
        return (row.IsDBNull(0) ? null : row.GetFieldValue<DateTimeOffset>(0), row.IsDBNull(1) ? null : row.GetFieldValue<DateTimeOffset>(1));
    }
    private static async Task<Guid> GroupWithCapability(Lab lab, string capability)
    {
        await using var db = await lab.RuntimeSource.OpenConnectionAsync(Ct);
        await using var cmd = new NpgsqlCommand("SELECT user_group_id FROM permission_grant WHERE capability=@cap AND customer_id IS NULL AND customer_group_id IS NULL", db);
        cmd.Parameters.AddWithValue("cap", capability); return (Guid)(await cmd.ExecuteScalarAsync(Ct))!;
    }
    private static async Task<Guid> GrantId(Lab lab, Guid group, string capability)
    {
        await using var db = await lab.RuntimeSource.OpenConnectionAsync(Ct);
        await using var cmd = new NpgsqlCommand("SELECT id FROM permission_grant WHERE user_group_id=@group AND capability=@cap AND customer_id IS NULL AND customer_group_id IS NULL", db);
        cmd.Parameters.AddWithValue("group", group); cmd.Parameters.AddWithValue("cap", capability); return (Guid)(await cmd.ExecuteScalarAsync(Ct))!;
    }

    private sealed class CreationHost : IAsyncDisposable
    {
        private readonly Dictionary<string, string?> _previous = [];
        private WebApplicationFactory<Program>? _factory;
        private HttpClient? _client;
        private string _cookie = "", _csrf = "";
        private Guid _actor;
        public static async Task<CreationHost> Create(Lab lab)
        {
            var h = new CreationHost();
            try
            {
                h.Set("ConnectionStrings__RackClick", lab.RuntimeConnection); h.Set("MfaKeyStore__Enabled", "false");
                h.Set("PublicOrigin", "https://rackclick.test"); h.Set("RackClick__FrontendPath", null);
                h._factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => { b.UseEnvironment("Production"); b.ConfigureLogging(l => l.ClearProviders()); });
                h._client = h._factory.CreateClient(new() { BaseAddress = new("https://rackclick.test"), HandleCookies = false });
                using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login") { Content = JsonContent.Create(new { username = lab.Admin.UserName, password = Lab.Password }) };
                req.Headers.Add("Origin", "https://rackclick.test"); using var response = await h._client.SendAsync(req, Ct);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                h._cookie = response.Headers.GetValues("Set-Cookie").Single(x => x.StartsWith("RackClick.Session=", StringComparison.Ordinal)).Split(';')[0];
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
                h._csrf = json.RootElement.GetProperty("csrf").GetString()!; h._actor = lab.Admin.Id;
                return h;
            }
            catch { await h.DisposeAsync(); throw; }
        }
        private void Set(string k, string? v) { _previous.TryAdd(k, Environment.GetEnvironmentVariable(k)); Environment.SetEnvironmentVariable(k, v); }
        public async Task<Guid> CreateUser(string name, long revision, Guid request)
        {
            using var msg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/users") { Content = JsonContent.Create(new { username = name, password = Lab.Password }) };
            msg.Headers.Add("Origin", "https://rackclick.test"); msg.Headers.Add("Cookie", _cookie); msg.Headers.Add("X-RackClick-CSRF", _csrf);
            msg.Headers.Add("X-RackClick-Actor", _actor.ToString("D")); msg.Headers.Add("If-Match", "\"" + revision + "\""); msg.Headers.Add("Idempotency-Key", request.ToString("D"));
            using var response = await _client!.SendAsync(msg, Ct); Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)); return json.RootElement.GetProperty("resource").GetProperty("id").GetGuid();
        }
        public async ValueTask DisposeAsync()
        {
            try { _client?.Dispose(); if (_factory is not null) await _factory.DisposeAsync(); }
            finally { foreach (var (k, v) in _previous) Environment.SetEnvironmentVariable(k, v); }
        }
    }

    private sealed class LegacyDatabase(string admin) : IAsyncDisposable
    {
        private readonly string _database = "rc_grace14_" + Guid.NewGuid().ToString("N");
        private readonly string _owner = "rc_grace_owner_" + Guid.NewGuid().ToString("N");
        private readonly string _runtime = "rc_grace_runtime_" + Guid.NewGuid().ToString("N");
        private readonly string _password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        private bool _ownsOwner, _ownsRuntime, _ownsDatabase;
        private NpgsqlDataSource? _ownerSource, _runtimeSource;
        public NpgsqlDataSource Owner => _ownerSource ??= NpgsqlDataSource.Create(Connection(_owner));
        public string RuntimeConnection => Connection(_runtime);
        public NpgsqlDataSource Runtime => _runtimeSource ??= NpgsqlDataSource.Create(RuntimeConnection);
        public Actor Actor { get; private set; } = null!;
        private string Connection(string role) => new NpgsqlConnectionStringBuilder(admin) { Database = _database, Username = role, Password = _password }.ConnectionString;
        public static async Task<LegacyDatabase> Create()
        {
            string? admin = Environment.GetEnvironmentVariable("RACKCLICK_TEST_PG_ADMIN");
            Assert.SkipWhen(string.IsNullOrWhiteSpace(admin), "Explicit isolated PostgreSQL laboratory required.");
            var f = new LegacyDatabase(admin!);
            try
            {
                await using var db = new NpgsqlConnection(admin); await db.OpenAsync(Ct);
                await f.AdminCommand(db, $"CREATE ROLE {f._owner} LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD '{f._password}'"); f._ownsOwner = true;
                await f.AdminCommand(db, $"CREATE ROLE {f._runtime} LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD '{f._password}'"); f._ownsRuntime = true;
                await f.AdminCommand(db, $"CREATE DATABASE {f._database} OWNER {f._owner} ENCODING 'UTF8' TEMPLATE template0"); f._ownsDatabase = true;
                await using var owner = await f.Owner.OpenConnectionAsync(Ct); await using var tx = await owner.BeginTransactionAsync(Ct);
                var files = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "database"), "*.sql").Order(StringComparer.Ordinal).Take(14).ToArray();
                Assert.Equal(14, files.Length);
                for (int i = 0; i < files.Length; i++)
                {
                    Assert.StartsWith((i + 1).ToString("D3") + "-", Path.GetFileName(files[i]), StringComparison.Ordinal);
                    string sql = await File.ReadAllTextAsync(files[i], Ct);
                    await using (var migration = new NpgsqlCommand(sql, owner, tx)) await migration.ExecuteNonQueryAsync(Ct);
                    await using var record = new NpgsqlCommand("INSERT INTO schema_migration(version,digest) VALUES(@v,@d)", owner, tx);
                    record.Parameters.AddWithValue("v", i + 1); record.Parameters.AddWithValue("d", Secrets.Digest(sql)); await record.ExecuteNonQueryAsync(Ct);
                }
                await tx.CommitAsync(Ct);
                var house = Guid.NewGuid(); var user = Guid.NewGuid(); string token = Secrets.Digest(Secrets.Token());
                await f.Execute("""
                    INSERT INTO systemhaus(id,name) VALUES(@house,'Legacy grace laboratory');
                    INSERT INTO app_user(id,systemhaus_id,username,password_hash) VALUES(@user,@house,'legacy.account',@password);
                    INSERT INTO customer(id,systemhaus_id,name) VALUES(@customer,@house,'Legacy customer sentinel');
                    INSERT INTO app_session(token_hash,user_id,csrf_hash,expires_at) VALUES(@token,@user,@csrf,clock_timestamp()+interval '1 hour');
                    """, ("house", house), ("user", user), ("password", Secrets.PasswordHash("legacy.account", Lab.Password)), ("customer", Guid.NewGuid()), ("token", token), ("csrf", Secrets.Digest(Secrets.Token())));
                f.Actor = new(user, house, "legacy.account") { SessionTokenHash = token }; return f;
            }
            catch { await f.DisposeAsync(); throw; }
        }
        private async Task AdminCommand(NpgsqlConnection db, string sql) { await using var cmd = new NpgsqlCommand(sql, db); await cmd.ExecuteNonQueryAsync(Ct); }
        public async Task GrantRuntime() => await Execute($"GRANT USAGE ON SCHEMA public TO {_runtime}; GRANT SELECT,INSERT,UPDATE,DELETE ON ALL TABLES IN SCHEMA public TO {_runtime}; REVOKE CREATE ON SCHEMA public FROM PUBLIC;");
        private async Task Execute(string sql, params (string Name, object Value)[] args)
        {
            await using var db = await Owner.OpenConnectionAsync(Ct); await using var cmd = new NpgsqlCommand(sql, db);
            foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value); await cmd.ExecuteNonQueryAsync(Ct);
        }
        public async Task<string> Text(string sql) { await using var db = await Owner.OpenConnectionAsync(Ct); await using var cmd = new NpgsqlCommand(sql, db); return (await cmd.ExecuteScalarAsync(Ct))!.ToString()!; }
        public async Task<long> Number(string sql) => long.Parse(await Text(sql), System.Globalization.CultureInfo.InvariantCulture);
        public async ValueTask DisposeAsync()
        {
            if (_runtimeSource is not null) await _runtimeSource.DisposeAsync(); if (_ownerSource is not null) await _ownerSource.DisposeAsync();
            await using var db = new NpgsqlConnection(admin); await db.OpenAsync(Ct);
            if (_ownsDatabase) await AdminCommand(db, $"DROP DATABASE {_database} WITH (FORCE)");
            if (_ownsRuntime) await AdminCommand(db, $"DROP ROLE {_runtime}"); if (_ownsOwner) await AdminCommand(db, $"DROP ROLE {_owner}");
        }
    }
}
