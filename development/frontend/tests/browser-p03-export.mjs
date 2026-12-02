// Independent Edge/CDP export test. All credentials/raw archives remain private.
import assert from 'node:assert/strict';
import {readFile, writeFile, mkdir, stat} from 'node:fs/promises';
import {createHash, randomUUID} from 'node:crypto';
import path from 'node:path';
import {runScenario, poll, fixture, out, infrastructure, snapshot, normalize} from './browser-client-changes-support.mjs';

const digest = value => createHash('sha256').update(value).digest('hex');
const rackRoute = '/api/v1/customers/'+fixture.customer+'/racks/'+fixture.rack+'/exports/inventory-json';
const collections = ['sites','buildings','rooms','racks','devices','portGroups','ports','connections'];
async function admin(t) {
 await t.click('[data-admin-users]'); await t.wait(`!!document.querySelector('[data-admin-inventory-data]')`, 'inventory administration');
 await t.click('[data-admin-section-link=inventory-data]');
 await t.wait(`!!document.querySelector('[data-admin-inventory-import]')`, 'normal import original');
 await t.evaluate(`document.querySelector('[data-admin-inventory-import]').open=true`);
 await t.wait(`document.querySelector('[data-admin-inventory-import] section')?.getAttribute('aria-busy')==='false'`, 'import idle');
}
async function selectedRack(t, expectExport=true, rackId=fixture.rack) {
 if (!await t.evaluate(`!!document.querySelector('[data-customer-id="${fixture.customer}"]')`)) await t.click('.ir-all-clients');
 await t.wait(`!!document.querySelector('[data-customer-id="${fixture.customer}"]')`, 'fixture customer');
 await infrastructure(t);
 await t.wait(`!!document.querySelector('.ir-client-card[data-rack-id="${rackId}"] .rc-rack-open')`, 'fixture rack card');
 await t.click('.ir-client-card[data-rack-id="'+rackId+'"] .rc-rack-open');
 await t.wait(expectExport?`!!document.querySelector('[data-rack-json-export-toggle]')`:`!!document.querySelector('.ir-rack-title')`, 'rack opened');
}
async function openRackExport(t) {
 await t.wait(`!!document.querySelector('[data-rack-json-export-toggle]')&&!document.querySelector('[data-rack-json-export-toggle]').disabled`,'rack export journal ready');
 const expanded=await t.evaluate(`document.querySelector('[data-rack-json-export-toggle]').getAttribute('aria-expanded')==='true'`);
 if(!expanded)await t.click('[data-rack-json-export-toggle]');
 await t.wait(`!!document.querySelector('[data-rack-json-export-ack]')||!!document.querySelector('[data-rack-json-export-check]')||!!document.querySelector('[data-rack-json-export-download]')`, 'rack export expanded');
}
const outcome = async(t,key,route=rackRoute)=>t.evaluate(`fetch(${JSON.stringify(route+'/operations/'+key)}).then(async r=>{if(!r.ok)throw Error('Own export lookup '+r.status);return r.json()})`);
const escaped=async t=>{assert.equal(await t.evaluate(`globalThis.__p03Xss||0`),0);assert.equal(await t.evaluate(`document.querySelectorAll('img[onerror],script[data-p03],svg[onload]').length`),0);};
const original = async(t,stage)=>Buffer.from(await t.evaluate(`fetch('/api/v1/imports/'+${JSON.stringify(stage.stageId)}+'/original').then(async r=>{if(!r.ok)throw Error('Own original '+r.status);return [...new Uint8Array(await r.arrayBuffer())]})`));

await runScenario(async({first,session,browser,checks,shot})=>{
 const requests=[];
 first.ws.addEventListener('message',event=>{const message=JSON.parse(event.data);if(message.method==='Network.requestWillBeSent'){
  const r=message.params.request,p=new URL(r.url).pathname;
  requests.push({path:p,method:r.method,requestId:r.headers['Idempotency-Key']||r.headers['idempotency-key']||null});
 }});
 const posts=()=>requests.filter(r=>r.path===rackRoute&&r.method==='POST');
 const downloadDir=path.join(out,'downloads');await mkdir(downloadDir);
 const downloads=new Map(),consumedDownloads=new Set();
 browser.ws.addEventListener('message',event=>{const message=JSON.parse(event.data),p=message.params;
  if(message.method==='Browser.downloadWillBegin')downloads.set(p.guid,{guid:p.guid,filename:p.suggestedFilename});
  if(message.method==='Browser.downloadProgress'&&downloads.has(p.guid))Object.assign(downloads.get(p.guid),{state:p.state,filePath:p.filePath,receivedBytes:p.receivedBytes});
 });
 const {targetInfo}=await first.send('Target.getTargetInfo');await browser.send('Browser.setDownloadBehavior',{behavior:'allow',downloadPath:downloadDir,browserContextId:targetInfo.browserContextId,eventsEnabled:true});
 async function downloaded(receipt) {
  const a=receipt.archive;
  const transfer=await poll(()=>[...downloads.values()].find(d=>d.filename===a.filename&&d.state==='completed'&&!consumedDownloads.has(d.guid)),'new download GUID completed');
  const file=transfer.filePath||path.join(downloadDir,a.filename);
  assert.equal(path.resolve(path.dirname(file)),path.resolve(downloadDir));
  assert.equal((await stat(file)).size,a.byteLength);consumedDownloads.add(transfer.guid);
  const actual=await readFile(file);assert.equal(digest(actual),a.sha256);assert.deepEqual(actual,Buffer.from(a.contentBase64,'base64'));return JSON.parse(actual.toString('utf8'));
 }
 // The original is a separate actual GUI download, never reconstructed JSON.
 await admin(first);
 await first.wait(`!!document.querySelector('[name=inventoryImportFile]')&&!document.querySelector('[name=inventoryImportFile]').disabled`,'original input enabled after administration load');
 const dom=await first.send('DOM.getDocument'),field=await first.send('DOM.querySelector',{nodeId:dom.root.nodeId,selector:'[name=inventoryImportFile]'});
 await first.send('DOM.setFileInputFiles',{nodeId:field.nodeId,files:[fixture.sourceFile]});
 await first.wait(`!document.querySelector('[data-import-stage]').disabled`, 'original hashed');await first.click('[data-import-stage]');
 await first.wait(`!!document.querySelector('[data-import-stage-result]')&&!document.querySelector('[data-import-pending]')`, 'original durably staged');
 const importJournal=await first.evaluate(`new Promise((resolve,reject)=>{const r=indexedDB.open('RackClick.InventoryImport.v1',1);r.onerror=()=>reject(Error('journal'));r.onsuccess=()=>{const d=r.result,q=d.transaction('pending','readonly').objectStore('pending').getAll();q.onsuccess=()=>{resolve(q.result.map(x=>x.intent));d.close()};q.onerror=()=>reject(Error('journal read'))}})`);
 assert.equal(importJournal.length,1);
 const stageStatus=await first.evaluate(`fetch('/api/v1/imports/operations/'+${JSON.stringify(importJournal[0].requestId)}).then(r=>r.json())`),stage=stageStatus.operation;
 assert.equal(stage.originalSha256,fixture.originalSha256);assert.equal(stage.kind,'inventoryImportStage');
 await first.click('[data-import-original]');
 const exactFile=path.join(downloadDir,'rackclick-import-original-'+stage.stageId+'.json');
 await poll(()=>[...downloads.values()].some(d=>d.filename===path.basename(exactFile)&&d.state==='completed'),'original download GUID completed');
 await poll(async()=>{try{return(await stat(exactFile)).size===stage.byteLength}catch{return false}},'exact original downloaded');
 const raw=await readFile(fixture.sourceFile);assert.deepEqual(await readFile(exactFile),raw);assert.equal(digest(raw),stage.originalSha256);
 await first.evaluate(`document.querySelector('[data-admin-inventory-import]').scrollIntoView({block:'start'})`);await shot(first,'p03-original-exact-es.png');
 await first.click('[data-import-reset]');
 await first.wait(`!!document.querySelector('[name=inventoryImportFile]')&&!document.querySelector('[name=inventoryImportFile]').disabled&&!document.querySelector('[data-import-stage-result]')`, 'close original checkpoint explicitly');
 checks.push('A normal P01 stage is saved via GUI and original exact bytes download with matching SHA/BOM. Closing its local checkpoint does not delete the persisted original.');

 await selectedRack(first);await openRackExport(first);
 assert.equal(await first.evaluate(`document.querySelector('[data-rack-json-export-generate]').disabled`),true);
 await first.send('Fetch.enable',{patterns:[{urlPattern:'*/racks/*/exports/inventory-json',requestStage:'Response'}]});
 await first.click('[data-rack-json-export-ack]');await first.click('[data-rack-json-export-generate]');
 await poll(()=>first.paused?.length>0,'completed export response intercepted');
 const paused=first.paused.shift();assert.equal(paused.responseStatusCode,200);
 await first.send('Fetch.failRequest',{requestId:paused.requestId,errorReason:'Failed'});await first.send('Fetch.disable');
 await first.wait(`!!document.querySelector('[data-rack-json-export-check]')&&!document.querySelector('[data-rack-json-export-check]').disabled`, 'uncertain export kept');
 assert.equal(posts().length,1);const firstKey=posts()[0].requestId;assert.ok(firstKey);
 await first.send('Page.reload',{ignoreCache:true});
 await first.wait(`!!document.querySelector('.ir-nav')`,'session after reload');await selectedRack(first);await openRackExport(first);
 await first.wait(`!!document.querySelector('[data-rack-json-export-download]')&&!document.querySelector('[data-rack-json-export-download]').disabled`, 'durable export reference recovered by GET');
 assert.equal(posts().length,1);const firstRack=(await outcome(first,firstKey)).operation;
 await first.click('[data-rack-json-export-download]');const initial=await downloaded(firstRack);
 assert.equal(initial.kind,'RackClickInventoryRack');assert.equal(initial.rackId,fixture.rack);assert.equal(initial.closure,'connectedComponentV1');
 for(const name of collections)assert.deepEqual(initial.inventory[name].map(r=>r.id).sort(),[...fixture.expectedIds[name]].sort());
 const portIds=new Set(initial.inventory.ports.map(p=>p.id));for(const c of initial.inventory.connections){assert.ok(portIds.has(c.fromPortId));assert.ok(portIds.has(c.toPortId));}
 assert.equal(firstRack.archive.rowCount,19);assert.equal(await first.evaluate(`document.querySelector('[data-rack-json-export-counts]').textContent.includes('19')`),true);
 checks.push('Rack/current export is blocked before acknowledgment. A lost200 response leaves its UUID in the journal. Reload recovers via GET only, without another POST; actual downloaded file keeps both racks/room endpoint, stable IDs, every cable and literal extension.');
 for(const lang of ['en','de','es']) {
  await first.click('.ir-all-clients');await first.wait(`!!document.querySelector('.rc-settings select')&&!document.querySelector('.rc-settings select').disabled`,'language control');
  await first.field('.rc-settings select',lang);await first.wait(`document.querySelector('.rc-settings select').value===${JSON.stringify(lang)}&&!document.querySelector('.rc-settings select').disabled`,'language saved');
  await selectedRack(first);await openRackExport(first);await first.wait(`!!document.querySelector('[data-rack-json-export-download]')`,'localized historical receipt');
  const label=await first.evaluate(`document.querySelector('[data-rack-json-export-toggle]').textContent`);
  assert.equal(label,{en:'Rack JSON · connected component',de:'Rack-JSON · verbundene Komponente',es:'JSON del rack · componente conectado'}[lang]);
  await escaped(first);await first.evaluate(`document.querySelector('[data-rack-json-export]').scrollIntoView({block:'start'})`);await shot(first,'p03-rack-current-'+lang+'.png');
 }
 assert.equal(posts().length,1);
 // A genuine authorized command changes the source; it is not an edit to the archive.
 const mutation=await first.evaluate(`(async()=>{const s=await fetch('/api/v1/me').then(r=>r.json()),p=await fetch('/api/v1/customers/${fixture.customer}/project').then(r=>r.json());const r=await fetch('/api/v1/customers/${fixture.customer}/commands',{method:'POST',headers:{'Content-Type':'application/json','X-RackClick-CSRF':s.csrf,'X-RackClick-Actor':s.user.id,'If-Match':'"'+p.revision+'"','Idempotency-Key':${JSON.stringify(randomUUID())}},body:JSON.stringify({type:'rack.update',payload:{id:${JSON.stringify(fixture.rack)},name:${JSON.stringify(fixture.changedName)},location:'changed aisle',sizeU:24}})});return{status:r.status,body:await r.json()}})()`);
 assert.equal(mutation.status,200);
 await first.send('Page.reload',{ignoreCache:true});await first.wait(`!!document.querySelector('.ir-nav')`,'source reload');await selectedRack(first);await openRackExport(first);
 await first.wait(`!!document.querySelector('[data-rack-json-export-download]')&&!document.querySelector('[data-rack-json-export-download]').disabled`,'previous receipt recovered after source write');
 assert.equal(posts().length,1);const retained=(await outcome(first,firstKey)).operation;assert.deepEqual(retained,firstRack);
 await first.wait(`!!document.querySelector('[data-rack-json-export-history]')`,'historical revision warning visible');
 const historyText=await first.evaluate(`document.querySelector('[data-rack-json-export-history]').textContent`);
 assert.ok(historyText.includes(String(firstRack.revision))&&historyText.includes(String(firstRack.revision+1)));
 await first.click('[data-rack-json-export-download]');assert.deepEqual(await downloaded(firstRack),initial);
 await first.evaluate(`document.querySelector('[data-rack-json-export]').scrollIntoView({block:'start'})`);await shot(first,'p03-old-receipt-after-write-es.png');
 await first.click('[data-rack-json-export-close]');await first.wait(`!!document.querySelector('[data-rack-json-export-ack]')&&!document.querySelector('[data-rack-json-export-check]')`,'historical reference closed explicitly');
 await first.click('[data-rack-json-export-ack]');await first.click('[data-rack-json-export-generate]');
 await first.wait(`!!document.querySelector('[data-rack-json-export-download]')&&!document.querySelector('[data-rack-json-export-download]').disabled`,'new current confirmed');
 assert.equal(posts().length,2);const latestRack=(await outcome(first,posts()[1].requestId)).operation;
 await first.click('[data-rack-json-export-download]');const current=await downloaded(latestRack);
 assert.equal(current.inventory.racks.find(r=>r.id===fixture.rack).name,fixture.changedName);
 assert.notEqual(latestRack.archive.sha256,firstRack.archive.sha256);assert.equal(latestRack.revision,firstRack.revision+1);
 assert.deepEqual(await original(first,stage),raw);assert.deepEqual(await original(first,fixture.originalStage),raw);
 await escaped(first);await first.evaluate(`document.querySelector('[data-rack-json-export]').scrollIntoView({block:'start'})`);await shot(first,'p03-current-after-write-es.png');
 checks.push('After authenticated rack.update and reload, the old receipt remains explicitly historical N versus current M, with GET-only recovery and identical downloaded bytes N. Only closing it and generating a new request produces revision M/new SHA/literal name. Both original stages remain exact.');

 await first.click('[data-json-export-toggle]');await first.wait(`!!document.querySelector('[data-json-export-ack]')`,'customer JSON acknowledgment');
 assert.equal(await first.evaluate(`document.querySelector('[data-json-export-generate]').disabled`),true);
 await first.click('[data-json-export-ack]');await first.click('[data-json-export-generate]');
 await first.wait(`!!document.querySelector('[data-json-export-download]')&&!document.querySelector('[data-json-export-download]').disabled`,'customer current JSON confirmed');
 const customerRoute='/api/v1/customers/'+fixture.customer+'/exports/inventory-json';
 const customerRequest=requests.filter(r=>r.path===customerRoute&&r.method==='POST').at(-1);assert.ok(customerRequest?.requestId);
 const customer=(await outcome(first,customerRequest.requestId,customerRoute)).operation;
 await first.click('[data-json-export-download]');const full=await downloaded(customer);assert.equal(full.kind,'RackClickInventory');
 const project=await snapshot(first);assert.deepEqual(normalize({customerId:full.customerId,revision:full.revision,...full.inventory}),normalize(project));
 assert.equal(full.inventory.racks.length,4);assert.equal(full.inventory.devices.length,4);
 await first.evaluate(`document.querySelector('[data-inventory-json-export]').scrollIntoView({block:'start'})`);await shot(first,'p03-customer-current-es.png');
 await first.click('[data-json-export-close]');await first.click('[data-rack-json-export-close]');
 await admin(first);await first.wait(`!document.querySelector('[data-inventory-data-backup]').disabled`,'global inventory backup enabled');
 await first.click('[data-inventory-data-backup]');await first.wait(`!!document.querySelector('[data-inventory-data-receipt]')&&!document.querySelector('[data-inventory-data-pending]')`,'global inventory backup confirmed');
 const backupKey=await first.evaluate(`document.querySelector('[data-inventory-data-receipt-request]').textContent`);
 const backupStatus=await first.evaluate(`fetch('/api/v1/admin/inventory-data/operations/'+${JSON.stringify(backupKey)}).then(r=>r.json())`),backup=backupStatus.operation;
 await first.click('[data-inventory-data-download]');const all=await downloaded(backup);
 assert.equal(all.kind,'RackClickInventoryBackup');assert.equal(all.customers.length,1);assert.deepEqual(all.customers[0].inventory,full.inventory);
 await first.evaluate(`document.querySelector('[data-inventory-data-receipt]').scrollIntoView({block:'start'})`);await shot(first,'p03-global-inventory-backup-es.png');
 checks.push('Existing customer/current and global inventory backup GUI downloads remain exact snapshots, include the disconnected rack and stay distinct from rack component and imported original. No security table is exported.');

 // Keep a confirmed empty-rack reference, delete only that synthetic empty rack,
 // and rediscover its immutable export without relying on a live rack card.
 await selectedRack(first,true,fixture.emptyRack);await openRackExport(first);
 await first.click('[data-rack-json-export-ack]');await first.click('[data-rack-json-export-generate]');
 await first.wait(`!!document.querySelector('[data-rack-json-export-download]')&&!document.querySelector('[data-rack-json-export-download]').disabled`,'empty rack export confirmed');
 const emptyRoute='/api/v1/customers/'+fixture.customer+'/racks/'+fixture.emptyRack+'/exports/inventory-json';
 const emptyRequest=requests.filter(r=>r.path===emptyRoute&&r.method==='POST').at(-1);assert.ok(emptyRequest?.requestId);
 const deletedRack=(await outcome(first,emptyRequest.requestId,emptyRoute)).operation;
 assert.equal(deletedRack.archive.rowCount,4);
 const removed=await first.evaluate(`(async()=>{const s=await fetch('/api/v1/me').then(r=>r.json()),p=await fetch('/api/v1/customers/${fixture.customer}/project').then(r=>r.json());if(p.devices.some(d=>d.rackId===${JSON.stringify(fixture.emptyRack)}))throw Error('Fixture rack is not empty');const h={'Content-Type':'application/json','X-RackClick-CSRF':s.csrf,'X-RackClick-Actor':s.user.id,'If-Match':'"'+p.revision+'"'},route='/api/v1/customers/${fixture.customer}/commands';const preview=await fetch(route+'/preview',{method:'POST',headers:h,body:JSON.stringify({type:'rack.delete',payload:{id:${JSON.stringify(fixture.emptyRack)}}})});if(!preview.ok)throw Error('Synthetic delete preview '+preview.status);const impact=await preview.json();if(impact.impact.rackIds.length!==1||impact.impact.rackIds[0]!==${JSON.stringify(fixture.emptyRack)}||['deviceIds','groupIds','portIds','connectionIds'].some(k=>impact.impact[k].length))throw Error('Synthetic empty-rack impact differs');const r=await fetch(route,{method:'POST',headers:{...h,'Idempotency-Key':${JSON.stringify(randomUUID())}},body:JSON.stringify({type:'rack.delete',payload:{id:${JSON.stringify(fixture.emptyRack)},confirmationToken:impact.confirmationToken}})});return{status:r.status}})()`);
 assert.equal(removed.status,200);
 await first.send('Page.reload',{ignoreCache:true});await first.wait(`!!document.querySelector('.ir-nav')`,'session after empty-rack deletion');await selectedRack(first);
 await first.evaluate(`document.querySelector('[data-rack-json-export-recovery]').open=true`);
 await first.wait(`!!document.querySelector('[data-rack-json-export-saved] option[value="${emptyRequest.requestId}"]')`,'deleted-rack reference discovered in own history');
 await first.field('[data-rack-json-export-saved]',emptyRequest.requestId);const exportPostsBefore=requests.filter(r=>r.method==='POST'&&r.path.endsWith('/exports/inventory-json')).length;
 await first.click('[data-rack-json-export-recover-saved]');await first.wait(`!!document.querySelector('[data-rack-json-export-download]')&&!document.querySelector('[data-rack-json-export-download]').disabled`,'deleted-rack receipt recovered');
 assert.equal(requests.filter(r=>r.method==='POST'&&r.path.endsWith('/exports/inventory-json')).length,exportPostsBefore);
 const history=(await outcome(first,emptyRequest.requestId,emptyRoute)).operation;assert.deepEqual(history,deletedRack);
 await first.click('[data-rack-json-export-download]');const historical=await downloaded(deletedRack);
 assert.equal(historical.rackId,fixture.emptyRack);assert.equal(historical.inventory.racks.length,1);assert.equal(historical.inventory.devices.length,0);
 assert.equal((await snapshot(first)).racks.some(r=>r.id===fixture.emptyRack),false);
 assert.equal(await first.evaluate(`!document.querySelector('[data-rack-json-export-generate]')||document.querySelector('[data-rack-json-export-generate]').disabled`),true);
 await first.evaluate(`document.querySelector('[data-rack-json-export]').scrollIntoView({block:'start'})`);await shot(first,'p03-deleted-rack-historical-es.png');
 checks.push('An empty-rack export remains in the own-context history after explicit confirmed rack deletion and reload. Manual selection recovers by GET only and downloads the unchanged historical file; generation for the missing rack is unavailable.');

 const reader=await session('p03-reader');await selectedRack(reader,false);
 assert.equal(await reader.evaluate(`!!document.querySelector('[data-rack-json-export-toggle]')||!!document.querySelector('[data-json-export-toggle]')`),false);
 assert.equal(await reader.evaluate(`fetch(${JSON.stringify(rackRoute+'/operations/'+firstKey)}).then(r=>r.status)`),403);
 await shot(reader,'p03-read-only-controls-absent-es.png');await escaped(reader);
 checks.push('Separate read-only user has no customer/rack JSON export control and server receipt lookup403.');
 const completedDownloads=[...downloads.values()].filter(d=>d.state==='completed');assert.equal(completedDownloads.length,7);
 await writeFile(path.join(out,'p03-private.json'),JSON.stringify({stage,firstRack,latestRack,customer,backup,deletedRack,project,requests,downloads:completedDownloads},null,2)+'\n');
 await writeFile(path.join(out,'p03-sanitized.json'),JSON.stringify({result:'PASS',exactOriginalGuiDownload:true,originalStagesReadAfterWrite:2,
   rootRackDownloadTransfers:3,newCurrentRackDownloads:2,historicalRootAfterMutationDownloads:1,customerCurrentDownload:true,globalInventoryBackupDownload:true,actualDownloadTransfers:7,
   selectedRackClosureRows:19,connectedRacks:2,connectedDevices:3,ports:6,connections:2,isolatedDeviceExcludedFromRack:true,
   customerRacks:4,customerDevices:4,lostResponseRecoveredByGetOnly:true,noAutomaticPostAfterReload:true,
   sourceChangedByAuthenticatedCommand:true,currentHashChanged:true,originalHashUnchanged:true,locales:['en','de','es'],
   deletedRackDiscoveredInOwnHistory:true,deletedRackGetOnlyRecovery:true,deletedRackHistoricalDownloadExact:true,
   completedDownloadGuids:completedDownloads.length,distinctCompletedDownloadPaths:new Set(completedDownloads.map(d=>d.filePath)).size,
   downloadIdentity:'GUID completed, then filesystem length/hash/bytes; identical filename may overwrite the same private path',
   noXss:true,readerExportControlsAbsent:true,readerReceipt403:true,manualWascarAcceptance:false},null,2)+'\n');
});
