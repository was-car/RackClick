"""Windows integration of the private STDIN operator. Never prints input or stderr."""
import base64
import hashlib
import json
import os
from pathlib import Path
import subprocess
import unittest


ROOT = Path(__file__).resolve().parents[3]
BRIDGE = ROOT / "tools/windows/tls-lab/Invoke-RackClickDashboardCertificate.ps1"
MAX_PFX = 1_048_576


@unittest.skipUnless(os.name == "nt", "Windows PowerShell operator")
class DashboardCertificateOperatorTests(unittest.TestCase):
    def invoke(self, request, *, encoded=False):
        body = request if encoded else json.dumps(request).encode("utf-8")
        command = [str(Path(os.environ["SystemRoot"], "System32/WindowsPowerShell/v1.0/powershell.exe")),
                   "-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", str(BRIDGE)]
        result = subprocess.run(command, input=body, capture_output=True, timeout=55)
        self.assertTrue(not result.stderr, "operator wrote to stderr")
        self.assertEqual(len(result.stdout.splitlines()), 1)
        response = json.loads(result.stdout)
        self.assertEqual(result.returncode, 0 if response["ok"] else 1)
        return response

    def test_bad_requests_have_one_sanitized_response(self):
        prefix = {"operation": "preview", "pfxBase64": "AA==", "password": "unprinted-sentinel"}
        cases = [
            (b'not-json', "lab_request_invalid"),
            (b'{"operation":"preview","operation":"apply","password":"x","pfxBase64":"AA=="}', "lab_request_invalid"),
            (b'{"operation":"preview","password":{"x":"y"},"pfxBase64":"AA=="}', "lab_request_invalid"),
            (b'{"__type":"unused","operation":"preview","pfxBase64":"AA==","password":"s"}', "lab_request_invalid"),
            (dict(prefix, path="do-not-reflect-this-path"), "lab_request_invalid"),
            (dict(prefix, operation="do-not-reflect-this-verb"), "lab_request_invalid"),
            (dict(prefix, operation="apply"), "lab_request_invalid"),
            (dict(prefix, password=""), "lab_request_invalid"),
            (dict(prefix, password="x"*1025), "lab_request_invalid"),
            (dict(prefix, pfxBase64="!"), "pfx_invalid"),
            (dict(prefix, pfxBase64=base64.b64encode(bytes(MAX_PFX+1)).decode()), "pfx_size_invalid"),
        ]
        for request, code in cases:
            with self.subTest(expected=code):
                reply = self.invoke(request, encoded=isinstance(request, bytes))
                self.assertEqual(reply, {"ok": False, "code": code})

    @unittest.skipUnless(os.environ.get("RACKCLICK_HTTPS_LAB_TEST") == "1", "requires identified local TLS lab")
    def test_public_preview_and_rejections_preserve_lab(self):
        lab = Path(os.environ["LOCALAPPDATA"], "RackClick/EnsayoHTTPS")
        work = lab / "pki/cert-maintenance"
        def snapshot():
            return (hashlib.sha256((lab / "host/appsettings.json").read_bytes()).digest(),
                    sorted(p.name for p in work.iterdir()))
        before = snapshot()
        pki = lab / "pki"
        payload = base64.b64encode((pki / "ensayo-b.pfx").read_bytes()).decode("ascii")
        password = (pki / "ensayo-b.password.txt").read_text(encoding="utf-8-sig").rstrip("\r\n")
        candidate = hashlib.sha256((pki / "ensayo-b.cer").read_bytes()).hexdigest()
        request = {"operation": "preview", "pfxBase64": payload, "password": password}
        preview = self.invoke(request)
        self.assertTrue(preview["ok"], preview.get("code"))
        self.assertEqual(preview["code"], "preview_ok")
        self.assertEqual(preview["candidateSha256"], candidate)
        self.assertIn("RackClick", preview["issuer"])
        self.assertIn("RackClick", preview["subject"])
        self.assertLess(preview["notBeforeUtc"], preview["expiresUtc"])
        self.assertEqual(set(preview), {"ok", "code", "activeSha256", "candidateSha256",
                                        "subject", "issuer", "notBeforeUtc", "expiresUtc"})
        self.assertEqual(self.invoke(dict(request, password="unprinted-sentinel")),
                         {"ok": False, "code": "pfx_invalid"})
        self.assertEqual(self.invoke(dict(request, operation="apply", expectedActiveSha256="0"*64,
                                          expectedCandidateSha256=candidate)),
                         {"ok": False, "code": "lab_selection_changed"})
        self.assertTrue(before == snapshot(), "lab config or maintenance directory changed during read-only checks")


if __name__ == "__main__":
    unittest.main()
