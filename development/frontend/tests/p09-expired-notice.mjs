import assert from 'node:assert/strict';
import {writeFile} from 'node:fs/promises';
import path from 'node:path';

export async function verifyExpiredNoticeSession({tab, username, password, currentIdentity, confirmFactor,
                                                  actor, checks, responses, out}) {
  const customer = await tab.evaluate(`(async()=>{
    const user=await (await fetch('/api/v1/me')).json();
    const house=await fetch('/api/v1/systemhaus');
    const response=await fetch('/api/v1/customers',{method:'POST',
      headers:{'Content-Type':'application/json','If-Match':house.headers.get('etag'),
        'X-RackClick-CSRF':user.csrf,'X-RackClick-Actor':user.user.id,'Idempotency-Key':crypto.randomUUID()},
      body:JSON.stringify({name:'P09 MFA notices'})});
    if(response.status!==201)throw Error('Synthetic customer creation failed');
    return (await (await fetch('/api/v1/customers')).json()).find(x=>x.name==='P09 MFA notices').id;
  })()`);
  assert.match(customer,/^[0-9a-f-]{36}$/);
  const feed = '/api/v1/customers/'+customer+'/changes/details';
  const card = '[data-customer-id="'+customer+'"]';
  const channel = '[data-client-change-channel]';
  const status = () => tab.evaluate('fetch('+JSON.stringify(feed+'?afterRevision=1')+').then(r=>r.status)');
  async function openCustomer() {
    await tab.wait('!!document.querySelector('+JSON.stringify(card)+')','customer listed');
    await tab.click(card);
    await tab.wait('document.querySelector('+JSON.stringify(channel)+')?.dataset.changeCustomer==='+JSON.stringify(customer),'notice channel mounted');
  }
  await tab.send('Page.reload');
  await openCustomer();
  assert.equal(await status(),200);
  await writeFile(path.join(out,'expire-fixture-session.signal'),'ready\n',{flag:'wx'});
  await tab.wait("document.querySelector('[data-client-change-channel]')?.dataset.changeStopped==='true'",
                 'PostgreSQL session expired and change polling stopped');
  assert.match(await tab.evaluate("document.querySelector('[data-change-authority]').textContent"),/session|sesión|Sitzung/i);
  assert.equal(await currentIdentity(),null);
  assert.equal(await status(),401);
  await writeFile(path.join(out,'expired-observed.signal'),'observed\n',{flag:'wx'});
  checks.push('The authenticated change feed returned 200. Its MFA-verified PostgreSQL session then expired, the feed returned 401, and the notice channel stopped.');

  await tab.send('Page.reload');
  await tab.wait("!!document.querySelector('[name=password]')&&!document.querySelector('[name=password]').form.querySelector('button[type=submit]').disabled",'new sign-in');
  await tab.field('[name=username]',username);
  await tab.field('[name=password]',password);
  await tab.evaluate("document.querySelector('[name=password]').form.requestSubmit()");
  await tab.wait("!!document.querySelector('[data-mfa-purpose=verify]')",'challenge before reading customer data');
  assert.equal(await currentIdentity(),null);
  assert.equal(await status(),401);
  assert.equal(await tab.evaluate("document.querySelectorAll('[data-client-change-channel],[data-client-change]').length"),0);
  assert.ok(responses.some(r=>r.path==='/api/v1/auth/login'&&r.status===202));
  await confirmFactor();
  assert.equal(await currentIdentity(),actor);
  await openCustomer();
  assert.equal(await tab.evaluate("document.querySelector('[data-client-change-channel]').dataset.changeStopped"),'false');
  assert.equal(await status(),200);
  checks.push('Password alone produced a second-factor challenge and a 401 for the original customer feed. Completing TOTP restored the same account and access to a fresh notice channel.');
}
