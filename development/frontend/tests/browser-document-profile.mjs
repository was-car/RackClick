import assert from 'node:assert/strict';
import {runScenario,poll} from './browser-quince-support.mjs';

await runScenario(async ({first,session,origin,fixture,checks,shot}) => {
  const {customer,other,readerUser} = fixture;
  assert.ok(customer && other && customer !== other,'Two synthetic customer UUIDs required');
  // A synthetic 96 × 40 RGB rack glyph and "RC", with no private branding.
  const logo = 'iVBORw0KGgoAAAANSUhEUgAAAGAAAAAoCAIAAACO8WhuAAAAtklEQVR4nO3WzQ2AIAyGYcYwjuAMLuwUjuSNszcuhp9CpQ15k++EDdonoRj24ySFBPMvcB6AAAIIIIAcJwu03ZdizPsEaHWgJ8a+qGw1CpQ2KqxYAX3bAwgggFYDMhnS7cWip9IABNBPQJMDkBhIa0gDBJDwhgYIoLbOc81PAnJ4zQMkbt7yiAEkAEovK6xM+5OuVqpMeoDWBaoWA+QPyM+QbqlfE8htAOoFIgABBBBA9gEIoLG8zI3umKwsMqkAAAAASUVORK5CYII=';
  const fields = {technician:'Élodie 東京 👩‍🔬',projectTitle:'<img data-p06-test="title"> Ω',notes:'=SUM(A1)\nCliente <b>literal</b>.'};
  const q = key => '[data-profile-'+key+']';
  async function get(tab,id) {
    return tab.evaluate("fetch('/api/v1/customers/'+ "+JSON.stringify(id)+" +'/document-profile').then(r=>{if(!r.ok)throw Error('Profile '+r.status);return r.json()})");
  }
  async function open(tab,id,admin=true) {
    await tab.wait("!!document.querySelector('.ir-client-cards')",'customer home');
    await tab.click('[data-customer-id="'+id+'"]');
    await tab.wait("!!document.querySelector('[data-profile-toggle]')",'profile button');
    assert.equal(await tab.evaluate("document.querySelector('[data-profile-toggle]').getAttribute('aria-expanded')"),'false');
    await tab.click(q('toggle'));
    await tab.wait(admin ? "!!document.querySelector('[data-profile-file]') && !document.querySelector('[data-profile-file]').disabled" :
      "!!document.querySelector('[data-profile-form] dl')",'loaded profile');
  }
  async function upload(tab,base64,mime='image/png') {
    await tab.evaluate("(()=>{const input=document.querySelector('[data-profile-file]'),t=new DataTransfer();t.items.add(new File([Uint8Array.from(atob("+JSON.stringify(base64)+"),c=>c.charCodeAt(0))],'local.png',{type:"+JSON.stringify(mime)+"}));input.files=t.files;input.dispatchEvent(new Event('change',{bubbles:true}));})()");
  }
  const otherBefore = await get(first,other), before = await get(first,customer);
  const concurrent = await session();
  await open(concurrent,customer);
  await concurrent.field(q('technician'),'A prior draft');
  await open(first,customer);
  await upload(first,Buffer.from('<svg></svg>').toString('base64'));
  await first.wait("!!document.querySelector('[data-profile-message=invalidLogo]')",'invalid logo feedback');
  assert.deepEqual(await get(first,customer),before);
  await first.field(q('technician'),fields.technician);
  await first.field(q('title'),fields.projectTitle);
  await first.field(q('notes'),fields.notes);
  await upload(first,logo);
  await first.wait("!document.querySelector('[data-profile-save]').disabled",'draft ready');
  const pausedUrl = origin+'/api/v1/customers/'+customer+'/document-profile';
  await first.click(q('save'));
  await first.wait("!!document.querySelector('[data-profile-message=saved]') && document.querySelector('[data-profile-logo]')?.naturalWidth===96",'server-approved PNG');
  const times = await first.evaluate("[...document.querySelectorAll('[data-document-profile] time')].map(t=>t.dateTime)");
  assert.equal(times.length,2);
  assert.ok(times.every(value=>Number.isFinite(Date.parse(value))));
  const committed = await get(first,customer);
  assert.equal(committed.revision,before.revision+1);
  assert.deepEqual(committed.profile,{...fields,logoPngBase64:logo});
  await first.evaluate("document.querySelector('[data-document-profile]').scrollIntoView({block:'center'})");
  await shot(first,'customer-document-profile-es.png');
  assert.equal(await first.evaluate("!!document.querySelector('img[data-p06-test]')"),false);
  checks.push('Edge GUI: literal Unicode/project/notes, PNG file rejected then valid PNG saved and decoded at 96×40; GET confirms the exact new revision and profile.');
  await concurrent.click(q('save'));
  await concurrent.wait("document.querySelector('[data-profile-save]').disabled && document.querySelector('[data-document-profile]').textContent.includes('La revisión del cliente cambió')",'concurrent stale draft');
  assert.equal(await concurrent.evaluate("document.querySelector('[data-profile-technician]').value"),'A prior draft');
  await concurrent.click(q('reload'));
  await concurrent.wait("document.querySelector('[data-profile-technician]').value==="+JSON.stringify(fields.technician),'read actual profile after conflict');
  assert.deepEqual(await get(concurrent,customer),committed);
  checks.push('A second session preserves its stale draft until an explicit reload; it cannot overwrite the committed revision.');

  if (readerUser) {
    const reader = await session(readerUser);
    await open(reader,customer,false);
    const visible = await reader.evaluate("[...document.querySelectorAll('[data-profile-form] dd')].map(field=>field.textContent)");
    for (const literal of Object.values(fields)) assert.ok(visible.includes(literal));
    assert.equal(await reader.evaluate("!!document.querySelector('[data-profile-save],[data-profile-file],img[data-p06-test]')"),false);
    assert.equal(await reader.evaluate("document.querySelector('[data-profile-logo]').getAttribute('src')"),'data:image/png;base64,'+logo);
    checks.push('Independent read-only session: all three literal fields and the authorised logo visible; upload, save and injected DOM absent.');
  } else checks.push('Read-only browser session was not exercised; no readerUser supplied.');

  // An old customer read is held until the operator opens a different customer.
  await first.click(q('toggle')); first.paused = [];
  await first.send('Fetch.enable',{patterns:[{urlPattern:pausedUrl,requestStage:'Response'}]});
  await first.click(q('toggle'));
  const delayed = await poll(()=>first.paused.shift(),'held customer read');
  await first.click('.ir-all-clients'); await open(first,other);
  try { await first.send('Fetch.continueRequest',{requestId:delayed.requestId}); } catch { /* aborted on unmount */ }
  await first.send('Fetch.disable');
  assert.equal(await first.evaluate("document.querySelector('[data-profile-technician]').value"),otherBefore.profile.technician);
  assert.deepEqual(await get(first,other),otherBefore);
  checks.push('Late GET from A is discarded after navigation to B. B retains its own UUID, fields and revision.');

  await first.click('.ir-all-clients');
  await first.field('.rc-settings select','de');
  await open(first,customer);
  assert.equal(await first.evaluate("document.querySelector('[data-profile-toggle]').textContent"),'Dokumentprofil des Kunden');
  await first.click(q('remove'));
  first.paused = [];
  await first.send('Fetch.enable',{patterns:[{urlPattern:pausedUrl,requestStage:'Response'}]});
  await first.click(q('save'));
  const lost = await poll(()=>first.paused.shift(),'held committed PUT');
  assert.equal(lost.responseStatusCode,200); assert.equal(lost.request.method,'PUT');
  await first.send('Fetch.failRequest',{requestId:lost.requestId,errorReason:'ConnectionClosed'}); await first.send('Fetch.disable');
  await first.wait("!!document.querySelector('[data-profile-message=uncertain]') && !document.querySelector('[data-profile-save]').disabled",'uncertain save');
  assert.equal(await first.evaluate("!!document.querySelector('[data-profile-message=saved]')"),false);
  first.paused = [];
  await first.send('Fetch.enable',{patterns:[{urlPattern:pausedUrl,requestStage:'Request'}]});
  await first.click(q('save'));
  const retried = await poll(()=>first.paused.shift(),'retry');
  const header = (request,name) => Object.entries(request.headers).find(([key])=>key.toLowerCase()===name)?.[1];
  assert.ok(header(lost.request,'idempotency-key'));
  for (const name of ['idempotency-key','if-match']) assert.equal(header(lost.request,name),header(retried.request,name));
  assert.equal(lost.request.postData,retried.request.postData);
  await first.send('Fetch.continueRequest',{requestId:retried.requestId}); await first.send('Fetch.disable');
  await first.wait("!!document.querySelector('[data-profile-message=saved]') && !document.querySelector('[data-profile-logo]')",'confirmed idempotent retry');
  const afterRemoval = await get(first,customer);
  assert.equal(afterRemoval.customerId,customer);
  assert.equal(afterRemoval.revision,before.revision+2);
  assert.equal(afterRemoval.createdAt,committed.createdAt);
  assert.ok(Date.parse(afterRemoval.updatedAt)>=Date.parse(committed.updatedAt));
  assert.deepEqual(afterRemoval.profile,{...fields,logoPngBase64:null});
  await first.click('.ir-all-clients'); await first.field('.rc-settings select','en'); await open(first,customer);
  assert.equal(await first.evaluate("document.querySelector('[data-profile-toggle]').textContent"),'Customer document profile');
  assert.deepEqual(await get(first,other),otherBefore);
  checks.push('German/English GUI labels, logo removed; Edge drops the committed response, exact same request/ETag retries, only one new revision and B stays unchanged.');
});
