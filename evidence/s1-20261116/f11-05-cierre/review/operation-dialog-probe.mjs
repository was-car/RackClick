import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { RackClickApi } from '../../../../development/frontend/src/api.ts';
const source=await readFile(new URL('../../../../development/frontend/src/OperationDialog.jsx',import.meta.url),'utf8');
const start=source.indexOf(' async function authenticate()');
const body=source.slice(start,source.indexOf('\n async function submit(',start));
assert.ok(start>=0&&body.includes('await api.login'));
const deferred=()=>{let resolve;const promise=new Promise(ok=>{resolve=ok});return{promise,resolve}};
const reply=(value,status=200)=>new Response(status===204?null:JSON.stringify(value),{status});
const session=(actor,csrf)=>({user:{id:actor,houseId:'house',userName:'Synthetic'},csrf,permissions:{systemhausCapabilities:[],customers:[]}});
function make(callbackMode){
 const logout=deferred(),reached=deferred(),errors=[];let count=0;
 const api=new RackClickApi(async path=>{
  if(path.endsWith('/auth/login')){count++;return reply({csrf:count===1?'first-csrf':'replacement-csrf'});}
  if(path.endsWith('/me'))return reply(session(count===1&&callbackMode==='foreign'?'recreated-actor':'original-actor',count===1?'first-csrf':'replacement-csrf'));
  if(path.endsWith('/auth/logout')){reached.resolve();return logout.promise;}
  throw Error('Unexpected request');
 });
 api.actorId='original-actor';api.csrf='expired-csrf';
 const env={api,session:{user:{userName:'Synthetic'}},actorId:'original-actor',password:'synthetic-only',setBusy(){},setPassword(){},setError:e=>{if(e)errors.push(e)}};
 const authenticate=new Function('env','const {'+Object.keys(env).join(',')+'}=env;'+body+';return authenticate;')(env);
 return{api,logout,reached,errors,authenticate};
}
test('review43: OperationDialog failed older logout cannot clear a newer real login',async()=>{
 const h=make('foreign'),work=h.authenticate();await h.reached.promise;
 await h.api.login('Synthetic','synthetic-only');assert.equal(h.api.actorId,'original-actor');assert.equal(h.api.csrf,'replacement-csrf');
 h.logout.resolve(reply(null,204));await work;
 assert.equal(h.api.actorId,'original-actor');assert.equal(h.api.csrf,'replacement-csrf');
});
test('review43: ordinary same-actor OperationDialog login still completes',async()=>{
 const h=make('same');await h.authenticate();assert.equal(h.api.actorId,'original-actor');assert.equal(h.api.csrf,'first-csrf');assert.deepEqual(h.errors,[]);
});
