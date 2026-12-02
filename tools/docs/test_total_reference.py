"""Documentation boundary regressions. Does not execute application modules."""
import copy,importlib.util,json,unittest
from pathlib import Path
from unittest.mock import patch
spec=importlib.util.spec_from_file_location('reference_builder',Path(__file__).with_name('build_total_reference.py'))
mod=importlib.util.module_from_spec(spec);spec.loader.exec_module(mod)
class ReferenceGateTests(unittest.TestCase):
 @classmethod
 def setUpClass(cls):
  cls.files={p.name:json.loads(p.read_text('utf-8'))for p in mod.DOC.glob('*.json')}
  cls.outputs=mod.build();cls.coverage=json.loads(cls.outputs['COVERAGE-TOTAL.json'])
 def with_fixture(self,name,mutate):
  fixtures=copy.deepcopy(self.files);mutate(fixtures[name])
  return patch.object(mod,'load',side_effect=lambda n:copy.deepcopy(fixtures[n]))
 def test_current_source_bindings_are_closed_without_claiming_runtime_or_total(self):
  mod.require_bound(self.coverage)
  self.assertFalse(self.coverage['totalCoverageClaimed']);self.assertFalse(self.coverage['independentReviewAccepted'])
 def test_added_control_cannot_pass_publication_binding_gate(self):
  def add(d):
   n=copy.deepcopy(d['nodes'][0]);n['id']+='-new-unreviewed';d['nodes'].append(n)
  with self.with_fixture('surface.json',add):out=mod.build()
  with self.assertRaisesRegex(ValueError,'documentation_binding_incomplete'):mod.require_bound(json.loads(out['COVERAGE-TOTAL.json']))
 def test_added_dynamic_field_cannot_hide_behind_generic_fields_renderer(self):
  def add(d):
   n=copy.deepcopy(d['fieldSchemas']['fieldInstances'][0]);n['instanceId']+='-new-field';d['fieldSchemas']['fieldInstances'].append(n)
  with self.with_fixture('surface.json',add):out=mod.build()
  with self.assertRaisesRegex(ValueError,'documentation_binding_incomplete'):mod.require_bound(json.loads(out['COVERAGE-TOTAL.json']))
 def test_unknown_source_binding_rejected(self):
  def change(d):d['contracts'][0]['fields'][0]['sourceSites'].append('missing.jsx:1:1')
  with self.with_fixture('admin-contracts.json',change),self.assertRaisesRegex(ValueError,'unknown-site'):mod.build()
 def test_missing_translation_is_not_silently_counted_as_documented(self):
  def change(d):del d['contracts'][0]['fields'][0]['validation']['de']
  with self.with_fixture('admin-contracts.json',change),self.assertRaisesRegex(ValueError,'validation'):mod.build()
 def test_changed_source_bytes_invalidate_snapshot(self):
  original=mod.source_bytes
  first=self.files['surface.json']['files'][0]['path']
  with patch.object(mod,'source_bytes',side_effect=lambda p:original(p)+b' 'if p==first else original(p)),self.assertRaisesRegex(ValueError,'source_changed'):mod.build()
 def test_unrecognized_classification_cannot_remove_a_descriptor(self):
  def change(d):d.setdefault('classifications',[]).append(dict(sourceSite='unknown-field',domain='fieldDescriptorIds',classification='metadata'))
  with self.with_fixture('shared-contracts.json',change),self.assertRaisesRegex(ValueError,'unknown-classification'):mod.build()
 def test_exclusion_requires_a_reason_in_each_language(self):
  def change(d):d['classifications'][0]['reason']={}
  with self.with_fixture('shared-contracts.json',change),self.assertRaisesRegex(ValueError,'classification_reason_missing'):mod.build()
 def test_embedded_contract_text_cannot_break_out_of_json_script(self):
  marker='</script><img src=x onerror=alert(1)>'
  def change(d):d['contracts'][0]['purpose']['es']=marker
  with self.with_fixture('admin-contracts.json',change):out=mod.build()['index.html'].decode()
  self.assertNotIn(marker,out);self.assertIn('\\u003c/script\\u003e',out)
if __name__=='__main__':unittest.main()
