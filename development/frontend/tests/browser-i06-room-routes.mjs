// 73: existing schema49 behavior, real Edge contexts and immutable artifact host.
// Catch stale room paths/UUID peers or access retained after read grant revocation.
import assert from 'node:assert/strict';
import {mkdir,readFile,writeFile} from 'node:fs/promises';
import {createHash} from 'node:crypto';
import path from 'node:path';
import {parseReportCsv,decodeReportValue} from '../src/inventory-reports.ts';
import {runScenario,infrastructure,snapshot,normalize,submit,poll,CDP} from './browser-client-changes-support.mjs';
import {pathToFileURL} from 'node:url';

await runScenario(async({first,session,browser,info,checks,fixture:f,out,shot,origin})=>{
 const reader=await session('move-reader'),outsider=await session('notice-outsider');
 await infrastructure(first);await infrastructure(reader);
 const original=await snapshot(first),receipts={moves:[],reports:[],denials:[],noticeChecks:[]};
 const base='/api/v1/customers/'+f.customer;
 async function api(tab,route,{method='GET',body,revision=original.revision}={}){
  return tab.evaluate(`(async()=>{const me=await fetch('/api/v1/me').then(r=>r.json());const r=await fetch(${JSON.stringify(base+route)},{method:${JSON.stringify(method)},headers:{'Content-Type':'application/json','If-Match':'"'+${JSON.stringify(revision)}+'"','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,'Idempotency-Key':crypto.randomUUID()},${body===undefined?'':`body:JSON.stringify(${JSON.stringify(body)}),`}});return{status:r.status,etag:r.headers.get('etag'),body:await r.json()}})()`);
 }
 async function move(id){
  await first.evaluate(`(()=>{const b=[...document.querySelectorAll('.rc-inventory-toolbar button')].find(e=>e.textContent.trim()==='Gestionar infraestructura');if(!document.querySelector('[data-hierarchy-details]')?.open)b.click()})()`);
  await first.wait(`document.querySelector('[data-hierarchy-details]')?.open===true&&!!document.querySelector('[data-room-device-id="${id}"]')`,'visible room object');
  await first.evaluate(`(()=>{const b=[...document.querySelector('[data-room-device-id="${id}"]').querySelectorAll('button')].find(e=>e.textContent==='Mover');if(!b||b.getBoundingClientRect().height<=0)throw Error('Visible Move missing');b.click()})()`);
  await first.wait(`!!document.querySelector('dialog[open] [data-room-move]')`,'room move form');
  await first.field('dialog select[name=roomId]',f.roomB);await submit(first);
  await first.wait(`!document.querySelector('dialog[open]')`,'room move committed');
 }
 await move(f.dose);await move(f.end);
 let current=await snapshot(first),expected=structuredClone(original);
 expected.revision+=2;
 Object.assign(expected.devices.find(d=>d.id===f.dose),{roomId:f.roomB,sortOrder:4});
 Object.assign(expected.devices.find(d=>d.id===f.end),{roomId:f.roomB,sortOrder:5});
 assert.deepEqual(normalize(current),normalize(expected),'two exact room moves only; cable endpoint identities unchanged');
 const events=await api(first,'/changes/details?afterRevision='+original.revision,{revision:current.revision});
 assert.equal(events.status,200);
 const moves=events.body.events.filter(e=>e.action==='inventory.device.move');
 assert.equal(moves.length,2);
 await reader.send('Page.bringToFront');
 for(const [index,id] of [f.dose,f.end].entries()){
  const event=moves.find(e=>e.resourceId===id);assert.ok(event);
  receipts.moves.push({id,operationId:event.id,revisionBefore:event.revisionBefore,revisionAfter:event.revisionAfter});
  await reader.wait(`!!document.querySelector('[data-client-change="${event.id}"]')`,'other authorized account move notice');
  await reader.evaluate(`document.querySelector('[data-client-change="${event.id}"] details').open=true`);
  for(const [side,room] of [['before',f.roomA],['after',f.roomB]]){
   const entity=event.details[side+'Entities'].find(e=>e.id===id);
   assert.equal(entity.roomId,room);assert.equal(entity.parentId,room);assert.equal(entity.parentKind,'room');assert.equal(entity.rackId,null);
   const visible=await reader.evaluate(`document.querySelector('[data-client-change="${event.id}"] [data-change-entity-side="${side}"] [data-change-entity-id="${id}"] [data-change-entity-field="roomId"]').textContent`);
   assert.equal(visible,room);
  }
 }
 assert.equal(await reader.evaluate(`document.querySelectorAll('[data-client-change]').length`),2);
 checks.push('Dose/final moved by visible native GUI controls; exact full project delta, two distinct postcommit notices in scoped second account, recorded before/after room UUIDs and no invented rack.');
 await reader.click('[data-refresh-changed-client]');await reader.wait(`!document.querySelector('[data-client-change-notice]')`,'explicit current project refresh');
 await reader.click('.ir-all-clients');await infrastructure(reader);
 await reader.click('[data-secondary-tools]');
 await reader.wait(`document.querySelector('[data-read-toggle]')?.getBoundingClientRect().height>0`,'visible secondary query tools');
 await reader.click('[data-read-toggle]');
 const ready=()=>reader.wait(`!!document.querySelector('[data-read-summary]')&&!document.querySelector('[data-inventory-read] [aria-busy=true]')`,'current query ready');
 await ready();
 const views={};
 for(const view of ['search','ports','connections']){
  const value=await api(reader,'/inventory/'+view+'?limit=100',{revision:current.revision});assert.equal(value.status,200);assert.equal(value.etag,'"'+current.revision+'"');views[view]=value.body;
 }
 const ports=Object.fromEntries(views.ports.items.map(p=>[p.id,p])),cables=Object.fromEntries(views.connections.items.map(p=>[p.id,p]));
 function assertPort(p,device,group,room,site,building){
  assert.equal(p.deviceId,f[device]);assert.equal(p.groupId,f[group]);assert.equal(p.roomId,f[room]);assert.equal(p.rackId,null);
  assert.deepEqual(p.path.map(n=>[n.kind,n.id]),[['site',f[site]],['building',f[building]],['room',f[room]],['device',f[device]],['port',p.id]]);
  assert.deepEqual(p.path.slice(0,3).map(n=>n.name),['Sede B literal <img> Ω','Edificio B 東京','Sala homónima Ω']);
 }
 for(const [key,device,group,peer,cable]of[['pdose','dose','gdose','pa','cable'],['pdose2','dose','gdose','pend','roomCable'],['pend','end','gend','pdose2','roomCable']]){
  const p=ports[f[key]];assertPort(p,device,group,'roomB','siteB','buildingB');assert.deepEqual(p.peerPortIds,[f[peer]]);assert.deepEqual(p.connectionIds,[f[cable]]);
 }
 assertPort(ports[f.pdose3],'dose','gdose','roomB','siteB','buildingB');assert.deepEqual(ports[f.pdose3].peerPortIds,[]);assert.equal(ports[f.pdose3].connected,false);
 assert.equal(ports[f.pa].roomId,f.roomA);assert.equal(ports[f.pa].rackId,f.rackA);
 assert.deepEqual(Object.keys(cables).sort(),[f.cable,f.roomCable].sort());
 for(const [key,left,right]of[['cable','pa','pdose'],['roomCable','pdose2','pend']]){
  assert.deepEqual(cables[f[key]].from,ports[f[left]]);assert.deepEqual(cables[f[key]].to,ports[f[right]]);assert.equal(cables[f[key]].crossRack,null);
 }
 const searches=Object.fromEntries(views.search.items.map(i=>[i.id,i]));
 for(const key of ['dose','end','pdose','pdose2','pdose3','pend']){assert.equal(searches[f[key]].roomId,f.roomB);assert.equal(searches[f[key]].rackId,null);assert.ok(searches[f[key]].path.some(p=>p.id===f.roomB));assert.ok(!searches[f[key]].path.some(p=>p.id===f.roomA));}
 // Current location appears in real rendered queries, with full route UUIDs.
 for(const view of ['ports','connections']){
  await reader.click('[data-read-tab="'+view+'"]');await ready();
  for(const key of ['pdose','pdose2','pend']){
   const text=await reader.evaluate(`document.querySelector('[data-read-port="${f[key]}"]').textContent`);
   for(const value of [f.siteB,f.buildingB,f.roomB,'Sede B literal <img> Ω','Edificio B 東京'])assert.ok(text.includes(value));
   assert.ok(!text.includes(f.roomA));
  }
 }
 checks.push('Current search/ports/connections HTTP and rendered ports/cable endpoints identify literal B path plus site/building/room UUIDs; rack endpoint stays A, Dose free third port stays unconnected, both real cables and exact peers retained.');
 const downloads=path.join(out,'downloads');await mkdir(downloads,{recursive:true});
 const context=(await reader.send('Target.getTargetInfo')).targetInfo.browserContextId;
 await browser.send('Browser.setDownloadBehavior',{behavior:'allow',downloadPath:downloads,browserContextId:context,eventsEnabled:true});
 async function generate(kind){
  const printable=kind==='client',family=printable?'printable':'csv',selector=printable?'print':'report';
  if(printable){await reader.click('[data-print-toggle]');await reader.field('[data-print-kind]','client');await reader.field('[data-print-language]','es');}
  else{await reader.click('[data-read-tab="'+kind+'"]');await ready();}
  await reader.wait(`!document.querySelector('[data-${selector}-generate]').disabled`,'visible report generation enabled');
  await reader.send('Fetch.enable',{patterns:[{urlPattern:origin+base+'/reports/'+family,requestStage:'Response'}]});
  await reader.click('[data-'+selector+'-generate]');const paused=await poll(()=>reader.paused?.shift(),family+' committed response');
  assert.equal(paused.responseStatusCode,200);const wire=await reader.send('Fetch.getResponseBody',{requestId:paused.requestId});
  const result=JSON.parse(wire.base64Encoded?Buffer.from(wire.body,'base64').toString('utf8'):wire.body);
  await reader.send('Fetch.continueRequest',{requestId:paused.requestId});await reader.send('Fetch.disable');
  await reader.wait(`document.querySelector('[data-${selector}-status]')?.dataset.${printable?'printStatus':'reportStatus'}==='confirmed'&&!!document.querySelector('[data-${selector}-download]')`,'confirmed generation');
  assert.equal(result.revision,current.revision);assert.equal(result.customerId,f.customer);
  await reader.click('[data-'+selector+'-download]');await reader.wait(`document.querySelector('[data-${selector}-status]')?.dataset.${printable?'printStatus':'reportStatus'}==='started'`,'explicit download');
  const expectedBytes=Buffer.from(result.report.contentBase64,'base64');
  const actual=await poll(async()=>{try{const bytes=await readFile(path.join(downloads,result.report.filename));return bytes.length===expectedBytes.length?bytes:null}catch{return null}},'actual report file');
  assert.deepEqual(actual,expectedBytes);assert.equal(createHash('sha256').update(actual).digest('hex'),result.report.sha256);assert.equal(actual.length,result.report.byteLength);
  receipts.reports.push({kind,requestId:result.requestId,operationId:result.operationId,revision:result.revision,filename:result.report.filename,sha256:result.report.sha256,byteLength:actual.length,rowCount:result.report.rowCount});
  return{result,actual};
 }
 const portCsv=await generate('ports'),connectionCsv=await generate('connections');
 function csvRows(bytes){const table=parseReportCsv(bytes.toString('utf8').replace(/^\uFEFF/,''));return table.slice(1).map(row=>Object.fromEntries(table[0].map((key,i)=>[key,decodeReportValue(row[i])])));}
 const pr=Object.fromEntries(csvRows(portCsv.actual).map(r=>[r.port_id,r]));
 function csvPort(row,p,prefix=''){
  const get=key=>row[prefix+key];assert.equal(get('port_id'),p.id);assert.equal(get('device_id'),p.deviceId);assert.equal(get('group_id'),p.groupId);assert.equal(get('rack_id'),p.rackId||'');assert.equal(get('room_id'),p.roomId);assert.equal(get('room_name'),'Sala homónima Ω');
  const node=kind=>p.path.find(n=>n.kind===kind);for(const kind of ['site','building']){assert.equal(get(kind+'_id'),node(kind).id);assert.equal(get(kind+'_name'),node(kind).name);}
  assert.equal(get('connection_ids'),p.connectionIds.join(';'));assert.equal(get('peer_port_ids'),p.peerPortIds.join(';'));
 }
 assert.deepEqual(Object.keys(pr).sort(),original.ports.map(p=>p.id).sort());
 for(const key of ['pdose','pdose2','pdose3','pend'])csvPort(pr[f[key]],ports[f[key]]);
 const cr=Object.fromEntries(csvRows(connectionCsv.actual).map(r=>[r.connection_id,r]));
 assert.deepEqual(Object.keys(cr).sort(),[f.cable,f.roomCable].sort());
 for(const [key,left,right]of[['cable','pa','pdose'],['roomCable','pdose2','pend']]){csvPort(cr[f[key]],ports[f[left]],'from_');csvPort(cr[f[key]],ports[f[right]],'to_');assert.equal(cr[f[key]].cross_rack,'');}
 const html=await generate('client');
 const target=await browser.send('Target.createTarget',{url:'about:blank',browserContextId:context});
 const endpoint=new URL(info.webSocketDebuggerUrl);endpoint.protocol='http:';endpoint.pathname='/json/list';endpoint.search='';
 const ti=await poll(async()=>(await(await fetch(endpoint)).json()).find(t=>t.id===target.targetId),'report tab');const parsed=await CDP.open(ti.webSocketDebuggerUrl);
 for(const d of ['Runtime','Network','Page'])await parsed.send(d+'.enable');
 const requested=[];parsed.ws.addEventListener('message',e=>{const m=JSON.parse(e.data);if(m.method==='Network.requestWillBeSent')requested.push(m.params.request.url)});
 await parsed.send('Page.navigate',{url:pathToFileURL(path.join(downloads,html.result.report.filename)).href});
 await parsed.wait(`document.body?.dataset.reportKind==='client'`,'downloaded client HTML rendered');
 const htmlDom=await parsed.evaluate(`({scripts:document.scripts.length,active:document.querySelectorAll('img,iframe,object,embed,form,link').length,rows:[...document.querySelectorAll('[data-report-row]')].map(e=>({kind:e.dataset.reportRow,id:e.dataset.id,cells:[...e.querySelectorAll('td')].map(x=>x.textContent)}))})`);
 assert.equal(htmlDom.scripts,0);assert.equal(htmlDom.active,0);
 for(const key of ['dose','end']){
  const row=htmlDom.rows.find(r=>r.kind==='device'&&r.id===f[key]);assert.ok(row);assert.ok(row.cells[2].startsWith('Sede B literal <img> Ω / Edificio B 東京 / Sala homónima Ω / '));assert.ok(!row.cells[2].includes('Sede A'));
 }
 for(const [key,left,right]of[['cable','pa','pdose'],['roomCable','pdose2','pend']]){
  const row=htmlDom.rows.find(r=>r.kind==='connection'&&r.id===f[key]);assert.ok(row);
  for(const [cell,p]of[[row.cells[1],ports[f[left]]],[row.cells[2],ports[f[right]]]]){
   assert.ok(cell.startsWith(p.path.map(n=>n.name).join(' / ')));for(const id of [p.id,p.deviceId,p.groupId,p.roomId])assert.ok(cell.includes(id));
   if(p.rackId===null){assert.ok(cell.includes('rack: —'));assert.ok(!cell.includes(f.roomA));}
  }
 }
 assert.deepEqual(requested.filter(u=>!u.startsWith('file:')&&!u.startsWith('about:')),[]);
 await shot(parsed,'client-html-current-routes.png');await browser.send('Target.closeTarget',{targetId:target.targetId});
 checks.push('Scoped export-authorized account generates and explicitly downloads complete-customer ports CSV, connections CSV and client HTML/es. Exact bytes/hash checked; all endpoint UUIDs, peers, B room and site/building location match; downloaded HTML rendered passive in Edge.');
 await reader.send('Page.bringToFront');
 const note='Aviso posterior al traslado <img> Ω';
 const edited=await api(first,'/commands',{method:'POST',revision:current.revision,body:{type:'connections.update',payload:{connectionId:f.roomCable,note,patch:'tested'}}});
 assert.equal(edited.status,200);expected.revision++;expected.connections.find(c=>c.id===f.roomCable).note=note;
 await reader.wait(`!!document.querySelector('[data-client-change="${edited.body.operationId}"]')`,'post-edit cable notice in second account');
 await reader.evaluate(`document.querySelector('[data-client-change="${edited.body.operationId}"] details').open=true`);
 const notice=await reader.evaluate(`document.querySelector('[data-client-change="${edited.body.operationId}"]').textContent`);
 for(const value of [f.roomCable,f.pdose2,f.pend,'Sede B literal <img> Ω / Edificio B 東京 / Sala homónima Ω'])assert.ok(notice.includes(value));
 assert.ok(!notice.includes('Sede A literal'));assert.equal(await reader.evaluate(`!!document.querySelector('[data-client-change-notice] img')`),false);
 receipts.noticeChecks.push({operationId:edited.body.operationId,connectionId:f.roomCable,fromPortId:f.pdose2,toPortId:f.pend,loadedEndpointPath:'Sede B literal <img> Ω / Edificio B 東京 / Sala homónima Ω',literal:true});
 await shot(reader,'current-route-notice.png');
 // Revoke the current scoped read grant through the actual administration HTTP command.
 const revoked=await first.evaluate(`(async()=>{const m=await fetch('/api/v1/me').then(r=>r.json()),s=await fetch('/api/v1/admin/users').then(r=>r.json());const r=await fetch('/api/v1/admin/user-groups/${f.readerGroup}/grants',{method:'POST',headers:{'Content-Type':'application/json','X-RackClick-CSRF':m.csrf,'X-RackClick-Actor':m.user.id,'If-Match':'"'+s.revision+'"','Idempotency-Key':crypto.randomUUID()},body:JSON.stringify({grantId:'${f.readerGrant}',capability:'inventory.read',scope:'customer',targetId:'${f.customer}',assigned:false})});return{status:r.status,body:await r.json()}})()`);
 assert.equal(revoked.status,200);
 await reader.wait(`document.querySelector('[data-client-change-channel]')?.dataset.changeStopped==='true'`,'revocation poll detected');
 assert.deepEqual(await reader.evaluate(`({notices:document.querySelectorAll('[data-client-change]').length,rows:document.querySelectorAll('[data-read-row]').length,ports:document.querySelectorAll('[data-read-port]').length,print:document.querySelectorAll('[data-inventory-print]').length,csv:document.querySelectorAll('[data-inventory-report]').length,downloads:document.querySelectorAll('[data-print-download],[data-report-download]').length})`),{notices:0,rows:0,ports:0,print:0,csv:0,downloads:0});
 await shot(reader,'revoked-query-reports-notices.png');
 checks.push('Later cable edit notice displays both original endpoint UUIDs and B labels from explicitly refreshed view; literal text remains data. Revoking scoped inventory.read via server command makes next poll terminal and clears query rows/notices/report controls/download actions. Files already downloaded are retained, not retroactively revoked.');
 await writeFile(path.join(out,'before-denials.ready.json'),JSON.stringify({revision:expected.revision}));
 await poll(async()=>{try{return await readFile(path.join(out,'before-denials.release'),'utf8')}catch{return null}},'SQL snapshot before all negative requests',45000);
 for(const [name,route]of[['project','/project'],['search','/inventory/search'],['ports','/inventory/ports'],['connections','/inventory/connections'],['changes','/changes?afterRevision='+original.revision],['changeDetails','/changes/details?afterRevision='+original.revision],['csvReceipt','/reports/operations/'+receipts.reports[0].requestId],['htmlReceipt','/reports/printable/operations/'+receipts.reports[2].requestId]]){
  const value=await api(reader,route,{revision:expected.revision});assert.equal(value.status,404);assert.equal(value.body.error,'not_found');receipts.denials.push({actor:'revoked-reader',name,status:value.status});
 }
 for(const [kind,body]of[['csv',{reportKind:'connections',query:'',status:'all',family:'all',rackId:null}],['printable',{reportKind:'client',language:'es',rackIds:[]}]]){
  const value=await api(reader,'/reports/'+kind,{method:'POST',revision:expected.revision,body});assert.equal(value.status,404);assert.equal(value.body.error,'not_found');receipts.denials.push({actor:'revoked-reader',name:kind+'Generate',status:value.status});
 }
 const deniedMove=await api(reader,'/commands',{method:'POST',revision:expected.revision,body:{type:'device.move',payload:{id:f.dose,roomId:f.roomA}}});assert.equal(deniedMove.status,404);receipts.denials.push({actor:'revoked-reader',name:'device.move',status:404});
 for(const route of ['/project','/inventory/ports','/inventory/connections','/changes?afterRevision=1']){const denied=await api(outsider,route,{revision:expected.revision});assert.equal(denied.status,404);receipts.denials.push({actor:'outside-customer',name:route,status:404});}
 await reader.send('Page.reload');await reader.wait(`!!document.querySelector('.ir-nav')`,'revoked reader reload');
 assert.equal(await reader.evaluate(`!!document.querySelector('[data-customer-id="${f.customer}"]')`),false);
 assert.equal(await reader.evaluate(`document.querySelectorAll('[data-read-row],[data-client-change],[data-report-download],[data-print-download]').length`),0);
 assert.deepEqual(normalize(await snapshot(first)),normalize(expected));
 await first.send('Page.reload');await first.wait(`!!document.querySelector('[data-customer-id="${f.customer}"]')`,'authorized actor reload');await infrastructure(first);assert.deepEqual(normalize(await snapshot(first)),normalize(expected));
 checks.push('Current server denies revoked-reader project/search/ports/connections/changes, new CSV/HTML generation, own prior report receipts and move; outside-customer reads also404. Revoked reader reload excludes customer; authorized actor reload retains exact moved project. SQL checkpoint brackets negatives for inventory/audit/operation immutability.');
 await writeFile(path.join(out,'views-current.json'),JSON.stringify(views,null,2)+'\n');
 await writeFile(path.join(out,'expected-project.json'),JSON.stringify(expected,null,2)+'\n');
 await writeFile(path.join(out,'receipts.json'),JSON.stringify(receipts,null,2)+'\n');
});
