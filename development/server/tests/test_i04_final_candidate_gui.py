"""I04 final-candidate integration using unchanged reviewed C2 scenarios.

Each invocation uses a fresh PG17 cluster and restricted schema49 runtime.
Only new fixture adapters are allowed; no product/history/QA/VM mutation.
"""
import argparse,hashlib,importlib,json,sys,difflib
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'development/server/tests'))
import pg_support as pg
from test_i03_faces_gui import configure
from test_i03_group_role_matrix import MatrixLab

CASES={
 'hierarchy':('test_quince_frontend_gui',['--case','59']),
 'rack':('test_rack_variants_gui',[]),
 'duplicate':('test_duplicate_variants_gui',[]),
 'order':('test_order_variants_gui',[]),
 'delete-impact':('test_delete_impact_variants_gui',[]),
 'delete-permission':('test_inventory_operation_status_gui',['--scenario','delete-permission']),
 'delete-batch':('test_delete_batch_gui',[]),
}
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()

def main():
 p=argparse.ArgumentParser();p.add_argument('--workspace',type=Path,required=True);p.add_argument('--candidate',type=Path,required=True);p.add_argument('--output',type=Path,required=True);p.add_argument('--scenario',choices=CASES,required=True);p.add_argument('--adapt-schema49',action='store_true');args=p.parse_args()
 candidate=args.candidate.resolve(strict=True);candidate.relative_to(ROOT/'.local');output=args.output.resolve();output.relative_to(ROOT/'.local')
 assert not output.exists();output.mkdir(parents=True);pg.protect_directory(output)
 manifest=json.loads((candidate/'CANDIDATE.json').read_text('utf-8'));assert manifest['schema']==49
 assert manifest['serverSha256']=='92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d'
 assert manifest['frontendSha256']=='5294fd87a263ec700a4901466535070f270b0db943f69997a62985cb128f4c0e'
 for row in manifest['files']:assert sha(candidate/row['path'])==row['sha256']
 tools=configure(args.workspace.resolve(strict=True),output,candidate/'server/RackClick.Server.dll')
 name,extra=CASES[args.scenario];module=importlib.import_module(name);module.Lab=MatrixLab;module.toolchain=lambda:tools
 record=dict(scenario=args.scenario,schema=49,result='FAIL',sourceHarness=name,harnessSha256=sha(Path(module.__file__)),wrapperSha256=sha(Path(__file__)),schema49ExpectedRowsAdapter=False,navigationAdapter=None,candidateServer=manifest['serverSha256'],candidateFrontend=manifest['frontendSha256'],dAccessed=False,vmAccessed=False,buildExecuted=False)
 if args.scenario in ['rack','hierarchy']:
  browser_name='browser-rack-variants.mjs' if args.scenario=='rack' else 'browser-hierarchy-edit59.mjs'
  source=ROOT/'development/frontend/tests'/browser_name;value=source.read_text('utf-8')
  point='await infrastructure(first);';assert point in value
  addition="await first.button('Gestionar infraestructura');await first.wait(`document.querySelector('[data-hierarchy-details]')?.open===true&&document.querySelector('[data-hierarchy-details]').getBoundingClientRect().height>0`,'visible hierarchy disclosure');checks.push('Actual Manage infrastructure navigation opens a visible hierarchy disclosure before editing.');"
  adapted=value.replace(point,point+addition,1).replace("'./browser-quince-support.mjs'",json.dumps((ROOT/'development/frontend/tests/browser-quince-support.mjs').as_uri()))
  private=output/browser_name;private.write_text(adapted,'utf-8')
  (output/'navigation-adapter.diff').write_text(''.join(difflib.unified_diff(value.splitlines(True),adapted.splitlines(True),fromfile='existing-scenario',tofile='visible-navigation-adapter')),'utf-8')
  run=module.run_isolated
  def actual_browser(command,**kwargs):
   command=list(command);assert Path(command[1])==source;command[1]=str(private);return run(command,**kwargs)
  module.run_isolated=actual_browser
  record['navigationAdapter']=dict(originalPath=source.relative_to(ROOT).as_posix(),originalSha256=sha(source),actualSha256=sha(private),reason='Open and assert visible current disclosure before invoking existing edit scenarios')
 if args.scenario=='rack' and args.adapt_schema49:
  original=module.new_sql_rows
  def current_sql_rows(project,device_id,house):
   rows=original(project,device_id,house);device=next(d for d in project['devices']if d['id']==device_id)
   assert device['properties']['catalog']['presetKey']=='sw8p'
   for key in ['hardwareProfileKey','mountParentId','mountSlotKey']:assert device.get(key)is None
   rows['inventory_device'][0].update(hardware_profile_key=None,mount_parent_id=None,mount_slot_key=None,hardware_profile_revision=None)
   return rows
  module.new_sql_rows=current_sql_rows;record['schema49ExpectedRowsAdapter']=True
 sys.argv=[module.__file__,'--dll',str(candidate/'server/RackClick.Server.dll'),'--frontend',str(candidate/'frontend'),'--output',str(output/'result'),*extra]
 code=1
 try:code=module.main()
 finally:
  record['exitCode']=code;record['result']='PASS'if code==0 else'FAIL'
  for row in manifest['files']:assert sha(candidate/row['path'])==row['sha256']
  record['candidateUnchanged']=True
  (output/'invocation.json').write_text(json.dumps(record,ensure_ascii=False,indent=2)+'\n','utf-8')
 return code

if __name__=='__main__':raise SystemExit(main())
