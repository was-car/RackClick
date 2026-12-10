#requires -Version 5.1
# Read-only administrative preview. Importing the script only defines functions.
function Initialize-RackClickPreviewNative {
    if ('RackClickCertificatePreviewNative' -as [type]) { return }
    Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Text;
using System.Security;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Win32.SafeHandles;

public static class RackClickCertificatePreviewNative {
    [StructLayout(LayoutKind.Sequential)] struct Blob { public int size; public IntPtr bytes; }
    [StructLayout(LayoutKind.Sequential)] struct EnhancedUsage { public uint count; public IntPtr identifiers; }
    [StructLayout(LayoutKind.Sequential)] struct UsageMatch { public uint matchType; public EnhancedUsage usage; }
    // Wincrypt.h permits the original CERT_CHAIN_PARA (without optional fields).
    [StructLayout(LayoutKind.Sequential)] struct ChainParameters { public int size; public UsageMatch requested; }
    [StructLayout(LayoutKind.Sequential)] struct FileInfo {
        public uint attributes, creationLow, creationHigh, accessLow, accessHigh, writeLow, writeHigh,
                    volume, sizeHigh, sizeLow, links, indexHigh, indexLow;
    }
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern uint GetFinalPathNameByHandle(SafeFileHandle file, StringBuilder path, uint length, uint flags);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool GetFileInformationByHandle(SafeFileHandle file, out FileInfo info);
    [DllImport("crypt32.dll", SetLastError=true)] static extern IntPtr PFXImportCertStore(ref Blob blob, IntPtr password, uint flags);
    [DllImport("crypt32.dll")] static extern bool CertCloseStore(IntPtr store, uint flags);
    [DllImport("crypt32.dll", SetLastError=true)]
    static extern bool CertGetCertificateChain(IntPtr engine, IntPtr cert, IntPtr time, IntPtr extraStore,
        ref ChainParameters parameters, uint flags, IntPtr reserved, out IntPtr chain);
    [DllImport("crypt32.dll")] static extern void CertFreeCertificateChain(IntPtr chain);

    public static bool IsSelectedRegularFile(FileStream stream, string fullPath) {
        FileInfo info;
        var path = new StringBuilder(32768);
        uint count = GetFinalPathNameByHandle(stream.SafeFileHandle, path, (uint)path.Capacity, 0);
        return count > 0 && count < path.Capacity &&
            String.Equals(path.ToString(), @"\\?\" + fullPath, StringComparison.OrdinalIgnoreCase) &&
            GetFileInformationByHandle(stream.SafeFileHandle, out info) &&
            (info.attributes & (uint)(FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0 && info.links == 1;
    }

    // X509Certificate2Collection on .NET Framework has no SecureString overload.
    // These are the Windows flags used by .NET for X509KeyStorageFlags.EphemeralKeySet.
    public static X509Store OpenEphemeralPfx(byte[] bytes, SecureString password) {
        const uint AlwaysCngKsp = 0x200, NoPersistKey = 0x8000;
        GCHandle pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        IntPtr clear = IntPtr.Zero, store = IntPtr.Zero;
        try {
            clear = Marshal.SecureStringToGlobalAllocUnicode(password);
            Blob blob = new Blob { size = bytes.Length, bytes = pinned.AddrOfPinnedObject() };
            store = PFXImportCertStore(ref blob, clear, AlwaysCngKsp | NoPersistKey);
            if (store == IntPtr.Zero) throw new Win32Exception();
            return new X509Store(store); // duplicates the memory-store handle
        } finally {
            if (store != IntPtr.Zero) CertCloseStore(store, 0);
            if (clear != IntPtr.Zero) Marshal.ZeroFreeGlobalAllocUnicode(clear);
            pinned.Free();
        }
    }

    public static X509Chain BuildOfflineServerChain(IntPtr engine, X509Certificate2 leaf, X509Store extra) {
        const uint CacheOnly = 4, DisableRootUpdate = 0x100, DisableAia = 0x2000;
        IntPtr oid = Marshal.StringToHGlobalAnsi("1.3.6.1.5.5.7.3.1");
        IntPtr ids = IntPtr.Zero, chain = IntPtr.Zero;
        try {
            ids = Marshal.AllocHGlobal(IntPtr.Size);
            Marshal.WriteIntPtr(ids, oid);
            ChainParameters parameters = new ChainParameters();
            parameters.size = Marshal.SizeOf(typeof(ChainParameters));
            parameters.requested.usage.count = 1;
            parameters.requested.usage.identifiers = ids;
            if (!CertGetCertificateChain(engine, leaf.Handle, IntPtr.Zero, extra.StoreHandle,
                    ref parameters, CacheOnly | DisableRootUpdate | DisableAia, IntPtr.Zero, out chain))
                throw new Win32Exception();
            return new X509Chain(chain); // duplicates the chain context
        } finally {
            if (chain != IntPtr.Zero) CertFreeCertificateChain(chain);
            if (ids != IntPtr.Zero) Marshal.FreeHGlobal(ids);
            Marshal.FreeHGlobal(oid);
            GC.KeepAlive(leaf);
            GC.KeepAlive(extra);
        }
    }
}
'@
}

function Get-RackClickPreviewValidators {
    # Same pattern as Set-RackClickInstanceNetwork. Read only the pure validators
    # from the installed edition. Do not initialize its runtime or open its profile.
    $sources=@{
        'RackClick.ServerRuntime.ps1'=@('Stop-ServerCheck','Assert-ServerCertificate')
        '..\RackClick.Https.ps1'=@('Stop-HttpsProfileCheck','Get-HttpsDerElement','Get-HttpsBytesSha256')
        '..\RackClick.Stage.ps1'=@('Stop-StageCheck','Get-StageLocalPath','Assert-StageNoReparse')
    }
    foreach ($path in $sources.Keys) {
        $tokens=$null; $errors=$null
        $tree=[Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot $path),[ref]$tokens,[ref]$errors)
        if ($errors.Count) { throw 'preview_unavailable' }
        foreach ($name in $sources[$path]) {
            $definitions=@($tree.EndBlock.Statements | Where-Object {
                $_ -is [Management.Automation.Language.FunctionDefinitionAst] -and $_.Name -ceq $name
            })
            if ($definitions.Count -ne 1) { throw 'preview_unavailable' }
            [scriptblock]::Create($definitions[0].Extent.Text)
        }
    }
}

function Get-RackClickPreviewTrust {
    $roots=[Security.Cryptography.X509Certificates.X509Store]::new('Root','LocalMachine')
    try { $roots.Open([Security.Cryptography.X509Certificates.OpenFlags]'ReadOnly, OpenExistingOnly') }
    catch { $roots.Dispose(); throw }
    return [pscustomobject]@{engine=[IntPtr]1;roots=$roots} # HCCE_LOCAL_MACHINE
}

function Get-RackClickCertificateImportPreview {
    param([string]$PfxPath,[Security.SecureString]$Password,[string]$PublicHost,
          [byte[]]$PfxBytes,[switch]$IncludePublicIdentity)
    $ErrorActionPreference='Stop'
    $result=[pscustomobject][ordered]@{
        ok=$false; code='preview_unavailable'; sha256=''; expiresUtc=''; chainStatus=[string[]]@(); revocation='not_checked'
    }
    $stream=$null; $bytes=$null; $store=$null; $bag=$null; $chain=$null; $trust=$null
    $privateKey=$null; $publicKey=$null; $rootCopies=$null
    try {
        foreach ($definition in Get-RackClickPreviewValidators) { . $definition }
        Initialize-RackClickPreviewNative
        if ($PSBoundParameters.ContainsKey('PfxBytes')) {
            $result.code='pfx_size_invalid'
            if ($PfxPath -or $null -eq $PfxBytes -or $PfxBytes.Length -lt 1 -or $PfxBytes.Length -gt 1048576) { return $result }
            $stream=[IO.MemoryStream]::new($PfxBytes,$false)
        } else {
            $result.code='pfx_path_invalid'
            $path=Get-StageLocalPath $PfxPath
            if ([IO.Path]::GetExtension($path) -notin @('.pfx','.p12')) { return $result }
            Assert-StageNoReparse $path
            $stream=[IO.File]::Open($path,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::Read)
            if (-not [RackClickCertificatePreviewNative]::IsSelectedRegularFile($stream,$path)) { return $result }
        }
        $result.code='pfx_size_invalid'
        if ($stream.Length -lt 1 -or $stream.Length -gt 1048576) { return $result }
        $bytes=[byte[]]::new([int]$stream.Length)
        $reader=[IO.BinaryReader]::new($stream)
        try {
            $read=0
            while ($read -lt $bytes.Length) {
                $n=$reader.Read($bytes,$read,$bytes.Length-$read)
                if ($n -eq 0) { return $result }
                $read+=$n
            }
        } finally { $reader.Dispose() }
        $result.code='pfx_invalid'
        if ($null -eq $Password -or $Password.Length -eq 0) { return $result }
        $store=[RackClickCertificatePreviewNative]::OpenEphemeralPfx($bytes,$Password)
        $bag=$store.Certificates
        if ($bag.Count -gt 32) { $result.code='pfx_size_invalid'; return $result }
        $leaves=@($bag | Where-Object HasPrivateKey)
        if ($leaves.Count -eq 0) { $result.code='pfx_private_key_required'; return $result }
        if ($leaves.Count -ne 1) { $result.code='pfx_multiple_keys'; return $result }
        $leaf=$leaves[0]
        $result.sha256=Get-HttpsBytesSha256 $leaf.RawData
        $result.expiresUtc=$leaf.NotAfter.ToUniversalTime().ToString('o')
        $result.code='server_certificate_extensions_invalid'
        $san=@($leaf.Extensions | Where-Object {$_.Oid.Value -ceq '2.5.29.17'})
        if ($san.Count -ne 1) { return $result }
        $seq=Get-HttpsDerElement $san[0].RawData 0 48
        if ($seq.total -ne $san[0].RawData.Length) { return $result }
        if ([Uri]::CheckHostName($PublicHost) -notin @([UriHostNameType]::Dns,[UriHostNameType]::IPv4)) {
            $result.code='server_certificate_san_mismatch'; return $result
        }
        try { $null=Assert-ServerCertificate $leaf $PublicHost }
        catch {
            $code=$_.Exception.Data['serverCode']
            if ($code -in @('server_certificate_invalid','server_certificate_extensions_invalid',
                            'server_certificate_key_invalid','server_certificate_san_mismatch')) { $result.code=$code }
            return $result
        }
        $result.code='server_certificate_key_invalid'
        $privateKey=[Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPrivateKey($leaf)
        $publicKey=[Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPublicKey($leaf)
        $challenge=[guid]::NewGuid().ToByteArray()
        $algorithm=[Security.Cryptography.HashAlgorithmName]::SHA256
        $padding=[Security.Cryptography.RSASignaturePadding]::Pkcs1
        $signature=$privateKey.SignData($challenge,$algorithm,$padding)
        if (-not $publicKey.VerifyData($challenge,$signature,$algorithm,$padding)) { return $result }
        $result.code='preview_unavailable'
        $trust=Get-RackClickPreviewTrust
        $chain=[RackClickCertificatePreviewNative]::BuildOfflineServerChain($trust.engine,$leaf,$store)
        $result.chainStatus=[string[]]@($chain.ChainStatus | ForEach-Object {$_.Status.ToString()})
        $result.code='certificate_chain_invalid'
        if ($result.chainStatus.Count -or $chain.ChainElements.Count -lt 2) { return $result }
        $anchor=$chain.ChainElements[$chain.ChainElements.Count-1].Certificate
        $rootCopies=$trust.roots.Certificates
        $anchorPin=Get-HttpsBytesSha256 $anchor.RawData
        $matched=$false
        foreach ($rootCert in $rootCopies) {
            if ($rootCert.Thumbprint -ceq $anchor.Thumbprint -and (Get-HttpsBytesSha256 $rootCert.RawData) -ceq $anchorPin) {
                $matched=$true; break
            }
        }
        if (-not $matched) { $result.chainStatus=@('UntrustedRoot'); return $result }
        if ($IncludePublicIdentity) {
            $result | Add-Member -NotePropertyMembers @{
                subject=$leaf.Subject;issuer=$leaf.Issuer;notBeforeUtc=$leaf.NotBefore.ToUniversalTime().ToString('o')
            }
        }
        $result.code='preview_ok'; $result.ok=$true
        return $result
    } catch { return $result }
    finally {
        if ($privateKey) { $privateKey.Dispose() }
        if ($publicKey) { $publicKey.Dispose() }
        foreach ($cert in $rootCopies) { $cert.Dispose() }
        if ($chain) {
            foreach ($element in $chain.ChainElements) { $element.Certificate.Dispose() }
            $chain.Dispose()
        }
        if ($trust) { $trust.roots.Dispose() }
        foreach ($cert in $bag) { $cert.Dispose() }
        if ($store) { $store.Dispose() }
        if ($bytes) { [Array]::Clear($bytes,0,$bytes.Length) }
        if ($stream) { $stream.Dispose() }
    }
}
