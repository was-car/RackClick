"""A02 Edge regression adapting existing scenarios to an externally pinned candidate.

New synthetic PG17 only. Developer observations are not Wascar acceptance.
Legacy frozen runners are never relaxed or overwritten.
"""
from __future__ import annotations
import argparse,hashlib,importlib,json,platform,re,secrets,sys,threading,time,uuid
from datetime import datetime,timezone
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'development/server/tests'))
sys.path.insert(0,str(ROOT/'tools/windows'))
import pg_support as pg
from test_i03_faces_gui import configure
from test_i07_topology_api import candidate_inputs,ApiLab
from windows_job import run_isolated

def sha(p):return hashlib.sha256(Path(p).read_bytes()).hexdigest()

def prepare_scenarios(output):
 """Versioned adapter only: preserve legacy files/assertions, wait for real enabled controls."""
 directory=output/'scenarios';directory.mkdir();records=[]
 for original in sorted((ROOT/'development/frontend/tests').glob('browser-admin-*.mjs')):
  text=original.read_text('utf-8-sig');changes=[]
  # .disabled does not include disabled fieldset ancestors; :disabled does.
  # This is an observed initial inventory-loader gate, not permission bypass.
  pattern=r'(async click\(selector\)\s*\{)'
  text,count=re.subn(pattern,lambda m:m.group(1)+"await this.wait(`!!document.querySelector(${JSON.stringify(selector)})&&!document.querySelector(${JSON.stringify(selector)}).matches(':disabled')`,'enabled click target');",text)
  if count:changes.append('Wait for effective enabled state including ancestor fieldsets before existing click')
  if original.name in ('browser-admin-effective-permissions.mjs','browser-admin-state.mjs','browser-admin-password.mjs','browser-admin-sessions.mjs'):
   old_name={'browser-admin-effective-permissions.mjs':'effectiveUser','browser-admin-state.mjs':'stateUser','browser-admin-password.mjs':'passwordUser','browser-admin-sessions.mjs':'sessionUser'}[original.name]
   assert old_name in text
   text=text.replace(old_name,'adminSelectedUser')
   changes.append('Use the current shared, visible adminSelectedUser selector; dependent user selectors are deliberately locked and must not be set programmatically')
  if original.name=='browser-admin-navigation.mjs':
   assert text.count('ids.length,12')==2
   text=text.replace('ids.length,12','ids.length,14');changes.append('Current navigation has 14 existing targets, including MFA and inventory-data, rather than historical12')
   old="writes.push({method:m.params.request.method,path:new URL(m.params.request.url).pathname});"
   assert old in text
   text=text.replace('errors=[],writes=[]','errors=[],writes=[],preferenceWrites=[]')
   text=text.replace(old,"(new URL(m.params.request.url).pathname==='/api/v1/me/preferences'&&m.params.request.method==='POST'?preferenceWrites:writes).push({method:m.params.request.method,path:new URL(m.params.request.url).pathname});")
   text=text.replace('12 destinos activados','14 destinos activados').replace('cero escrituras HTTP y todas las tablas SQL idénticas','cero escrituras administrativas; cambios personales de idioma separados y contrastados con SQL')
   text=text.replace('errors,readOnly:readonly,ownProfile:', 'errors,preferenceWrites,readOnly:readonly,ownProfile:')
   changes.append('Retain and report current POST /me/preferences locale persistence separately; preserve rejection of every other unexpected write')
  target=directory/original.name;target.write_text(text,'utf-8');records.append(dict(name=original.name,originalSha256=sha(original),executedSha256=sha(target),adaptations=changes))
 return directory,records

def main():
 p=argparse.ArgumentParser(description=__doc__)
 for name in ('workspace','candidate','output'):p.add_argument('--'+name,type=Path,required=True)
 p.add_argument('--expected-manifest-sha256',required=True)
 p.add_argument('--case',choices=('relations','navigation','effective','state','password','sessions','audit','lifecycle'),action='append')
 a=p.parse_args();out=a.output.resolve();candidate=a.candidate.resolve()
 if out.exists() or not out.is_relative_to((ROOT/'.local').resolve()):p.error('NEW private output under checkout/.local required')
 m=candidate_inputs(candidate,a.expected_manifest_sha256)
 if m['schema']!=51:p.error('A02 cohort schema51 required')
 out.mkdir(parents=True);pg.protect_directory(out);dll=candidate/'server/RackClick.Server.dll';front=candidate/'frontend'
 scenarios,adaptations=prepare_scenarios(out)
 tools=configure(a.workspace.resolve(),out,dll)
 # Imported after configure so old fixture globals cannot choose another DLL.
 from test_admin_effective_permissions_gui import durable,fixture as effective_fixture
 from test_admin_audit_gui import fixture as audit_fixture
 cases=a.case or ['relations','navigation','effective','lifecycle']
 source_paths=[Path(__file__),ROOT/'development/frontend/tests/browser-a02-lifecycle.mjs',ROOT/'development/frontend/tests/browser-client-changes-support.mjs',*sorted((ROOT/'development/frontend/tests').glob('browser-admin-*.mjs')),
   *[ROOT/'development/server/tests'/n for n in ('pg_support.py','test_i03_faces_gui.py','test_i03_group_role_matrix.py','test_i07_topology_api.py','test_admin_navigation_gui.py','test_admin_group_relations_gui.py','test_admin_effective_permissions_gui.py','test_admin_audit_gui.py','audit_administration_fixture.py')]]
 pins={s.relative_to(ROOT).as_posix():sha(s) for s in source_paths}
 for s in source_paths:
  target=out/'sources'/s.relative_to(ROOT);target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(s.read_bytes())
 report=dict(result='FAIL',startedUtc=datetime.now(timezone.utc).isoformat(),schema=51,
   candidateManifestSha256=a.expected_manifest_sha256.lower(),dllSha256=sha(dll),frontendSha256=sha(front/'app.js'),
   platform=platform.platform(),cases=[],sourcePins=pins,developerGuiTest=True,manualWascarAcceptance=False,
   vmAccessed=False,dAccessed=False,mfaProvider=False,installed=False,scenarioAdapters=adaptations)
 for case in cases:
  output=out/case
  if case in ('relations','navigation'):
   module=importlib.import_module('test_admin_'+('group_relations' if case=='relations' else 'navigation')+'_gui')
   def adapted_run(command,**kwargs):
    actual=list(command);source=Path(actual[1]);assert source.parent==ROOT/'development/frontend/tests'
    actual[1]=str(scenarios/source.name);return run_isolated(actual,**kwargs)
   module.run_isolated=adapted_run
   if case=='navigation':
    def administrative_durable(lab,db):
     admin=lab.sql(db,"SELECT id FROM app_user WHERE username='browser-admin'")
     tables=lab.sql(db,"SELECT tablename FROM pg_tables WHERE schemaname='public' ORDER BY tablename").splitlines()
     queries=[]
     for table in tables:
      where=f" WHERE owner_id<>'{admin}'" if table in ('user_preferences','user_preference_operation') else f" WHERE NOT(actor_id='{admin}' AND action='user.preference.set')" if table=='audit_event' else ''
      queries.append(f"SELECT md5(COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text)::text,'')) FROM public.\"{table}\" t"+where)
     # The exception is the known, requested language preference, never a blanket audit exclusion.
     invalid=lab.sql(db,f"SELECT count(*) FROM audit_event WHERE actor_id='{admin}' AND action='user.preference.set' AND ((after_json->>'key') IS DISTINCT FROM 'language' OR (after_json->>'value') NOT IN ('en','de','es'))")
     assert invalid=='0','Navigation changed a non-language preference'
     return lab.sql(db,' UNION ALL '.join(queries))+'\n'+lab.sql(db,f"SELECT COALESCE(theme,'') FROM user_preferences WHERE owner_id='{admin}'")
    module.durable=administrative_durable
   saved=sys.argv;sys.argv=[module.__file__,'--dll',str(dll),'--frontend',str(front),'--output',str(output)]
   try:rc=module.main()
   finally:sys.argv=saved
   result=json.loads((output/'fixture.json').read_text('utf-8'));report['cases'].append(dict(case=case,exitCode=rc,result=result['result'],labStopped=result['labStopped'],serversStopped=result['serversStopped'],inputsUnchanged=result['inputsUnchanged'],receiptSha256=sha(output/'fixture.json')))
   if rc:break
   continue
  output.mkdir();lab=ApiLab('a02-'+case);stop=threading.Event();errors=[];worker=None
  result=dict(case=case,result='FAIL')
  try:
   with lab:
    db=lab.create_database('a02-'+case)
    if case=='effective':data,password=effective_fixture(lab,db)
    elif case=='audit':data,password=audit_fixture(lab,db,'6')
    else:
     password=secrets.token_urlsafe(32)
     if lab.bootstrap(db,'browser-admin',password,dll=dll).returncode:raise RuntimeError('Synthetic bootstrap failed')
     house,admin=lab.sql(db,'SELECT id FROM systemhaus; SELECT id FROM app_user').splitlines()
     target,second=[str(uuid.uuid4())for _ in range(2)];name={'state':'state-reader','password':'password-reader','sessions':'session-reader','lifecycle':'a02-life-target'}[case]
     lab.sql(db,"BEGIN; "+
      f"INSERT INTO app_user(id,systemhaus_id,username,password_hash) SELECT '{target}',systemhaus_id,{pg.literal(name)},password_hash FROM app_user WHERE id='{admin}'; "+
      f"INSERT INTO app_user(id,systemhaus_id,username,password_hash) SELECT '{second}',systemhaus_id,'second-admin',password_hash FROM app_user WHERE id='{admin}'; "+
      f"INSERT INTO user_group_member SELECT systemhaus_id,'{second}',group_id FROM user_group_member WHERE user_id='{admin}'; COMMIT;",sensitive=True)
     data=dict(target=target,admin=admin)
    lab.grant_runtime(db)
    assert lab.sql(db,'SELECT count(*),max(version) FROM schema_migration')=='51|51'
    server=lab.start_server(db,dll=dll,frontend=front)
    def monitor():
     try:
      while not stop.is_set() and not (db.directory/'readonly.begin').exists():time.sleep(.02)
      if stop.is_set():return
      before=durable(lab,db);(db.directory/'readonly.ready').write_text('ready')
      while not stop.is_set() and not (db.directory/'readonly.end').exists():time.sleep(.02)
      if stop.is_set():return
      (db.directory/'readonly.result').write_text(json.dumps({'unchanged':before==durable(lab,db)}))
     except Exception as e:errors.append(type(e).__name__)
    worker=threading.Thread(target=monitor,daemon=True);worker.start();env=lab.environment()
    env.update(RACKCLICK_TEST_ORIGIN=server.origin,RACKCLICK_TEST_USERNAME='browser-admin',RACKCLICK_TEST_PASSWORD=password,
       RACKCLICK_TEST_OUTPUT=str(output),RACKCLICK_FIXTURE=json.dumps(data,ensure_ascii=True),RACKCLICK_SIGNALS=str(db.directory))
    if case=='effective':env['RACKCLICK_CASE']='1'
    elif case=='audit':env['RACKCLICK_CASE']='6'
    else:env.update(RACKCLICK_FIXTURE_TARGET=data['target'],RACKCLICK_FIXTURE_ADMIN=data['admin'])
    if case in ('password','lifecycle'):env['RACKCLICK_NEW_PASSWORD']=secrets.token_urlsafe(32)
    scenario=ROOT/'development/frontend/tests/browser-a02-lifecycle.mjs' if case=='lifecycle' else scenarios/('browser-admin-'+case+'.mjs' if case!='effective' else 'browser-admin-effective-permissions.mjs')
    with (output/'browser.private.log').open('wb') as log:done=run_isolated([str(tools['node']),str(scenario)],env=env,cwd=ROOT/'development/frontend',stdout=log,stderr=log,timeout=300)
    stop.set();worker.join(5);server.close()
    result.update(exitCode=done.returncode,monitorErrors=errors,postgresql=lab.sql('postgres','SHOW server_version'),runtimePrepared=db.name in lab.runtime_preparations)
    if done.returncode or errors:raise RuntimeError('Browser focus failed; raw diagnostics remain private')
    result['result']='PASS'
  except Exception as error:result['failureType']=type(error).__name__
  finally:
   stop.set()
   if worker:worker.join(5)
   lab.close();result.update(labStopped=not lab.running,serversStopped=all(s.process.poll() is not None for s in lab.servers))
   (output/'fixture.json').write_text(json.dumps(result,indent=2)+'\n','utf-8')
  report['cases'].append(result)
  if result['result']!='PASS':break
 report.update(result='PASS' if len(report['cases'])==len(cases) and all(c['result']=='PASS' for c in report['cases']) else 'FAIL',
    candidateUnchanged=candidate_inputs(candidate,a.expected_manifest_sha256)==m,sourcesUnchanged=all(sha(ROOT/n)==v for n,v in pins.items()),executedScenariosUnchanged=all(sha(scenarios/r['name'])==r['executedSha256'] for r in adaptations))
 (out/'result.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n','utf-8')
 print(json.dumps({k:v for k,v in report.items() if k not in ('sourcePins','scenarioAdapters')},ensure_ascii=False))
 return 0 if report['result']=='PASS' and report['sourcesUnchanged'] and report['candidateUnchanged'] else 1

if __name__=='__main__':raise SystemExit(main())
