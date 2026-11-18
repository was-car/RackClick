using System.Net;
using RackClick.Server;
using Xunit;
using H = RackClick.Quality.Tests.MfaHttpMatrixFixture;

namespace RackClick.Quality.Tests;

[CollectionDefinition("MfaHttp", DisableParallelization = true)]
public sealed class IndependentMfaCollection { }

[Collection("MfaHttp")]
public sealed class IndependentMfaHttpTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ValidMaterialRejectsNonExactPathsBeforeCompletion(bool active)
    {
        await using var h = await H.Create();
        if (active) await h.Enroll();
        var auth = await h.Login(active ? "verify" : "enroll");
        if (!active) await h.StartEnrollment(auth);
        var exact = "/api/v1/auth/mfa/" + (active ? "verify" : "enroll/confirm");
        var hash = Secrets.Digest(auth.Cookie.Split('=', 2)[1]);
        var code = h.Code(active);
        var sessions = await h.Count("SELECT count(*) FROM app_session");
        foreach (var suffix in new[] { "/", "/child" })
        {
            using var rejected = await h.Post(exact + suffix, new { code }, auth);
            Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
            Assert.Equal(1, await h.Count("SELECT count(*) FROM app_mfa_challenge WHERE token_hash=@hash AND consumed_at IS NULL AND attempts=0", ("hash", hash)));
            Assert.Equal(sessions, await h.Count("SELECT count(*) FROM app_session"));
        }
        using var completed = await h.Post(exact, new { code }, auth);
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        Assert.Equal(sessions + 1, await h.Count("SELECT count(*) FROM app_session"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CsrfFromAnotherLiveChallengeCannotConsumeValidOtp(bool active)
    {
        await using var h = await H.Create();
        if (active) await h.Enroll();
        var purpose = active ? "verify" : "enroll";
        var first = await h.Login(purpose);
        var second = await h.Login(purpose);
        Assert.NotEqual(first.Csrf, second.Csrf);
        if (!active) await h.StartEnrollment(first);
        var route = "/api/v1/auth/mfa/" + (active ? "verify" : "enroll/confirm");
        var hash = Secrets.Digest(first.Cookie.Split('=', 2)[1]);
        var code = h.Code(active);
        var sessions = await h.Count("SELECT count(*) FROM app_session");
        using var crossed = await h.Post(route, new { code }, first with { Csrf = second.Csrf });
        Assert.Equal(HttpStatusCode.Forbidden, crossed.StatusCode);
        Assert.Equal(1, await h.Count("SELECT count(*) FROM app_mfa_challenge WHERE token_hash=@hash AND consumed_at IS NULL AND attempts=0", ("hash", hash)));
        Assert.Equal(0, await h.Count("SELECT failed_attempts FROM app_mfa_factor WHERE user_id=@user", ("user", h.Subject)));
        Assert.Equal(sessions, await h.Count("SELECT count(*) FROM app_session"));
        using var correct = await h.Post(route, new { code }, first);
        Assert.Equal(HttpStatusCode.OK, correct.StatusCode);
        Assert.Equal(sessions + 1, await h.Count("SELECT count(*) FROM app_session"));
    }
}
