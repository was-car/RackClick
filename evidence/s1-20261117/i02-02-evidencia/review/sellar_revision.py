"""Seal only this independent-review directory; never touch product or ledger."""
import hashlib
import json
from datetime import datetime, timezone
from pathlib import Path

here = Path(__file__).resolve().parent
root = here.parents[3]
evidence = here.parent


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


scope = json.loads((evidence / "ALCANCE-REVISION.json").read_text(encoding="utf-8-sig"))
sources = json.loads((evidence / "FUENTES.json").read_text(encoding="utf-8-sig"))
checks = json.loads((here / "CONTROLES-RESULTADO.json").read_text(encoding="utf-8"))
assert checks["status"] == "PASS" and len(checks["checks"]) == 6
assert all(item["status"] == "PASS" for item in checks["checks"])
assert checks["productTestsExecuted"] == 0
assert scope["definitionOnly"] and not scope["implementationRequested"] and not scope["scopeReductionApproved"]
assert checks["checks"][0]["detail"]["inputManifestSha256"] == sha(evidence / "ALCANCE-REVISION.json")
for item in scope["files"] + sources["files"]:
    assert sha(root / item["path"]) == item["sha256"]

milestones = {
    "definicion": "done", "implementacion_completa": "pending",
    "pruebas_mismo_alcance": "pending", "revision_distinta": "pending",
    "integracion_candidata_actual": "pending", "aceptacion_objetivo": "pending"
}
assert scope["milestonesUnchanged"] == milestones
result = {
    "schemaVersion": 1,
    "checkpoint": "I-02.02",
    "criterion": scope["criterion"],
    "reviewDateUtc": datetime.now(timezone.utc).isoformat(),
    "verdict": "favorable_definition_only",
    "criterionMet": True,
    "definitionOnly": True,
    "implementationClaimed": False,
    "scopeReductionApproved": False,
    "milestonesUnchanged": True,
    "proposedMilestones": milestones,
    "independentReviewer": True,
    "reviewerChangedDefinition": False,
    "reviewerChangedProduct": False,
    "reviewerChangedLedgerOrQa": False,
    "reviewerWriteScope": "evidence/s1-20261117/i02-02-evidencia/review/ only",
    "inputManifestSha256": sha(evidence / "ALCANCE-REVISION.json"),
    "sourceManifestSha256": sha(evidence / "FUENTES.json"),
    "dictamenSha256": sha(here / "DICTAMEN.md"),
    "controlsSha256": sha(here / "CONTROLES-RESULTADO.json"),
    "reviewedDocuments": scope["files"][:4],
    "pinnedInputEntriesVerified": 22,
    "staticDocumentaryControlsExecuted": 6,
    "staticDocumentaryControlsPassed": 6,
    "designScenariosManuallyAssessed": 24,
    "productTestsExecuted": 0,
    "productFilesScannedForProposedTransportOrRedo": checks["checks"][5]["detail"]["sourceFilesCheckedForProposedTransportOrRedo"],
    "openBlockingDefinitionFindings": 0,
    "findings": [
        {"id": "H01", "severity": "medium", "state": "resolved_in_definition_before_verdict",
         "finding": "Original revision wording was ambiguous for v1 eligibility supplement and later causal chains.",
         "resolution": "Author clarified current=expected=after immediate eligible causal receipt, firstUndo after(O), redo after(U), later chain its admitted receipt; current observation only, no historical inference or automatic renewal."},
        {"id": "H02", "severity": "low", "state": "definition_clarified_implementation_pending",
         "finding": "Current ordinary HTTP16384 bytes and Ids256 cannot transport every newly defined ACK/reordering volume.",
         "resolution": "Author explicitly requires dedicated DTO/readers/quotas and full-volume tests without global relaxation or scope truncation; product unchanged."}
    ],
    "executedCommands": [
        {"command": "git status --short", "purpose": "Observe concurrent R working tree without reverting or staging", "exitCode": 0},
        {"command": "C:/Python312/python.exe -B evidence/s1-20261117/i02-02-evidencia/review/controles_independientes.py", "finalExitCode": 0,
         "firstRunExitCode": 1, "firstRunPassed": 5,
         "firstRunCause": "Own R05 exact literal expected incluso si conserva PID; contract already said tambien si conserva PID. Matcher fixed only in review; first result retained.",
         "firstRunArtifact": "PRIMER-PASE-CONTROLES.json"},
        {"command": "C:/Python312/python.exe -B evidence/s1-20261117/i02-02-evidencia/review/sellar_revision.py", "purpose": "Recheck pinned hashes, write this verification and review-only SHA256SUMS"}
    ],
    "notExecuted": [
        "New HTTP/session/CSRF/scope/revocation requests", "PostgreSQL/DDL/privileges/migrations",
        "Concurrency/locks/expiry-after-wait/audit rollback/consent consumption/replay product tests",
        "Evidence-v2 streaming/UTF8/memory/time/volume/corruption product tests",
        "Build/GUI/browser/VM/D/installations/services/network/commits/push"
    ],
    "externalResearchReused": True,
    "externalPagesRefetchedByReviewer": False,
    "indexCoverage": {"project": "rackclick-desarrollo", "paths": 9, "morePages": False,
                      "signal": "best_effort_no_recorded_issue", "doesNotProveREquality": True,
                      "verdictUsesDirectRReadsAndHashes": True},
    "credentialsRead": False,
    "dAccessed": False,
    "vmAccessed": False,
    "historicProductTestResultsReexecuted": False,
    "creditIfAccepted": {"onlyCriterion": "I-02.02", "criterionWeight": "5/12",
                        "closingIndexBefore": "706/21", "closingIndexAfter": "953/28",
                        "closingIndexAfterDecimal": "34.04/100", "criteriaDone": 76,
                        "criteriaPending": 204, "technicalResultsComplete": 12,
                        "otherCriteriaOrWeightsChanged": False,
                        "globalDeliveryPercentageRecomputed": False},
    "followup": ["I-02.03", "I-02.04", "I-02.05", "I-02.06"],
    "scopeLimit": "Accepts definition only, not implementation, product security validation, full I02, GUI/QA availability, integration or Wascar acceptance."
}
(here / "VERIFICACION.json").write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
files = sorted(path for path in here.rglob("*") if path.is_file() and path.name != "SHA256SUMS")
assert all(path.resolve().is_relative_to(here) for path in files)
manifest = "".join(f"{sha(path)}  {path.relative_to(here).as_posix()}\n" for path in files)
(here / "SHA256SUMS").write_text(manifest, encoding="utf-8")
print(json.dumps({"status": "SEALED", "reviewOnlyFiles": len(files),
                  "criterionMet": result["criterionMet"], "implementationClaimed": False,
                  "dictamenSha256": result["dictamenSha256"],
                  "verificationSha256": sha(here / "VERIFICACION.json"),
                  "manifestSha256": sha(here / "SHA256SUMS")}, ensure_ascii=False))
