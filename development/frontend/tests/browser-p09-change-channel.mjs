import assert from 'node:assert/strict';
import {writeFile} from 'node:fs/promises';
import path from 'node:path';
import {runScenario, snapshot, poll, delay} from './browser-client-changes-support.mjs';

await runScenario(async ({first, session, checks, fixture, shot, out}) => {
  const {customer, other, rackA, b, gb, pa2, pb2, readerGroup, readerGrant} = fixture;
  const second = await session(fixture.secondName);
  const reader = await session('move-reader');
  const outside = await session('notice-outsider');
  const feed = '/api/v1/customers/'+customer+'/changes/details';
  const channel = '[data-client-change-channel]';
  const selector = value => 'document.querySelector('+JSON.stringify(value)+')';
  const marker = operation => '[data-client-change="'+operation+'"]';
  async function open(tab, id) {
    await tab.click('[data-customer-id="'+id+'"]');
    await tab.wait(selector(channel)+'?.dataset.changeCustomer==='+JSON.stringify(id), 'open customer change channel');
  }
  async function openRack(tab) {
    const rack = '[data-rack-id="'+rackA+'"] .rc-rack-open';
    await tab.wait('!!'+selector(rack),'rack available');
    await tab.click(rack);
    await tab.wait('!!'+selector('#rack-detail-export'),'same rack open');
  }
  assert.equal(await outside.evaluate("fetch("+JSON.stringify(feed+'?afterRevision=1')+").then(r=>r.status)"),404);
  await open(reader,customer);
  await open(second,customer);
  await openRack(second);
  await open(first,customer);
  await openRack(first);
  await first.send('Page.bringToFront');
  const observations = [];
  first.ws.addEventListener('message', e => {
    const packet=JSON.parse(e.data);
    if(packet.method==='Network.requestWillBeSent') {
      const {method,url}=packet.params.request;
      observations.push({method,path:new URL(url).pathname});
    }
  });
  const writes = () => observations.filter(r => r.method==='POST').length;
  const projectReads = () => observations.filter(r => r.path.endsWith('/project')).length;
  const original = await snapshot(first);
  const port = '#rack-detail-export [data-vport="'+pa2+'"]';
  await first.wait('!!'+selector(port)+' && '+selector('[data-edit-groups="'+b+'"]')+'?.disabled===false', 'free port and editable rack');
  await first.evaluate(selector(port)+".dispatchEvent(new MouseEvent('click',{bubbles:true}))");
  await first.wait("!!document.querySelector('.ir-connect-hint')",'first endpoint');
  const hint = await first.evaluate("document.querySelector('.ir-connect-hint').textContent");
  await first.button('Añadir equipo');
  await first.wait("!!document.querySelector('dialog[open] [name=name]')",'new device draft');
  const draftName = 'P09 borrador local Ω';
  await first.field('dialog [name=name]', draftName);
  const baseline = {writes:writes(), project:projectReads()};
  async function setLabel(label) {
    return second.evaluate(`(async()=>{
      const base='/api/v1/customers/'+${JSON.stringify(customer)};
      const me=await (await fetch('/api/v1/me')).json();
      const project=await (await fetch(base+'/project')).json();
      const response=await fetch(base+'/commands',{method:'POST',
        headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,
          'If-Match':'"'+project.revision+'"','Idempotency-Key':crypto.randomUUID()},
        body:JSON.stringify({type:'ports.update',payload:{deviceId:${JSON.stringify(b)},groupId:${JSON.stringify(gb)},
          groupType:'rj45',portIds:[${JSON.stringify(pb2)}],changes:{label:${JSON.stringify(label)}}}})});
      if(!response.ok)throw Error('label command '+response.status);
      return (await response.json()).operationId;
    })()`);
  }
  const firstCommit = await setLabel('P09 primera etiqueta');
  await first.wait('!!'+selector(marker(firstCommit)), 'remote change displayed');
  await first.send('Fetch.enable',{patterns:[{urlPattern:'*'+feed+'?*',requestStage:'Request'}]});
  const stopped = await poll(()=>first.paused?.shift(),'next change request',20000);
  await first.send('Fetch.failRequest',{requestId:stopped.requestId,errorReason:'Failed'});
  await first.send('Fetch.disable');
  await first.wait("!!document.querySelector('[data-change-network]')",'connection loss');
  assert.ok(await first.evaluate('!!'+selector(marker(firstCommit))));
  const secondCommit = await setLabel('P09 tras reconexión');
  await poll(()=>first.evaluate('!!'+selector(marker(secondCommit))),'second commit after reconnect',35000);
  assert.equal(await first.evaluate("document.querySelectorAll('[data-client-change]').length"),2);
  assert.equal(await first.evaluate("document.querySelector('dialog [name=name]').value"), draftName);
  assert.equal(await first.evaluate("document.querySelector('.ir-connect-hint').textContent"), hint);
  assert.ok(await first.evaluate("document.querySelector('[data-refresh-changed-client]').disabled"));
  assert.equal(projectReads(),baseline.project);
  assert.equal(writes(),baseline.writes);
  checks.push('Two independent accounts on the same rack. A network error preserves the first notice; polling recovers the second exactly once. Draft and Click-Click are preserved with no project reload or write.');
  await first.button('Cancelar');
  await first.button('Quitar selección');
  await first.wait(selector('[data-refresh-changed-client]')+'?.disabled===false','explicit refresh enabled');
  await shot(first,'avisos-rack.png');
  await first.click('[data-refresh-changed-client]');
  await first.wait("!document.querySelector('[data-client-change-notice]')", 'explicit revision accepted');
  assert.equal((await snapshot(first)).revision,original.revision+2);
  await reader.send('Page.bringToFront');
  await reader.wait('!!'+selector(marker(secondCommit)), 'same event for scoped reader');
  const revoked=await first.evaluate(`(async()=>{
    const me=await (await fetch('/api/v1/me')).json();
    const admin=await (await fetch('/api/v1/admin/users')).json();
    return (await fetch('/api/v1/admin/user-groups/'+${JSON.stringify(readerGroup)}+'/grants',{method:'POST',
      headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,
        'If-Match':'"'+admin.revision+'"','Idempotency-Key':crypto.randomUUID()},
      body:JSON.stringify({grantId:${JSON.stringify(readerGrant)},capability:'inventory.read',scope:'customer',
        targetId:${JSON.stringify(customer)},assigned:false})})).status;
  })()`);
  assert.equal(revoked,200);
  await reader.wait(selector(channel)+".dataset.changeStopped==='true'", 'reader channel stopped after grant removal');
  assert.equal(await reader.evaluate("document.querySelectorAll('[data-client-change]').length"),0);
  assert.equal(await reader.evaluate('fetch('+JSON.stringify(feed+'?afterRevision=1')+').then(r=>r.status)'),404);
  checks.push('A scoped reader saw the event; revoking its customer grant stopped the channel and cleared all cards. A different-customer account received 404.');

  await first.send('Page.bringToFront');
  // Hold a real server response after receipt, so switching clients exercises the UI even if transport abort succeeds.
  // RackClickApi captures fetch when constructed. Install the delay before the new page builds its client.
  await first.send('Page.addScriptToEvaluateOnNewDocument', {source:`(()=>{
    const fetchOriginal=window.fetch.bind(window);
    window.__p09held=false;
    window.__p09delivered=false;
    window.fetch=async (...args)=>{
      const raw=args[0],pathname=new URL(raw instanceof Request?raw.url:raw,location.origin).pathname;
      const response=await fetchOriginal(...args);
      if(window.__p09armed && pathname===${JSON.stringify(feed)} && !window.__p09held && response.ok) {
        const content=await response.clone().json();
        if(content.events.length){
          window.__p09held=true;
          window.__p09heldIds=content.events.map(e=>e.id);
          await new Promise(resolve=>window.__p09release=resolve);
          window.__p09delivered=true;
        }
      }
      return response;
    };return true;
  })()`});
  await first.send('Page.reload');
  await first.wait('!!'+selector('[data-customer-id="'+customer+'"]'), 'fresh client with transport delay');
  await open(first,customer);
  await first.evaluate('window.__p09armed=true');
  const lateCommit = await setLabel('P09 respuesta atrasada');
  await first.wait('window.__p09held===true','delayed genuine change response');
  assert.ok((await first.evaluate('window.__p09heldIds')).includes(lateCommit));
  await first.click('.ir-all-clients');
  await open(first,other);
  await first.evaluate('window.__p09release()');
  await first.wait('window.__p09delivered===true','delayed promise resolved');
  await delay(5500);
  assert.equal(await first.evaluate(selector(channel)+'.dataset.changeCustomer'),other);
  assert.equal(await first.evaluate("document.querySelectorAll('[data-client-change]').length"),0);
  checks.push('A real 200 containing the old customer event was held across a customer switch, then released. The next poll and DOM remained scoped to the new customer.');

  await first.evaluate(`(()=>{
    const create=[...document.querySelectorAll('.rc-inventory-toolbar button')].find(b=>/^crear rack$/i.test(b.textContent.trim()));
    if(!create||create.disabled)throw Error('Missing rack creation control');
    create.click();
  })()`);
  await first.wait("!!document.querySelector('dialog[open] [name=name]')",'rack draft at next customer');
  await first.field('dialog [name=name]', 'P09 borrador ante laguna');
  const beforeGap = {reads:projectReads(),writes:writes()};
  await writeFile(path.join(out,'prepare-gap.signal'),'ready\n',{flag:'wx'});
  await first.wait("!!document.querySelector('[data-change-gap]')",'real noncontinuous client history');
  assert.equal(await first.evaluate("document.querySelector('dialog [name=name]').value"),'P09 borrador ante laguna');
  assert.equal(await first.evaluate("document.querySelectorAll('[data-client-change]').length"),0);
  assert.equal(await first.evaluate("document.querySelector('[data-refresh-changed-client]').disabled"),true);
  assert.equal(projectReads(),beforeGap.reads);
  assert.equal(writes(),beforeGap.writes);
  await first.button('Cancelar');
  await first.wait(selector('[data-refresh-changed-client]')+'?.disabled===false', 'manual refresh available after finishing draft');
  await first.click('[data-refresh-changed-client]');
  await first.wait("!document.querySelector('[data-change-gap]')",'gap acknowledged after explicit reload');
  assert.ok(projectReads()>beforeGap.reads);
  assert.equal(writes(),beforeGap.writes);
  checks.push('A one-revision PostgreSQL fixture gap produced an explicit history warning with zero invented events. The unsaved rack name remained intact; only explicit Refresh after cancelling the draft reloaded the project.');
});
