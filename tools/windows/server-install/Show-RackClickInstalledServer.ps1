#requires -Version 5.1
[CmdletBinding()]
param([string]$ManagementPath='', [switch]$OpenPrivateAccess, [switch]$VerifyInstallation, [switch]$ValidateLayout, [switch]$FunctionsOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'RackClick.Setup.ps1')
. (Join-Path $PSScriptRoot 'RackClick.Setup.Security.ps1')
. (Join-Path $PSScriptRoot 'RackClick.Setup.Process.ps1')
. (Join-Path $PSScriptRoot 'RackClick.Setup.Lifecycle.ps1')
. (Join-Path $PSScriptRoot 'RackClick.Setup.Diagnostics.ps1')
if(-not $ValidateLayout -and -not $FunctionsOnly -and -not(Test-SetupAdministrator)){
    try{
        $uiArguments=@('-NoProfile','-STA','-ExecutionPolicy','Bypass','-File',(ConvertTo-SetupArgument $PSCommandPath))
        if($ManagementPath){$uiArguments+=@('-ManagementPath',(ConvertTo-SetupArgument $ManagementPath))}
        if($OpenPrivateAccess){$uiArguments+='-OpenPrivateAccess'}
        if($VerifyInstallation){$uiArguments+='-VerifyInstallation'}
        $uiElevated=Start-Process -FilePath "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -ArgumentList $uiArguments -Verb RunAs -Wait -PassThru
        exit $uiElevated.ExitCode
    }catch{Write-Error 'No se pudo abrir el panel con permisos de administrador.';exit 1}
}
if(-not$FunctionsOnly-and(-not[Environment]::Is64BitProcess-or[Threading.Thread]::CurrentThread.ApartmentState-ne'STA')){throw 'installed_panel_requires_windows_x64_sta'}
function Test-InstalledReceiptBinding($Receipt,[string]$Path){
    $id=[guid]::Empty
    if($Path-cnotmatch'^C:\\ProgramData\\RackClick\\Instances\\([a-f0-9-]{36})\\management$'){return $false}
    $textId=$Matches[1]
    if(-not[guid]::TryParseExact($textId,'D',[ref]$id)-or$id.ToString('D')-cne$textId){return $false}
    $parent='C:\ProgramData\RackClick\Instances\'+$textId
    if($null-eq$Receipt-or$Receipt.schemaVersion-ne1-or$Receipt.installationId-cne$textId-or$Receipt.managementPath-cne$Path-or$Receipt.instancePath-cne($parent+'\instance')-or$Receipt.codeRoot-cne('C:\Program Files\RackClick\'+$textId)-or$Receipt.serviceName-cnotmatch'^RackClick(?:-Recovery-[a-f0-9]{8,32})?$'-or$Receipt.serviceSid-cnotmatch'^S-1-5-21-(\d+-){3}\d+$'-or$Receipt.serviceSid.EndsWith('-500')-or$Receipt.manifestSha256-cnotmatch'^[a-f0-9]{64}$'-or$Receipt.backupTaskName-cne('RackClick-Backup-'+$textId)){return $false}
    $uri=$null
    if(-not[Uri]::TryCreate([string]$Receipt.publicOrigin,[UriKind]::Absolute,[ref]$uri)-or$uri.Scheme-cne'https'-or$uri.HostNameType-notin@([UriHostNameType]::Dns,[UriHostNameType]::IPv4)-or$uri.UserInfo-ne''-or$uri.AbsolutePath-ne'/'-or$uri.Query-ne''-or$uri.Fragment-ne''){return $false}
    return $true
}
function Assert-InstalledProtectedCode([string]$Path,[string]$CodeRoot){
    Assert-SetupNoReparse $Path
    if($Path-cne$CodeRoot-and-not$Path.StartsWith($CodeRoot+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'installed_code_path_invalid'}
    $cursor=$Path
    while($cursor-and$cursor.StartsWith($CodeRoot,[StringComparison]::OrdinalIgnoreCase)){
        if(-not(Test-Path -LiteralPath $cursor)){throw 'installed_code_missing'}
        $acl=Get-Acl -LiteralPath $cursor -ErrorAction Stop
        if($acl.GetOwner([Security.Principal.SecurityIdentifier]).Value-notin@('S-1-5-18','S-1-5-32-544')){throw 'installed_code_owner_invalid'}
        $writeMask=[int64]([Security.AccessControl.FileSystemRights]::Write -bor [Security.AccessControl.FileSystemRights]::Delete -bor [Security.AccessControl.FileSystemRights]::DeleteSubdirectoriesAndFiles -bor [Security.AccessControl.FileSystemRights]::ChangePermissions -bor [Security.AccessControl.FileSystemRights]::TakeOwnership)
        foreach($rule in $acl.GetAccessRules($true,$true,[Security.Principal.SecurityIdentifier])){
            if($rule.AccessControlType-ne'Allow'-or(($rule.FileSystemRights.value__-band$writeMask)-ne0-and$rule.IdentityReference.Value-notin@('S-1-5-18','S-1-5-32-544'))){throw 'installed_code_acl_invalid'}
        }
        if($cursor-ceq$CodeRoot){break};$cursor=[IO.Path]::GetDirectoryName($cursor)
    }
}
function Get-InstalledBytesSha256([byte[]]$Bytes){
    $sha=[Security.Cryptography.SHA256]::Create()
    try {return [BitConverter]::ToString($sha.ComputeHash($Bytes)).Replace('-','').ToLowerInvariant()}
    finally {$sha.Dispose()}
}
function Read-InstalledServerReceipt([string]$Path){
    Assert-SetupAdministrator;Assert-SetupPath $Path 'management';Assert-SetupManagementAcl $Path
    $file=Join-Path $Path 'server-installation.json';Assert-SetupNoReparse $file;Assert-SetupManagementAcl $file
    $stream=[IO.File]::Open($file,'Open','Read','Read')
    try{
        if($stream.Length-le0-or$stream.Length-gt1048576){throw 'installed_receipt_size_invalid'}
        $reader=New-Object IO.StreamReader($stream,(New-Object Text.UTF8Encoding($false,$true)),$true,4096,$true)
        try{$receipt=$reader.ReadToEnd()|ConvertFrom-Json -ErrorAction Stop}finally{$reader.Dispose()}
        if(-not(Test-InstalledReceiptBinding $receipt $Path)){throw 'installed_receipt_binding_invalid'}
        foreach($script in @('Test-RackClickServerAfterReboot.ps1','RackClick.Setup.ps1','RackClick.Setup.Security.ps1','RackClick.Setup.Process.ps1','RackClick.Setup.Lifecycle.ps1','RackClick.Setup.Diagnostics.ps1')){Assert-InstalledProtectedCode (Join-Path $receipt.codeRoot ('operators\server-install\'+$script)) $receipt.codeRoot}
        Assert-InstalledProtectedCode (Join-Path $receipt.codeRoot 'service\RackClick.WindowsService.dll') $receipt.codeRoot
        $service=Get-CimInstance Win32_Service -Filter ("Name='"+$receipt.serviceName+"'") -ErrorAction Stop
        $expected=(ConvertTo-SetupArgument (Join-Path $receipt.instancePath 'content\dependencies\dotnet\dotnet.exe'))+' '+(ConvertTo-SetupArgument (Join-Path $receipt.codeRoot 'service\RackClick.WindowsService.dll'))+' --config '+(ConvertTo-SetupArgument (Join-Path $receipt.instancePath 'service-config.json'))
        if($null-eq$service-or$service.PathName-cne$expected-or(Resolve-SetupAccountSid $service.StartName)-cne$receipt.serviceSid){throw 'installed_service_binding_invalid'}
        $manifest=Read-SetupPreparedFile -InstancePath $receipt.instancePath -RelativePath 'runtime/server-profile.json' -ServiceSid $receipt.serviceSid
        if((Get-InstalledBytesSha256 $manifest)-cne$receipt.manifestSha256){throw 'installed_manifest_changed'}
        return $receipt
    }finally{$stream.Dispose()}
}
function Read-InstalledPublicDer([byte[]]$Bytes){
    if ($Bytes.Length -lt 4 -or $Bytes.Length -gt 65536 -or $Bytes[0] -ne 48 -or
        [Security.Cryptography.X509Certificates.X509Certificate2]::GetCertContentType($Bytes) -ne 'Cert') {
        throw 'installed_certificate_format_invalid'
    }
    # CryptoAPI accepts trailing bytes on some DER inputs. Require one definite-length SEQUENCE.
    $header=2
    $length=[int]$Bytes[1]
    if ($length -ge 128) {
        $count=$length -band 127
        if ($count -lt 1 -or $count -gt 2 -or $Bytes[2] -eq 0) {throw 'installed_certificate_format_invalid'}
        $length=0
        while ($header -lt (2+$count)) {$length=$length*256+$Bytes[$header]; $header++}
        if ($length -lt 128) {throw 'installed_certificate_format_invalid'}
    }
    if ($length+$header -ne $Bytes.Length) {throw 'installed_certificate_format_invalid'}
    $certificate=[Security.Cryptography.X509Certificates.X509Certificate2]::new($Bytes)
    if ($certificate.HasPrivateKey -or [Convert]::ToBase64String($certificate.RawData) -cne [Convert]::ToBase64String($Bytes)) {
        $certificate.Dispose(); throw 'installed_certificate_format_invalid'
    }
    return $certificate
}
function Get-InstalledCertificateDates($Certificate,[datetime]$ObservedUtc,[bool]$Server){
    $start=$Certificate.NotBefore.ToUniversalTime()
    $end=$Certificate.NotAfter.ToUniversalTime()
    $status=if ($ObservedUtc -lt $start) {'future'}
        elseif ($ObservedUtc -ge $end) {'expired'}
        elseif ($Server -and $end -le $ObservedUtc.AddDays(1)) {'last_day'}
        else {'current'}
    return [pscustomobject]@{subject=$Certificate.Subject;issuer=$Certificate.Issuer;sha256=(Get-InstalledBytesSha256 $Certificate.RawData)
        notBeforeUtc=$start.ToString('o');notAfterUtc=$end.ToString('o');status=$status}
}
function Get-InstalledCertificateInfo([string]$ManagementPath,[datetime]$ObservedUtc=[datetime]::UtcNow){
    $receipt=Read-InstalledServerReceipt $ManagementPath
    $readerArgs=@{InstancePath=$receipt.instancePath; ServiceSid=$receipt.serviceSid}
    $profileBytes=Read-SetupPreparedFile @readerArgs -RelativePath 'runtime/server-profile.json'
    if ((Get-InstalledBytesSha256 $profileBytes) -cne $receipt.manifestSha256) {throw 'installed_manifest_changed'}
    $profile=[Text.UTF8Encoding]::new($false,$true).GetString($profileBytes) | ConvertFrom-Json -ErrorAction Stop
    if ($profile.schemaVersion -notin @(1,2) -or $profile.profileKind -cne 'RackClickProductionServer' -or
        $profile.publicOrigin -cne $receipt.publicOrigin -or $profile.installationPath -cne $receipt.instancePath -or
        $profile.runtimeRoot -cne (Join-Path $receipt.instancePath 'runtime') -or $profile.expectedWindowsSid -cne $receipt.serviceSid) {
        throw 'installed_certificate_profile_mismatch'
    }
    $server=$null; $ca=$null; $chain=$null
    try {
        $server=Read-InstalledPublicDer (Read-SetupPreparedFile @readerArgs -RelativePath 'runtime/server.cer')
        $ca=Read-InstalledPublicDer (Read-SetupPreparedFile @readerArgs -RelativePath 'runtime/RootCA.cer')
        $leafInfo=Get-InstalledCertificateDates $server $ObservedUtc $true
        $caInfo=Get-InstalledCertificateDates $ca $ObservedUtc $false
        $pins=$profile.certificate
        if ($pins.files.'server.cer' -cne $leafInfo.sha256 -or $pins.certificateSha256 -cne $leafInfo.sha256 -or
            $pins.thumbprint -cne $server.Thumbprint -or $pins.expiresUtc -cne $leafInfo.notAfterUtc -or
            $pins.files.'RootCA.cer' -cne $caInfo.sha256 -or $ca.Thumbprint -cne $receipt.trustedCaThumbprint) {
            throw 'installed_certificate_pin_mismatch'
        }
        $caBounds=$ca.Extensions['2.5.29.19']
        $leafBounds=$server.Extensions['2.5.29.19']
        $caUsage=$ca.Extensions['2.5.29.15']
        if ($null -eq $caBounds -or -not $caBounds.CertificateAuthority -or $null -eq $leafBounds -or $leafBounds.CertificateAuthority -or
            ($null -ne $caUsage -and -not ($caUsage.KeyUsages -band [Security.Cryptography.X509Certificates.X509KeyUsageFlags]::KeyCertSign))) {
            throw 'installed_certificate_roles_invalid'
        }
        $chain=[Security.Cryptography.X509Certificates.X509Chain]::new()
        $chain.ChainPolicy.RevocationMode='NoCheck'
        $chain.ChainPolicy.VerificationFlags='AllowUnknownCertificateAuthority, IgnoreNotTimeValid'
        $chain.ChainPolicy.UrlRetrievalTimeout=[TimeSpan]::FromSeconds(1)
        $null=$chain.ChainPolicy.ExtraStore.Add($ca)
        if (-not $chain.Build($server) -or $chain.ChainElements.Count -lt 2 -or
            (Get-InstalledBytesSha256 $chain.ChainElements[$chain.ChainElements.Count-1].Certificate.RawData) -cne $caInfo.sha256) {
            throw 'installed_certificate_chain_invalid'
        }
        foreach ($issue in $chain.ChainStatus) {
            if ($issue.Status -notin @('NoError','NotTimeValid','UntrustedRoot')) {throw 'installed_certificate_chain_invalid'}
        }
        return [pscustomobject]@{installationId=$receipt.installationId;publicOrigin=$receipt.publicOrigin
            server=$leafInfo;ca=$caInfo;caDer=$ca.RawData}
    } finally {foreach ($resource in @($chain,$server,$ca)) {if ($null -ne $resource) {$resource.Dispose()}}}
}
function Export-InstalledPublicCa([string]$ManagementPath,[string]$Destination,[string]$ExpectedCaSha256){
    if ($Destination -notmatch '^[A-Za-z]:\\' -or $Destination.Substring(2).Contains(':') -or
        [IO.Path]::GetExtension($Destination) -ine '.cer' -or [IO.Path]::GetFullPath($Destination) -cne $Destination -or
        [IO.Path]::GetFileName($Destination) -match '^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])\.') {throw 'installed_certificate_destination_invalid'}
    Assert-SetupNoReparse $Destination
    $current=Get-InstalledCertificateInfo $ManagementPath
    if ($ExpectedCaSha256 -cne $current.ca.sha256) {throw 'installed_certificate_changed'}
    $stream=[IO.File]::Open($Destination,'CreateNew','ReadWrite','None')
    try {
        try {
            $stream.Write($current.caDer,0,$current.caDer.Length)
            $stream.Flush($true)
            $stream.Position=0
            $digest=[Security.Cryptography.SHA256]::Create()
            try {$verified=[BitConverter]::ToString($digest.ComputeHash($stream)).Replace('-','').ToLowerInvariant()}
            finally {$digest.Dispose()}
            if ($verified -cne $ExpectedCaSha256) {throw 'installed_certificate_write_unconfirmed'}
        } finally {$stream.Dispose()}
    } catch {throw 'installed_certificate_write_unconfirmed'}
    return $verified
}
function Get-InstalledRecordedVerification($Receipt,$CurrentBootUtc,$ObservedUtc){
    $observation=Get-SetupJsonDiagnostic (Join-Path $Receipt.managementPath 'postboot-verification.json') @('S-1-5-18','S-1-5-32-544')
    $verification=$null
    if($observation.status-ceq'parsed'){$verification=$observation.fields}
    elseif($observation.status-cne'missing'){return @{status='unconfirmed';rebootVerified=$false;currentHealthVerified=$false;productAdopted=$false}}
    return Get-SetupRecordedInstallationState -Receipt $Receipt -Verification $verification -CurrentBootUtc $CurrentBootUtc -ObservedUtc $ObservedUtc
}
function Test-InstalledPostbootCompletion($Receipt,$Result,$NativeExitCode,$CurrentBootUtc,$ObservedUtc,$VerificationStartedUtc){
    if(($NativeExitCode -isnot [int] -and $NativeExitCode -isnot [uint32]) -or $NativeExitCode -ne 0){return $false}
    $state=Get-SetupRecordedInstallationState -Receipt $Receipt -Verification $Result -CurrentBootUtc $CurrentBootUtc -ObservedUtc $ObservedUtc
    if($state.status-cne'recorded'-or$state.rebootVerified-ne$true-or-not(Test-SetupUtcTimestamp $VerificationStartedUtc)){return $false}
    $started=[DateTimeOffset]::Parse($VerificationStartedUtc,[Globalization.CultureInfo]::InvariantCulture)
    $checked=[DateTimeOffset]::Parse($state.checkedUtc,[Globalization.CultureInfo]::InvariantCulture)
    return ($checked-ge$started)
}
function Format-InstalledCertificateInfo($Info){
    $labels=@{current='Vigente';last_day='Vigente, quedan 24 horas o menos para el arranque';future='Todavía no vigente';expired='Caducado'}
    $lines=@('Instancia: '+$Info.installationId)
    $lines+='Origen HTTPS configurado: '+$Info.publicOrigin
    foreach ($entry in @(@{title='Certificado del servidor';data=$Info.server},@{title='CA pública';data=$Info.ca})) {
        $cert=$entry.data
        $lines+=''
        $lines+=$entry.title+'  |  '+$labels[$cert.status]
        $lines+='Titular: '+($cert.subject -replace '[\p{Cc}\p{Cf}]',' ')
        $lines+='Emisor: '+($cert.issuer -replace '[\p{Cc}\p{Cf}]',' ')
        $lines+='Vigencia UTC: '+$cert.notBeforeUtc.Substring(0,19).Replace('T',' ')+'  a  '+$cert.notAfterUtc.Substring(0,19).Replace('T',' ')
        $lines+='SHA-256: '+$cert.sha256
    }
    $lines+=''
    $lines+='Se han comprobado el recibo, las huellas y la cadena del perfil en disco. Para comprobar qué sirve el proceso, usa Verificar instalación.'
    return $lines -join [Environment]::NewLine
}
function Read-InstalledPfxPassword($Owner){
    $prompt=[Windows.Forms.Form]::new()
    try {
        $prompt.Text='Contraseña del archivo PFX'
        $prompt.Font=$Owner.Font; $prompt.AutoScaleMode='Dpi'; $prompt.FormBorderStyle='FixedDialog'
        $prompt.StartPosition='CenterParent'; $prompt.MinimizeBox=$false; $prompt.MaximizeBox=$false
        $prompt.ClientSize=[Drawing.Size]::new(394,130)
        $label=[Windows.Forms.Label]::new()
        $label.Location=[Drawing.Point]::new(12,12); $label.AutoSize=$true; $label.Text='Contraseña del PFX o P12 seleccionado'
        $box=[Windows.Forms.TextBox]::new()
        $box.Location=[Drawing.Point]::new(12,40); $box.Width=366; $box.UseSystemPasswordChar=$true
        $confirm=[Windows.Forms.Button]::new()
        $confirm.Location=[Drawing.Point]::new(150,83); $confirm.Size=[Drawing.Size]::new(112,32)
        $confirm.Text='Comprobar'; $confirm.DialogResult='OK'
        $cancel=[Windows.Forms.Button]::new()
        $cancel.Location=[Drawing.Point]::new(270,83); $cancel.Size=[Drawing.Size]::new(108,32)
        $cancel.Text='Cancelar'; $cancel.DialogResult='Cancel'
        $prompt.Controls.AddRange(@($label,$box,$confirm,$cancel)); $prompt.AcceptButton=$confirm; $prompt.CancelButton=$cancel
        $prompt.ActiveControl=$box
        if ($prompt.ShowDialog($Owner) -ne 'OK') {return $null}
        $secret=[Security.SecureString]::new()
        $characters=$box.Text.ToCharArray()
        try {
            foreach ($character in $characters) {$secret.AppendChar($character)}
            $secret.MakeReadOnly()
        } catch {$secret.Dispose(); throw}
        finally {[Array]::Clear($characters,0,$characters.Length)}
        return $secret
    } finally {if ($null -ne $box) {$box.Clear()}; $prompt.Dispose()}
}
function Format-InstalledImportPreview($Preview){
    if ($Preview.ok -eq $true -and $Preview.code -ceq 'preview_ok') {
        return (@('El PFX cumple la comprobación previa para este origen.',('SHA-256: '+$Preview.sha256),('Vencimiento UTC: '+$Preview.expiresUtc),
            'Revocación sin comprobar. El certificado activo sigue en uso.') -join [Environment]::NewLine)
    }
    $reasons=@{
        pfx_path_invalid='Selecciona un archivo local PFX o P12.'
        pfx_size_invalid='El tamaño del archivo está fuera del intervalo admitido.'
        pfx_invalid='Comprueba la contraseña y el formato del archivo.'
        pfx_private_key_required='Falta la clave privada del certificado de servidor.'
        pfx_multiple_keys='El archivo contiene varias claves privadas.'
        server_certificate_invalid='Comprueba la vigencia. El arranque requiere más de 24 horas restantes.'
        server_certificate_key_invalid='La clave del certificado no cumple los requisitos del servidor.'
        server_certificate_extensions_invalid='El certificado carece de las extensiones requeridas para HTTPS.'
        server_certificate_san_mismatch='El SAN no incluye el nombre o la IP del origen elegido.'
        certificate_chain_invalid='No se ha podido validar la cadena con las autoridades de confianza del equipo.'
        preview_unavailable='Comprueba que el operador de certificados de esta edición esté instalado.'
    }
    $reason=$reasons[[string]$Preview.code]
    if (-not $reason) {$reason='No se pudo completar la comprobación local.'}
    return 'Comprobación previa pendiente. '+$reason
}
function Show-InstalledImportPreview($Owner,[string]$ManagementPath){
    $receipt=Read-InstalledServerReceipt $ManagementPath
    $operators=Join-Path $receipt.codeRoot 'operators'
    $helper=Join-Path $operators 'server-install\RackClick.CertificateImport.ps1'
    foreach ($relative in @('server-install\RackClick.CertificateImport.ps1','server-install\RackClick.ServerRuntime.ps1','RackClick.Https.ps1','RackClick.Stage.ps1')) {
        Assert-InstalledProtectedCode (Join-Path $operators $relative) $receipt.codeRoot
    }
    . $helper
    $picker=[Windows.Forms.OpenFileDialog]::new(); $secret=$null
    try {
        $picker.Title='Comprobar un certificado para '+$receipt.publicOrigin
        $picker.Filter='Certificado PFX o P12 (*.pfx;*.p12)|*.pfx;*.p12'
        $picker.CheckFileExists=$true; $picker.Multiselect=$false; $picker.RestoreDirectory=$true
        if ($picker.ShowDialog($Owner) -ne 'OK') {return}
        $secret=Read-InstalledPfxPassword $Owner
        if ($null -eq $secret) {return}
        $result=Get-RackClickCertificateImportPreview -PfxPath $picker.FileName -Password $secret -PublicHost ([Uri]$receipt.publicOrigin).DnsSafeHost
        $message=Format-InstalledImportPreview $result
        $null=[Windows.Forms.MessageBox]::Show($Owner,$message,'Comprobar PFX','OK','Information')
    } finally {if ($null -ne $secret) {$secret.Dispose()}; $picker.Dispose()}
}
function Show-InstalledCertificates($Owner,[string]$ManagementPath){
    $receipt=Read-InstalledServerReceipt $ManagementPath
    $dialog=[Windows.Forms.Form]::new()
    try {
        $dialog.Text='Certificados HTTPS'; $dialog.Font=$Owner.Font; $dialog.AutoScaleMode='Dpi'
        $dialog.StartPosition='CenterParent'; $dialog.ClientSize=[Drawing.Size]::new(740,430); $dialog.MinimumSize=[Drawing.Size]::new(520,330)
        $dialog.Padding=[Windows.Forms.Padding]::new(12)
        $details=[Windows.Forms.TextBox]::new()
        $details.Multiline=$true; $details.ReadOnly=$true; $details.ScrollBars='Vertical'; $details.Dock='Fill'
        $details.AccessibleName='Identidad y vigencia de los certificados configurados'
        $actions=[Windows.Forms.FlowLayoutPanel]::new()
        $actions.Dock='Bottom'; $actions.AutoSize=$true; $actions.Padding=[Windows.Forms.Padding]::new(0,6,0,0)
        $save=[Windows.Forms.Button]::new(); $save.Text='Guardar CA pública'; $save.AutoSize=$true; $save.Enabled=$false
        $preview=[Windows.Forms.Button]::new(); $preview.Text='Comprobar PFX'; $preview.AutoSize=$true
        $close=[Windows.Forms.Button]::new(); $close.Text='Cerrar'; $close.AutoSize=$true; $close.DialogResult='Cancel'
        $actions.Controls.AddRange(@($save,$preview,$close))
        $dialog.Controls.Add($details); $dialog.Controls.Add($actions); $dialog.CancelButton=$close
        try {
            $info=Get-InstalledCertificateInfo $ManagementPath
            $details.Text=Format-InstalledCertificateInfo $info
            $save.Enabled=$true
        } catch {
            $details.Text='Origen configurado: '+$receipt.publicOrigin+[Environment]::NewLine+'No se pudieron validar los certificados públicos contra el perfil y el recibo. Comprueba los archivos y permisos de esta instancia.'
        }
        $save.Add_Click({
            $picker=[Windows.Forms.SaveFileDialog]::new()
            try {
                $picker.Title='Guardar CA pública en un archivo nuevo'
                $picker.Filter='Certificado público DER (*.cer)|*.cer'; $picker.DefaultExt='cer'; $picker.AddExtension=$true
                $picker.RestoreDirectory=$true; $picker.OverwritePrompt=$false
                $picker.FileName='RackClick-CA-'+$info.installationId.Substring(0,8)+'-'+$info.ca.sha256.Substring(0,12)+'.cer'
                if ($picker.ShowDialog($dialog) -ne 'OK') {return}
                $hash=Export-InstalledPublicCa $ManagementPath $picker.FileName $info.ca.sha256
                $message='CA pública guardada en '+$picker.FileName+[Environment]::NewLine+'SHA-256 verificado: '+$hash
                $null=[Windows.Forms.MessageBox]::Show($dialog,$message,'Certificados HTTPS','OK','Information')
            } catch {
                $message='No se pudo guardar la CA. Elige un archivo .cer nuevo y comprueba que la instalación conserva la misma CA.'
                if ($_.Exception.Message -ceq 'installed_certificate_write_unconfirmed') {
                    $message='Puede haber una copia incompleta en '+$picker.FileName+'. Antes de usarla, comprueba su SHA-256. Para repetir, elige otro archivo.'+[Environment]::NewLine+'SHA-256 esperado: '+$info.ca.sha256
                }
                $null=[Windows.Forms.MessageBox]::Show($dialog,$message,'Certificados HTTPS','OK','Error')
            } finally {$picker.Dispose()}
        })
        $preview.Add_Click({
            try {Show-InstalledImportPreview $dialog $ManagementPath}
            catch {$null=[Windows.Forms.MessageBox]::Show($dialog,'No se pudo abrir la comprobación previa. Comprueba el recibo y los operadores de esta edición.','Comprobar PFX','OK','Error')}
        })
        $null=$dialog.ShowDialog($Owner)
    } finally {$dialog.Dispose()}
}
if($FunctionsOnly){return}
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()
$panelForm=New-Object Windows.Forms.Form
$panelForm.Text='RackClick - Servidor instalado';$panelForm.Size=New-Object Drawing.Size(790,510);$panelForm.MinimumSize=$panelForm.Size;$panelForm.StartPosition='CenterScreen';$panelForm.AutoScaleMode='Dpi';$panelForm.Font=New-Object Drawing.Font('Segoe UI',10)
$panelHeader=New-Object Windows.Forms.Label;$panelHeader.Location=New-Object Drawing.Point(18,14);$panelHeader.Size=New-Object Drawing.Size(735,55);$panelHeader.Text='Abrir RackClick, consultar el acceso privado o verificar el arranque despues de reiniciar Windows. Este panel no instala otra instancia ni cambia contrasenas.';$panelForm.Controls.Add($panelHeader)
$panelChoose=New-Object Windows.Forms.ComboBox;$panelChoose.Location=New-Object Drawing.Point(18,75);$panelChoose.Size=New-Object Drawing.Size(735,28);$panelChoose.DropDownStyle='DropDownList';$panelForm.Controls.Add($panelChoose)
$panelDetails=New-Object Windows.Forms.Label;$panelDetails.Location=New-Object Drawing.Point(18,116);$panelDetails.Size=New-Object Drawing.Size(735,95);$panelDetails.Text='Selecciona una instalacion confirmada por su recibo privado.';$panelForm.Controls.Add($panelDetails)
$panelOpen=New-Object Windows.Forms.Button;$panelOpen.Text='Abrir RackClick';$panelOpen.Location=New-Object Drawing.Point(18,219);$panelOpen.Size=New-Object Drawing.Size(175,36);$panelOpen.Enabled=$false;$panelForm.Controls.Add($panelOpen)
$panelAccess=New-Object Windows.Forms.Button;$panelAccess.Text='Acceso privado';$panelAccess.Location=New-Object Drawing.Point(205,219);$panelAccess.Size=New-Object Drawing.Size(175,36);$panelAccess.Enabled=$false;$panelForm.Controls.Add($panelAccess)
$panelVerify=New-Object Windows.Forms.Button;$panelVerify.Text='Verificar instalacion';$panelVerify.Location=New-Object Drawing.Point(392,219);$panelVerify.Size=New-Object Drawing.Size(190,36);$panelVerify.Enabled=$false;$panelForm.Controls.Add($panelVerify)
$panelExport=New-Object Windows.Forms.Button;$panelExport.Text='Exportar backup';$panelExport.Location=New-Object Drawing.Point(594,219);$panelExport.Size=New-Object Drawing.Size(159,36);$panelExport.Enabled=$false;$panelForm.Controls.Add($panelExport)
$panelProgress=New-Object Windows.Forms.ProgressBar;$panelProgress.Location=New-Object Drawing.Point(18,270);$panelProgress.Size=New-Object Drawing.Size(735,23);$panelForm.Controls.Add($panelProgress)
$panelStatus=New-Object Windows.Forms.Label;$panelStatus.Location=New-Object Drawing.Point(18,307);$panelStatus.Size=New-Object Drawing.Size(735,86);$panelStatus.Text='No se ha verificado el reinicio. El 100% exige un arranque nuevo y comprobaciones actuales de servicio, HTTPS y backup. La adopcion final del producto sigue pendiente de QA.';$panelForm.Controls.Add($panelStatus)
$panelCertificates=New-Object Windows.Forms.Button
$panelCertificates.Location=New-Object Drawing.Point(18,400);$panelCertificates.Size=New-Object Drawing.Size(187,36)
$panelCertificates.Text='Certificados HTTPS';$panelCertificates.Enabled=$false;$panelForm.Controls.Add($panelCertificates)
$panelState=@{receipt=$null;process=$null;stdout='';exitCode=0;paths=@();verificationStartedUtc=''}
$panelTimer=New-Object Windows.Forms.Timer;$panelTimer.Interval=500
$panelChoose.Add_SelectedIndexChanged({
    $index=$panelChoose.SelectedIndex
    $hasSelection=$index -ge 0 -and $index -lt $panelState.paths.Count
    if($panelState.process -and $hasSelection){return}
    $panelState.receipt=$null;$panelOpen.Enabled=$false;$panelAccess.Enabled=$false;$panelVerify.Enabled=$false;$panelExport.Enabled=$false;$panelCertificates.Enabled=$false;$panelProgress.Value=0
    $panelDetails.Text=''
    if(-not $hasSelection){$panelStatus.Text='Selecciona una instalación para consultar sus datos y acciones.';return}
    try{
        $selected=$panelState.paths[$index];$receipt=Read-InstalledServerReceipt $selected;$panelState.receipt=$receipt
        $panelDetails.Text='URL: '+$receipt.publicOrigin+"`r`nServicio: "+$receipt.serviceName+"`r`nInstancia: "+$receipt.installationId
        $panelOpen.Enabled=$true;$panelAccess.Enabled=$true;$panelVerify.Enabled=$true;$panelExport.Enabled=$true;$panelCertificates.Enabled=$true;$panelProgress.Value=95
        $boot=(Get-CimInstance Win32_OperatingSystem -ErrorAction Stop).LastBootUpTime.ToUniversalTime().ToString('o')
        $registered=Get-InstalledRecordedVerification $receipt $boot ([DateTime]::UtcNow.ToString('o'))
        if($registered.status-ceq'recorded'){$panelStatus.Text='Reinicio registrado como verificado para este arranque. Pulsa Verificar instalacion para comprobar de nuevo el servicio, HTTPS y backup. El 100% exige esa comprobacion actual.'}
        elseif($registered.status-ceq'stale'){$panelStatus.Text='Hay una verificacion de un arranque anterior. Pulsa Verificar instalacion para comprobar este arranque.'}
        else{$panelStatus.Text='Instancia identificada. Pulsa Verificar instalacion para comprobar el arranque, servicio, HTTPS y backup. Si falta reiniciar Windows, la verificacion te lo indicara.'}
    }catch{$panelState.exitCode=1;$panelStatus.Text='No se pudo validar la instancia. Conserva sus archivos y el recibo; no la reinstales encima.'}
})
$panelOpen.Add_Click({
    try{$receipt=Read-InstalledServerReceipt $panelState.receipt.managementPath;Start-Process $receipt.publicOrigin}catch{[Windows.Forms.MessageBox]::Show('No se pudo validar la instalacion antes de abrir su URL.','RackClick','OK','Error')|Out-Null}
})
$panelCertificates.Add_Click({
    try {Show-InstalledCertificates $panelForm $panelState.receipt.managementPath}
    catch {$null=[Windows.Forms.MessageBox]::Show($panelForm,'No se pudo validar la instalación seleccionada.','Certificados HTTPS','OK','Error')}
})
$panelAccess.Add_Click({
    try{
        $receipt=Read-InstalledServerReceipt $panelState.receipt.managementPath;$file=Join-Path $receipt.managementPath 'admin-login.json'
        Assert-SetupNoReparse $file;Assert-SetupManagementAcl $file
        $null=Start-Process -FilePath "$env:SystemRoot\System32\notepad.exe" -ArgumentList (ConvertTo-SetupArgument $file)
    }catch{[Windows.Forms.MessageBox]::Show('No se pudo abrir el acceso privado. No copies contrasenas al chat ni cambies permisos de la carpeta.','RackClick','OK','Error')|Out-Null}
})
$panelExport.Add_Click({
    try{
        $receipt=Read-InstalledServerReceipt $panelState.receipt.managementPath
        $file=Join-Path $receipt.codeRoot 'operators\server-install\Export-RackClickServerBackup.ps1';Assert-InstalledProtectedCode $file $receipt.codeRoot
        $arguments=@('-NoProfile','-STA','-ExecutionPolicy','Bypass','-File',(ConvertTo-SetupArgument $file),'-ManagementPath',(ConvertTo-SetupArgument $receipt.managementPath))
        $null=Start-Process -FilePath "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -ArgumentList $arguments -WindowStyle Hidden
    }catch{[Windows.Forms.MessageBox]::Show('No se pudo iniciar la exportacion. Conserva el backup privado original.','RackClick','OK','Error')|Out-Null}
})
$panelVerify.Add_Click({
    $panelProgress.Value=95;$panelState.exitCode=1;$panelState.verificationStartedUtc=''
    try{
        $receipt=Read-InstalledServerReceipt $panelState.receipt.managementPath
        $run=[guid]::NewGuid().ToString('N');$panelState.stdout=Join-Path $receipt.managementPath ('verify-ui-'+$run+'.stdout.log')
        $stderr=Join-Path $receipt.managementPath ('verify-ui-'+$run+'.stderr.log')
        $arguments=@('-NoProfile','-NonInteractive','-ExecutionPolicy','Bypass','-File',(ConvertTo-SetupArgument (Join-Path $receipt.codeRoot 'operators\server-install\Test-RackClickServerAfterReboot.ps1')),'-ManagementPath',(ConvertTo-SetupArgument $receipt.managementPath))
        $panelState.verificationStartedUtc=[DateTime]::UtcNow.ToString('o')
        $panelState.process=Start-SetupUiTrackedProcess $arguments $receipt.managementPath $panelState.stdout $stderr
        $panelVerify.Enabled=$false;$panelChoose.Enabled=$false;$panelStatus.Text='Verificando reinicio, identidad del servicio, HTTPS y tarea de backup...';$panelTimer.Start()
    }catch{$panelState.exitCode=1;$panelStatus.Text='No se pudo iniciar la verificacion. Conserva el informe privado de la instancia.'}
})
$panelTimer.Add_Tick({
    if(-not $panelState.process -or -not (Test-SetupUiTrackedProcessComplete $panelState.process)){return}
    $panelTimer.Stop()
    try{
        if($null -eq $panelState.receipt){return}
        $receipt=Read-InstalledServerReceipt $panelState.receipt.managementPath
        Assert-SetupNoReparse $panelState.stdout;Assert-SetupManagementAcl $panelState.stdout
        $result=[IO.File]::ReadAllText($panelState.stdout)|ConvertFrom-Json -ErrorAction Stop
        $boot=(Get-CimInstance Win32_OperatingSystem -ErrorAction Stop).LastBootUpTime.ToUniversalTime().ToString('o')
        $nativeExit=Get-SetupUiTrackedExitCode $panelState.process
        if(Test-InstalledPostbootCompletion $receipt $result $nativeExit $boot ([DateTime]::UtcNow.ToString('o')) $panelState.verificationStartedUtc){
            $panelProgress.Value=100;$panelState.exitCode=0;$panelStatus.Text='100% de instalacion tecnica comprobada: reinicio real, servicio automatico, HTTPS y backup. Puedes continuar con las pruebas de interfaz. La adopcion del producto corresponde a Wascar.'
        }else{
            $panelProgress.Value=95;$panelState.exitCode=1;$code='postboot_result_not_confirmed'
            if($result.code -is [string] -and $result.code -cne 'postboot_verified' -and $result.code -cmatch '^postboot_[a-z0-9_]{1,90}$'){$code=$result.code}
            if($code-ceq'postboot_restart_not_observed'){$panelStatus.Text='Falta reiniciar Windows. Reinicia cuando te convenga, vuelve a abrir este panel y pulsa Verificar instalacion.'}else{$panelStatus.Text='Verificacion pendiente: '+$code+'. Informe privado: '+$receipt.managementPath}
        }
    }catch{$panelState.exitCode=1;$panelProgress.Value=95;$panelStatus.Text='No se pudo confirmar el resultado de la verificacion. Conserva los informes privados.'}
    finally{Close-SetupUiTrackedProcess $panelState.process;$panelState.process=$null;$panelVerify.Enabled=($null -ne $panelState.receipt);$panelChoose.Enabled=$true}
})
$panelForm.Add_FormClosing({param($sender,$eventArgs) if($panelState.process -and -not (Test-SetupUiTrackedProcessComplete $panelState.process)){$eventArgs.Cancel=$true;[Windows.Forms.MessageBox]::Show('Espera a que termine la verificacion antes de cerrar.','RackClick')|Out-Null}})
if($ValidateLayout){
    @{valid=$true;existingInstallPanel=$true;openInitiallyEnabled=$panelOpen.Enabled;accessInitiallyEnabled=$panelAccess.Enabled;verifyInitiallyEnabled=$panelVerify.Enabled;exportInitiallyEnabled=$panelExport.Enabled;certificatesInitiallyEnabled=$panelCertificates.Enabled;privilegedOperationsExecuted=0}|ConvertTo-Json -Compress
    $panelTimer.Dispose();$panelForm.Dispose();return
}
try{
    if($ManagementPath){$candidatePaths=@($ManagementPath)}else{
        $instances='C:\ProgramData\RackClick\Instances';Assert-SetupNoReparse $instances
        $candidatePaths=@()
        if([IO.Directory]::Exists($instances)){
            foreach($directory in @(Get-ChildItem -LiteralPath $instances -Directory -Force -ErrorAction Stop)){
                if($directory.Name-cmatch'^[a-f0-9-]{36}$'-and($directory.Attributes-band[IO.FileAttributes]::ReparsePoint)-eq0){$candidatePaths+=Join-Path $directory.FullName 'management'}
            }
        }
    }
    foreach($path in $candidatePaths){
        try{$receipt=Read-InstalledServerReceipt $path;$panelState.paths+=,$path;$null=$panelChoose.Items.Add(($receipt.serviceName+' / '+$receipt.publicOrigin+' / '+$receipt.installationId))}catch{}
    }
    if($panelChoose.Items.Count-gt0){$panelChoose.SelectedIndex=0;if($OpenPrivateAccess){$panelAccess.PerformClick()};if($VerifyInstallation){$panelVerify.PerformClick()}}else{$panelState.exitCode=1;$panelStatus.Text='No se encontro una instalacion confirmada con recibo, servicio y permisos validos. No se ha cambiado nada. Conserva las carpetas y los informes del intento anterior.'}
    $null=$panelForm.ShowDialog()
}finally{$panelTimer.Dispose();Close-SetupUiTrackedProcess $panelState.process;$panelForm.Dispose()}
exit $panelState.exitCode
