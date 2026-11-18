using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Npgsql;
using RackClick.Server;
using Xunit;
using H=RackClick.Quality.Tests.MfaHttpMatrixFixture;

namespace RackClick.Quality.Tests;

[Collection("MfaHttp")]
public sealed class MfaHttpMatrixTests
{
    [Theory]
    [InlineData("verify")]
    [InlineData("enroll/confirm")]
    [InlineData("recover")]
    public async Task AllCompletionRoutesShareTheLoginLimit(string route)
    {
        await using var h=await H.Create();var auth=await h.Login("enroll");
        for(var i=0;i<10;i++)
        {
            using var response=await h.Post("/api/v1/auth/mfa/"+route,new{code="invalid"},auth);
            if(i<9)Assert.NotEqual(HttpStatusCode.TooManyRequests,response.StatusCode);else Assert.Equal(HttpStatusCode.TooManyRequests,response.StatusCode);
        }
        Assert.Equal(0,await h.Count("SELECT count(*) FROM app_session"));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RenamedChallengeNeverGivesApiAuthority(bool active)
    {
        await using var h=await H.Create();if(active)await h.Enroll();var auth=await h.Login(active?"verify":"enroll");
        var before=await h.Count("SELECT count(*) FROM app_session");
        foreach(var path in new[]{"/api/v1/me","/api/v1/auth/mfa/verify/child","/api/v1/auth/mfa/enroll/confirm/","/api/v1/auth/mfa/recover/child"})
        {
            var renamed=auth with {Cookie=auth.Cookie.Replace("RackClick.MfaChallenge=","RackClick.Session=",StringComparison.Ordinal)};
            using var read=await h.Get(path,renamed.Cookie);Assert.Equal(HttpStatusCode.Unauthorized,read.StatusCode);
            using var write=await h.Post(path,new{code="invalid"},renamed);Assert.Equal(HttpStatusCode.Unauthorized,write.StatusCode);
        }
        Assert.Equal(before,await h.Count("SELECT count(*) FROM app_session"));
    }
    [Theory]
    [InlineData("enroll")]
    [InlineData("verify")]
    public async Task ValidChallengeAndOtpCannotUseNonExactPostRoutesButStillCompleteTheExactRoute(string purpose)
    {
        await using var h=await H.Create();if(purpose=="verify")await h.Enroll();var auth=await h.Login(purpose);if(purpose=="enroll")await h.StartEnrollment(auth);
        var exact=purpose=="verify"?"/api/v1/auth/mfa/verify":"/api/v1/auth/mfa/enroll/confirm";var code=h.Code(purpose=="verify");
        var hash=Secrets.Digest(auth.Cookie.Split('=',2)[1]);var before=await h.Count("SELECT count(*) FROM app_session");
        foreach(var route in new[]{exact+"/",exact+"/child","/api/v1/auth/mfa/enroll/start/child","/api/v1/auth/mfa/recover/child"})
        {
            using var response=await h.Post(route,new{code},auth);Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode);
            Assert.Equal(before,await h.Count("SELECT count(*) FROM app_session"));
            Assert.Equal(1,await h.Count("SELECT count(*) FROM app_mfa_challenge WHERE token_hash=@hash AND consumed_at IS NULL AND attempts=0",("hash",hash)));
        }
        using var accepted=await h.Post(exact,new{code},auth);Assert.Equal(HttpStatusCode.OK,accepted.StatusCode);
        Assert.Equal(before+1,await h.Count("SELECT count(*) FROM app_session"));
    }
    [Theory]
    [InlineData("enroll")]
    [InlineData("verify")]
    public async Task FiveHttpFailuresConsumeTheChallengeAndBlockEvenTheCorrectCode(string purpose)
    {
        await using var h=await H.Create();if(purpose=="verify")await h.Enroll();
        var auth=await h.Login(purpose);if(purpose=="enroll")await h.StartEnrollment(auth);
        var route=purpose=="verify"?"/api/v1/auth/mfa/verify":"/api/v1/auth/mfa/enroll/confirm";
        var hash=Secrets.Digest(auth.Cookie.Split('=',2)[1]);var before=await h.Count("SELECT count(*) FROM app_session");
        // Malformed OTPs must count, too; no probabilistic collision with a valid six-digit code.
        for(var attempt=1;attempt<=5;attempt++)
        {
            using var rejected=await h.Post(route,new{code="invalid"},auth);Assert.Equal(HttpStatusCode.Unauthorized,rejected.StatusCode);
            Assert.Equal(attempt,await h.Count("SELECT attempts FROM app_mfa_challenge WHERE token_hash=@hash",("hash",hash)));
        }
        Assert.Equal(1,await h.Count("SELECT count(*) FROM app_mfa_challenge WHERE token_hash=@hash AND consumed_at IS NOT NULL",("hash",hash)));
        Assert.Equal(1,await h.Count("SELECT count(*) FROM app_mfa_factor WHERE user_id=@user AND failed_attempts=5 AND locked_until>clock_timestamp()",("user",h.Subject)));
        using var correct=await h.Post(route,new{code=h.Code(purpose=="verify")},auth);Assert.Equal(HttpStatusCode.Unauthorized,correct.StatusCode);
        Assert.Equal(before,await h.Count("SELECT count(*) FROM app_session"));
    }
    [Fact]
    public async Task ConcurrentHttpVerifyConsumesOneChallengeAndIssuesExactlyOneNewSession()
    {
        await using var h=await H.Create();await h.Enroll();var auth=await h.Login("verify");var before=await h.Count("SELECT count(*) FROM app_session");var code=h.Code(true);
        var responses=await Task.WhenAll(h.Post("/api/v1/auth/mfa/verify",new{code},auth),h.Post("/api/v1/auth/mfa/verify",new{code},auth));
        try
        {
            Assert.Single(responses,r=>r.StatusCode==HttpStatusCode.OK);Assert.Single(responses,r=>r.StatusCode==HttpStatusCode.Unauthorized);
            Assert.Equal(before+1,await h.Count("SELECT count(*) FROM app_session"));
        }
        finally{foreach(var response in responses)response.Dispose();}
    }
    [Fact]
    public async Task EnrollmentChallengeCannotVerifyAndStillConfirmsItsOwnPurpose()
    {
        await using var h=await H.Create();var auth=await h.Login("enroll");await h.StartEnrollment(auth);
        using var wrong=await h.Post("/api/v1/auth/mfa/verify",new{code=h.Code()},auth);Assert.Equal(HttpStatusCode.Unauthorized,wrong.StatusCode);
        Assert.Equal(0,await h.Count("SELECT count(*) FROM app_session"));
        var session=await h.Confirm(auth);using var me=await h.Get("/api/v1/me",session.Cookie);Assert.Equal(HttpStatusCode.OK,me.StatusCode);
    }
    [Theory]
    [InlineData("verify","account",true)] [InlineData("verify","account",false)]
    [InlineData("verify","policy",true)] [InlineData("verify","policy",false)]
    [InlineData("verify","challenge",true)] [InlineData("verify","challenge",false)]
    [InlineData("enroll","account",true)] [InlineData("enroll","account",false)]
    [InlineData("enroll","policy",true)] [InlineData("enroll","policy",false)]
    [InlineData("enroll","challenge",true)] [InlineData("enroll","challenge",false)]
    public async Task DeadlineIsMeasuredAfterTheObservedFinalLockWait(string purpose,string boundary,bool expires)
    {
        await using var h=await H.Create();if(purpose=="verify")await h.Enroll();var auth=await h.Login(purpose);if(purpose=="enroll")await h.StartEnrollment(auth);
        var hash=Secrets.Digest(auth.Cookie.Split('=',2)[1]);var before=await h.Count("SELECT count(*) FROM app_session");var code=h.Code(purpose=="verify");
        if(expires)await h.Execute("UPDATE app_mfa_challenge SET expires_at=clock_timestamp()+interval '2 seconds' WHERE token_hash=@hash",("hash",hash));
        await using var holder=await h.OwnerSource.OpenConnectionAsync(TestContext.Current.CancellationToken);await using var transaction=await holder.BeginTransactionAsync(TestContext.Current.CancellationToken);
        var sql=boundary switch{"account"=>"SELECT id FROM app_user WHERE id=@value FOR UPDATE","policy"=>"SELECT user_id FROM app_mfa_user WHERE user_id=@value FOR UPDATE","challenge"=>"SELECT token_hash FROM app_mfa_challenge WHERE token_hash=@value FOR UPDATE",_=>throw new InvalidOperationException("closed boundary required")};
        await using(var command=new NpgsqlCommand(sql,holder,transaction)){command.Parameters.AddWithValue("value",boundary=="challenge"?(object)hash:h.Subject);await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);}
        var pending=h.Post(purpose=="verify"?"/api/v1/auth/mfa/verify":"/api/v1/auth/mfa/enroll/confirm",new{code},auth);
        try
        {
            await h.WaitFor(async()=>await h.Count("SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND application_name=@app AND cardinality(pg_blocking_pids(pid))>0",("app",h.Application))>0);
            if(expires)await h.WaitFor(async()=>await h.Count("SELECT CASE WHEN clock_timestamp()>=expires_at THEN 1 ELSE 0 END FROM app_mfa_challenge WHERE token_hash=@hash",("hash",hash))==1);
        }
        finally{await transaction.CommitAsync(TestContext.Current.CancellationToken);}
        using var response=await pending.WaitAsync(TimeSpan.FromSeconds(10),TestContext.Current.CancellationToken);Assert.Equal(expires?HttpStatusCode.Unauthorized:HttpStatusCode.OK,response.StatusCode);
        Assert.Equal(before+(expires?0:1),await h.Count("SELECT count(*) FROM app_session"));
    }
    [Theory]
    [InlineData("password")]
    [InlineData("factorReset")]
    [InlineData("policyRevision")]
    public async Task CommittedResetOrPolicyChangeInvalidatesTheHttpChallenge(string change)
    {
        await using var h=await H.Create();var session=await h.Enroll();var challenge=await h.Login("verify");
        if(change=="policyRevision")await h.Execute("UPDATE app_mfa_user SET revision=revision+1 WHERE user_id=@user",("user",h.Subject));
        else
        {
            var route=change=="password"?"/api/v1/systemhaus":"/api/v1/me/mfa";using var current=await h.Get(route,session.Cookie);Assert.Equal(HttpStatusCode.OK,current.StatusCode);var state=await current.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);var revision=state.GetProperty("revision").GetInt64();
            using var changed=change=="password"?await h.Post("/api/v1/admin/users/"+h.Subject+"/password",new{password="Changed-"+Guid.NewGuid().ToString("N")},session,revision:revision):await h.Post("/api/v1/me/mfa/reset",new{action="reset",password=H.Password},session,revision:revision);
            Assert.Equal(HttpStatusCode.OK,changed.StatusCode);
        }
        var count=await h.Count("SELECT count(*) FROM app_session");using var rejected=await h.Post("/api/v1/auth/mfa/verify",new{code=h.Code(true)},challenge);Assert.Equal(HttpStatusCode.Unauthorized,rejected.StatusCode);Assert.Equal(count,await h.Count("SELECT count(*) FROM app_session"));
    }
    [Fact]
    public async Task CustomRestore48RevokesOldCookiesAndRequiresANewFullHttpMfaLogin()
    {
        await using var source=await H.Create();var oldSession=await source.Enroll();var oldChallenge=await source.Login("verify");
        var output=Environment.GetEnvironmentVariable("RACKCLICK_F1202_OUTPUT");Assert.True(!string.IsNullOrWhiteSpace(output)&&Directory.Exists(output),"Explicit private output required.");var dump=Path.Combine(output!,"matrix-"+Guid.NewGuid().ToString("N")+".dump");
        await source.Native("pg_dump",source.OwnerConnection,"--format=custom","--no-owner","--no-acl","--file",dump);
        var digest=Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(dump,TestContext.Current.CancellationToken))).ToLowerInvariant();
        var material=source.KeyCopy();await using var target=await H.Create(initialize:false,material:material);CryptographicOperations.ZeroMemory(material);
        await target.Native("pg_restore",target.OwnerConnection,"--dbname",target.Database,"--no-owner","--no-acl","--single-transaction","--exit-on-error",dump);
        Assert.Equal(48,await target.Count("SELECT count(*) FROM schema_migration"));await target.FindSubject();Assert.Equal(source.Subject,target.Subject);
        // The marker contains only a locally generated UUID and computed hexadecimal hash, never user input.
        await target.Execute($"COMMENT ON DATABASE {target.Database} IS 'RackClickRecoveryPending:{target.Instance:D}:{digest}'");
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["ConnectionStrings:RackClick"]=target.OwnerConnection,["Recovery:ExpectedDatabase"]=target.Database,["Recovery:BackupSha256"]=digest,["Recovery:User"]="matrix.recovered"}).Build();
        using var receipt=new StringWriter();Assert.Equal(0,await RecoveryAdministrator.Run(config,new StringReader(H.Password+"\n"),receipt,TestContext.Current.CancellationToken));
        Assert.Equal(0,await target.Count("SELECT count(*) FROM app_session"));Assert.Equal(0,await target.Count("SELECT count(*) FROM app_mfa_challenge WHERE consumed_at IS NULL"));await target.GrantRuntime();target.Start();
        using var oldAccess=await target.Get("/api/v1/me",oldSession.Cookie);Assert.Equal(HttpStatusCode.Unauthorized,oldAccess.StatusCode);
        using var replay=await target.Post("/api/v1/auth/mfa/verify",new{code=source.Code(true)},oldChallenge);Assert.Equal(HttpStatusCode.Unauthorized,replay.StatusCode);
        var fresh=await target.Login("verify");using var verify=await target.Post("/api/v1/auth/mfa/verify",new{code=source.Code(true)},fresh);Assert.Equal(HttpStatusCode.OK,verify.StatusCode);
        var session=await H.Session(verify);using var restored=await target.Get("/api/v1/me",session.Cookie);Assert.Equal(HttpStatusCode.OK,restored.StatusCode);
        using var preserved=await source.Get("/api/v1/me",oldSession.Cookie);Assert.Equal(HttpStatusCode.OK,preserved.StatusCode);
    }
}
