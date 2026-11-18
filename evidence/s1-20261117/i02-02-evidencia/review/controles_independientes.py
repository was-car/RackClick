"""I-02.02: six independent static/documentary checks, never product tests.

Reads only explicit source/document paths in R. Writes only review results.
No network, database, build, service, browser, credentials or product mutation.
"""
from __future__ import annotations

import hashlib
import json
import re
from datetime import datetime, timezone
from fractions import Fraction
from pathlib import Path


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
E = HERE.parent
assert ROOT.name == "worktree" and E.name == "i02-02-evidencia"


def read(relative: str) -> str:
    return (ROOT / relative).read_text(encoding="utf-8-sig")


def obj(relative: str):
    return json.loads(read(relative))


def digest(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


PROFILE_PATH = "docs/PERFIL-EVIDENCIA-GRUPOS-V2-I02.json"
CONTRACT_PATH = "docs/CONTRATO-EVIDENCIA-Y-CONSENTIMIENTO-GRUPOS-I02.md"
CATALOG_PATH = "docs/CATALOGO-COMPENSACIONES-I02.json"
CS = "development/server/src/RackClick.Server/"
p = obj(PROFILE_PATH)
c = obj(CATALOG_PATH)
contract = read(CONTRACT_PATH)
store = read(CS + "InventoryStore.cs")
impact = read(CS + "InventoryImpact.cs")
growth = read(CS + "InventoryGroupGrowthCompensation.cs")
reduction = read(CS + "InventoryGroupReductionCompensation.cs")
comp = read(CS + "InventoryCompensation.cs")
capture = read(CS + "InventoryGroupEditEvidence.cs")
conn = read(CS + "InventoryConnections.cs")
invjson = read(CS + "InventoryJson.cs")
program = read(CS + "Program.cs")
postgres = read(CS + "PostgresStore.cs")
scenarios = obj("evidence/s1-20261117/i02-02-evidencia/ESCENARIOS-DE-DISENO.json")
checks = []


def require(value, message: str):
    if not value:
        raise AssertionError(message)


def check(identifier: str, description: str, execute):
    try:
        detail = execute()
        checks.append({"id": identifier, "description": description,
                       "status": "PASS", "kind": "static_documentary",
                       "detail": detail})
    except Exception as error:
        checks.append({"id": identifier, "description": description,
                       "status": "FAIL", "kind": "static_documentary",
                       "error": f"{type(error).__name__}: {error}"})


def pinned_sources():
    scope = obj("evidence/s1-20261117/i02-02-evidencia/ALCANCE-REVISION.json")
    sources = obj("evidence/s1-20261117/i02-02-evidencia/FUENTES.json")
    entries = scope["files"] + sources["files"]
    measured = []
    for entry in entries:
        path = ROOT / entry["path"]
        require(path.resolve().is_relative_to(ROOT), "pinned path escapes R")
        actual = digest(path)
        require(actual == entry["sha256"].lower(), f"hash mismatch: {entry['path']}")
        measured.append({"path": entry["path"], "sha256": actual})
    require(len(scope["files"]) == 9 and len(sources["files"]) == 13,
            "unexpected review input inventory")
    require(scope["definitionOnly"] and not scope["implementationRequested"]
            and not scope["scopeReductionApproved"], "scope flags")
    require(scope["criterion"] == "Definir evidencia/consentimiento nuevo para grupos mixtos/reordenados y extremos reservados hoy rechazados.",
            "criterion changed")
    return {"pinnedEntries": len(measured), "files": measured,
            "inputManifestSha256": digest(E / "ALCANCE-REVISION.json"),
            "additionalConsultedFiles": [
                {"path": CS + f, "sha256": digest(ROOT / (CS + f))}
                for f in ["Program.cs", "PostgresStore.cs"]],
            "externalPagesRefetched": False}


def catalog_and_dispatch():
    start = store.index("private static Task<Change> Apply(")
    end = store.index("private static async Task<Change> Hierarchy(", start)
    section = store[start:end]
    dispatched = set(re.findall(r'"([a-zA-Z]+\.[a-zA-Z]+)"', section))
    cataloged = {item["command"] for item in c["observedCommands"]}
    require(dispatched == cataloged and len(dispatched) == 33, "dispatch/catalog mismatch")
    variants = {item["id"]: item for item in c["variants"]}
    require(set(variants) == {f"V{i:02}" for i in range(1, 9)}, "variant set changed")
    implemented = {k for k, v in variants.items() if v["undo"] == "bounded_implemented"}
    require(implemented == {"V01", "V03", "V04"}, "legacy undo inventory changed")
    require(all(v["redo"] == "not_implemented" for v in variants.values()), "redo claimed")
    require(all(v["currentRedo"] == "not_implemented" for v in c["observedCommands"]), "command redo claimed")
    require("operations.redo" not in dispatched and not c["plannedRedo"]["currentlyDispatched"], "redo dispatched")
    require(p["catalogVariants"] == ["V05", "V06", "V07", "V08"], "definition target changed")
    return {"commandsMatchedExactly": 33, "variants": 8,
            "existingBoundedUndoVariants": sorted(implemented),
            "newRedoDispatched": False}


def bounds_and_completeness():
    require('Array(payload, "groups", 32)' in impact, "forward group bound missing")
    require('Integer(g, "addCount", 0, 96, 0)' in impact
            and "kept.Length + add > 96" in impact, "forward group port bound missing")
    groups, ports_per_group = 32, 96
    ports = groups * ports_per_group
    b, u = p["perStateLogicalBounds"], p["rootOperationUnionBounds"]
    require(b["groups"] == groups and b["ports"] == ports, "state bounds mismatch")
    require(u["groups"] == groups * 2 and u["ports"] == ports * 2, "union bounds mismatch")
    # Original edit only removes incident connections, never creates replacements.
    edit = impact[impact.index("private static async Task<Change> EditPortGroups("):]
    require("INSERT INTO inventory_connection" not in edit, "unexpected forward edge creation")
    require(not p["originalGroupEditCreatesConnections"], "edge inflation permitted")
    require('used.Add(Id(end, "port_id"))' in reduction and "pair.Count == 2" in reduction,
            "legacy one-use port/two-endpoint validation missing")
    require(u["connections"] == ports and u["connectionEndpoints"] == 2 * ports,
            "edge/endpoint union bound mismatch")
    require(p["consent"]["maxReservedPortIds"] == u["ports"] + b["externalPorts"] == 9216,
            "reserved UUID upper bound mismatch")
    storage = p["storage"]
    require(storage["partMaxBytes"] == 64 * 1024 and storage["wholeEvidenceMaxBytes"] is None,
            "storage cap became scope cap")
    require(storage["completeOnlyWhenAllPartsVerifiedInSameTransaction"]
            and not storage["parsePartialEvidence"]
            and not storage["storagePartLimitIsFunctionalScopeLimit"], "partial evidence allowed")
    require("decodificador incremental" in contract and "campos desconocidos" in contract,
            "split UTF8/strict schema rules undefined")
    require("16_384" in program and "int maximum = 256" in invjson
            and "sin relajar globalmente" in contract, "HTTP/Ids dependency not explicitly preserved")
    return {"derivedPortsPerState": ports, "groupUnion": u["groups"],
            "localPortUnion": u["ports"], "rootIncidentConnections": u["connections"],
            "reservedIdConservativeBound": p["consent"]["maxReservedPortIds"],
            "partMaxBytes": storage["partMaxBytes"],
            "note": "Logical bounds, not HTTP throughput or memory tests. Current Ids() defaults to256; ordinary HTTP body16384 remains an implementation dependency."}


def legacy_and_reserved():
    for source in (growth, reduction):
        require('value["formatVersion"]!.GetValue<int>() == 1' in source
                and 'value["complete"]!.GetValue<bool>()' in source
                and "value.Count ==" in source, "strict v1 reader no longer observed")
        require("<= 256" in source, "legacy bounded inverse changed")
    require("<=8388608" in capture, "legacy capture changed")
    require('payload.Count != 1 || !payload.ContainsKey("operationId")' in comp,
            "compensate payload no longer closed")
    require("ConfirmReserved(pair, new JsonObject())" in reduction,
            "legacy reserved rejection altered")
    require("required.SetEquals(confirmed)" in conn, "reserved exact set no longer required")
    require(p["existingV1MustRemainSupported"] and not p["rewriteHistoricalAudit"], "legacy contract changed")
    legacy = p["legacyV1ReservedSupplement"]
    require(legacy["allowedOnlyForCompleteValidV1"]
            and legacy["currentEligibilityCapturedUnderSameRevisionAndLocks"]
            and legacy["supplementAppendedWithSourceV1Digest"]
            and not legacy["originalAuditRewritten"]
            and not legacy["historicalRemoteRowsInvented"]
            and not legacy["invalidOrIncompleteV1ReconstructedFromBrowser"], "unsafe v1 adapter definition")
    require("immediately eligible causal receipt" in legacy["currentEligibilityFence"]
            and "firstUndo after(O), redo after(U)" in legacy["currentEligibilityFence"]
            and "automatic revision renewal" in legacy["currentEligibilityFence"]
            and "recibo causal inmediato elegible" in contract
            and "nunca se retrocede automáticamente al primer O" in contract,
            "v1 supplemental current/causal fence remains ambiguous")
    require(set(p["reservedEndpointCases"]) == {"existingReservedUnchanged", "restoredAbsentWithRecordedReservedTarget"},
            "missing reserved endpoint case")
    require(not p["restoreExternalPortRows"] and not p["reuseOccupiedIdsOrDisconnectThirdParty"], "third party overwrite allowed")
    require("Una referencia presente pero inválida no se ignora" in contract
            and "No hay fallback" in contract, "downgrade guard not defined")
    return {"strictV1AndPayloadObserved": True, "legacyCaptureLimitBytes": 8388608,
            "legacyAffectedIdBound": 256, "legacyReservedStillRejected": True,
            "reservedEndpointCases": p["reservedEndpointCases"],
            "supplementIsCurrentObservationOnly": True,
            "v2ReaderOrSupplementExecuted": False}


def consent_authorization_and_replay():
    consent = p["consent"]
    bindings = {"consentId", "previewId", "issuerEpoch", "actorId", "sessionBindingDigest",
                "systemhausId", "customerId", "deviceId", "sourceOperationId", "sourceUndoOperationId",
                "direction", "evidenceRootDigest", "expectedRevision", "candidateDigest", "impactDigest",
                "reservedPortIds", "reservedStateDigest", "acknowledgedImpact", "acknowledgedReserved",
                "issuedAtUtc", "expiresAtUtc"}
    require(set(consent["bindingFields"]) == bindings, "consent binding missing/extra")
    require(consent["steps"] == ["serverPreview", "explicitAcknowledgementCreatesConsent", "mutationConsumesConsentAtomically"], "phase ordering changed")
    require(set(consent["directions"]) == {"undoGroupV2", "redoGroupV2"}, "direction binding missing")
    for key in ["recordIsAuthorizationCredential", "acknowledgementExtendsPreviewExpiry",
                "sessionOrCsrfSecretsPersistedInJournal", "sameConsentDifferentRequestAllowed",
                "committedReplayRequiresUnusedOrUnexpiredConsent", "reservationClearedByConsent",
                "permissionGrantedByConsent"]:
        require(consent[key] is False, f"unsafe consent flag {key}")
    for key in ["consumptionAndInventoryAuditAndReceiptCommitTogether",
                "payloadOperationIdOnlyRemainsUnchanged", "referenceIncludedInV2RequestDigestAndJournal",
                "newExecutionAfterRestartRequiresNewPreviewAndConsent"]:
        require(consent[key] is True, f"missing consent invariant {key}")
    require(consent["lifetimeSeconds"] == 300 and "clock_timestamp" in consent["clock"], "TTL clock changed")
    for text in ["clock_timestamp() < expiresAtUtc", "después de todos los locks/esperas", "antes del commit",
                 "antes de tratar consumo/caducidad", "fallo de primera ejecución no quema",
                 "Sesión o permiso revocado", "No revelar datos de otro ámbito", "si conserva PID"]:
        require(text in contract, f"missing documentary rule: {text}")
    # Existing protections are consulted, not declared newly tested.
    require("publicOrigin" in program and 'Headers["X-RackClick-CSRF"]' in program,
            "HTTP authorization context not observed")
    require("s.expires_at>clock_timestamp()" in postgres and "FOR SHARE OF s,u" in postgres,
            "session revalidation context not observed")
    require("g.customer_id=@customer" in postgres and "cm.customer_id=@customer" in postgres,
            "scope filtering context not observed")
    require("RequireCurrentSession" in comp and "Capabilities.InventoryEdit" in comp
            and "RequireRead" in comp, "group authorization context not observed")
    return {"bindingFields": len(bindings), "ttlSeconds": consent["lifetimeSeconds"],
            "referenceIsCredential": False, "journalContainsSessionOrCsrfSecretsByDesign": False,
            "committedReplayPrecedesConsentExpiryConsumptionByDesign": True,
            "replayStillRequiresCurrentAuthorization": True,
            "liveSessionOrRevocationRequestsExecuted": False}


def scenarios_and_definition_boundary():
    require(scenarios["count"] == len(scenarios["scenarios"]) == 24, "scenario count mismatch")
    require({s["id"] for s in scenarios["scenarios"]} == {f"S{i:02}" for i in range(1, 25)}, "scenario IDs mismatch")
    require(all(s["productExecution"] == "pending_I-02.05" for s in scenarios["scenarios"]), "design scenarios promoted to product tests")
    manual = json.loads((HERE / "ESCENARIOS-REVISADOS.json").read_text(encoding="utf-8"))
    require(manual["scenarioCount"] == len(manual["assessments"]) == 24
            and manual["productTestsExecuted"] == 0
            and all(x["productExecution"] == "pending_I-02.05" for x in manual["assessments"]),
            "independent scenario assessment mismatch")
    require(p["definitionOnly"] and not p["runtimeSchemaImplemented"]
            and not p["newConsentAvailable"] and not p["scopeReductionApproved"], "implementation/scope claim")
    require(p["implementationFollowup"] == ["I-02.03", "I-02.04", "I-02.05", "I-02.06"], "followup lost")
    # No newly proposed transport/handler exists in current product source or SQL.
    source_paths = []
    for relative in ["development/server/src", "development/frontend/src", "development/server/sql"]:
        directory = ROOT / relative
        if directory.is_dir():
            source_paths.extend(x for x in directory.rglob("*") if x.is_file()
                                and x.suffix.lower() in {".cs", ".sql", ".ts", ".tsx", ".jsx", ".js", ".mjs"}
                                and not {"bin", "obj", "node_modules"}.intersection(x.parts))
    for path in source_paths:
        source = path.read_text(encoding="utf-8-sig")
        require("X-RackClick-Consent-Id" not in source and '"operations.redo"' not in source,
                f"new proposal unexpectedly present in product source {path.relative_to(ROOT)}")
    expected = Fraction(706, 21) + Fraction(5, 12)
    require(expected == Fraction(953, 28), "planned checkpoint credit arithmetic mismatch")
    return {"documentaryScenariosReviewed": 24, "productScenariosExecuted": 0,
            "sourceFilesCheckedForProposedTransportOrRedo": len(source_paths),
            "proposedTransportOrRedoObservedInProduct": False,
            "creditIfAccepted": "953/28 =34.04/100; onlyI-02.02 +5/12",
            "otherMilestonesRemainPending": True,
            "globalCompletionPercentageRecomputed": False}


check("R01", "Pinned review inputs and thirteen measured sources", pinned_sources)
check("R02", "Finite dispatch, legacy variants and all Redo pending", catalog_and_dispatch)
check("R03", "Forward-derived bounds, no truncation, transactional completeness", bounds_and_completeness)
check("R04", "Strict v1, exact payload and both reserved endpoint cases", legacy_and_reserved)
check("R05", "Authorization, revocation, public reference, expiry and replay", consent_authorization_and_replay)
check("R06", "Twenty-four design scenarios and no implemented transport/Redo claim", scenarios_and_definition_boundary)

result = {"schemaVersion": 1, "review": "I-02.02 independent security definition review",
          "utc": datetime.now(timezone.utc).isoformat(),
          "executedCommand": "C:/Python312/python.exe -B evidence/s1-20261117/i02-02-evidencia/review/controles_independientes.py",
          "definitionOnly": True, "productTestsExecuted": 0,
          "status": "PASS" if all(x["status"] == "PASS" for x in checks) else "FAIL",
          "checks": checks}
output = HERE / "CONTROLES-RESULTADO.json"
output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print(json.dumps({"status": result["status"], "checks": len(checks),
                  "passed": sum(x["status"] == "PASS" for x in checks),
                  "productTestsExecuted": 0,
                  "result": output.relative_to(ROOT).as_posix(),
                  "failures": [x for x in checks if x["status"] != "PASS"]}, ensure_ascii=False))
raise SystemExit(0 if result["status"] == "PASS" else 1)
