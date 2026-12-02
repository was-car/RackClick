// Current shared-user selector, actual enabled form actions and real server commits.
import assert from 'node:assert/strict';
import {runScenario,CDP,poll} from './browser-client-changes-support.mjs';

await runScenario(async({first,session,browser,origin,fixture:f,checks,shot})=>{
 const nextPassword=process.env.RACKCLICK_NEW_PASSWORD;assert.ok(nextPassword?.length>=16);
 const active=()=>first.evaluate(`fetch('/api/v1/admin/users').then(r=>r.json()).then(s=>s.users.find(u=>u.id===${JSON.stringify(f.target)}).active)`);
 const me=t=>t.evaluate(`fetch('/api/v1/me').then(r=>r.status)`);
 const activate=async(t,selector)=>{await t.wait(`!!document.querySelector(${JSON.stringify(selector)})&&!document.querySelector(${JSON.stringify(selector)}).matches(':disabled')`,'enabled '+selector);await t.click(selector);};
 async function account(name,password){
  if(!password)return session(name);
  const c=await browser.send('Target.createBrowserContext'),t=await browser.send('Target.createTarget',{url:origin,browserContextId:c.browserContextId});
  const remote=new URL(browser.ws.url).origin.replace('ws:','http:');
  const info=await poll(async()=>(await(await fetch(remote+'/json/list')).json()).find(x=>x.id===t.targetId),'independent login');
  const tab=await CDP.open(info.webSocketDebuggerUrl);
  for(const domain of ['Runtime','Network','Page'])await tab.send(domain+'.enable');
  await tab.wait(`!!document.querySelector('[name=username]')`,'login form');await tab.field('select','es');await tab.field('[name=username]',name);await tab.field('[name=password]',password);await tab.evaluate(`document.querySelector('form').requestSubmit()`);await tab.wait(`!!document.querySelector('.ir-nav')`,'new password login');return tab;
 }
 await activate(first,'[data-admin-users]');
 await first.wait(`!!document.querySelector('[name=adminSelectedUser]')&&!document.querySelector('[name=adminSelectedUser]').matches(':disabled')`,'shared account selector');
 await first.field('[name=adminSelectedUser]',f.target);
 await first.wait(`document.querySelector('[data-selected-user-summary]')?.dataset.selectedUserSummary===${JSON.stringify(f.target)}`,'shared selected UUID');
 const old=await session('a02-life-target');
 await first.wait(`!!document.querySelector('[name=stateActive]')&&!document.querySelector('[name=stateActive]').matches(':disabled')`,'state ready');
 await first.field('[name=stateActive]','false');await activate(first,'[data-set-state] button[type=submit]');
 await poll(async()=>!(await active()),'committed inactive');assert.equal(await me(old),401);
 await first.wait(`!!document.querySelector('[data-state-result]')`,'visible state receipt');
 await first.field('[name=stateActive]','true');await activate(first,'[data-set-state] button[type=submit]');
 await poll(active,'committed reactivation');assert.equal(await me(old),401);
 const beforeReset=await session('a02-life-target');assert.equal(await me(beforeReset),200);
 checks.push('Shared selected user UUID drives real activation forms; deactivate revokes the old session, reactivation needs a new session, confirmed state receipt is visible.');
 await first.wait(`!!document.querySelector('[name=resetPassword]')&&!document.querySelector('[name=resetPassword]').matches(':disabled')`,'password form ready');
 await first.field('[name=resetPassword]',nextPassword);await activate(first,'[data-reset-password] button[type=submit]');
 // State commits advanced the shared revision since the password pane loaded.
 // Confirm the visible conflict and preserve the still-valid session; then refresh
 // that pane explicitly, as an operator must, rather than retrying stale intent.
 await first.wait(`!!document.querySelector('#rc-admin-user-password [role=alert]')`,'visible stale-revision conflict');
 assert.equal(await me(beforeReset),200);
 await activate(first,'[data-check-password]');
 await first.wait(`!!document.querySelector('[data-password-result]')`,'old intent checked without replay');
 await activate(first,'[data-cancel-password]');
 await first.wait(`!document.querySelector('[data-pending-password]')`,'old request fenced before a new intent');
 await activate(first,'[data-refresh-password]');
 await first.wait(`!document.querySelector('[name=resetPassword]').matches(':disabled')`,'refreshed password snapshot');
 await first.field('[name=resetPassword]',nextPassword);await activate(first,'[data-reset-password] button[type=submit]');
 await first.wait(`!!document.querySelector('[data-password-result]')&&!document.querySelector('[data-pending-password]')`,'password committed receipt');
 assert.equal(await me(beforeReset),401);
 const current=await account('a02-life-target',nextPassword);assert.equal(await me(current),200);
 checks.push('Actual password form rejects its stale revision with no revocation; check/fence the pending request and refresh before a new intent commits a synthetic password, revokes earlier sessions and permits a new browser login.');
 await activate(first,'[data-query-sessions]');await first.wait(`!!document.querySelector('[name=selectedSession] option[value]:not([value=""])')`,'sessions listed for selected user');
 const value=await first.evaluate(`[...document.querySelector('[name=selectedSession]').options].find(o=>o.value).value`);
 await first.field('[name=selectedSession]',value);await activate(first,'[data-revoke-session]');
 await current.wait(`fetch('/api/v1/me').then(r=>r.status===401)`,'selected session revoked');assert.equal(await me(first),200);
 checks.push('Query and revoke the selected user session by its administrative opaque reference; target loses API access while the administrator remains signed in.');
 await activate(first,'[data-admin-groups]');
 await first.wait(`!!document.querySelector('[name=groupName]')&&!document.querySelector('[name=groupName]').matches(':disabled')`,'group creation ready');
 await first.field('[name=groupName]','A02 GUI-created group');await activate(first,'[data-create-group] button[type=submit]');
 await first.wait(`!!document.querySelector('[data-group-result]')&&!document.querySelector('[data-pending-group]')`,'group created receipt');
 assert.equal(await first.evaluate(`document.querySelector('[name=adminSelectedUser]').value===${JSON.stringify(f.target)}`),true);
 checks.push('Create a group with the real form and server receipt, retaining the shared selected user; account creation was independently checked by the current navigation scenario.');
 await activate(first,'[data-audit-navigation]');await first.wait(`!!document.querySelector('[data-audit-result]')&&document.querySelector('[data-admin-audit]').getAttribute('aria-busy')==='false'`,'audit ready');
 assert.equal(await first.evaluate(`document.body.innerText.includes(${JSON.stringify(nextPassword)})`),false);
 await activate(first,'[data-open-audit-detail]');await first.wait(`!!document.querySelector('[data-detail-result]')`,'audit detail');
 assert.equal(await first.evaluate(`document.querySelector('[data-detail-result]').innerText.includes(${JSON.stringify(nextPassword)})`),false);
 await shot(first,'a02-administrative-audit.png');
 checks.push('Real audit and event detail open after state/password/session/group changes, retain the administrative context and omit the synthetic password.');
});
