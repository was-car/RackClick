using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using OtpNet;
using RackClick.Domain;
using RackClick.Server;
using Xunit;
using Lab = RackClick.Quality.Tests.MfaAccountManagementTests.Laboratory;

namespace RackClick.Quality.Tests;

[Collection("MfaHttp")]
public sealed class MfaGraceAccessBoundaryTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("reader")]
    [InlineData("technician")]
    [InlineData("customer-admin")]
    public async Task ExpiryClosesEachScopedRolesOldCookieAndOnlyConfirmedEnrollmentRestoresApi(string role)
    {
        await using var h = await Host.Create();
        var user = await h.AddScopedUser(role);
        var old = await h.PasswordSession(user);
        using (var me = await h.Send("GET", "/api/v1/me", auth: old)) Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        using (var project = await h.Send("GET", h.ProjectPath, auth: old)) Assert.Equal(HttpStatusCode.OK, project.StatusCode);
        var identity = await h.Laboratory.Store.Session(CookieToken(old), Ct);
        Assert.NotNull(identity);
        var status = await h.Laboratory.Store.ReadOwnMfaStatus(identity.Actor, true, Ct);
        Assert.False(status.GlobalAdministratorExempt); Assert.Equal(1, status.DaysRemaining);
        await h.Laboratory.Challenge(user.Id); await h.Laboratory.Challenge(user.Id);
        await h.Laboratory.Execute("UPDATE app_mfa_challenge SET purpose='enroll' WHERE user_id=@user AND token_hash=(SELECT min(token_hash) FROM app_mfa_challenge WHERE user_id=@user)", ("user", user.Id));
        await h.Expire();
        string beforeReads = await h.Laboratory.SnapshotAll();
        foreach (string path in new[] { "/api/v1/me", h.ProjectPath, "/api/v1/me/mfa", "/api/v1/auth/login/extra", "/api/v1/auth/mfa/verify/extra", "/api/v1/auth/mfa/enroll/start/extra" })
        {
            using var denied = await h.Send("GET", path, auth: old);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        }
        foreach (string path in new[] { "/api/v1/me/mfa/disable", "/api/v1/admin/users/" + user.Id + "/mfa/disable" })
        {
            using var denied = await h.Send("POST", path, new { password = Lab.Password }, old);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        }
        Assert.Equal(beforeReads, await h.Laboratory.SnapshotAll());
        Assert.Equal(1, await h.Laboratory.Count("SELECT count(*) FROM app_session WHERE token_hash=@hash", ("hash", DigestCookie(old))));

        using var login = await h.Login(user.UserName);
        var challenge = await Challenge(login, "enroll");
        Assert.Equal(0, await h.Laboratory.Count("SELECT count(*) FROM app_session WHERE user_id=@user", ("user", user.Id)));
        Assert.Equal(0, await h.Laboratory.Count("SELECT count(*) FROM app_mfa_challenge WHERE user_id=@user AND token_hash<>@new AND consumed_at IS NULL", ("user", user.Id), ("new", DigestCookie(challenge))));
        Assert.Equal(1, await h.Laboratory.Count("SELECT count(*) FROM audit_event WHERE resource_id=@user AND action='auth.mfa.grace_expired'", ("user", user.Id)));
        using (var denied = await h.Send("GET", "/api/v1/me", auth: challenge)) Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        var renamed = challenge with { Cookie = "RackClick.Session=" + CookieToken(challenge) };
        using (var denied = await h.Send("GET", h.ProjectPath, auth: renamed)) Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using (var denied = await h.Send("POST", "/api/v1/auth/mfa/verify", new { code = "" }, challenge)) Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);

        using var started = await h.Send("POST", "/api/v1/auth/mfa/enroll/start", new { }, challenge);
        Assert.Equal(HttpStatusCode.OK, started.StatusCode); NoSession(started);
        using var setup = JsonDocument.Parse(await started.Content.ReadAsStringAsync(Ct));
        byte[] secret = Base32Encoding.ToBytes(setup.RootElement.GetProperty("secret").GetString()!);
        try
        {
            using (var denied = await h.Send("GET", h.ProjectPath, auth: challenge)) Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
            using var confirmation = await h.Send("POST", "/api/v1/auth/mfa/enroll/confirm", new { code = await h.Code(secret) }, challenge);
            Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
            var verified = await FullSession(confirmation, user.Id);
            Assert.False(verified.Csrf == old.Csrf || verified.Csrf == challenge.Csrf);
            using var project = await h.Send("GET", h.ProjectPath, auth: verified);
            Assert.Equal(HttpStatusCode.OK, project.StatusCode);
            using var stale = await h.Send("GET", "/api/v1/me", auth: old);
            Assert.Equal(HttpStatusCode.Unauthorized, stale.StatusCode);
            Assert.Equal(1, await h.Laboratory.Count("SELECT count(*) FROM app_session WHERE user_id=@user AND mfa_verified_at IS NOT NULL", ("user", user.Id)));
        }
        finally { CryptographicOperations.ZeroMemory(secret); }
    }

    [Fact]
    public async Task ExpiryDerivesVerifyRequirementAndHistoricLoginCannotTurnTheChallengeIntoASession()
    {
        await using var h = await Host.Create();
        var user = await h.AddScopedUser("technician");
        var old = await h.PasswordSession(user);
        byte[] secret = await h.ActiveFactorWithoutExplicitRequirement(user);
        try
        {
            await h.Expire();
            var historic = await h.Laboratory.Store.Authenticate(user.UserName, Lab.Password, Ct);
            Assert.Null(historic.Session); Assert.NotNull(historic.Challenge);
            var denied = await Assert.ThrowsAsync<DomainError>(() => h.Laboratory.Store.Login(user.UserName, Lab.Password, Ct));
            Assert.Equal("mfa_required", denied.Code);
            Assert.Equal(0, await h.Laboratory.Count("SELECT count(*) FROM app_session WHERE user_id=@user", ("user", user.Id)));
            using var login = await h.Login(user.UserName);
            var challenge = await Challenge(login, "verify");
            using (var blocked = await h.Send("GET", "/api/v1/me", auth: challenge)) Assert.Equal(HttpStatusCode.Unauthorized, blocked.StatusCode);
            using (var wrong = await h.Send("POST", "/api/v1/auth/mfa/verify", new { code = "" }, challenge)) Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
            Assert.Equal(0, await h.Laboratory.Count("SELECT count(*) FROM app_session WHERE user_id=@user", ("user", user.Id)));
            using var result = await h.Send("POST", "/api/v1/auth/mfa/verify", new { code = await h.Code(secret) }, challenge);
            Assert.Equal(HttpStatusCode.OK, result.StatusCode);
            var verified = await FullSession(result, user.Id);
            using (var project = await h.Send("GET", h.ProjectPath, auth: verified)) Assert.Equal(HttpStatusCode.OK, project.StatusCode);
            using (var blocked = await h.Send("GET", "/api/v1/me", auth: old)) Assert.Equal(HttpStatusCode.Unauthorized, blocked.StatusCode);
            Assert.Equal(1, await h.Laboratory.Count("SELECT count(*) FROM app_session WHERE user_id=@user AND mfa_verified_at IS NOT NULL", ("user", user.Id)));
        }
        finally { CryptographicOperations.ZeroMemory(secret); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingProviderAndHistoricLoginNeverBypassExpiryWithOrWithoutAnActiveFactor(bool factor)
    {
        await using var h = await Host.Create(provider: false);
        var user = await h.AddScopedUser("reader"); var old = await h.PasswordSession(user);
        byte[]? secret = factor ? await h.ActiveFactorWithoutExplicitRequirement(user) : null;
        try
        {
            await h.Expire();
            using (var invalid = await h.Send("POST", "/api/v1/auth/login", new { username = user.UserName, password = "incorrect-synthetic-password" })) Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);
            Assert.Equal(1, await h.Laboratory.Count("SELECT count(*) FROM app_session WHERE token_hash=@hash", ("hash", DigestCookie(old))));
            Assert.Equal(0, await h.Laboratory.Count("SELECT count(*) FROM audit_event WHERE action='auth.mfa.grace_expired'"));
            using (var blocked = await h.Send("GET", "/api/v1/me", auth: old)) Assert.Equal(HttpStatusCode.Unauthorized, blocked.StatusCode);
            var unavailable = new PostgresStore(h.Laboratory.RuntimeSource) { MfaAvailable = false };
            string expected = factor ? "mfa_unavailable" : "mfa_enrollment_required";
            Assert.Equal(expected, (await Assert.ThrowsAsync<DomainError>(() => unavailable.Authenticate(user.UserName, Lab.Password, Ct))).Code);
            Assert.Equal(expected, (await Assert.ThrowsAsync<DomainError>(() => unavailable.Login(user.UserName, Lab.Password, Ct))).Code);
            using var login = await h.Login(user.UserName);
            Assert.Equal(factor ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.Conflict, login.StatusCode);
            NoSession(login);
            using var data = JsonDocument.Parse(await login.Content.ReadAsStringAsync(Ct));
            Assert.Equal(expected, data.RootElement.GetProperty("error").GetString());
            Assert.Equal(0, await h.Laboratory.Count("SELECT count(*) FROM app_session WHERE user_id=@user", ("user", user.Id)));
            Assert.Equal(0, await h.Laboratory.Count("SELECT count(*) FROM app_mfa_challenge WHERE user_id=@user AND consumed_at IS NULL", ("user", user.Id)));
        }
        finally { if (secret is not null) CryptographicOperations.ZeroMemory(secret); }
    }

    private sealed record Auth(string Cookie, string Csrf, Guid User);
    private static string CookieToken(Auth auth) => auth.Cookie[(auth.Cookie.IndexOf('=') + 1)..];
    private static string DigestCookie(Auth auth) => Secrets.Digest(CookieToken(auth));
    private static string Cookie(HttpResponseMessage response, string name) => response.Headers.GetValues("Set-Cookie")
        .Single(x => x.StartsWith(name + "=", StringComparison.Ordinal) && !x.StartsWith(name + "=;", StringComparison.Ordinal)).Split(';')[0];
    private static void NoSession(HttpResponseMessage response) => Assert.False(response.Headers.TryGetValues("Set-Cookie", out var values) &&
        values.Any(x => x.StartsWith("RackClick.Session=", StringComparison.Ordinal) && !x.StartsWith("RackClick.Session=;", StringComparison.Ordinal)));
    private static async Task<Auth> Challenge(HttpResponseMessage response, string purpose)
    {
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode); NoSession(response);
        using var data = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal(purpose, data.RootElement.GetProperty("purpose").GetString());
        return new(Cookie(response, "RackClick.MfaChallenge"), data.RootElement.GetProperty("csrf").GetString()!, Guid.Empty);
    }
    private static async Task<Auth> FullSession(HttpResponseMessage response, Guid user)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var data = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return new(Cookie(response, "RackClick.Session"), data.RootElement.GetProperty("csrf").GetString()!, user);
    }

    private sealed class Host : IAsyncDisposable
    {
        private readonly Dictionary<string, string?> _previous = [];
        private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);
        private WebApplicationFactory<Program>? _factory;
        private HttpClient? _client;
        public Lab Laboratory { get; private set; } = null!;
        private Guid _customer;
        public string ProjectPath => "/api/v1/customers/" + _customer + "/project";
        public static async Task<Host> Create(bool provider = true)
        {
            var h = new Host();
            try
            {
                h.Laboratory = await Lab.Create(); await h.Laboratory.Policy(44);
                h._customer = Guid.NewGuid();
                await h.Laboratory.Execute("INSERT INTO customer(id,systemhaus_id,name) VALUES(@id,@house,'Grace boundary customer')", ("id", h._customer), ("house", h.Laboratory.House));
                h.Set("ConnectionStrings__RackClick", h.Laboratory.RuntimeConnection); h.Set("MfaKeyStore__Enabled", "false");
                h.Set("PublicOrigin", "https://rackclick.test"); h.Set("RackClick__FrontendPath", null);
                h._factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
                {
                    b.UseEnvironment("Production"); b.ConfigureLogging(l => l.ClearProviders());
                    if (provider) b.ConfigureTestServices(s => s.AddSingleton<IMfaKeyProvider>(new Keys(h._key)));
                });
                h._client = h._factory.CreateClient(new() { BaseAddress = new("https://rackclick.test"), HandleCookies = false });
                return h;
            }
            catch { await h.DisposeAsync(); throw; }
        }
        private void Set(string k, string? v) { _previous.TryAdd(k, Environment.GetEnvironmentVariable(k)); Environment.SetEnvironmentVariable(k, v); }
        public async Task<Actor> AddScopedUser(string role)
        {
            string[] capabilities = role switch
            {
                "reader" => [Capabilities.InventoryRead],
                "technician" => [Capabilities.InventoryRead, Capabilities.InventoryEdit, Capabilities.InventoryDelete],
                "customer-admin" => [Capabilities.InventoryRead, Capabilities.CustomerManage, Capabilities.SecurityManage, Capabilities.HouseManage],
                _ => throw new InvalidOperationException("Unknown closed fixture role.")
            };
            var user = await Laboratory.AddUser("expiry." + role); await Laboratory.Legacy(user.Id);
            var group = Guid.NewGuid();
            await Laboratory.Execute("INSERT INTO user_group(id,systemhaus_id,name) VALUES(@id,@house,@name); INSERT INTO user_group_member(systemhaus_id,user_id,group_id) VALUES(@house,@user,@id)",
                ("id", group), ("house", Laboratory.House), ("name", role == "customer-admin" ? "Systemhaus Administrators" : role), ("user", user.Id));
            foreach (string cap in capabilities)
                await Laboratory.Execute("INSERT INTO permission_grant(id,systemhaus_id,user_group_id,capability,customer_id) VALUES(@id,@house,@group,@cap,@customer)",
                    ("id", Guid.NewGuid()), ("house", Laboratory.House), ("group", group), ("cap", cap), ("customer", _customer));
            // AddUser makes a synthetic fixture session; the tested old cookie must instead come from HTTP login.
            await Laboratory.Execute("DELETE FROM app_session WHERE user_id=@user", ("user", user.Id));
            return user;
        }
        public Task<int> Expire() => Laboratory.Execute("UPDATE app_mfa_policy SET activated_at=clock_timestamp()-interval '46 days'");
        public Task<HttpResponseMessage> Login(string name) => Send("POST", "/api/v1/auth/login", new { username = name, password = Lab.Password });
        public async Task<Auth> PasswordSession(Actor user) { using var response = await Login(user.UserName); return await FullSession(response, user.Id); }
        public async Task<HttpResponseMessage> Send(string method, string path, object? body = null, Auth? auth = null)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), path);
            if (body is not null) request.Content = JsonContent.Create(body);
            if (method != "GET") request.Headers.Add("Origin", "https://rackclick.test");
            if (auth is not null)
            {
                request.Headers.Add("Cookie", auth.Cookie); request.Headers.Add("X-RackClick-CSRF", auth.Csrf);
                request.Headers.Add("X-RackClick-Actor", auth.User.ToString("D"));
            }
            return await _client!.SendAsync(request, Ct);
        }
        public async Task<byte[]> ActiveFactorWithoutExplicitRequirement(Actor user)
        {
            var secret = MfaTotp.NewSecret();
            try
            {
                await Laboratory.Factor(user.Id);
                var cipher = MfaSecretCipher.Seal(_key, 1, secret, Laboratory.House, user.Id);
                await Laboratory.Execute("UPDATE app_mfa_factor SET secret_ciphertext=@cipher,confirmed_at=clock_timestamp() WHERE user_id=@user; UPDATE app_mfa_user SET mfa_required=false WHERE user_id=@user",
                    ("cipher", cipher), ("user", user.Id));
                return secret;
            }
            catch { CryptographicOperations.ZeroMemory(secret); throw; }
        }
        public async Task<string> Code(byte[] secret)
        {
            await using var db = await Laboratory.RuntimeSource.OpenConnectionAsync(Ct);
            await using var cmd = new NpgsqlCommand("SELECT clock_timestamp()", db);
            var time = (DateTime)(await cmd.ExecuteScalarAsync(Ct))!;
            return new Totp(secret).ComputeTotp(time);
        }
        public async ValueTask DisposeAsync()
        {
            try { _client?.Dispose(); if (_factory is not null) await _factory.DisposeAsync(); }
            finally
            {
                try { if (Laboratory is not null) await Laboratory.DisposeAsync(); }
                finally { foreach (var (k, v) in _previous) Environment.SetEnvironmentVariable(k, v); CryptographicOperations.ZeroMemory(_key); }
            }
        }
    }
    private sealed class Keys(byte[] key) : IMfaKeyProvider
    {
        public byte[] GetKey(int version) => version == 1 ? (byte[])key.Clone() : throw new InvalidOperationException("Fixture version unavailable.");
        public (int Version, byte[] Key) GetActiveKey() => (1, (byte[])key.Clone());
    }
}
