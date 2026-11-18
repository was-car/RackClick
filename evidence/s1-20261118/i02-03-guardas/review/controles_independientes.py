"""I02.03: controls of documents/source, never execution of RackClick product."""
import hashlib
import json
import re
import sys
import traceback
from collections import Counter
from fractions import Fraction
from pathlib import Path

R = Path(r"C:\RackClick_SVR\.local\github-installable-20261112\worktree")
E = R / "evidence/s1-20261118/i02-03-guardas"
OUT = E / "review"
ROOT = Path(r"C:\RackClick_SVR")
PRIVATE = ROOT / ".local/i0203-20261118/review-private"
OUT.mkdir(exist_ok=True)
PRIVATE.mkdir(parents=True, exist_ok=True)

def read(path):
    return (R / path).read_text(encoding="utf-8-sig")

def data(path):
    return json.loads(read(path))

def sha(path):
    return hashlib.sha256((R / path).read_bytes()).hexdigest()

checks = []

def record(name, execute):
    try:
        result = execute()
        checks.append({"id": name, "status": "PASS", "kind": "static_documentary", "detail": result})
    except Exception as error:
        checks.append({"id": name, "status": "FAIL", "kind": "static_documentary", "detail": str(error), "trace": traceback.format_exc()})

scope = data("evidence/s1-20261118/i02-03-guardas/ALCANCE-REVISION.json")
sources = data("evidence/s1-20261118/i02-03-guardas/FUENTES.json")
matrix = data("docs/MATRIZ-GUARDAS-INVERSAS-I02.json")
catalog = data("docs/CATALOGO-COMPENSACIONES-I02.json")
contract = read("docs/CONTRATO-GUARDAS-INVERSAS-I02.md")

def pins():
    observed = []
    for item in scope["files"] + sources["files"]:
        actual = sha(item["path"])
        assert actual == item["sha256"], (item["path"], actual, item["sha256"])
        observed.append({"path": item["path"], "sha256": actual})
    assert matrix["catalogSha256"] == sha("docs/CATALOGO-COMPENSACIONES-I02.json")
    assert matrix["sourceProfileSha256"] == sha("docs/PERFIL-EVIDENCIA-GRUPOS-V2-I02.json")
    (OUT / "FUENTES-CONSULTADAS.json").write_text(json.dumps({"tree": str(R), "rootNotAssumedEqual": True, "files": observed}, indent=2) + "\n", encoding="utf-8")
    return {"scopeFiles": len(scope["files"]), "sourceFiles": len(sources["files"]), "allPinsMatch": True}

def exhaustive():
    text = read("development/server/src/RackClick.Server/InventoryStore.cs")
    switch = text.split("CancellationToken ct) => type switch", 1)[1].split("\n    };", 1)[0]
    commands = re.findall(r'"([a-z]+\.[a-zA-Z]+)"', switch)
    assert len(commands) == len(set(commands)) == 33
    assert set(commands) == {x["command"] for x in catalog["observedCommands"]} == {x["command"] for x in matrix["commands"]}
    assert len(matrix["commands"]) == 33
    assert {x["id"] for x in matrix["commands"]} == {f"C{x:02d}" for x in range(1, 34)}
    assert {x["id"] for x in matrix["variants"]} == {f"V{x:02d}" for x in range(1, 9)}
    assert {x["id"]: x["command"] for x in matrix["variants"]} == {x["id"]: x["command"] for x in catalog["variants"]}
    assert len(matrix["profiles"]) == 12
    assert {x["profile"] for x in matrix["commands"]} == set(matrix["profiles"])
    expected = {f"G{x:02d}" for x in range(1, 13)}
    assert set(re.findall(r'^\| (G\d\d) ', contract, flags=re.M)) == expected
    for row in matrix["commands"]:
        assert set(row["commonGuards"]) == expected
        assert row["commandSpecificCheck"] and not row["runtimeImplementationNew"]
    return {"dispatchCommands": 33, "catalogCommands": 33, "matrixCommands": 33, "variants": 8, "effectProfiles": 12, "commonGuards": 12, "missing": []}

def effects():
    expected_profiles = {}
    for row in matrix["commands"]:
        command = row["command"]
        profile = ("causalControl" if command == "operations.compensate" else
                   "groups" if command == "device.editPortGroups" else
                   "ports" if command == "ports.update" else
                   "deviceMove" if command == "device.move" else
                   "deviceOrder" if command == "device.reorder" else
                   {"create": "linkCreate", "createBatch": "linkCreate", "disconnect": "linkDelete", "update": "linkUpdate", "reconnect": "linkReconnect"}[command.split(".")[1]] if command.startswith("connections.") else
                   "entityDelete" if command.endswith(".delete") else
                   "entityCreate" if ".create" in command or command == "rack.duplicate" else "entityUpdate")
        assert row["profile"] == profile, row
        expected_profiles[command] = profile
    for name, profile in matrix["profiles"].items():
        for direction in ("undo", "redo"):
            capability = ("inventory.delete" if (name == "entityCreate" and direction == "undo") or (name == "entityDelete" and direction == "redo") else
                          "capability_of_resolved_effect" if name == "causalControl" else "inventory.edit")
            assert profile[direction + "Capabilities"] == ["inventory.read", capability], (name, direction)
        assert profile["compare"] and profile["anchors"] and profile["tables"]
    schema = read("development/server/database/002-inventory.sql")
    tables = set(re.findall(r'CREATE TABLE (\w+)', schema)) | {"operation", "audit_event"}
    assert all(set(p["tables"]) <= tables for p in matrix["profiles"].values())
    assert matrix["plannedRedo"]["payloadKeys"] == ["operationId"]
    assert not matrix["plannedRedo"]["currentlyDispatched"]
    return {"allCommandEffectsIndependentlyClassified": True, "profilesByCount": dict(Counter(expected_profiles.values())), "permissionsByResolvedEffect": True, "typedTableNamesExist": True, "redoNotDispatched": True}

def existing_source():
    store = read("development/server/src/RackClick.Server/InventoryStore.cs")
    execute = store.split("public async Task<string> Execute(", 1)[1].split("internal static string RequestDigest", 1)[0]
    assert execute.index("PostgresStore.LockOperation") < execute.index("await Revision(") < execute.index("PostgresStore.RequireCurrentSession")
    assert "FROM systemhaus" not in execute and "FOR SHARE" not in execute
    assert execute.index("SELECT request_hash,result_json") < execute.index("Revisions.Require(expected")
    session = read("development/server/src/RackClick.Server/PostgresStore.cs").split("internal static async Task RequireCurrentSession", 1)[1].split("public async Task<SessionIdentity?>", 1)[0]
    assert "FOR SHARE OF s,u" in session and session.count("clock_timestamp()") == 2
    port = read("development/server/src/RackClick.Server/InventoryCompensation.cs")
    assert 'to_jsonb(p)=CAST(@after AS jsonb)' in port and "FOR UPDATE" in port
    assert "payload.Count != 1" in port and 'payload.ContainsKey("operationId")' in port
    assert "RequireCompensationAuthorization" in port and "Capabilities.InventoryEdit" in port
    for filename, equal in (("InventoryGroupGrowthCompensation.cs", "if (!JsonNode.DeepEquals(currentEvidence, next))"), ("InventoryGroupReductionCompensation.cs", "if (!JsonNode.DeepEquals(current, next))")):
        body = read("development/server/src/RackClick.Server/" + filename)
        assert equal in body and "ORDER BY id FOR UPDATE" in body
        assert "RequireCompensationAuthorization" in body and "ON CONFLICT" not in body
    reduction = read("development/server/src/RackClick.Server/InventoryGroupReductionCompensation.cs")
    assert "WHERE id=ANY(@groups)" in reduction and "WHERE id=ANY(@connections)" in reduction
    assert "ConfirmReserved(pair, new JsonObject())" in reduction
    capture = read("development/server/src/RackClick.Server/InventoryGroupEditEvidence.cs")
    assert all(x in capture for x in ("to_jsonb(g)", "to_jsonb(p)", "to_jsonb(c)", "to_jsonb(e)", "8388608"))
    for filename in ("AdminGrantWrites.cs", "AdminGroupMembers.cs", "AdminCustomerGroupMembers.cs"):
        admin = read("development/server/src/RackClick.Server/" + filename).split("await LockOperation", 1)[1]
        assert admin.index("FROM systemhaus WHERE id=@house FOR UPDATE") < admin.index("await RequireSecurity")
    history = data("evidence/s1-20261117/i01-05-candidata/VERIFICACION-CIERRE.json")
    assert history["newTests"]["apiPassed"] == 20 and history["newTests"]["nodePassed"] == 54
    order = matrix["lockOrder"]
    assert order.index("currentUserAndSessionShareViaExistingHelper") < order.index("minimalOwnOperationAndTypedEffectMetadataRead") < order.index("effectAuthorizationAndConfirmedReplay") < order.index("causalReceiptAndImmutableEvidenceReads") < order.index("consentRowUpdateWhenRequired")
    assert "sin rematerializar before/after histórico" in contract
    assert "La retención no retira estos metadatos mientras el recibo siga siendo repetible" in contract
    return {"existingPath": "request/customer/session; no house SHARE", "proposedHouseShareNew": True, "v01FullPortRow": True, "v03v04FullCapturedAfter": True, "v04AbsenceGlobalInTypedTables": True, "v04ReservedStillRejected": True, "historical20Api54NodeReadOnlyNotRerun": True, "correctedMetadataBeforeEffectAuthorizationReplayBeforeEvidence": True}

def transport():
    uid = lambda n: f"00000000-0000-4000-8000-{n:012x}"
    size = lambda value: len(json.dumps(value, ensure_ascii=True, separators=(",", ":")).encode("utf-8"))
    groups = [{"id": uid(10000 + n), "type": "rj45", "name": "\u00e9" * 100, "prefix": "\u00e9" * 100, "retainedPortIds": [uid(n*96+i+1) for i in range(96)], "addCount": 0} for n in range(32)]
    command = {"type": "device.editPortGroups", "payload": {"deviceId": uid(20000), "groups": groups, "removedPortIds": []}}
    # Own independent representation: include impact fields even in this retained case.
    command["payload"].update({"confirmed": True, "expectedRevision": 9223372036854775807, "impactToken": "f" * 64})
    full_retained = size(command)
    for group in groups:
        group.pop("id")
        group["retainedPortIds"] = []
        group["addCount"] = 96
    command["payload"]["removedPortIds"] = [uid(i+1) for i in range(3072)]
    full_replaced = size(command)
    ack = {"previewId": uid(30000), "expectedRevision": 9223372036854775807, "acknowledgedImpact": True, "reservedPortIds": [uid(i+1) for i in range(9216)], "acknowledgedReserved": True}
    ack_size = size(ack)
    assert 32 * 96 == matrix["maxGroupPortsPerState"] == 3072
    assert 2 * 3072 + 3072 == matrix["maxReservedPortIds"] == 9216
    assert matrix["evidencePartMaxBytes"] == 65536
    assert max(full_retained, full_replaced) < matrix["proposedGroupOnlyBodyLimitBytes"] == 262144
    assert ack_size < matrix["proposedAckOnlyBodyLimitBytes"] == 524288
    assert matrix["ordinaryHttpBodyLimitBytes"] == 16384
    program = read("development/server/src/RackClick.Server/Program.cs")
    assert "o.Limits.MaxRequestBodySize = 16_384" in program
    assert "PrivateDeviceTemplates.MaximumConfigurationBodyBytes : 16_384" in program
    for fragment in ("longitud1..65536", "UTF8 estricto", "sin parsear cada fragmento", "No se hereda el techo8MiB/256", "sin probar fallbacks"):
        assert fragment in contract, fragment
    return {"ownCompactUtf8Bytes": {"retained3072WorstEscapedText": full_retained, "replace3072WorstEscapedText": full_replaced, "ack9216": ack_size}, "groupLimit": 262144, "ackLimit": 524288, "partMax": 65536, "actualHttpOrStreamingExecuted": False, "currentBodyLimitStill16384": True}

def boundaries():
    assert scope["protocolOnly"] and not scope["implementationClaimed"] and not scope["scopeReductionApproved"]
    assert matrix["protocolOnly"] and not matrix["runtimeUniversalGuardsImplemented"] and not matrix["newInverseAvailable"]
    expected_milestones = {"definicion": "done", "implementacion_completa": "pending", "pruebas_mismo_alcance": "pending", "revision_distinta": "pending", "integracion_candidata_actual": "pending", "aceptacion_objetivo": "pending"}
    assert scope["milestonesUnchanged"] == expected_milestones
    ledger = data("docs/PLAN-CIERRE-RACKCLICK.json")
    def walk(value):
        if isinstance(value, dict):
            if value.get("id") == "I-02":
                yield value
            for child in value.values():
                yield from walk(child)
        elif isinstance(value, list):
            for child in value:
                yield from walk(child)
    result, = list(walk(ledger))
    assert result["milestones"] == expected_milestones
    checkpoints = {x["id"]: x for x in result["checkpoints"]}
    assert checkpoints["I-02.03"]["status"] == "pending"
    assert all(checkpoints[f"I-02.{i:02d}"]["status"] == "pending" for i in range(4, 7))
    scenarios = data("evidence/s1-20261118/i02-03-guardas/ESCENARIOS-PROTOCOLO.json")
    assert len(scenarios["cases"]) == scenarios["count"] == 20
    assert all(x["runtimeExecution"] == "pending_I-02.05" for x in scenarios["cases"])
    assert Fraction(953, 28) + Fraction(5, 12) == Fraction(1447, 42)
    return {"onlyProtocolReviewed": True, "all20ScenariosPendingRuntime": True, "ledgerAtReviewStillPending03to06": True, "allSixMilestonesUnchanged": True, "conditionalCreditAfterAcceptedReview": "953/28 + 5/12 = 1447/42", "noGlobalProductPercentClaim": True}

for identifier, fn in (("C1-pins", pins), ("C2-exhaustiveness", exhaustive), ("C3-effects-capabilities", effects), ("C4-current-source", existing_source), ("C5-transport-storage", transport), ("C6-scope-credit", boundaries)):
    record(identifier, fn)
report = {"kind": "Independent static/documentary controls, not product tests", "checks": checks, "passed": sum(x["status"] == "PASS" for x in checks), "failed": sum(x["status"] == "FAIL" for x in checks), "productTestsExecuted": 0}
(OUT / "CONTROLES-RESULTADO.json").write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print(json.dumps(report, ensure_ascii=True, indent=2))
sys.exit(bool(report["failed"]))
