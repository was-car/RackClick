#requires -Version 5.1
# Synthetic descriptors only; no access rule is applied to a file or directory.
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\..\windows\tls-lab\RackClick.LabCertificates.ps1')
$allow=@('S-1-5-18','S-1-5-32-544')
$valid=[Security.AccessControl.RawSecurityDescriptor]::new('O:SYG:SYD:(A;;FA;;;SY)(A;;FA;;;BA)')
$public=[Security.AccessControl.RawSecurityDescriptor]::new('O:SYG:SYD:(A;;FA;;;SY)(A;;FR;;;WD)')
$callback=[Security.AccessControl.RawSecurityDescriptor]::new($valid.GetSddlForm('All'))
$callback.DiscretionaryAcl.InsertAce(0,[Security.AccessControl.CommonAce]::new('None','AccessAllowed',1,[Security.Principal.SecurityIdentifier]::new('S-1-1-0'),$true,$null))
$owner=[Security.AccessControl.RawSecurityDescriptor]::new('O:WDG:SYD:(A;;FA;;;SY)')
$unrestricted=[Security.AccessControl.RawSecurityDescriptor]::new('O:SYG:SY')
$denied=[Security.AccessControl.RawSecurityDescriptor]::new('O:SYG:SYD:(D;;FW;;;WD)(A;;FA;;;SY)')
foreach ($good in @($valid,$denied)) { Assert-LabTlsDescriptor $good $allow }
foreach ($bad in @($public,$callback,$owner,$unrestricted)) {
    $rejected=$false
    try { Assert-LabTlsDescriptor $bad $allow } catch { $rejected=$_.Exception.Message -ceq 'lab_private_acl_required' }
    if (-not $rejected) { throw 'untrusted_descriptor_accepted' }
}
[pscustomobject]@{passed=6;scope='synthetic_private_descriptors';result='pass'} | ConvertTo-Json -Compress
