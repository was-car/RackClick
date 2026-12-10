#requires -Version 5.1
using namespace System.Security.Cryptography
using namespace System.Security.Cryptography.X509Certificates
param()
$ErrorActionPreference='Stop'
$checks=[Collections.Generic.List[string]]::new()
function Check([string]$Name,[bool]$Condition) {
    if (-not $Condition) { throw ('failed_'+$Name) }
    $checks.Add($Name)
}
$operator=Join-Path $PSScriptRoot '..\..\windows\server-install\RackClick.CertificateImport.ps1'
Check 'preview_entry_available' ([IO.File]::Exists($operator))
. $operator
$dnsName='rackclick.example.test'
$now=[DateTimeOffset]::UtcNow
$folder=Join-Path ([IO.Path]::GetTempPath()) ('RackClick-pfx-preview-'+[guid]::NewGuid().ToString('N'))
$owned=[Collections.Generic.List[IDisposable]]::new()
$passwordText=[guid]::NewGuid().ToString('N')
$secure=ConvertTo-SecureString $passwordText -AsPlainText -Force
$wrong=ConvertTo-SecureString ([guid]::NewGuid().ToString('N')) -AsPlainText -Force
$fixtureEngine=[IntPtr]::Zero
function New-FixtureCert([string]$Name,$Issuer,[bool]$Authority,[int]$Bits=3072,
                         [string]$Eku='1.3.6.1.5.5.7.3.1',[int]$Hours=72,[switch]$NoSan) {
    $key=[RSACng]::new($Bits)
    $owned.Add($key)
    $request=[CertificateRequest]::new(('CN='+$Name),$key,[HashAlgorithmName]::SHA256,[RSASignaturePadding]::Pkcs1)
    $request.CertificateExtensions.Add([X509BasicConstraintsExtension]::new($Authority,$false,0,$true))
    if ($Authority) {
        $request.CertificateExtensions.Add([X509KeyUsageExtension]::new([X509KeyUsageFlags]::KeyCertSign,$true))
    } else {
        $oids=[OidCollection]::new()
        $null=$oids.Add([Oid]::new($Eku))
        $request.CertificateExtensions.Add([X509EnhancedKeyUsageExtension]::new($oids,$false))
        if (-not $NoSan) {
            $san=[SubjectAlternativeNameBuilder]::new()
            $san.AddDnsName($dnsName)
            $san.AddIpAddress([Net.IPAddress]::Parse('192.0.2.12'))
            $request.CertificateExtensions.Add($san.Build())
        }
    }
    if ($null -eq $Issuer) {
        $cert=$request.CreateSelfSigned($now.AddHours(-2),$now.AddHours(168))
    } else {
        $unsigned=$request.Create($Issuer,$now.AddHours(-1),$now.AddHours($Hours),[guid]::NewGuid().ToByteArray())
        $owned.Add($unsigned)
        $cert=[RSACertificateExtensions]::CopyWithPrivateKey($unsigned,$key)
    }
    $owned.Add($cert)
    return $cert
}
function PublicCopy($Certificate) {
    $cert=[X509Certificate2]::new($Certificate.RawData)
    $owned.Add($cert)
    return $cert
}
function Write-Fixture([string]$Name,[array]$Certificates) {
    $bag=[X509Certificate2Collection]::new()
    foreach ($cert in $Certificates) { $null=$bag.Add($cert) }
    $bytes=$bag.Export([X509ContentType]::Pfx,$passwordText)
    $path=Join-Path $folder ($Name+'.pfx')
    try { [IO.File]::WriteAllBytes($path,$bytes) } finally { [Array]::Clear($bytes,0,$bytes.Length) }
    return $path
}
function Preview([string]$Path,[string]$ServerName=$dnsName) {
    Get-RackClickCertificateImportPreview -PfxPath $Path -Password $secure -PublicHost $ServerName
}
function Count-InstalledFixtureCertificates([string[]]$Thumbprints) {
    $count=0
    foreach ($location in @('CurrentUser','LocalMachine')) {
        foreach ($name in @('My','CA','Root')) {
            $store=[X509Store]::new($name,$location)
            $certs=$null
            try {
                $store.Open([OpenFlags]'ReadOnly,OpenExistingOnly')
                $certs=$store.Certificates
                foreach ($cert in $certs) { if ($cert.Thumbprint -in $Thumbprints) { $count++ } }
            } catch [CryptographicException] {
                # Windows can legitimately have no per-user store of this name.
                if ($_.Exception.GetBaseException().HResult -ne -2146885628) { throw }
            } finally { foreach ($cert in $certs) { $cert.Dispose() }; $store.Dispose() }
        }
    }
    return $count
}
try {
    $null=[IO.Directory]::CreateDirectory($folder)
    $root=New-FixtureCert 'preview root' $null $true
    $intermediate=New-FixtureCert 'preview issuer' $root $true -Hours 120
    $leaf=New-FixtureCert $dnsName $intermediate $false
    $rootDer=PublicCopy $root
    $issuerDer=PublicCopy $intermediate
    $pins=@($root.Thumbprint,$intermediate.Thumbprint,$leaf.Thumbprint)
    Check 'fixture_certificates_absent_before' ((Count-InstalledFixtureCertificates $pins) -eq 0)
    $full=Write-Fixture 'chain' @($leaf,$issuerDer,$rootDer)
    $noIssuer=Write-Fixture 'missing-issuer' @($leaf,$rootDer)
    $inputHash=(Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash
    $wrongPassword=Get-RackClickCertificateImportPreview -PfxPath $full -Password $wrong -PublicHost $dnsName
    Check 'wrong_password_sanitized' ($wrongPassword.code -ceq 'pfx_invalid' -and -not $wrongPassword.ok)
    $result=Preview $full
    Check 'real_machine_rejects_bundled_root' (-not $result.ok -and $result.code -ceq 'certificate_chain_invalid' -and 'UntrustedRoot' -in $result.chainStatus)
    Check 'missing_intermediate_cannot_build' ('PartialChain' -in (Preview $noIssuer).chainStatus)
    Check 'wrong_dns_san' ((Preview $full 'other.example.test').code -ceq 'server_certificate_san_mismatch')
    Check 'wrong_ip_san' ((Preview $full '192.0.2.13').code -ceq 'server_certificate_san_mismatch')
    $publicOnly=Write-Fixture 'public-only' @((PublicCopy $leaf),$issuerDer)
    Check 'public_only_pfx' ((Preview $publicOnly).code -ceq 'pfx_private_key_required')
    $ambiguous=Write-Fixture 'extra-key' @($leaf,$intermediate,$rootDer)
    Check 'multiple_private_keys' ((Preview $ambiguous).code -ceq 'pfx_multiple_keys')
    $client=New-FixtureCert $dnsName $intermediate $false -Eku '1.3.6.1.5.5.7.3.2'
    $near=New-FixtureCert $dnsName $intermediate $false -Hours 12
    $weak=New-FixtureCert $dnsName $intermediate $false -Bits 2048
    $cn=New-FixtureCert $dnsName $intermediate $false -NoSan
    foreach ($row in @(
        @{name='client_eku';cert=$client;code='server_certificate_extensions_invalid'},
        @{name='last_day';cert=$near;code='server_certificate_invalid'},
        @{name='small_key';cert=$weak;code='server_certificate_key_invalid'},
        @{name='cn_only';cert=$cn;code='server_certificate_extensions_invalid'},
        @{name='issuer_with_key';cert=$intermediate;code='server_certificate_extensions_invalid'}
    )) {
        Check $row.name ((Preview (Write-Fixture $row.name @($row.cert))).code -ceq $row.code)
    }
    $oversize=Join-Path $folder 'oversize.pfx'
    [IO.File]::WriteAllBytes($oversize,[byte[]]::new(1048577))
    Check 'size_limit' ((Preview $oversize).code -ceq 'pfx_size_invalid')
    Check 'local_path_required' ((Preview '\\example.invalid\share\input.pfx').code -ceq 'pfx_path_invalid')
    Check 'pfx_type_required' ((Preview (Join-Path $folder 'input.txt')).code -ceq 'pfx_path_invalid')

    # WinPS 5.1 has no X509ChainPolicy.CustomTrustStore. This isolated CryptoAPI
    # engine trusts one memory-only public root. The host's stores stay untouched.
    Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
public static class RackClickFixtureTrust {
    [StructLayout(LayoutKind.Sequential)] struct Config {
        public int size; public IntPtr root, trust, other;
        public int count; public IntPtr stores;
        public uint flags, timeout, cache, cycles;
        public IntPtr exclusiveRoot, people; public uint exclusiveFlags;
    }
    [DllImport("crypt32.dll", SetLastError=true)]
    static extern bool CertCreateCertificateChainEngine(ref Config config, out IntPtr engine);
    [DllImport("crypt32.dll")] public static extern void CertFreeCertificateChainEngine(IntPtr engine);
    public static IntPtr Open(IntPtr roots) {
        Config config = new Config();
        config.size = Marshal.SizeOf(typeof(Config)); config.exclusiveRoot = roots;
        IntPtr engine;
        if (!CertCreateCertificateChainEngine(ref config,out engine)) throw new Win32Exception();
        return engine;
    }
}
'@
    $rootPfx=Write-Fixture 'test-public-root' @($rootDer)
    $rootBytes=[IO.File]::ReadAllBytes($rootPfx)
    try { $testRoots=[RackClickCertificatePreviewNative]::OpenEphemeralPfx($rootBytes,$secure) }
    finally { [Array]::Clear($rootBytes,0,$rootBytes.Length) }
    $owned.Add($testRoots)
    $fixtureEngine=[RackClickFixtureTrust]::Open($testRoots.StoreHandle)
    function Get-RackClickPreviewTrust {
        # A fresh duplicate mirrors the ownership contract of the real store.
        [pscustomobject]@{engine=$fixtureEngine;roots=[X509Store]::new($testRoots.StoreHandle)}
    }
    $result=Preview $full ($dnsName.ToUpperInvariant())
    $hash=[SHA256]::Create()
    try { $pin=[BitConverter]::ToString($hash.ComputeHash($leaf.RawData)).Replace('-','').ToLowerInvariant() }
    finally { $hash.Dispose() }
    Check 'matching_dns_and_signed_chain' ($result.ok -and $result.code -ceq 'preview_ok')
    Check 'positive_ip_san' ((Preview $full '192.0.2.12').ok)
    Check 'intermediate_required_under_test_root' (-not (Preview $noIssuer).ok)
    Check 'public_metadata_only' ((($result.PSObject.Properties.Name | Sort-Object) -join ',') -ceq 'chainStatus,code,expiresUtc,ok,revocation,sha256')
    Check 'leaf_metadata' ($result.sha256 -ceq $pin -and $result.expiresUtc -ceq $leaf.NotAfter.ToUniversalTime().ToString('o'))
    Check 'revocation_explicit' ($result.revocation -ceq 'not_checked' -and $result.chainStatus.Count -eq 0)
    Check 'fixture_certificates_absent_after' ((Count-InstalledFixtureCertificates $pins) -eq 0)
    Check 'original_pfx_untouched' ((Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash -ceq $inputHash)
    [pscustomobject]@{passed=$checks.Count;checks=$checks.ToArray();powershell=$PSVersionTable.PSVersion.ToString()} | ConvertTo-Json
} finally {
    if ($fixtureEngine -ne [IntPtr]::Zero) { [RackClickFixtureTrust]::CertFreeCertificateChainEngine($fixtureEngine) }
    foreach ($item in $owned) { $item.Dispose() }
    $secure.Dispose()
    $wrong.Dispose()
    if ([IO.Directory]::Exists($folder)) {
        foreach ($file in [IO.Directory]::GetFiles($folder)) { [IO.File]::Delete($file) }
        [IO.Directory]::Delete($folder)
    }
}
