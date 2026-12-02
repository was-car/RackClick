// Independent Edge/CDP inspection on an externally pinned candidate and fresh lab.
import assert from 'node:assert/strict';
import {readFile, writeFile, mkdir, stat} from 'node:fs/promises';
import {createHash, randomUUID} from 'node:crypto';
import path from 'node:path';
import {runScenario, poll, fixture, out} from './browser-client-changes-support.mjs';

const title = {en:'Inspect source', de:'Quelle prüfen', es:'Inspeccionar fuente'};
const idle = t => t.wait(`document.querySelector('[data-admin-inventory-import] section')?.getAttribute('aria-busy')==='false'`, 'import idle');
const inspectionIdle = t => t.wait(`document.querySelector('[data-import-inspection] section')?.getAttribute('aria-busy')==='false'`, 'inspection idle');
async function panel(t) {
 await t.click('[data-admin-users]');
 await t.wait(`!!document.querySelector('[data-admin-inventory-data]')`, 'inventory administration');
 await t.click('[data-admin-section-link=inventory-data]');
 await t.wait(`!!document.querySelector('[data-admin-inventory-import]')`, 'import panel');
 await t.evaluate(`document.querySelector('[data-admin-inventory-import]').open=true`);
 await idle(t);
}
const journal = t => t.evaluate(`new Promise((resolve,reject)=>{const r=indexedDB.open('RackClick.InventoryImport.v1',1);r.onerror=()=>reject(Error('journal'));r.onsuccess=()=>{const d=r.result,q=d.transaction('pending','readonly').objectStore('pending').getAll();q.onsuccess=()=>{resolve(q.result.map(x=>x.intent));d.close()};q.onerror=()=>reject(Error('journal read'))}})`);
const ownOperation = (t,id) => t.evaluate(`fetch('/api/v1/imports/operations/'+${JSON.stringify(id)}).then(async r=>{if(!r.ok)throw Error('operation '+r.status);return r.json()})`);
const escaped = async t => {
 assert.equal(await t.evaluate(`globalThis.__p02Xss||0`),0);
 assert.equal(await t.evaluate(`document.querySelectorAll('svg[onload],img[onerror],script[data-p02]').length`),0);
};
async function stageFile(t, file) {
 await t.wait(`!!document.querySelector('[name=inventoryImportFile]')&&!document.querySelector('[name=inventoryImportFile]').disabled`, 'file input enabled');
 const d=await t.send('DOM.getDocument'),q=await t.send('DOM.querySelector',{nodeId:d.root.nodeId,selector:'[name=inventoryImportFile]'});
 assert.ok(q.nodeId);
 await t.send('DOM.setFileInputFiles',{nodeId:q.nodeId,files:[file]});
 await t.wait(`!document.querySelector('[data-import-stage]').disabled`, 'file read and hashed');
 await t.click('[data-import-stage]');
 await t.wait(`!!document.querySelector('[data-import-stage-result]')&&!document.querySelector('[data-import-pending]')`, 'staged source');
 await idle(t);
 const intent=(await journal(t))[0],stage=(await ownOperation(t,intent.requestId)).operation;
 assert.equal(stage.kind,'inventoryImportStage');
 await t.evaluate(`document.querySelector('[data-import-inspection]').open=true`);
 await inspectionIdle(t);
 return stage;
}
async function reset(t) {
 await t.click('[data-import-reset]');
 await t.wait(`!!document.querySelector('[name=inventoryImportFile]')&&!document.querySelector('[name=inventoryImportFile]').disabled&&!document.querySelector('[data-import-inspection]')`, 'stage intention cleared explicitly');
}
const readInspection=(t,stage,view,offset=0,reference='')=>t.evaluate(`fetch('/api/v1/imports/'+${JSON.stringify(stage.stageId)}+'/inspection?view='+${JSON.stringify(view)}+'&offset='+${offset}+'&limit=25'+${JSON.stringify(reference?'&reference='+reference:'')}).then(async r=>{if(!r.ok)throw Error('inspection '+r.status);return r.json()})`);
async function showGroup(t, groups, key) {
 await t.click('[data-import-inspection-view=occupations]');
 await t.wait(`document.querySelector('[name=importInspectionOffset]').value==='0'`, 'occupations restart');await inspectionIdle(t);
 const offset=Math.floor(groups.findIndex(g=>g.referenceKey===key)/25)*25;
 assert.ok(offset>=0);
 if(offset) { await t.field('[name=importInspectionOffset]',String(offset));await t.click('[data-import-inspection-go]');await t.wait(`document.querySelector('[name=importInspectionOffset]').value===${JSON.stringify(String(offset))}`, 'reference group page');await inspectionIdle(t); }
 await t.wait(`!!document.querySelector('[data-import-inspection-reference="${key}"]')`, 'ambiguous reference group');
}
async function pages(t,stage,view) {
 await t.click('[data-import-inspection-view='+view+']');
 await t.wait(`document.querySelector('[data-import-inspection-view=${view}]').getAttribute('aria-pressed')==='true'&&document.querySelector('[name=importInspectionOffset]')?.value==='0'`, view+' first page');
 await inspectionIdle(t);
 const rows=[];let offset=0;
 while(true) {
  const api=await readInspection(t,stage,view,offset);
  assert.equal(api.originalSha256,stage.originalSha256);assert.equal(api.normalization,'notApplied');
  const dom=await t.evaluate(view==='occupations'?`[...document.querySelectorAll('[data-import-inspection-page]>article [data-import-inspection-reference]')].map(e=>({referenceKey:e.dataset.importInspectionReference,rawReference:e.querySelector('pre').textContent}))`:`[...document.querySelectorAll('[data-import-inspection-page]>article[data-import-inspection-record]')].map(e=>({index:Number(e.dataset.importInspectionRecord),rawJson:e.querySelector('details>pre').textContent}))`);
  assert.deepEqual(dom,api.items.map(item=>view==='occupations'?{referenceKey:item.referenceKey,rawReference:item.rawReference}:{index:item.index,rawJson:item.rawJson}));
  rows.push(...api.items);
  if(api.nextOffset===null) { assert.equal(await t.evaluate(`document.querySelector('[data-import-inspection-next]').disabled`),true);assert.equal(rows.length,api.total);break; }
  offset=api.nextOffset;await t.click('[data-import-inspection-next]');
  await t.wait(`document.querySelector('[name=importInspectionOffset]').value===${JSON.stringify(String(offset))}`, view+' next page');await inspectionIdle(t);
 }
 assert.equal(new Set(rows.map(r=>view==='occupations'?r.referenceKey:r.index)).size,rows.length);
 return rows;
}
async function original(t,file,hex=false) {
 await t.click('[data-import-source-text]');
 await t.wait(`!!document.querySelector('[data-import-original-viewer]')`, 'original viewer');await inspectionIdle(t);
 let shown='';
 while(true) {
  shown+=await t.evaluate(`document.querySelector('[data-import-original-text]').textContent`);
  if(await t.evaluate(`document.querySelector('[data-import-original-next]').disabled`))break;
  const before=await t.evaluate(`document.querySelector('[name=importOriginalOffset]').value`);
  await t.click('[data-import-original-next]');
  await t.wait(`document.querySelector('[name=importOriginalOffset]').value!==${JSON.stringify(before)}`, 'next original page');
 }
 const bytes=await readFile(file);
 if(hex) { assert.match(await t.evaluate(`document.querySelector('[data-import-original-viewer] h5').textContent`),/hexadecimal|hexadezimal|hexadecimal/i);assert.equal(shown,'00000000  '+[...bytes].map(b=>b.toString(16).padStart(2,'0')).join(' ')); }
 else assert.equal(shown,new TextDecoder('utf-8',{fatal:true,ignoreBOM:true}).decode(bytes));
 return hex?'hex':'text';
}
await runScenario(async({first,session,browser,checks,shot})=>{
 const requests=[];
 first.ws.addEventListener('message',event=>{const message=JSON.parse(event.data);if(message.method==='Network.requestWillBeSent'){const r=message.params.request;requests.push({path:new URL(r.url).pathname,method:r.method,headers:r.headers});}});
 await panel(first);
 const blocked=await stageFile(first,fixture.invalidFile);
 assert.ok(blocked.blockingCodes.length);
 assert.equal(await first.evaluate(`!!document.querySelector('[data-import-preview]')||!!document.querySelector('[data-import-commit]')||!!document.querySelector('[data-import-receipt]')`),false);
 const records=await pages(first,blocked,'records'),connections=await pages(first,blocked,'connections'),groups=await pages(first,blocked,'occupations');
 assert.equal(records.length,35);assert.equal(connections.length,30);assert.equal(groups.length,58);
 assert.equal(connections.filter(c=>c.rawJson.includes('"id":"same-cable"')).length,2);
 assert.equal(connections.find(c=>c.collection==='crossConns').endpoints.length,2);
 const ambiguous=groups.find(g=>g.rawReference==='"dup-port"');assert.ok(ambiguous);assert.equal(ambiguous.owners,2);assert.equal(ambiguous.uses,3);
 await showGroup(first,groups,ambiguous.referenceKey);
 await first.click('[data-import-inspection-reference="'+ambiguous.referenceKey+'"] [data-import-reference-owners]');
 await first.wait(`document.querySelectorAll('[data-import-inspection-page]>article[data-import-inspection-record]').length===2`, 'both port owners');await inspectionIdle(first);await escaped(first);
 await first.evaluate(`document.querySelector('[data-import-inspection]').scrollIntoView({block:'start'})`);await shot(first,'p02-two-owners-es.png');
 await showGroup(first,groups,ambiguous.referenceKey);
 await first.click('[data-import-inspection-reference="'+ambiguous.referenceKey+'"] [data-import-reference-uses]');
 await first.wait(`document.querySelectorAll('[data-import-inspection-page]>article[data-import-inspection-record]').length===3`, 'all three cable uses');await inspectionIdle(first);
 const cableText=await first.evaluate(`document.querySelector('[data-import-inspection-page]').textContent`);assert.match(cableText,/same-cable/);assert.match(cableText,/first literal/);assert.match(cableText,/second literal/);assert.match(cableText,/dup-port/);assert.match(cableText,/missing/);assert.match(cableText,/remote/);await escaped(first);await shot(first,'p02-three-cables-es.png');
 assert.equal(await original(first,fixture.invalidFile),'text');await escaped(first);await shot(first,'p02-original-text-es.png');
 const downloadDir=path.join(out,'downloads');await mkdir(downloadDir);
 const {targetInfo}=await first.send('Target.getTargetInfo');await browser.send('Browser.setDownloadBehavior',{behavior:'allow',downloadPath:downloadDir,browserContextId:targetInfo.browserContextId});
 await first.click('[data-import-original]');const downloaded=path.join(downloadDir,'rackclick-import-original-'+blocked.stageId+'.json');
 await poll(async()=>{try{return(await stat(downloaded)).size===blocked.byteLength}catch{return false}},'exact original attachment');assert.deepEqual(await readFile(downloaded),await readFile(fixture.invalidFile));assert.equal(createHash('sha256').update(await readFile(downloaded)).digest('hex'),blocked.originalSha256);
 checks.push('Real DOM traversed all35 records,30 cables and58 reference groups over25-item pages; both duplicate-ID cables, cross cable, two owners and allthree uses/endpoints remain literal text. Complete multi-page UTF8/BOM original and attachment equal exact uploaded bytes.');
 for(const lang of ['en','de','es']) {
  await first.click('.ir-all-clients');await first.wait(`!!document.querySelector('.rc-settings select')&&!document.querySelector('.rc-settings select').disabled`, 'language control');await first.field('.rc-settings select',lang);await first.wait(`document.querySelector('.rc-settings select').value===${JSON.stringify(lang)}&&!document.querySelector('.rc-settings select').disabled`, 'language saved');await panel(first);
  await first.wait(`document.querySelector('[data-import-inspection]>summary')?.textContent===${JSON.stringify(title[lang])}`, 'localized inspection title');await first.evaluate(`document.querySelector('[data-import-inspection]').open=true`);await pages(first,blocked,'connections');await escaped(first);await first.evaluate(`document.querySelector('[data-import-inspection]').scrollIntoView({block:'start'})`);await shot(first,'p02-connections-'+lang+'.png');
 }
 await reset(first);const malformed=await stageFile(first,fixture.malformedFile);await pages(first,malformed,'records');assert.match(await first.evaluate(`document.querySelector('[data-import-inspection-page]').textContent`),/import_inspection_json_invalid/);assert.equal(await original(first,fixture.malformedFile),'text');assert.equal(await first.evaluate(`!!document.querySelector('[data-import-receipt]')||!!document.querySelector('[data-import-commit]')`),false);await escaped(first);await shot(first,'p02-malformed-original-es.png');
 await reset(first);const nonUtf8=await stageFile(first,fixture.nonUtf8File);await pages(first,nonUtf8,'records');assert.equal(await original(first,fixture.nonUtf8File,true),'hex');await shot(first,'p02-original-hex-es.png');
 checks.push('EN/DE/ES use translated inspection labels while preserving literal source data. Malformed JSON invents zero records and retains its complete original; nonUTF8 displays exact hex bytes. No success receipt or commit control for incompatible sources; no XSS execution.');
 await reset(first);const corrected=await stageFile(first,fixture.correctedFile);assert.deepEqual(corrected.blockingCodes,[]);assert.notEqual(corrected.stageId,blocked.stageId);
 await first.wait(`!!document.querySelector('[data-import-preview]')&&!document.querySelector('[data-import-preview]').disabled`, 'valid corrected mapping');await first.click('[data-import-preview]');await first.wait(`!!document.querySelector('[data-import-plan]')&&!document.querySelector('[data-import-pending]')`, 'immutable corrected plan');await idle(first);
 const retained=(await journal(first))[0],plan=(await ownOperation(first,retained.requestId)).operation;
 assert.equal(plan.kind,'inventoryImportPlan');assert.equal(plan.counts.customers,2);
 await first.click('[name=inventoryImportConfirm]');assert.equal(await first.evaluate(`document.querySelector('[name=inventoryImportConfirm]').checked&&!document.querySelector('[data-import-commit]').disabled`),true);
 const captured=requests.findLast(r=>r.method==='POST'&&r.path.endsWith('/preview'));assert.ok(captured);
 const headers=Object.fromEntries(Object.entries(captured.headers).map(([k,v])=>[k.toLowerCase(),v]).filter(([k])=>['content-type','if-match','x-rackclick-actor','x-rackclick-csrf'].includes(k)));
 const post=async(pathname,body,revision)=>first.evaluate(`fetch(${JSON.stringify(pathname)},{method:'POST',headers:${JSON.stringify({...headers,'if-match':'"'+revision+'"','idempotency-key':randomUUID()})},body:${JSON.stringify(JSON.stringify(body))}}).then(async r=>({status:r.status,body:await r.json()}))`);
 const demo=await post('/api/v1/admin/inventory-data/demo50',{confirmation:'LOAD DEMO50'},plan.systemhausRevision);assert.equal(demo.status,200);
 const current=(await first.evaluate(`fetch('/api/v1/admin/inventory-data').then(r=>r.json())`)).systemhausRevision;assert.equal(current,plan.systemhausRevision+1);
 const body={planSha256:plan.planSha256,originalSha256:plan.originalSha256,confirmation:'IMPORT NEW CUSTOMERS'};
 const stale=await post('/api/v1/imports/'+plan.planId+'/commit',body,plan.systemhausRevision);assert.equal(stale.status,412);
 const reheader=await post('/api/v1/imports/'+plan.planId+'/commit',body,current);assert.equal(reheader.status,412);
 await first.click('[data-inventory-data-refresh]');await first.wait(`!!document.querySelector('[data-import-revision-changed]')`, 'current revision withdraws confirmation');await idle(first);
 assert.equal(await first.evaluate(`document.querySelector('[name=inventoryImportConfirm]').disabled&&!document.querySelector('[name=inventoryImportConfirm]').checked&&document.querySelector('[data-import-commit]').disabled`),true);
 assert.equal((await journal(first))[0].requestId,retained.requestId);assert.equal(await first.evaluate(`!!document.querySelector('[data-import-receipt]')`),false);
 await first.evaluate(`document.querySelector('[data-import-plan]').scrollIntoView({block:'start'})`);await shot(first,'p02-stale-plan-es.png');
 const restricted=await session('p02-no-transfer');await restricted.click('[data-admin-users]');await restricted.wait(`!!document.querySelector('[data-admin-account-controls]')`, 'restricted administrator');assert.equal(await restricted.evaluate(`!!document.querySelector('[data-admin-inventory-import]')`),false);
 assert.equal(await restricted.evaluate(`fetch('/api/v1/imports/'+${JSON.stringify(blocked.stageId)}+'/inspection?view=connections').then(r=>r.status)`),403);
 checks.push('A corrected file creates a distinct new stage/plan without altering prior original. A real Demo50 load changes revision: API rejects old/reheadered plan with412; refresh unchecks/disables confirmation and commit, retains pending plan, and shows no import success. Separate no-transfer account hides UI and inspection API returns403.');
 await writeFile(path.join(out,'p02-private.json'),JSON.stringify({stages:[blocked,malformed,nonUtf8,corrected],plan,records,connections,groups,revisionAfter:current,staleStatuses:[stale.status,reheader.status]},null,2)+'\n');
 await writeFile(path.join(out,'p02-sanitized.json'),JSON.stringify({result:'PASS',records:records.length,connections:connections.length,occupations:groups.length,allPagesRendered:true,ambiguousOwners:2,ambiguousUses:3,allEndpointsLiteral:true,completeTextAndHex:true,exactOriginalDownload:true,noXss:true,locales:['en','de','es'],unsupportedPending:true,newCorrectedStage:true,actualInventoryLoadRevisionChanged:true,confirmationWithdrawn:true,staleApiStatuses:[412,412],noTransferApi403:true,noImportCommit:true,manualWascarAcceptance:false},null,2)+'\n');
});
