// Same live session through two permission paths. Synthetic own A02 lab only.
import assert from 'node:assert/strict';
import {runScenario,poll,CDP} from './browser-client-changes-support.mjs';

await runScenario(async({first,session,browser,origin,fixture:f,checks,shot})=>{
 assert.equal(process.env.RACKCLICK_A02_SCOPE,'a02-086-090-schema51-20261201');
 const passwords=JSON.parse(process.env.RACKCLICK_A02_PASSWORDS_JSON||'{}');
 async function account(name){
  if(!passwords[name])return session(name);
  const c=await browser.send('Target.createBrowserContext'),t=await browser.send('Target.createTarget',{url:origin,browserContextId:c.browserContextId});
  const remote=new URL(browser.ws.url).origin.replace('ws:','http:');
  const info=await poll(async()=>(await(await fetch(remote+'/json/list')).json()).find(x=>x.id===t.targetId),'independent target');
  const tab=await CDP.open(info.webSocketDebuggerUrl);
  for(const domain of ['Runtime','Network','Page'])await tab.send(domain+'.enable');
  await tab.send('Emulation.setDeviceMetricsOverride',{width:1440,height:1000,deviceScaleFactor:1,mobile:false});
  await tab.wait(`!!document.querySelector('[name=username]')`,'target login');await tab.field('select','es');
  await tab.field('[name=username]',name);await tab.field('[name=password]',passwords[name]);
  await tab.evaluate(`document.querySelector('form').requestSubmit()`);await tab.wait(`!!document.querySelector('.ir-nav')`,'target signed in');return tab;
 }
 const target=await account('a02-technician');
 const membership=async(group,assigned)=>first.evaluate(`(async()=>{
   const me=await fetch('/api/v1/me').then(r=>r.json()),house=await fetch('/api/v1/systemhaus').then(r=>r.json());
   const r=await fetch('/api/v1/admin/user-groups/${group}/members',{method:'POST',headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,'If-Match':'"'+house.revision+'"','Idempotency-Key':crypto.randomUUID()},body:JSON.stringify({userId:${JSON.stringify(f.person)},assigned:${assigned}})});return r.status})()`);
 const read=()=>target.evaluate(`fetch('/api/v1/customers/${f.customer}/project').then(r=>r.status)`);
 const me=()=>target.evaluate(`fetch('/api/v1/me').then(r=>r.status)`);
 const write=()=>target.evaluate(`(async()=>{const me=await fetch('/api/v1/me').then(r=>r.json()),s=await fetch('/api/v1/customers/${f.customer}/project').then(r=>r.json());
   const r=await fetch('/api/v1/customers/${f.customer}/commands',{method:'POST',headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,'If-Match':'"'+s.revision+'"','Idempotency-Key':crypto.randomUUID()},body:JSON.stringify({type:'rack.update',payload:{id:${JSON.stringify(f.rack)},name:'A02 forbidden rename',roomId:${JSON.stringify(f.room)},sizeU:24,location:''}})});return r.status})()`);
 try{
  await target.click(`[data-customer-id="${f.customer}"]`);await target.wait(`!!document.querySelector('[data-rack-id="${f.rack}"]')`,'target rack');
  const edit=`[data-rack-id="${f.rack}"] .rc-inline-buttons button`;
  await target.wait(`!!document.querySelector(${JSON.stringify(edit)})&&!document.querySelector(${JSON.stringify(edit)}).matches(':disabled')`,'editable rack');
  await target.click(edit);await target.wait(`!!document.querySelector('dialog[open] [name=name]')`,'open draft before revocation');
  await target.field('dialog[open] [name=name]','A02 rejected draft');
  assert.equal(await membership(f.u1,false),200);assert.equal(await read(),200);assert.equal(await me(),200);
  await target.evaluate(`document.querySelector('dialog[open] form').requestSubmit()`);
  await target.wait(`!!document.querySelector('dialog[open] [role=alert]')`,'revoked write rejected in the already-open GUI');
  assert.equal(await write(),403);assert.equal(await read(),200);
  checks.push('Same signed-in browser: remove write path while a rack edit draft is open; real form rejects, direct write403, remaining path still reads200 and /me200.');
  await target.send('Page.reload');await target.wait(`!!document.querySelector('.ir-nav')`,'same cookie after reload');
  await target.click(`[data-customer-id="${f.customer}"]`);await target.wait(`!!document.querySelector('[data-rack-id="${f.rack}"]')`,'read-only rack');
  assert.equal(await target.evaluate(`document.querySelector(${JSON.stringify(edit)})===null||document.querySelector(${JSON.stringify(edit)}).matches(':disabled')`),true);
  await shot(target,'a02-read-only-rack.png');
  assert.equal(await membership(f.u2,false),200);assert.equal(await read(),404);assert.equal(await me(),200);
  // The current portal remains valid; refresh the current view instead of logging out.
  await target.send('Page.reload');await target.wait(`!!document.querySelector('.ir-nav')`,'portal remains signed in');
  await target.wait(`!document.querySelector('[data-customer-id="${f.customer}"]')&&!document.querySelector('[data-rack-id="${f.rack}"]')`,'customer and old rack are cleared after permission refresh');
  const denied=await target.evaluate(`(async()=>{const me=await fetch('/api/v1/me').then(r=>r.json());const r=await fetch('/api/v1/customers/${f.customer}/commands',{method:'POST',headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,'If-Match':'"1"','Idempotency-Key':crypto.randomUUID()},body:JSON.stringify({type:'rack.update',payload:{id:${JSON.stringify(f.rack)},name:'Forbidden',roomId:${JSON.stringify(f.room)},sizeU:24,location:''}})});return r.status})()`);
  assert.equal(denied,404);await shot(target,'a02-last-access-removed.png');
  checks.push('Remove the last customer read path: GET404/write404; refresh clears the client and rack without logout, while /me200 and the portal remain valid. No claim to erase already delivered data.');
 }finally{
  assert.equal(await membership(f.u1,true),200);assert.equal(await membership(f.u2,true),200);
 }
 assert.equal(await read(),200);assert.equal(await me(),200);
 const state=await target.evaluate(`fetch('/api/v1/customers/${f.customer}/project').then(r=>r.json()).then(s=>s.racks.find(r=>r.id===${JSON.stringify(f.rack)}).name)`);
 assert.equal(state,'A02 Rack');checks.push('Both original membership paths restored explicitly; no inventory write committed, A02 Rack name preserved.');
});
