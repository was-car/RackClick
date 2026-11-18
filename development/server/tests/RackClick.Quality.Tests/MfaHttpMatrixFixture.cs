using System.Diagnostics;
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
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// New owned databases only. TestServer exercises HTTP middleware/endpoints, NOT TCP/TLS.
// Bootstrap/locks/restore use the owner; the HTTP host uses a separate restricted runtime role.
internal sealed class MfaHttpMatrixFixture : IAsyncDisposable
{
    internal const string Origin="https://rackclick.test";
    internal const string UserName="matrix.admin";
    internal static readonly string Password="Matrix-"+Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    internal readonly Guid Instance=Guid.NewGuid();
    internal string Database=>"rc_db_"+Instance.ToString("N");
    internal string Owner=>"rc_owner_"+Instance.ToString("N");
    internal string Runtime=>"rc_app_"+Instance.ToString("N");
    internal string Application=>"f1202-http-"+Instance.ToString("N");
    private readonly string admin,rolePassword=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    private readonly byte[] key;
    private readonly Dictionary<string,string?> previous=[];
    private WebApplicationFactory<Program>? factory;
    private HttpClient? client;
    internal NpgsqlDataSource OwnerSource=null!;
    internal Guid Subject,House;
    internal byte[] Secret=[];
    internal string OwnerConnection=>Connection(Owner);
    internal string RuntimeConnection=>Connection(Runtime);
    private MfaHttpMatrixFixture(string connection,byte[]? material){admin=connection;key=material is null?RandomNumberGenerator.GetBytes(32):(byte[])material.Clone();}
    private string Connection(string role)=>new NpgsqlConnectionStringBuilder(admin){Database=Database,Username=role,Password=rolePassword,ApplicationName=role==Runtime?Application:"f1202-owner",IncludeErrorDetail=false}.ConnectionString;
    internal static async Task<MfaHttpMatrixFixture> Create(bool initialize=true,byte[]? material=null)
    {
        var admin=Environment.GetEnvironmentVariable("RACKCLICK_TEST_PG_ADMIN");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(admin),"Explicit new PostgreSQL laboratory required.");
        var h=new MfaHttpMatrixFixture(admin!,material);
        try
        {
            await using(var db=new NpgsqlConnection(admin))
            {
                await db.OpenAsync();
                // All identifiers are closed prefixes plus Guid(N); password is generated base64, never external SQL.
                foreach(var sql in new[]{ $"CREATE ROLE {h.Owner} LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD '{h.rolePassword}'",$"CREATE ROLE {h.Runtime} LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD '{h.rolePassword}'",$"CREATE DATABASE {h.Database} OWNER {h.Owner} ENCODING 'UTF8' TEMPLATE template0" })
                {await using var command=new NpgsqlCommand(sql,db);await command.ExecuteNonQueryAsync();}
            }
            h.OwnerSource=NpgsqlDataSource.Create(h.OwnerConnection);
            if(initialize)
            {
                await new PostgresStore(h.OwnerSource).Bootstrap("HTTP matrix laboratory",UserName,Password,TestContext.Current.CancellationToken);
                await h.FindSubject();
                await h.Execute("INSERT INTO app_mfa_user(systemhaus_id,user_id,mfa_required,enrollment_pending,revision) VALUES(@house,@user,true,false,1)",("house",h.House),("user",h.Subject));
                await h.GrantRuntime();h.Start();
            }
            return h;
        }
        catch{await h.DisposeAsync();throw;}
    }
    internal byte[] KeyCopy()=>(byte[])key.Clone();
    internal async Task FindSubject()
    {
        await using var db=await OwnerSource.OpenConnectionAsync();await using var command=new NpgsqlCommand("SELECT id,systemhaus_id FROM app_user WHERE username=@name",db);command.Parameters.AddWithValue("name",UserName);await using var row=await command.ExecuteReaderAsync();Assert.True(await row.ReadAsync());Subject=row.GetGuid(0);House=row.GetGuid(1);
    }
    internal async Task GrantRuntime()
    {
        await Execute($"GRANT USAGE ON SCHEMA public TO {Runtime}; GRANT SELECT,INSERT,UPDATE,DELETE ON ALL TABLES IN SCHEMA public TO {Runtime}; REVOKE CREATE ON SCHEMA public FROM PUBLIC; REVOKE CREATE,TEMP ON DATABASE {Database} FROM PUBLIC;");
        foreach(var table in new[]{"hardware_definition","hardware_mount_slot","hardware_group_template","hardware_passthrough","hardware_connector_template","hardware_profile_extension","hardware_group_extension"})
            await Execute($"REVOKE ALL ON {table} FROM {Runtime}; GRANT SELECT ON {table} TO {Runtime};");
        await using var db=new NpgsqlConnection(RuntimeConnection);await db.OpenAsync();await using var command=new NpgsqlCommand("CREATE TABLE f1202_ddl_must_fail(id integer)",db);var error=await Assert.ThrowsAsync<PostgresException>(()=>command.ExecuteNonQueryAsync());Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,error.SqlState);
        await using var identity=new NpgsqlCommand("SELECT NOT rolsuper AND NOT rolcreatedb AND NOT rolcreaterole AND current_user<>pg_get_userbyid(d.datdba) FROM pg_roles r CROSS JOIN pg_database d WHERE r.rolname=current_user AND d.datname=current_database()",db);Assert.Equal(true,await identity.ExecuteScalarAsync());
    }
    internal void Start()
    {
        Set("ConnectionStrings__RackClick",RuntimeConnection);Set("PublicOrigin",Origin);Set("MfaKeyStore__Enabled","false");Set("DevelopmentLoopbackHttp","false");
        factory=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>{b.UseEnvironment("Production");b.ConfigureLogging(l=>l.ClearProviders());b.ConfigureTestServices(s=>s.AddSingleton<IMfaKeyProvider>(new Keys(key)));});
        client=factory.CreateClient(new WebApplicationFactoryClientOptions{BaseAddress=new Uri(Origin),HandleCookies=false});
    }
    private void Set(string name,string value){previous.TryAdd(name,Environment.GetEnvironmentVariable(name));Environment.SetEnvironmentVariable(name,value);}
    internal sealed record Auth(string Cookie,string Csrf);
    internal static string Cookie(HttpResponseMessage response,string name)=>response.Headers.GetValues("Set-Cookie").Single(x=>x.StartsWith(name+"=",StringComparison.Ordinal)&&!x.StartsWith(name+"=;",StringComparison.Ordinal)).Split(';')[0];
    internal async Task<Auth> Login(string purpose)
    {
        using var r=await Post("/api/v1/auth/login",new{username=UserName,password=Password});Assert.Equal(HttpStatusCode.Accepted,r.StatusCode);var body=await r.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal(purpose,body.GetProperty("purpose").GetString());Assert.DoesNotContain(r.Headers.GetValues("Set-Cookie"),x=>x.StartsWith("RackClick.Session=",StringComparison.Ordinal));return new(Cookie(r,"RackClick.MfaChallenge"),body.GetProperty("csrf").GetString()!);
    }
    internal async Task<Auth> Enroll()
    {
        var challenge=await Login("enroll");await StartEnrollment(challenge);return await Confirm(challenge);
    }
    internal async Task StartEnrollment(Auth auth)
    {
        using var r=await Post("/api/v1/auth/mfa/enroll/start",new{},auth);Assert.Equal(HttpStatusCode.OK,r.StatusCode);var body=await r.Content.ReadFromJsonAsync<JsonElement>();Secret=Base32Encoding.ToBytes(body.GetProperty("secret").GetString()!);
    }
    internal string Code(bool next=false)=>MfaTotp.Compute(Secret,DateTimeOffset.UtcNow.AddSeconds(next?MfaTotp.StepSeconds:0));
    internal async Task<Auth> Confirm(Auth auth)
    {
        using var r=await Post("/api/v1/auth/mfa/enroll/confirm",new{code=Code()},auth);Assert.Equal(HttpStatusCode.OK,r.StatusCode);return await Session(r);
    }
    internal static async Task<Auth> Session(HttpResponseMessage response){var body=await response.Content.ReadFromJsonAsync<JsonElement>();return new(Cookie(response,"RackClick.Session"),body.GetProperty("csrf").GetString()!);}
    internal Task<HttpResponseMessage> Post(string path,object body,Auth? auth=null,string? origin=null,long? revision=null)
    {
        var request=new HttpRequestMessage(HttpMethod.Post,path){Content=JsonContent.Create(body)};request.Headers.Add("Origin",origin??Origin);
        if(auth is not null){request.Headers.Add("Cookie",auth.Cookie);request.Headers.Add("X-RackClick-CSRF",auth.Csrf);request.Headers.Add("X-RackClick-Actor",Subject.ToString());}
        if(revision.HasValue){request.Headers.Add("If-Match","\""+revision.Value+"\"");request.Headers.Add("Idempotency-Key",Guid.NewGuid().ToString());}
        return client!.SendAsync(request);
    }
    internal Task<HttpResponseMessage> Get(string path,string cookie){var request=new HttpRequestMessage(HttpMethod.Get,path);request.Headers.Add("Cookie",cookie);return client!.SendAsync(request);}
    internal async Task Execute(string sql,params (string,object)[] values){await using var db=await OwnerSource.OpenConnectionAsync();await using var q=new NpgsqlCommand(sql,db);foreach(var (n,v) in values)q.Parameters.AddWithValue(n,v);await q.ExecuteNonQueryAsync();}
    internal async Task<long> Count(string sql,params (string,object)[] values){await using var db=await OwnerSource.OpenConnectionAsync();await using var q=new NpgsqlCommand(sql,db);foreach(var (n,v) in values)q.Parameters.AddWithValue(n,v);return Convert.ToInt64(await q.ExecuteScalarAsync());}
    internal async Task WaitFor(Func<Task<bool>> condition)
    {
        var watch=Stopwatch.StartNew();while(watch.Elapsed<TimeSpan.FromSeconds(10)){if(await condition())return;await Task.Delay(25,TestContext.Current.CancellationToken);}Assert.Fail("Expected laboratory synchronization was not observed.");
    }
    internal async Task Native(string verb,string databaseConnection,params string[] arguments)
    {
        var bin=Environment.GetEnvironmentVariable("RACKCLICK_F1202_PG_BIN");Assert.True(!string.IsNullOrEmpty(bin)&&File.Exists(Path.Combine(bin,verb+".exe")),"Explicit frozen PG binaries required.");
        var connection=new NpgsqlConnectionStringBuilder(databaseConnection);var start=new ProcessStartInfo(Path.Combine(bin!,verb+".exe")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var name in start.Environment.Keys.Where(n=>n.StartsWith("PG",StringComparison.OrdinalIgnoreCase)||n.StartsWith("DOTNET_",StringComparison.OrdinalIgnoreCase)||n.StartsWith("CORECLR_",StringComparison.OrdinalIgnoreCase)||n.StartsWith("COR_",StringComparison.OrdinalIgnoreCase)).ToArray())start.Environment.Remove(name);
        start.Environment["PGHOST"]=connection.Host;start.Environment["PGPORT"]=connection.Port.ToString();start.Environment["PGUSER"]=connection.Username;start.Environment["PGPASSWORD"]=connection.Password;start.Environment["PGDATABASE"]=connection.Database;
        foreach(var argument in arguments)start.ArgumentList.Add(argument);
        using var process=Process.Start(start)!;var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();await process.WaitForExitAsync(TestContext.Current.CancellationToken);await stdout;var diagnostic=await stderr;
        var output=Environment.GetEnvironmentVariable("RACKCLICK_F1202_OUTPUT");if(!string.IsNullOrWhiteSpace(output)&&Directory.Exists(output))await File.WriteAllTextAsync(Path.Combine(output,verb+"-"+Guid.NewGuid().ToString("N")+".private.log"),diagnostic);
        Assert.True(process.ExitCode==0,"Native PostgreSQL operation failed; no credentials or diagnostic body are emitted.");
    }
    public async ValueTask DisposeAsync()
    {
        try{client?.Dispose();if(factory is not null)await factory.DisposeAsync();}
        finally
        {
            foreach(var (n,v) in previous)Environment.SetEnvironmentVariable(n,v);
            if(OwnerSource is not null)await OwnerSource.DisposeAsync();CryptographicOperations.ZeroMemory(key);CryptographicOperations.ZeroMemory(Secret);
            await using var db=new NpgsqlConnection(admin);await db.OpenAsync();
            foreach(var sql in new[]{$"DROP DATABASE IF EXISTS {Database} WITH (FORCE)",$"DROP ROLE IF EXISTS {Runtime}",$"DROP ROLE IF EXISTS {Owner}"}){await using var q=new NpgsqlCommand(sql,db);await q.ExecuteNonQueryAsync();}
        }
    }
    private sealed class Keys(byte[] key):IMfaKeyProvider{public byte[] GetKey(int version)=>(byte[])key.Clone();public (int Version,byte[] Key)GetActiveKey()=>(1,(byte[])key.Clone());}
}
