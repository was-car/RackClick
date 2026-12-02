// Orthogonal I03 face coverage on a complete pinned lab build, not a physical certification.
import {writeFile} from 'node:fs/promises';
import path from 'node:path';
import assert from 'node:assert/strict';
import {runScenario,infrastructure,snapshot,saved,submit,normalize,fixture as ids} from './browser-quince-support.mjs';

const autoFace=p=>p.type==='power'||/server|srv|nas|storage|san|ups/i.test(p.preset)?'rear':'front';
const stock=ids.i03.stock;
const generic=ids.i03.types.flatMap(p=>[p.first,p.second].map(id=>({id,rackId:p.rack,type:p.type,preset:'Generic I03 '+p.type})));
const all=[...stock,...generic];

await runScenario(async({first,session,checks,out,shot,responses})=>{
 await infrastructure(first);
 let expected=await snapshot(first);const original=structuredClone(expected);
 assert.equal(stock.length,452);assert.equal(ids.i03.types.length,23);
 assert.equal(ids.i03.presetDevices.length,33);
 assert.equal(new Set(stock.map(p=>p.deviceId)).size,27); // Six reference presets declare no ports.
 assert.ok(ids.i03.presetDevices.every(d=>expected.devices.some(p=>p.id===d.id)));
 assert.equal(expected.connections.length,24); // One seed cable plus23 accepted same-family connections.
 async function openRack(tab,rack){
  await tab.button('Gestionar infraestructura');
  await tab.wait(`!!document.querySelector('[data-rack-id="${rack}"] .rc-rack-open')`,'rack card');
  await tab.click(`[data-rack-id="${rack}"] .rc-rack-open`);
  await tab.wait(`!!document.querySelector('#rack-detail-export')`,'rack details');
 }
 async function face(tab,value){
  await tab.click(`[data-face="${value}"]`);
  await tab.wait(`document.querySelector('[data-face="${value}"]').getAttribute('aria-pressed')==='true'`,'face '+value);
 }
 async function visible(tab){
  return tab.evaluate(`[...document.querySelectorAll('#rack-detail-export [data-vport]')].map(e=>({id:e.getAttribute('data-vport'),title:!!e.querySelector('title')?.textContent,bounds:e.getBoundingClientRect().width>0&&e.getBoundingClientRect().height>0}))`);
 }
 function expectedFace(port){const stored=expected.ports.find(p=>p.id===port.id);return ['front','rear'].includes(stored.face)?stored.face:autoFace(port);}
 async function verifyRack(tab,rack){
  const rows=all.filter(p=>p.rackId===rack);
  for(const value of ['front','rear']){
   await face(tab,value);const rendered=await visible(tab);
   assert.deepEqual(rendered.map(p=>p.id).sort(),rows.filter(p=>expectedFace(p)===value).map(p=>p.id).sort());
   assert.ok(rendered.every(p=>p.title&&p.bounds));
  }
 }
 for(const rack of ids.i03.racks){await openRack(first,rack);await verifyRack(first,rack);}
 checks.push('All33 immutable-reference presets/452ports and23 generic types/46ports: automatic face routing matches explicit RC9 rule, exact visible IDs on both faces, titles and nonzero bounds. SQL setup, not GUI creation.');

 await openRack(first,ids.i03.typesRack);
 let commits=0;
 for(const row of ids.i03.types){
  const port=generic.find(p=>p.id===row.first);
  for(const value of ['front','rear','auto',row.type==='power'?'rear':'front']){
   await face(first,expectedFace(port));
   await first.evaluate(`document.querySelector('[data-vport="${row.first}"]').dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,cancelable:true}))`);
   await first.wait(`!!document.querySelector('dialog .rc-port-selection')`,'port editor');
   assert.equal(await first.evaluate(`document.querySelectorAll('dialog .rc-port-selection input:checked').length`),1);
   await first.field('dialog section > label:nth-of-type(2) select','face');
   await first.field('dialog section > label:last-child select',value);
   await submit(first);await saved(first);
   expected=structuredClone(expected);expected.revision++;expected.ports.find(p=>p.id===row.first).face=value;commits++;
   assert.deepEqual(normalize(await snapshot(first)),normalize(expected));
   assert.deepEqual(expected.connections,original.connections);
   for(const view of ['front','rear']){
    await face(first,view);
    assert.equal(await first.evaluate(`document.querySelectorAll('[data-vport="${row.first}"]').length`),expectedFace(port)===view?1:0);
   }
  }
 }
 assert.equal(commits,92);
 checks.push('92 actual GUI saves across all23 accepted port types: explicit front→rear→auto→final; each commit reads the entire exact project/revision and preserves all UUIDs/groups/other attributes/cables.');
 await face(first,'front');await shot(first,'all23-front.png');await face(first,'rear');await shot(first,'all23-rear.png');
 const second=await session('move-second');await infrastructure(second);
 assert.deepEqual(normalize(await snapshot(second)),normalize(expected));
 for(const rack of ids.i03.racks){await openRack(second,rack);await verifyRack(second,rack);}
 await first.send('Page.reload');
 await first.wait(`!!document.querySelector('[data-customer-id="${ids.customer}"]')`,'reload clients');await infrastructure(first);
 assert.deepEqual(normalize(await snapshot(first)),normalize(expected));
 await openRack(first,ids.i03.typesRack);await verifyRack(first,ids.i03.typesRack);
 checks.push('Second authorized account has independent cookies and exact persisted project/all33preset faces; full browser reload preserves final23type faces and every cable.');
 assert.deepEqual(responses.filter(r=>r.path.startsWith('/api/')&&r.status>=400&&!(r.path==='/api/v1/me'&&r.status===401)),[]);
 await writeFile(path.join(out,'expected-project.json'),JSON.stringify(expected,null,2)+'\n');
 await writeFile(path.join(out,'matrix-checks.json'),JSON.stringify({result:'PASS',presets:33,stockPorts:452,types:23,genericPorts:46,guiCommits:commits,faceObservations:'initial both faces and second session for every fixture rack; both faces after each edit',physicalCompatibilityClaimed:false,limits:['Orthogonal coverage, not all connector/role/preset cross-products over HTTP.','Generic power_dc missing classification defaults to dc at the HTTP boundary; no physical DC supply/circuit certification.','No complete manufacturer-layout, touch or real Windows/service restart test.']},null,2)+'\n');
});
