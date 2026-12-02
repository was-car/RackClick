"""Pure guide checks: no services, database, prior browser records or product writes."""
import copy
import importlib.util
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import unittest

ROOT = Path(__file__).resolve().parents[2]

# Only the browser boundary is adapted. These tests execute the generated model
# and UI handlers themselves, with actual Promise/File behavior and stored JSON.
UI_HARNESS = r'''
const assert=require('node:assert/strict');
const guide=JSON.parse(PAYLOAD);
const modelCode=MODEL_CODE, uiCode=UI_CODE;
const model=new Function(modelCode+';return a02CreateModel;')()(guide);
const now='2026-12-01T10:00:00.000Z';
function item(value='') {
 return {value,textContent:'',dataset:{},disabled:false,checked:false,files:[],listeners:{},
  addEventListener(type,handler){(this.listeners[type]??=[]).push(handler)},
  async fire(type){for(const handler of this.listeners[type]??[])await handler({target:this})}};
}
function harness(initial) {
 const persisted=new Map();if(initial)persisted.set(model.storageKey,JSON.stringify(initial));
 const storage={getItem:key=>persisted.get(key)??null,setItem:(key,value)=>persisted.set(key,value)};
 const controls=Object.fromEntries(['a02-context','notice','reviewer','browser','language','print','export','import'].map(id=>[id,item()]));
 controls['a02-context'].textContent=JSON.stringify(guide);
 const rows=guide.caseIds.map(id=>{
  const fields={'[data-result]':item('pending'),'[data-notes]':item(),'[data-stamp]':item(),'[data-save]':item()};
  if(id==='A02-90')fields['[data-accept]']=item();
  return {dataset:{case:id},fields,querySelector:key=>fields[key]??null,querySelectorAll:()=>[fields['[data-result]'],fields['[data-notes]'],...(fields['[data-accept]']?[fields['[data-accept]']]:[])]};
 });
 const document={documentElement:{},getElementById:id=>controls[id],querySelectorAll:selector=>selector==='[data-case]'?rows:selector==='[data-requires-ready]'?[controls.export,controls.import,...rows.map(row=>row.fields['[data-save]'])]:[]};
 new Function('document','localStorage','navigator','window',modelCode+'\n'+uiCode)(document,storage,{userAgent:'Test browser'},{addEventListener(){}});
 return {controls,rows,persisted,storage};
}
function copy(records) {return model.envelope(records,'Wascar','Test browser',now)}
function record(id,notes,status='pending') {return model.record(id,status,notes,'Wascar','Test browser',now,false)}
function beginImport(h,copy) {
 let release;const deferred=new Promise(resolve=>{release=resolve});
 const file=new File([JSON.stringify(copy)],'a02-results.json',{type:'application/json'});
 Object.defineProperty(file,'text',{value:()=>deferred});h.controls.import.files=[file];
 const done=h.controls.import.fire('change');return {done,release:()=>release(JSON.stringify(copy))};
}
'''


class A02GuideTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        path = ROOT / 'tools/build_a02_qa_guide.py'
        if not path.exists():
            cls.generator = None
            return
        spec = importlib.util.spec_from_file_location('a02_guide', path)
        cls.generator = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(cls.generator)

    def data(self):
        self.assertIsNotNone(self.generator, 'A02 generator is not implemented')
        return json.loads((ROOT / 'docs/QA-A02-LOCAL.json').read_text('utf-8'))

    def run_ui(self, checks):
        # UI-only tests consume the rendered page, leaving the coordinator's
        # concurrently prepared instance/configuration file untouched.
        page = (ROOT / 'GUIA-QA-A02.html').read_text('utf-8')
        context = json.loads(re.search(r'<script id="a02-context" type="application/json">([\s\S]*?)</script>', page).group(1))
        context['instance'] = {'id': 'a02-test-independent', 'origin': 'http://127.0.0.1:49123'}
        context['ready'] = True
        payload = json.dumps(context, ensure_ascii=False)
        script = UI_HARNESS.replace('PAYLOAD', json.dumps(payload)).replace('MODEL_CODE', json.dumps(self.generator.MODEL_SCRIPT)).replace('UI_CODE', json.dumps(self.generator.UI_SCRIPT))
        node = shutil.which(os.environ.get('RACKCLICK_NODE', 'node'))
        self.assertIsNotNone(node, 'Node is required for the pure UI consumer test')
        result = subprocess.run([node, '-e', script + '\n(async()=>{' + checks + '})().catch(error=>{console.error(error);process.exitCode=1;});'], text=True, capture_output=True, check=False)
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)

    def test_language_switch_updates_only_unsaved_stamps_without_repainting_drafts(self):
        self.run_ui(r'''
const h=harness(copy({'A02-86':record('A02-86','saved literal <b>name</b>')}));
const savedStamp=h.rows[0].fields['[data-stamp]'].textContent;
const before=h.storage.getItem(model.storageKey);
h.rows[1].fields['[data-notes]'].value='draft remains untouched 東京';
await h.rows[1].fields['[data-notes]'].fire('input');
h.rows[1].fields['[data-result]'].value='fail';
await h.rows[1].fields['[data-result]'].fire('input');
assert.equal(h.rows[1].fields['[data-stamp]'].textContent,'Sin resultado guardado.');
for(const language of ['en','de','es']) {
 h.controls.language.value=language;await h.controls.language.fire('change');
 assert.equal(h.rows[1].fields['[data-stamp]'].textContent,guide.labels[language].notSaved);
 assert.equal(h.rows[0].fields['[data-stamp]'].textContent,savedStamp);
 assert.equal(h.rows[1].fields['[data-notes]'].value,'draft remains untouched 東京');
 assert.equal(h.rows[1].fields['[data-result]'].value,'fail');
 assert.equal(h.storage.getItem(model.storageKey),before);
}
''')

    def test_import_rechecks_drafts_after_deferred_file_read(self):
        self.run_ui(r'''
const h=harness(copy({'A02-86':record('A02-86','saved note')}));
const before=h.storage.getItem(model.storageKey);
const pending=beginImport(h,copy({'A02-87':record('A02-87','imported note')}));
h.rows[0].fields['[data-notes]'].value='new unsaved observation during file read';
await h.rows[0].fields['[data-notes]'].fire('input');
h.rows[0].fields['[data-result]'].value='fail';
await h.rows[0].fields['[data-result]'].fire('input');
pending.release();await pending.done;
assert.equal(h.rows[0].fields['[data-notes]'].value,'new unsaved observation during file read');
assert.equal(h.rows[0].fields['[data-result]'].value,'fail');
assert.equal(h.storage.getItem(model.storageKey),before);
assert.equal(h.controls.notice.textContent,guide.labels.es.draftImport);
''')

    def test_import_preserves_other_tab_save_during_deferred_file_read(self):
        self.run_ui(r'''
const h=harness(copy({'A02-86':record('A02-86','original note')}));
const pending=beginImport(h,copy({'A02-87':record('A02-87','imported note')}));
const external=JSON.stringify(copy({'A02-86':record('A02-86','new result saved in another tab','fail')}));
h.storage.setItem(model.storageKey,external);
pending.release();await pending.done;
assert.equal(h.storage.getItem(model.storageKey),external);
assert.equal(h.rows[1].fields['[data-notes]'].value,'');
assert.equal(h.controls.notice.textContent,guide.labels.es.concurrent);
''')

    def test_explicit_save_preserves_result_changed_by_other_tab(self):
        self.run_ui(r'''
const h=harness(copy({'A02-86':record('A02-86','original note')}));
const external=JSON.stringify(copy({'A02-86':record('A02-86','other tab saved','pass')}));
h.storage.setItem(model.storageKey,external);
h.rows[0].fields['[data-notes]'].value='local draft must remain';
await h.rows[0].fields['[data-notes]'].fire('input');
await h.rows[0].fields['[data-save]'].fire('click');
assert.equal(h.storage.getItem(model.storageKey),external);
assert.equal(h.rows[0].fields['[data-notes]'].value,'local draft must remain');
assert.equal(h.controls.notice.textContent,guide.labels.es.concurrent);
''')

    def test_import_keeps_case_saved_in_same_page_while_file_read_waits(self):
        self.run_ui(r'''
const h=harness(copy({'A02-86':record('A02-86','original note')}));
const pending=beginImport(h,copy({'A02-87':record('A02-87','imported note')}));
h.rows[0].fields['[data-notes]'].value='new explicit save during file read';
await h.rows[0].fields['[data-notes]'].fire('input');
await h.rows[0].fields['[data-save]'].fire('click');
pending.release();await pending.done;
const saved=JSON.parse(h.storage.getItem(model.storageKey));
assert.equal(saved.records['A02-86'].notes,'new explicit save during file read');
assert.equal(saved.records['A02-87'].notes,'imported note');
''')

    def test_render_is_deterministic_and_escapes_literal_user_data(self):
        data = self.data()
        data['cases'][0]['title']['es'] = '</script><img src=x onerror=alert(1)> 東京'
        result = self.generator.render(data)
        self.assertEqual(result, self.generator.render(copy.deepcopy(data)))
        self.assertIn('&lt;/script&gt;&lt;img src=x onerror=alert(1)&gt; 東京', result)
        self.assertNotIn('<img src=x onerror=alert(1)>', result)
        self.assertEqual(5, result.count('data-case="A02-'))

    def test_rejects_unpinned_or_incomplete_guide(self):
        data = self.data()
        data['candidateManifestSha256'] = 'bad'
        with self.assertRaises(ValueError):
            self.generator.render(data)
        data = self.data()
        del data['cases'][0]['steps']['de']
        with self.assertRaises(ValueError):
            self.generator.render(data)
        data = self.data()
        data['instance'] = {'id': None, 'origin': None}
        data['availability']['ready'] = True
        with self.assertRaises(ValueError):
            self.generator.render(data)

    def test_real_export_import_model_preserves_results_atomically(self):
        data = self.data()
        data['instance'] = {'id': 'a02-test-independent', 'origin': 'http://127.0.0.1:49123'}
        data['availability']['ready'] = True
        page = self.generator.render(data)
        script = re.search(r'<script id="a02-results-model">([\s\S]*?)</script>', page).group(1)
        payload = re.search(r'<script id="a02-context" type="application/json">([\s\S]*?)</script>', page).group(1)
        node = shutil.which(os.environ.get('RACKCLICK_NODE', 'node'))
        if not node:
            self.fail('Node is required for the pure export/import consumer test')
        checks = r'''
const assert = require('node:assert/strict');
const guide = JSON.parse(PAYLOAD);
const m = a02CreateModel(guide);
const now = '2026-12-01T10:00:00.000Z';
const r = m.record('A02-86', 'pass', '<img src=x> literal 東京', 'Wascar', 'Test browser', now, false);
const existing = {'A02-86':r};
const first = m.envelope(existing, 'Wascar', 'Test browser', now);
assert.equal(m.parse(JSON.stringify(first)).records['A02-86'].notes, '<img src=x> literal 東京');
assert.deepEqual(m.merge(existing, first), existing);
const next = m.record('A02-87', 'fail', 'same session denied read/write', 'Wascar', 'Test browser', now, false);
const incoming = m.envelope({'A02-87':next}, 'Wascar', 'Test browser', now);
assert.deepEqual(Object.keys(m.merge(existing, incoming)).sort(), ['A02-86','A02-87']);
const conflict = structuredClone(first);
conflict.records['A02-86'].status = 'fail';
conflict.records['A02-87'] = next;
assert.throws(()=>m.merge(existing, conflict), /conflict/);
assert.equal(JSON.stringify(existing), JSON.stringify({'A02-86':r}));
for (const mutate of [x=>x.scope='I07', x=>x.build.manifestSha256='0'.repeat(64), x=>x.instance.id='different', x=>x.instance.origin='http://127.0.0.1:49124', x=>x.extra=true, x=>x.records['QA-12']=r, x=>x.records['A02-86'].extra=true, x=>x.records['A02-86'].status='automatic-pass', x=>x.records['A02-86'].notes='a'.repeat(50001), x=>x.inputMethod='voice', x=>x.timestamp='invalid', x=>x.browser='']) {
 const bad=structuredClone(first); mutate(bad); assert.throws(()=>m.parse(JSON.stringify(bad)));
}
assert.throws(()=>m.parse(' '.repeat(2000001)));
assert.throws(()=>m.record('A02-90','pass','', 'Wascar','Test browser',now,false));
assert.throws(()=>m.record('A02-90','pass','Accept after review', 'Wascar','Test browser',now,false));
const approval=m.record('A02-90','pass','Wascar accepts; independent review referenced', 'Wascar','Test browser',now,true);
assert.equal(approval.wascarAcceptance,true);
assert.equal(m.envelope(existing,'Wascar','Test browser',now).records['A02-90'],undefined);
assert.ok(m.storageKey.includes(guide.scope));
assert.ok(m.storageKey.includes(guide.build.manifestSha256));
assert.ok(m.storageKey.endsWith(guide.instance.id));
console.log('A02 pure export/import: PASS');
'''.replace('PAYLOAD', json.dumps(payload))
        result = subprocess.run([node, '-e', script + '\n' + checks], text=True, capture_output=True, check=False)
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn('A02 pure export/import: PASS', result.stdout)


if __name__ == '__main__':
    unittest.main()
