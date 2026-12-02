import assert from 'node:assert/strict';
import {writeFile} from 'node:fs/promises';
import path from 'node:path';
import {runScenario,infrastructure,snapshot,submit,normalize,fixture as ids} from './browser-quince-support.mjs';
const state=project=>{const p=normalize(project);p.revision=0;return p;};
await runScenario(async({first,checks,shot,out})=>{
 await infrastructure(first);
 async function command(type,payload){return first.evaluate(`(async()=>{const me=await fetch('/api/v1/me').then(r=>r.json()),p=await fetch('/api/v1/customers/${ids.customer}/project').then(r=>r.json());const r=await fetch('/api/v1/customers/${ids.customer}/commands',{method:'POST',headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,'If-Match':'"'+p.revision+'"','Idempotency-Key':crypto.randomUUID()},body:JSON.stringify(${JSON.stringify({type,payload})})});const d=await r.json();if(!r.ok)throw Error('large original '+r.status+' '+d.error);return d})()`);}
 async function refresh(){await first.evaluate(`[...document.querySelectorAll('.rc-inventory-toolbar button')].find(b=>b.textContent.trim()==='Actualizar').click()`);await first.wait(`!!document.querySelector('[data-compensation-refresh]')&&!document.querySelector('[data-compensation-refresh]').disabled&&!document.querySelector('.rc-inventory-toolbar button:disabled')`,'fresh large eligibility');}
 async function open(redo=false){const action=redo?'[data-compensation-redo]':'[data-compensation-undo]';await first.wait(`!document.querySelector('${action}').disabled`,'large eligible');await first.click(action);await first.wait(`!!document.querySelector('[data-compensation-v2-scope]')`,'large scope');}
 async function confirm(){await first.click('[data-confirm-v2-impact]');if(await first.evaluate(`!!document.querySelector('[data-confirm-v2-reserved]')`))await first.click('[data-confirm-v2-reserved]');await submit(first);await first.wait(`!document.querySelector('dialog[open]')&&!document.querySelector('[data-compensation-refresh]').disabled`,'large commit');}
 const baseline=await snapshot(first);
 const created=await command('device.create',{name:'Synthetic 96 ports',kind:'rackEquipment',rackId:ids.rackA,sizeU:1,portGroups:[{type:'rj45',count:96}]});
 const populated=await snapshot(first),device=created.result.resourceId,ports=populated.ports.filter(p=>p.deviceId===device),group=populated.portGroups.find(g=>g.deviceId===device);
 assert.equal(ports.length,96);await refresh();await open();
 assert.equal(await first.evaluate(`document.querySelectorAll('[data-compensation-change]').length`),50);
 await first.click('[data-impact-more]');assert.equal(await first.evaluate(`document.querySelectorAll('[data-compensation-change]').length`),98);
 await shot(first,'compensation49-large-impact.png');await confirm();assert.deepEqual(state(await snapshot(first)),state(baseline));
 await open(true);await confirm();assert.deepEqual(state(await snapshot(first)),state(populated));
 checks.push('98 native changes: first page50, second page98, GUI Undo/Redo preserve exact96 ports/UUIDs and complete scope.');
 await command('ports.update',{deviceId:device,groupId:group.id,groupType:'rj45',portIds:ports.map(p=>p.id),changes:{status:'reserved'}});const reserved=await snapshot(first);await refresh();await open();
 assert.equal(await first.evaluate(`document.querySelectorAll('[data-compensation-reserved] li').length`),50);
 await first.click('[data-compensation-reserved] + button');assert.equal(await first.evaluate(`document.querySelectorAll('[data-compensation-reserved] li').length`),96);
 await first.click('[data-confirm-v2-impact]');await submit(first);await first.wait(`!!document.querySelector('dialog [role=alert]')`,'reserved confirmation independent');assert.deepEqual(await snapshot(first),reserved);
 await first.click('[data-confirm-v2-impact]'); // helper expects the unchecked start
 await shot(first,'compensation49-large-reserved.png');await confirm();assert.deepEqual(state(await snapshot(first)),state(populated));
 checks.push('96 reserved identities: page50/96, impact alone cannot ACK, both confirmations restore the full set.');
 await writeFile(path.join(out,'expected-project.json'),JSON.stringify(await snapshot(first))+'\n');
});
