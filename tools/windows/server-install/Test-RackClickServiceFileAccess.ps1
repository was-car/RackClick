#requires -Version 5.1
[CmdletBinding()]
param([string]$InstallationId, [string]$ExpectedSid)
$ErrorActionPreference = 'Stop'

function Get-ServiceAccessTargets([string]$Id) {
    $instance = "C:\ProgramData\RackClick\Instances\$Id\instance"
    return [ordered]@{
        service_code = "C:\Program Files\RackClick\$Id\service\RackClick.WindowsService.dll"
        runtime_code = "$instance\content\dependencies\dotnet\dotnet.exe"
        data = "$instance\deployment\instance\pgdata\PG_VERSION"
        tls_pfx = "$instance\runtime\server.pfx"
        tls_passfile = "$instance\runtime\tls-password.txt"
    }
}

function Get-ServiceFileOpenDecision([string]$File, [IO.FileAccess]$Access) {
    try {
        $sharing = [IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete
        $stream = [IO.File]::Open($File, [IO.FileMode]::Open, $Access, $sharing)
        $stream.Dispose()
        return 'allowed'
    } catch {
        $errorCause = $_.Exception.GetBaseException()
        $win32 = $errorCause.HResult -band 65535
        if ($errorCause -is [UnauthorizedAccessException] -and $win32 -eq 5) { return 'denied_5' }
        if ($errorCause -is [IO.FileNotFoundException] -or $errorCause -is [IO.DirectoryNotFoundException]) { return 'missing' }
        if ($errorCause -is [IO.IOException] -and $win32 -in @(32,33)) { return 'sharing_violation' }
        return 'other_error'
    }
}

function Measure-ServiceFileDecisions($Targets) {
    foreach ($object in $Targets.Keys) {
        foreach ($right in @('Read','Write')) {
            $expected = if ($right -eq 'Read' -or $object -eq 'data') { 'allowed' } else { 'denied_5' }
            $observed = Get-ServiceFileOpenDecision $Targets[$object] $right
            [pscustomobject]@{
                object=$object; access=$right; expected=$expected; observed=$observed; matched=($expected -ceq $observed)
            }
        }
    }
}

$receipt = [ordered]@{ schemaVersion=1; valid=$false; exitCode=1; code='service_file_access_binding_invalid' }
$id = [guid]::Empty
if ([guid]::TryParseExact($InstallationId,'D',[ref]$id) -and $id -ne [guid]::Empty -and $id.ToString('D') -ceq $InstallationId) {
    $receipt.code = 'service_file_access_identity_invalid'
    try {
        $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
        try {
            $principal = [Security.Principal.WindowsPrincipal]::new($identity)
            if ($ExpectedSid -cmatch '^S-1-5-21-\d+-\d+-\d+-\d+$' -and $identity.User.Value -ceq $ExpectedSid -and
                -not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
                $receipt.code = 'service_file_access_worker_location_invalid'
                if ($PSScriptRoot -ieq "C:\Program Files\RackClick\$InstallationId\operators\server-install") {
                    $receipt.code = 'service_file_access_measurement_failed'
                    $rows = @(Measure-ServiceFileDecisions (Get-ServiceAccessTargets $InstallationId))
                    $receipt.installationId = $InstallationId
                    $receipt.serviceSid = $identity.User.Value
                    $receipt.decisions = $rows
                    $receipt.passed = ($rows.Count -eq 10 -and @($rows | Where-Object { -not $_.matched }).Count -eq 0)
                    $receipt.code = 'service_file_access_measured'
                    $receipt.valid = $true
                    $receipt.exitCode = 0
                }
            }
        } finally { $identity.Dispose() }
    } catch { $receipt.valid=$false; $receipt.exitCode=1 }
}
$receipt | ConvertTo-Json -Depth 4 -Compress
exit $receipt.exitCode
