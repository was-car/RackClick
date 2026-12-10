#requires -Version 5.1
param()
$ErrorActionPreference='Stop'
$operators=Join-Path $PSScriptRoot '..\..\windows\server-install'
. (Join-Path $operators 'RackClick.Setup.Lifecycle.ps1')
$fixture=Join-Path ([IO.Path]::GetTempPath()) ('rackclick-postboot-readiness-'+[guid]::NewGuid().ToString('N'))
$id=[guid]::NewGuid().ToString('D')
$sid='S-1-5-21-1-2-3-1001'
$management=Join-Path $fixture "$id\management"
$verifier=Join-Path $fixture 'Test-RackClickServerAfterReboot.ps1'
$origin='https://postboot.example.invalid:5443'
$boundary='2026-10-19T03:00:00'
$serviceExe='C:\ProgramData\RackClick\Instances\'+$id+'\instance\content\dependencies\dotnet\dotnet.exe'
$serviceDll='C:\Program Files\RackClick\'+$id+'\service\RackClick.WindowsService.dll'
$config='C:\ProgramData\RackClick\Instances\'+$id+'\instance\service-config.json'
$expectedCommand='"'+$serviceExe+'" "'+$serviceDll+'" --config "'+$config+'"'
$stats=@{cases=0;failures=0}

function Assert-SetupAdministrator {}
function Assert-SetupPath {}
function Assert-SetupManagementAcl {}
function Assert-SetupNoReparse {}
function Read-SetupPreparedFile { return ,([byte[]]@(1,2,3)) }
function ConvertTo-SetupArgument($argValue){ return '"'+$argValue+'"' }
function Resolve-SetupAccountSid($Account){ return $Account }
function Write-SetupJson($path,$value){ [IO.File]::WriteAllText($path,($value|ConvertTo-Json)) }
function Get-CimInstance($ClassName,$Filter){
    if ($ClassName -eq 'Win32_OperatingSystem') { return @{LastBootUpTime=[datetime]::Today} }
    if ($ClassName -ne 'Win32_Service') {throw 'fixture_class'}
    $meter.scmReads++
    $state=if ($caseName -eq 'delayed_scm' -and !$meter.attempts) {'Start Pending'} else {'Running'}
    $command=if ($caseName -eq 'service_replaced' -and $meter.attempts) {'foreign'} else {$expectedCommand}
    return @{PathName=$command;State=$state;StartMode='Auto';StartName=$sid}
}
function Get-ScheduledTask {
    return @{Settings=@{Enabled=$true;MultipleInstances=2;StartWhenAvailable=$true;ExecutionTimeLimit='PT30M'}
        Triggers=@(@{CimClass=@{CimClassName='MSFT_TaskDailyTrigger'};Enabled=$true;DaysInterval=1;StartBoundary=$boundary})
        Actions=@(@{Execute='backup';Arguments='fixture'});Principal=@{UserId=$sid;LogonType='Password';RunLevel='Limited'};State='Ready'}
}
function Get-ScheduledTaskInfo { return @{LastRunTime=[datetime]::Today;LastTaskResult=0} }
function Start-Sleep { $meter.sleeps++ }
class PostbootTestHttpResponse : Net.WebResponse { [int]$StatusCode }
function Invoke-RestMethod($Uri,$TimeoutSec,[switch]$UseBasicParsing,$MaximumRedirection) {
    if ($Uri -cne ($origin+'/health/ready') -or !$UseBasicParsing -or $TimeoutSec -le 0 -or $TimeoutSec -gt 10) { throw 'fixture_request' }
    $meter.attempts++
    $webStatus=$null
    switch ($caseName) {
        native_refusal {
            if ($meter.attempts -eq 1) {
                try {
                    $null=Microsoft.PowerShell.Utility\Invoke-RestMethod -Uri "https://127.0.0.1:$($boundSocket.LocalEndPoint.Port)/health/ready" -TimeoutSec 3 -UseBasicParsing -MaximumRedirection 0
                    throw 'fixture_expected_connection_refused'
                } catch [Net.WebException] {
                    $meter.nativeStatus=[string]$_.Exception.Status
                    throw
                }
            }
        }
        delayed_https { if ($meter.attempts -eq 1) {$webStatus='ConnectFailure'} }
        delayed_scm { if ($meter.attempts -eq 1) {$webStatus='Timeout'} }
        refused { $webStatus='ConnectFailure' }
        untrusted { $webStatus='TrustFailure' }
        invalid_tls { $webStatus='SecureChannelFailure' }
        forbidden { $webStatus='ProtocolError'; $statusCode=403 }
        unavailable { if ($meter.attempts -eq 1) {$webStatus='ProtocolError'; $statusCode=503} }
        redirect { if ($MaximumRedirection -ne 0) {return @{status='ready';schemaVersion=48}}; throw 'redirect_blocked' }
    }
    if ($webStatus) {
        $response=$null
        if ($webStatus -eq 'ProtocolError') {$response=[PostbootTestHttpResponse]::new(); $response.StatusCode=$statusCode}
        throw [Net.WebException]::new('synthetic',$null,$webStatus,$response)
    }
    return @{status='ready';schemaVersion=$(if ($caseName -eq 'wrong_schema') {43} else {48})}
}
function Test-Case([string]$caseName,[string]$expectedCode,[int]$minRequests,[int]$maxRequests){
    $meter=@{attempts=0;scmReads=0;sleeps=0}
    $stdout=& $verifier -ManagementPath $management
    $exitCode=$LASTEXITCODE
    $answer=$stdout | ConvertFrom-Json
    $stored=Get-Content -LiteralPath (Join-Path $management 'postboot-verification.json') -Raw | ConvertFrom-Json
    $ok=$expectedCode -eq 'postboot_verified'
    $pass=$answer.code -ceq $expectedCode -and $stored.code -ceq $expectedCode -and $answer.valid -eq $ok -and $answer.rebootVerified -eq $ok -and $exitCode -eq [int](!$ok) -and $meter.attempts -ge $minRequests -and $meter.attempts -le $maxRequests
    if ($ok -and $meter.scmReads -lt 2) {$pass=$false}
    if ($caseName -eq 'native_refusal' -and $meter.nativeStatus -ne 'ConnectFailure') {$pass=$false}
    if ($meter.sleeps -ne $meter.attempts-1) {$pass=$false}
    $stats.cases++
    if (!$pass) {$stats.failures++}
    "$caseName pass=$pass code=$($answer.code) requests=$($meter.attempts) serviceReads=$($meter.scmReads) waits=$($meter.sleeps) native=$($meter.nativeStatus)"
}
$boundSocket=[Net.Sockets.Socket]::new('InterNetwork','Stream','Tcp')
try {
    # Reserve a private loopback port without listening, for a real connection refusal.
    $boundSocket.ExclusiveAddressUse=$true
    $boundSocket.Bind([Net.IPEndPoint]::new([Net.IPAddress]::Loopback,0))
    $null=[IO.Directory]::CreateDirectory($management)
    Copy-Item -LiteralPath (Join-Path $operators 'Test-RackClickServerAfterReboot.ps1') -Destination $verifier
    foreach ($part in @('RackClick.Setup.ps1','RackClick.Setup.Security.ps1','RackClick.Setup.Lifecycle.ps1')) { [IO.File]::WriteAllText((Join-Path $fixture $part),'# dependencies supplied by fixture') }
    $r=@{schemaVersion=1;installationId=$id;managementPath=$management;instancePath=('C:\ProgramData\RackClick\Instances\'+$id+'\instance');codeRoot=('C:\Program Files\RackClick\'+$id)
        serviceName='RackClick';serviceSid=$sid;manifestSha256='039058c6f2c0cb492c533b0a4d14ef77cc0f78abccced5287d84a1a2011cfb81'
        backupTaskName=('RackClick-Backup-'+$id);backupStartBoundary=$boundary;scheduledBackupVerified=$true;backupExecutable='backup';backupArguments='fixture'
        installedUtc='2026-01-01T04:00:00Z';bootAtInstall='2026-01-01T03:00:00Z';publicOrigin=$origin;applicationSchemaVersion=48}
    [IO.File]::WriteAllText((Join-Path $management 'server-installation.json'),($r|ConvertTo-Json))
    Test-Case delayed_https postboot_verified 2 2
    Test-Case native_refusal postboot_verified 2 2
    Test-Case delayed_scm postboot_verified 2 2
    Test-Case unavailable postboot_verified 2 2
    Test-Case direct postboot_verified 1 1
    Test-Case refused postboot_https_health_failed 2 60
    Test-Case untrusted postboot_https_health_failed 1 1
    Test-Case invalid_tls postboot_https_health_failed 1 1
    Test-Case forbidden postboot_https_health_failed 1 1
    Test-Case redirect postboot_https_health_failed 1 1
    Test-Case wrong_schema postboot_application_not_ready 1 1
    Test-Case service_replaced postboot_service_binary_changed 1 1
} finally {
    $boundSocket.Dispose()
    foreach ($name in @('server-installation.json','postboot-verification.json')) {[IO.File]::Delete((Join-Path $management $name))}
    foreach ($name in @('RackClick.Setup.ps1','RackClick.Setup.Security.ps1','RackClick.Setup.Lifecycle.ps1','Test-RackClickServerAfterReboot.ps1')) { [IO.File]::Delete((Join-Path $fixture $name)) }
    [IO.Directory]::Delete($management); [IO.Directory]::Delete((Join-Path $fixture $id)); [IO.Directory]::Delete($fixture)
}
$stats | ConvertTo-Json -Compress
if ($stats.failures) {exit 1}
