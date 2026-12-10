#requires -Version 5.1
param([string]$ReportPath='')
$ErrorActionPreference='Stop'
$operators=Join-Path $PSScriptRoot '..\..\windows\server-install'
. (Join-Path $operators 'Set-RackClickInstanceNetwork.ps1') -FunctionsOnly
. (Join-Path $operators 'RackClick.ServerRuntime.ps1')
$findings=New-Object 'Collections.Generic.List[object]'
function Record([string]$Name,[bool]$Passed){$findings.Add([pscustomobject]@{case=$Name;passed=$Passed})}
function AcceptsHost($Certificate,[string]$Target){
    try { $null=Assert-ServerCertificate $Certificate $Target; return $true }
    catch { if($_.Exception.Message -cne 'server_certificate_san_mismatch'){throw}; return $false }
}
$password=[guid]::NewGuid().ToString('N')
$passwordBytes=[Text.Encoding]::UTF8.GetBytes($password)
$historicId='606b8c29-41de-4dc0-b63d-ade836000d9e'
$otherId=[guid]::NewGuid().ToString('D')
$first='192.168.178.141'; $second='192.168.250.78'
try {
    foreach($row in @(
        @{name='historic';id=$historicId;schema=0;ip=$first;other=$second;net='192.168.178.0/24';dual=$true},
        @{name='current_home';id=$otherId;schema=48;ip=$first;other=$second;net='192.168.178.0/24';dual=$false},
        @{name='current_work';id=$otherId;schema=48;ip=$second;other=$first;net='192.168.250.0/24';dual=$false},
        @{name='current_historic_uuid';id=$historicId;schema=48;ip=$first;other=$second;net='192.168.178.0/24';dual=$false},
        @{name='unrelated_legacy_uuid';id=$otherId;schema=0;ip=$first;other=$second;net='192.168.178.0/24';dual=$false}
    )){
        $plan=Get-RcNetworkPlan $row.id $row.ip $row.net 'rackclick.example.test' 5444 55442
        $receipt=[pscustomobject]@{installationId=$row.id;trustedCaThumbprint=''}
        if($row.schema){$receipt|Add-Member NoteProperty applicationSchemaVersion $row.schema}
        $context=@{receipt=$receipt;plan=$plan;entries=@(@{key='tls-password';snapshot=@{Bytes=$passwordBytes}})}
        $tls=New-RcNetworkTls $context
        $certificate=New-Object Security.Cryptography.X509Certificates.X509Certificate2($tls.data['server.pfx'],$password,[Security.Cryptography.X509Certificates.X509KeyStorageFlags]::EphemeralKeySet)
        try {
            Record ($row.name+'_explicit_ip_dns') ((AcceptsHost $certificate $row.ip) -and (AcceptsHost $certificate $plan.publicHost))
            Record ($row.name+'_other_address') ((AcceptsHost $certificate $row.other) -eq $row.dual)
            if($row.dual){
                # The exact old key and pins are valid, but the new installation requests only one address.
                $context.receipt|Add-Member NoteProperty applicationSchemaVersion 48
                $context.receipt.trustedCaThumbprint=$tls.rootThumbprint
                $context.profile=[pscustomobject]@{certificate=[pscustomobject]@{certificateSha256=$tls.certificateSha256;thumbprint=$tls.thumbprint;expiresUtc=$tls.expiresUtc;files=[pscustomobject]$tls.files}}
                foreach($pair in @(@('root','RootCA.cer'),@('public','server.cer'),@('pfx','server.pfx'))){$context.entries+=@(@{key=$pair[0];snapshot=@{Bytes=$tls.data[$pair[1]]}})}
                function Test-RcNetworkRootTrusted($Thumbprint,$RootHash){return $Thumbprint -ceq $tls.rootThumbprint -and $RootHash -ceq $tls.files.'RootCA.cer'}
                Record 'current_refuses_reuse_of_valid_unrequested_alias' ($null -eq (Get-RcNetworkReusableTls $context))
            }
        } finally { $certificate.Dispose(); [Array]::Clear($tls.data['server.pfx'],0,$tls.data['server.pfx'].Length) }
    }
} finally { [Array]::Clear($passwordBytes,0,$passwordBytes.Length);$password=$null }
$result=[ordered]@{passed=@($findings|Where-Object passed).Count;total=$findings.Count;checks=$findings.ToArray()}
$json=$result|ConvertTo-Json -Depth 4
if($ReportPath){[IO.File]::WriteAllText($ReportPath,$json,[Text.UTF8Encoding]::new($false))}
$json
if($result.passed -ne $result.total){exit 1}
