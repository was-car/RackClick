#requires -Version 5.1
param([string]$ReportPath='')
$ErrorActionPreference='Stop'
$operators=Join-Path $PSScriptRoot '..\..\windows\server-install'
$operator=Join-Path $operators 'Set-RackClickInstanceNetwork.ps1'
. $operator -FunctionsOnly
. (Join-Path $operators 'RackClick.ServerRuntime.ps1')
$findings=New-Object 'Collections.Generic.List[object]'
function Record([string]$Name,[bool]$Passed) {
    $findings.Add([pscustomobject]@{case=$Name;passed=$Passed})
}
$plan=Get-RcNetworkPlan ([guid]::NewGuid().ToString('D')) '192.0.2.41' '192.0.2.0/24' 'rackclick.example.test' 5444 55442
$passwordBytes=[Text.Encoding]::UTF8.GetBytes([guid]::NewGuid().ToString('N')+[guid]::NewGuid().ToString('N'))
$ctx=@{plan=$plan;entries=@(@{key='tls-password';snapshot=@{Bytes=$passwordBytes}})}
try {
    $leaf=New-RcNetworkTls $ctx
    $ctx.receipt=[pscustomobject]@{trustedCaThumbprint=$leaf.rootThumbprint;publicOrigin=$plan.publicOrigin}
    $ctx.profile=[pscustomobject]@{publicOrigin=$plan.publicOrigin;bindAddress=$plan.bindAddress;certificate=[pscustomobject]@{certificateSha256=$leaf.certificateSha256;thumbprint=$leaf.thumbprint;expiresUtc=$leaf.expiresUtc;files=[pscustomobject]$leaf.files}}
    $ctx.firewall=@{local=@($plan.bindAddress);remote=@($plan.allowedSubnet)}
    foreach($pair in @(@('root','RootCA.cer'),@('public','server.cer'),@('pfx','server.pfx'))) {
        $ctx.entries+=@(@{key=$pair[0];snapshot=@{Bytes=$leaf.data[$pair[1]]}})
    }
    # This process trusts only the fresh fixture's public root for the reuse check.
    function Test-RcNetworkRootTrusted($Thumbprint,$RootHash) {
        return $Thumbprint -ceq $leaf.rootThumbprint -and $RootHash -ceq $leaf.files.'RootCA.cer'
    }
    Record 'default_same_origin_is_idempotent' (Test-RcNetworkAlreadyConfigured $ctx)
    Record 'default_valid_existing_leaf_is_reused' ($null -ne (Get-RcNetworkReusableTls $ctx))
    Record 'explicit_renewal_parameter' ((Get-Command $operator).Parameters.ContainsKey('RenewCertificate'))
    $ctx.renewCertificate=$true
    Record 'renewal_same_origin_enters_transaction' (!(Test-RcNetworkAlreadyConfigured $ctx))
    Record 'renewal_requests_fresh_leaf' ($null -eq (Get-RcNetworkReusableTls $ctx))
} finally {
    [Array]::Clear($passwordBytes,0,$passwordBytes.Length)
    if ($leaf) { [Array]::Clear($leaf.data['server.pfx'],0,$leaf.data['server.pfx'].Length) }
}
$result=[ordered]@{passed=@($findings|Where-Object passed).Count;total=$findings.Count;checks=$findings.ToArray()}
$json=$result|ConvertTo-Json -Depth 4
if($ReportPath){[IO.File]::WriteAllText($ReportPath,$json,[Text.UTF8Encoding]::new($false))}
$json
if($result.passed -ne $result.total){exit 1}
