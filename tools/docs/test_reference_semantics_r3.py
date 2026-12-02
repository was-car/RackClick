"""Semantic regression probes derived from reviewed UI callbacks, not execution tests."""
import json,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
def load():return json.loads((ROOT/'docs/manual/reference/inventory-contracts.json').read_text('utf-8'))
def actions(module):return next(c['actions']for c in load()['contracts']if c['module']==module)
def entry(module,suffix):
 matches=[e for e in actions(module)if any(s.endswith(suffix)for s in e['sourceSites'])]
 assert len(matches)==1,(module,suffix,len(matches))
 return matches[0]
class CallbackSemanticsTests(unittest.TestCase):
 def distinct(self,module,a,b):self.assertNotEqual(entry(module,a)['key'],entry(module,b)['key'])
 def test_create_site_not_documented_as_duplicate_rack(self):self.distinct('InventoryPanel',':241:276',':242:785')
 def test_batch_pairs_not_grouped_with_creating_rack(self):self.distinct('InventoryPanel',':259:72',':241:365')
 def test_focus_scroll_not_saved_intent_recovery(self):self.distinct('InventoryPanel',':241:151',':241:4918')
 def test_select_rack_not_select_cable(self):self.distinct('InventoryPanel',':242:264',':259:214')
 def test_device_selection_reset_not_click_click_reset(self):self.distinct('InventoryPanel',':241:906',':241:5195')
 def test_template_panel_open_is_not_receipt_query(self):
  e=entry('InventoryPanel',':241:4288')
  self.assertNotIn("Query the saved intent's state/receipt by GET",e['meaning']['en'])
  self.assertIn('open',e['meaning']['en'].lower())
 def test_hierarchy_expand_not_catalogue_toggle(self):self.distinct('InventoryPanel',':241:1096',':242:1072')
 def test_delete_hierarchy_does_not_share_batch_preview_contract(self):self.distinct('InventoryPanel',':241:674',':242:1662')
 def test_source_assignment_edit_not_identity_map_pagination(self):self.distinct('InventoryClientImport',':73:5',':79:351')
 def test_discard_source_files_not_discard_plan_only(self):self.distinct('InventoryClientImport',':75:403',':81:571')
 def test_open_manual_topology_not_seed_catalogue_topology(self):self.distinct('InventoryInternalTopology',':52:48',':52:225')
 def test_zoom_child_not_disclosure_toggle(self):self.distinct('MountedRack',':52:13',':62:4')
 def test_removing_pair_is_not_disconnect_existing_cable(self):
  e=entry('ConnectionBatchFields',':11:1214')
  self.assertIn('reserved',e['result']['en'].lower())
  self.assertIn('existing',e['result']['en'].lower())
 def test_device_rack_is_an_initial_choice_not_a_forced_destination(self):
  self.assertIn('choose another',entry('InventoryPanel',':241:449')['result']['en'].lower())
 def test_batch_tutorial_describes_two_selectors_per_side(self):
  d=json.loads((ROOT/'docs/manual/content/inventory-roles.json').read_text('utf-8'));c=next(c for c in d['chapters']if c['id']=='tech-batches')
  self.assertIn('two',c['steps']['en'][0]['action'].lower())
if __name__=='__main__':unittest.main()
