import assert from 'node:assert/strict';
import path from 'node:path';
import {writeFile} from 'node:fs/promises';
import {runScenario,infrastructure} from './browser-quince-support.mjs';

await runScenario(async ({first,session,fixture:f,password,responses,info,out,checks})=>{
 const other=await session('move-second');
 await first.send('Page.bringToFront');
 await infrastructure(first);
 await first.click('[data-rack-id="'+f.rackA+'"] .rc-rack-open');
 const opener='[data-devid="'+f.a+'"] button[title="Opciones del equipo"]';
 await first.wait('!!document.querySelector('+JSON.stringify(opener)+')','movement menu');
 async function activate(selector) {
  await first.evaluate('document.querySelector('+JSON.stringify(selector)+').focus()');
  for (const type of ['keyDown','char','keyUp']) {
   await first.send('Input.dispatchKeyEvent',{type,key:'Enter',code:'Enter',windowsVirtualKeyCode:13,...(type==='char'?{text:'\r'}:{})});
  }
 }
 async function state() {
  return first.evaluate(`(() => {
    const dialog=document.querySelector('dialog[open]'),active=document.activeElement;
    return {inside:dialog.contains(active),action:active.tagName.toLowerCase(),name:active.name||'',type:active.type||'',
     draft:dialog.querySelector('[name=rackId]').value===${JSON.stringify(f.rackB)}};
  })()`);
 }
 await activate(opener);
 await first.wait("!!document.querySelector('dialog [name=rackId]')",'open form');
 await first.field('dialog [name=rackId]',f.rackB);
 const committed=await other.evaluate(`(async()=>{
  const route='/api/v1/customers/'+${JSON.stringify(f.customer)};
  const me=await(await fetch('/api/v1/me')).json(),project=await(await fetch(route+'/project')).json();
  return (await fetch(route+'/commands',{method:'POST',
   headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,'If-Match':'"'+project.revision+'"','Idempotency-Key':crypto.randomUUID()},
   body:JSON.stringify({type:'ports.update',payload:{deviceId:${JSON.stringify(f.b)},groupId:${JSON.stringify(f.gb)},groupType:'rj45',portIds:[${JSON.stringify(f.pb2)}],changes:{label:'P11 focus'}}})})).status;
 })()`);
 assert.equal(committed,200);
 await activate('dialog [type=submit]');
 await first.wait("!!document.querySelector('dialog [role=alert]') && [...document.querySelectorAll('dialog footer button')].some(b=>b.textContent.includes('Cargar datos actuales')&&!b.disabled)",'412 controls ready');
 const conflict=await state();
 await activate('dialog footer button:first-of-type');
 await first.wait("!document.querySelector('dialog [role=alert]') && document.querySelector('dialog [type=submit]')?.disabled===false",'refresh');
 const refreshed=await state();
 assert.equal(await first.evaluate(`(async()=>{const me=await(await fetch('/api/v1/me')).json();return(await fetch('/api/v1/auth/logout',{method:'POST',headers:{'X-RackClick-CSRF':me.csrf}})).status})()`),204);
 await activate('dialog [type=submit]');
 await first.wait("!!document.querySelector('dialog input[type=password]') && !document.querySelector('dialog footer button:last-child').textContent.includes('Guardando')",'expired session');
 const expired=await state();
 await first.field('dialog [type=password]',password);
 await activate('dialog input[type=password] + button, dialog .rc-form div.rc-form button');
 await first.wait("!document.querySelector('dialog input[type=password]') && document.querySelector('dialog [type=submit]')?.disabled===false",'original user returned');
 const reauthenticated=await state();
 const data={browser:info.Browser,actual412:responses.some(r=>r.path.endsWith('/commands')&&r.status===412),actual401:responses.some(r=>r.path.endsWith('/commands')&&r.status===401),conflict,refreshed,expired,reauthenticated};
 await writeFile(path.join(out,'draft-focus.json'),JSON.stringify(data,null,2)+'\n');
 for(const result of [conflict,refreshed,expired,reauthenticated])assert.ok(result.inside&&result.action!=='dialog'&&result.draft);
 assert.ok(data.actual401&&data.actual412);
 checks.push('Keyboard focus stays on a usable form control and the move draft survives conflict, refresh, expiry and reauthentication.');
});
