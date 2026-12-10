#requires -Version 5.1
[CmdletBinding()]
param([Parameter(Mandatory)][string]$NodeExe, [string]$ReportPath='')
$ErrorActionPreference='Stop'
$operators=Join-Path $PSScriptRoot '..\..\windows\server-install'
. (Join-Path $operators 'Set-RackClickInstanceNetwork.ps1') -FunctionsOnly
. (Join-Path $operators 'RackClick.ServerRuntime.ps1')
$dnsName='rackclick.example.test'
$checks=[ordered]@{}
$signals=[ordered]@{}
function Expect([string]$Name,[bool]$Condition) {
    $checks[$Name]=$Condition
    if (!$Condition) {throw $Name}
}
function Test-LabHttps([string]$Pfx,[string]$Ca,[string]$Peer,[string]$Case) {
    $line=& $NodeExe (Join-Path $PSScriptRoot 'probe-certificate-lifecycle.mjs') (Join-Path $folder $Pfx) (Join-Path $folder 'password.txt') (Join-Path $folder $Ca) $Peer $Case
    if ($LASTEXITCODE -ne 0) {throw ('https_failed_'+$Case)}
    return ($line | ConvertFrom-Json)
}
function New-TestDatedLeaf([string]$HostName,[string]$PfxPassword,[DateTimeOffset]$End) {
    $now=[DateTimeOffset]::UtcNow
    $key=[Security.Cryptography.RSACng]::new(3072)
    $issuerKey=[Security.Cryptography.RSACng]::new(3072)
    $root=$null; $unsigned=$null; $cert=$null
    try {
        $issuer=[Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=W04 test authority',$issuerKey,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $issuer.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($true,$true,0,$true))
        $issuer.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509KeyUsageExtension]::new(6,$true))
        $root=$issuer.CreateSelfSigned($now.AddDays(-40),$now.AddDays(40))
        $leaf=[Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=W04 dated fixture',$key,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $leaf.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($false,$false,0,$true))
        $usage=[Security.Cryptography.OidCollection]::new()
        $null=$usage.Add([Security.Cryptography.Oid]::new('1.3.6.1.5.5.7.3.1'))
        $leaf.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]::new($usage,$false))
        $san=[Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder]::new()
        $san.AddDnsName($HostName); $leaf.CertificateExtensions.Add($san.Build($false))
        $unsigned=$leaf.Create($root,$now.AddDays(-10),$End,[byte[]]@(1,2,3,4))
        $cert=[Security.Cryptography.X509Certificates.RSACertificateExtensions]::CopyWithPrivateKey($unsigned,$key)
        return @{root=$root.RawData; pfx=$cert.Export('Pfx',$PfxPassword)}
    } finally { foreach ($item in @($cert,$unsigned,$root,$key,$issuerKey)) {if ($item){$item.Dispose()}} }
}
$temp=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')
$folder=Join-Path $temp ('RackClick-W04-TLS-'+[guid]::NewGuid().ToString('N'))
$owned=$false; $secretBytes=$null; $passwordFile=$null; $original=$null; $replacement=$null; $expired=$null
try {
    $null=New-BackupPrivateDirectory $folder; $owned=$true
    Assert-BackupPrivateAcl $folder
    $secretBytes=New-Object byte[] 32
    $rng=[Security.Cryptography.RandomNumberGenerator]::Create()
    try {$rng.GetBytes($secretBytes)} finally {$rng.Dispose()}
    $password=[Convert]::ToBase64String($secretBytes)
    $passwordFile=[Text.Encoding]::UTF8.GetBytes($password)
    $plan=Get-RcNetworkPlan ([guid]::NewGuid().ToString('D')) '192.0.2.41' '192.0.2.0/24' $dnsName 5444 55442
    $ctx=@{plan=$plan;entries=@(@{key='tls-password';snapshot=@{Bytes=$passwordFile}})}
    $original=New-RcNetworkTls $ctx
    $replacement=New-RcNetworkTls $ctx
    $expired=New-TestDatedLeaf $dnsName $password ([DateTimeOffset]::UtcNow.AddDays(-1))
    $lastDay=New-TestDatedLeaf $dnsName $password ([DateTimeOffset]::UtcNow.AddHours(12))
    Initialize-RcNetworkNative
    $live=Join-Path $folder 'live.pfx'
    $ram=@{'password.txt'=$passwordFile;'live.pfx'=$original.data['server.pfx'];'first.cer'=$original.data['RootCA.cer'];'second.cer'=$replacement.data['RootCA.cer'];'expired.cer'=$expired.root;'expired.pfx'=$expired.pfx}
    foreach ($name in $ram.Keys) {
        Write-RcNetworkNewFile (Join-Path $folder $name) $ram[$name]
        Assert-BackupPrivateAcl (Join-Path $folder $name)
    }
    $snapshot=[RackClickNetworkMaintenanceNative]::Snapshot($live)
    $backup=Join-Path $folder 'vault.pfx'
    Write-RcNetworkNewFile $backup $snapshot.Bytes
    Assert-BackupPrivateAcl $backup
    $first=Test-LabHttps 'live.pfx' 'first.cer' $dnsName verified
    Expect 'original_https_identified' ($first.peer -ceq $original.certificateSha256)
    $signals.name=(Test-LabHttps 'live.pfx' 'first.cer' 'other.example.test' wrongName).status
    Expect 'wrong_name_rejected' ($signals.name -ceq 'ERR_TLS_CERT_ALTNAME_INVALID')
    [RackClickNetworkMaintenanceNative]::WriteExisting($live,$replacement.data['server.pfx'])
    $renewed=Test-LabHttps 'live.pfx' 'second.cer' $dnsName verified
    Expect 'renewed_leaf_and_root' ($renewed.peer -ceq $replacement.certificateSha256 -and $renewed.peer -cne $first.peer -and $original.rootThumbprint -cne $replacement.rootThumbprint)
    $signals.oldCa=(Test-LabHttps 'live.pfx' 'first.cer' $dnsName wrongCa).status
    Expect 'old_root_rejects_replacement' ($signals.oldCa -in @('UNABLE_TO_VERIFY_LEAF_SIGNATURE','UNABLE_TO_GET_ISSUER_CERT_LOCALLY'))
    $signals.expired=(Test-LabHttps 'expired.pfx' 'expired.cer' $dnsName expired).status
    Expect 'expired_leaf_rejected_over_https' ($signals.expired -ceq 'CERT_HAS_EXPIRED')
    $flags=[Security.Cryptography.X509Certificates.X509KeyStorageFlags]::EphemeralKeySet
    $cert=[Security.Cryptography.X509Certificates.X509Certificate2]::new($expired.pfx,$password,$flags)
    try {
        $code=''
        try {$null=Assert-ServerCertificate $cert $dnsName} catch {$code=$_.Exception.Message}
        Expect 'expired_leaf_rejected_by_runtime' ($code -ceq 'server_certificate_invalid')
        $maintenance=Assert-ServerCertificate $cert $dnsName -Maintenance
        Expect 'expired_leaf_eligible_for_offline_maintenance' ($maintenance.thumbprint -ceq $cert.Thumbprint)
    } finally {$cert.Dispose()}
    $cert=[Security.Cryptography.X509Certificates.X509Certificate2]::new($lastDay.pfx,$password,$flags)
    try {
        $code=''
        try {$null=Assert-ServerCertificate $cert $dnsName} catch {$code=$_.Exception.Message}
        Expect 'last_day_rejected_by_runtime' ($cert.NotAfter.ToUniversalTime() -gt [datetime]::UtcNow -and $code -ceq 'server_certificate_invalid')
    } finally {$cert.Dispose()}
    $public=[Security.Cryptography.X509Certificates.X509Certificate2]::new($original.data['server.cer'])
    try {
        Expect 'public_leaf_has_no_private_key' (!$public.HasPrivateKey)
    } finally {$public.Dispose()}
    $copy=[RackClickNetworkMaintenanceNative]::Snapshot($backup)
    Expect 'private_snapshot_matches_original_manifest' ((Get-RcNetworkHash $copy.Bytes) -ceq $original.files.'server.pfx')
    Expect 'different_pfx_rejected_by_original_pin' ((Get-RcNetworkHash $replacement.data['server.pfx']) -cne $original.files.'server.pfx')
    $rejected=$false
    try {$invalid=[Security.Cryptography.X509Certificates.X509Certificate2]::new($copy.Bytes,[guid]::NewGuid().ToString('N'),$flags); $invalid.Dispose()}
    catch {$rejected=($_.Exception.GetBaseException() -is [Security.Cryptography.CryptographicException])}
    Expect 'wrong_password_rejected' $rejected
    [RackClickNetworkMaintenanceNative]::WriteExisting($live,$copy.Bytes)
    $recovered=Test-LabHttps 'live.pfx' 'first.cer' $dnsName verified
    Expect 'recovered_private_key_serves_original_leaf' ($recovered.peer -ceq $first.peer)
    $restored=[RackClickNetworkMaintenanceNative]::Snapshot($live)
    Expect 'recovered_bytes_and_acl_exact' ((Get-RcNetworkHash $restored.Bytes) -ceq $original.files.'server.pfx' -and $restored.Sddl -ceq $snapshot.Sddl)
} finally {
    # Each file originated in this exclusive private fixture. An unrelated file stops cleanup.
    if ($owned -and [IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($folder)) -ieq $temp) {
        foreach($name in @('password.txt','live.pfx','first.cer','second.cer','expired.cer','expired.pfx','vault.pfx')) {
            [IO.File]::Delete((Join-Path $folder $name))
        }
        [IO.Directory]::Delete($folder,$false)
    }
    foreach ($bytes in @($secretBytes,$passwordFile)) {if ($null -ne $bytes){[Array]::Clear($bytes,0,$bytes.Length)}}
    $password=$null
}
$result=[ordered]@{success=$true; checks=$checks; verifiedHttpsRequests=3; rejectedHttpsRequests=3; diagnostics=$signals; temporaryFolderRemoved=!(Test-Path -LiteralPath $folder); windowsRootStoreChanged=$false}
$json=$result|ConvertTo-Json -Depth 4
if($ReportPath){[IO.File]::WriteAllText($ReportPath,$json,[Text.UTF8Encoding]::new($false))}
$json
