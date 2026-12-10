using System.Diagnostics;
using System.Text;
using System.Text.Json;
using RackClick.Domain;

namespace RackClick.Server;

internal interface ICertificateOperator
{
    Task<CertificatePreview> Invoke(CertificateUpload data, bool apply, CancellationToken ct);
}

internal sealed class LabCertificateOperator : ICertificateOperator
{
    private readonly string? script;
    internal bool Available => script is not null && File.Exists(script);

    internal LabCertificateOperator(IConfiguration configuration)
    {
        var path = configuration["CertificateLab:WebOperatorScript"];
        if (OperatingSystem.IsWindows() && configuration.GetValue<bool>("CertificateLab:WebImportEnabled") &&
            !string.IsNullOrEmpty(path) && Path.IsPathFullyQualified(path) &&
            path.Length >= 4 && char.IsAsciiLetter(path[0]) && path[1] == ':' &&
            Path.GetFileName(path).Equals("Invoke-RackClickDashboardCertificate.ps1", StringComparison.OrdinalIgnoreCase))
            script = Path.GetFullPath(path);
    }

    public async Task<CertificatePreview> Invoke(CertificateUpload data, bool apply, CancellationToken ct)
    {
        if (!Available) throw new DomainError(503, "https_certificate_operator_unavailable");
        var utf8 = new UTF8Encoding(false);
        var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true,
            RedirectStandardError = true, StandardInputEncoding = utf8, StandardOutputEncoding = utf8,
            WorkingDirectory = Path.GetDirectoryName(script!)!
        };
        // The child's only user-controlled input is the JSON pipe.
        foreach (var argument in new[] {"-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", script!})
            psi.ArgumentList.Add(argument);
        psi.Environment.Clear();
        foreach (string key in new[] {"SystemRoot","windir","SystemDrive","ComSpec","USERPROFILE","LOCALAPPDATA","APPDATA",
                     "ProgramFiles","ProgramFiles(x86)","ProgramData","TEMP","TMP","USERNAME","USERDOMAIN"})
            if (Environment.GetEnvironmentVariable(key) is { } value) psi.Environment[key] = value;
        psi.Environment["PATH"] = Environment.SystemDirectory;
        psi.Environment["PSModulePath"] = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\Modules");
        using var child = new Process { StartInfo = psi };
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limited.CancelAfter(TimeSpan.FromSeconds(120));
        if (!child.Start()) throw new DomainError(503, "https_certificate_operator_unavailable");
        bool complete = false;
        try
        {
            var output = ReadPublicReply(child.StandardOutput, limited.Token);
            // Discard native errors. They may include paths or secret input.
            var drain = child.StandardError.BaseStream.CopyToAsync(Stream.Null, limited.Token);
            var request = new { operation = apply ? "apply" : "preview", pfxBase64 = data.PfxBase64,
                password = data.Password, expectedActiveSha256 = data.ExpectedActiveSha256?.ToLowerInvariant(),
                expectedCandidateSha256 = data.ExpectedCandidateSha256?.ToLowerInvariant() };
            await JsonSerializer.SerializeAsync(child.StandardInput.BaseStream, request, new JsonSerializerOptions
            {
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
            }, limited.Token);
            child.StandardInput.Close();
            await Task.WhenAll(output, drain, child.WaitForExitAsync(limited.Token));
            complete = true;
            return ParseReply(await output, child.ExitCode, apply, data.ExpectedCandidateSha256);
        }
        finally
        {
            if (!complete && !child.HasExited)
            {
                try { child.Kill(entireProcessTree: true); }
                catch (InvalidOperationException) { }
            }
        }
    }

    private static async Task<string> ReadPublicReply(StreamReader reader, CancellationToken ct)
    {
        char[] chars = new char[16385];
        int read = await reader.ReadBlockAsync(chars.AsMemory(), ct);
        if (read == chars.Length) throw new DomainError(503, "certificate_result_unconfirmed");
        return new string(chars, 0, read);
    }

    internal static CertificatePreview ParseReply(string text, int exit, bool apply, string? expectedCandidate)
    {
        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;
        string? Value(string name) => root.TryGetProperty(name, out var item) && item.ValueKind == JsonValueKind.String
            ? item.GetString() : null;
        string? code = Value("code");
        if (exit != 0 || !root.TryGetProperty("ok", out var success) || success.ValueKind != JsonValueKind.True)
        {
            // Only project-defined diagnostics may leave the server.
            if (code == "lab_operator_busy") code = "certificate_operation_busy";
            if (code == "lab_request_invalid") code = "certificate_upload_invalid";
            if (code is "lab_operator_unavailable" or "lab_not_prepared" or "lab_private_acl_required" or "lab_endpoint_invalid")
                throw new DomainError(503, "https_certificate_operator_unavailable");
            var status = code switch {
                "lab_change_failed_restored" or "lab_recovery_required" or "lab_selection_changed" or
                "lab_certificate_already_active" or "certificate_operation_busy" => 409,
                "pfx_invalid" or "pfx_size_invalid" or "pfx_private_key_required" or "pfx_multiple_keys" or
                "server_certificate_invalid" or "server_certificate_extensions_invalid" or
                "server_certificate_key_invalid" or "server_certificate_san_mismatch" or
                "certificate_chain_invalid" or "certificate_upload_invalid" => 422,
                _ => 503
            };
            throw new DomainError(status, status == 503 ? "certificate_result_unconfirmed" : code!);
        }
        var active = Value("activeSha256");
        var candidate = Value("candidateSha256");
        if (code != (apply ? "https_verified" : "preview_ok") || !CertificateUpload.ValidPin(active) ||
            !CertificateUpload.ValidPin(candidate) || !root.TryGetProperty("expiresUtc", out var expiry) ||
            !expiry.TryGetDateTimeOffset(out var end) || (apply && (!string.Equals(active, expectedCandidate,
                StringComparison.OrdinalIgnoreCase) || !string.Equals(candidate, expectedCandidate, StringComparison.OrdinalIgnoreCase))))
            throw new DomainError(503, "certificate_result_unconfirmed");
        DateTimeOffset? start = root.TryGetProperty("notBeforeUtc", out var before) &&
            before.ValueKind == JsonValueKind.String && before.TryGetDateTimeOffset(out var date) ? date : null;
        return new(active!.ToLowerInvariant(), candidate!.ToLowerInvariant(), end, Value("subject"), Value("issuer"), start);
    }
}
