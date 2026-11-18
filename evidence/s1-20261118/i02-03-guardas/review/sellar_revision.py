"""Hash the complete reviewer-owned folder after checking its verdict boundaries."""
import hashlib
import json
from pathlib import Path

folder = Path(__file__).resolve().parent
root = folder.parents[3]
read = lambda p: json.loads(p.read_text(encoding="utf-8-sig"))
digest = lambda p: hashlib.sha256(p.read_bytes()).hexdigest()
verification = read(folder / "VERIFICACION.json")
controls = read(folder / "CONTROLES-RESULTADO.json")
assert verification["criterionMet"] is True
assert verification["protocolOnly"] is True
assert verification["implementationClaimed"] is False
assert verification["runtimeUniversalGuardsImplemented"] is False
assert verification["scopeReductionApproved"] is False
assert verification["milestonesUnchanged"] is True
assert controls["passed"] == 6 and controls["failed"] == 0
assert controls["productTestsExecuted"] == 0
assert digest(root / "docs/CONTRATO-GUARDAS-INVERSAS-I02.md") == verification["reviewedContractSha256"]
assert digest(root / "docs/MATRIZ-GUARDAS-INVERSAS-I02.json") == verification["reviewedMatrixSha256"]
files = sorted((p for p in folder.rglob("*") if p.is_file() and p.name != "SHA256SUMS"), key=lambda p: p.relative_to(folder).as_posix())
lines = [f"{digest(p)}  {p.relative_to(folder).as_posix()}" for p in files]
(folder / "SHA256SUMS").write_text("\n".join(lines) + "\n", encoding="utf-8")
for line in (folder / "SHA256SUMS").read_text(encoding="utf-8").splitlines():
    expected, relative = line.split("  ", 1)
    assert digest(folder / relative) == expected
print(json.dumps({"hashedReviewFiles": len(files), "allReviewHashesVerified": True,
    "dictamenSha256": digest(folder / "DICTAMEN.md"), "verificationSha256": digest(folder / "VERIFICACION.json"),
    "manifestSha256": digest(folder / "SHA256SUMS"), "productTestsExecuted": 0}, indent=2))
