#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..'))
$worker = Join-Path $root 'tools\windows\server-install\Test-RackClickServiceFileAccess.ps1'
$broker = [IO.File]::ReadAllText((Join-Path $root 'tools\windows\server-install\Install-RackClickServer.ps1'))
if (-not [IO.File]::Exists($worker)) { throw 'worker_missing' }
$tokens=$null; $errors=$null
$ast=[Management.Automation.Language.Parser]::ParseFile($worker,[ref]$tokens,[ref]$errors)
if ($errors.Count -ne 0) { throw 'syntax_invalid' }
$params = @($ast.ParamBlock.Parameters | ForEach-Object { $_.Name.VariablePath.UserPath })
if (($params -join ',') -cne 'InstallationId,ExpectedSid') { throw 'unsupported_arguments' }
$functions = $ast.FindAll({param($n) $n -is [Management.Automation.Language.FunctionDefinitionAst]},$true)
foreach ($f in $functions) { . ([scriptblock]::Create($f.Extent.Text)) }
$id=[guid]::NewGuid().ToString()
$targets=Get-ServiceAccessTargets $id
if (($targets.Keys -join ',') -cne 'service_code,runtime_code,data,tls_pfx,tls_passfile') { throw 'wrong_targets' }
if (@($targets.Values | Where-Object { -not $_.Contains($id) }).Count) { throw 'instance_not_bound' }
$file=Join-Path $env:TEMP ('rackclick-file-access-'+$id)
$dataFile=$file+'.data'
$bytes=[byte[]](9,17,99)
try {
    if ((Get-ServiceFileOpenDecision $file Write) -ne 'missing' -or [IO.File]::Exists($file)) { throw 'missing_or_created' }
    [IO.File]::WriteAllBytes($file,$bytes)
    foreach($access in @('Read','Write')) {
        if ((Get-ServiceFileOpenDecision $file $access) -ne 'allowed') { throw 'normal_open' }
    }
    $stream=[IO.File]::Open($file,'Open','Read','None')
    try { if ((Get-ServiceFileOpenDecision $file Read) -ne 'sharing_violation') { throw 'false_denial' } }
    finally { $stream.Dispose() }
    [IO.File]::SetAttributes($file,'ReadOnly')
    if ((Get-ServiceFileOpenDecision $file Write) -ne 'denied_5') { throw 'denied_not_distinguished' }
    if ([Convert]::ToBase64String([IO.File]::ReadAllBytes($file)) -cne [Convert]::ToBase64String($bytes)) { throw 'content_changed' }
    $mapped=[ordered]@{}
    foreach($key in $targets.Keys) { $mapped[$key]=$file }
    $rows=@(Measure-ServiceFileDecisions $mapped)
    if ($rows.Count -ne 10 -or @($rows | Where-Object { -not $_.matched }).Count -ne 1 -or
        ($rows | Where-Object { -not $_.matched }).object -ne 'data') { throw 'wrong_matrix' }
    [IO.File]::WriteAllBytes($dataFile,$bytes)
    $mapped.data=$dataFile
    $rows=@(Measure-ServiceFileDecisions $mapped)
    if ($rows.Count -ne 10 -or @($rows | Where-Object { -not $_.matched }).Count -ne 0) { throw 'valid_matrix_rejected' }
    if ([Convert]::ToBase64String([IO.File]::ReadAllBytes($dataFile)) -cne [Convert]::ToBase64String($bytes)) { throw 'data_changed' }
} finally {
    if ([IO.File]::Exists($file)) { [IO.File]::SetAttributes($file,'Normal'); [IO.File]::Delete($file) }
    if ([IO.File]::Exists($dataFile)) { [IO.File]::Delete($dataFile) }
}
$powershell=Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
$json = & $powershell -NoProfile -File $worker -InstallationId '..\..\bad' -ExpectedSid 'S-1-5-18' | ConvertFrom-Json
if ($LASTEXITCODE -ne 1 -or $json.code -cne 'service_file_access_binding_invalid') { throw 'binding_not_rejected' }
$json = & $powershell -NoProfile -File $worker -InstallationId $id -ExpectedSid 'S-1-5-18' | ConvertFrom-Json
if ($LASTEXITCODE -ne 1 -or $json.code -cne 'service_file_access_identity_invalid') { throw 'identity_not_rejected' }
$seal = $broker.IndexOf('Set-SetupMfaContentAdministrativeRead -InstancePath')
$call = $broker.IndexOf("operators\server-install\Test-RackClickServiceFileAccess.ps1")
$gate = $broker.IndexOf("throw 'setup_service_file_access_mismatch'")
$start = $broker.IndexOf('Initialize-SetupMfaStore -InstancePath')
if ($seal -lt 0 -or $call -le $seal -or $gate -le $call -or $start -le $gate) { throw 'broker_order' }
'PASS file_access: worker contract, five bound targets, ten decisions, native handles, unchanged bytes, input rejection, broker gate'
