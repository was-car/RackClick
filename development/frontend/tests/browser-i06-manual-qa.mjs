// Reopenable I06 entry: real four-account Edge/DOM and catalogue AP room move.
import assert from 'node:assert/strict';
import {writeFile} from 'node:fs/promises';
import path from 'node:path';
import {CDP,runScenario,infrastructure,snapshot,poll,submit,normalize} from './browser-client-changes-support.mjs';

const accounts=JSON.parse(process.env.RACKCLICK_I06_ACCOUNTS);
const phase=process.env.RACKCLICK_I06_PHASE;
if(!['write','resume'].includes(phase))throw Error('Explicit write/resume phase required');

await runScenario(async({first,browser,checks,fixture:f,out,origin,shot})=>{
 async function login(name){
  const context=await browser.send('Target.createBrowserContext');
  const target=await browser.send('Target.createTarget',{url:origin,browserContextId:context.browserContextId});
  const info=await poll(async()=>(await(await fetch('http://127.0.0.1:'+new URL(browser.ws.url).port+'/json/list')).json()).find(x=>x.id===target.targetId),'account target');
  const tab=await CDP.open(info.webSocketDebuggerUrl);
  for(const domain of ['Runtime','Network','Page'])await tab.send(domain+'.enable');
  await tab.wait(`!!document.querySelector('[name=username]')`,'login form');
  await tab.field('select','es');await tab.field('[name=username]',name);await tab.field('[name=password]',accounts[name]);
  await tab.evaluate('document.querySelector("form").requestSubmit()');
  await tab.wait(`!!document.querySelector('.ir-nav')`,'account authenticated');
  return tab;
 }
 const tabs=[first,await login('move-second'),await login('move-reader'),await login('move-technician')];
 const names=['move-admin','move-second','move-reader','move-technician'];
 const wanted=[['inventory.delete','inventory.edit','inventory.read'],['inventory.edit','inventory.read'],['inventory.read'],['inventory.delete','inventory.read']];
 const roles=[];
 for(let index=0;index<tabs.length;index++){
  const tab=tabs[index],me=await tab.evaluate(`fetch('/api/v1/me').then(r=>r.json())`);
  const actual=me.permissions.customers.find(c=>c.customerId===f.customer)?.capabilities.filter(c=>c.startsWith('inventory.')).sort();
  assert.deepEqual(actual,wanted[index]);
  assert.equal(await tab.evaluate(`!!document.querySelector('[data-customer-id="${f.other}"]')`),index<2);
  await infrastructure(tab);
  const buttons=await tab.evaluate(`[...document.querySelector('[data-room-device-id="${f.dose}"] .rc-inline-buttons')?.querySelectorAll('button')||[]].map(b=>b.textContent)`);
  assert.equal(buttons.includes('Editar'),index<2);assert.equal(buttons.includes('Eliminar'),index===0||index===3);
  roles.push({account:names[index],capabilities:actual,otherCustomerVisible:index<2,editButton:buttons.includes('Editar'),deleteButton:buttons.includes('Eliminar')});
 }
 checks.push('Four independent UI logins and /me confirm full, edit-only, read-only and delete-only roles; two homonymous customers visible only to first two accounts.');
 async function denied(tab,type,payload){return tab.evaluate(`(async()=>{const me=await fetch('/api/v1/me').then(r=>r.json()),p=await fetch('/api/v1/customers/${f.customer}/project').then(r=>r.json());return(await fetch('/api/v1/customers/${f.customer}/commands',{method:'POST',headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,'If-Match':'"'+p.revision+'"','Idempotency-Key':crypto.randomUUID()},body:JSON.stringify(${JSON.stringify({type,payload})})})).status})()`)}
 const before=normalize(await snapshot(first));
 assert.equal(await denied(tabs[1],'devices.delete',{deviceIds:[f.dose]}),403);
 assert.equal(await denied(tabs[2],'device.move',{id:f.ap,roomId:f.roomA}),403);
 assert.equal(await denied(tabs[3],'device.move',{id:f.ap,roomId:f.roomA}),403);
 assert.deepEqual(normalize(await snapshot(first)),before);
 checks.push('Scoped editor delete403 and read/delete-only AP moves403; correct actor/CSRF/revision requests preserve project/revision.');
 const ap=before.devices.find(d=>d.id===f.ap),apPorts=before.ports.filter(p=>p.deviceId===f.ap),apGroups=before.portGroups.filter(g=>g.deviceId===f.ap);
 assert.equal(ap.hardwareProfileKey,'selected-nb-bd9d2291941ee640');assert.equal(ap.properties.hardwareProfileVersion,'selected506l-20261101-v1');
 assert.equal(ap.properties.hardwareIdentity.manufacturer,'Ubiquiti');assert.equal(ap.properties.hardwareIdentity.model,'U7 Outdoor');
 assert.equal(ap.kind,'endDevice');assert.equal(ap.rackId,null);assert.equal(ap.sizeU,null);assert.equal(apPorts.length,1);assert.equal(apGroups.length,1);
 assert.equal(apPorts[0].id,f.apPort);assert.equal(apPorts[0].groupId,f.apGroup);assert.equal(apPorts[0].type,'rj45');
 const cable=before.connections.find(c=>c.id===f.apCable);assert.equal(cable.fromPortId,f.apPeerPort);assert.equal(cable.toPortId,f.apPort);
 await first.send('Page.bringToFront');
 await first.evaluate(`(()=>{const b=[...document.querySelectorAll('.rc-inventory-toolbar button')].find(e=>e.textContent.trim()==='Gestionar infraestructura');if(!document.querySelector('[data-hierarchy-details]')?.open)b.click()})()`);
 await first.wait(`document.querySelector('[data-hierarchy-details]')?.open===true`,'visible hierarchy');
 for(const [key,name]of[['dose','Objeto dose literal <img> Ω'],['end','Objeto end literal <img> Ω'],['ap','AP U7 Outdoor QA I06 Ω']]){
  const node=await first.evaluate(`(()=>{const e=document.querySelector('[data-room-device-id="${f[key]}"]');return{text:e?.textContent,visible:!!e&&e.getBoundingClientRect().height>0}})()`);
  assert.equal(node.visible,true);assert.ok(node.text.includes(name));
 }
 if(phase==='write'){
  assert.equal(ap.roomId,f.roomA);
  await first.evaluate(`(()=>{const b=[...document.querySelector('[data-room-device-id="${f.ap}"]').querySelectorAll('button')].find(e=>e.textContent==='Mover');if(!b||b.getBoundingClientRect().height<=0)throw Error('Visible AP Move missing');b.click()})()`);
  await first.wait(`!!document.querySelector('dialog[open] [data-room-move]')`,'AP room move form');
  const roomText=await first.evaluate(`document.querySelector('[data-current-room]').textContent`);
  for(const text of ['Sede A literal <img> Ω','Edificio A 東京',f.roomA])assert.ok(roomText.includes(text));
  assert.deepEqual(await first.evaluate(`[...document.querySelector('dialog select[name=roomId]').options].map(o=>o.value)`),['',f.roomB]);
  await first.field('dialog select[name=roomId]',f.roomB);await submit(first);
  await first.wait(`!document.querySelector('dialog[open]')`,'AP move confirmed after commit');
  const after=normalize(await snapshot(first)),expected=structuredClone(before);
  expected.revision++;Object.assign(expected.devices.find(d=>d.id===f.ap),{roomId:f.roomB,sortOrder:4});
  assert.deepEqual(after,expected,'Only AP roomId and documentary destination max+1 sortOrder changed');
  await writeFile(path.join(out,'expected-project.json'),JSON.stringify(after,null,2)+'\n');
  checks.push('Native catalogue U7 Outdoor moved with visible GUI room form A→B; complete snapshot proves same device/group/single-RJ45/cable/UUIDs/metadata and generic Dose/final remain unchanged.');
 }else{
  const expected=JSON.parse(process.env.RACKCLICK_I06_EXPECTED);assert.deepEqual(before,expected);assert.equal(ap.roomId,f.roomB);
  checks.push('Same four accounts and exact AP/Dose/final project including UUIDs/cable/metadata/revision survive PostgreSQL and server stop/start.');
 }
 const visible=await first.evaluate(`document.querySelector('[data-room-device-id="${f.ap}"]').textContent`);
 assert.ok(visible.includes('Sede B literal <img> Ω / Edificio B 東京 / Sala homónima Ω'));
 assert.ok(!visible.includes('Sede A literal'));
 await shot(first,'i06-'+phase+'.png');
 await writeFile(path.join(out,'i06-entry.json'),JSON.stringify({phase,roles,forbiddenStatuses:[403,403,403],revision:(await snapshot(first)).revision,
  ap:{deviceId:f.ap,portId:f.apPort,groupId:f.apGroup,cableId:f.apCable,peerPortId:f.apPeerPort,profileKey:ap.hardwareProfileKey,profileVersion:ap.properties.hardwareProfileVersion,roomId:f.roomB},checks},null,2)+'\n');
});
