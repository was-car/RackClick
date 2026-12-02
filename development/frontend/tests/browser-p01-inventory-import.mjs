// P01 independent real Edge/CDP scenario. Synthetic file and isolated loopback lab only.
import assert from 'node:assert/strict';
import {readFile,writeFile,mkdir,stat} from 'node:fs/promises';
import {createHash} from 'node:crypto';
import path from 'node:path';
const {runScenario,poll,fixture,out}=await import('./browser-client-changes-support.mjs');
const counts={customers:10,sites:10,buildings:10,rooms:10,racks:10,devices:20,portGroups:20,ports:40,connections:10};
const panel=async t=>{await t.click('[data-admin-users]');await t.wait(`!!document.querySelector('[data-admin-inventory-data]')`,'data panel');await t.click('[data-admin-section-link=inventory-data]');await t.wait(`!!document.querySelector('[data-admin-inventory-import]')`,'import panel');await t.evaluate(`document.querySelector('[data-admin-inventory-import]').open=true`);await idle(t)};
const idle=t=>t.wait(`document.querySelector('[data-admin-inventory-import] section').getAttribute('aria-busy')==='false'`,'import idle');
const journal=t=>t.evaluate(`new Promise((resolve,reject)=>{const r=indexedDB.open('RackClick.InventoryImport.v1',1);r.onerror=()=>reject(Error('journal'));r.onsuccess=()=>{const d=r.result,q=d.transaction('pending','readonly').objectStore('pending').getAll();q.onsuccess=()=>{resolve(q.result.map(x=>x.intent));d.close()};q.onerror=()=>reject(Error('journal read'))}})`);
const operation=(t,id)=>t.evaluate(`fetch('/api/v1/imports/operations/'+${JSON.stringify(id)}).then(r=>{if(!r.ok)throw Error('operation '+r.status);return r.json()})`);
const select=async t=>{await t.wait(`!!document.querySelector('[name=inventoryImportFile]')&&!document.querySelector('[name=inventoryImportFile]').disabled`,'import file enabled after parent inventory read');const d=await t.send('DOM.getDocument'),q=await t.send('DOM.querySelector',{nodeId:d.root.nodeId,selector:'[name=inventoryImportFile]'});assert.ok(q.nodeId);await t.send('DOM.setFileInputFiles',{nodeId:q.nodeId,files:[fixture.importFile]});await t.wait(`!document.querySelector('[data-import-stage]').disabled`,'file hashed')};
const locale=async(t,lang)=>{await t.click('.ir-all-clients');await t.wait(`!!document.querySelector('.rc-settings select')&&!document.querySelector('.rc-settings select').disabled`,'language control');await t.field('.rc-settings select',lang);await t.wait(`document.querySelector('.rc-settings select').value===${JSON.stringify(lang)}&&!document.querySelector('.rc-settings select').disabled`,'language preference acknowledged');await panel(t);await t.wait(`document.querySelector('[data-admin-inventory-import]>summary').textContent===${JSON.stringify({en:'Import into new customers',de:'In neue Kunden importieren',es:'Importar en clientes nuevos'}[lang])}`,'translated import title')};
const escaped=async t=>{assert.equal(await t.evaluate(`globalThis.__p01Xss||0`),0);assert.equal(await t.evaluate(`document.querySelectorAll('svg[onload],img[onerror]').length`),0)};
await runScenario(async({first,session,browser,checks,responses,shot})=>{
 const requests=[];first.ws.addEventListener('message',event=>{const message=JSON.parse(event.data);if(message.method==='Network.requestWillBeSent')requests.push({path:new URL(message.params.request.url).pathname,method:message.params.request.method})});
 await locale(first,'en');assert.equal(await first.evaluate(`document.querySelector('[data-admin-inventory-import]>summary').textContent`),'Import into new customers');
 await select(first);await first.evaluate(`document.querySelector('[data-admin-inventory-import]').scrollIntoView({block:'start'})`);await shot(first,'p01-file-en.png');
 await first.send('Fetch.enable',{patterns:[{urlPattern:'*/api/v1/imports/stage',requestStage:'Request'}]});await first.click('[data-import-stage]');
 const unsent=await poll(()=>first.paused?.find(x=>x.request.url.endsWith('/imports/stage')),'unsent stage');
 const stopped=(await journal(first))[0];assert.equal(stopped.step,'stage');
 await first.send('Fetch.failRequest',{requestId:unsent.requestId,errorReason:'Aborted'});await first.send('Fetch.disable');await idle(first);
 assert.equal(await first.evaluate(`!!document.querySelector('[data-import-pending]')&&document.querySelector('[data-admin-account-controls]').disabled`),true);
 await first.click('[data-import-check]');await idle(first);assert.equal(await first.evaluate(`!!document.querySelector('[data-import-unknown]')`),true);assert.equal((await operation(first,stopped.requestId)).state,'notRecorded');
 assert.equal(await first.evaluate(`document.querySelector('[data-import-cancel]').disabled`),true);await first.click('[name=importCancelConfirm]');await first.click('[data-import-cancel]');
 await first.wait(`!!document.querySelector('[data-import-cancelled]')&&!document.querySelector('[data-import-pending]')`,'cancel acknowledgement');await idle(first);assert.deepEqual(await journal(first),[]);
 assert.equal(await first.evaluate(`document.querySelector('[data-admin-account-controls]').disabled`),false);
 assert.equal((await operation(first,stopped.requestId)).state,'cancelled');
 const delayed=await first.evaluate(`fetch('/api/v1/imports/stage',{method:'POST',headers:${JSON.stringify(Object.fromEntries(Object.entries(unsent.request.headers).filter(([k])=>['content-type','if-match','idempotency-key','x-rackclick-actor','x-rackclick-csrf'].includes(k.toLowerCase()))))},body:${JSON.stringify(unsent.request.postData)}}).then(async r=>({status:r.status,body:await r.json()}))`);
 assert.equal(delayed.status,409);assert.equal(delayed.body.error,'operation_cancelled');
 assert.equal((await first.evaluate(`fetch('/api/v1/admin/inventory-data').then(r=>r.json())`)).empty,true);
 checks.push('Stage intercepted before server: notRecorded retains pending/admin lock; explicit checked cancellation acknowledges, clears journal/unlocks, and fences delayed original with409.');

 await select(first);await first.click('[data-import-stage]');await first.wait(`!!document.querySelector('[data-import-stage-result]')&&!document.querySelector('[data-import-pending]')`,'staged exact original');await idle(first);
 const stageIntent=(await journal(first))[0],stage=(await operation(first,stageIntent.requestId)).operation;
 assert.equal(stage.originalSha256,fixture.originalSha256);assert.equal(stage.byteLength,(await stat(fixture.importFile)).size);assert.equal(stage.format,'rc9-project-0.8');assert.deepEqual(stage.blockingCodes,[]);assert.equal(stage.sources.length,10);
 assert.equal(await first.evaluate(`document.querySelectorAll('[data-import-group]').length`),10);
 assert.equal(await first.evaluate(`document.querySelector('[data-import-mapping]').textContent.includes('Suggested grouping only')`),true);
 for(let i=0;i<10;i++){
  await first.field('[name="importCustomer-group-'+(i+1)+'"]',fixture.names[i]);
  await first.field('[name="importDestination-rc9rack:'+i+'"]','group-'+(i+1));
  for(const [field,prefix] of [['site','P01 Site'],['building','P01 Building'],['room','P01 Room'],['rackName','P01 Rack']])await first.field('[name="import-'+field+'-rc9rack:'+i+'"]',prefix+' '+i);
 }
 await escaped(first);await first.evaluate(`document.querySelector('[data-import-mapping]').scrollIntoView({block:'start'})`);await shot(first,'p01-assignment-en.png');
 const beforeCommitPosts=requests.filter(r=>r.method==='POST'&&/\/imports\/[^/]+\/commit$/.test(r.path)).length;assert.equal(beforeCommitPosts,0);
 await first.click('[data-import-preview]');await first.wait(`!!document.querySelector('[data-import-plan]')&&!document.querySelector('[data-import-pending]')`,'immutable plan');await idle(first);
 const planIntent=(await journal(first))[0],plan=(await operation(first,planIntent.requestId)).operation;
 assert.deepEqual(plan.counts,counts);assert.equal(plan.customers.length,10);assert.equal(new Set(plan.customers.map(c=>c.id)).size,10);assert.match(plan.planSha256,/^[a-f0-9]{64}$/);
 assert.deepEqual(plan.customers.map(c=>c.name).sort(),[...fixture.names].sort());
 assert.equal(await first.evaluate(`document.querySelector('[data-import-commit]').disabled`),true);
 await locale(first,'de');await first.wait(`!!document.querySelector('[data-import-plan]')`,'restored plan DE');assert.equal(await first.evaluate(`document.querySelector('[data-admin-inventory-import]>summary').textContent`),'In neue Kunden importieren');await first.evaluate(`document.querySelector('[data-import-identities]').open=true;document.querySelector('[data-import-plan]').scrollIntoView({block:'start'})`);await escaped(first);await shot(first,'p01-plan-de.png');
 await locale(first,'es');await first.wait(`!!document.querySelector('[data-import-plan]')`,'restored plan ES');assert.equal(await first.evaluate(`document.querySelector('[data-admin-inventory-import]>summary').textContent`),'Importar en clientes nuevos');
 checks.push('Real DOM file selection keeps UTF8 BOM byte length/SHA; ten editable customer keys and explicit destinations produce immutable UUID plan with nine expected counts; EN/DE/ES labels and literal SVG data escaped.');

 const downloadDir=path.join(out,'downloads');await mkdir(downloadDir);const {targetInfo}=await first.send('Target.getTargetInfo');await browser.send('Browser.setDownloadBehavior',{behavior:'allow',downloadPath:downloadDir,browserContextId:targetInfo.browserContextId});await first.click('[data-import-original]');
 const originalPath=path.join(downloadDir,'rackclick-import-original-'+stage.stageId+'.json');await poll(async()=>{try{return(await stat(originalPath)).size===stage.byteLength}catch{return false}},'download exact original');assert.equal(createHash('sha256').update(await readFile(originalPath)).digest('hex'),fixture.originalSha256);assert.deepEqual(await readFile(originalPath),await readFile(fixture.importFile));
 await idle(first);await first.click('[name=inventoryImportConfirm]');first.paused=[];
 await first.send('Fetch.enable',{patterns:[{urlPattern:'*/api/v1/imports/*/commit',requestStage:'Response'}]});await first.click('[data-import-commit]');
 const committed=await poll(()=>first.paused?.find(x=>/\/imports\/[^/]+\/commit$/.test(new URL(x.request.url).pathname)&&x.responseStatusCode===200),'committed response',60000);
 const commitIntent=(await journal(first))[0];assert.equal(commitIntent.step,'commit');
 await first.send('Fetch.failRequest',{requestId:committed.requestId,errorReason:'Aborted'});await first.send('Fetch.disable');await idle(first);
 assert.equal(await first.evaluate(`!!document.querySelector('[data-import-pending]')&&!document.querySelector('[data-import-receipt]')`),true);
 const requestsBeforeReload=requests.filter(r=>r.method==='POST'&&/\/imports\/[^/]+\/commit$/.test(r.path)).length;assert.equal(requestsBeforeReload,1);
 const loadEvent=new Promise(resolve=>{const listener=event=>{if(JSON.parse(event.data).method==='Page.loadEventFired'){first.ws.removeEventListener('message',listener);resolve()}};first.ws.addEventListener('message',listener)});
 await first.send('Page.reload');await loadEvent;await first.wait(`!!document.querySelector('[data-admin-users]')`,'same session reloaded');await panel(first);
 await first.wait(`!!document.querySelector('[data-import-receipt]')&&!document.querySelector('[data-import-pending]')`,'receipt recovered via GET');await idle(first);
 const receipt=(await operation(first,commitIntent.requestId)).operation;assert.equal(receipt.requestId,commitIntent.requestId);assert.equal(receipt.planId,plan.planId);assert.deepEqual(receipt.counts,counts);assert.deepEqual(receipt.customers,plan.customers);assert.deepEqual(await journal(first),[]);
 assert.equal(requests.filter(r=>r.method==='POST'&&/\/imports\/[^/]+\/commit$/.test(r.path)).length,requestsBeforeReload);
 checks.push('Original attachment downloaded via current authenticated UI equals all BOM bytes/SHA. Real committed response lost: no invented success; page reload recovers same request receipt with GET and no second commit POST.');
 await first.click('.ir-all-clients');await first.wait(`document.querySelectorAll('[data-customer-id]').length===10`,'ten rendered clients');await escaped(first);await first.evaluate(`scrollTo(0,0)`);await shot(first,'p01-ten-clients-es.png');
 const projects=[];
 for(const c of plan.customers){await first.click('[data-customer-id="'+c.id+'"]');await first.wait(`document.querySelectorAll('[data-rack-id]').length===1&&document.querySelectorAll('[data-site-id]').length===1&&document.querySelectorAll('[data-building-id]').length===1&&document.querySelectorAll('[data-room-id]').length===1`,'rendered hierarchy');const project=await first.evaluate(`fetch('/api/v1/customers/'+${JSON.stringify(c.id)}+'/project').then(r=>r.json())`);projects.push(project);await first.click('.rc-rack-open');await first.wait(`!!document.querySelector('#rack-detail-export')`,'physical rack');await escaped(first);await first.click('.ir-all-clients')}
 const second=await session();await second.wait(`document.querySelectorAll('[data-customer-id]').length===10`,'second login ten clients');assert.deepEqual((await second.evaluate(`fetch('/api/v1/customers').then(r=>r.json())`)).map(c=>c.name).sort(),[...fixture.names].sort());
 const restricted=await session('p01-no-transfer');await restricted.click('[data-admin-users]');await restricted.wait(`!!document.querySelector('[data-admin-account-controls]')`,'restricted admin');assert.equal(await restricted.evaluate(`!!document.querySelector('[data-admin-inventory-import]')`),false);const denied=await restricted.evaluate(`fetch('/api/v1/imports/operations/'+${JSON.stringify(stage.stageId)}).then(r=>r.status)`);assert.equal(denied,403);
 checks.push('All ten customers and their site/building/room/rack render in GUI; physical rack opens; a separate authenticated session reads identical names. Own no-transfer account sees no import panel and operation API denies403.');
 await writeFile(path.join(out,'p01-private.json'),JSON.stringify({stage,plan,receipt,projects,cancelledStageRequest:stopped.requestId,commitPostsOnReload:0,downloadSha256:fixture.originalSha256},null,2)+'\n');
 await writeFile(path.join(out,'p01-sanitized.json'),JSON.stringify({result:'PASS',counts,tenCustomerHierarchiesRendered:true,tenPhysicalRacksRendered:true,secondSession:true,locales:['en','de','es'],bomExactDownload:true,stageCancelledAndFenced:true,commitResponseLostAndRecovered:true,newCommitPostsOnReload:0,svgLiteralEscaped:true,noTransferUiHiddenAndApi403:true},null,2)+'\n');
});
