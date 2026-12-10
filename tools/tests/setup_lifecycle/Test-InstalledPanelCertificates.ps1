#requires -Version 5.1
$ErrorActionPreference='Stop'
if ($PSVersionTable.PSEdition -cne 'Desktop') {throw 'winps_required'}
. (Join-Path $PSScriptRoot '..\..\windows\server-install\Show-RackClickInstalledServer.ps1') -FunctionsOnly
$checks=New-Object 'Collections.Generic.List[string]'
function Check([string]$Name,[bool]$Passed) {
    if (-not $Passed) {throw "Failed: $Name"}
    $checks.Add($Name)
}
function Reject([string]$Name,[scriptblock]$Action) {
    $rejected=$false
    try {& $Action | Out-Null} catch {$rejected=$true}
    Check $Name $rejected
}
function Digest([byte[]]$Bytes) {
    $hash=[Security.Cryptography.SHA256]::Create()
    try {return [BitConverter]::ToString($hash.ComputeHash($Bytes)).Replace('-','').ToLowerInvariant()}
    finally {$hash.Dispose()}
}
function Pin-Profile {
    $fixtureFiles['runtime/server-profile.json']=[Text.Encoding]::UTF8.GetBytes(($fixtureProfile|ConvertTo-Json -Depth 6 -Compress))
    $fixtureReceipt.manifestSha256=Digest $fixtureFiles['runtime/server-profile.json']
}
# The receipt, SCM and protected input reader are replaced by one synthetic instance.
# Exercise the real path allowlist, certificate decoding, binding and file output.
function Read-InstalledServerReceipt([string]$Path) {
    if ($Path -cne $fixtureReceipt.managementPath) {throw 'other_instance'}
    return $fixtureReceipt
}
function Read-SetupPreparedFile([string]$InstancePath,[string]$RelativePath,[string]$ServiceSid) {
    Assert-SetupPreparedRelativePath $RelativePath
    if ($InstancePath -cne $fixtureReceipt.instancePath -or $ServiceSid -cne $fixtureReceipt.serviceSid -or
        -not $fixtureFiles.ContainsKey($RelativePath)) {throw 'unexpected_file_or_identity'}
    return ,$fixtureFiles[$RelativePath]
}
function Inspect([datetime]$When=[datetime]::UtcNow) {
    Get-InstalledCertificateInfo -ManagementPath $fixtureReceipt.managementPath -ObservedUtc $When
}
$tempRoot=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')
$work=Join-Path $tempRoot ('rackclick-public-ca-'+[guid]::NewGuid().ToString('N'))
$null=[IO.Directory]::CreateDirectory($work)
$leaf=$null; $ca=$null; $otherCa=$null; $caKey=$null; $leafKey=$null; $otherCaKey=$null
try {
    $now=[DateTimeOffset]::UtcNow
    $caKey=[Security.Cryptography.RSACng]::new(2048)
    $otherCaKey=[Security.Cryptography.RSACng]::new(2048)
    $leafKey=[Security.Cryptography.RSACng]::new(2048)
    foreach ($key in @($caKey,$otherCaKey)) {
        $req=[Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=Fixture CA',$key,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $req.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($true,$false,0,$true))
        $req.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509KeyUsageExtension]::new([Security.Cryptography.X509Certificates.X509KeyUsageFlags]::KeyCertSign,$true))
        if ($key -eq $caKey) {$ca=$req.CreateSelfSigned($now.AddDays(-2),$now.AddDays(10))}
        else {$otherCa=$req.CreateSelfSigned($now.AddDays(-2),$now.AddDays(10))}
    }
    $req=[Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=panel.example.test',$leafKey,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
    $req.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($false,$false,0,$true))
    $leaf=$req.Create($ca,$now.AddDays(-1),$now.AddDays(5),[byte[]](3,1,4,1))
    $leafHash=Digest $leaf.RawData
    $caHash=Digest $ca.RawData
    $fixtureReceipt=@{managementPath=(Join-Path $work 'management');instancePath=(Join-Path $work 'instance')
        serviceSid='S-1-5-21-555-555-555-1001';installationId=[guid]::NewGuid().ToString('D');publicOrigin='https://panel.example.test:5443'
        trustedCaThumbprint=$ca.Thumbprint}
    $fixtureProfile=@{schemaVersion=2;profileKind='RackClickProductionServer';publicOrigin=$fixtureReceipt.publicOrigin;installationPath=$fixtureReceipt.instancePath
        expectedWindowsSid=$fixtureReceipt.serviceSid;runtimeRoot=(Join-Path $fixtureReceipt.instancePath 'runtime')
        certificate=@{thumbprint=$leaf.Thumbprint;expiresUtc=$leaf.NotAfter.ToUniversalTime().ToString('o');certificateSha256=$leafHash
            files=@{'RootCA.cer'=$caHash;'server.cer'=$leafHash}}}
    $fixtureFiles=@{'runtime/RootCA.cer'=$ca.RawData;'runtime/server.cer'=$leaf.RawData}
    Pin-Profile
    $info=Inspect
    Check 'bound identities and public SHA-256 fingerprints' ($info.publicOrigin -ceq $fixtureReceipt.publicOrigin -and $info.installationId -ceq $fixtureReceipt.installationId -and
        $info.server.sha256 -ceq $leafHash -and $info.ca.sha256 -ceq $caHash -and $info.server.issuer -ceq $ca.Subject -and $info.ca.subject -ceq $ca.Subject)
    $summary=Format-InstalledCertificateInfo $info
    Check 'configured origin, leaf and CA shown to operator' ($summary.Contains($fixtureReceipt.publicOrigin) -and $summary.Contains($leafHash) -and $summary.Contains($caHash))
    $sampleExpiry='2030-07-01T10:00:00Z'
    $previewSummary=Format-InstalledImportPreview @{ok=$true;code='preview_ok';sha256=$leafHash;expiresUtc=$sampleExpiry}
    Check 'preview fingerprint and expiry stay beside their labels' ($previewSummary.Contains('SHA-256: '+$leafHash) -and $previewSummary.Contains('UTC: '+$sampleExpiry))
    $previewFailure=Format-InstalledImportPreview @{ok=$false;code='pfx_invalid';password='test-private-marker';message='test-private-marker'}
    Check 'preview errors only show operator-safe text' (-not $previewFailure.Contains('test-private-marker') -and $previewFailure.Contains('archivo'))
    foreach ($privateName in @('runtime/tls-password.txt','runtime/server.pfx')) {
        Reject ('protected reader forbids '+$privateName) {Assert-SetupPreparedRelativePath $privateName}
    }
    Check 'both validity intervals' ($info.server.status -ceq 'current' -and $info.ca.status -ceq 'current' -and
        $info.server.notBeforeUtc -ceq $leaf.NotBefore.ToUniversalTime().ToString('o') -and $info.ca.notAfterUtc -ceq $ca.NotAfter.ToUniversalTime().ToString('o'))
    $old=Inspect $now.AddDays(7).UtcDateTime
    Check 'expired leaf, still current CA' ($old.server.status -ceq 'expired' -and $old.ca.status -ceq 'current')
    Check 'future certificate' ((Inspect $now.AddDays(-5).UtcDateTime).ca.status -ceq 'future')
    Check 'last 24 hours of server certificate' ((Inspect $now.AddHours(110).UtcDateTime).server.status -ceq 'last_day')
    $file=Join-Path $work 'export.cer'
    $watch=[IO.FileSystemWatcher]::new($work)
    $eventId='rackclick-ca-export-'+[guid]::NewGuid().ToString('N')
    try {
        Register-ObjectEvent -InputObject $watch -EventName Created -SourceIdentifier $eventId
        $watch.EnableRaisingEvents=$true
        $confirmed=Export-InstalledPublicCa $fixtureReceipt.managementPath $file $caHash
        $created=Wait-Event -SourceIdentifier $eventId -Timeout 3
        Check 'only the selected file is created' ($null -ne $created -and $created.SourceEventArgs.FullPath -ceq $file)
        Check 'export reports verified SHA-256' ($confirmed -ceq $caHash)
    } finally {
        Unregister-Event -SourceIdentifier $eventId; Remove-Event -SourceIdentifier $eventId -ErrorAction SilentlyContinue
        $watch.Dispose()
    }
    $written=[IO.File]::ReadAllBytes($file)
    Check 'export is exactly the public CA DER' ([Convert]::ToBase64String($written) -ceq [Convert]::ToBase64String($ca.RawData))
    [IO.File]::WriteAllText($file,'existing')
    Reject 'refuse overwrite' {Export-InstalledPublicCa $fixtureReceipt.managementPath $file $caHash}
    Check 'preserve existing file' ([IO.File]::ReadAllText($file) -ceq 'existing')
    & {
        # Simulate a mismatch between the previously pinned bytes and the output.
        function Get-InstalledCertificateInfo {return @{ca=@{sha256=$caHash};caDer=[byte[]](3,5,7)}}
        $unconfirmed=Join-Path $work 'unconfirmed.cer'
        $code=''
        try {Export-InstalledPublicCa $fixtureReceipt.managementPath $unconfirmed $caHash | Out-Null}
        catch {$code=$_.Exception.Message}
        Check 'readback mismatch reports unconfirmed file' ($code -ceq 'installed_certificate_write_unconfirmed')
        Check 'unconfirmed output is preserved' ([BitConverter]::ToString([IO.File]::ReadAllBytes($unconfirmed)) -ceq '03-05-07')
        Reject 'retry preserves unconfirmed file' {Export-InstalledPublicCa $fixtureReceipt.managementPath $unconfirmed $caHash}
    }
    $newFile=Join-Path $work 'new.cer'
    Reject 'refuse changed CA after dialog opened' {Export-InstalledPublicCa $fixtureReceipt.managementPath $newFile ('0'*64)}
    Reject 'require .cer' {Export-InstalledPublicCa $fixtureReceipt.managementPath (Join-Path $work 'new.pfx') $caHash}
    Reject 'reject alternate data stream' {Export-InstalledPublicCa $fixtureReceipt.managementPath ($file+':other.cer') $caHash}
    $fixtureReceipt.manifestSha256='0'*64
    Reject 'manifest does not match receipt' {Inspect}
    Pin-Profile
    $fixtureProfile.publicOrigin='https://other.example.test:5443'; Pin-Profile
    Reject 'wrong configured origin' {Inspect}
    $fixtureProfile.publicOrigin=$fixtureReceipt.publicOrigin
    $fixtureProfile.certificate.files.'server.cer'='0'*64; Pin-Profile
    Reject 'leaf digest inconsistent' {Inspect}
    $fixtureProfile.certificate.files.'server.cer'=$leafHash
    $fixtureReceipt.trustedCaThumbprint=$leaf.Thumbprint; Pin-Profile
    Reject 'CA does not match receipt' {Inspect}
    $fixtureFiles['runtime/RootCA.cer']=$leaf.RawData
    $fixtureProfile.certificate.files.'RootCA.cer'=$leafHash; Pin-Profile
    Reject 'leaf in place of authority' {Inspect}
    $fixtureFiles['runtime/RootCA.cer']=$otherCa.RawData
    $fixtureProfile.certificate.files.'RootCA.cer'=Digest $otherCa.RawData
    $fixtureReceipt.trustedCaThumbprint=$otherCa.Thumbprint; Pin-Profile
    Reject 'unrelated CA with identical subject' {Inspect}
    $fixtureReceipt.trustedCaThumbprint=$ca.Thumbprint
    foreach ($badDer in @(
        @{name='trailing bytes';data=[byte[]]($ca.RawData + @(0,1,2))},
        @{name='PKCS7 container';data=([Security.Cryptography.X509Certificates.X509Certificate2Collection]::new($ca)).Export('Pkcs7')},
        @{name='PKCS12 container under .cer name';data=$leaf.Export([Security.Cryptography.X509Certificates.X509ContentType]::Pfx)},
        @{name='malformed certificate data';data=[byte[]](1,2,3)}
    )) {
        $fixtureFiles['runtime/RootCA.cer']=$badDer.data
        $fixtureProfile.certificate.files.'RootCA.cer'=Digest $badDer.data; Pin-Profile
        Reject ('reader rejects '+$badDer.name) {Read-InstalledPublicDer $badDer.data}
        Reject ('export rejects '+$badDer.name) {Export-InstalledPublicCa $fixtureReceipt.managementPath $newFile $fixtureProfile.certificate.files.'RootCA.cer'}
    }
    Check 'rejected inputs never create the destination' (-not [IO.File]::Exists($newFile))
    [ordered]@{passed=$checks.Count;checks=$checks.ToArray()} | ConvertTo-Json -Compress
} finally {
    foreach ($resource in @($leaf,$ca,$otherCa,$caKey,$leafKey,$otherCaKey)) {if ($resource) {$resource.Dispose()}}
    if ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($work)) -ceq $tempRoot -and
        [IO.Path]::GetFileName($work) -cmatch '^rackclick-public-ca-[a-f0-9]{32}$') {Remove-Item -LiteralPath $work -Recurse -Force}
}
