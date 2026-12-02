"""P05 final Edge matrix on NEW PG17: core, scoped CSV, navigation and recovery.

Each browser phase gets a fresh ASP.NET process over the SAME new private DB.
No installed QA/VM/service is touched; --validate-only never starts a lab/browser.
"""
import argparse
import csv
import hashlib
import json
from pathlib import Path
import subprocess
import traceback
import uuid
from pg_support import Lab, Client, NO_WINDOW, protect_directory, toolchain
from test_hardware_mounting_gui import fixture

ROOT = Path(__file__).resolve().parents[3]
COLLECTIONS = ('sites', 'buildings', 'rooms', 'racks', 'devices', 'portGroups', 'ports', 'connections')


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def load(path):
    return json.loads(path.read_text('utf-8-sig'))


def normalize(project):
    value = json.loads(json.dumps(project))
    for collection in COLLECTIONS:
        value[collection].sort(key=lambda row: row['id'])
    return value


def project_summary(project):
    value = normalize(project)
    encoded = json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(',', ':')).encode('utf-8')
    return dict(customerId=value['customerId'], revision=value['revision'], sha256=hashlib.sha256(encoded).hexdigest(),
                counts={collection: len(value[collection]) for collection in COLLECTIONS})


def projects(client, ids):
    result = {}
    for customer in (ids['customer'], ids['navigationCustomerB']):
        response = client.request('GET', f'/api/v1/customers/{customer}/project')
        if response.status != 200:
            raise RuntimeError('Authorized fixture inventory read failed')
        result[customer] = normalize(response.json())
    return result


def unchanged(actual, expected, label):
    if actual != expected:
        raise RuntimeError('Inventory identity/value/revision changed during ' + label)


def account(client, username, password):
    if client.login(username, password).status != 200:
        raise RuntimeError('Private fixture authentication failed')
    return client


def seed_scoped_exports(lab, db, ids, house):
    """Owner creates synthetic accounts only in this newly allocated database."""
    ids.update(navigationCustomerB=str(uuid.uuid4()), scopedReportUser='p05-scoped-reports',
               scopedReportUserId=str(uuid.uuid4()), scopedReportGroup=str(uuid.uuid4()))
    # Copy the already-private synthetic hash just as the base fixture does.
    # The scoped account has shell read and exactly read/export on A and B;
    # no administrator, import, edit or global export grant is added.
    lab.sql(db, f"""BEGIN;
        INSERT INTO customer(id,systemhaus_id,name) VALUES('{ids['navigationCustomerB']}','{house}','P05 empty navigation B');
        INSERT INTO app_user(id,systemhaus_id,username,password_hash)
        SELECT '{ids['scopedReportUserId']}',systemhaus_id,'{ids['scopedReportUser']}',password_hash
        FROM app_user WHERE username='hardware-admin' AND systemhaus_id='{house}';
        INSERT INTO user_group(id,systemhaus_id,name) VALUES('{ids['scopedReportGroup']}','{house}','P05 scoped reports');
        INSERT INTO user_group_member(systemhaus_id,user_id,group_id) VALUES('{house}','{ids['scopedReportUserId']}','{ids['scopedReportGroup']}');
        INSERT INTO permission_grant(id,systemhaus_id,user_group_id,capability,customer_id,customer_group_id)
        VALUES('{uuid.uuid4()}','{house}','{ids['scopedReportGroup']}','systemhaus.read',NULL,NULL),
              ('{uuid.uuid4()}','{house}','{ids['scopedReportGroup']}','inventory.read','{ids['customer']}',NULL),
              ('{uuid.uuid4()}','{house}','{ids['scopedReportGroup']}','reports.export','{ids['customer']}',NULL),
              ('{uuid.uuid4()}','{house}','{ids['scopedReportGroup']}','inventory.read','{ids['navigationCustomerB']}',NULL),
              ('{uuid.uuid4()}','{house}','{ids['scopedReportGroup']}','reports.export','{ids['navigationCustomerB']}',NULL),
              ('{uuid.uuid4()}','{house}','{ids['readGroup']}','inventory.read','{ids['navigationCustomerB']}',NULL);
        COMMIT;""", sensitive=True)


def set_translated_patch(client, project):
    """One authorized command establishes a NEW baseline before CSV exports."""
    if len(project['connections']) != 1:
        raise RuntimeError('Core must leave exactly one synthetic CSV cable')
    identity = client.request('GET', '/api/v1/me')
    if identity.status != 200:
        raise RuntimeError('Fixture identity read failed')
    customer = project['customerId']
    cable = project['connections'][0]['id']
    response = client.request('POST', f'/api/v1/customers/{customer}/commands',
                              dict(type='connections.update', payload=dict(connectionId=cable, patch='planned')),
                              {'If-Match': '"' + str(project['revision']) + '"',
                               'Idempotency-Key': str(uuid.uuid4()),
                               'X-RackClick-Actor': identity.json()['user']['id']})
    if response.status != 200:
        raise RuntimeError('Authorized synthetic patch preparation failed')
    expected = normalize(project)
    expected['revision'] += 1
    expected['connections'][0]['patch'] = 'planned'
    return expected, cable


def create_tail_cable(client, ids, csv_port):
    """Prepare only the tail's own new fixture through the ordinary batch API."""
    before = projects(client, ids)
    project = before[ids['customer']]
    if project['connections']:
        raise RuntimeError('A new tail fixture must not contain a cable yet')
    identity = client.request('GET', '/api/v1/me')
    if identity.status != 200:
        raise RuntimeError('Tail fixture identity read failed')
    note = 'P05 tail navigation/recovery synthetic cable'
    response = client.request('POST', f"/api/v1/customers/{ids['customer']}/commands",
                              dict(type='connections.createBatch', payload=dict(pairs=[dict(
                                  fromPortId=ids['legacyPort'], toPortId=csv_port, note=note)])),
                              {'If-Match': '"' + str(project['revision']) + '"',
                               'Idempotency-Key': str(uuid.uuid4()),
                               'X-RackClick-Actor': identity.json()['user']['id']})
    if response.status != 200:
        raise RuntimeError('Authorized tail cable preparation failed')
    after = projects(client, ids)
    current = after[ids['customer']]
    if current['revision'] != project['revision'] + 1 or len(current['connections']) != 1:
        raise RuntimeError('Tail cable preparation did not produce one complete commit')
    cable = current['connections'][0]
    if cable['fromPortId'] != ids['legacyPort'] or cable['toPortId'] != csv_port or cable['note'] != note:
        raise RuntimeError('Tail batch resolved another physical endpoint')
    for collection in COLLECTIONS:
        if collection != 'connections':
            unchanged(current[collection], project[collection], 'tail setup ' + collection)
    unchanged(after[ids['navigationCustomerB']], before[ids['navigationCustomerB']], 'tail setup empty B')
    return current


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('dll', 'frontend', 'output'):
        parser.add_argument('--' + name, type=Path, required=True)
    parser.add_argument('--candidate-manifest', type=Path)
    parser.add_argument('--quality-result', type=Path)
    parser.add_argument('--navigation-script', type=Path, required=True)
    parser.add_argument('--tail-only', action='store_true', help='New fixture; execute only navigation/recovery and restart persistence, not core or CSV browsers')
    parser.add_argument('--recovery-only', action='store_true', help='Implies --tail-only; new fixture and recovery/restart persistence only, without navigation browser')
    parser.add_argument('--prior-gui-result', type=Path, help='Separate preserved run whose core/CSV phases passed; never reuse that run or its DB')
    parser.add_argument('--prior-navigation-result', type=Path, help='Separate preserved run whose navigation passed; available only with --recovery-only')
    parser.add_argument('--validate-only', action='store_true')
    args = parser.parse_args()
    if args.recovery_only:
        args.tail_only = True
    dll = args.dll.resolve(strict=True)
    frontend = args.frontend.resolve(strict=True)
    navigation = args.navigation_script.resolve(strict=True)
    output = args.output.resolve()
    if not output.is_relative_to((ROOT / '.local').resolve()) or output.exists():
        raise RuntimeError('A new private output under this checkout .local is required')
    scripts = dict(core=ROOT / 'development/frontend/tests/browser-inventory-tools-p05.mjs',
                   csv=ROOT / 'development/frontend/tests/browser-inventory-rc9-csv-export-p05.mjs',
                   navigation=navigation,
                   recovery=ROOT / 'development/frontend/tests/browser-server-recovery-p05.mjs')
    pins = dict(serverSha256=sha(dll), frontendSha256=sha(frontend / 'app.js'),
                browserSources={key: sha(path.resolve(strict=True)) for key, path in scripts.items()})
    if args.candidate_manifest:
        manifest_path = args.candidate_manifest.resolve(strict=True)
        manifest = load(manifest_path)
        if manifest['serverSha256'] != pins['serverSha256'] or manifest['frontendSha256'] != pins['frontendSha256']:
            raise RuntimeError('Candidate manifest differs from the selected application')
        pins['candidateManifestSha256'] = sha(manifest_path)
    if args.quality_result:
        quality = load(args.quality_result.resolve(strict=True))
        if not quality['success'] or quality['serverSha256'] != pins['serverSha256'] or sha(Path(quality['quality']).resolve(strict=True)) != quality['qualitySha256']:
            raise RuntimeError('Quality snapshot differs from the selected candidate')
        pins['qualitySha256'] = quality['qualitySha256']
    prior_evidence = None
    if args.prior_gui_result:
        if not args.tail_only:
            raise RuntimeError('Separate prior GUI evidence is supported only with --tail-only')
        prior_path = args.prior_gui_result.resolve(strict=True)
        prior = load(prior_path)
        required = ('core', 'csv-admin', 'csv-scoped', 'csv-reader')
        phases = {item['name']: item['result'] for item in prior['phases']}
        if any(phases.get(name) != 'PASS' for name in required) or prior['serverSha256'] != pins['serverSha256'] or prior['frontendSha256'] != pins['frontendSha256']:
            raise RuntimeError('Prior core/CSV evidence does not match this candidate')
        prior_evidence = dict(path=str(prior_path), sha256=sha(prior_path),
                              phases=[dict(name=name, result='PASS') for name in required],
                              separateRunAndCluster=True, noPriorDatabaseOrInventoryReused=True)
    prior_navigation = None
    if args.prior_navigation_result:
        if not args.recovery_only:
            raise RuntimeError('Separate navigation evidence requires --recovery-only')
        prior_path = args.prior_navigation_result.resolve(strict=True)
        prior = load(prior_path)
        phases = {item['name']: item['result'] for item in prior['phases']}
        if phases.get('navigation') != 'PASS' or prior['serverSha256'] != pins['serverSha256'] or prior['frontendSha256'] != pins['frontendSha256']:
            raise RuntimeError('Prior navigation evidence does not match this candidate')
        prior_navigation = dict(path=str(prior_path), sha256=sha(prior_path),
                                phases=[dict(name='navigation', result='PASS')],
                                separateRunAndCluster=True, noPriorDatabaseOrInventoryReused=True)
    suite = 'recovery-only' if args.recovery_only else 'navigation-recovery-tail' if args.tail_only else 'full'
    if args.validate_only:
        print(json.dumps(dict(result='PREPARED', guiExecuted=False, newClusterStarted=False,
                              applicationStarted=False, freshOutput=str(output),
                              suite=suite, priorEvidence=prior_evidence,
                              priorNavigationEvidence=prior_navigation, **pins)))
        return 0
    output.mkdir(parents=True)
    protect_directory(output)
    lab = Lab('p05-inventory-tools-gui')
    report = dict(result='FAIL', vmAccessed=False, dAccessed=False, manualDemo50Accessed=False,
                  phases=[], resetsOnlyOwnAspNet=True,
                  suite=suite, coreAndCsvBrowsersExecuted=False, navigationBrowserExecuted=False,
                  priorEvidence=prior_evidence, priorNavigationEvidence=prior_navigation, **pins)
    try:
        with lab:
            report['newLabId'] = lab.id
            db = lab.create_database('p05-inventory-tools-gui')
            ids, password = fixture(lab, db, dll)
            house = lab.sql(db, 'SELECT id FROM systemhaus')
            seed_scoped_exports(lab, db, ids, house)
            lab.sql(db, f"UPDATE inventory_device SET properties=jsonb_set(properties,'{{notes}}','{{\"text\":\"P05-META-NEEDLE\"}}'::jsonb) WHERE id='{ids['legacy']}';")
            device, group, port = (str(uuid.uuid4()) for _ in range(3))
            lab.sql(db, f"""BEGIN;
                INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order,properties)
                VALUES('{device}','{house}','{ids['customer']}','rackEquipment','{ids['mixedRack']}',' CSV endpoint',1,1,'{{}}');
                INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order)
                VALUES('{group}','{house}','{ids['customer']}','{device}','rj45','LAN','',0);
                INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order)
                VALUES('{port}','{house}','{ids['customer']}','{device}','{group}','rj45',1,0);
                COMMIT;""")
            append = output / 'append-rack.json'
            append.write_text(json.dumps(dict(version='0.8-rack', note='P05 source Ω <img>',
                                             rackSize=24, devs=[], conns=[]), ensure_ascii=False), 'utf-8')
            source_csv = output / 'cables.csv'
            note = '  P05 CSV Ω <img>  '
            with source_csv.open('w', encoding='utf-8-sig', newline='') as stream:
                writer = csv.writer(stream, quoting=csv.QUOTE_ALL, lineterminator='\r\n')
                writer.writerow(['From Device', 'From Port#', 'From Type', 'To Device', 'To Port#', 'To Type', 'Cable/Note'])
                writer.writerow(['NAS legacy preservado', 1, 'rj45', ' CSV endpoint', 1, 'rj45', note])
            ids.update(rack=ids['mixedRack'], rackName='Rack mixto RC9', customerName='Hardware QA synthetic',
                       appendFiles=[str(append)], csvFile=str(source_csv),
                       csvExpected=[dict(fromPortId=ids['legacyPort'], toPortId=port, note=note)],
                       mapping=[dict(sourceIndex=0, assignments=[dict(index=0, site='P05 site',
                           building='P05 building', room='P05 room', rackName='P05 appended rack')])],
                       restrictedUser='hardware-reader', secondUser='hardware-second', sameActorSecondSession=True)
            lab.grant_runtime(db)
            lab.sql(db, f'GRANT EXECUTE ON FUNCTION public.rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) TO {db.runtime};')
            server = None

            def start_phase(label):
                nonlocal server
                if server is not None:
                    server.close()
                server = lab.start_server(db, dll=dll, frontend=frontend)
                if server.port == 55018:
                    server.close()
                    raise RuntimeError('Manual laboratory port is excluded')
                directory = output / label
                directory.mkdir(exist_ok=False)
                protect_directory(directory)
                return directory, account(Client(server), 'hardware-admin', password)

            def browser_phase(label, script, directory, username='hardware-admin', extra=None):
                env = lab.environment()
                # Do not inherit a prior phase/configuration or a caller's old fixture.
                for key in list(env):
                    if key.upper().startswith('RACKCLICK_'):
                        env.pop(key)
                env.update(RACKCLICK_TEST_ORIGIN=server.origin, RACKCLICK_TEST_USERNAME=username,
                           RACKCLICK_TEST_PASSWORD=password, RACKCLICK_TEST_OUTPUT=str(directory),
                           RACKCLICK_FIXTURE=json.dumps(ids), RACKCLICK_P05_GUI_APPROVED='1')
                env.update(extra or {})
                with (directory / 'browser.private.log').open('wb') as stream:
                    result = subprocess.run([str(toolchain()['node']), str(script)], cwd=ROOT / 'development/frontend',
                                            env=env, stdout=stream, stderr=subprocess.STDOUT,
                                            timeout=500, creationflags=NO_WINDOW)
                if result.returncode:
                    raise RuntimeError('P05 browser phase failed: ' + label + '; retain private diagnostic')
                result = load(directory / 'browser.json')
                if result.get('result') != 'PASS':
                    raise RuntimeError('P05 browser phase did not report PASS: ' + label)
                report['phases'].append(dict(name=label, result='PASS', browserResult=result,
                                             sourceSha256=sha(script), privateLogSha256=sha(directory / 'browser.private.log')))
                return result

            core = None
            if args.tail_only:
                setup_dir, observer = start_phase('recovery' if args.recovery_only else 'navigation')
                if args.recovery_only:
                    recovery_dir = setup_dir
                else:
                    navigation_dir = setup_dir
                empty_b = projects(observer, ids)[ids['navigationCustomerB']]
                if any(empty_b[name] for name in COLLECTIONS):
                    raise RuntimeError('Navigation customer B must start empty')
                expected_core = create_tail_cable(observer, ids, port)
                report['tailFixturePreparation'] = dict(command='connections.createBatch', pairs=1,
                                                       reusedPriorRunDatabase=False, revision=expected_core['revision'])
            else:
                core_dir, observer = start_phase('core')
                empty_b = projects(observer, ids)[ids['navigationCustomerB']]
                if any(empty_b[name] for name in COLLECTIONS):
                    raise RuntimeError('Navigation customer B must start empty')
                core = browser_phase('core', scripts['core'], core_dir)
                expected_core = normalize(load(core_dir / 'p05-final-project.private.json'))
                unchanged(projects(observer, ids), {ids['customer']: expected_core, ids['navigationCustomerB']: empty_b}, 'core completion')

                csv_admin_dir, observer = start_phase('csv-admin')
                unchanged(projects(observer, ids), {ids['customer']: expected_core, ids['navigationCustomerB']: empty_b}, 'ASP.NET restart after core')

            expected_patch, cable_id = set_translated_patch(observer, expected_core)
            ids['csvConnectionId'] = cable_id
            baseline = {ids['customer']: expected_patch, ids['navigationCustomerB']: empty_b}
            unchanged(projects(observer, ids), baseline, 'one authorized patch preparation')
            report['patchPreparation'] = dict(command='connections.update', patch='planned', customerId=ids['customer'],
                                               connectionId=cable_id, revisionBefore=expected_core['revision'],
                                               revisionAfter=expected_patch['revision'])

            if not args.tail_only:
                for phase, username in (('admin', 'hardware-admin'), ('scoped', ids['scopedReportUser']), ('reader', 'hardware-reader')):
                    if phase == 'admin':
                        directory = csv_admin_dir
                    else:
                        directory, observer = start_phase('csv-' + phase)
                    unchanged(projects(observer, ids), baseline, 'before CSV ' + phase)
                    config = dict(formatVersion=1, phase=phase, origin=server.origin, output=str(directory),
                                  username=username, password=password,
                                  fixture=dict(customerA=ids['customer'], customerB=ids['navigationCustomerB']))
                    config_path = output / ('csv-' + phase + '.config.private.json')
                    config_path.write_text(json.dumps(config, ensure_ascii=False), 'utf-8')
                    browser_phase('csv-' + phase, scripts['csv'], directory, username,
                                  dict(RACKCLICK_P05_CSV_GUI_APPROVED='1', RACKCLICK_P05_CSV_CONFIG_PATH=str(config_path)))
                    unchanged(projects(observer, ids), baseline, 'after CSV ' + phase)
                    report['phases'][-1]['csvResult'] = load(directory / ('csv-export-' + phase + '-sanitized.json'))

                report['coreAndCsvBrowsersExecuted'] = True
                navigation_dir, observer = start_phase('navigation')
            if not args.recovery_only:
                unchanged(projects(observer, ids), baseline, 'before independent navigation')
                browser_phase('navigation', scripts['navigation'], navigation_dir, extra=dict(
                    RACKCLICK_P05_NAVIGATION_APPROVED='1', RACKCLICK_P05_SOURCE_FRONTEND=str(ROOT / 'development/frontend')))
                unchanged(projects(observer, ids), baseline, 'after independent navigation')
                report['navigationBrowserExecuted'] = True
                recovery_dir, observer = start_phase('recovery')
            unchanged(projects(observer, ids), baseline, 'before recovery composition')
            browser_phase('recovery', scripts['recovery'], recovery_dir)
            unchanged(projects(observer, ids), baseline, 'after recovery composition')
            report['phases'][-1]['compositionResult'] = load(recovery_dir / 'server-recovery-composition.json')

            _, observer = start_phase('persistence')
            second = account(Client(server), 'hardware-second', password)
            unchanged(projects(second, ids), baseline, 'final restart and different authorized actor')
            report.update(result='PASS', schema=lab.sql(db, 'SELECT max(version) FROM schema_migration'),
                          postgresql=lab.sql('postgres', 'SHOW server_version'),
                          browserResult=core, finalProjects=[project_summary(value) for value in baseline.values()],
                          aspNetRestartPersistence=True, differentAuthorizedAccountReadsExactInventory=True,
                          scopedGlobalCapabilities=['systemhaus.read'], scopedCustomerCapabilities=['inventory.read', 'reports.export'],
                          readerHasReadBothCustomersAndNoExport=True, ownAspNetProcesses=len(lab.servers))
    except BaseException as error:
        report['failureType'] = type(error).__name__
        (output / 'failure.private.log').write_text(traceback.format_exc(), 'utf-8')
    finally:
        report.update(ownClusterStopped=not lab.running,
                      ownServersStopped=all(s.process.poll() is not None for s in lab.servers))
        (output / 'RESULTADOS.json').write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', 'utf-8')
        print(json.dumps(dict(result=report['result'],
                              phases=[dict(name=phase['name'], result=phase['result']) for phase in report['phases']],
                              failureType=report.get('failureType'),
                              ownClusterStopped=report['ownClusterStopped'],
                              ownServersStopped=report['ownServersStopped']), ensure_ascii=True))
    return 0 if report['result'] == 'PASS' else 1


if __name__ == '__main__':
    raise SystemExit(main())
