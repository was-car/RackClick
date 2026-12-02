"""Run unchanged connection57/58 and concurrent API race against pinned49."""
import argparse,hashlib,importlib,json,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
from test_i03_faces_gui import configure
from test_i03_group_role_matrix import MatrixLab

def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def main():
 p=argparse.ArgumentParser();p.add_argument('--workspace',type=Path,required=True);p.add_argument('--candidate',type=Path,required=True);p.add_argument('--output',type=Path,required=True);p.add_argument('--scenario',choices=['batch','edit','api-race'],required=True);a=p.parse_args()
 c=a.candidate.resolve(strict=True);c.relative_to(ROOT/'.local');out=a.output.resolve();out.relative_to(ROOT/'.local');assert not out.exists();out.mkdir(parents=True)
 m=json.loads((c/'CANDIDATE.json').read_text('utf-8'));assert len(m['files'])==77 and m['schema']==49
 assert m['serverSha256']=='92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d'
 for r in m['files']:assert sha(c/r['path'])==r['sha256']
 tools=configure(a.workspace.resolve(strict=True),out,c/'server/RackClick.Server.dll')
 if a.scenario=='api-race':
  mod=importlib.import_module('test_inventory_postgres');mod.Lab=MatrixLab;mod.WORKSPACE=ROOT;mod.DEFAULT_DLL=c/'server/RackClick.Server.dll'
  sys.argv=[mod.__file__,'--filter','test_two_writers_same_port_only_one_cable_commits','--evidence',str(out/'result')]
 else:
  mod=importlib.import_module('test_quince_frontend_gui');mod.Lab=MatrixLab;mod.toolchain=lambda:tools
  sys.argv=[mod.__file__,'--case','57'if a.scenario=='batch'else'58','--dll',str(c/'server/RackClick.Server.dll'),'--frontend',str(c/'frontend'),'--output',str(out/'result')]
 code=1
 try:code=mod.main()
 finally:
  for r in m['files']:assert sha(c/r['path'])==r['sha256']
  record=dict(result='PASS'if code==0 else'FAIL',exitCode=code,scenario=a.scenario,schema=49,harness=Path(mod.__file__).relative_to(ROOT).as_posix(),harnessSha256=sha(Path(mod.__file__)),wrapperSha256=sha(Path(__file__)),serverSha256=m['serverSha256'],frontendSha256=m['frontendSha256'],candidateUnchanged=True,dAccessed=False,vmAccessed=False,productChanged=False)
  (out/'invocation.json').write_text(json.dumps(record,indent=2)+'\n','utf-8')
 return code
if __name__=='__main__':raise SystemExit(main())
