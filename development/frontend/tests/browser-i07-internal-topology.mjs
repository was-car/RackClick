// Real Edge/HTTP runner. Requires a NEW isolated fixture; never a VM or QA database.
import assert from 'node:assert/strict';
import {writeFile} from 'node:fs/promises';
import path from 'node:path';
import {runScenario,infrastructure,snapshot,normalize,submit,CDP,poll} from './browser-client-changes-support.mjs';

await runScenario(async({first,session,browser,origin,checks,fixture:f,out,shot,username})=>{
 const passwordByUser=JSON.parse(process.env.RACKCLICK_I07_PASSWORDS_JSON||'{}');
 // Optional private process environment for independent synthetic account passwords.
 // Never put this map in the public fixture or a browser receipt.
 async function accountSession(name,language='es'){
  const password=passwordByUser[name];
  if(typeof password!=='string')return session(name);
  const context=await browser.send('Target.createBrowserContext'),target=await browser.send('Target.createTarget',{url:origin,browserContextId:context.browserContextId});
  const remote=new URL(browser.ws.url).origin.replace('ws:','http:');
  const targetInfo=await poll(async()=>(await(await fetch(remote+'/json/list')).json()).find(x=>x.id===target.targetId),'independent I07 account target');
  const tab=await CDP.open(targetInfo.webSocketDebuggerUrl);tab.targetId=target.targetId;
  for(const domain of ['Runtime','Network','Page'])await tab.send(domain+'.enable');
  await tab.send('Emulation.setDeviceMetricsOverride',{width:1440,height:1000,deviceScaleFactor:1,mobile:false});
  await tab.wait(`!!document.querySelector('[name=username]')`,'independent I07 login');await tab.field('select',language);await tab.field('[name=username]',name);await tab.field('[name=password]',password);await tab.evaluate(`document.querySelector('form').requestSubmit()`);await tab.wait(`!!document.querySelector('.ir-nav')`,'independent I07 authenticated');
  return tab;
 }
 const fixture=f.i07;
 assert.ok(fixture?.deviceId&&fixture.acDeviceId&&fixture.reader,'Explicit I07 synthetic data/AC devices and read-only account required.');
 await infrastructure(first);
 const before=await snapshot(first),device=before.devices.find(d=>d.id===fixture.deviceId),acDevice=before.devices.find(d=>d.id===fixture.acDeviceId);
 assert.ok(device&&!device.hardwareProfileKey&&acDevice);
 assert.equal(device.properties.rackclickInternalTopologyV1?.nodes?.length||0,0);
 assert.equal(acDevice.properties.rackclickInternalTopologyV1?.nodes?.length||0,0);
 const dataPorts=before.ports.filter(p=>p.deviceId===device.id&&['rj45','rj45_poe','idc'].includes(p.type)),inlets=before.ports.filter(p=>p.deviceId===acDevice.id&&p.type==='power'&&p.powerRole==='inlet'),outlets=before.ports.filter(p=>p.deviceId===acDevice.id&&p.type==='power'&&p.powerRole==='outlet');
 assert.ok(dataPorts.length>=2&&inlets.length===2&&outlets.length>=1,'Fixture needs data pair and two explicit AC alternatives.');
 await first.click('[data-internal-toggle]');await first.field('[data-internal-device]',device.id);
 await first.click('[data-internal-edit]');await first.wait(`!!document.querySelector('dialog[open] [data-internal-editor]')`,'typed topology editor');
 await first.click('[data-internal-add-data]');await first.field('[data-internal-name]','I07 pasivo Ω <img src=x>');
 await first.field('[data-internal-terminal="0"]',dataPorts[0].id);await first.field('[data-internal-terminal="1"]',dataPorts[1].id);await first.click('[data-internal-confirm-passive]');
 await submit(first);await first.wait(`!document.querySelector('dialog[open]')`,'data topology committed');
 const afterData=await snapshot(first),dataNode=afterData.devices.find(d=>d.id===device.id).properties.rackclickInternalTopologyV1.nodes[0];
 assert.equal(afterData.revision,before.revision+1);assert.deepEqual(dataNode.ports,[dataPorts[0].id,dataPorts[1].id]);assert.equal(dataNode.name,'I07 pasivo Ω <img src=x>');
 assert.equal(await first.evaluate(`document.querySelector('[data-internal-saved] img')!==null`),false);
 await first.field('[data-internal-origin]',dataPorts[0].id);await first.click('[data-internal-trace]');await first.wait(`!!document.querySelector('[data-internal-trace-result] [data-internal-hop="data-step"]')`,'real internal data hop');
 checks.push('GUI creates a typed passive pair; real trace shows a data-step; literal names remain text.');
 await shot(first,'i07-data.png');
 await first.field('[data-internal-device]',acDevice.id);await first.click('[data-internal-edit]');await first.click('[data-internal-add-ac]');await first.field('[data-internal-name]','I07 ATS alternatives');
 for(const p of [...inlets,...outlets])await first.click('[data-internal-ac-port="'+p.id+'"]');
 await first.click('[data-internal-confirm-ac]');await submit(first);await first.wait(`!document.querySelector('dialog[open]')`,'AC dependency committed');
 const after=await snapshot(first),acNode=after.devices.find(d=>d.id===acDevice.id).properties.rackclickInternalTopologyV1.nodes[0];
 assert.equal(after.revision,before.revision+2);assert.equal(acNode.selection,'unknown');assert.deepEqual(new Set(acNode.inputs),new Set(inlets.map(p=>p.id)));
 const expected=structuredClone(before);expected.revision+=2;expected.devices.find(d=>d.id===device.id).properties.rackclickInternalTopologyV1={version:1,nodes:[dataNode]};expected.devices.find(d=>d.id===acDevice.id).properties.rackclickInternalTopologyV1={version:1,nodes:[acNode]};assert.deepEqual(normalize(after),normalize(expected),'Only two declared maps and two revisions; all port/cable IDs unchanged.');
 await first.field('[data-internal-origin]',outlets[0].id);await first.field('[data-internal-mode]','ac-upstream');await first.click('[data-internal-trace]');await first.wait(`document.querySelectorAll('[data-internal-trace-result] [data-internal-hop="ac-dependency"]').length>=2`,'AC alternatives');
 const shown=await first.evaluate(`document.querySelector('[data-internal-trace-result]').innerText`);assert.match(shown,/no está determinada/);checks.push('GUI documents two AC inlet alternatives without selecting a live source or changing external cables.');await shot(first,'i07-ac.png');
 // Required explicit removal acknowledgement prevents accidental empty replacement.
 await first.click('[data-internal-edit]');await first.click('[data-internal-clear]');assert.equal(await first.evaluate(`document.querySelector('[data-internal-confirm-removal]').required`),true);await submit(first);assert.equal(await first.evaluate(`!!document.querySelector('dialog[open]')`),true);assert.equal((await snapshot(first)).revision,after.revision);await first.button('Cancelar');
 // An independent browser context reads the committed state; a read-only user has no editor.
 const reader=await accountSession(fixture.reader,'de');await infrastructure(reader);await reader.click('[data-internal-toggle]');await reader.field('[data-internal-device]',device.id);await reader.wait(`!!document.querySelector('[data-internal-saved]')`,'reader map');assert.equal(await reader.evaluate(`!!document.querySelector('[data-internal-edit]')`),false);assert.match(await reader.evaluate(`document.querySelector('[data-internal-saved]').innerText`),/I07 pasivo/);if(passwordByUser[fixture.reader])assert.equal(await reader.evaluate(`document.querySelector('[data-internal-toggle]').innerText`),'Interne Wege und Verfolgung');checks.push('A second read-only account reads committed identities and has no edit controls.');await shot(reader,'i07-reader-de.png');
 const peer=await accountSession(fixture.peer||username,'en');await infrastructure(peer);await peer.click('[data-internal-toggle]');await peer.field('[data-internal-device]',device.id);assert.match(await peer.evaluate(`document.querySelector('[data-internal-saved]').innerText`),/I07 pasivo/);if(passwordByUser[fixture.peer||username])assert.equal(await peer.evaluate(`document.querySelector('[data-internal-toggle]').innerText`),'Internal paths and trace');await shot(peer,'i07-peer-en.png');
 await peer.send('Emulation.setDeviceMetricsOverride',{width:390,height:1000,deviceScaleFactor:1,mobile:false});assert.equal(await peer.evaluate(`(()=>{const e=document.querySelector('[data-inventory-internal-topology]');return e.scrollWidth<=e.clientWidth+1})()`),true,'Own topology panel has no horizontal overflow at390px');await shot(peer,'i07-narrow-en.png');checks.push('EN/DE/ES retain literal names, and the own panel fits390px.');
 await first.send('Page.reload',{ignoreCache:true});await first.wait(`!!document.querySelector('.ir-nav')`,'reload authenticated');if(!await first.evaluate(`!!document.querySelector('.rc-inventory-toolbar')`))await infrastructure(first);await first.wait(`!!document.querySelector('[data-internal-toggle]')`,'reload panel');await first.click('[data-internal-toggle]');await first.field('[data-internal-device]',device.id);assert.match(await first.evaluate(`document.querySelector('[data-internal-saved]').innerText`),/I07 pasivo/);assert.deepEqual(normalize(await snapshot(first)),normalize(after));checks.push('Reload and another authorized browser session preserve the same node/port/cable identities.');
 await writeFile(path.join(out,'i07-gui-receipt.json'),JSON.stringify({result:'PASS',customerId:before.customerId,revisionBefore:before.revision,revisionAfter:after.revision,dataNodeId:dataNode.id,acNodeId:acNode.id,portsUnchanged:true,cablesUnchanged:true,readOnlyEditorAbsent:true,manualQaAdoption:false},null,2)+'\n');
});
