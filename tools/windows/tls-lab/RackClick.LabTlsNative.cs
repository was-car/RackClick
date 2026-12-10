using System;
using System.ComponentModel;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

public static class RackClickLabTls {
    [StructLayout(LayoutKind.Sequential)] struct EngineConfig {
        public int size;
        public IntPtr root, trust, other;
        public int count;
        public IntPtr stores;
        public uint flags, timeout, cache, cycles;
        public IntPtr exclusiveRoot, people;
        public uint exclusiveFlags;
    }

    [DllImport("crypt32.dll", SetLastError=true)]
    static extern bool CertCreateCertificateChainEngine(ref EngineConfig config, out IntPtr engine);
    [DllImport("crypt32.dll")] public static extern void CertFreeCertificateChainEngine(IntPtr engine);

    public static IntPtr OpenEngine(X509Store roots) {
        var config = new EngineConfig();
        config.size = Marshal.SizeOf(typeof(EngineConfig));
        config.exclusiveRoot = roots.StoreHandle;
        IntPtr engine;
        if (!CertCreateCertificateChainEngine(ref config, out engine)) throw new Win32Exception();
        return engine;
    }

    static string Pin(X509Certificate certificate) {
        using (var hash = SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(certificate.GetRawCertData())).Replace("-", "").ToLowerInvariant();
    }

    // The leaf was validated independently before activation. Check the actual connection:
    // exact pin, SAN accepted by Schannel, and machine trust or the fixed lab CA.
    static bool Verify(X509Certificate peer, X509Chain supplied, SslPolicyErrors errors,
                       string expected, X509Certificate2 labRoot) {
        if (peer == null || Pin(peer) != expected) return false;
        if (errors == SslPolicyErrors.None) return true;
        if (errors != SslPolicyErrors.RemoteCertificateChainErrors || supplied == null) return false;
        using (var leaf = new X509Certificate2(peer))
        using (var chain = new X509Chain()) {
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            chain.ChainPolicy.VerificationFlags = X509VerificationFlags.AllowUnknownCertificateAuthority;
            chain.ChainPolicy.ApplicationPolicy.Add(new Oid("1.3.6.1.5.5.7.3.1"));
            chain.ChainPolicy.ExtraStore.Add(labRoot);
            foreach (var e in supplied.ChainElements) chain.ChainPolicy.ExtraStore.Add(e.Certificate);
            if (!chain.Build(leaf) || chain.ChainElements.Count < 2) return false;
            foreach (var s in chain.ChainStatus)
                if (s.Status != X509ChainStatusFlags.UntrustedRoot && s.Status != X509ChainStatusFlags.NoError) return false;
            return Pin(chain.ChainElements[chain.ChainElements.Count-1].Certificate) == Pin(labRoot);
        }
    }

    public static string ReadReady(Uri origin, string expected, X509Certificate2 root) {
        if (origin.AbsoluteUri != "https://127.0.0.1:43872/") throw new ArgumentException("lab_origin_invalid");
        var request = (HttpWebRequest)WebRequest.Create(new Uri(origin, "/health/ready"));
        request.Proxy = null;
        request.AllowAutoRedirect = false;
        request.Timeout = 2200;
        request.ReadWriteTimeout = 2200;
        request.KeepAlive = false;
        request.ConnectionGroupName = Guid.NewGuid().ToString("N");
        bool observed = false;
        request.ServerCertificateValidationCallback = (s, cert, chain, errors) =>
            observed = Verify(cert, chain, errors, expected, root);
        try {
            using (var response = (HttpWebResponse)request.GetResponse())
            using (var body = new StreamReader(response.GetResponseStream())) {
                if (!observed || response.StatusCode != HttpStatusCode.OK) throw new IOException("lab_https_failed");
                char[] buffer = new char[4097];
                int count = body.ReadBlock(buffer, 0, buffer.Length);
                if (count == buffer.Length) throw new IOException("lab_health_invalid");
                return new string(buffer, 0, count);
            }
        } finally {
            request.Abort();
            request.ServicePoint.CloseConnectionGroup(request.ConnectionGroupName);
        }
    }
}
