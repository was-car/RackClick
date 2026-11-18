import test from 'node:test';
import assert from 'node:assert/strict';
import { RackClickApi } from '../src/api.ts';
import { userStatus } from '../src/admin-users.ts';
const deferred = () => { let resolve, reject; const promise = new Promise((a, b) => { resolve = a; reject = b; }); return { promise, resolve, reject }; };
const reply = (value, status = 200) => new Response(status === 204 ? null : JSON.stringify(value), { status, headers: { 'Content-Type': 'application/json' } });
const identity = id => ({ user: { id, houseId: 'house', userName: id }, csrf: 'new-csrf', permissions: { systemhausCapabilities: [], customers: [] } });
async function newerLogin(api, actor) { await api.login(actor, 'not-a-secret'); }
function harness() {
 const network = deferred(), body = deferred(), calls = [];
 const api = new RackClickApi(async (path, init) => {
  calls.push({ path, method: init.method });
  if (path.endsWith('/auth/login')) return reply({ csrf: 'new-csrf' });
  if (path.endsWith('/me')) return reply(identity('next'));
  return network.promise;
 });
 api.actorId = 'previous'; api.csrf = 'old-csrf';
 return { api, network, body, calls };
}
const expectedScope = (error, write = false, code = 'actor_changed') => error.code === code && error.status === 409 && error.uncertain === write;

for(const action of ['read','write','logout']) test(`same actor renewed by me: old ${action} cannot continue under its replacement cookie`,async()=>{
 const gate=deferred(),api=new RackClickApi(async path=>path.endsWith('/me')?reply(identity('owner')):gate.promise);
 api.actorId='owner';api.csrf='previous-cookie';
 const pending=action==='logout'?api.logout():api.request('/customers',action==='write'?{method:'POST'}:{});
 const rejected=assert.rejects(pending,error=>error.code===(action==='logout'?'authentication_changed':'actor_changed')&&(action!=='write'||error.uncertain));
 await api.me();gate.resolve(reply(action==='logout'?null:{old:true},action==='logout'?204:200));await rejected;
 assert.equal(api.actorId,'owner');assert.equal(api.csrf,'new-csrf');
});
test('an unchanged me session does not cancel a normal pending read',async()=>{
 const gate=deferred(),api=new RackClickApi(async path=>path.endsWith('/me')?reply(identity('owner')):gate.promise);
 api.actorId='owner';api.csrf='new-csrf';const pending=api.request('/customers');await api.me();gate.resolve(reply([]));
 assert.deepEqual((await pending).data,[]);
});

for (const method of ['GET', 'POST']) for (const status of [200, 401, 204]) test(`${method}/${status}: late transport cannot return data or an old authorization error after a newer login`, async () => {
 const h = harness(), pending = h.api.request('/admin/users', method === 'GET' ? {} : { method, body: '{}' });
 const rejected = assert.rejects(pending, error => expectedScope(error, method === 'POST'));
 await newerLogin(h.api, 'next');
 h.network.resolve(reply(status === 401 ? { error: 'session_invalid' } : { old: true }, status));
 await rejected;assert.equal(h.api.actorId, 'next');assert.equal(h.api.csrf, 'new-csrf');
 assert.equal(h.calls.filter(c => c.path === '/api/v1/admin/users').length, 1);
});

for (const failure of ['network', 'json']) for (const method of ['GET', 'POST']) test(`${method}: stale ${failure} failure is scoped and never causes an automatic retry`, async () => {
 const h = harness(), pending = h.api.request('/customers', method === 'GET' ? {} : { method });
 const rejected = assert.rejects(pending, error => expectedScope(error, method === 'POST'));
 if (failure === 'json') { h.network.resolve({ ok: true, status: 200, json: () => h.body.promise, headers: new Headers() }); await new Promise(r => setTimeout(r, 0)); }
 await newerLogin(h.api, 'next');
 if (failure === 'network') h.network.reject(Error('synthetic lost response'));else h.body.reject(Error('synthetic invalid JSON'));
 await rejected;assert.equal(h.api.actorId, 'next');assert.equal(h.calls.filter(c => c.path === '/api/v1/customers').length, 1);
});

test('authentication change while successful JSON is being decoded cannot publish the old DTO', async () => {
 const h = harness(), pending = h.api.request('/customers');
 const rejected = assert.rejects(pending, error => expectedScope(error));
 h.network.resolve({ ok: true, status: 200, json: () => h.body.promise, headers: new Headers() });await new Promise(r => setTimeout(r, 0));
 await newerLogin(h.api, 'next');h.body.resolve([{ id: 'old-customer' }]);await rejected;
});

test('public API actor replacement is also checked without relying only on generation', async () => {
 const h = harness(), rejected = assert.rejects(h.api.request('/customers'), error => expectedScope(error));
 h.api.actorId = 'next';h.network.resolve(reply([]));await rejected;
});

test('A to logout to A is a different authentication even when actor IDs coincide', async () => {
 const h = harness(), rejected = assert.rejects(h.api.request('/customers', { method: 'POST' }), error => expectedScope(error, true));
 h.api.cancelAuthentication();h.api.actorId = 'previous';h.api.csrf = 'fresh-A';h.network.resolve(reply({ committed: true }));await rejected;
 assert.equal(h.api.actorId, 'previous');assert.equal(h.api.csrf, 'fresh-A');
});

test('authentication endpoints keep authentication_changed for a cancelled challenge', async () => {
 const h = harness(), rejected = assert.rejects(h.api.request('/auth/mfa/verify', { method: 'POST' }), error => expectedScope(error, true, 'authentication_changed'));
 h.api.cancelAuthentication();h.network.resolve(reply({ csrf: 'obsolete' }));await rejected;
});

test('me keeps authentication_changed for a stale restoration response', async () => {
 const gate = deferred(), api = new RackClickApi(() => gate.promise);
 const rejected = assert.rejects(api.me(), error => expectedScope(error, false, 'authentication_changed'));
 api.cancelAuthentication();gate.resolve(reply(identity('previous')));await rejected;assert.equal(api.actorId, '');
});

test('normal session and existing mutation identity remain unchanged across an ordinary response', async () => {
 const calls = [], api = new RackClickApi(async (path, init) => { calls.push({ path, init });return reply({ accepted: true }); });
 api.actorId = 'owner';api.csrf = 'csrf';const operation = api.prepare('house', 'Unsent draft', 3);
 const copy = structuredClone(operation);assert.deepEqual(await api.sendMutation(operation), { accepted: true });assert.deepEqual(operation, copy);
 assert.equal(calls[0].init.headers['Idempotency-Key'], operation.requestId);assert.equal(calls[0].init.headers['X-RackClick-Actor'], 'owner');
});

test('logout cannot cancel a replacement authentication after its transport has completed', async () => {
 const api = new RackClickApi();api.actorId = 'previous';api.csrf = 'old';
 api.request = async () => { api.cancelAuthentication();api.actorId = 'next';api.csrf = 'new';return { data: null, status: 204 }; };
 await assert.rejects(api.logout(), error => error.code === 'authentication_changed');
 assert.equal(api.actorId, 'next');assert.equal(api.csrf, 'new');
});

for (const state of ['notRecorded', 'cancelled', 'committed']) test(`userStatus ${state}: a custom transport still cannot deliver an original result after actor replacement`, async () => {
 const gate = deferred(), actor = '11000000-0000-4000-8000-000000000001', requestId = '11000000-0000-4000-8000-000000000002';
 const api = { actorId: actor, request: () => gate.promise }, draft = { actorId: actor, requestId, username: 'Synthetic', revision: 2 };
 const rejected = assert.rejects(userStatus(api, draft), error => error.code === 'actor_changed');api.actorId = 'other';
 gate.resolve({ data: { state, requestId, operation: state === 'committed' ? { resource: { id: actor, userName: 'Synthetic', active: true }, requestId, systemhausRevision: 3 } : null } });await rejected;
});
