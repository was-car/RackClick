#requires -Version 5.1
param([string]$Capture='')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\..\windows\tls-lab\Show-RackClickLabCertificates.ps1') -FunctionsOnly
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class RackClickLabDialogTest {
    delegate bool Child(IntPtr w,IntPtr p);
    [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr w,uint code);
    [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr w,int id);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr w,Child f,IntPtr p);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr w,StringBuilder b,int n);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr w,uint msg,IntPtr a,IntPtr b);
    public static int Cancel(IntPtr owner,string before,string after) {
        var dlg=GetActiveWindow();
        if (GetWindow(dlg,4)!=owner || GetDlgItem(dlg,7)==IntPtr.Zero) return 0;
        bool seen=false;
        EnumChildWindows(dlg,delegate(IntPtr w,IntPtr p) {
            var text=new StringBuilder(2048);
            GetWindowText(w,text,text.Capacity);
            if (text.ToString().Contains(before) && text.ToString().Contains(after)) seen=true;
            return true;
        },IntPtr.Zero);
        PostMessage(dlg,0x111,(IntPtr)7,GetDlgItem(dlg,7)); // IDNO on this form's owned dialog
        return seen ? 1 : -1;
    }
}
'@
$context=Open-LabTlsContext
$active=Get-LabReferencePreview $context (Read-LabEndpointConfig $context).Kestrel.Endpoints.Lab.Certificate
$next=Get-LabReferencePreview $context (Get-LabExampleCertificate $context)
$before=(Get-FileHash -LiteralPath $context.config).Hash
$state=@{result=0}
$form=New-LabOperatorForm
$timer=[Windows.Forms.Timer]::new()
try {
    $form.Show()
    [Windows.Forms.Application]::DoEvents()
    $form.Controls['check'].PerformClick()
    $words=Get-LabOperatorWords 'ES'
    if ($form.Controls['status'].Text -cne $words.live) {throw 'real_check_button_failed'}
    if ($Capture) {
        $bitmap=[Drawing.Bitmap]::new($form.Width,$form.Height)
        try {
            $form.DrawToBitmap($bitmap,[Drawing.Rectangle]::new(0,0,$bitmap.Width,$bitmap.Height))
            $bitmap.Save($Capture,[Drawing.Imaging.ImageFormat]::Png)
        } finally { $bitmap.Dispose() }
    }
    $clock=[Diagnostics.Stopwatch]::StartNew()
    $timer.Interval=125
    $timer.Add_Tick({
        $state.result=[RackClickLabDialogTest]::Cancel($form.Handle,$active.sha256,$next.sha256)
        if ($state.result -ne 0) { $timer.Stop() }
        if ($clock.Elapsed.TotalSeconds -gt 15) { $timer.Stop(); $form.Close() }
    })
    $timer.Start()
    $form.Controls['example'].PerformClick()
    if ($state.result -ne 1 -or $before -cne (Get-FileHash -LiteralPath $context.config).Hash) {
        throw 'real_confirmation_cancel_failed'
    }
    $peer=Wait-LabTlsReady $context $active.sha256 2
    [pscustomobject]@{buttons=@('check','example');displayedBothPins=$true;cancelPreservedConfiguration=$true;
        result=$peer} | ConvertTo-Json -Depth 3
} finally { $timer.Dispose(); $form.Dispose() }
