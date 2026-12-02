"""Independent read-only artifact/accounting checks; never runs RackClick or a lab."""
import collections
import datetime
import hashlib
import json
from fractions import Fraction
from pathlib import Path

ROOT = Path('C:/RackClick_SVR')
R = ROOT / '.local/github-installable-20261112/worktree'
E = ROOT / 'evidence/s1-20261201/i07-077-080-implementacion'
OUT = E / 'review-final'
PIN = 'f8a21c0c47342543f2f86d3d32ef155ca33f8b771dc6a0799644eb4b37cfad97'


def load(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def text(path):
    return (R / path).read_text(encoding='utf-8-sig')


def fingerprint(data):
    # Same frozen scope projection as the inspected tools/progress_report.py;
    # independent computation, without importing or invoking its writer.
    frozen = dict(baseline_id=data['baseline_id'], scope=data['scope'], areas=data['areas'],
        tasks=[dict(**{k: t[k] for k in ('id', 'area', 'title', 'kind', 'scored', 'criteria',
                                        'dependencies', 'closure', 'weight_points')},
                    checkpoints=[dict(id=s['id'], text=s['text'], weight_points=s['weight_points'],
                        closure_review_required=s.get('closure_review_required', False))
                        for s in t['checkpoints']]) for t in data['tasks']])
    return hashlib.sha256(json.dumps(frozen, ensure_ascii=False, sort_keys=True,
                                    separators=(',', ':')).encode()).hexdigest()


def main():
    checks = []
    manifest_path = E / 'CANDIDATA-I07-51-04.json'
    manifest = load(manifest_path)
    assert sha(manifest_path) == PIN and manifest['schema'] == 51
    entries = {x['path']: x for x in manifest['files']}
    assert len(entries) == len(manifest['files']) == 79
    for base in (ROOT, R):
        candidate = base / '.local/i07-7780-20261201/candidate51-04'
        assert sha(candidate / 'CANDIDATE.json') == PIN
        actual = {p.relative_to(candidate).as_posix() for p in candidate.rglob('*')
                  if p.is_file() and p.relative_to(candidate).as_posix() != 'CANDIDATE.json'}
        assert actual == set(entries)
        for name, row in entries.items():
            path = candidate / name
            assert path.stat().st_size == row['bytes'] and sha(path) == row['sha256'], (base, name)
    checks.append(dict(id='C1', result='PASS', candidateFilesPerCopy=79, copies=2,
                       fileHashesChecked=158, internalManifestsChecked=2, externalManifestSha256=PIN))

    old = {x['path']: x for x in load(ROOT / 'evidence/s1-20261201/i06-072-076/CANDIDATA-I06-50.json')['files']}
    historical = [p for p in old if p.startswith('server/database/')]
    assert len(historical) == 50
    for name in historical:
        assert entries[name] == old[name], name
        source = name.replace('server/database/', 'development/server/database/', 1)
        assert sha(ROOT / source) == sha(R / source) == old[name]['sha256'], source
    sql51 = 'development/server/database/051-inventory-internal-topology.sql'
    assert sha(ROOT / sql51) == sha(R / sql51) == entries['server/database/051-inventory-internal-topology.sql']['sha256']
    prior = {x['path']: x for x in load(E / 'CANDIDATA-I07-51-03.json')['files']}
    assert [p for p in entries if entries[p] != prior.get(p)] == ['frontend/app.js']
    dependencies = [p for p in entries if p.startswith('server/') and '/database/' not in p
                    and not Path(p).name.startswith('RackClick.Server')]
    assert all(entries[p] == old[p] for p in dependencies)
    checks.append(dict(id='C2', result='PASS', historicalSqlPinsPreserved=50,
        sql51Sha256=sha(R / sql51), server03Equals04=True,
        manifest03to04Changes=['frontend/app.js'], dependencyArtifactsUnchanged=len(dependencies)))

    sources_path = E / 'FUENTES-FINALES.json'
    sources = load(sources_path)
    assert len(sources['files']) == 41
    for row in sources['files']:
        assert sha(ROOT / row['path']) == sha(R / row['path']) == row['sha256'], row['path']
    image = load(E / 'IMAGENES.json')
    assert sha(E / image['image']) == image['sha256']
    qa = load(ROOT / 'docs/QA-I07-LOCAL.json')
    assert qa['candidateManifestSha256'] == PIN and not qa['manualWascarAcceptance']
    assert len(qa['cases']) == 5
    checks.append(dict(id='C3', result='PASS', sourcePinsChecked=41, copies=2,
        sourceManifestSha256=sha(sources_path), imageSha256=image['sha256'],
        localQaCases=5, manualAcceptance=False))

    topology = text('development/server/src/RackClick.Server/InventoryInternalTopology.cs')
    trace = text('development/server/src/RackClick.Server/InventoryInternalTopologyTrace.cs')
    props = text('development/server/src/RackClick.Server/InventoryJson.cs')
    transport = text('development/server/src/RackClick.Server/InventoryInternalTopologyTransport.cs')
    archive = text('development/server/src/RackClick.Server/InventoryDataAdministrationArchive.cs')
    store = text('development/server/src/RackClick.Server/InventoryStore.cs')
    endpoint = text('development/server/src/RackClick.Server/Program.cs')
    for token in ('members.Add(port)', 'ReadHardwareDefinition', 'fromCatalog',
                  'new JsonArray(front.ToString("D"), rear.ToString("D"))', 'rc_internal_topology_valid'):
        assert token in topology, token
    assert 'ReadAuthorizedSnapshot(actor, customer, expected' in trace
    assert trace.index('if (next.Length == 0)') < trace.index('if (state.Hops.Length >= 256)')
    assert 'state.Ports.Contains(edge.To)' in trace and 'not_determined' in trace
    assert 'mode == "ac-upstream" ? output.GetGuid() : input.GetGuid()' in trace
    assert 'mode == "ac-upstream" ? input.GetGuid() : output.GetGuid()' in trace
    assert 'incoming.ContainsKey(topologyKey)' in props
    assert 'node["id"] = Guid.NewGuid().ToString("D")' in transport and 'portMap.TryGetValue' in transport
    assert 'new[] { "ports", "inputs", "outputs" }' in transport
    assert 'internal_topology_legacy_archive' in archive and 'new JsonArray("internalTopologyV1")' in archive
    assert 'FOR SHARE' in store and store.count('await RequireRead(db, tx, actor, customer, ct)') >= 3
    assert 'c.Response.Headers.ETag = Revisions.ETag(value.Revision)' in endpoint
    checks.append(dict(id='C4', result='PASS', kind='static_source_predicates_not_runtime_tests',
        topics=['catalog UUID D strings/sealed server resolution', 'member uniqueness',
                'trace authorization/ETag', 'inclusive hop boundary', 'cycle UUID',
                'directed AC alternatives', 'reserved properties', 'duplicate remap', 'legacy archive boundary']))

    api = load(E / 'api/51-04-result.json')
    assert api['result'] == 'PASS' and api['testsRun'] == 14 and len(api['cases']) == 14
    assert api['failures'] == api['errors'] == 0 and all(c['status'] == 'passed' for c in api['cases'])
    assert api['externalManifestSha256'] == PIN and api['serverSha256'] == manifest['serverSha256']
    assert api['frontendSha256'] == manifest['frontendSha256'] and api['candidateUnchanged']
    assert api['labStopped'] and api['serversStopped']
    for name, digest in api['sourcePins'].items():
        assert sha(ROOT / name) == sha(R / name) == digest, name
    obs = {x['case']: x for x in api['observations']}
    def observation(fragment):
        return next(v for k, v in obs.items() if fragment in k)
    assert observation('data_dose')['externalCables'] == 2
    assert observation('idc_catalog')['factoryPairs'] == 24
    assert observation('idc_catalog')['externalCables'] == 3 and observation('idc_catalog')['internalStepsOnPath'] == 2
    assert observation('ac_distribution')['noSourceToSourceTraversal']
    assert observation('read_edit')['revokedRead404'] and observation('read_edit')['traceHeadersRevalidated']
    assert observation('archive_v2')['backupAndRestoreAuditFormatMatchesArtifact']
    assert observation('duplicate_undo')['copiedNodeAndTerminalIdsRemapped']
    assert observation('hardware_catalog')['nativeCatalogAdoptionJournalUndoRedo']
    assert observation('unmapped_optical')['activeHardwareNoManualBridge']
    migration = load(E / 'MIGRACION-NATIVA-Y-CLR.json')
    assert migration['result'] == 'PASS' and migration['qualityCounters']['passed'] == 23
    assert migration['qualityCounters']['failed'] == migration['qualityCounters']['error'] == 0
    assert all(x['outcome'] == 'Passed' for x in migration['qualityCases'])
    assert all(migration['checks'][k]['passed'] for k in ('nativeFixture', 'runtimeAcl', 'collisionPreflight'))
    assert any('37 checks passed' in n for n in migration['checks']['nativeFixture']['notices'])
    boundary = [x for x in migration['qualityCases'] if 'BoundaryTests' in x['name']]
    assert len(boundary) == 4
    backup = load(E / 'backup-pg/run51-03-a-result.json')
    extra = load(E / 'backup-pg/run51-03-b-result.json')
    for item in (backup, extra):
        assert item['result'] == 'PASS' and item['failures'] == item['errors'] == 0
        assert item['serverSha256'] == manifest['serverSha256'] and item['labStopped'] and item['serversStopped']
    restored = next(x for x in backup['observations'] if x['case'] == 'backup')
    assert restored['exactNonQueueTables'] == 70 and restored['exactRows'] == 5010 and restored['journalParts'] == 132
    assert restored['schemaReceipts'] == 51 and restored['sourceDataSha256'] == restored['restoredDataSha256']
    assert restored['replayExact'] and restored['undoRedoAfterRestore'] and restored['traceAfterRestore']
    assert extra['observations'][0]['successfulChildUpdateNoArtificialOwnerUpdate']
    sql02 = next(x for x in load(E / 'CANDIDATA-I07-51-02.json')['files']
                 if x['path'] == 'server/database/051-inventory-internal-topology.sql')
    assert sql02['sha256'] == sha(R / sql51)
    checks.append(dict(id='C5', result='PASS', kind='third_party_evidence_consistency_only',
        apiFinalCases=14, clrCasesMeasured51_02=23, nativeChecksMeasured51_02=37,
        backupMeasured51_03=dict(tables=70, rows=5010, journalParts=132),
        nativeSql02EqualsFinal=True))

    gui = load(E / 'GUI-EDGE.json'); receipt = load(E / 'GUI-RECIBO.json'); lifecycle = load(E / 'QA-LIFECYCLE.json')
    assert gui['result'] == 'PASS' and len(gui['checks']) == 5 and not gui['jsExceptions']
    assert receipt['result'] == 'PASS' and receipt['revisionAfter'] - receipt['revisionBefore'] == 2
    assert receipt['portsUnchanged'] and receipt['cablesUnchanged'] and receipt['readOnlyEditorAbsent']
    assert not receipt['manualQaAdoption']
    assert lifecycle['result'] == 'PASS' and lifecycle['tablesExactlyPreserved'] == 14
    assert len(lifecycle['before']) == 14 and lifecycle['before'] == lifecycle['after']
    assert lifecycle['candidatePinsPreserved'] and lifecycle['finalStopped'] and not lifecycle['manualAcceptance']
    guide = load(E / 'GUIAS-Y-CASOS.json')
    assert guide['previousCasesExactlyPreserved'] == 200 and guide['current'] == 205 and len(guide['newPlanned']) == 5
    assert not guide['manualAcceptance'] and not guide['personalResultsWritten']
    frontend = load(E / 'FRONTEND-REGRESION.json')
    assert frontend['result'] == 'PASS' and frontend['passed'] == 1478 and frontend['failed'] == frontend['skipped'] == 0
    assert frontend['candidateManifestSha256'] == PIN
    checks.append(dict(id='C6', result='PASS', kind='third_party_gui_qa_evidence_consistency_only',
        guiControls=5, guiCommits=2, lifecycleTablesCompared=14, previousQaCases=200,
        newPlannedQaCases=5, frontendCases=1478, manualAcceptance=False))

    actual_path = ROOT / 'docs/PLAN-CIERRE-RACKCLICK.json'
    proposed_path = ROOT / '.local/i07-7780-20261201/ledger-proposed-implementation.json'
    actual, proposed = load(actual_path), load(proposed_path)
    a, p = ({t['id']: t for t in d['tasks']} for d in (actual, proposed))
    assert len(a) == len(p) == 53 and set(a) == set(p)
    assert [k for k in a if a[k] != p[k]] == ['I-07']
    assert fingerprint(actual) == fingerprint(proposed) == actual['frozen_structure_sha256'] == proposed['frozen_structure_sha256']
    i07 = p['I-07']; assert i07['weight_points'] == '0' and not i07['scored']
    assert len(i07['checkpoints']) == 4 and all(c['status'] == 'done' for c in i07['checkpoints'])
    assert [c['text'] for c in i07['checkpoints']] == [c['text'] for c in a['I-07']['checkpoints']]
    assert i07['milestones']['aceptacion_objetivo'] == 'pending'
    assert sum(v == 'done' for v in i07['milestones'].values()) == 5
    totals = []
    for ledger in (actual, proposed):
        steps = [c for t in ledger['tasks'] for c in t['checkpoints']]
        assert len(steps) == 280 and sum((Fraction(c['weight_points']) for c in steps), Fraction(0)) == 100
        points = sum((Fraction(c['weight_points']) for c in steps if c['status'] == 'done'), Fraction(0))
        assert points == Fraction(87, 2) and ledger['metric']['global_product_percentage'] is None
        totals.append(dict(statusCounts=dict(collections.Counter(c['status'] for c in steps)), points=str(points)))
    assert totals[0]['statusCounts'] == {'done': 99, 'pending': 181}
    assert totals[1]['statusCounts'] == {'done': 103, 'pending': 177}
    checks.append(dict(id='C7', result='PASS', otherTasksExactlyPreserved=52,
        scopeFingerprint=fingerprint(proposed), before=totals[0], proposed=totals[1],
        acceptancePending=True, ledgerActualSha256=sha(actual_path), ledgerProposedSha256=sha(proposed_path)))

    record = dict(result='PASS', checkedAtUtc=datetime.datetime.now(datetime.timezone.utc).isoformat(),
        checker='independent network/final reviewer', checkCount=len(checks), checks=checks,
        productTestExecutions=0, buildsExecuted=0, labExecutions=0,
        limits=['Read-only artifact/source/accounting controls only.',
                'API/CLR/PG/Node/Edge results were read and attributed, not rerun by this reviewer.',
                'No Windows installation, MFA acceptance, VM/D/QA activity or ledger mutation.'])
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / 'CONTROL-PROPIO.json').write_text(json.dumps(record, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(json.dumps(dict(result=record['result'], checks=len(checks), candidateHashes=158,
        sources=41, sqlHistorical=50, unchangedTasks=52, pointDelta='0', productTests=0), ensure_ascii=False))


if __name__ == '__main__':
    main()
