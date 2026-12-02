// Real Edge headless entry smoke; uses existing CDP support and private credentials.
import assert from 'node:assert/strict';
import {writeFile} from 'node:fs/promises';
import path from 'node:path';
import {CDP,runScenario,infrastructure,snapshot,poll,submit,saved,normalize} from './browser-client-changes-support.mjs';

const accounts=JSON.parse(process.env.RACKCLICK_I04_ACCOUNTS);
const phase=process.env.RACKCLICK_I04_PHASE;
const marker='QA I04 reanudación 01.12.2026 Ω';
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
  assert.equal(buttons.includes('Editar'),index<2);
  assert.equal(buttons.includes('Eliminar'),index===0||index===3);
  roles.push({account:names[index],capabilities:actual,otherCustomerVisible:index<2,editButton:buttons.includes('Editar'),deleteButton:buttons.includes('Eliminar')});
 }
 checks.push('Four independent UI logins and /me match full, edit-only, read-only and delete-only scopes; both homonymous customers visible only to first two accounts.');
 // Real forbidden requests from authenticated browser sessions, using correct CSRF/revision/actor.
 async function denied(tab,type,payload){return tab.evaluate(`(async()=>{const me=await fetch('/api/v1/me').then(r=>r.json()),p=await fetch('/api/v1/customers/${f.customer}/project').then(r=>r.json());return(await fetch('/api/v1/customers/${f.customer}/commands',{method:'POST',headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,'If-Match':'"'+p.revision+'"','Idempotency-Key':crypto.randomUUID()},body:JSON.stringify(${JSON.stringify({type,payload})})})).status})()`)}
 const before=normalize(await snapshot(first));
 assert.equal(await denied(tabs[1],'devices.delete',{deviceIds:[f.dose]}),403);
 assert.equal(await denied(tabs[2],'ports.update',{deviceId:f.dose,groupId:f.gdose,groupType:'rj45',portIds:[f.pdose],changes:{label:'must-not-write'}}),403);
 assert.equal(await denied(tabs[3],'ports.update',{deviceId:f.dose,groupId:f.gdose,groupType:'rj45',portIds:[f.pdose],changes:{label:'must-not-write'}}),403);
 assert.deepEqual(normalize(await snapshot(first)),before);
 checks.push('Editor deletion403; reader/technician editing403; rejected requests leave project and revision identical.');
 if(phase==='write'){
  assert.notEqual(before.ports.find(p=>p.id===f.pdose).label,marker);
  await first.evaluate(`document.querySelector('[data-room-port="${f.pdose}"]').dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,cancelable:true}))`);
  await first.wait(`!!document.querySelector('dialog[open] .rc-port-selection')`,'GUI port editor');
  await first.field('dialog .rc-form > label:nth-of-type(2) select','label');
  await first.field('dialog .rc-form > label:nth-of-type(3) input',marker);
  await submit(first);await saved(first);
  const after=normalize(await snapshot(first)),expected=structuredClone(before);
  expected.revision++;expected.ports.find(p=>p.id===f.pdose).label=marker;
  assert.deepEqual(after,expected);
  await writeFile(path.join(out,'expected-project.json'),JSON.stringify(after,null,2)+'\n');
  checks.push('One GUI port label marker confirmed only after server commit; all other inventory fields unchanged.');
 }else{
  const expected=JSON.parse(process.env.RACKCLICK_I04_EXPECTED);
  assert.deepEqual(before,expected);
  assert.equal(before.ports.find(p=>p.id===f.pdose).label,marker);
  checks.push('Same accounts and exact project including marker/revision reread after PostgreSQL and server stop/start.');
 }
 await shot(first,'i04-'+phase+'.png');
 await writeFile(path.join(out,'i04-entry.json'),JSON.stringify({phase,roles,forbiddenStatuses:[403,403,403],revision:(await snapshot(first)).revision,marker,checks},null,2)+'\n');
});
