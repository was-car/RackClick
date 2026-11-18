import test from 'node:test';
import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import {RackClickApi,ApiError} from '../src/api.ts';
import {rc9CatalogVersion as catalogVersion,rc9CatalogSha256 as catalogSha256} from '../src/inventory-catalog.ts';
import {readCatalogFavorites,prepareFavorite,setCatalogFavorite,catalogFavoriteStatus,cancelCatalogFavorite} from '../src/catalog-favorites.ts';
import {readPrivateTemplates,preparePrivateTemplate,mutatePrivateTemplate,privateTemplateStatus,cancelPrivateTemplate} from '../src/private-templates.ts';
import {readSharedTemplates,prepareSharedTemplate,mutateSharedTemplate,sharedTemplateStatus,cancelSharedTemplate} from '../src/shared-templates.ts';
import {prepareConfiguration,createConfiguration,configurationStatus,cancelConfiguration} from '../src/private-template-configurations.ts';

// Actual hook source and adapters execute. React slots/effect cleanup, the durable
// journal boundary and login completion are controlled seams, as in the existing
// catalog tests. This does not mount React, exercise IndexedDB, or run MFA/HTTP.
// Removing a post-await scope guard must permit a stale POST, session cleanup,
// setter or callback and fail these behavioral assertions.
const id=n=>'00000000-0000-4000-8000-'+String(n).padStart(12,'0');
const actor=id(1),customer=id(2),otherCustomer=id(3),otherActor=id(4);
const definition={kind:'rackEquipment',sizeU:1,poeBudget:null,icon:'▦',color:'#123456',visualFamily:'panel',portGroups:[]};
const deferred=()=>{let resolve;const promise=new Promise(r=>{resolve=r});return {promise,resolve}};
const flush=async()=>{for(let i=0;i<24;i++)await Promise.resolve()};
async function until(predicate){const deadline=Date.now()+3000;while(!predicate()&&Date.now()<deadline)await new Promise(resolve=>setTimeout(resolve,1));assert.ok(predicate(),'Expected controlled async boundary was not reached')}
const families=[
 {name:'favorites',file:'InventoryCatalogFavorites.jsx',hook:'useCatalogFavorites',end:'InventoryCatalogFavorites',journal:'favoriteJournal',
  list:c=>({kind:'catalogFavorites',customerId:c,ownerId:actor,revision:7,catalogVersion,catalogSha256,presetKeys:[]}),etag:'favorites',start:s=>s.toggle('pdu')},
 {name:'private',file:'InventoryPrivateTemplates.jsx',hook:'usePrivateTemplates',end:'PrivateTemplatePreview',journal:'privateTemplateJournal',
  list:c=>({kind:'privateTemplates',customerId:c,ownerId:actor,revision:7,templates:[]}),etag:'templates',start:s=>s.mutate({type:'capture',deviceId:id(5),name:'Original Ω',sourceRevision:11})},
 {name:'shared',file:'InventorySharedTemplates.jsx',hook:'useSharedTemplates',end:'InventorySharedTemplates',journal:'sharedTemplateJournal',
  list:c=>({kind:'sharedTemplates',customerId:c,revision:7,templates:[]}),etag:'shared-templates',start:s=>s.mutate({type:'publish',privateTemplateId:id(5),name:'Original Ω',definitionVersion:1,definitionSha256:'a'.repeat(64)})},
 {name:'configuration',file:'InventoryPrivateTemplateEditor.jsx',hook:'useConfigurationRequests',end:'ConfigurationRecovery',journal:'configurationJournal',
  list:c=>({kind:'privateTemplates',customerId:c,ownerId:actor,revision:7,templates:[]}),etag:'templates',start:s=>s.save('Original Ω',definition)},
];

async function harness(family){
 const source=await readFile(new URL('../src/'+family.file,import.meta.url),'utf8');
 const body=source.slice(source.indexOf('export function '+family.hook+'('),source.indexOf('\nexport function '+family.end+'(')).replace('export function','function');
 const slots=[],effects=[],stateWrites=[],notifications=[],saved=[],requests=[],journalCalls=[],records=new Map();
 const write=deferred(),login=deferred();let cursor=0,readGate=null,blockRead=false,postGate=null,logoutGate=null,nextGetGate=null;
 const useState=initial=>{const i=cursor++;if(!(i in slots))slots[i]=initial;return[slots[i],v=>{stateWrites.push(i);slots[i]=typeof v==='function'?v(slots[i]):v}]};
 const useRef=initial=>{const i=cursor++;return slots[i]??=({current:initial})};
 const useEffect=(callback,deps)=>{const i=cursor++,old=slots[i];if(!old||deps.some((v,j)=>v!==old.deps[j]))effects.push(()=>{old?.cleanup?.();slots[i]={deps,cleanup:callback()}})};
 const journal=async(action,owner,draft)=>{
  journalCalls.push({action,owner,draft});
  if(action==='read'){if(blockRead){blockRead=false;readGate=deferred();return readGate.promise}return records.get(owner)??null}
  if(action==='write'){await write.promise;assert.equal(records.has(owner),false);records.set(owner,structuredClone(draft));return}
  assert.equal(action,'remove');assert.deepEqual(records.get(owner),draft);records.delete(owner);
 };
 function makeApi(){const api=Object.assign(new RackClickApi(async(path,init)=>{
  requests.push({path,method:init.method??'GET',body:init.body,headers:init.headers});
  if(init.method==='POST'){if(postGate)return postGate.promise;throw new Error('controlled response loss')}
  if(nextGetGate){const gate=nextGetGate;nextGetGate=null;return gate.promise}
  const context=path.match(/\/customers\/([^/]+)\//)?.[1];assert.ok(context,'Expected a catalog route');
  return new Response(JSON.stringify(family.list(context)),{headers:{'Content-Type':'application/json',ETag:'"'+family.etag+'-7"'}});
 }),{actorId:actor,csrf:'synthetic-current'});
  api.login=()=>login.promise;api.logout=async()=>{requests.push({path:'/auth/logout',method:'POST'});if(logoutGate)await logoutGate.promise};return api;
 }
 const api=makeApi();
 const env={useState,useRef,useEffect,ApiError,readCatalogFavorites,prepareFavorite,setCatalogFavorite,catalogFavoriteStatus,cancelCatalogFavorite,
  readPrivateTemplates,preparePrivateTemplate,mutatePrivateTemplate,privateTemplateStatus,cancelPrivateTemplate,
  readSharedTemplates,prepareSharedTemplate,mutateSharedTemplate,sharedTemplateStatus,cancelSharedTemplate,
  prepareConfiguration,createConfiguration,configurationStatus,cancelConfiguration,[family.journal]:journal};
 const hook=new Function(...Object.keys(env),body+';return '+family.hook)(...Object.values(env));
 const initial={api,actorId:actor,customerId:customer,userName:'Synthetic',onPendingChange:d=>notifications.push(d),onSaved:()=>saved.push(true)};
 let props=initial;
 function render(next=props){props=next;cursor=0;const result=hook(props);while(effects.length)effects.shift()();return result}
 function unmount(){for(const slot of slots)slot?.cleanup?.()}
 render();await flush();assert.equal(render().ready,true);
 return {api,initial,render,unmount,makeApi,write,login,records,journalCalls,requests,stateWrites,notifications,saved,
  deferRead(){blockRead=true},get readGate(){return readGate},deferPost(){return postGate=deferred()},deferLogout(){return logoutGate=deferred()},deferGet(){return nextGetGate=deferred()}};
}

async function leave(h,mode){
 if(mode==='unmount')h.unmount();
 else if(mode==='api')h.render({...h.initial,api:h.makeApi()});
 else {h.render({...h.initial,customerId:otherCustomer});await flush();if(mode==='A-B-A')h.render(h.initial)}
 await flush();
}
const observable=h=>({requests:h.requests.length,writes:h.stateWrites.length,notifications:h.notifications.length,saved:h.saved.length});
function committed(family,d){
 const value=family.name==='favorites'?{kind:'catalogFavorites',ownerId:actor,revision:8,requestId:d.requestId,operationId:id(8),result:{presetKey:d.presetKey,favorite:d.favorite,changed:true,catalogVersion:d.catalogVersion,catalogSha256:d.catalogSha256}}:
  {kind:family.name==='shared'?'sharedTemplates':'privateTemplates',customerId:customer,[family.name==='shared'?'actorId':'ownerId']:actor,revision:8,requestId:d.requestId,operationId:id(8),result:{type:family.name==='configuration'?'create':JSON.parse(d.body).type,templateId:id(6),name:'Original Ω',active:true,changed:true,definitionVersion:1,definitionSha256:'b'.repeat(64)}};
 if(family.name==='shared')value.result.definitionSha256='a'.repeat(64);
 return new Response(JSON.stringify(value),{headers:{'Content-Type':'application/json',ETag:'"'+family.etag+'-8"'}});
}

for(const family of families){
 for(const mode of ['unmount','customer','A-B-A','api'])test(`${family.name}: durable write delayed past ${mode} preserves original and never sends`,async()=>{
  const h=await harness(family),work=family.start(h.render());
  await until(()=>h.journalCalls.some(x=>x.action==='write'));
  const original=structuredClone(h.journalCalls.find(x=>x.action==='write').draft);
  assert.equal(h.requests.some(x=>x.method==='POST'),false);
  await leave(h,mode);const before=observable(h);
  h.write.resolve();await work;await flush();
  assert.equal(h.requests.some(x=>x.method==='POST'),false,'Stale view must not POST after journal durability');
  assert.deepEqual(h.records.get(actor),original,'Durable intent retains exact original request/body/revision');
  assert.equal(h.journalCalls.some(x=>x.action==='remove'),false);
  assert.deepEqual(observable(h),before,'Old completion must not set state, refresh or notify another view');
  if(mode==='A-B-A'){await h.render().reload();await flush();assert.deepEqual(h.render().pending,original);assert.equal(h.requests.some(x=>x.method==='POST'),false)}
  h.unmount();
 });

 test(`${family.name}: live delayed write sends exact original once and preserves uncertain intent`,async()=>{
  const h=await harness(family),work=family.start(h.render());await until(()=>h.journalCalls.some(x=>x.action==='write'));
  const original=structuredClone(h.journalCalls.find(x=>x.action==='write').draft);h.write.resolve();await work;await flush();
  const posts=h.requests.filter(x=>x.method==='POST');assert.equal(posts.length,1);assert.equal(posts[0].headers['Idempotency-Key'],original.requestId);
  assert.equal(posts[0].headers['If-Match'],'"'+family.etag+'-7"');
  if(family.name==='favorites')assert.deepEqual(JSON.parse(posts[0].body),{presetKey:'pdu',favorite:true,catalogVersion,catalogSha256});
  else if(family.name==='configuration'){assert.deepEqual(JSON.parse(posts[0].body),{type:'create',name:'Original Ω',definitionVersion:1,definition});assert.equal('body' in original,false);assert.equal(JSON.stringify(original).includes('portGroups'),false)}
  else assert.equal(posts[0].body,original.body);
  assert.deepEqual(h.records.get(actor),original);assert.deepEqual(h.render().pending,original);assert.equal(h.render().error.uncertain,true);h.unmount();
 });

 for(const mode of ['unmount','customer','A-B-A','api'])test(`${family.name}: committed response delayed past ${mode} retains intent for explicit reconciliation`,async()=>{
  const h=await harness(family),post=h.deferPost(),work=family.start(h.render());await until(()=>h.journalCalls.some(x=>x.action==='write'));h.write.resolve();
  await until(()=>h.requests.some(x=>x.method==='POST'));const original=structuredClone(h.records.get(actor));await leave(h,mode);const before=observable(h);
  post.resolve(committed(family,original));await work;await flush();assert.deepEqual(h.records.get(actor),original,'Stale completion must preserve original durable intent');
  assert.deepEqual(observable(h),before,'Stale receipt must not refresh, set state or notify another view');h.unmount();
 });

 test(`${family.name}: live committed receipt refreshes and clears only its original intent`,async()=>{
  const h=await harness(family),post=h.deferPost(),work=family.start(h.render());await until(()=>h.journalCalls.some(x=>x.action==='write'));h.write.resolve();
  await until(()=>h.requests.some(x=>x.method==='POST'));const original=structuredClone(h.records.get(actor));post.resolve(committed(family,original));await work;await flush();
  assert.equal(h.render().error,null);assert.equal(h.render().notice,'saved');assert.equal(h.render().pending,null);assert.equal(h.records.has(actor),false);
  assert.deepEqual(h.journalCalls.find(x=>x.action==='remove').draft,original);h.unmount();
 });

 if(family.name!=='configuration')for(const mode of ['unmount','customer','A-B-A','api'])test(`${family.name}: conflict delayed past ${mode} preserves intent without stale cleanup`,async()=>{
  const h=await harness(family),post=h.deferPost(),work=family.start(h.render());await until(()=>h.journalCalls.some(x=>x.action==='write'));h.write.resolve();
  await until(()=>h.requests.some(x=>x.method==='POST'));const original=structuredClone(h.records.get(actor));await leave(h,mode);const before=observable(h);
  post.resolve(new Response(JSON.stringify({error:'revision_conflict'}),{status:412,headers:{'Content-Type':'application/json'}}));await work;await flush();
  assert.deepEqual(h.records.get(actor),original,'Another view must reconcile the original conflict explicitly');assert.deepEqual(observable(h),before);h.unmount();
 });

 for(const mode of ['unmount','customer','A-B-A','api'])test(`${family.name}: receipt refresh delayed past ${mode} cannot call onSaved or remove original`,async()=>{
  const h=await harness(family),post=h.deferPost(),work=family.start(h.render());await until(()=>h.journalCalls.some(x=>x.action==='write'));h.write.resolve();
  await until(()=>h.requests.some(x=>x.method==='POST'));const original=structuredClone(h.records.get(actor)),get=h.deferGet(),beforeGet=h.requests.length;
  post.resolve(committed(family,original));await until(()=>h.requests.length>beforeGet);await leave(h,mode);const before=observable(h);
  get.resolve(new Response(JSON.stringify(family.list(customer)),{headers:{'Content-Type':'application/json',ETag:'"'+family.etag+'-7"'}}));await work;await flush();
  assert.deepEqual(h.records.get(actor),original);assert.deepEqual(observable(h),before,'Stale refresh must not call parent onSaved');h.unmount();
 });

 for(const mode of ['unmount','customer','A-B-A','api'])test(`${family.name}: late foreign login after ${mode} cannot log out or clear the completed session`,async()=>{
  const h=await harness(family),work=h.render().authenticate('ephemeral-only');await flush();await leave(h,mode);
  h.api.actorId=otherActor;h.api.csrf='synthetic-new-session';const before=observable(h);
  h.login.resolve({user:{id:otherActor,houseId:id(9),userName:'Other synthetic'},csrf:h.api.csrf,permissions:{systemhausCapabilities:[],customers:[]}});
  await work;await flush();
  assert.equal(h.requests.some(x=>x.path==='/auth/logout'),false,'Stale callback must not log out another identity');
  assert.equal(h.api.actorId,otherActor);assert.equal(h.api.csrf,'synthetic-new-session');assert.deepEqual(observable(h),before);h.unmount();
 });

 for(const mode of ['unmount','customer','A-B-A','api','session','session-same-actor'])test(`${family.name}: logout awaited past ${mode} cannot clear a newer session`,async()=>{
  const h=await harness(family),logout=h.deferLogout(),work=h.render().authenticate('ephemeral-only');h.api.actorId=otherActor;
  h.login.resolve({user:{id:otherActor,houseId:id(9),userName:'Other synthetic'},csrf:'synthetic-foreign',permissions:{systemhausCapabilities:[],customers:[]}});
  await until(()=>h.requests.some(x=>x.path==='/auth/logout'));const sameView=mode.startsWith('session');if(!sameView)await leave(h,mode);const nextActor=mode==='session-same-actor'?otherActor:id(10);h.api.actorId=nextActor;h.api.csrf='synthetic-after-logout';const before=observable(h);
  logout.resolve();await work;await flush();assert.equal(h.api.actorId,nextActor);assert.equal(h.api.csrf,'synthetic-after-logout');
  if(sameView){const after=observable(h);assert.deepEqual({...after,writes:before.writes},before);assert.equal(h.render().error,null);assert.equal(h.render().busy,false)} // Own task may unlock its unchanged view, but cannot report actor_changed or clean the newer session.
  else assert.deepEqual(observable(h),before);h.unmount();
 });

 for(const mode of ['unmount','customer','A-B-A','api'])test(`${family.name}: reauthentication journal read delayed past ${mode} cannot update or refresh another view`,async()=>{
  const h=await harness(family);h.deferRead();const work=h.render().authenticate('ephemeral-only');
  h.login.resolve({user:{id:actor,houseId:id(9),userName:'Synthetic'},csrf:h.api.csrf,permissions:{systemhausCapabilities:[],customers:[]}});
  await until(()=>!!h.readGate);await leave(h,mode);const before=observable(h);
  // A complete compact request with the actual production builder; no blueprint journal.
  const aggregate=family.list(customer);const draft=family.name==='favorites'?prepareFavorite(actor,aggregate,'pdu',true):family.name==='shared'?prepareSharedTemplate(actor,aggregate,{type:'deactivate',templateId:id(5)}):family.name==='private'?preparePrivateTemplate(actor,aggregate,{type:'deactivate',templateId:id(5)}):(await prepareConfiguration(actor,aggregate,'Original Ω',definition)).draft;
  h.readGate.resolve(draft);await work;await flush();
  assert.deepEqual(observable(h),before,'A stale journal read must not call setters, refresh or callbacks');h.unmount();
 });
}
