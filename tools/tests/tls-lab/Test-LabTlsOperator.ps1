#requires -Version 5.1
param([ValidateSet('Before','ActivateExample','Restore','PfxRoundTrip','FailedReadiness')][string]$Mode='Before')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\..\windows\tls-lab\Show-RackClickLabCertificates.ps1') -FunctionsOnly
$ctx=Open-LabTlsContext
$passed=[Collections.Generic.List[string]]::new()
function Check([string]$Name,[bool]$Valid) {
    if (-not $Valid) { throw ('failed_'+$Name) }
    $passed.Add($Name)
}
function Reject([string]$Name,[string]$Code,[scriptblock]$Run) {
    $actual=''
    try { $null=& $Run } catch { $actual=$_.Exception.Message }
    Check $Name ($actual -ceq $Code)
}
function Observe([string]$Pin) {
    $observed=Wait-LabTlsReady $ctx $Pin 3
    Check ('ready_'+$Pin.Substring(0,12)) ($observed.status -ceq 'ready' -and $observed.schemaVersion -eq 52)
    return $observed
}
$current=(Read-LabEndpointConfig $ctx).Kestrel.Endpoints.Lab.Certificate
$before=Get-LabReferencePreview $ctx $current
$example=Get-LabExampleCertificate $ctx
$next=Get-LabReferencePreview $ctx $example
$null=Observe $before.sha256
Check 'distinct_identities' ($before.sha256 -cne $next.sha256)
switch ($Mode) {
    'Before' {
        $profileHash=(Get-FileHash -LiteralPath $ctx.config).Hash
        $bad=ConvertTo-SecureString ([guid]::NewGuid().ToString('N')) -AsPlainText -Force
        try { Reject 'wrong_password' 'pfx_invalid' { Get-LabTlsPreview $ctx $example.Path $bad } }
        finally { $bad.Dispose() }
        Reject 'unsigned_confirmation' 'lab_selection_changed' { Invoke-LabTlsChange $ctx '' $null $before.sha256 $before.sha256 -Example }
        Reject 'stale_active_confirmation' 'lab_selection_changed' { Invoke-LabTlsChange $ctx '' $null $next.sha256 $next.sha256 -Example }
        Reject 'live_peer_requires_correct_pin' 'lab_https_unconfirmed' { Wait-LabTlsReady $ctx $next.sha256 0 }
        Check 'profile_preserved' ((Get-FileHash -LiteralPath $ctx.config).Hash -ceq $profileHash)
        $form=New-LabOperatorForm
        try {
            foreach ($lang in @('ES','EN','DE')) {
                $form.Controls['language'].SelectedItem=$lang
                Update-LabOperator $form 'check'
                $words=Get-LabOperatorWords $lang
                Check ('form_'+$lang) ($form.Controls['pin'].Text -ceq $before.sha256 -and
                    $form.Controls['status'].Text -ceq $words.live -and
                    $form.Controls['example'].Text -ceq $words.example -and
                    $form.Controls['personal'].Text -ceq $words.personal -and
                    $form.Controls['restore'].Text -ceq $words.restore)
            }
        } finally { $form.Dispose() }
        $receipt=Observe $before.sha256
    }
    'ActivateExample' {
        $receipt=Invoke-LabTlsChange $ctx '' $null $next.sha256 $before.sha256 -Example
        Check 'example_changed' ($receipt.sha256 -ceq $next.sha256)
        $receipt=Observe $next.sha256
    }
    'Restore' {
        $record=Get-LabRestoreRecord $ctx
        $receipt=Invoke-LabTlsRestore $ctx $record.data.previousPin
        $receipt=Observe $record.data.previousPin
        Check 'recovery_record_consumed' (-not [IO.File]::Exists((Join-Path $ctx.work 'pending.json')))
    }
    'PfxRoundTrip' {
        # Feed a known fixture as an operator-selected PFX through the private-copy path.
        $hash=(Get-FileHash -LiteralPath $example.Path).Hash
        $secure=ConvertTo-SecureString $example.Password -AsPlainText -Force
        try { $receipt=Invoke-LabTlsChange $ctx $example.Path $secure $next.sha256 $before.sha256 }
        finally { $secure.Dispose() }
        try {
            Check 'external_file_copied' ((Read-LabEndpointConfig $ctx).Kestrel.Endpoints.Lab.Certificate.Path -ine $example.Path)
            $null=Observe $next.sha256
        } finally { $receipt=Invoke-LabTlsRestore $ctx $before.sha256 }
        Check 'original_file_preserved' ((Get-FileHash -LiteralPath $example.Path).Hash -ceq $hash)
        $receipt=Observe $before.sha256
    }
    'FailedReadiness' {
        # Simulate the readiness validator failing AFTER the real candidate has served.
        # Every HTTPS call goes to the running lab, including automatic rollback.
        $original=(Get-Command Wait-LabTlsReady).ScriptBlock
        $faultProbe=@{candidate=$next.sha256;wasLive=$false;check=$original}
        function Wait-LabTlsReady($Context,[string]$Pin,[int]$Seconds=15) {
            $receipt=& $faultProbe.check $Context $Pin $Seconds
            if ($Pin -ceq $faultProbe.candidate -and -not $faultProbe.wasLive) {
                $faultProbe.wasLive=$true
                throw 'injected_post_handshake_readiness_failure'
            }
            return $receipt
        }
        try {
            Reject 'failed_candidate_restored' 'lab_change_failed_restored' {
                Invoke-LabTlsChange $ctx '' $null $next.sha256 $before.sha256 -Example
            }
            Check 'real_candidate_served_before_failure' $faultProbe.wasLive
            $receipt=Observe $before.sha256
            Check 'rollback_finished' (-not [IO.File]::Exists((Join-Path $ctx.work 'pending.json')))
        } finally { Set-Item Function:\Wait-LabTlsReady $original }
    }
}
[pscustomobject]@{mode=$Mode;utc=[DateTime]::UtcNow.ToString('o');origin=$ctx.origin;before=$before.sha256;
    result=$receipt;passed=$passed.Count;checks=$passed.ToArray()} | ConvertTo-Json -Depth 4
