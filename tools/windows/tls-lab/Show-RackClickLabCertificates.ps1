#requires -Version 5.1
param([switch]$FunctionsOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'RackClick.LabCertificates.ps1')
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()

function Get-LabOperatorWords([string]$Language) {
    $words=@{
        title=@('Cambiar certificado HTTPS del laboratorio','Change the lab HTTPS certificate','HTTPS-Zertifikat des Labors ändern')
        origin=@('Origen del laboratorio','Lab origin','Adresse des Labors')
        configured=@('Certificado configurado · SHA-256','Configured certificate · SHA-256','Konfiguriertes Zertifikat · SHA-256')
        live=@('HTTPS confirmado. Servidor disponible.','HTTPS verified. Server ready.','HTTPS geprüft. Server bereit.')
        example=@('Usar otro certificado de ejemplo…','Use alternate sample certificate…','Anderes Beispielzertifikat verwenden…')
        personal=@('Elegir mi PFX/P12…','Choose my PFX/P12…','Eigene PFX/P12 wählen…')
        restore=@('Restaurar el certificado anterior…','Restore previous certificate…','Vorheriges Zertifikat wiederherstellen…')
        check=@('Comprobar HTTPS','Check HTTPS','HTTPS prüfen')
        password=@('Contraseña del archivo seleccionado','Password for the selected file','Passwort der gewählten Datei')
        ok=@('Continuar','Continue','Weiter')
        cancel=@('Cancelar','Cancel','Abbrechen')
        confirm=@('¿Aplicar este certificado?','Apply this certificate?','Dieses Zertifikat anwenden?')
        confirmRestore=@('¿Restaurar este certificado?','Restore this certificate?','Dieses Zertifikat wiederherstellen?')
        before=@('SHA-256 actual','Current SHA-256','Aktueller SHA-256')
        after=@('SHA-256 seleccionado','Selected SHA-256','Gewählter SHA-256')
        expires=@('Válido hasta (UTC)','Valid until (UTC)','Gültig bis (UTC)')
        changed=@('Cambio confirmado por HTTPS.','Certificate change verified over HTTPS.','Zertifikatwechsel über HTTPS bestätigt.')
        restored=@('Restauración confirmada por HTTPS.','Restore verified over HTTPS.','Wiederherstellung über HTTPS bestätigt.')
        unavailable=@('Inicia el laboratorio de RackClick y vuelve a comprobar HTTPS.','Start the RackClick lab and check HTTPS again.','RackClick-Labor starten und HTTPS erneut prüfen.')
        profile=@('Revisa la clave RSA (3072 bits), la vigencia, el uso TLS de servidor y el SAN para 127.0.0.1.','Check RSA key (3072 bits), validity, TLS server usage and SAN for 127.0.0.1.','RSA-Schlüssel (3072 Bit), Gültigkeit, TLS-Serververwendung und SAN für 127.0.0.1 prüfen.')
        invalid=@('Comprueba el archivo PFX/P12 y su contraseña.','Check the PFX/P12 file and its password.','PFX/P12-Datei und ihr Passwort prüfen.')
        chain=@('La cadena debe terminar en la CA de este laboratorio o en una CA de confianza del equipo. Incluye los intermediarios en el PFX.','The chain must reach the lab CA or a trusted machine root. Include intermediates in the PFX.','Die Kette muss zur Labor-CA oder einer vertrauenswürdigen Stamm-CA des Computers führen. Zwischenzertifikate in die PFX aufnehmen.')
        undo=@('El cambio ha fallado. El certificado anterior responde de nuevo por HTTPS.','Change failed. The previous certificate is serving HTTPS again.','Wechsel fehlgeschlagen. Das vorherige Zertifikat antwortet wieder über HTTPS.')
        pending=@('Hay una recuperación pendiente. Inicia el laboratorio y pulsa restaurar.','Recovery pending. Start the lab and use Restore.','Wiederherstellung ausstehend. Labor starten und Wiederherstellen wählen.')
        stale=@('La selección ha cambiado o el certificado ya está activo. Vuelve a comprobar HTTPS.','Selection changed or certificate already active. Check HTTPS again.','Auswahl geändert oder Zertifikat bereits aktiv. HTTPS erneut prüfen.')
        none=@('Todavía no hay una copia anterior.','There is no previous copy yet.','Es ist noch keine vorherige Kopie vorhanden.')
        failed=@('Operación sin confirmar. Comprueba el laboratorio y sus permisos.','Operation unconfirmed. Check the lab and its permissions.','Vorgang unbestätigt. Labor und Berechtigungen prüfen.')
    }
    $i=@('ES','EN','DE').IndexOf($Language)
    if ($i -lt 0) { $i=0 }
    $map=@{}
    foreach ($key in $words.Keys) { $map[$key]=$words[$key][$i] }
    return $map
}

function Get-LabOperatorError($Words,[string]$Code) {
    switch -Regex ($Code) {
        '^lab_not_prepared$|^lab_https_unconfirmed$' { return $Words.unavailable }
        '^certificate_chain_invalid$' { return $Words.chain }
        '^server_certificate_' { return $Words.profile }
        '^pfx_' { return $Words.invalid }
        '^lab_change_failed_restored$' { return $Words.undo }
        '^lab_recovery_required$' { return $Words.pending }
        '^lab_selection_changed$|^lab_certificate_already_active$' { return $Words.stale }
        '^lab_no_recovery$' { return $Words.none }
        default { return $Words.failed }
    }
}

function Read-LabOperatorPassword($Owner,$Words) {
    $dialog=[Windows.Forms.Form]::new()
    try {
        $dialog.Text=$Words.password
        $dialog.StartPosition='CenterParent'
        $dialog.FormBorderStyle='FixedDialog'
        $dialog.MaximizeBox=$false
        $dialog.MinimizeBox=$false
        $dialog.ClientSize=[Drawing.Size]::new(420,92)
        $box=[Windows.Forms.TextBox]::new()
        $box.AccessibleName=$Words.password
        $box.UseSystemPasswordChar=$true
        $box.SetBounds(14,12,390,25)
        $dialog.Controls.Add($box)
        $yes=[Windows.Forms.Button]::new()
        $yes.Text=$Words.ok
        $yes.SetBounds(185,52,105,30)
        $yes.DialogResult='OK'
        $dialog.Controls.Add($yes)
        $cancel=[Windows.Forms.Button]::new()
        $cancel.Text=$Words.cancel
        $cancel.SetBounds(300,52,105,30)
        $cancel.DialogResult='Cancel'
        $dialog.Controls.Add($cancel)
        $dialog.AcceptButton=$yes
        $dialog.CancelButton=$cancel
        if ($dialog.ShowDialog($Owner) -eq 'OK' -and $box.Text.Length -gt 0) {
            return (ConvertTo-SecureString $box.Text -AsPlainText -Force)
        }
    } finally { if ($box) { $box.Clear() }; $dialog.Dispose() }
}

function Update-LabOperator($Form,[string]$Action) {
    $words=Get-LabOperatorWords $Form.Controls['language'].SelectedItem
    $Form.Text=$words.title
    $Form.Controls['origin'].Text=$words.origin+'   https://127.0.0.1:43872'
    foreach ($name in @('check','example','personal','restore','configured')) { $Form.Controls[$name].Text=$words[$name] }
    $pinBox=$Form.Controls['pin']
    $status=$Form.Controls['status']
    $status.Text=''
    $Form.UseWaitCursor=$true
    $secret=$null
    try {
        $ctx=Open-LabTlsContext
        if ($Action -ceq 'restore') {
            $record=Get-LabRestoreRecord $ctx
            $pin=$record.data.previousPin
            $message=$words.confirmRestore+"`r`n`r`n"+$words.after+"`r`n"+$pin
            if ([Windows.Forms.MessageBox]::Show($Form,$message,$words.title,'YesNo','Question','Button2') -ne 'Yes') { return }
            $receipt=Invoke-LabTlsRestore $ctx $pin
            $pinBox.Text=$receipt.sha256
            $status.Text=$words.restored
            return
        }
        $before=Get-LabReferencePreview $ctx (Read-LabEndpointConfig $ctx).Kestrel.Endpoints.Lab.Certificate
        $pinBox.Text=$before.sha256
        $null=Wait-LabTlsReady $ctx $before.sha256 2
        $status.Text=$words.live
        if ([IO.File]::Exists((Join-Path $ctx.work 'pending.json'))) { throw 'lab_recovery_required' }
        if ($Action -ceq 'check') { return }
        $useExample=$Action -ceq 'example'
        $path=$null
        if ($useExample) {
            $preview=Get-LabReferencePreview $ctx (Get-LabExampleCertificate $ctx)
        } else {
            $picker=[Windows.Forms.OpenFileDialog]::new()
            try {
                $picker.Filter='PKCS #12 (*.pfx, *.p12)|*.pfx;*.p12'
                $picker.RestoreDirectory=$true
                if ($picker.ShowDialog($Form) -ne 'OK') { return }
                $path=$picker.FileName
            } finally { $picker.Dispose() }
            $secret=Read-LabOperatorPassword $Form $words
            if ($null -eq $secret) { return }
            $preview=Get-LabTlsPreview $ctx $path $secret
        }
        $message=$words.confirm+"`r`n`r`n"+$words.before+"`r`n"+$before.sha256+"`r`n`r`n"+$words.after+"`r`n"+$preview.sha256+"`r`n`r`n"+$words.expires+'   '+$preview.expiresUtc
        if ([Windows.Forms.MessageBox]::Show($Form,$message,$words.title,'YesNo','Question','Button2') -ne 'Yes') { return }
        $receipt=Invoke-LabTlsChange $ctx $path $secret $preview.sha256 $before.sha256 -Example:$useExample
        $pinBox.Text=$receipt.sha256
        $status.Text=$words.changed
    } catch { $status.Text=Get-LabOperatorError $words $_.Exception.Message }
    finally {
        if ($secret) { $secret.Dispose() }
        $Form.UseWaitCursor=$false
    }
}

function New-LabOperatorForm {
    $form=[Windows.Forms.Form]::new()
    $form.StartPosition='CenterScreen'
    $form.ClientSize=[Drawing.Size]::new(710,328)
    $form.Font=[Drawing.Font]::new('Segoe UI',10)
    $form.FormBorderStyle='FixedDialog'
    $form.MaximizeBox=$false
    $language=[Windows.Forms.ComboBox]::new()
    $language.Name='language'
    $language.AccessibleName='Idioma / Language / Sprache'
    $language.DropDownStyle='DropDownList'
    $language.SetBounds(623,14,69,28)
    $language.Items.AddRange(@('ES','EN','DE'))
    $language.SelectedIndex=0
    $form.Controls.Add($language)
    foreach ($row in @(@('origin',14),@('configured',55),@('status',259))) {
        $label=[Windows.Forms.Label]::new()
        $label.Name=$row[0]
        $label.SetBounds(18,$row[1],$(if ($row[0] -eq 'origin') {580} else {674}),58)
        if ($row[0] -ne 'status') { $label.Height=26 }
        $form.Controls.Add($label)
    }
    $pin=[Windows.Forms.TextBox]::new()
    $pin.Name='pin'
    $pin.AccessibleName='SHA-256'
    $pin.ReadOnly=$true
    $pin.Font=[Drawing.Font]::new('Consolas',10)
    $pin.SetBounds(18,83,674,28)
    $form.Controls.Add($pin)
    foreach ($row in @(@('example',18,130),@('personal',360,130),@('restore',18,185),@('check',360,185))) {
        $button=[Windows.Forms.Button]::new()
        $button.Name=$row[0]
        $button.SetBounds($row[1],$row[2],332,45)
        $button.Add_Click({param($sender,$eventArgs) Update-LabOperator $sender.FindForm() $sender.Name})
        $form.Controls.Add($button)
    }
    $language.Add_SelectedIndexChanged({param($sender,$eventArgs) Update-LabOperator $sender.FindForm() 'check'})
    $form.Add_Shown({param($sender,$eventArgs) Update-LabOperator $sender 'check'})
    return $form
}

if (-not $FunctionsOnly) {
    $window=New-LabOperatorForm
    try { $null=$window.ShowDialog() } finally { $window.Dispose() }
}
