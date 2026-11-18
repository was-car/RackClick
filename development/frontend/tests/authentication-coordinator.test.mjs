import test from 'node:test';
import assert from 'node:assert/strict';
import { RackClickApi } from '../src/api.ts';

const reply = (data, status = 200) => new Response(JSON.stringify(data), { status, headers: { 'Content-Type': 'application/json' } });
const deferred = () => { let resolve; const promise = new Promise(r => { resolve = r; }); return { promise, resolve }; };
const identity = (id = 'actor', csrf = 'final-session') => ({ user: { id, houseId: 'house', userName: 'Synthetic' }, csrf, permissions: { systemhausCapabilities: ['systemhaus.read'], customers: [{ customerId: 'customer', capabilities: ['inventory.read'] }] } });
const enrollment = { secret: 'JBSWY3DPEHPK3PXP', otpauth: 'otpauth://totp/RackClick:Synthetic?secret=JBSWY3DPEHPK3PXP' };

function flow(kind) {
 const gate = deferred(), reachedMe = deferred(), calls = [];
 const api = new RackClickApi(async (path, init) => {
  calls.push({ path, method: init.method ?? 'GET' });
  if (path.endsWith('/auth/login')) return kind === 'password' ? reply({ csrf: 'final-session' }) : reply({ mfaRequired: true, purpose: kind === 'enroll' ? 'enroll' : 'verify', csrf: 'initial-challenge' }, 202);
  if (path.endsWith('/recover')) { assert.equal(api.actorId, ''); assert.equal(api.csrf, ''); return reply({ mfaRequired: true, purpose: 'enroll', csrf: 'replacement-challenge' }, 202); }
  if (path.endsWith('/enroll/start')) return reply(enrollment);
  if (path.endsWith('/enroll/confirm') || path.endsWith('/verify')) { assert.equal(api.actorId, ''); assert.equal(api.csrf, ''); return reply({ csrf: 'final-session' }); }
  if (path.endsWith('/me')) { reachedMe.resolve(); return gate.promise; }
  throw Error('Unexpected coordinator endpoint');
 });
 api.onMfaRequired = async challenge => {
  if (kind === 'recovery') {
   challenge = await api.recoverMfa(challenge, 'abcd-abcd-abcd-abcd-abcd-abcd-abcd-abcd');
   assert.equal(api.actorId, ''); assert.equal(api.csrf, '');
   assert.equal(calls.some(c => c.path.endsWith('/me')), false);
  }
  if (challenge.purpose === 'enroll') { await api.startMfaEnrollment(challenge); return api.confirmMfaEnrollment(challenge, '012345'); }
  return api.verifyMfa(challenge, '012345');
 };
 return { api, gate, reachedMe, calls };
}

for (const kind of ['password', 'enroll', 'verify', 'recovery']) {
 for (const substituted of [false, true]) test(`${kind}: deferred me ${substituted ? 'from another session is rejected' : 'must complete before Session is delivered'}`, async () => {
  const f = flow(kind); let delivered = false;
  const login = f.api.login('SYNTHETIC', 'not-persisted').then(value => { delivered = true; return value; });
  // Attach the rejection assertion before releasing a potentially rejected response.
  const checked = substituted ? assert.rejects(login, e => e.code === 'response_invalid') : login;
  await f.reachedMe.promise;
  assert.equal(delivered, false); assert.equal(f.api.actorId, ''); assert.equal(f.api.csrf, '');
  await assert.rejects(f.api.me(), e => e.code === 'authentication_required');
  const me = substituted ? identity('other-actor', 'other-session') : identity();
  f.gate.resolve(reply(me));
  if (substituted) { await checked; assert.equal(f.api.actorId, ''); assert.equal(f.api.csrf, ''); assert.equal(delivered, false); }
  else { assert.deepEqual(await checked, me); assert.equal(f.api.actorId, 'actor'); assert.equal(f.api.csrf, 'final-session'); }
  assert.equal(f.calls.filter(c => c.path.endsWith('/me')).length, 1);
  for (const path of new Set(f.calls.filter(c => c.method === 'POST').map(c => c.path))) assert.equal(f.calls.filter(c => c.path === path).length, 1, 'No automatic repeated POST');
 });
}

const invalid = [
 ['numeric user id', s => { s.user.id = 7; }],
 ['missing house id', s => { delete s.user.houseId; }],
 ['missing user name', s => { delete s.user.userName; }],
 ['empty house id', s => { s.user.houseId = ''; }],
 ['non-string global capability', s => { s.permissions.systemhausCapabilities = [7]; }],
 ['non-string customer id', s => { s.permissions.customers[0].customerId = 7; }],
 ['non-string customer capability', s => { s.permissions.customers[0].capabilities = [null]; }],
];
for (const [label, corrupt] of invalid) test(`Session contract: reject ${label} without local authority`, async () => {
 const f = flow('password'), me = identity(); corrupt(me);
 const rejected = assert.rejects(f.api.login('Synthetic', 'not-persisted'), e => e.code === 'response_invalid');
 await f.reachedMe.promise; f.gate.resolve(reply(me)); await rejected;
 assert.equal(f.api.actorId, ''); assert.equal(f.api.csrf, '');
});

test('cancellation during final me rejects the late Session', async () => {
 const f = flow('verify');
 const rejected = assert.rejects(f.api.login('Synthetic', 'not-persisted'), e => e.code === 'authentication_changed');
 await f.reachedMe.promise; f.api.cancelAuthentication(); f.gate.resolve(reply(identity())); await rejected;
 assert.equal(f.api.actorId, ''); assert.equal(f.api.csrf, '');
});

test('an older final me cannot replace or clear a newer completed login', async () => {
 const gate = deferred(), reachedMe = deferred(); let logins = 0, reads = 0;
 const api = new RackClickApi(async path => {
  if (path.endsWith('/auth/login')) return reply({ csrf: ++logins === 1 ? 'old-session' : 'new-session' });
  if (path.endsWith('/me') && ++reads === 1) { reachedMe.resolve(); return gate.promise; }
  return reply(identity('new-actor', 'new-session'));
 });
 const older = assert.rejects(api.login('old', 'not-persisted'), e => e.code === 'authentication_changed');
 await reachedMe.promise;
 assert.equal((await api.login('new', 'not-persisted')).user.id, 'new-actor');
 gate.resolve(reply(identity('old-actor', 'old-session'))); await older;
 assert.equal(api.actorId, 'new-actor'); assert.equal(api.csrf, 'new-session');
});
