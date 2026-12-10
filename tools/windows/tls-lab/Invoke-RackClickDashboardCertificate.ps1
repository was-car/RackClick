#requires -Version 5.1
# A single private request and one sanitized public receipt. Never print the request or the exception.
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
# This noninteractive Windows PowerShell worker may inherit PS 7 module paths.
# Resolve system cmdlets exclusively from the worker's own installation.
$env:PSModulePath=[IO.Path]::Combine($PSHOME,'Modules')
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
$request=$null
$exitCode=1
$safeCodes=@('lab_request_invalid','pfx_size_invalid','pfx_invalid','pfx_private_key_required','pfx_multiple_keys',
    'server_certificate_invalid','server_certificate_extensions_invalid','server_certificate_key_invalid',
    'server_certificate_san_mismatch','certificate_chain_invalid','preview_unavailable','lab_not_prepared',
    'lab_private_acl_required','lab_endpoint_invalid','lab_recovery_required','lab_selection_changed',
    'lab_https_unconfirmed','lab_change_failed_restored','lab_certificate_already_active','lab_operator_busy')
try {
    Add-Type -Path (Join-Path $PSScriptRoot 'RackClick.DashboardCertificateInput.cs') -ReferencedAssemblies 'System.dll','System.Xml.dll','System.Runtime.Serialization.dll'
    $request=[RackClickDashboardCertificateInput]::FromStdin()
    . (Join-Path $PSScriptRoot 'RackClick.LabCertificates.ps1')
    $context=Open-LabTlsContext
    if ($request.Operation -ceq 'preview') {
        if ([IO.File]::Exists((Join-Path $context.work 'pending.json'))) { throw 'lab_recovery_required' }
        $reference=(Read-LabEndpointConfig $context).Kestrel.Endpoints.Lab.Certificate
        $current=Get-LabReferencePreview $context $reference
        $null=Wait-LabTlsReady $context $current.sha256 2
        $candidate=Get-LabTlsPreview $context '' $request.Password @{PfxBytes=$request.Pfx;IncludePublicIdentity=$true}
        $reply=@{ok=$true;code='preview_ok';activeSha256=$current.sha256;candidateSha256=$candidate.sha256
            subject=$candidate.subject;issuer=$candidate.issuer;notBeforeUtc=$candidate.notBeforeUtc;expiresUtc=$candidate.expiresUtc}
    } else {
        $receipt=Invoke-LabTlsChange $context '' $request.Password $request.Candidate $request.Active -PfxBytes $request.Pfx
        $reply=@{ok=$true;code='https_verified';activeSha256=$receipt.sha256;candidateSha256=$receipt.sha256;expiresUtc=$receipt.expiresUtc}
    }
    $exitCode=0
} catch {
    $code='lab_operator_unavailable'
    for ($err=$_.Exception;$null -ne $err;$err=$err.InnerException) {
        if ($err.Message -cin $safeCodes) { $code=$err.Message; break }
        if ($err -is [IO.IOException] -and ($err.HResult -band 65535) -in @(32,33)) { $code='lab_operator_busy'; break }
    }
    $reply=@{ok=$false;code=$code}
} finally {
    if ($request) { $request.Dispose() }
}
[Console]::Out.WriteLine(($reply | ConvertTo-Json -Compress))
exit $exitCode
