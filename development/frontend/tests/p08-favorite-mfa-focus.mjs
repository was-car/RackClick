import assert from 'node:assert/strict';

// Use the original test actor, TOTP enrollment and live PostgreSQL of MfaBrowserGuiTests.
// Browser request bodies, login material and session identifiers are never written to evidence.
export async function verifyFavoriteThroughMfa({tab,password,currentIdentity,logoutCookie,confirmFactor,
  loseBeforeCommit,postCount,actor,checks}) {
  const customer=await tab.evaluate(`(async()=>{
    const user=await(await fetch('/api/v1/me')).json();
    const house=await fetch('/api/v1/systemhaus');
    const result=await fetch('/api/v1/customers',{method:'POST',
      headers:{'Content-Type':'application/json','If-Match':house.headers.get('etag'),
        'X-RackClick-CSRF':user.csrf,'X-RackClick-Actor':user.user.id,'Idempotency-Key':crypto.randomUUID()},
      body:JSON.stringify({name:'P08 MFA customer'})});
    if(result.status!==201)throw Error('Synthetic customer creation failed');
    return (await(await fetch('/api/v1/customers')).json()).find(x=>x.name==='P08 MFA customer').id;
  })()`);
  assert.match(customer,/^[0-9a-f-]{36}$/);
  const route='/api/v1/customers/'+customer+'/catalog/favorites';
  const openCustomer='[data-customer-id="'+customer+'"]';
  await tab.send('Page.reload');
  await tab.wait('!!document.querySelector('+JSON.stringify(openCustomer)+')','synthetic customer restored');
  await tab.click(openCustomer);
  await tab.wait("document.querySelector('[data-open-catalog]')?.disabled===false",'catalog ready');
  await tab.click('[data-open-catalog]');
  await tab.wait("!!document.querySelector('[name=catalogKey] option[value=pdu]')",'base list');
  await tab.field('[name=catalogKey]','pdu');
  await tab.wait("document.querySelector('[data-favorite-toggle]')?.disabled===false",'favorite ready');
  await loseBeforeCommit(route,()=>tab.click('[data-favorite-toggle]'));
  await tab.wait("!!document.querySelector('[data-favorites-pending]')&&!document.querySelector('[data-favorites-query]').disabled",'favorite remains pending');
  const before=postCount(route);
  assert.equal(before,1);
  const pendingId=await tab.evaluate("document.querySelector('[data-favorites-pending]').textContent.match(/[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}/i)?.[0]");
  assert.ok(pendingId,'original favorite request ID is visible');
  assert.equal(await tab.evaluate("document.querySelector('[data-favorite-toggle]').getAttribute('aria-pressed')"),'false');
  await logoutCookie();
  await tab.click('[data-favorites-query]');
  await tab.wait("!!document.querySelector('[data-favorites-password]')",'favorite asks for reauthentication');
  await tab.field('[data-favorites-password]',password);
  await tab.evaluate("document.querySelector('[data-favorites-password]').parentElement.parentElement.querySelector('button').click()");
  await tab.wait("!!document.querySelector('[data-mfa-purpose=verify]')",'favorite waits for MFA');
  assert.equal(await currentIdentity(),null);
  assert.equal(postCount(route),before);
  await confirmFactor();
  await tab.wait("!!document.querySelector('[data-favorites-pending]')&&!document.querySelector('[data-favorites-query]').disabled&&!document.querySelector('[data-favorites-password]')",'original favorite recovered');
  assert.equal(await currentIdentity(),actor);
  assert.equal(postCount(route),before);
  await tab.click('[data-favorites-query]');
  await tab.wait("!!document.querySelector('[data-favorites-notice=notRecorded]')",'favorite absent after failed send');
  assert.equal(postCount(route),before);
  await tab.click('[data-favorites-retry]');
  await tab.wait("!!document.querySelector('[data-favorites-notice=saved]')&&!document.querySelector('[data-favorites-pending]')",'explicit retry commits favorite');
  assert.equal(postCount(route),before+1);
  const stored=await tab.evaluate('fetch('+JSON.stringify(route)+').then(r=>r.json()).then(data=>data.presetKeys)');
  assert.deepEqual(stored,['pdu']);
  const receipt=await tab.evaluate('fetch('+JSON.stringify(route+'/operations/'+pendingId)+').then(r=>r.json()).then(data=>data.state)');
  assert.equal(receipt,'committed','the server committed the original request');
  checks.push('Catalog favorite: unsent operation stayed pending across session expiry, 202 MFA challenge and same-actor reauthentication. Status was notRecorded; only explicit retry saved PDU, once.');
}
