import assert from 'node:assert/strict';
import {writeFile} from 'node:fs/promises';
import path from 'node:path';
import {runScenario,infrastructure,snapshot,saved,submit,normalize} from './browser-quince-support.mjs';

await runScenario(async({first,session,checks,fixture:f,out,shot,responses})=>{
 await infrastructure(first);const initial=await snapshot(first),original=initial.connections.find(c=>c.id===f.cable),neighbour=initial.connections.find(c=>c.id===f.occupied);
 const facts={scenario:f.scenario,commits:0,steps:[],guiActors:['i05-technician-a','i05-technician-b'],raceOrdering:'Two GUI drafts on same revision; first committed before second submission; actual concurrent API race reused separately'};
 const sent=[];
 function watch(t,actor){t.ws.addEventListener('message',event=>{const d=JSON.parse(event.data),r=d.params?.request;if(d.method==='Network.requestWillBeSent'&&r?.method==='POST'&&/\/commands$/.test(new URL(r.url).pathname)){sent.push({actor,type:JSON.parse(r.postData).type});}});}
 watch(first,'technician-a');
 const commands=()=>sent.length;
 async function idle(t){await t.wait(`!document.querySelector('.rc-inventory-toolbar button:disabled')`,'idle journal and toolbar');}
 async function refresh(t){await t.evaluate(`(()=>{const b=[...document.querySelectorAll('.rc-inventory-toolbar button')].find(e=>e.textContent.trim()==='Actualizar');if(!b)throw Error('inventory refresh missing');b.click()})()`);await idle(t);await t.wait(`document.querySelector('.rc-inventory-toolbar [role=status]')?.textContent==='Cargado desde el servidor'`,'current snapshot loaded');}
 async function port(t,id){
  const p=initial.ports.find(p=>p.id===id);assert.ok(p);const d=initial.devices.find(d=>d.id===p.deviceId);
  await t.button('Gestionar infraestructura');await idle(t);
  if(d.rackId){await t.click(`[data-rack-id="${d.rackId}"] .rc-rack-open`);await t.wait(`!!document.querySelector('#rack-detail-export')`,'rack opened');await t.click(`[data-face="${p.face==='rear'?'rear':'front'}"]`);}
  const sel=d.rackId?`[data-vport="${id}"]`:`[data-room-port="${id}"]`;
  await t.wait(`(()=>{const e=document.querySelector(${JSON.stringify(sel)});return e&&e.getBoundingClientRect().width>0&&e.getBoundingClientRect().height>0})()`,'visible real port UUID');
  await t.evaluate(`(()=>{const e=document.querySelector(${JSON.stringify(sel)});e.scrollIntoView({block:'center'});e.dispatchEvent(new MouseEvent('click',{bubbles:true}))})()`);
 }
 async function noChange(label,action,{noPost=false}={}){const before=await snapshot(first),count=commands();await action();await idle(first);assert.deepEqual(normalize(await snapshot(first)),normalize(before),label);if(noPost)assert.equal(commands(),count,label+' no POST');facts.steps.push({label,unchanged:true,noPost});}
 async function newCable(label,from,to){const before=await snapshot(first);await port(first,from);await port(first,to);await saved(first);const after=await snapshot(first);assert.equal(after.revision,before.revision+1);const added=after.connections.filter(c=>!before.connections.some(old=>old.id===c.id));assert.equal(added.length,1);assert.deepEqual(new Set([added[0].fromPortId,added[0].toPortId]),new Set([from,to]));for(const c of before.connections)assert.deepEqual(after.connections.find(x=>x.id===c.id),c);facts.commits++;facts.steps.push({label,from,to,connectionId:added[0].id,revisionDelta:1});}
 async function api(t,type,payload){return t.evaluate(`(async()=>{const me=await fetch('/api/v1/me').then(r=>r.json()),p=await fetch('/api/v1/customers/${f.customer}/project').then(r=>r.json());const r=await fetch('/api/v1/customers/${f.customer}/commands',{method:'POST',headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,'If-Match':'"'+p.revision+'"','Idempotency-Key':crypto.randomUUID()},body:JSON.stringify({type:${JSON.stringify(type)},payload:${JSON.stringify(payload)}})});return{status:r.status,error:r.ok?null:(await r.json()).error}})()`);}
 async function beginReconnect(){
  await first.evaluate(`(()=>{const b=[...document.querySelectorAll('.rc-connections .ir-connection-card')].find(e=>e.textContent.includes('Cable literal'));if(!b)throw Error('original cable card missing');b.click()})()`);
  await first.wait(`document.querySelectorAll('.rc-connections .ir-inspector .rc-inline-buttons button').length===4`,'cable actions');
  await first.evaluate(`document.querySelectorAll('.rc-connections .ir-inspector .rc-inline-buttons button')[2].click()`);
  await first.wait(`document.querySelector('.ir-connect-hint')?.textContent.includes('Conservar este extremo')`,'keep original endpoint');
 }
 const second=await session('i05-technician-b');watch(second,'technician-b');await infrastructure(second);
 if(f.scenario==='matrix'){
  await newCable('local rack front',f.a3,f.b3);
  await newCable('cross rack same customer',f.a4,f.c8);
  await newCable('rack to room Dose',f.a5,f.d1);
  await newCable('room Dose to room final',f.d2,f.e1);
  await newCable('rear face UUIDs',f.a10,f.b10);
  await port(first,f.a6);first.acceptDialog=false;
  await noChange('reserved both endpoints confirmation cancelled',()=>port(first,f.c6),{noPost:true});
  assert.ok(await first.evaluate(`!!document.querySelector('.ir-connect-hint')`));first.acceptDialog=true;
  const before=await snapshot(first);await port(first,f.c6);await saved(first);const after=await snapshot(first);assert.equal(after.revision,before.revision+1);assert.ok(after.connections.some(c=>new Set([c.fromPortId,c.toPortId]).has(f.a6)&&new Set([c.fromPortId,c.toPortId]).has(f.c6)));facts.commits++;facts.steps.push({label:'reserved both endpoints confirmed',revisionDelta:1});
  for(const [label,from,to]of[['reserved local',f.a11,f.b6],['reserved rack-room',f.a12,f.d3],['reserved room-room origin',f.d4,f.e4]]){
   await port(first,from);first.acceptDialog=false;await noChange(label+' cancelled',()=>port(first,to),{noPost:true});first.acceptDialog=true;
   const before=await snapshot(first);await port(first,to);await saved(first);const after=await snapshot(first);assert.equal(after.revision,before.revision+1);assert.ok(after.connections.some(c=>[c.fromPortId,c.toPortId].includes(from)&&[c.fromPortId,c.toPortId].includes(to)));facts.commits++;facts.steps.push({label:label+' confirmed',revisionDelta:1});
  }
  for(const key of ['c3','c4'])await noChange('new connection blocked '+key,async()=>{await port(first,f[key]);await first.wait(`document.querySelector('.rc-inventory > [role=alert]')?.textContent.includes('deshabilitado o defectuoso')`,'blocked port message');},{noPost:true});
  await port(first,f.a8);assert.ok(await first.evaluate(`document.querySelector('.ir-connect-hint')?.textContent.includes('I05 a8')`));
  assert.equal((await api(second,'ports.update',{deviceId:f.a,groupId:f.ga,groupType:'rj45',portIds:[f.a8],changes:{status:'disabled'}})).status,200);facts.commits++;
  const beforeStale=await snapshot(first);await port(first,f.c11);await idle(first);await first.wait(`document.querySelector('.rc-inventory > [role=alert]')?.textContent.includes('Otra sesión')`,'origin stale revision explained');assert.deepEqual(normalize(await snapshot(first)),normalize(beforeStale));assert.ok(await first.evaluate(`document.querySelector('.ir-connect-hint')?.textContent.includes('I05 a8')`));
  facts.steps.push({label:'selected origin changed by other actor; stale revision rejected',unchanged:true,intentionPreserved:true});
  await first.button('Quitar selección');await refresh(first);
  await noChange('origin now disabled is rejected before selecting',()=>port(first,f.a8),{noPost:true});
  const beforeApi=await snapshot(first);const rejected=await api(first,'connections.create',{fromPortId:f.a8,toPortId:f.c11});assert.deepEqual(rejected,{status:409,error:'port_blocked'});assert.deepEqual(normalize(await snapshot(first)),normalize(beforeApi));facts.steps.push({label:'current revision disabled origin revalidated by server',http:rejected.status,error:rejected.error,unchanged:true});
 }else if(f.scenario==='reconnect'){
  await beginReconnect();await noChange('cancel reconnect mode',()=>first.button('Quitar selección'),{noPost:true});assert.equal(await first.evaluate(`!!document.querySelector('.ir-connect-hint')`),false);
  for(const key of ['pc','c3','c4']){
   await beginReconnect();await noChange('reconnect target '+key,async()=>{await port(first,f[key]);await first.wait(`!!document.querySelector('.rc-inventory > [role=alert]')`,'reconnect rejected');},{noPost:key!=='pc'});
   const current=await snapshot(first);assert.deepEqual(current.connections.find(c=>c.id===f.cable),original);assert.deepEqual(current.connections.find(c=>c.id===f.occupied),neighbour);await first.button('Quitar selección');
  }
  await beginReconnect();first.acceptDialog=false;await noChange('reserved target reconnect cancelled',()=>port(first,f.c5),{noPost:true});first.acceptDialog=true;
  let before=await snapshot(first);await port(first,f.c5);await saved(first);let current=await snapshot(first);assert.equal(current.revision,before.revision+1);let cable=current.connections.find(c=>c.id===f.cable);assert.deepEqual(cable,{...original,toPortId:f.c5});assert.deepEqual(current.connections.find(c=>c.id===f.occupied),neighbour);facts.commits++;facts.steps.push({label:'reserved target reconnect confirmed',sameCableAndMetadata:true,revisionDelta:1});
  assert.equal((await api(second,'ports.update',{deviceId:f.a,groupId:f.ga,groupType:'rj45',portIds:[f.pa],changes:{status:'reserved'}})).status,200);facts.commits++;await refresh(first);
  await beginReconnect();first.acceptDialog=false;await noChange('reserved retained endpoint requires confirmation',()=>port(first,f.c11),{noPost:true});first.acceptDialog=true;
  before=await snapshot(first);await port(first,f.c11);await saved(first);current=await snapshot(first);assert.equal(current.revision,before.revision+1);assert.deepEqual(current.connections.find(c=>c.id===f.cable),{...original,toPortId:f.c11});assert.deepEqual(current.connections.find(c=>c.id===f.occupied),neighbour);facts.commits++;facts.steps.push({label:'reserved retained endpoint confirmed',sameCableAndMetadata:true,revisionDelta:1});
  assert.equal(await first.evaluate(`!!document.querySelector('[data-vport="${f.foreignPort}"],[data-room-port="${f.foreignPort}"]')`),false);facts.steps.push({label:'other customer target absent from GUI',notExposed:true});
 }else{
  async function draft(t,source,target){await t.click('[data-open-connection-batch]');await t.wait(`!!document.querySelector('[data-connection-batch]')`,'batch form');await t.field('[name=pair-0-from-group]',source===f.a9?f.ga:f.gb);await t.field('[name=pair-0-from-port]',source);await t.field('[name=pair-0-to-group]',f.gc);await t.field('[name=pair-0-to-port]',target);}
  await draft(first,f.a9,f.c9);await draft(second,f.b9,f.c9);
  await submit(second);await saved(second);facts.commits++;
  const winner=await snapshot(second);assert.equal(winner.revision,initial.revision+1);assert.equal(winner.connections.length,initial.connections.length+1);
  await submit(first);await first.wait(`document.querySelector('dialog [role=alert]')?.textContent.includes('Otra sesión')`,'second GUI technician conflict');assert.equal(await first.evaluate(`document.querySelector('[name=pair-0-from-port]').value`),f.a9);assert.equal(await first.evaluate(`document.querySelector('[name=pair-0-to-port]').value`),f.c9);assert.equal(await first.evaluate(`document.querySelector('dialog button[type=submit]').disabled`),true);assert.deepEqual(normalize(await snapshot(first)),normalize(winner));
  facts.steps.push({label:'two real scoped GUI drafts same port; one success, one explained conflict',loserDraftIntact:true,submissionBlockedUntilReload:true});
  await first.button('Cargar datos actuales');await first.wait(`!document.querySelector('dialog button[type=submit]').disabled&&!document.querySelector('dialog [role=alert]')`,'revalidated draft');
  await submit(first);await first.wait(`!!document.querySelector('dialog [role=alert]')`,'occupied refreshed target rejected');assert.deepEqual(normalize(await snapshot(first)),normalize(winner));assert.equal(await first.evaluate(`document.querySelector('[name=pair-0-from-port]').value`),f.a9);
  await first.field('[name=pair-0-to-port]',f.c11);await submit(first);await saved(first);facts.commits++;
  const after=await snapshot(first);assert.equal(after.connections.length,initial.connections.length+2);assert.equal(after.revision,initial.revision+2);assert.equal(after.connections.filter(c=>[c.fromPortId,c.toPortId].includes(f.c9)).length,1);facts.steps.push({label:'explicit new target after review commits once',oldWinnerPreserved:true});
 }
 const expected=await snapshot(first);assert.deepEqual(expected.connections.find(c=>c.id===f.occupied),neighbour);
 if(f.scenario!=='reconnect')assert.deepEqual(expected.connections.find(c=>c.id===f.cable),original);
 await refresh(second);assert.deepEqual(normalize(await snapshot(second)),normalize(expected));
 await first.send('Page.reload');await first.wait(`!!document.querySelector('.ir-nav')`,'reload login retained');await infrastructure(first);assert.deepEqual(normalize(await snapshot(first)),normalize(expected));
 await shot(first,'i05-'+f.scenario+'.png');
 facts.sentCommandTypes=sent;await writeFile(path.join(out,'expected-project.json'),JSON.stringify(expected,null,2));await writeFile(path.join(out,'observations.json'),JSON.stringify(facts,null,2));checks.push(...facts.steps.map(s=>s.label));
});
