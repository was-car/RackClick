#requires -Version 5.1
# File/failure behavior on isolated non-key bytes. No live endpoint or real private key is used.
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\..\windows\tls-lab\RackClick.LabCertificates.ps1')
$tempBase=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')
$folder=Join-Path $tempBase ('RackClick-dashboard-byte-change-'+[guid]::NewGuid().ToString('N'))
if ([IO.Directory]::Exists($folder)) { throw 'fixture_exists' }
$null=[IO.Directory]::CreateDirectory($folder)
$ctx=@{work=$folder;pki=$folder;config=Join-Path $folder 'appsettings.json'}
$original=[pscustomobject]@{Path=(Join-Path $folder 'initial.pfx');Password='synthetic'}
$cfg=[pscustomobject]@{Kestrel=[pscustomobject]@{Endpoints=[pscustomobject]@{Lab=[pscustomobject]@{Certificate=$original}}}}
$pinA='1'*64; $pinB='2'*64
$synthetic=[byte[]](17,19,23,29)
$fakePassword=[Net.NetworkCredential]::new('','synthetic').SecurePassword
$failure=@{health=$false}
$checks=[Collections.Generic.List[string]]::new()
function Check([string]$Name,[bool]$Value) {
    if (-not $Value) { throw ('failed_'+$Name) }
    $checks.Add($Name)
}
function Read-LabEndpointConfig($Context) { $cfg }
function Get-LabReferencePreview($Context,$Reference) {
    $pin=if ($Reference.Path -eq $original.Path) {$pinA} else {$pinB}
    [pscustomobject]@{sha256=$pin}
}
function Get-LabTlsPreview($Context,[string]$Pfx,[Security.SecureString]$Password,[hashtable]$Options) {
    if (-not [Linq.Enumerable]::SequenceEqual([byte[]]$Options.PfxBytes,$synthetic)) { throw 'pfx_invalid' }
    [pscustomobject]@{sha256=$pinB;expiresUtc='2027-01-15T12:00:00Z'}
}
function Set-LabEndpointCertificate($Context,$Reference) { $cfg.Kestrel.Endpoints.Lab.Certificate=$Reference }
function Wait-LabTlsReady($Context,[string]$Pin,[int]$Seconds=15) {
    if ($failure.health -and $Pin -ceq $pinB) { throw 'lab_https_unconfirmed' }
    [pscustomobject]@{sha256=$Pin;status='ready';schemaVersion=52}
}
try {
    [IO.File]::WriteAllBytes($original.Path,[byte[]](0,3))
    function Assert-LabTlsPrivate([string]$Path) {
        if ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($Path)) -ine $folder) { throw 'fixture_scope' }
    }
    function AssertFiles([int]$Pfx,[bool]$Pending) {
        Check 'count' (@([IO.Directory]::GetFiles($folder,'*.pfx')).Count -eq $Pfx)
        Check 'pending' ([IO.File]::Exists((Join-Path $folder 'pending.json')) -eq $Pending)
    }
    $lock=[IO.File]::Open((Join-Path $folder 'operator.lock'),'OpenOrCreate','ReadWrite','None')
    try {
        $blocked=$false
        try { $null=Invoke-LabTlsChange $ctx '' $fakePassword $pinB $pinA -PfxBytes $synthetic }
        catch { $blocked=$_.Exception.InnerException -is [IO.IOException] }
        Check 'busy_rejects' $blocked
    } finally { $lock.Dispose() }
    AssertFiles 1 $false
    $red=$false
    try { $null=Invoke-LabTlsChange $ctx '' $fakePassword $pinA $pinA -PfxBytes $synthetic }
    catch { $red=$_.Exception.Message -ceq 'lab_selection_changed' }
    Check 'changed_candidate_rejected' $red
    AssertFiles 1 $false
    $failure.health=$true
    $recovered=$false
    try { $null=Invoke-LabTlsChange $ctx '' $fakePassword $pinB $pinA -PfxBytes $synthetic }
    catch { $recovered=$_.Exception.Message -ceq 'lab_change_failed_restored' }
    Check 'failed_readiness_restored' ($recovered -and $cfg.Kestrel.Endpoints.Lab.Certificate.Path -eq $original.Path)
    AssertFiles 1 $false
    $failure.health=$false
    $ok=Invoke-LabTlsChange $ctx '' $fakePassword $pinB $pinA -PfxBytes $synthetic
    $active=$cfg.Kestrel.Endpoints.Lab.Certificate.Path
    Check 'verified_candidate' ($ok.sha256 -ceq $pinB -and $ok.expiresUtc -ceq '2027-01-15T12:00:00Z')
    Check 'received_bytes_persisted' ([Convert]::ToBase64String([IO.File]::ReadAllBytes($active)) -ceq [Convert]::ToBase64String($synthetic))
    AssertFiles 2 $false
    $stale=$false
    try { $null=Invoke-LabTlsChange $ctx '' $fakePassword $pinB $pinA -PfxBytes $synthetic }
    catch { $stale=$_.Exception.Message -ceq 'lab_selection_changed' }
    Check 'replay_preserves_active' ($stale -and $cfg.Kestrel.Endpoints.Lab.Certificate.Path -eq $active)
    $restored=Invoke-LabTlsRestore $ctx $pinA
    Check 'explicit_recovery' ($restored.sha256 -ceq $pinA)
    AssertFiles 1 $false
    [pscustomobject]@{passed=$checks.Count;scope='synthetic_file_state';result='pass'} | ConvertTo-Json -Compress
} finally {
    $fakePassword.Dispose()
    $resolved=[IO.Path]::GetFullPath($folder)
    if ([IO.Path]::GetDirectoryName($resolved) -ine $tempBase -or
        [IO.Path]::GetFileName($resolved) -cnotmatch '^RackClick-dashboard-byte-change-[a-f0-9]{32}$') { throw 'fixture_scope' }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
