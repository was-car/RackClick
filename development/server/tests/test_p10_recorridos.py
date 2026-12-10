"""Verify the language of real report, conflict, recovery and reauthentication journeys on one candidate."""
import argparse
import hashlib
import json
import subprocess
import xml.etree.ElementTree as ET
from pathlib import Path

from pg_support import Lab, NO_WINDOW, literal, protect_directory, toolchain
from test_inventory_spreadsheet_reports_gui import fixture
from test_p08_personal_settings import prepare_runtime


ROOT = Path(__file__).resolve().parents[3]
LANGUAGES = ('es', 'de', 'en')
CASES = {
    'recovery': ('MfaRecoveryHttpTests.BrowserCanGenerateCodesAndRecoverOnlyThroughNewAuthenticatorEnrollment',
                 'browser-mfa-recovery-result.json'),
    'reauth': ('MfaBrowserGuiTests.BrowserPreservesRc9AuthenticationAppearanceAndThreeLanguages',
               'browser-authentication-locales-result.json'),
}


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def browser_test(lab, scenario, candidate, directory, tests, language):
    assert sha(tests.parent/'RackClick.Server.dll') == sha(candidate/'server/RackClick.Server.dll')
    case, filename = CASES[scenario]
    env = lab.environment()
    env.update(RACKCLICK_TEST_PG_ADMIN=f'Host=127.0.0.1;Port={lab.port};Database=postgres;Username={lab.admin};Password={lab.admin_password};SSL Mode=Disable;Timeout=5;Command Timeout=15',
               RACKCLICK_MFA_GUI_FRONTEND=str(candidate/'frontend'), RACKCLICK_MFA_GUI_OUTPUT=str(directory),
               RACKCLICK_P3_FRONTEND=str(candidate/'frontend'), RACKCLICK_P3_REPOSITORY=str(ROOT),
               RACKCLICK_P3_MFA_OUTPUT=str(directory))
    if language:
        env['RACKCLICK_TEST_P10_LANGUAGE'] = language
    with (directory/'dotnet.private.log').open('wb') as log:
        subprocess.run([lab.dotnet, 'vstest', tests, '/TestCaseFilter:FullyQualifiedName~'+case,
                        '/ResultsDirectory:'+str(directory), '/Logger:trx;LogFileName=cases.trx'],
                       env=env, stdout=log, stderr=subprocess.STDOUT, timeout=300, check=True, creationflags=NO_WINDOW)
    trx = ET.parse(directory/'cases.trx').findall('.//{*}UnitTestResult')
    assert len(trx) == 1 and trx[0].get('outcome') == 'Passed'
    data = json.loads((directory/filename).read_bytes())
    assert data['result'] == 'PASS'
    return dict(case=case, checks=data['checks'], provider=data['provider'], transport=data['transport'])


def reports(lab, candidate, directory):
    db = lab.create_database('locale_reports')
    dll = candidate/'server/RackClick.Server.dll'
    ids, password = fixture(lab, db, dll)
    ids['literalRack'] = 'Sede Río · Großhandel & 東京'
    lab.sql(db, f"UPDATE inventory_rack SET name={literal(ids['literalRack'])} WHERE id='{ids['rackA']}'")
    prepare_runtime(lab, db)
    server = lab.start_server(db, dll=dll, frontend=candidate/'frontend')
    env = lab.environment()
    env.update(RACKCLICK_TEST_ORIGIN=server.origin, RACKCLICK_TEST_USERNAME='move-admin', RACKCLICK_TEST_PASSWORD=password,
               RACKCLICK_TEST_OUTPUT=str(directory), RACKCLICK_FIXTURE=json.dumps(ids))
    with (directory/'browser.private.log').open('wb') as log:
        subprocess.run([toolchain()['node'], 'tests/browser-p10-recorridos-reports.mjs'], cwd=ROOT/'development/frontend',
                       env=env, stdout=log, stderr=subprocess.STDOUT, timeout=200, check=True, creationflags=NO_WINDOW)
    record = json.loads((directory/'browser.json').read_bytes())
    assert record['result'] == 'PASS' and not record['jsExceptions']
    return dict(browser=record['browser'], checks=record['checks'], cases=json.loads((directory/'paths.json').read_bytes()))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('scenario', choices=['reports', 'recovery', 'reauth'])
    parser.add_argument('--candidate', type=Path, required=True)
    parser.add_argument('--tests', type=Path)
    parser.add_argument('--language', choices=LANGUAGES, help='Run an individual MFA recovery language')
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    candidate, directory = args.candidate.resolve(strict=True), args.output.resolve()
    if not directory.is_relative_to(ROOT/'.local'):
        parser.error('Use a new private directory under .local')
    if args.scenario != 'reports' and not args.tests:
        parser.error('MFA requires the matching compiled test assembly')
    if args.language and args.scenario != 'recovery':
        parser.error('A language override is only used for the recovery scenario')
    directory.mkdir(parents=True, exist_ok=False)
    protect_directory(directory)
    runs = {}
    with Lab('p10-'+args.scenario) as lab:
        if args.scenario == 'reports':
            runs['reports'] = reports(lab, candidate, directory)
        else:
            languages = (args.language,) if args.language else LANGUAGES
            for language in languages if args.scenario == 'recovery' else (None,):
                sub = directory/(language or 'three-languages')
                sub.mkdir()
                runs[language or 'three-languages'] = browser_test(
                    lab, args.scenario, candidate, sub, args.tests.resolve(strict=True), language)
        pg = lab.sql('postgres','SHOW server_version')
    assert not lab.running
    output = dict(result='PASS', scenario=args.scenario, runs=runs, postgresql=pg, clusterStopped=True,
                  serverSha256=sha(candidate/'server/RackClick.Server.dll'), frontendSha256=sha(candidate/'frontend/app.js'))
    (directory/'result.json').write_text(json.dumps(output,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
    print(args.scenario, 'PASS', len(runs))


if __name__ == '__main__':
    main()
