// Real Edge/CDP CSV checks. The coordinator supplies a disposable loopback app,
// synthetic fixture and a distinct private config/output for each account phase.
// --validate-config never imports the driver, launches Edge or contacts the app.
import assert from 'node:assert/strict';
import {readFile,writeFile,mkdir} from 'node:fs/promises';
import {createHash} from 'node:crypto';
import path from 'node:path';

const privateRoot=path.resolve('C:/RackClick_SVR/.local');
function privatePath(value,label) {
 if(typeof value!=='string'||!path.isAbsolute(value))throw Error(label+' must be an absolute private .local path');
 const resolved=path.resolve(value),relative=path.relative(privateRoot,resolved);
 if(!relative||relative==='..'||relative.startsWith('..'+path.sep)||path.isAbsolute(relative))throw Error(label+' must stay below RackClick .local');
 return resolved;
}
const uuid=v=>typeof v==='string'&&/^[a-f0-9]{8}(-[a-f0-9]{4}){3}-[a-f0-9]{12}$/.test(v)&&v!=='00000000-0000-0000-0000-000000000000';
if(process.env.RACKCLICK_P05_CSV_GUI_APPROVED!=='1')throw Error('Explicit P05 CSV loopback laboratory approval required before loading the browser driver');
const configPath=privatePath(process.env.RACKCLICK_P05_CSV_CONFIG_PATH,'Config path');
let config;try{config=JSON.parse(await readFile(configPath,'utf8'));}catch{throw Error('P05 CSV private config is unreadable or malformed');}
const fixture=config.fixture;
if(config.formatVersion!==1||!['admin','scoped','reader'].includes(config.phase)||typeof config.username!=='string'||!config.username||typeof config.password!=='string'||!config.password||!uuid(fixture?.customerA)||!uuid(fixture?.customerB)||fixture.customerA===fixture.customerB)throw Error('Config requires formatVersion1, admin/scoped/reader phase, private credentials and two distinct fixture customer UUIDs');
let parsedOrigin;try{parsedOrigin=new URL(config.origin);}catch{throw Error('Explicit loopback app origin required');}
if(!['http:','https:'].includes(parsedOrigin.protocol)||!['127.0.0.1','localhost','[::1]'].includes(parsedOrigin.hostname)||!parsedOrigin.port||parsedOrigin.port==='55018'||parsedOrigin.pathname!=='/'||parsedOrigin.search||parsedOrigin.hash||parsedOrigin.username||parsedOrigin.password)throw Error('Explicit loopback origin with a private test port required; port55018 is excluded');
const origin=parsedOrigin.origin,output=privatePath(config.output,'Output directory'),phase=config.phase;
if(process.argv.includes('--validate-config')) {
 console.log(JSON.stringify({result:'CONFIG_VALID',phase,origin,output,customers:[fixture.customerA,fixture.customerB],browserStarted:false}));
} else {
 // Support starts Edge at import time. Do not move this import before the guards.
 process.env.RACKCLICK_TEST_ORIGIN=origin;process.env.RACKCLICK_TEST_OUTPUT=output;
 process.env.RACKCLICK_TEST_USERNAME=config.username;process.env.RACKCLICK_TEST_PASSWORD=config.password;
 process.env.RACKCLICK_FIXTURE=JSON.stringify({customer:fixture.customerA,...fixture});
 const {runScenario,poll,normalize}=await import('./browser-client-changes-support.mjs');
 const route='/api/v1/exports/rc9-connections-csv',section='[data-p05-rc9-csv-export]';
 const action=name=>'[data-p05-action="rc9Csv.'+name+'"]';
 const sha256=value=>createHash('sha256').update(value).digest('hex');
 const canonical=value=>value===null||typeof value!=='object'?JSON.stringify(value):Array.isArray(value)?'['+value.map(canonical).join(',')+']':'{'+Object.keys(value).sort().map(key=>JSON.stringify(key)+':'+canonical(value[key])).join(',')+'}';
 const titles={en:'Integrated connections CSV',de:'Integriertes Verbindungs-CSV',es:'CSV integrado de conexiones'};
 const headings=['Rack','From Device','From Port#','From Type','To Device','To Port#','To Type','Cable/Note','Cross-Rack','Patch Status','Created'];
 const clientHeadings={en:'Client',de:'Kunde',es:'Cliente'};
 const patchWords={en:{none:'—',planned:'Planned',progress:'In Progress',done:'Done',tested:'Tested'},de:{none:'—',planned:'Geplant',progress:'In Bearbeitung',done:'Abgeschlossen',tested:'Getestet'},es:{none:'—',planned:'Planificado',progress:'En curso',done:'Terminado',tested:'Probado'}};
 const portWords={rj45:'RJ45',rj45_poe:'RJ45 PoE',sfp:'SFP/SFP+',sfp28:'SFP28',qsfp:'QSFP+',mgmt:'MGMT',console:'Console',power:'Power',usb_a:'USB-A',usb_c:'USB-C'};
 const safe=value=>value.startsWith("'")||/^[\t\r\n]/.test(value)||/^\p{White_Space}*[=+@-]/u.test(value)?"'"+value:value;
 const summary=project=>project?{customerId:project.customerId,revision:project.revision,sha256:sha256(canonical(normalize(project))),counts:Object.fromEntries(['sites','buildings','rooms','racks','devices','portGroups','ports','connections'].map(key=>[key,project[key].length]))}:null;
 function parseCsv(bytes) {
  assert.deepEqual([...bytes.subarray(0,3)],[239,187,191],'actual downloaded BOM');
  const text=new TextDecoder('utf-8',{fatal:true,ignoreBOM:true}).decode(bytes.subarray(3));assert.ok(text.endsWith('\r\n'),'final CRLF');
  const token=/"((?:[^"]|"")*)"(,|\r\n)/gy,rows=[];let offset=0,cells=[];
  while(offset<text.length){token.lastIndex=offset;const match=token.exec(text);assert.ok(match,'all CSV fields quoted with canonical delimiters');offset=token.lastIndex;cells.push(match[1].replaceAll('""','"'));if(match[2]==='\r\n'){rows.push(cells);cells=[];}}
  assert.equal(cells.length,0);return rows;
 }
 function expectedRow(project,language) {
  assert.equal(project.connections.length,1,'fixture A has exactly one persisted cable');const cable=project.connections[0];
  const endpoint=id=>{const port=project.ports.find(p=>p.id===id);assert.ok(port);const device=project.devices.find(d=>d.id===port.deviceId);assert.ok(device);return {port,device};};
  const from=endpoint(cable.fromPortId),to=endpoint(cable.toPortId);
  const location=device=>{if(device.rackId){const rack=project.racks.find(r=>r.id===device.rackId);assert.ok(rack);return rack.name;}const room=project.rooms.find(r=>r.id===device.roomId);assert.ok(room);return {en:'Room: ',de:'Raum: ',es:'Sala: '}[language]+room.name+' ['+room.id+'] / '+device.name;};
  const local=!!from.device.rackId&&from.device.rackId===to.device.rackId;
  const created=Object.hasOwn(cable.properties||{},'createdAt')?cable.properties.createdAt:new Date(cable.createdAt).toISOString();assert.equal(typeof created,'string');assert.ok(created.length>0,'fixture proves a real Created value');
  const patch=patchWords[language][cable.patch];assert.equal(typeof patch,'string','known fixture patch');
  return [from.device.rackId?project.racks.find(r=>r.id===from.device.rackId).name:'',from.device.name,String(from.port.gn),portWords[from.port.type]||from.port.type,to.device.name,String(to.port.gn),portWords[to.port.type]||to.port.type,cable.note,local?'':location(from.device)+' → '+location(to.device),patch,created].map(safe);
 }
 await runScenario(async({first,browser,checks,shot})=>{
  const requests=[],exports=[],screenshots=[],downloads=new Map(),consumed=new Set();
  first.ws.addEventListener('message',event=>{const m=JSON.parse(event.data);if(m.method!=='Network.requestWillBeSent')return;const r=m.params.request,u=new URL(r.url);if(u.origin!==origin||!u.pathname.startsWith(route))return;
   const header=name=>Object.entries(r.headers).find(([key])=>key.toLowerCase()===name)?.[1]||null;
   // Only public operation metadata; never cookies, CSRF, credentials or response bodies.
   requests.push({path:u.pathname,query:u.search,method:r.method,requestId:header('idempotency-key'),body:r.method==='POST'&&u.pathname===route?JSON.parse(r.postData||'null'):null});
  });
  browser.ws.addEventListener('message',event=>{const m=JSON.parse(event.data),p=m.params;if(m.method==='Browser.downloadWillBegin')downloads.set(p.guid,{guid:p.guid,filename:p.suggestedFilename});if(m.method==='Browser.downloadProgress'&&downloads.has(p.guid))Object.assign(downloads.get(p.guid),p);});
  const directory=path.join(output,'downloads');await mkdir(directory,{recursive:true});
  const browserContextId=(await first.send('Target.getTargetInfo')).targetInfo.browserContextId;
  await browser.send('Browser.setDownloadBehavior',{behavior:'allow',downloadPath:directory,browserContextId,eventsEnabled:true});
  const me=await first.evaluate(`fetch('/api/v1/me').then(async r=>{if(!r.ok)throw Error('session '+r.status);const s=await r.json();return {user:{id:s.user.id,houseId:s.user.houseId},permissions:s.permissions};})`);
  const capabilities=id=>me.permissions.customers.find(c=>c.customerId===id)?.capabilities||[];
  if(phase==='scoped'){assert.deepEqual(me.permissions.systemhausCapabilities.slice().sort(),['systemhaus.read'],'only shell read; no global administration, import or export grant');for(const id of [fixture.customerA,fixture.customerB])assert.deepEqual(capabilities(id).slice().sort(),['inventory.read','reports.export','systemhaus.read']);}
  if(phase==='reader'){assert.ok(capabilities(fixture.customerA).includes('inventory.read'));assert.equal(capabilities(fixture.customerA).includes('reports.export'),false);}
  const project=async id=>first.evaluate(`fetch(${JSON.stringify('/api/v1/customers/')}+${JSON.stringify(id)}+'/project').then(async r=>({status:r.status,project:r.ok?await r.json():null}))`);
  const before={};for(const id of [fixture.customerA,fixture.customerB]){const value=await project(id);if(phase==='reader'&&id===fixture.customerB&&value.status===403){before[id]=null;continue;}assert.equal(value.status,200,'fixture snapshot available');assert.equal(value.project.customerId,id);before[id]=normalize(value.project);}
  assert.equal(before[fixture.customerA].connections.length,1);if(before[fixture.customerB])assert.equal(before[fixture.customerB].connections.length,0);
  if(phase==='admin')assert.notEqual(before[fixture.customerA].connections[0].patch,'none','fixture must use a translated patch state to prove EN/DE/ES');
  async function customer(){if(!await first.evaluate(`!!document.querySelector('[data-customer-id="${fixture.customerA}"]')`))await first.click('.ir-all-clients');await first.wait(`!!document.querySelector('[data-customer-id="${fixture.customerA}"]')`,'customer UUID card');await first.click('[data-customer-id="'+fixture.customerA+'"]');await first.wait(`!!document.querySelector('.rc-inventory-toolbar')`,'customer inventory mounted');}
  async function locale(language){await first.click('.ir-all-clients');await first.wait(`!!document.querySelector('.rc-settings select')&&!document.querySelector('.rc-settings select').disabled`,'language control ready');await first.field('.rc-settings select',language);await first.wait(`document.querySelector('.rc-settings select').value===${JSON.stringify(language)}&&!document.querySelector('.rc-settings select').disabled`,'language persisted');await customer();}
  const enabled=selector=>first.wait(`!!document.querySelector(${JSON.stringify(selector)})&&!document.querySelector(${JSON.stringify(selector)}).disabled`,'control enabled');
  async function open(){await first.wait(`!!document.querySelector(${JSON.stringify(section)})`,'CSV section present');if(!await first.evaluate(`document.querySelector(${JSON.stringify(section)}).open`))await first.click(section+'>summary');await first.wait(`document.querySelector(${JSON.stringify(section+' section')})?.getAttribute('aria-busy')==='false'`,'CSV section idle');}
  async function screenshot(name){const frame=await first.evaluate(`(async()=>{const n=document.querySelector(${JSON.stringify(section)})||document.querySelector('.rc-inventory-toolbar');n.scrollIntoView({block:'start',behavior:'instant'});await new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)));const b=n.getBoundingClientRect();return {left:b.left,top:b.top,right:b.right,width:b.width,height:b.height,viewportWidth:innerWidth,viewportHeight:innerHeight,visible:b.width>0&&b.height>0&&b.top<innerHeight&&b.bottom>0};})()`);assert.equal(frame.visible,true);assert.ok(frame.right<=frame.viewportWidth+1,'CSV section within viewport');await shot(first,name);screenshots.push({name,...frame});}
  async function intact(){for(const id of [fixture.customerA,fixture.customerB]){const after=await project(id);if(before[id]===null){assert.equal(after.status,403);continue;}assert.equal(after.status,200);assert.equal(canonical(normalize(after.project))===canonical(before[id]),true,'export preserves every inventory identity, value and revision without logging snapshots');}}
  const posts=()=>requests.filter(r=>r.path===route&&r.method==='POST');
  function verifyReceipt(receipt,intent){assert.equal(receipt.kind,'inventoryRc9CsvExport');assert.ok(uuid(receipt.requestId));assert.ok(uuid(receipt.operationId));assert.equal(receipt.scope,intent.scope);assert.equal(receipt.language,intent.language);assert.deepEqual(receipt.customers,intent.customers);
   assert.equal(receipt.intentSha256,sha256(canonical({version:1,houseId:me.user.houseId,actorId:me.user.id,action:'reports.rc9Csv.export',intent})));const report=receipt.report;
   assert.equal(report.format,'rc9-integrated-connections-v1');assert.equal(report.filename,'rackclick-connections-'+receipt.requestId+'.csv');assert.equal(report.contentType,'text/csv; charset=utf-8');assert.equal(report.encoding,'utf-8-bom');assert.equal(report.csvValueEncoding,'spreadsheet-safe-apostrophe-v1');assert.equal(report.rowCount,1);assert.ok(report.byteLength<=4194304);assert.match(report.sha256,/^[a-f0-9]{64}$/);
  }
  async function generate(scope,language,lost=false){await open();assert.equal(await first.evaluate(`document.querySelector(${JSON.stringify(section+'>summary')}).textContent`),titles[language]);await first.field('[name=p05Rc9CsvScope]',scope);
   const ids=scope==='customer'?[fixture.customerA]:[fixture.customerA,fixture.customerB].sort();
   if(scope==='customers'){await enabled(action('loadCustomers'));await first.click(action('loadCustomers'));for(const id of ids){const selector='[name="p05Rc9CsvCustomer-'+id+'"]';await enabled(selector);assert.equal(await first.evaluate(`document.querySelector(${JSON.stringify(selector)}).checked`),false);await first.click(selector);}assert.equal(await first.evaluate(`document.querySelectorAll('input[name^=p05Rc9CsvCustomer-]:checked').length`),2);}
   assert.equal(await first.evaluate(`document.querySelector(${JSON.stringify(action('generate'))}).disabled`),true,'acknowledgment is required');await first.click('[name=p05Rc9CsvConfirm]');await enabled(action('generate'));
   const intent={formatVersion:1,scope,language,customers:ids.map(id=>({customerId:id,revision:before[id].revision}))},count=posts().length;
   first.paused=[];await first.send('Fetch.enable',{patterns:[{urlPattern:origin+route,requestStage:'Response'}]});await first.click(action('generate'));const paused=await poll(()=>first.paused?.shift(),'real CSV server response',60000);assert.equal(paused.responseStatusCode,200);
   const raw=await first.send('Fetch.getResponseBody',{requestId:paused.requestId}),receipt=JSON.parse(raw.base64Encoded?Buffer.from(raw.body,'base64').toString('utf8'):raw.body);verifyReceipt(receipt,intent);
   const sent=posts().at(-1);assert.ok(sent);assert.equal(posts().length,count+1);assert.equal(sent.requestId,receipt.requestId);assert.deepEqual(sent.body,intent);
   await first.send(lost?'Fetch.failRequest':'Fetch.continueRequest',lost?{requestId:paused.requestId,errorReason:'Failed'}:{requestId:paused.requestId});await first.send('Fetch.disable');
   if(lost){await first.wait(`!!document.querySelector('[data-p05-rc9-csv-pending]')&&!document.querySelector(${JSON.stringify(action('query'))}).disabled`,'lost200 leaves a durable visible reference');const checkpoint=await first.evaluate(`new Promise((resolve,reject)=>{const r=indexedDB.open('RackClick.InventoryRc9CsvExport.v1',1);r.onerror=()=>reject(Error('journal open'));r.onsuccess=()=>{const d=r.result,q=d.transaction('pending','readonly').objectStore('pending').getAll();q.onsuccess=()=>{resolve(q.result.map(x=>x.reference));d.close();};q.onerror=()=>reject(Error('journal read'));};})`);
    assert.equal(checkpoint.length,1);assert.deepEqual(Object.keys(checkpoint[0]).sort(),['origin','houseId','actorId','scope','language','customers','requestId','intentSha256'].sort());assert.equal(checkpoint[0].requestId,receipt.requestId);assert.deepEqual(checkpoint[0].customers,intent.customers);assert.equal(checkpoint[0].intentSha256,receipt.intentSha256);
    await first.send('Page.reload',{ignoreCache:true});await first.wait(`!!document.querySelector('.ir-nav')`,'session after reload');await customer();await open();await first.wait(`!!document.querySelector('[data-p05-rc9-csv-receipt]')&&!document.querySelector('[data-p05-rc9-csv-pending]')`,'reload GET recovers original receipt');assert.equal(posts().length,count+1,'no automatic POST replay');assert.ok(requests.some(r=>r.method==='GET'&&r.path===route+'/operations/'+receipt.requestId&&r.query==='?intentSha256='+receipt.intentSha256));
   }
   await enabled(action('download'));const getCount=requests.filter(r=>r.method==='GET'&&r.path===route+'/operations/'+receipt.requestId).length;await first.click(action('download'));
   const transfer=await poll(()=>[...downloads.values()].find(d=>d.filename===receipt.report.filename&&d.state==='completed'&&!consumed.has(d.guid)),'actual CSV download GUID completed');const file=transfer.filePath||path.join(directory,receipt.report.filename);assert.equal(path.resolve(path.dirname(file)),path.resolve(directory));const actual=await readFile(file);consumed.add(transfer.guid);
   assert.equal(actual.length,receipt.report.byteLength);assert.equal(sha256(actual),receipt.report.sha256);assert.equal(actual.equals(Buffer.from(receipt.report.contentBase64,'base64')),true,'download matches receipt exact bytes without logging raw CSV');assert.ok(requests.filter(r=>r.method==='GET'&&r.path===route+'/operations/'+receipt.requestId).length>getCount,'download reauthorizes by GET');
   const rows=parseCsv(actual),expectedHeaders=scope==='customer'?headings:[clientHeadings[language],...headings];assert.deepEqual(rows[0],expectedHeaders);assert.equal(rows.length,2);assert.ok(rows.every(row=>row.length===expectedHeaders.length));let wanted=expectedRow(before[fixture.customerA],language);if(scope==='customers'){const listed=await first.evaluate(`fetch('/api/v1/customers').then(r=>r.json()).then(list=>list.filter(c=>c.id===${JSON.stringify(fixture.customerA)}).map(c=>c.name))`);assert.equal(listed.length,1);wanted=[safe(listed[0]),...wanted];}assert.equal(canonical(rows[1])===canonical(wanted),true,'literal names, adopted PT, protected note, localized patch and persisted Created without logging raw cells');
   assert.equal(await first.evaluate(`document.querySelectorAll('${section} img[onerror],${section} svg[onload],${section} script').length`),0);await screenshot('p05-csv-'+phase+'-'+scope+'-'+language+'.png');await intact();
   exports.push({scope,language,requestId:receipt.requestId,intentSha256:receipt.intentSha256,customers:receipt.customers,headers:rows[0],rowCount:receipt.report.rowCount,byteLength:actual.length,sha256:receipt.report.sha256,downloadGuid:transfer.guid,lost200RecoveredByGetOnly:lost});await first.click(action('close'));await enabled('[name=p05Rc9CsvConfirm]');assert.equal(await first.evaluate(`document.querySelector(${JSON.stringify(action('generate'))}).disabled`),true);assert.equal(posts().length,count+1);
  }
  await customer();
  if(phase==='reader') {
   assert.equal(await first.evaluate(`!!document.querySelector(${JSON.stringify(section)})`),false,'reader has no export section');
   const revisions=before[fixture.customerA].revision,denials=await first.evaluate(`(async()=>{const me=await fetch('/api/v1/me').then(r=>r.json()),results=[];for(const scope of ['customer','customers']){const r=await fetch(${JSON.stringify(route)},{method:'POST',headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,'Idempotency-Key':crypto.randomUUID()},body:JSON.stringify({formatVersion:1,scope,language:'en',customers:[{customerId:${JSON.stringify(fixture.customerA)},revision:${revisions}}]})});results.push({scope,status:r.status});}return results;})()`);
   assert.deepEqual(denials,[{scope:'customer',status:403},{scope:'customers',status:403}]);await intact();await screenshot('p05-csv-reader-no-controls.png');checks.push('Reader lacks reports.export: no CSV UI and real server POST403 for customer and customers scopes; no inventory mutation.');
  } else {
   assert.equal(await first.evaluate(`document.querySelector(${JSON.stringify(section)}).open`),false,'CSV section starts folded');
   for(const language of phase==='admin'?['en','de','es']:['en']){await locale(language);await generate('customer',language,phase==='admin'&&language==='en');await generate('customers',language);}
   checks.push(phase==='admin'?'Six actual GUI exports: customer11/union12 headers in EN/DE/ES; completed download GUID, exact bytes/BOM/quoting, PT, localized patch, Created and SHA verified. One real committed200 response was discarded; reload issued GET recovery without POST replay.':'A scoped user with exactly systemhaus.read for the GUI shell, inventory.read and reports.export on A/B, and no global administration or import capabilities generates and downloads current-customer and explicit-union CSVs.');
  }
  await intact();const completed=[...downloads.values()].filter(d=>d.state==='completed');assert.equal(completed.length,exports.length);
  const after={};for(const id of [fixture.customerA,fixture.customerB]){const value=await project(id);after[id]=value.status===200?summary(value.project):{status:value.status};}
  const result={result:'PASS',phase,locales:phase==='admin'?['en','de','es']:phase==='scoped'?['en']:[],exports,downloadsCompleted:completed.length,posts:posts().map(r=>({requestId:r.requestId,intent:r.body})),gets:requests.filter(r=>r.method==='GET').map(r=>({path:r.path,query:r.query})),snapshotsBefore:Object.fromEntries(Object.entries(before).map(([id,p])=>[id,p?summary(p):{status:403}])),snapshotsAfter:after,screenshots,inventoryAndRevisionsUnchanged:true,noAutomaticPostReplay:phase!=='reader',scopedHasOnlyGlobalShellRead:phase==='scoped',readerDeniedBothScopes:phase==='reader',manualWascarAcceptance:false};
  await writeFile(path.join(output,'csv-export-'+phase+'-sanitized.json'),JSON.stringify(result,null,2)+'\n');checks.push('Every accessible fixture customer snapshot is identical before and after, including all UUIDs, properties and exact inventory revisions; summaries retain only hashes, counts and revisions. Inaccessible reader customer B remains403.');
 });
}
