#requires -Version 5.1
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\..\windows\server-install\Set-RackClickInstanceNetwork.ps1') -FunctionsOnly
$id='59a26290-fdc3-445e-8934-a370d4ab5288'
$legacy='112e902e11f8ef3826bc938f8a0c23fcd9bff9dac5ec1a60bc2dc7f0248cca17'
$online='bc10fe083d590c619e53b6ccf9a6ea115f5617ae5bddb0e59fb837b459b75854'
$online20='0667f953c705e4089d605ced2ae7c541f960120965ddbe08fa2fcf856e71382a'
$lab='14ae8f2a5a09c9c2ac1e7ab4d5db8b837727811d8a77ea49f3884147371f13e3'
$ok=0; $bad=0
foreach ($case in @(@($online,48,$true),@($online20,48,$true),@($online20,43,$false),@($lab,48,$true),@($legacy,14,$true),@($legacy,48,$false),@($lab,43,$false),@(('0'*64),48,$false),@($lab,999,$false))) {
    $rejected=$false
    try { Assert-RcNetworkPayloadProfile $case[0] ([pscustomobject]@{applicationSchemaVersion=$case[1]}) }
    catch { $rejected=$true; if ($_.Exception.Message -cnotin @('network_frozen_payload_mismatch','network_configuration_binding_invalid')) { $bad++;continue } }
    if ($rejected -eq $case[2]) {$bad++} else {$ok++}
}
$profile=[pscustomobject]@{schemaVersion=2;installationPath="C:\ProgramData\RackClick\Instances\$id\instance";mfa=[pscustomobject]@{enabled=$true;installationId=$id;instancesRoot="C:\ProgramData\RackClick\Instances\$id\security"}}
$r=[pscustomobject]@{installationId=$id;applicationSchemaVersion=48}
foreach($case in @(@($profile,$true),@([pscustomobject]@{schemaVersion=1},$false))){
    $rejected=$false
    try { Assert-RcNetworkMfaProfile $case[0] $r }catch{ $rejected=$true }
    if ($rejected -eq $case[1]) {$bad++}else{$ok++}
}
"pass=$ok fail=$bad";if($bad){exit 1}
