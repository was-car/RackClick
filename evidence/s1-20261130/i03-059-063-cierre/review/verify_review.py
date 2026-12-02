"""Independent read-only controls; writes only this review directory."""
import hashlib
import itertools
import json
import re
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path('C:/RackClick_SVR')
R = ROOT / '.local/github-installable-20261112/worktree'
OUT = Path(__file__).resolve().parent
consulted = {}
checks = []


def read(path):
    raw = Path(path).read_bytes()
    consulted[str(Path(path))] = hashlib.sha256(raw).hexdigest()
    return raw.decode('utf-8-sig')


def obj(path):
    return json.loads(read(path))


def check(name, condition, **detail):
    assert condition, name
    checks.append({'check': name, 'pass': True, **detail})


matrix = obj(R / 'docs/I03-SOPORTE-RECHAZOS-Y-LIMITES.json')
base = obj(R / 'docs/MATRIZ-RC9-CONECTORES-CARAS-ROLES-I03.json')
rules = read(R / 'development/server/src/RackClick.Domain/InventoryRules.cs')
family_rules = read(R / 'development/server/src/RackClick.Domain/FamilyLRules.cs')
types = re.findall(r'"([^"\n]+)"', re.search(r'PortTypes\s*=\s*\[([^]]+)\]', rules)[1])
extra = re.findall(r'"([^"\n]+)"', re.search(r'ExtraTypes\s*=\s*\[([^]]+)\]', family_rules)[1])
rc9types = [x['type'] for x in base['portTypes']]
check('23 exact unique types: 10 RC9 + 13 extensions', len(types) == len(set(types)) == 23 and len(rc9types) == 10 and set(x['type'] for x in matrix['portTypes']) == set(types))
family = lambda value: 'rj45' if value == 'rj45_poe' else value
exact = set(extra) | {'sfp56', 'qsfpdd', 'idc'}
check('13 exact extension types agree with source', exact == set(types) - set(rc9types))


def connector(a, b, fixed):
    return family(a) == family(b) if fixed or family(a) in exact or family(b) in exact else True


def power(a, ar, b, br):
    if 'power_dc' in (a, b):
        return a == b == 'power_dc' and {ar, br} == {'inlet', 'outlet'}
    if (a == 'power') != (b == 'power'):
        return False
    return a != 'power' or ar == 'unspecified' or br == 'unspecified' or ar != br


expected_pairs = {(a, b) for a, b in itertools.product(types, repeat=2)}
actual_pairs = {(row['first'], row['second']) for row in matrix['typePairs']}
check('529 unique type pairs, no gaps', len(matrix['typePairs']) == 529 and actual_pairs == expected_pairs)
for row in matrix['typePairs']:
    assert row['genericConnectorAllowed'] == connector(row['first'], row['second'], False)
    assert row['hardwareConnectorAllowed'] == connector(row['first'], row['second'], True)
check('529 connector results recomputed independently', True, evidenceKind='definition analysis against read C#; not CLR execution')
states = [(t, r) for t in types for r in (['unspecified', 'inlet', 'outlet'] if t in ('power', 'power_dc') else ['unspecified'])]
actual_states = [(x['first']['type'], x['first']['role'], x['second']['type'], x['second']['role']) for x in matrix['endpointPairs']]
expected_states = {(a, ar, b, br) for (a, ar), (b, br) in itertools.product(states, repeat=2)}
check('729 unique endpoint pairs, no gaps', len(actual_states) == len(set(actual_states)) == 729 and set(actual_states) == expected_states)
for row in matrix['endpointPairs']:
    a, ar = row['first']['type'], row['first']['role']
    b, br = row['second']['type'], row['second']['role']
    p = power(a, ar, b, br)
    assert row['powerAllowed'] == p
    assert row['genericAllowed'] == (p and connector(a, b, False))
    assert row['hardwareAllowed'] == (p and connector(a, b, True))
check('729 role-composed results recomputed independently', True, evidenceKind='definition analysis; DC systems both dc')
systems = [None, 'dc', 'usb-pd', 'unifi-smartpower', 'unknown']
expected_dc = set(itertools.product(systems, systems, ['unspecified', 'inlet', 'outlet'], ['unspecified', 'inlet', 'outlet']))
actual_dc = [(r['systemA'], r['systemB'], r['roleA'], r['roleB']) for r in matrix['dcSystemPairs']]
check('225 DC role/system rows complete', len(actual_dc) == len(set(actual_dc)) == 225 and set(actual_dc) == expected_dc)
for row in matrix['dcSystemPairs']:
    assert row['allowed'] == (row['systemA'] == row['systemB'] and row['systemA'] in systems[1:4] and {row['roleA'], row['roleB']} == {'inlet', 'outlet'})
    assert row['invalidMetadata'] == ('unknown' in (row['systemA'], row['systemB']))
check('225 direct DC predicate rows agree; null/default layer separate', True)
connection_source = read(R / 'development/server/src/RackClick.Server/InventoryConnections.cs')
check('DC source boundary: properties object required, missing metadata defaults to dc', 'return Read("hardwarePowerSystem") ?? Read("declaredPowerSystem") ?? "dc";' in connection_source and 'properties_invalid' in connection_source and 'null defaults to dc there' in matrix['dcSystemPairScope'])
for key, attrs, count in [('templateRows', ('type', 'face', 'role'), 207), ('descriptorRows', ('type', 'value'), 1219), ('poeEligibilityRows', ('type', 'status', 'poeInput'), 368)]:
    values = [tuple(row[a] for a in attrs) for row in matrix[key]]
    check(key + ' unique complete cardinality', len(values) == len(set(values)) == count)
for a, b in zip(matrix['presets'], base['presets'], strict=True):
    assert all(a[k] == v for k, v in b.items())
check('33 RC9 presets conserved field-for-field', len(matrix['presets']) == 33)
pins = obj(R / 'evidence/s1-20261130/i03-02-soporte/FUENTES-PINADAS.json')
for pin in pins:
    read(R / pin['path'])
    assert consulted[str(R / pin['path'])] == pin['sha256']
check('59 all 28 real R source pins current', len(pins) == 28)

manifest = obj(ROOT / 'evidence/s1-20261130/i03-05-gui/CANDIDATA-LAB49.json')
candidate = ROOT / '.local/i03-5963-20261130/candidate49'
for pin in manifest['files']:
    p = candidate / pin['path']
    assert hashlib.sha256(p.read_bytes()).hexdigest() == pin['sha256'], str(p)
check('62 frozen candidate files all match public pins', True, count=len(manifest['files']))
check('same Domain/Server binaries 59/60/62', manifest['serverSha256'] == '92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d')

summary = obj(ROOT / 'evidence/s1-20261130/i03-03-grupos-roles/SUMMARY.json')
first = obj(ROOT / 'evidence/s1-20261130/i03-03-grupos-roles/author-01.json')
retry = obj(ROOT / 'evidence/s1-20261130/i03-03-grupos-roles/author-02-scope.json')
check('60 accurate 5 pass + focused retry = 6 distinct', first['testsRun'] == 6 and first['failures'] == 1 and not first['errors'] and retry['testsRun'] == 1 and not retry['failures'] and not retry['errors'] and len(summary['finalCases']) == 6 and len({c['test'] for c in summary['finalCases']}) == 6)
for receipt in [first, retry]:
    assert receipt['serverSha256'] == manifest['serverSha256']
    assert receipt['serverPinUnchanged'] and receipt['labStopped'] and receipt['serversStopped']
    for path, digest in receipt['sourcePins'].items():
        if path.endswith('test_i03_group_role_matrix.py') and receipt is first:
            continue  # First runner preserved by author; exact 403->404 diff separately reviewed.
        assert hashlib.sha256((R / path).read_bytes()).hexdigest() == digest, path
    for observation in receipt['observations']:
        first_check = observation['checks'][0]
        assert first_check['actualRuntimeDdlDenied'] and first_check['schema49EvidencePrivileges'] == {'tables': 21, 'selectInsertOnly': True}
        for item in observation['checks']:
            if item.get('httpStatus', 0) >= 400 and item['check'] != 'foreign_customer_read_denied':
                assert item.get('unchangedRows') is True
            elif item.get('httpStatus') == 200:
                assert item['revisionAfter'] == item['revisionBefore'] + 1 and item['operationDelta'] == item['auditDelta'] == 1
check('60 receipt integrity, exact rejection rows, positive commit deltas and restricted runtime', True, evidenceKind='independent receipt and runner inspection; no PG replay')

poe_dir = R / 'evidence/s1-20261130/i03-04-poe'
poe_final = obj(poe_dir / 'VERIFICACION-FINAL.json')
poe_author = obj(poe_dir / 'focus01/MATRIZ-CASOS.json')
poe_review = obj(poe_dir / 'review/MATRIZ-CASOS.json')
for value in (poe_author, poe_review):
    value.pop('actualMeasuredUtc', None)
normal = lambda value: json.dumps(value, sort_keys=True, separators=(',', ':'), ensure_ascii=False).encode('utf-8')
check('61 independent matrix identical to author beyond timestamp', poe_author == poe_review and hashlib.sha256(normal(poe_author)).hexdigest() == poe_final['normalizedAuthorReviewSha256'])
manifest61 = read(poe_dir / 'SHA256SUMS').splitlines()
for entry in manifest61:
    digest, path = entry.split(None, 1)
    assert hashlib.sha256((R / path.strip()).read_bytes()).hexdigest() == digest
check('61 final manifest all current', True, files=len(manifest61), authorTests=poe_final['authorTests'], distinctReviewerTests=poe_final['reviewerTests'])

gui_dir = ROOT / 'evidence/s1-20261130/i03-05-gui'
gui_summary = obj(gui_dir / 'RESULTADOS.json')
check('62 three actual final PASS receipts, no installation/adoption inferred', gui_summary['status'] == 'PASS' and len(gui_summary['runs']) == 3 and gui_summary['labStopped'] and gui_summary['serversStopped'] and not gui_summary['productChanged'] and not gui_summary['dAccessed'])
for run in gui_summary['runs']:
    receipt = obj(gui_dir / run['receipt'])
    browser = obj(gui_dir / run['browser'])
    assert receipt['result'] == 'PASS' and receipt['browserExitCode'] == 0 and receipt['postgresql'] == '17.11' and receipt['labStopped'] and receipt['serversStopped']
    assert (browser.get('result') == 'PASS' or browser.get('status') == 'passed')
    assert not browser.get('jsExceptions', []) and not browser.get('browserErrors', [])
    if run['scenario'] != 'matrix':
        assert receipt['inputs'] == receipt['finalInputs'] and receipt['inputsUnchanged'] and receipt['serverRestartPersistence']
        assert receipt['inputs']['server']['RackClick.Server.dll'] == manifest['serverSha256']
        assert receipt['inputs']['frontend']['app.js'] == manifest['frontendSha256']
    else:
        assert receipt['candidateServer'] == manifest['serverSha256'] and receipt['candidateFrontend'] == manifest['frontendSha256'] and receipt['candidateUnchanged']
        assert set(receipt['sameFamilyConnectionsCreated']) == set(types) and receipt['sqlNineTablesExact'] and receipt['persistenceAfterProcessRestart']
check('62 all three pair pins/restart/DOM receipts coherent', True, evidenceKind='read original receipts/runners; reviewer did not run GUI')
legacy = obj(gui_dir / 'legacy-face-receipt.json')
check('62 atomic422/403/404 unchanged rows recorded', len(legacy['atomicNegatives']) == 2 and all(r['unchanged'] and r['http'] == 422 for r in legacy['atomicNegatives']) and len(legacy['permissionChecks']) == 2 and all(r['write'] == 403 and r['outsideRead'] == 404 and r['unchanged'] for r in legacy['permissionChecks']) and legacy['crossCustomerUpdate'] == {'http': 404, 'unchanged': True})
matrix62 = obj(gui_dir / 'matrix-checks.json')
check('62 33 presets, 452+46 ports and 92 face commits reported', matrix62['result'] == 'PASS' and matrix62['types'] == 23 and matrix62['presets'] == 33 and matrix62['stockPorts'] == 452 and matrix62['genericPorts'] == 46 and matrix62['guiCommits'] == 92 and not matrix62['physicalCompatibilityClaimed'])
sources62 = obj(gui_dir / 'FUENTES-Y-COMANDOS.json')
for pin in sources62['sources']:
    assert hashlib.sha256((R / pin['path']).read_bytes()).hexdigest() == pin['sha256']
for path in ['development/server/tests/test_i03_faces_gui.py', 'development/frontend/tests/browser-i03-faces.mjs']:
    check('62 new test mirrors ROOT/R: ' + path, (ROOT / path).read_bytes() == (R / path).read_bytes())
check('62 all 11 runner/helper sources current', len(sources62['sources']) == 11)
coverage = obj(ROOT / 'evidence/s1-20261130/i03-059-063-cierre/COBERTURA.json')
check('63 all eight axes have nonempty evidence, execution kind and explicit limit', len(coverage['axes']) == 8 and len({axis['axis'] for axis in coverage['axes']}) == 8 and all(all(axis.get(k) for k in ('universe', 'evidence', 'evidenceSha256', 'executedOrAnalyzed', 'explicitLimit')) for axis in coverage['axes']))
for axis in coverage['axes']:
    for repo in [ROOT, R]:
        path = repo / axis['evidence']
        if path.exists() and hashlib.sha256(path.read_bytes()).hexdigest() == axis['evidenceSha256']:
            break
    else:
        raise AssertionError(axis['evidence'])
check('63 all eight evidence links resolve to exact declared hash in ROOT/R', True)
check('63 scope, physical/HTTP/installed/acceptance boundaries unchanged', coverage['frozenStructureSha256'] == 'e7a85f3f5f95421bed4b4aecd190a2190910634be52f2208d3d8f59b101ae9ee' and coverage['scopeUnchanged'] and not coverage['cartesianHttpExhaustionClaimed'] and not coverage['manualAcceptanceClaimed'] and not coverage['installedWindows49Claimed'])

result = {'schema': 'rackclick-i03-independent-review-controls-v1', 'executedUtc': datetime.now(timezone.utc).isoformat(), 'status': 'PASS', 'checks': checks, 'consultedSha256': consulted, 'limits': ['No product edits, PostgreSQL/HTTP/GUI/CLR/build/install/QA/D/VM executed by this reviewer.', 'Definition tables are read C# analysis, not new CLR executions.', 'GUI evidence and six partial viewport screenshots read/inspected; not a new reviewer GUI run.', 'Technical checkpoint verdict separate from installed integration and Wascar acceptance.']}
(OUT / 'CONTROLES-ESTRUCTURA.json').write_text(json.dumps(result, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
print(json.dumps({'status': 'PASS', 'checks': len(checks), 'sourcePins59': len(pins), 'candidateFiles62': len(manifest['files']), 'definitionRows': 529 + 729 + 225}, ensure_ascii=True))
