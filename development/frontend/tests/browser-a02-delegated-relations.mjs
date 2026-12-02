// Delegated A02-86 only. Existing native Edge harness, new isolated SQL fixture.
import assert from 'node:assert/strict';
import {writeFile} from 'node:fs/promises';
import path from 'node:path';
import {runScenario} from './browser-client-changes-support.mjs';

await runScenario(async ({first,fixture,out,checks,shot}) => {
 const ids=fixture.ids, pointerEvents=[],selections=[],links=[],writes=[];
 first.ws.addEventListener('message',event=>{
  const message=JSON.parse(event.data);
  if(message.method==='Network.requestWillBeSent'&&message.params.request.method!=='GET')writes.push({method:message.params.request.method,path:new URL(message.params.request.url).pathname});
 });
 await first.evaluate(`(()=>{window.__a02NativeClicks=[];document.addEventListener('click',event=>{const target=event.target.closest('button,select');if(target)window.__a02NativeClicks.push({trusted:event.isTrusted,tag:target.tagName,name:target.name||'',openCustomer:target.getAttribute('data-relation-open-customer'),openUser:target.getAttribute('data-relation-open-user')})},true);return true})()`);

 async function key(key,code,number){
  for(const type of ['keyDown','keyUp'])await first.send('Input.dispatchKeyEvent',{type,key,code,windowsVirtualKeyCode:number});
 }
 async function pointer(selector){
  await first.wait(`!!document.querySelector(${JSON.stringify(selector)})&&!document.querySelector(${JSON.stringify(selector)}).matches(':disabled')`,'enabled pointer '+selector);
  await first.evaluate(`document.querySelector(${JSON.stringify(selector)}).scrollIntoView({block:'center',inline:'center',behavior:'instant'})`);
  const bounds=await first.evaluate(`(()=>{const e=document.querySelector(${JSON.stringify(selector)}),r=e.getBoundingClientRect(),s=getComputedStyle(e),x=r.left+r.width/2,y=r.top+r.height/2,hit=document.elementFromPoint(x,y);return{x,y,width:r.width,height:r.height,visible:r.width>0&&r.height>0&&x>0&&y>0&&x<innerWidth&&y<innerHeight&&s.visibility==='visible'&&s.display!=='none',hit:hit===e||e.contains(hit)}})()`);
  assert.ok(bounds.visible&&bounds.hit,'visible unobscured pointer target '+selector);
  const before=await first.evaluate('window.__a02NativeClicks.length');
  await first.send('Input.dispatchMouseEvent',{type:'mouseMoved',x:bounds.x,y:bounds.y});
  for(const type of ['mousePressed','mouseReleased'])await first.send('Input.dispatchMouseEvent',{type,x:bounds.x,y:bounds.y,button:'left',clickCount:1});
  const event=await first.wait(`window.__a02NativeClicks.length>${before}&&window.__a02NativeClicks.at(-1)`,'trusted native click');
  assert.equal(event.trusted,true);pointerEvents.push({selector,bounds,event});
  return event;
 }
 async function select(selector,value,label){
  const index=await first.evaluate(`(()=>{const e=document.querySelector(${JSON.stringify(selector)});return [...e.options].findIndex(x=>x.value===${JSON.stringify(value)})})()`);
  assert.ok(index>=0,'option UUID exists '+label);
  await pointer(selector);await key('Escape','Escape',27);await key('Home','Home',36);
  for(let n=0;n<index;n++)await key('ArrowDown','ArrowDown',40);
  await first.wait(`document.querySelector(${JSON.stringify(selector)}).value===${JSON.stringify(value)}`,'native selected '+label);
  const state=await first.evaluate(`(()=>{const e=document.querySelector(${JSON.stringify(selector)});return{value:e.value,label:e.selectedOptions[0]?.textContent,focused:document.activeElement===e,focusName:document.activeElement.name,kind:document.querySelector('[name=relationGroupType]')?.value,groupId:document.querySelector('[name=relationGroupId]')?.value,detailId:document.querySelector('[data-relation-group]')?.dataset.relationGroup||null,status:document.querySelector('[data-relation-selection-status]')?.textContent}})()`);
  assert.equal(state.focused,true,'native selector retains focus '+label);selections.push({label,selector,...state});
  return state;
 }
 async function navigation(id,target){
  await pointer('[data-admin-section-link="'+id+'"]');
  await first.wait(`document.activeElement.id==='rc-admin-${id}'`,'section focus '+id);
  if(target)assert.equal(await first.evaluate(`document.querySelector('#rc-admin-${id} [data-admin-selection-target]').dataset.adminSelectionTarget`),target);
 }
 async function relation(kind,id,label){
  await first.wait(`document.querySelector('[name=relationGroupType]').value===${JSON.stringify(kind)}&&document.querySelector('[name=relationGroupId]').value===${JSON.stringify(id)}&&!!document.querySelector('[data-relation-group="${id}"]')`,'relation destination '+label);
  const state=await first.evaluate(`(()=>{const r=document.querySelector('[data-relation-group]');return{kind:document.querySelector('[name=relationGroupType]').value,groupId:r.dataset.relationGroup,focusName:document.activeElement.name,focusedGroupSelector:document.activeElement===document.querySelector('[name=relationGroupId]'),status:document.querySelector('[data-relation-selection-status]').textContent,text:r.textContent,sources:[...r.querySelectorAll('[data-relation-source]')].map(e=>e.dataset.relationSource),grantIds:[...r.querySelectorAll('[data-relation-grant]')].map(e=>e.dataset.relationGrant)}})()`);
  assert.equal(state.kind,kind);assert.equal(state.groupId,id);assert.ok(state.status.includes(id));return state;
 }
 async function follow(kind,id,from){
  const selector='[data-relation-open-'+(kind==='customer'?'customer':'user')+'="'+id+'"]';
  const event=await pointer(selector);const state=await relation(kind,id,'linked '+id);
  assert.equal(state.focusedGroupSelector,true,'link transfers focus to actual destination selector');
  assert.equal(event[kind==='customer'?'openCustomer':'openUser'],id);
  links.push({from,selector,destinationUuid:id,kind,focusName:state.focusName,focusedGroupSelector:state.focusedGroupSelector,trustedPointerClick:event.trusted});return state;
 }

 await pointer('[data-admin-users]');
 await first.wait(`!!document.querySelector('[data-admin-groups]')`,'users administration');
 await pointer('[data-admin-groups]');
 await first.wait(`!!document.querySelector('[name=relationGroupId]')&&!document.querySelector('[name=relationGroupId]').matches(':disabled')`,'current group snapshot');
 await first.wait(`!!document.querySelector('[name=adminSelectedUser]')&&!document.querySelector('[name=adminSelectedUser]').matches(':disabled')`,'shared selected user ready');
 await select('[name=adminSelectedUser]',ids.person,'user UUID');
 await navigation('user-memberships',ids.person);
 const memberships=await first.evaluate(`(()=>{const root=document.querySelector('[data-selected-user-groups="${ids.person}"]');return{names:[...root.querySelectorAll('li')].map(x=>x.textContent),target:document.querySelector('#rc-admin-user-memberships [data-admin-selection-target]').dataset.adminSelectionTarget,options:[...document.querySelector('[name=memberGroup]').options].filter(x=>[${JSON.stringify(ids.u1)},${JSON.stringify(ids.u2)}].includes(x.value)).map(x=>({id:x.value,label:x.textContent}))}})()`);
 assert.deepEqual(memberships.names,['Técnicos <img> 東京','Técnicos <img> 東京']);
 assert.deepEqual(memberships.options.map(x=>x.id).sort(),[ids.u1,ids.u2].sort());
 await select('[name=memberGroup]',ids.u1,'membership group u1');
 assert.equal(await first.evaluate(`document.querySelector('[name=memberUser]').value`),ids.person);
 assert.equal(await first.evaluate(`document.querySelector('[name=memberUser]').disabled`),true);
 await shot(first,'01-user-memberships.png');
 await pointer('[data-discard-member]');
 checks.push('Selected user UUID → User memberships: both homonymous user groups remain distinct options; shared target is the selected user, no assignment submitted.');

 await navigation('effective-permissions',ids.person);
 await pointer('[data-query-effective]');
 await first.wait(`!!document.querySelector('[data-effective-result]')`,'effective permissions returned');
 const effective=await first.evaluate(`(()=>{const root=document.querySelector('[data-effective-result]');return{target:document.querySelector('[name=effectiveUser]').value,text:root.textContent,global:[...root.querySelectorAll('[data-effective-global] li')].map(x=>x.textContent),sources:[...root.querySelectorAll('[data-effective-sources] li')].map(x=>x.textContent),customers:[...root.querySelectorAll('[data-effective-customer]')].map(x=>x.dataset.effectiveCustomer)}})()`);
 assert.equal(effective.target,ids.person);assert.deepEqual(effective.customers,[ids.c1]);
 assert.deepEqual(effective.global,['Leer Systemhaus']);assert.equal(effective.sources.length,4);
 for(const id of [ids.u1,ids.u2,ids.cg1,ids.c1])assert.ok(effective.text.includes(id));
 assert.ok(!effective.sources.some(text=>text.includes(ids.cg2)),'no customer-group inheritance');
 await first.evaluate(`document.querySelector('[data-effective-result]').scrollIntoView({block:'start',behavior:'instant'})`);
 await shot(first,'02-effective-sources.png');
 checks.push('Same selected user → Effective permissions: actual query shows four explicit source grants, two user-group UUIDs, one customer and global read without global administration; no cg2 inheritance.');

 await select('[name=relationGroupType]','user','user group type');
 assert.equal(await first.evaluate(`document.querySelector('[name=relationGroupId]').value`),'');
 await select('[name=relationGroupId]',ids.u1,'homonymous user group u1');
 let state=await relation('user',ids.u1,'u1 members/grants');
 assert.ok(state.text.includes(ids.person));assert.ok(state.text.includes(ids.cg1));assert.ok(state.text.includes(ids.c1));
 assert.ok(state.grantIds.includes(ids.globalGrant)&&state.grantIds.includes(ids.directGrant));
 await first.evaluate(`document.querySelector('[data-relation-group]').scrollIntoView({block:'center',behavior:'instant'})`);
 await shot(first,'03-user-group-u1-grants.png');
 state=await follow('customer',ids.cg1,ids.u1);
 assert.deepEqual(state.sources.sort(),[ids.u1,ids.u2].sort());assert.ok(state.text.includes(ids.c1));
 assert.ok(!state.grantIds.includes(ids.directGrant)&&!state.grantIds.includes(ids.globalGrant));
 await first.evaluate(`document.querySelector('[data-relation-group]').scrollIntoView({block:'center',behavior:'instant'})`);
 await shot(first,'04-customer-group-two-sources.png');
 state=await follow('user',ids.u2,ids.cg1);assert.ok(state.text.includes(ids.person));assert.equal(state.grantIds.length,1);
 await first.evaluate(`document.querySelector('[data-relation-group]').scrollIntoView({block:'center',behavior:'instant'})`);
 await shot(first,'05-user-group-u2.png');
 await follow('customer',ids.cg1,ids.u2);
 await follow('user',ids.u1,ids.cg1);
 checks.push('Four trusted native pointer link clicks traverse u1→cg1→u2→cg1→u1; every destination UUID/type and focus on relationGroupId are asserted. Both homonymous groups retain their own members/grants.');

 await select('[name=relationGroupType]','customer','change type clears former UUID');
 assert.equal(await first.evaluate(`document.querySelector('[name=relationGroupId]').value`),'');
 assert.equal(await first.evaluate(`!!document.querySelector('[data-relation-group]')`),false);
 await select('[name=relationGroupId]',ids.cg2,'homonymous customer group cg2');
 state=await relation('customer',ids.cg2,'cg2 without inherited grants');
 assert.ok(state.text.includes(ids.c1));assert.deepEqual(state.sources,[]);assert.deepEqual(state.grantIds,[]);
 await first.evaluate(`document.querySelector('[data-relation-group]').scrollIntoView({block:'center',behavior:'instant'})`);
 await shot(first,'06-customer-group-no-inheritance.png');
 await select('[name=relationGroupId]',ids.cg1,'homonymous customer group cg1');
 state=await relation('customer',ids.cg1,'cg1 explicit two sources');assert.deepEqual(state.sources.sort(),[ids.u1,ids.u2].sort());
 assert.equal(await first.evaluate(`document.querySelectorAll('[data-admin-group-relations] img,[data-admin-group-relations] script,[data-effective-result] img,[data-effective-result] script').length`),0);
 assert.equal(await first.evaluate(`document.querySelector('[name=adminSelectedUser]').value`),ids.person);
 assert.equal(writes.filter(row=>row.path.startsWith('/api/v1/admin/')).length,0);
 checks.push('Two homonymous customer groups share the same literal client UUID; cg2 has zero source/grant entries, cg1 has exactly two. Type changes clear selection; literal markup never creates DOM elements; zero administrative writes.');
 await writeFile(path.join(out,'delegated-route.json'),JSON.stringify({result:'PASS',scope:'A02-86',executedBy:'Codex delegated by Wascar',manualWascarAcceptance:false,inputMethods:{links:'CDP Input.dispatchMouseEvent with visible bounds and hit-test; trusted browser click',selectors:'CDP Input.dispatchKeyEvent Home/ArrowDown after native pointer focus',loginSetup:'Existing harness DOM field setters and form submission; not claimed as native mouse input'},pointerCount:pointerEvents.length,linkCount:links.length,selectionCount:selections.length,pointerEvents,selections,links,memberships,effective,fixtureIds:ids,writes,limits:['One independent synthetic PostgreSQL cluster and isolated Edge context; no AD or implicit inheritance.','No previous QA/VM/D or Wascar personal results accessed.','This is delegated Codex execution, not manualWascarAcceptance.']},null,2)+'\n');
});
