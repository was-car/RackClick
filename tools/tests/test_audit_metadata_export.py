"""Offline audit handoff: hostile input must not become public evidence."""
import copy
import importlib.util
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import uuid

ROOT=Path(__file__).resolve().parents[2]
SCRIPT=ROOT/'tools/export_audit_metadata.py'
def uid():return str(uuid.uuid4())
def fixture():
    row=dict(id=uid(),occurredAt='2026-12-01T10:00:00Z',actor=dict(id=uid(),userName='PRIVATE-NAME-<svg>'),requestId=uid(),action='PRIVATE-ACTION-CANARY',resourceId=uid())
    return dict(revision=3,events=[row],nextBeforeId=None)
def module():
    spec=importlib.util.spec_from_file_location('audit_export_under_test',SCRIPT)
    value=importlib.util.module_from_spec(spec);spec.loader.exec_module(value);return value

class AuditMetadataExport(unittest.TestCase):
    def test_only_fixed_metadata_is_exported_without_touching_input(self):
        value=fixture();before=copy.deepcopy(value)
        result=module().sanitize_pages([value]);self.assertEqual(value,before)
        self.assertEqual(result['events'],[{k:value['events'][0][k] for k in ('id','occurredAt','requestId','resourceId')}|{'actorId':value['events'][0]['actor']['id']}])
        self.assertNotIn('PRIVATE',json.dumps(result));self.assertNotIn('action',result['events'][0]);self.assertFalse(result['consistentSnapshot'])

    def test_raw_body_and_headers_are_not_valid_audit_pages(self):
        api=module()
        for field in ('before_json','after_json','headers','cookies','password','payload','traceId'):
            value=fixture();value[field]='PRIVATE-EXTRA'
            with self.subTest(field=field),self.assertRaises(api.ExportError):api.sanitize_pages([value])

    def test_nested_extras_and_non_uuid_fields_reject(self):
        api=module()
        for field in ('id','requestId','resourceId'):
            value=fixture();value['events'][0][field]='PRIVATE-NOT-ID'
            with self.subTest(field=field),self.assertRaises(api.ExportError):api.sanitize_pages([value])
        value=fixture();value['events'][0]['actor']['token']='PRIVATE-TOKEN'
        with self.assertRaises(api.ExportError):api.sanitize_pages([value])

    def test_pages_are_not_a_global_snapshot_and_duplicate_events_reject(self):
        api=module();first=fixture();first['nextBeforeId']=first['events'][-1]['id'];second=fixture();second['revision']=5
        result=api.sanitize_pages([first,second]);self.assertEqual(result['pageCount'],2);self.assertEqual(result['systemhausRevisions'],[3,5]);self.assertEqual(len(result['events']),2)
        self.assertFalse(result['consistentSnapshot']);self.assertEqual(result['coverage'],'captured_pages_only')
        with self.assertRaises(api.ExportError):api.sanitize_pages([first,first])

    def test_utc_timestamp_count_and_scalar_types_are_strict(self):
        api=module()
        values=[]
        for timestamp in ('2026-12-01T10:00:00','garbage','2100-02-31T00:00:00Z'):
            value=fixture();value['events'][0]['occurredAt']=timestamp;values.append(value)
        value=fixture();value['revision']=True;values.append(value)
        value=fixture();value['events']=value['events']*101;values.append(value)
        value=fixture();value['nextBeforeId']=uid();values.append(value)
        for value in values:
            with self.subTest(valueType='invalid finite contract'),self.assertRaises(api.ExportError):api.sanitize_pages([value])

    def test_duplicate_json_keys_and_invalid_unicode_reject(self):
        api=module()
        for data in (b'{"revision":1,"revision":2}',b'{"x":"\\ud800"}',b'\xff'):
            with self.subTest(kind='invalid JSON'),self.assertRaises(api.ExportError):api.read_page(data)

    def test_cursor_with_non_object_row_has_sanitized_rejection(self):
        api=module()
        for row in (None,False,[], 'PRIVATE-NON-OBJECT'):
            value=fixture();value['events']=[row];value['nextBeforeId']=uid()
            with self.subTest(rowType=type(row).__name__),self.assertRaises(api.ExportError):api.sanitize_pages([value])

    def test_cli_writes_new_output_and_preserves_existing_bytes(self):
        with tempfile.TemporaryDirectory() as name:
            base=Path(name);source=base/'page.json';output=base/'export.json';source.write_text(json.dumps(fixture()),'utf-8')
            cmd=[sys.executable,'-B',str(SCRIPT),'--input',str(source),'--output',str(output)]
            good=subprocess.run(cmd,capture_output=True,text=True);self.assertEqual(good.returncode,0,good.stdout);before=output.read_bytes()
            again=subprocess.run(cmd,capture_output=True,text=True);self.assertEqual(again.returncode,2);self.assertEqual(output.read_bytes(),before)
            self.assertNotIn(name,again.stdout+again.stderr);self.assertNotIn('PRIVATE',good.stdout+good.stderr+before.decode('utf-8'))

    def test_bad_or_oversized_input_creates_no_output_and_no_secret_diagnostic(self):
        with tempfile.TemporaryDirectory() as name:
            base=Path(name);source=base/'bad.json';output=base/'not-created.json'
            for value in (b'{PRIVATE-INPUT-CANARY',b'x'*(1024*1024+1)):
                source.write_bytes(value)
                result=subprocess.run([sys.executable,'-B',str(SCRIPT),'--input',str(source),'--output',str(output)],capture_output=True,text=True)
                self.assertEqual(result.returncode,2);self.assertFalse(output.exists());self.assertNotIn('PRIVATE',result.stdout+result.stderr);self.assertNotIn(name,result.stdout+result.stderr)

if __name__=='__main__':unittest.main()
