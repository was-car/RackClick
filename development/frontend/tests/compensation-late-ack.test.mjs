// Deterministic handler/context regression, not ReactDOM or HTTP coverage.
// Reuse the existing dialog hook harness without editing its historical tests.
import test from 'node:test';
import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import {prepareCommand} from '../src/inventory-api.ts';
import {mutationRemainsUnconfirmed} from '../src/api.ts';
import {pendingRecord} from '../src/pending-journal.ts';
import {inventoryWords} from '../src/inventory-words.ts';
import {operationStatusWords} from '../src/inventory-operation-status-words.ts';

const original=await readFile(new URL('./operation-dialog-context.test.mjs',import.meta.url),'utf8');
const dialogSource=new URL('../src/OperationDialog.jsx',import.meta.url);
const begin=original.indexOf('const id=n=>'),end=original.indexOf('const callbacks=',begin);
assert.ok(begin>0&&end>begin,'historical hook harness must be present');
const sourceExpression="new URL('../src/OperationDialog.jsx',import.meta.url)";
assert.equal(original.slice(begin,end).split(sourceExpression).length,2,'the source URL is replaced only in the harness copy');
let body=original.slice(begin,end).replace(sourceExpression,'dialogSource');
const hook=' const component=new Function';
assert.equal(body.split(hook).length,2,'prepare seam is inserted only once');
body=body.replace(hook,` if(options.prepare)props.draft.prepareOperation=async()=>{events.push('ack');await options.prepare();return Object.freeze({...operation,consentId:id(6),compensationV2:Object.freeze({previewId:id(7),originalOperationId:id(3),causalOperationId:id(3),direction:'undoV2',evidenceRootSha256:'ab'.repeat(32),requiredCapability:'inventory.edit'})});};\n`+hook);
const deps={assert,readFile,dialogSource,prepareCommand,mutationRemainsUnconfirmed,pendingRecord,inventoryWords,operationStatusWords};
const {harness,pause}=new Function('deps','const {'+Object.keys(deps).join(',')+'}=deps;'+body+'return {harness,pause};')(deps);

for(const change of ['actor','customer','api','unmount','revision','permissions','authority','A-B-A'])test('late asynchronous ACK after '+change+' neither journals nor sends',async()=>{
 const gate=pause(),h=await harness({recovery:false,prepare:()=>gate.block()}),baseline=h.props(),work=h.submit();
 await gate.started;
 if(change==='revision')h.render({knownRevision:6});
 else if(change==='permissions')h.render({writeAllowed:false});
 else if(change==='authority')h.render({authorityLost:true});
 else if(change==='A-B-A'){h.change('customer');h.render({project:baseline.project});}
 else h.change(change);
 gate.release();await work;
 assert.equal(h.events.filter(event=>event==='ack').length,1);
 assert.equal(h.events.includes('send'),false);
 assert.equal(h.records.size,0);
 assert.deepEqual(h.events.filter(event=>['commit','close','refresh'].includes(event)),[]);
});

test('valid asynchronous ACK journals and sends exactly one intention control',async()=>{
 const gate=pause(),h=await harness({recovery:false,prepare:()=>gate.block()}),work=h.submit();
 await gate.started;gate.release();await work;
 assert.equal(h.events.filter(event=>event==='ack').length,1);
 assert.equal(h.events.filter(event=>event==='send').length,1);
 assert.equal(h.records.size,0);
 assert.deepEqual(h.events.filter(event=>['commit','close','refresh'].includes(event)),['commit','close']);
});

test('uncertain preparation before an intention exists does not claim a saved inventory operation',async()=>{
 const h=await harness({recovery:false,prepare:async()=>{throw {status:503,code:'network_unconfirmed',uncertain:true};}});
 await h.submit();
 const current=h.render();
 assert.equal(h.events.filter(event=>event==='ack').length,1);
 assert.equal(h.events.includes('send'),false);
 assert.equal(h.records.size,0);
 assert.equal(current.operation,null);
 assert.equal(current.error?.code,'compensation_preparation_unconfirmed');
 assert.equal(current.unconfirmed,false);
 assert.deepEqual(h.events.filter(event=>['commit','close','refresh'].includes(event)),[]);
});
