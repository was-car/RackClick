#requires -Version 5.1
param([Parameter(Mandatory)][string]$Launcher)
$ErrorActionPreference='Stop'
. $Launcher
$results=New-Object 'Collections.Generic.List[object]'
function Test-HostResult([string]$Name,[string]$Expected) {
    try { Assert-OnlineHost; $actual='accepted' }
    catch { $actual=Get-OnlineErrorCode $_ }
    $results.Add([pscustomobject]@{name=$Name;expected=$Expected;actual=$actual;pass=($actual -ceq $Expected)})
}

# On the development station this calls the unmodified Windows CIM cmdlets.
$realOs=Get-CimInstance Win32_OperatingSystem
if ($realOs.Caption -notmatch 'Windows 11' -or $realOs.ProductType -ne 1) {throw 'real_windows11_workstation_required_for_this_trial'}
Test-HostResult 'real-windows11-host-check' 'accepted'

function Test-CimCase($Name,$Product,$Role,$Joined,$Build,$Version,$Cpu,$Expected) {
    function Get-CimInstance([string]$ClassName,[string]$ErrorAction) {
        switch ($ClassName) {
            Win32_OperatingSystem { [pscustomobject]@{ProductType=$Product;Version=$Version;BuildNumber=$Build;OSArchitecture='64-bit'} }
            Win32_ComputerSystem { [pscustomobject]@{DomainRole=$Role;PartOfDomain=$Joined} }
            Win32_Processor { foreach ($arch in @($Cpu)){[pscustomobject]@{Architecture=$arch}} }
            default { throw 'unsupported_fixture_query' }
        }
    }
    Test-HostResult $Name $Expected
}
Test-CimCase 'standalone-11' 1 0 $false '26100' '10.0.26100' 9 'accepted'
Test-CimCase 'member-11' 1 1 $true '26200' '10.0.26200' 9 'accepted'
Test-CimCase 'standalone-server-2025' 3 2 $false '26100' '10.0.26100' 9 'accepted'
Test-CimCase 'member-server-2025' 3 3 $true '26100' '10.0.26100' @(9,9) 'accepted'
Test-CimCase 'win10' 1 0 $false '19045' '10.0.19045' 9 'host_not_supported'
Test-CimCase 'server-2022' 3 2 $false '20348' '10.0.20348' 9 'host_not_supported'
Test-CimCase 'future-untested' 1 0 $false '31000' '10.0.31000' 9 'host_not_supported'
Test-CimCase 'unexpected-major' 1 0 $false '26100' '12.0.26100' 9 'host_not_supported'
Test-CimCase 'inconsistent-build' 3 2 $false '26100' '10.0.26200' 9 'host_not_supported'
Test-CimCase 'inconsistent-domain' 1 1 $false '26100' '10.0.26100' 9 'host_not_supported'
Test-CimCase 'arm64' 1 0 $false '26100' '10.0.26100' 12 'host_not_supported'
Test-CimCase 'arm64-server' 3 2 $false '26100' '10.0.26100' 12 'host_not_supported'
Test-CimCase 'unknown-processor' 3 2 $false '26100' '10.0.26100' $null 'host_not_supported'
Test-CimCase 'mixed-processor-data' 1 0 $false '26100' '10.0.26100' @(9,12) 'host_not_supported'
Test-CimCase 'primary-dc' 2 5 $true '26100' '10.0.26100' 9 'setup_domain_controller_not_supported'
Test-CimCase 'backup-dc' 2 4 $true '26100' '10.0.26100' 9 'setup_domain_controller_not_supported'
Test-CimCase 'dc-indicator-contradiction' 1 5 $true '26100' '10.0.26100' 9 'setup_domain_controller_not_supported'
Test-CimCase 'missing-role' 1 $null $false '26100' '10.0.26100' 9 'host_not_supported'
Test-CimCase 'missing-join' 3 2 $null '26100' '10.0.26100' 9 'host_not_supported'
Test-CimCase 'bad-version' 1 0 $false '26100' 'not-a-version' 9 'host_not_supported'
$failed=@($results|Where-Object {-not $_.pass}).Count
[pscustomobject]@{total=$results.Count;failed=$failed;cases=$results.ToArray()}|ConvertTo-Json -Depth 4
if ($failed) {exit 1}
