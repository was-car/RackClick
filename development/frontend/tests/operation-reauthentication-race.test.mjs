import test from 'node:test';
import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import {RackClickApi} from '../src/api.ts';

// Literal callback + real API generation/actor/CSRF checks; no React mounting.
const source=(await readFile(new URL('../src/OperationDialog.jsx',import.meta.url),'utf8')).replace(/\r\n/g,'\n');
const start=source.indexOf(' async function authenticate()');
const end=source.indexOf('\n }\n',start);
assert.ok(end>start,'inventory reauthentication callback must have a closing brace');
const callback=source.slice(start,end+3);
assert.ok(start>=0&&callback.includes('await api.login'));
const id=n=>'43000000-0000-4000-8000-'+String(n).padStart(12,'0');
function gate(){let release,entered;return{waiting:new Promise(r=>{entered=r}),result:new Promise(r=>{release=r}),enter:()=>entered(),release:value=>release(value)}}
const response=(value,status=200)=>new Response(status===204?null:JSON.stringify(value),{status});
function scenario({first=id(2),next=id(1)}={}){
 const logout=gate(),events=[];let logins=0;
 const identity=()=>({user:{id:logins===1?first:next,houseId:id(9),userName:'Synthetic operator'},csrf:logins===1?'synthetic-first':'synthetic-next',permissions:{systemhausCapabilities:[],customers:[]}});
 const api=new RackClickApi(async path=>{
  events.push(path);
  if(path.endsWith('/auth/login')){logins++;return response({csrf:identity().csrf});}
  if(path.endsWith('/me'))return response(identity());
  if(path.endsWith('/auth/logout')){logout.enter();const value=await logout.result;if(value==='failure')throw new TypeError('Synthetic transport rejection');return response(null,204);}
  assert.fail('No inventory mutation or other request is allowed');
 });
 api.actorId=id(1);api.csrf='synthetic-expired';
 const errors=[],passwords=[],revalidated=[];
 const queryContext={current:{invalidated:false}};
 const environment={api,session:{user:{userName:'Synthetic operator'}},password:'synthetic-password',actorId:id(1),busy:false,
  authorityLoss:'expired',queryContext,queryAlive:{current:true},
  requireCurrent:()=>!queryContext.current.invalidated&&api.actorId===id(1),
  onReauthenticate:async identity=>{
   assert.equal(identity.user.id,id(1));assert.equal(identity.csrf,api.csrf);revalidated.push(identity.user.id);
  },setBusy(){},setPassword:value=>passwords.push(value),setError:value=>{if(value)errors.push(value)}};
 const authenticate=new Function('environment','const {'+Object.keys(environment).join(',')+'}=environment;'+callback+';return authenticate;')(environment);
 return{api,logout,events,errors,passwords,revalidated,authenticate};
}

for(const [label,next] of [['original actor',id(1)],['another actor',id(3)],['rejected actor with renewed CSRF',id(2)]]){
 test('old inventory reauth logout cannot erase a newer login for '+label,async()=>{
  const h=scenario({next}),pending=h.authenticate();await h.logout.waiting;
  await h.api.login('Synthetic operator','synthetic-password');
  assert.equal(h.api.actorId,next);assert.equal(h.api.csrf,'synthetic-next');
  h.logout.release('success');await pending;
  assert.equal(h.api.actorId,next);assert.equal(h.api.csrf,'synthetic-next');
  assert.ok(h.events.every(path=>!path.includes('/commands')));
  assert.deepEqual(h.revalidated,[]);
 });
}
test('failed old inventory logout also preserves a replacement login',async()=>{
 const h=scenario(),pending=h.authenticate();await h.logout.waiting;await h.api.login('Synthetic operator','synthetic-password');h.logout.release('failure');await pending;
 assert.equal(h.api.actorId,id(1));assert.equal(h.api.csrf,'synthetic-next');
});
test('wrong identity without replacement still loses local authority after a failed logout',async()=>{
 const h=scenario(),pending=h.authenticate();await h.logout.waiting;h.logout.release('failure');await pending;
 assert.equal(h.api.actorId,'');assert.equal(h.api.csrf,'');assert.equal(h.errors.at(-1).code,'actor_changed');assert.deepEqual(h.passwords,['']);
});
test('ordinary same-actor inventory reauth clears only the ephemeral password and sends no write',async()=>{
 const h=scenario({first:id(1)});await h.authenticate();assert.equal(h.api.actorId,id(1));assert.equal(h.api.csrf,'synthetic-first');assert.deepEqual(h.errors,[]);assert.deepEqual(h.passwords,['']);assert.equal(h.events.length,2);
 assert.deepEqual(h.revalidated,[id(1)]);
});
