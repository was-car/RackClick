#requires -Version 5.1
$ErrorActionPreference='Stop'
if($PSVersionTable.PSEdition -ne 'Desktop'){throw 'Windows PowerShell 5.1 required'}
$source=Join-Path $PSScriptRoot '..\..\windows\server-install\Show-RackClickInstalledServer.ps1'
. $source -FunctionsOnly
$tokens=$null; $errors=$null
$ast=[Management.Automation.Language.Parser]::ParseFile((Resolve-Path $source).Path,[ref]$tokens,[ref]$errors)
if($errors.Count){throw 'Panel parse failed'}
function Get-PanelEvent($control,$eventName){
    $node=$ast.Find({param($n) $n -is [Management.Automation.Language.InvokeMemberExpressionAst] -and
        $n.Expression.Extent.Text -ceq $control -and $n.Member.Value -ceq $eventName},$true)
    if(-not $node){throw "Missing panel event $eventName"}
    return $node.Arguments[0].ScriptBlock.GetScriptBlock()
}
$click=Get-PanelEvent '$panelVerify' 'Add_Click'
$tick=Get-PanelEvent '$panelTimer' 'Add_Tick'
$root=Join-Path ([IO.Path]::GetTempPath()) ('rackclick-panel-'+[guid]::NewGuid().ToString('N'))
$operators=Join-Path $root 'operators\server-install'
$null=[IO.Directory]::CreateDirectory($operators)
try {
    $boot=[datetime]::UtcNow.AddHours(-1)
    $fixture=[pscustomobject]@{schemaVersion=1;installationId=[guid]::NewGuid().ToString('D');managementPath=$root;codeRoot=$root
        installedUtc=$boot.AddHours(-2).ToString('o');bootAtInstall=$boot.AddHours(-3).ToString('o')}
    # Only the OS boot, protected receipt and ownership of the synthetic log are substituted.
    function Get-CimInstance {param($ClassName,$ErrorAction) if($ClassName -ne 'Win32_OperatingSystem'){throw 'Unexpected CIM query'}; @{LastBootUpTime=$boot}}
    function Read-InstalledServerReceipt {param($Path) if($Path -cne $root){throw 'Unexpected receipt'}; return $fixture}
    function Assert-SetupManagementAcl {param($Path) if([IO.Path]::GetDirectoryName($Path) -cne $root){throw 'Unexpected output path'}}
    $panelProgress=[pscustomobject]@{Value=0}; $panelStatus=[pscustomobject]@{Text=''}
    $panelVerify=[pscustomobject]@{Enabled=$true}; $panelChoose=[pscustomobject]@{Enabled=$true}
    $panelTimer=New-Object psobject
    $panelTimer|Add-Member ScriptMethod Start {}; $panelTimer|Add-Member ScriptMethod Stop {}
    $child=@'
param([string]$ManagementPath)
$case=Get-Content -Raw -LiteralPath (Join-Path $ManagementPath 'case.json') | ConvertFrom-Json
$case.result.checkedUtc=[datetime]::UtcNow.ToString('o')
$case.result|ConvertTo-Json -Compress
exit $case.nativeExit
'@
    [IO.File]::WriteAllText((Join-Path $operators 'Test-RackClickServerAfterReboot.ps1'),$child)
    $observations=@()
    foreach($case in @(
        @{nativeExit=0;code='postboot_verified';value=100;label='100%*'},
        @{nativeExit=9;code='postboot_verified';value=95;label='*postboot_result_not_confirmed*'},
        @{nativeExit=1;code='postboot_https_health_failed';value=95;label='*postboot_https_health_failed*'}
    )){
        $success=$case.code -ceq 'postboot_verified'
        $result=@{schemaVersion=1;valid=$success;success=$success;exitCode=([int](-not $success));code=$case.code
            rebootVerified=$success;productAdopted=$false;installationId=$fixture.installationId;bootUtc=$boot.ToString('o');checkedUtc=''}
        $inputJson=@{nativeExit=$case.nativeExit;result=$result}|ConvertTo-Json -Depth 4
        [IO.File]::WriteAllText((Join-Path $root 'case.json'),$inputJson)
        $panelState=@{receipt=$fixture;process=$null;exitCode=1;stdout='';verificationStartedUtc=''}
        & $click
        if(-not $panelState.process){throw "Child did not start: $($panelStatus.Text)"}
        $deadline=[datetime]::UtcNow.AddSeconds(20)
        do {Start-Sleep -Milliseconds 50; & $tick} while($panelState.process -and [datetime]::UtcNow -lt $deadline)
        if($panelState.process -or $panelProgress.Value -ne $case.value -or $panelStatus.Text -notlike $case.label -or
            -not $panelVerify.Enabled -or -not $panelChoose.Enabled -or ($panelState.exitCode -eq 0) -ne ($case.value -eq 100)){
            throw "Native exit $($case.nativeExit), expected $($case.value) percent, observed $($panelProgress.Value): $($panelStatus.Text)"
        }
        $observations+=[ordered]@{nativeExit=$case.nativeExit;reportedCode=$case.code;progress=$panelProgress.Value;panelExit=$panelState.exitCode}
    }
    [ordered]@{passed=$observations.Count;cases=$observations}|ConvertTo-Json -Compress -Depth 4
} finally {
    if(([IO.Path]::GetDirectoryName($root)+'\') -ieq ([IO.Path]::GetTempPath().TrimEnd('\')+'\') -and
        [IO.Path]::GetFileName($root) -cmatch '^rackclick-panel-[a-f0-9]{32}$'){
        Remove-Item -LiteralPath $root -Recurse -Force
    }
}
