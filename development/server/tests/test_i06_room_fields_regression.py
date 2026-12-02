"""Bind the unchanged I06.02 field assertions to the complete I06 candidate50."""
import argparse,json,sys
from pathlib import Path
from test_i06_room_routes_gui import candidate_inputs
from test_i03_faces_gui import configure
from test_i03_group_role_matrix import MatrixLab
import test_room_fields_gui as fields
def main():
 p=argparse.ArgumentParser();p.add_argument('--workspace',type=Path,required=True);p.add_argument('--candidate',type=Path,required=True);p.add_argument('--expected-manifest-sha256',required=True);p.add_argument('--output',type=Path,required=True);a=p.parse_args()
 dll,front,schema,count,manifest=candidate_inputs(a.candidate,a.expected_manifest_sha256)
 assert schema==50 and count==78
 output=a.output.resolve();tools=configure(a.workspace.resolve(strict=True),output,dll)
 fields.Lab=MatrixLab;fields.toolchain=lambda:tools
 sys.argv=[sys.argv[0],'--dll',str(dll),'--frontend',str(front),'--output',str(output)]
 result=fields.main()
 report=json.loads((output/'fixture.json').read_text('utf-8'));report.update(binding='Unchanged historical field assertions; MatrixLab native runtime50 and externally pinned complete candidate',schemaVersion=schema,candidateFileCount=count,externalManifestSha256=manifest)
 (output/'result.json').write_text(json.dumps(report,indent=2)+'\n','utf-8')
 return result
if __name__=='__main__':raise SystemExit(main())
