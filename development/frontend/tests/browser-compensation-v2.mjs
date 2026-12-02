import assert from 'node:assert/strict';
import {writeFile} from 'node:fs/promises';
import path from 'node:path';
import {runScenario,infrastructure,snapshot,submit,normalize,fixture as ids} from './browser-quince-support.mjs';
import {inventoryWords} from '../src/inventory-words.ts';
import {compensationUiWords} from '../src/inventory-compensation-ui.ts';

const state=p=>{const value=normalize(p);value.revision=0;return value;};
await runScenario(async({first,session,checks,shot,out,origin})=>{
 await infrastructure(first);
 // Feature absence must fail before any write; this is the intended baseline red.
 await first.wait(`!!document.querySelector('[data-compensation-v2]')`,'server49 compensation controls',4000);
 const journal=tab=>tab.evaluate(`new Promise((resolve,reject)=>{const r=indexedDB.open('RackClick.PendingOperations.v1',1);r.onerror=()=>reject(Error('journal'));r.onsuccess=()=>{const db=r.result,q=db.transaction('pending').objectStore('pending').getAll();q.onsuccess=()=>{db.close();resolve(q.result)}}})`);
 let language='es';
 const part=process.env.RACKCLICK_COMPENSATION_PART||'full';
 async function locale(lang){await first.click('.ir-all-clients');await first.wait(`!!document.querySelector('.rc-settings select')`,'home language selector');await first.field('.rc-settings select',lang);language=lang;await infrastructure(first);}
 async function refresh(tab=first){await tab.evaluate(`[...document.querySelectorAll('.rc-inventory-toolbar button')].find(b=>b.textContent.trim()===${JSON.stringify(inventoryWords[language].refresh)}).click()`);await tab.wait(`!!document.querySelector('[data-compensation-v2]')&&!document.querySelector('[data-compensation-refresh]').disabled&&!document.querySelector('.rc-inventory-toolbar button:disabled')`,'current server eligibility');}
 async function original(type,payload){
  return first.evaluate(`(async()=>{const me=await fetch('/api/v1/me').then(r=>r.json()),p=await fetch('/api/v1/customers/${ids.customer}/project').then(r=>r.json());let command=${JSON.stringify({type,payload})};const headers={'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,'If-Match':'"'+p.revision+'"'};
   if(['rack.delete','device.delete','devices.delete'].includes(command.type)||command.type==='device.editPortGroups'&&command.payload.removedPortIds?.length){const preview=await fetch('/api/v1/customers/${ids.customer}/commands/preview',{method:'POST',headers,body:JSON.stringify(command)});if(!preview.ok)throw Error('original preview '+preview.status);command.payload.confirmationToken=(await preview.json()).confirmationToken;}
   const r=await fetch('/api/v1/customers/${ids.customer}/commands',{method:'POST',headers:{...headers,'Idempotency-Key':crypto.randomUUID()},body:JSON.stringify(command)});const data=await r.json();if(!r.ok)throw Error('original '+command.type+' '+r.status+' '+data.error);return data;})()`);
 }
 async function scope(redo=false,tab=first){
  const selector=redo?'[data-compensation-redo]':'[data-compensation-undo]';
  await tab.wait(`!!document.querySelector('${selector}')&&!document.querySelector('${selector}').disabled`,'eligible '+(redo?'redo':'undo'));
  await tab.click(selector);await tab.wait(`!!document.querySelector('[data-compensation-v2-scope]')`,'complete scope');
  assert.equal(await tab.evaluate(`document.querySelector('[data-confirm-v2-impact]').checked`),false);
  const current=await snapshot(tab);await submit(tab);await tab.wait(`!!document.querySelector('dialog [role=alert]')`,'explicit confirmation required');
  assert.deepEqual(await snapshot(tab),current,'unchecked confirmation does not mutate');
  assert.equal((await journal(tab)).length,0);
  await tab.click('[data-confirm-v2-impact]');
  if(await tab.evaluate(`!!document.querySelector('[data-confirm-v2-reserved]')`))await tab.click('[data-confirm-v2-reserved]');
 }
 async function commit(tab=first){await submit(tab);await tab.wait(`!document.querySelector('dialog[open]')&&!document.querySelector('[data-compensation-refresh]').disabled`,'confirmed inverse');}
 async function cycle(label,type,payload){
  const before=await snapshot(first);await original(type,payload);const after=await snapshot(first);await refresh();
  await scope(false);
  if(label.startsWith('locale ')){
   assert.equal(await first.evaluate(`document.querySelector('dialog').contains(document.activeElement)`),true,'modal keyboard focus inside scope');
   await first.send('Input.dispatchKeyEvent',{type:'keyDown',key:'Tab',code:'Tab',windowsVirtualKeyCode:9});await first.send('Input.dispatchKeyEvent',{type:'keyUp',key:'Tab',code:'Tab',windowsVirtualKeyCode:9});
   assert.equal(await first.evaluate(`document.querySelector('dialog').contains(document.activeElement)`),true,'Tab stays in modal');
   await shot(first,'compensation49-scope-'+language+'.png');
   if(language==='de'){
    await first.send('Emulation.setDeviceMetricsOverride',{width:390,height:844,deviceScaleFactor:1,mobile:false});
    assert.equal(await first.evaluate(`document.querySelector('dialog').scrollWidth<=document.querySelector('dialog').clientWidth+1`),true,'narrow scope has no horizontal overflow');
    await shot(first,'compensation49-scope-de-narrow.png');
    await first.send('Emulation.setDeviceMetricsOverride',{width:1440,height:1000,deviceScaleFactor:1,mobile:false});
   }
  }
  if(label==='V05')await shot(first,'compensation49-reserved-scope.png');
  await commit();assert.deepEqual(state(await snapshot(first)),state(before),label+' Undo exact project');
  await first.send('Page.reload');await first.wait(`!!document.querySelector('[data-customer-id="${ids.customer}"]')`,'reload keeps session');await infrastructure(first);
  await scope(true);await commit();assert.deepEqual(state(await snapshot(first)),state(after),label+' Redo exact project');
  await scope(false);await commit();assert.deepEqual(state(await snapshot(first)),state(before),label+' Undo again exact project');
  checks.push(label+': real original HTTP, GUI Undo → reload → Redo → Undo, exact project/UUID/cables and new revisions.');
 }
 const payloads={
  'site.create':{name:'Synthetic site <img> Ω'},'site.update':{id:ids.site,name:'Updated site Ω'},'site.delete':{id:ids.emptySite},
  'building.create':{name:'Synthetic building',siteId:ids.site},'building.update':{id:ids.building,name:'Updated building'},'building.delete':{id:ids.emptyBuilding},
  'room.create':{name:'Synthetic room',buildingId:ids.building},'room.update':{id:ids.room,name:'Updated room'},'room.delete':{id:ids.emptyRoom},
  'rack.create':{name:'Synthetic rack',roomId:ids.room,sizeU:42},'rack.update':{id:ids.rackA,name:'Updated rack Ω',location:'Location <img>',sizeU:44},
  'rack.assignRoom':{id:ids.rackA,roomId:ids.otherRoom},'rack.delete':{id:ids.rackA},'rack.duplicate':{id:ids.rackA,name:'Synthetic copy',includeConnections:true,confirmedReservedPortIds:[ids.pa]},
  'device.create':{name:'Created generic',kind:'rackEquipment',rackId:ids.rackA,sizeU:1,portGroups:[{type:'rj45',count:3}]},
  'device.update':{id:ids.a,name:'Updated device <img> Ω',properties:{notes:{text:'Synthetic description'}}},'device.move':{id:ids.a,rackId:ids.rackB},
  'device.reorder':{rackId:ids.rackA,deviceIds:[ids.b,ids.a]},'device.delete':{id:ids.a},'devices.delete':{deviceIds:[ids.a,ids.b]},
  'ports.update':{deviceId:ids.a,groupId:ids.ga,groupType:'rj45',portIds:[ids.pa2],changes:{label:'Updated port Ω',face:'rear'}},
  'connections.create':{fromPortId:ids.pa2,toPortId:ids.pb2,note:'Synthetic cable',patch:'planned'},
  'connections.createBatch':{pairs:[{fromPortId:ids.pa2,toPortId:ids.pb2},{fromPortId:ids.pa3,toPortId:ids.pb3}]},
  'connections.update':{connectionId:ids.cable,note:'Updated cable <img> Ω',color:'#112233',patch:'tested'},
  'connections.disconnect':{connectionId:ids.cable},'connections.reconnect':{connectionId:ids.cable,keepPortId:ids.pa,newPortId:ids.pb2,confirmedReservedPortIds:[ids.pa]},
  'device.createHardware':{profileKey:'switch-24',profileVersion:'hw-reference-v1',rackId:ids.rackA,name:'Synthetic hardware'},
  'rack.createHardware':{profileKey:'selected-apc-ar3100',profileVersion:'selected506l-20261101-v1',roomId:ids.room,name:'Synthetic rack hardware'}
 };
 // Start with the user's original edit route and verify all three languages.
 if(part!=='variants')for(const lang of ['es','de','en']){
  await locale(lang);
  assert.equal(await first.evaluate(`document.querySelector('[data-compensation-undo]').textContent`),compensationUiWords[lang].undo);
  await cycle('locale '+lang,'rack.update',payloads['rack.update']);
  await scopeAvailableShot(lang);
 }
 async function scopeAvailableShot(lang){await shot(first,'compensation49-'+lang+'.png');}
 await locale('es');
 // Each literal original is generated independently; no fabricated audit,
 // evidence, consent or success receipt enters the browser fixture.
 if(part!=='variants')for(const [type,payload] of Object.entries(payloads))await cycle(type,type,payload);
 if(part==='main'){await writeFile(path.join(out,'expected-project.json'),JSON.stringify(await snapshot(first))+'\n');return;}
 const catalog=await first.evaluate(`(async()=>{const p=await fetch('/api/v1/customers/${ids.customer}/project').then(r=>r.json());const r=await fetch('/api/v1/customers/${ids.customer}/catalog?language=en',{headers:{'If-Match':'"'+p.revision+'"'}});if(!r.ok)throw Error('catalog '+r.status);return r.json()})()`),preset=catalog.presets.find(p=>p.key!=='ap'&&p.sizeU<=2);
 const common={kind:'rackEquipment',rackId:ids.rackA,roomId:null,name:'Synthetic template device',poeBudget:null,notes:{sn:'',model:'',ip:'',firmware:'',text:''}};
 await cycle('device.createFromCatalog','device.createFromCatalog',{...common,presetKey:preset.key,catalogVersion:catalog.catalogVersion,catalogSha256:catalog.catalogSha256,language:'en',color:preset.color});
 for(const type of ['device.createFromPrivateTemplate','device.createFromSharedTemplate'])await cycle(type,type,{...common,color:'#112233',templateId:type.includes('Private')?ids.privateTemplate:ids.sharedTemplate,definitionVersion:1,definitionSha256:ids.templateHash});
 const base=await snapshot(first),ports=base.ports.filter(p=>p.deviceId===ids.a&&p.groupId===ids.ga).sort((a,b)=>a.sortOrder-b.sortOrder).map(p=>p.id);
 const power=base.ports.filter(p=>p.groupId===ids.powerGroup).sort((a,b)=>a.sortOrder-b.sortOrder).map(p=>p.id);
 for(const variant of ['V02','V03','V04','V05','V06','V07']){
  let kept=[...ports],removed=[],add=variant==='V02'?1:0;
  if(['V03','V04'].includes(variant)){kept=ports.filter(id=>id!==ids.pa2);removed=[ids.pa2];if(variant==='V04')add=2;}
  if(variant==='V05'){kept=ports.filter(id=>id!==ids.pa);removed=[ids.pa];}
  const lan={id:ids.ga,type:'rj45',name:'Grupo a',prefix:'A',retainedPortIds:kept,addCount:add};
  const electrical={id:ids.powerGroup,type:variant==='V07'?'sfp':'power',name:'Power',prefix:'',retainedPortIds:power,addCount:0};
  if(variant==='V06'){lan.name='Renamed LAN';lan.prefix='LAN ';lan.retainedPortIds.reverse();electrical.name='Renamed power';electrical.retainedPortIds.reverse();}
  await cycle(variant,'device.editPortGroups',{deviceId:ids.a,groups:variant==='V06'?[electrical,lan]:[lan,electrical],removedPortIds:removed});
 }
 await cycle('V01','ports.update',payloads['ports.update']);
 await cycle('V08','ports.update',{deviceId:ids.a,groupId:ids.powerGroup,groupType:'power',portIds:[ids.power1],changes:{label:'Power role Ω',powerRole:'outlet',face:'rear'}});
 // Cancel/reopen starts without consent and both checkboxes reset.
 await original('ports.update',payloads['ports.update']);await refresh();await scope(false);
 await first.button('Cancelar');await scope(false);await commit();
 checks.push('Cancel/reopen uses a new preview and explicit unchecked confirmation.');
 // A committed response is lost. The exact consent and intent survive reload.
 await scope(true);
 await first.send('Fetch.enable',{patterns:[{urlPattern:origin+'/api/v1/customers/'+ids.customer+'/commands',requestStage:'Response'}]});await submit(first);
 const {poll}=await import('./browser-quince-support.mjs');const paused=await poll(()=>first.paused?.shift(),'committed inverse response');assert.equal(paused.responseStatusCode,200);
 await first.send('Fetch.failRequest',{requestId:paused.requestId,errorReason:'Failed'});await first.send('Fetch.disable');
 await first.wait(`!!document.querySelector('dialog [role=alert]')`,'uncertain commit');
 const pending=(await journal(first))[0];assert.ok(pending.operation.consentId);assert.ok(pending.operation.compensationV2);
 const committed=await snapshot(first);await first.send('Page.reload');await first.wait(`!!document.querySelector('[data-customer-id="${ids.customer}"]')`,'reload uncertain');
 await first.click(`[data-customer-id="${ids.customer}"]`);await first.wait(`!!document.querySelector('.rc-inventory-toolbar')`,'pending infrastructure');
 assert.deepEqual((await journal(first))[0].operation,pending.operation);
 await first.button('Recuperar operación pendiente');await first.wait(`!!document.querySelector('[data-query-pending]')`,'query recovery');await first.click('[data-query-pending]');
 await first.wait(`!document.querySelector('dialog[open]')`,'query committed outcome');assert.deepEqual(await snapshot(first),committed);assert.equal((await journal(first)).length,0);
 checks.push('Lost committed Redo response: durable consent/body/etag/requestId, reload and read-only query recover one commit without a new ACK.');
 // Same actor in another session reconstructs Redo/Undo after reload; reader
 // and another actor cannot acquire that source's inverse controls.
 const second=await session();await infrastructure(second);await second.wait(`!document.querySelector('[data-compensation-undo]').disabled`,'same actor second session eligibility');
 assert.deepEqual(await snapshot(second),await snapshot(first));
 const other=await session('move-second');await infrastructure(other);await other.wait(`!document.querySelector('[data-compensation-refresh]').disabled`,'other actor eligibility');
 assert.equal(await other.evaluate(`document.querySelector('[data-compensation-undo]').disabled&&document.querySelector('[data-compensation-redo]').disabled`),true);
 const reader=await session('move-reader');await infrastructure(reader);await reader.wait(`!document.querySelector('[data-compensation-refresh]').disabled`,'reader eligibility');
 assert.equal(await reader.evaluate(`document.querySelector('[data-compensation-undo]').disabled&&document.querySelector('[data-compensation-redo]').disabled`),true);
 checks.push('Reload and second session reconstruct current own source; another actor and reader cannot use its inverse controls.');
 const denialState=await snapshot(first);
 const denied=await reader.evaluate(`(async()=>{const me=await fetch('/api/v1/me').then(r=>r.json()),p=await fetch('/api/v1/customers/${ids.customer}/project').then(r=>r.json());return(await fetch('/api/v1/customers/${ids.customer}/commands',{method:'POST',headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,'If-Match':'"'+p.revision+'"','Idempotency-Key':crypto.randomUUID()},body:JSON.stringify({type:'rack.update',payload:{id:'${ids.rackA}',name:'Forbidden edit'}})})).status})()`);
 assert.equal(denied,403);assert.deepEqual(await snapshot(first),denialState);
 // A late remote revision cannot be turned into consent for an old scope.
 await scope(false);
 await other.evaluate(`(async()=>{const me=await fetch('/api/v1/me').then(r=>r.json()),p=await fetch('/api/v1/customers/${ids.customer}/project').then(r=>r.json());const r=await fetch('/api/v1/customers/${ids.customer}/commands',{method:'POST',headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,'If-Match':'"'+p.revision+'"','Idempotency-Key':crypto.randomUUID()},body:JSON.stringify({type:'rack.update',payload:{id:'${ids.rackB}',location:'Other actor preserved'}})});if(!r.ok)throw Error('other actor '+r.status)})()`);
 const remote=await snapshot(first);await submit(first);await first.wait(`!!document.querySelector('dialog [role=alert]')`,'stale scope rejects');
 assert.deepEqual(await snapshot(first),remote);assert.equal((await journal(first)).length,0);
 await first.button('Cancelar');await refresh();await first.wait(`!document.querySelector('[data-compensation-refresh]').disabled`,'latest own operation unavailable');
 assert.equal(await first.evaluate(`document.querySelector('[data-compensation-undo]').disabled&&document.querySelector('[data-compensation-redo]').disabled`),true);
 checks.push('Real reader403 preserves project; another actor commit makes an open confirmed scope stale with no inverse/ACK write and preserves that actor change.');
 await shot(first,'compensation49-final.png');
 await writeFile(path.join(out,'expected-project.json'),JSON.stringify(await snapshot(first))+'\n');
});
