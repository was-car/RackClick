#requires -Version 5.1
using namespace System.Security.Cryptography.X509Certificates
using namespace System.IO

. (Join-Path $PSScriptRoot '..\server-install\RackClick.CertificateImport.ps1')
foreach ($definition in Get-RackClickPreviewValidators) { . $definition }

function Assert-LabTlsDescriptor([Security.AccessControl.RawSecurityDescriptor]$Descriptor,[string[]]$Allowed) {
    if ($Descriptor.Owner.Value -notin $Allowed -or $null -eq $Descriptor.DiscretionaryAcl) { throw 'lab_private_acl_required' }
    foreach ($entry in $Descriptor.DiscretionaryAcl) {
        if ($entry.AceType -eq [Security.AccessControl.AceType]::AccessDenied) { continue }
        if ($entry.AceType -ne [Security.AccessControl.AceType]::AccessAllowed -or
            $entry -isnot [Security.AccessControl.QualifiedAce] -or $entry.SecurityIdentifier.Value -notin $Allowed) {
            throw 'lab_private_acl_required'
        }
    }
}

function Assert-LabTlsPrivate([string]$Path) {
    Assert-StageNoReparse $Path
    $acl=Get-Acl -LiteralPath $Path
    $descriptor=[Security.AccessControl.RawSecurityDescriptor]::new($acl.GetSecurityDescriptorBinaryForm(),0)
    $allowed=@([Security.Principal.WindowsIdentity]::GetCurrent().User.Value,'S-1-5-18','S-1-5-32-544')
    Assert-LabTlsDescriptor $descriptor $allowed
}

function Open-LabTlsContext {
    $root=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'RackClick\EnsayoHTTPS'
    $pki=Join-Path $root 'pki'
    $hostPath=Join-Path $root 'host'
    $config=Join-Path $hostPath 'appsettings.json'
    $ca=Join-Path $pki 'ca.cer'
    foreach ($path in @($root,$pki,$hostPath,$config,$ca)) {
        if (-not (Test-Path -LiteralPath $path)) { throw 'lab_not_prepared' }
        Assert-LabTlsPrivate $path
    }
    $work=Join-Path $pki 'cert-maintenance'
    $null=[Directory]::CreateDirectory($work)
    Assert-LabTlsPrivate $work
    if (-not ('RackClickLabTls' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot 'RackClick.LabTlsNative.cs') }
    Initialize-RackClickPreviewNative
    [pscustomobject]@{pki=$pki;work=$work;config=$config;ca=$ca;origin='https://127.0.0.1:43872'}
}

function Read-LabEndpointConfig($Context) {
    Assert-LabTlsPrivate $Context.config
    $json=[File]::ReadAllText($Context.config) | ConvertFrom-Json
    $endpoints=$json.Kestrel.Endpoints
    if (($endpoints.PSObject.Properties.Name -join ',') -cne 'Lab' -or
        $endpoints.Lab.Url -cne $Context.origin -or
        (($endpoints.Lab.Certificate.PSObject.Properties.Name | Sort-Object) -join ',') -cne 'Password,Path') {
        throw 'lab_endpoint_invalid'
    }
    $path=Get-StageLocalPath $endpoints.Lab.Certificate.Path
    $parent=[Path]::GetDirectoryName($path)
    if ($parent -notin @($Context.pki,$Context.work) -or [Path]::GetExtension($path) -ine '.pfx') {
        throw 'lab_endpoint_invalid'
    }
    if ([File]::Exists($path)) { Assert-LabTlsPrivate $path }
    return $json
}

function Get-LabPrivatePreview($Context,[string]$Pfx,[Security.SecureString]$Password,[hashtable]$Options=@{}) {
    # Exclusive in-memory trust for the public CA provisioned with this lab.
    # Never infer an anchor from the candidate's PFX.
    $root=[X509Certificate2]::new($Context.ca)
    $roots=$null
    $engine=[IntPtr]::Zero
    try {
        $bag=[X509Certificate2Collection]::new()
        $null=$bag.Add($root)
        $key=[guid]::NewGuid().ToString('N')
        $secure=ConvertTo-SecureString $key -AsPlainText -Force
        try {
            $bytes=$bag.Export([X509ContentType]::Pfx,$key)
            $roots=[RackClickCertificatePreviewNative]::OpenEphemeralPfx($bytes,$secure)
        } finally { $secure.Dispose() }
        $engine=[RackClickLabTls]::OpenEngine($roots)
        function Get-RackClickPreviewTrust {
            [pscustomobject]@{engine=$engine;roots=[X509Store]::new($roots.StoreHandle)}
        }
        Get-RackClickCertificateImportPreview -PfxPath $Pfx -Password $Password -PublicHost '127.0.0.1' @Options
    } finally {
        if ($engine -ne [IntPtr]::Zero) { [RackClickLabTls]::CertFreeCertificateChainEngine($engine) }
        if ($roots) { $roots.Dispose() }
        $root.Dispose()
    }
}

function Get-LabTlsPreview($Context,[string]$Pfx,[Security.SecureString]$Password,[hashtable]$Options=@{}) {
    $preview=Get-LabPrivatePreview $Context $Pfx $Password $Options
    if ($preview.code -ceq 'certificate_chain_invalid') {
        $preview=Get-RackClickCertificateImportPreview -PfxPath $Pfx -Password $Password -PublicHost '127.0.0.1' @Options
    }
    if (-not $preview.ok) { throw $preview.code }
    return $preview
}

function Get-LabReferencePreview($Context,$Reference) {
    $password=ConvertTo-SecureString $Reference.Password -AsPlainText -Force
    try { Get-LabTlsPreview $Context $Reference.Path $password }
    finally { $password.Dispose() }
}

function Get-LabExampleCertificate($Context) {
    $current=(Read-LabEndpointConfig $Context).Kestrel.Endpoints.Lab.Certificate
    $currentPin=(Get-LabReferencePreview $Context $current).sha256
    $sampleB=[X509Certificate2]::new((Join-Path $Context.pki 'ensayo-b.cer'))
    try { $letter=if ($currentPin -ceq (Get-HttpsBytesSha256 $sampleB.RawData)) {'a'} else {'b'} }
    finally { $sampleB.Dispose() }
    $source=Join-Path $Context.pki ('ensayo-'+$letter+'.password.txt')
    Assert-LabTlsPrivate $source
    [pscustomobject]@{Path=(Join-Path $Context.pki ('ensayo-'+$letter+'.pfx'));Password=[File]::ReadAllText($source).TrimEnd([char[]]"`r`n")}
}

function Wait-LabTlsReady($Context,[string]$Pin,[int]$Seconds=15) {
    $clock=[Diagnostics.Stopwatch]::StartNew()
    $root=[X509Certificate2]::new($Context.ca)
    try {
        do {
            try {
                $health=[RackClickLabTls]::ReadReady([Uri]$Context.origin,$Pin,$root) | ConvertFrom-Json
                if ($health.status -ceq 'ready' -and $health.schemaVersion -is [int] -and $health.schemaVersion -gt 0) {
                    return [pscustomobject]@{sha256=$Pin;status='ready';schemaVersion=[int]$health.schemaVersion}
                }
            } catch {}
            if ($clock.Elapsed.TotalSeconds -lt $Seconds) { Start-Sleep -Milliseconds 250 }
        } while ($clock.Elapsed.TotalSeconds -lt $Seconds)
        throw 'lab_https_unconfirmed'
    } finally { $root.Dispose() }
}

function Write-LabPrivateJson([string]$Path,$Data) {
    # Same-volume atomic replace. A fresh temp file inherits the private directory ACL.
    $temp=Join-Path ([Path]::GetDirectoryName($Path)) (([guid]::NewGuid().ToString('N'))+'.tmp')
    $bytes=[Text.Encoding]::UTF8.GetBytes(($Data | ConvertTo-Json -Depth 25 -Compress))
    try {
        $file=[File]::Open($temp,'CreateNew','Write','None')
        try { $file.Write($bytes,0,$bytes.Length); $file.Flush($true) } finally { $file.Dispose() }
        if ([File]::Exists($Path)) {
            Assert-LabTlsPrivate $Path
            [File]::Replace($temp,$Path,[System.Management.Automation.Language.NullString]::Value)
        } else { [File]::Move($temp,$Path) }
    } finally {
        [array]::Clear($bytes,0,$bytes.Length)
        if ([File]::Exists($temp)) { [File]::Delete($temp) }
    }
}

function Write-LabTlsEvent($Context,[string]$Operation,[string]$Outcome,[string]$Pin) {
    # One new public-data record per action. Recovery journals alone contain Kestrel credentials.
    $name='event-'+[guid]::NewGuid().ToString('N')+'.json'
    $event=@{utc=[DateTime]::UtcNow.ToString('o');origin=$Context.origin;operation=$Operation;outcome=$Outcome;sha256=$Pin}
    Write-LabPrivateJson (Join-Path $Context.work $name) $event
}

function Copy-LabPfx([string]$Source,[string]$Destination) {
    $path=Get-StageLocalPath $Source
    if ([Path]::GetExtension($path) -notin @('.p12','.pfx')) { throw 'pfx_path_invalid' }
    Assert-StageNoReparse $path
    $inputFile=[File]::Open($path,'Open','Read','Read')
    try {
        if (-not [RackClickCertificatePreviewNative]::IsSelectedRegularFile($inputFile,$path) -or
            $inputFile.Length -gt 1048576 -or $inputFile.Length -le 0) { throw 'pfx_path_invalid' }
        $output=[File]::Open($Destination,'CreateNew','Write','None')
        try { $inputFile.CopyTo($output); $output.Flush($true) } finally { $output.Dispose() }
    } finally { $inputFile.Dispose() }
}

function Set-LabEndpointCertificate($Context,$Reference) {
    $config=Read-LabEndpointConfig $Context
    $config.Kestrel.Endpoints.Lab.Certificate.Path=$Reference.Path
    $config.Kestrel.Endpoints.Lab.Certificate.Password=$Reference.Password
    Write-LabPrivateJson $Context.config $config
}

function Restore-LabTlsRecord($Context,$Record) {
    $path=Get-StageLocalPath $Record.previous.Path
    if ([Path]::GetDirectoryName($path) -notin @($Context.pki,$Context.work)) { throw 'lab_recovery_invalid' }
    Assert-LabTlsPrivate $path
    $preview=Get-LabReferencePreview $Context $Record.previous
    if ($preview.sha256 -cne $Record.previousPin) { throw 'lab_recovery_invalid' }
    Set-LabEndpointCertificate $Context $Record.previous
    Wait-LabTlsReady $Context $preview.sha256
}

function Invoke-LabTlsChange($Context,[string]$Pfx,[Security.SecureString]$Password,
                             [string]$ExpectedPin,[string]$ExpectedCurrentPin,[switch]$Example,[byte[]]$PfxBytes) {
    $lock=[File]::Open((Join-Path $Context.work 'operator.lock'),'OpenOrCreate','ReadWrite','None')
    $pending=Join-Path $Context.work 'pending.json'
    $last=Join-Path $Context.work 'previous.json'
    $copy=$null
    $staged=$false
    try {
        if ([File]::Exists($pending)) { throw 'lab_recovery_required' }
        $current=(Read-LabEndpointConfig $Context).Kestrel.Endpoints.Lab.Certificate
        $before=Get-LabReferencePreview $Context $current
        if ($before.sha256 -cne $ExpectedCurrentPin) { throw 'lab_selection_changed' }
        $null=Wait-LabTlsReady $Context $before.sha256 2
        if ($Example) {
            $candidate=Get-LabExampleCertificate $Context
            $preview=Get-LabReferencePreview $Context $candidate
        } elseif ($PSBoundParameters.ContainsKey('PfxBytes')) {
            $preview=Get-LabTlsPreview $Context '' $Password @{PfxBytes=$PfxBytes}
            if ($preview.sha256 -cne $ExpectedPin) { throw 'lab_selection_changed' }
            if ($preview.sha256 -ceq $before.sha256) { throw 'lab_certificate_already_active' }
            $destination=Join-Path $Context.work (([guid]::NewGuid().ToString('N'))+'.pfx')
            $output=[File]::Open($destination,'CreateNew','Write','None')
            # Only a successfully created, private file belongs to this operation.
            $copy=$destination
            try { $output.Write($PfxBytes,0,$PfxBytes.Length); $output.Flush($true) } finally { $output.Dispose() }
            $candidate=@{Path=$copy;Password=[Net.NetworkCredential]::new('',$Password).Password}
        } else {
            $copy=Join-Path $Context.work (([guid]::NewGuid().ToString('N'))+'.pfx')
            Copy-LabPfx $Pfx $copy
            $preview=Get-LabTlsPreview $Context $copy $Password
            $candidate=@{Path=$copy;Password=[Net.NetworkCredential]::new('',$Password).Password}
        }
        if ($preview.sha256 -cne $ExpectedPin) { throw 'lab_selection_changed' }
        if ($preview.sha256 -ceq $before.sha256) { throw 'lab_certificate_already_active' }
        $record=@{previous=$current;previousPin=$before.sha256;candidatePin=$preview.sha256;candidatePath=$candidate.Path;operation='change'}
        Write-LabPrivateJson $pending $record
        $staged=$true
        try {
            Set-LabEndpointCertificate $Context $candidate
            $receipt=Wait-LabTlsReady $Context $preview.sha256
            Write-LabTlsEvent $Context 'change' 'https_verified' $receipt.sha256
            Write-LabPrivateJson $last $record
        } catch {
            try {
                $null=Restore-LabTlsRecord $Context $record
                Write-LabTlsEvent $Context 'automatic_restore' 'https_verified' $record.previousPin
                [File]::Delete($pending)
                $staged=$false
            } catch { throw 'lab_recovery_required' }
            throw 'lab_change_failed_restored'
        }
        [File]::Delete($pending)
        if ($PSBoundParameters.ContainsKey('PfxBytes')) { $receipt | Add-Member -NotePropertyName expiresUtc -NotePropertyValue $preview.expiresUtc }
        return $receipt
    } finally {
        if (-not $staged -and $copy -and [File]::Exists($copy)) { [File]::Delete($copy) }
        $lock.Dispose()
    }
}

function Get-LabRestoreRecord($Context) {
    $pending=Join-Path $Context.work 'pending.json'
    $path=if ([File]::Exists($pending)) { $pending } else { Join-Path $Context.work 'previous.json' }
    if (-not [File]::Exists($path)) { throw 'lab_no_recovery' }
    Assert-LabTlsPrivate $path
    [pscustomobject]@{path=$path;pending=($path -eq $pending);data=([File]::ReadAllText($path) | ConvertFrom-Json)}
}

function Remove-LabImportedCopy($Context,$Record) {
    $path=Get-StageLocalPath $Record.candidatePath
    if ([Path]::GetDirectoryName($path) -ieq $Context.work -and
        [Path]::GetFileName($path) -cmatch '^[0-9a-f]{32}\.pfx$' -and
        $path -ine $Record.previous.Path -and [File]::Exists($path)) {
        Assert-LabTlsPrivate $path
        [File]::Delete($path)
    }
}

function Invoke-LabTlsRestore($Context,[string]$ExpectedPin) {
    $lock=[File]::Open((Join-Path $Context.work 'operator.lock'),'OpenOrCreate','ReadWrite','None')
    try {
        $record=Get-LabRestoreRecord $Context
        if ($record.data.previousPin -cne $ExpectedPin) { throw 'lab_selection_changed' }
        $current=(Read-LabEndpointConfig $Context).Kestrel.Endpoints.Lab.Certificate
        if ($current.Path -notin @($record.data.candidatePath,$record.data.previous.Path)) {
            throw 'lab_selection_changed'
        }
        # A restore remains available if the active PFX is damaged or unavailable.
        # Mark explicit restore before changing Kestrel so an interrupted call can resume.
        $pending=Join-Path $Context.work 'pending.json'
        if (-not $record.pending) {
            $record.data.operation='restore'
            Write-LabPrivateJson $pending $record.data
        }
        $receipt=Restore-LabTlsRecord $Context $record.data
        Write-LabTlsEvent $Context 'restore' 'https_verified' $receipt.sha256
        Remove-LabImportedCopy $Context $record.data
        if ($record.data.operation -ceq 'restore') {
            [File]::Delete((Join-Path $Context.work 'previous.json'))
        }
        [File]::Delete($pending)
        return $receipt
    } finally { $lock.Dispose() }
}
