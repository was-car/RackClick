"""Independent local receipt checks only. Does not access VM or execute trial flows."""
import hashlib
import json
import re
from datetime import datetime, timezone
from pathlib import Path

R = Path('C:/RackClick_SVR/.local/github-installable-20261112/worktree')
T = Path('C:/RackClick_SVR/.local/f1203-20261116')
E = R / 'evidence/s1-20261116/f12-03-https'
C = Path('C:/RackClick_SVR/.local/f1201-20261116/candidate')
checks = []
files = {}

def sha(path):
    value = hashlib.sha256(path.read_bytes()).hexdigest()
    files[str(path)] = value
    return value

def read(path):
    sha(path)
    return json.loads(path.read_text(encoding='utf-8-sig'))

def check(name, condition, **detail):
    checks.append(dict(name=name, passed=bool(condition), **detail))

i = read(E / 'INTEGRIDAD.json')
x = read(E / 'EJECUCION-NATIVA.json')
public_cases = read(E / 'RECORRIDOS.json')
roots = read(T / 'native/collected05/machine-root-reconciled.json')
public_roots = read(E / 'RECONCILIACION-RAICES.json')
preservation = read(T / 'preservation-after-trial.json')
public_preservation = read(E / 'PRESERVACION.json')
journal = read(T / 'native/collected05/machine-ca-journal.json')
diag_path = T / 'browser-diagnostic-a7543ad096ad4334b187531634a9ccee.json'
diag = read(diag_path)
child = diag['parsedLastJson']
parent = diag['failed']
measured_path = T / 'native/collected05/browser-cases-measured.json'
measured = read(measured_path)
expected_cases = {v['case']: v['sha256'] for v in i['nativeCaseResultHashes']}
child_cases = {v['case']: v for v in child['cases']}
pub_cases = {v['case']: v for v in public_cases['cases']}

def public_responses(items):
    # Publication deliberately removes only synthetic operation UUIDs from paths.
    return [dict(item, path=re.sub(
        r'(/operations/)[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}(?=/|$)',
        r'\1{syntheticOperationId}', item['path'])) if 'path' in item else item
        for item in items]

for case in measured['cases']:
    name, result = case['case'], case['result']
    reconstructed = (json.dumps(result, ensure_ascii=False, indent=2) + '\n').encode('utf-8')
    reconstructed_sha = hashlib.sha256(reconstructed).hexdigest()
    check('original_node_content_' + name,
          reconstructed_sha == case['sha256'] == expected_cases[name]
          == child_cases[name]['resultSha256'] == pub_cases[name]['resultSha256'],
          reconstructedSha256=reconstructed_sha,
          result=result['result'], assertionBlocks=len(result['checks']))
    check('public_node_content_' + name,
          result['result'] == pub_cases[name]['result'] == 'PASS'
          and result['checks'] == pub_cases[name]['checks']
          and public_responses(result['responses']) == pub_cases[name]['responses']
          and len(result['checks']) == pub_cases[name]['checkCount']
          and result['serviceTokenTested'] is False
          and result['serviceIdentityEvidence'] == 'external_native_receipt_required')
check('three_runs_sixteen_blocks', len(measured['cases']) == 3
      and sum(len(c['result']['checks']) for c in measured['cases']) == 16
      and public_cases['runs'] == 3 and public_cases['assertionBlocks'] == 16)
check('browser_observation_pin', sha(diag_path) == i['sourceBrowserObservationSha256'])
check('root_observation_pin', sha(T / 'native/collected05/machine-root-reconciled.json')
      == i['freshRootObservationSha256'])
check('journal_pin', sha(T / 'native/collected05/machine-ca-journal.json')
      == roots['journalSha256'] == x['caJournalSha256'])
check('native_failure_preserved', parent['status'] == child['status'] == 'failed'
      and parent['childComplete'] is True and child['stage'] == 'completed'
      and parent['machineRootStoreRestored'] is False
      and child['currentUserRootsRestored'] is False
      and x['originalChildStatus'] == 'failed'
      and x['originalMachineRootStoreRestored'] is False
      and x['originalCurrentUserRootsRestored'] is False)
check('observed_identity_and_tls', child['https'] is True
      and child['tlsBypassUsed'] is False
      and child['standardAccountObserved'] is True
      and child['actualAppAndRuntimeOwnerSidMatched'] is True
      and child['fixedTrustDiagnosticObserved'] is True)
check('own_ca_removed_without_exact_global_rollback', parent['machineCaRemoved'] is True
      and roots['ownCaAbsent'] is True and roots['rootBeforeCount'] == 17
      and roots['rootAfterCount'] == 18 and roots['missing'] == []
      and roots['allPreexistingRootsStillPresent'] is True
      and roots['baselineSetEqual'] is False and len(roots['added']) == 1
      and roots['added'][0]['thumbprint'] == 'F40042E2E5F7E8EF8189FED15519AECE42C3BFA2')
check('public_root_observation', all(public_roots[k] == v for k, v in roots.items()
      if k != 'journalPath') and public_roots['causeOfAdditionalRoot'] == 'not_measured'
      and public_roots['wholeRootStoreRestored'] is False
      and x['currentUserRootDeltaCause'] == 'not_measured')
check('journal_identity_and_scope', journal['caSha256'] == x['caPublicDerSha256']
      == '7300756c53ffafbc9365e0e10dce272c8e785438b4f77246271c34242ed70424'
      and journal['caThumbprint'] == '139EB75C16E666F752AF4CBC9627CA1CB1EC8881'
      and journal['installationId'] == '6daf8726-df6f-49d4-8568-2ef4668781f9'
      and journal['store'] == 'LocalMachineRoot'
      and len(journal['rootBefore']) == 17 and journal['ownCaAbsentBefore'] is True)
check('public_preservation_matches_sanitized_receipt', public_preservation == preservation)
check('preservation_scope', preservation['priorServiceStatesAndModesPreserved'] is True
      and preservation['ownServicesStoppedAndManual'] is True
      and preservation['ownTasksRemaining'] == 0
      and preservation['priorServicePidComparisonNotUsedBecauseUserPowerCycled'] is True
      and preservation['newAccountStandard'] is True
      and preservation['dAccessed'] is False
      and preservation['vmPowerOrSnapshotChangedByAgent'] is False)
job_path = T / 'native/jobs/BrowserMachine02-c7b263a6.result.json'
job = read(job_path)
check('original_job_exit_one', sha(job_path) == i['originalHarnessJobSha256']
      and job['exitCode'] == i['originalHarnessJobExitCode'] == x['originalHarnessExitCode'] == 1
      and job['retryAllowed'] is False)
for role in i['harnessOnlyPins']:
    check('harness_receipt_pin_' + role['role'], sha(T / role['role']) == role['sha256'])
pins = read(T / 'browser-machine-ca-02/PINS.json')
for filename, key in [('BrowserResume48.ps1', 'browserSha256'),
                      ('ResumeLaunchBrowserMachine48.ps1', 'parentSha256'),
                      ('Remove-F1203TrialCa.ps1', 'recoverySha256')]:
    check('executed_harness_source_' + filename,
          sha(T / 'browser-machine-ca-02' / filename) == pins[key])
source_job = T / 'native/jobs/BrowserMachine02-c7b263a6.ps1'
source_text = source_job.read_text(encoding='utf-8-sig')
sha(source_job)
check('job_binds_approved_parent_and_child', pins['parentSha256'] in source_text
      and pins['browserSha256'] in source_text)
check('public_ca_pin', sha(T / 'browser-public-ca.cer') == pins['publicCaSha256']
      == journal['caSha256'])
for relative, expected in [
    ('application/manifest.json', i['applicationManifestSha256']),
    ('application/server/RackClick.Server.dll', x['serverSha256']),
    ('application/server/RackClick.Domain.dll',
     '5764510aa31d69f8f82846565b8cd535332df7004f61cb2970aa5929f01e3826')]:
    check('candidate_critical_pin_' + relative, sha(C / relative) == expected)
previous_path = R / 'evidence/s1-20261116/f12-02-http/EJECUCIONES.json'
previous = read(previous_path)
check('previous_http_proof_unchanged_and_not_reexecuted',
      sha(R / 'evidence/s1-20261116/f12-02-http/VERIFICACION-CIERRE.json')
      == i['previousHttpProofSha256']
      and int(previous['final']['counters']['total']) == 55
      and int(previous['final']['counters']['passed']) == 55
      and i['previousTotalCasesReused'] == 55
      and i['previousHttpRequestCasesReused'] == 52
      and i['previousAuxiliaryCasesReused'] == 3
      and i['previousHttpCasesRepeatedHere'] == 0)
for filename in ['RESULTADOS.md', 'MATRIZ.md']:
    sha(E / filename)
output = dict(schemaVersion=1, reviewer='independent f1202_review',
              utc=datetime.now(timezone.utc).isoformat(),
              mode='local_read_only_receipt_content_and_hash_checks',
              failedChecks=sum(not c['passed'] for c in checks), checks=checks,
              inspectedFileSha256=files,
              newNativeOrMfaRunsByReviewer=0, vmAccessByReviewer=False,
              implementationEditsByReviewer=False,
              checkerCorrections=['First run: 32 checks, 2 checker-assumption mismatches; not native test failures.',
                                  'Intermediate run: checker KeyError on a response without path; pass through unchanged.',
                                  'Public responses sanitize synthetic operation UUIDs; compare after that exact transformation.',
                                  'previousHttpProofSha256 refers to VERIFICACION-CIERRE.json, not EJECUCIONES.json.'],
              fullCandidateOrSourceTreeRehashRepeated=False,
              fullPackageVerificationReused='review-preparation/source05-final/PACKAGE05-CHECKS.json',
              cautions=['Original harness exit 1 and child failed retained.',
                        'CurrentUser and LocalMachine root snapshot equality are false.',
                        'Added root cause is not measured.',
                        'Native execution performed by coordinator, not reviewer.'])
(E / 'review/CONTROLES.json').write_text(json.dumps(output, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(json.dumps(dict(checks=len(checks), failedChecks=output['failedChecks'],
                     failures=[c['name'] for c in checks if not c['passed']]), ensure_ascii=False))
raise SystemExit(bool(output['failedChecks']))
