using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using RackClick.Server;

// Personal HTTPS test host. The server project and its production identity never reference this file.
internal static class CertificateLab
{
    private const string Origin = "https://127.0.0.1:43872";
    private static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RackClick", "EnsayoHTTPS");
    private static readonly string Instances = Path.Combine(Root, "security-instances");
    private static readonly string IdentityFile = Path.Combine(Root, "mfa-installation.txt");

    // The operator owns this personal fixture. The second principal granted read access is SYSTEM.
    // This verifies the actual Windows provider and TOTP with persistent material, not service/owner separation.
    private sealed class LabIdentity : IMfaHostIdentity
    {
        public SecurityIdentifier ReaderSid => new(WellKnownSidType.LocalSystemSid, null);
        public IReadOnlyCollection<SecurityIdentifier> TrustedPrincipals { get; } =
            [WindowsIdentity.GetCurrent().User!, new(WellKnownSidType.BuiltinAdministratorsSid, null)];
        public string Description => "laboratorio-local-certificados";
    }

    internal static async Task<int> Main(string[] args)
    {
        try
        {
            RequirePrivateRoot();
            var identity = new LabIdentity();
            if (args is ["init"])
            {
                var installation = Guid.NewGuid();
                using (var stream = new FileStream(IdentityFile, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream)) writer.WriteLine(installation.ToString("D"));
                WindowsMfaKeyStoreWriter.CreateInitialStore(Instances, installation, identity.ReaderSid, identity.TrustedPrincipals);
                Console.WriteLine("lab_mfa_store_created");
                return 0;
            }
            if (args.Length != 1 || args[0] != "serve") return 2;
            RequireHostBinding();
            var installationId = Guid.ParseExact(File.ReadAllText(IdentityFile).Trim(), "D");
            Environment.SetEnvironmentVariable("MfaKeyStore__Enabled", "true");
            Environment.SetEnvironmentVariable("MfaKeyStore__InstancesRoot", Instances);
            Environment.SetEnvironmentVariable("MfaKeyStore__InstallationId", installationId.ToString("D"));
            Environment.SetEnvironmentVariable("ASPNETCORE_TEST_CONTENTROOT_RACKCLICK_SERVER", Path.Combine(Root, "host"));
            await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment(Environments.Production);
                builder.ConfigureTestServices(services => services.AddSingleton<IMfaHostIdentity>(identity));
            });
            // Endpoints and the reloadable certificate come from the lab's own appsettings.json.
            factory.UseKestrel(_ => { });
            factory.StartServer();
            var listeners = factory.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses;
            if (listeners == null || listeners.Count != 1 || listeners.Single() != Origin)
                throw new InvalidOperationException("lab_listener_invalid");
            await Task.Delay(Timeout.InfiniteTimeSpan, factory.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping);
            return 0;
        }
        catch (OperationCanceledException) { return 0; }
        catch (Exception ex)
        {
            Console.Error.WriteLine("lab_mfa_host_failed " + ex.GetType().Name);
            return 1;
        }
    }

    private static void RequirePrivateRoot()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var root = new DirectoryInfo(Root);
        for (var directory = root; directory != null; directory = directory.Parent)
            if ((directory.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("lab_reparse");
        var acl = root.GetAccessControl();
        var allowed = new HashSet<string> { WindowsIdentity.GetCurrent().User!.Value, "S-1-5-18", "S-1-5-32-544" };
        if (acl.GetOwner(typeof(SecurityIdentifier)) is not SecurityIdentifier owner || !allowed.Contains(owner.Value)
            || new RawSecurityDescriptor(acl.GetSecurityDescriptorBinaryForm(), 0).DiscretionaryAcl == null
            || acl.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
                .Any(rule => rule.AccessControlType == AccessControlType.Allow && !allowed.Contains(rule.IdentityReference.Value)))
            throw new UnauthorizedAccessException("lab_private_acl_required");
    }

    private static void RequireHostBinding()
    {
        var host = Path.Combine(Root, "host");
        if (!string.Equals(Environment.CurrentDirectory, host, StringComparison.OrdinalIgnoreCase)
            || Environment.GetEnvironmentVariable("PublicOrigin") != Origin)
            throw new InvalidOperationException("lab_origin_invalid");
        using var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(host, "appsettings.json")));
        var endpoints = settings.RootElement.GetProperty("Kestrel").GetProperty("Endpoints").EnumerateObject().ToArray();
        if (endpoints.Length != 1 || endpoints[0].Name != "Lab" || endpoints[0].Value.GetProperty("Url").GetString() != Origin)
            throw new InvalidOperationException("lab_endpoint_invalid");
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ConnectionStrings__RackClick"));
        using var cluster = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "cluster.private.json")));
        var database = cluster.RootElement.GetProperty("database");
        if (connection.Host != "127.0.0.1" || connection.Port != cluster.RootElement.GetProperty("port").GetInt32()
            || connection.Database != database.GetProperty("name").GetString() || connection.Username != database.GetProperty("runtime").GetString())
            throw new InvalidOperationException("lab_database_invalid");
    }

}
