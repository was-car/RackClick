"""C1 S38..42 against an externally pinned candidate; fresh PG17, never installed QA.

Reuses historical assertions, not historical results. Raw captures stay private.
MFA-specific HTTP/log coverage is a separate Quality focus identified in evidence.
"""
from __future__ import annotations
import argparse
from dataclasses import replace
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import platform
import secrets
import sys
import time
import unittest
from urllib.parse import quote

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT/'development/server/tests'))
import pg_support as pg
from test_i03_faces_gui import configure
from test_i07_topology_api import candidate_inputs, ApiLab, ApiResult
from test_c1_log_secrets import secret_present


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ('workspace','candidate','output'):
        parser.add_argument('--'+key,type=Path,required=True)
    parser.add_argument('--expected-manifest-sha256',required=True)
    args = parser.parse_args()
    output = args.output.resolve()
    if output.exists() or not output.is_relative_to((ROOT/'.local').resolve()):
        parser.error('Output must be a NEW private directory under this checkout .local')
    manifest = candidate_inputs(args.candidate,args.expected_manifest_sha256)
    if manifest['schema'] != 51:
        parser.error('This attribution requires schema51')
    output.mkdir(parents=True)
    pg.protect_directory(output)
    dll=args.candidate.resolve()/'server/RackClick.Server.dll'
    configure(args.workspace.resolve(strict=True),output,dll)
    # Import after rebinding DLL/WORKSPACE: historical modules capture these names.
    from test_admin_members import MemberPostgres
    from test_admin_grants import GrantPostgres
    from test_admin_effective_permissions import EffectivePermissionsPostgres
    from test_admin_permission_races import PermissionRacePostgres
    from test_admin_user_state import UserStatePostgres
    from test_admin_user_password import UserPasswordPostgres
    from test_admin_session_revoke import SessionRevocationPostgres

    class LogSecretPostgres(UserPasswordPostgres):
        observations=[]
        def markers(self,*clients):
            values=[self.password,self.db.owner_password,self.db.runtime_password,
                    self.lab.admin_password,self.db.connection(self.lab.port)]
            for client in clients:
                if client.cookie:values.extend([client.cookie,client.cookie.split('=',1)[-1]])
                if client.csrf:values.append(client.csrf)
            rows=self.lab.sql(self.db,'SELECT password_hash FROM app_user; SELECT token_hash,csrf_hash FROM app_session')
            return values+rows.replace('|','\n').splitlines()
        def check_log(self,values,expect_error=False):
            self.server.close()
            data=self.server.log_path.read_bytes()
            self.assertGreater(len(data),0,'Actual capture must be nonempty')
            self.assertIn(b'Now listening',data,'Native logging must be active')
            if expect_error:self.assertIn(b'PostgresException',data,'Error must reach logger')
            self.assertFalse(secret_present(data,values),'Synthetic secret found; raw evidence stays private')
            # Controlled contamination tests detector sensitivity, not a product leak.
            for encoding in ('utf-8','utf-16-le'):
                for value in (values[0],quote(values[0],safe=''),json.dumps(values[0])[1:-1]):
                    self.assertTrue(secret_present(data+value.encode(encoding),values))
            self.observations.append(dict(case=self._testMethodName,bytes=len(data),
                rawCaptureSha256=sha(self.server.log_path),syntheticMarkers=len(values),
                stoppedAndFlushed=True,negativeControlDetected=True,errorPath=expect_error))
        def test_logs_login_reset_revoked_session(self):
            self.initialize();user,old=self.add_user('a01-log-target')
            values=self.markers(self.admin,old)
            password='a01-synthetic-'+secrets.token_urlsafe(24);values.append(password)
            self.expect(self.reset(user,password),200)
            self.expect(old.request('GET','/api/v1/me'),401)
            self.expect(pg.Client(self.server).login('a01-log-target',self.password),401)
            fresh=pg.Client(self.server);self.expect(fresh.login('a01-log-target',password),200)
            values+=self.markers(self.admin,fresh);self.check_log(values)
        def test_logs_failed_audit_rollback(self):
            self.initialize();user,target=self.add_user('a01-log-rollback')
            values=self.markers(self.admin,target)
            marker='a01-sql-'+secrets.token_hex(20);password='a01-rejected-'+secrets.token_urlsafe(24)
            values += [marker,password]
            self.lab.sql(self.db,"CREATE FUNCTION a01_reject() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN "
                "IF NEW.action='user.password.reset' THEN RAISE EXCEPTION "+pg.literal(marker)+"; END IF; RETURN NEW; END $$; "
                "CREATE TRIGGER a01_reject BEFORE INSERT ON audit_event FOR EACH ROW EXECUTE FUNCTION a01_reject();")
            before=self.snapshot();self.expect(self.reset(user,password),503)
            self.assertEqual(before,self.snapshot(),'Failed audit must roll back durable state')
            self.expect(target.request('GET','/api/v1/me'),200);self.check_log(values,True)
        def test_logs_rejected_database_password(self):
            self.initialize();self.server.close()
            password='a01-db-'+secrets.token_urlsafe(24);bad=replace(self.db,runtime_password=password)
            self.server=self.lab.start_server(bad)
            supplied='a01-login-'+secrets.token_urlsafe(24)
            self.expect(pg.Client(self.server).login('qa-admin',supplied),503)
            self.check_log([password,supplied,bad.connection(self.lab.port)],True)

    selected=[
        MemberPostgres('test_members_commit_immediate_replay_and_noop'),
        MemberPostgres('test_members_last_active_global_admin_and_self_removal'),
        GrantPostgres('test_grants_persistence_union_read_write_revocation'),
        GrantPostgres('test_grants_last_active_global_admin_and_historical_duplicates'),
        EffectivePermissionsPostgres('test_effective_composition_matches_me'),
        PermissionRacePostgres('test_permission_union_inventory_edit_two_customer_groups'),
        UserStatePostgres('test_state_last_active_global_admin_and_self_disable'),
        UserStatePostgres('test_state_sessions_reactivation_noop_and_replay'),
        UserStatePostgres('test_state_audit_rollback_exact_concurrency_and_cancel'),
        UserPasswordPostgres('test_password_sessions_persistence_lockout_inactive_and_replay'),
        UserPasswordPostgres('test_password_audit_rollback_exact_concurrency_login_and_cancel'),
        SessionRevocationPostgres('test_revoke_rollback_audit_and_operation_zero_partial_changes'),
        LogSecretPostgres('test_logs_login_reset_revoked_session'),
        LogSecretPostgres('test_logs_failed_audit_rollback'),
        LogSecretPostgres('test_logs_rejected_database_password'),
    ]
    sources=[Path(__file__)]+sorted({Path(sys.modules[cls.__module__].__file__) for test in selected
        for cls in type(test).__mro__ if cls.__module__ in sys.modules and
        getattr(sys.modules[cls.__module__],'__file__',None) and
        Path(sys.modules[cls.__module__].__file__).is_relative_to(ROOT/'development/server/tests')})
    sources+= [ROOT/'development/server/tests'/name for name in (
        'pg_support.py','test_i03_faces_gui.py','test_i03_group_role_matrix.py',
        'test_i07_topology_api.py','test_c1_log_secrets.py')]
    sources=sorted(set(sources));pins={p.relative_to(ROOT).as_posix():sha(p) for p in sources}
    for path in sources:
        target=output/'sources'/path.relative_to(ROOT);target.parent.mkdir(parents=True,exist_ok=True)
        target.write_bytes(path.read_bytes())
    record=dict(schemaVersion=1,result='FAIL',startedUtc=datetime.now(timezone.utc).isoformat(),
        schema=manifest['schema'],candidateManifestSha256=args.expected_manifest_sha256.lower(),
        serverSha256=sha(dll),frontendSha256=sha(args.candidate/'frontend/app.js'),candidateFiles=len(manifest['files']),
        sourcePins=pins,platform=platform.platform(),fixture='fresh PG17; real TCP HTTP; synthetic only',
        mfaProvider=False,dAccessed=False,vmAccessed=False,installed=False,sourceResultsReused=False)
    started=time.monotonic();lab=ApiLab('a01-c1')
    for test in selected:type(test).lab=lab
    try:
        with lab,(output/'tests.private.log').open('w',encoding='utf-8') as log:
            record['postgresql']=lab.sql('postgres','SHOW server_version')
            result=unittest.TextTestRunner(stream=log,verbosity=2,resultclass=ApiResult).run(unittest.TestSuite(selected))
            record.update(result='PASS' if result.wasSuccessful() else 'FAIL',testsRun=result.testsRun,
                failures=len(result.failures),errors=len(result.errors),skipped=len(result.skipped),cases=result.records,
                logObservations=LogSecretPostgres.observations,
                runtimePreparations=len(getattr(lab,'runtime_preparations',{})))
    except Exception as error:
        import traceback
        (output/'failure.private.log').write_text(traceback.format_exc(),encoding='utf-8')
        record['fixtureFailureType']=type(error).__name__
    finally:
        candidate_inputs(args.candidate,args.expected_manifest_sha256)
        record.update(candidateUnchanged=True,sourcesUnchanged=all(sha(ROOT/key)==value for key,value in pins.items()),
            labStopped=not lab.running,serversStopped=all(s.process.poll() is not None for s in lab.servers),
            seconds=round(time.monotonic()-started,3))
        (output/'result.json').write_text(json.dumps(record,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    print(json.dumps({k:v for k,v in record.items() if k not in ('sourcePins','cases','logObservations')},ensure_ascii=False))
    return 0 if all((record['result']=='PASS',record['labStopped'],record['serversStopped'],record['sourcesUnchanged'])) else 1


if __name__=='__main__':
    raise SystemExit(main())
