import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { RackClickApi, ApiError } from '../src/api.ts';

// Execute the actual callback bodies, not rewritten copies. Surrounding React setters,
// scope and read/journal effects are seams; this is not a React/DOM lifecycle test.
const families = [
 ['base operation', 'ServerApp.jsx', 'reauthenticate'],
 ['inventory operation', 'OperationDialog.jsx', 'authenticate'],
 ['user creation', 'AdminUsers.jsx', 'reauthenticate'],
 ['user password', 'AdminUserPassword.jsx', 'login'],
 ['user state', 'AdminUserState.jsx', 'login'],
 ['user sessions', 'AdminUserSessions.jsx', 'login'],
 ['catalog favorites', 'InventoryCatalogFavorites.jsx', 'authenticate'],
 ['private templates', 'InventoryPrivateTemplates.jsx', 'authenticate'],
 ['private configuration', 'InventoryPrivateTemplateEditor.jsx', 'authenticate'],
 ['shared templates', 'InventorySharedTemplates.jsx', 'authenticate'],
 ['preferences', 'UserPreferences.jsx', 'authenticate'],
 ['port palette', 'UserPortColors.jsx', 'authenticate'],
 ['category palette', 'UserCategoryColors.jsx', 'authenticate'],
];
const actor = '10000000-0000-4000-8000-000000000001', other = '10000000-0000-4000-8000-000000000002';
const reply = (data, status = 200) => new Response(status === 204 ? null : JSON.stringify(data), { status, headers: { 'Content-Type': 'application/json' } });
const deferred = () => { let resolve, reject; const promise = new Promise((a, b) => { resolve = a; reject = b; }); return { promise, resolve, reject }; };

function callback(source, name) {
 const start = source.indexOf('async function ' + name + '(');
 assert.ok(start >= 0, 'Missing local reauthentication entry: ' + name);
 let depth = 0, quote = '', lineComment = false, blockComment = false;
 const open = source.indexOf('{', start);
 for (let i = open; i < source.length; i++) {
  const c = source[i], next = source[i + 1];
  if (lineComment) { if (c === '\n') lineComment = false; continue; }
  if (blockComment) { if (c === '*' && next === '/') { blockComment = false; i++; } continue; }
  if (quote) { if (c === '\\') i++; else if (c === quote) quote = ''; continue; }
  if (c === '/' && next === '/') { lineComment = true; i++; continue; }
  if (c === '/' && next === '*') { blockComment = true; i++; continue; }
  if (c === '"' || c === "'" || c === '`') { quote = c; continue; }
  if (c === '{') depth++;
  if (c === '}' && --depth === 0) return source.slice(start, i + 1);
 }
 assert.fail('Unclosed callback');
}

async function harness(file, name, mode) {
 const source = await readFile(new URL('../src/' + file, import.meta.url), 'utf8');
 const body = callback(source, name), gate = deferred(), challenged = deferred(), calls = [], effects = [], errors = [];
 const intention = Object.freeze({ actorId: actor, requestId: '10000000-0000-4000-8000-000000000003', revision: 3, username: 'Pending synthetic user' });
 const api = new RackClickApi(async (path, init) => {
  calls.push({ path, method: init.method ?? 'GET' });
  if (path.endsWith('/auth/login')) return reply({ mfaRequired: true, purpose: 'verify', csrf: 'challenge' }, 202);
  if (path.endsWith('/verify')) return reply({ csrf: 'final-session' });
  if (path.endsWith('/me')) return reply({ user: { id: mode === 'other' ? other : actor, houseId: 'house', userName: 'Synthetic' }, csrf: 'final-session', permissions: { systemhausCapabilities: [], customers: [] } });
  if (path.endsWith('/auth/logout')) return reply(null, 204);
  assert.fail('Unexpected operation during reauthentication');
 });
 api.actorId = actor; api.csrf = 'expired-session';
 api.onMfaRequired = step => { challenged.resolve(step); return gate.promise; };
 const scope = { live: true }, scopeRef = { current: scope }, requestLock = { current: null };
 const read = async () => { assert.equal(api.actorId, actor); effects.push('read'); return true; };
 const journal = async action => { assert.equal(action, 'read', 'Reauthentication must not mutate the journal or operation'); effects.push('journal-read'); return intention; };
 const env = {
  authorityLoss:'expired',queryContext:{current:{invalidated:false}},queryAlive:{current:true},
  requireCurrent:()=>scope.live&&api.actorId===actor,
  onReauthenticate:async identity=>{assert.equal(identity.user.id,actor);assert.equal(api.csrf,identity.csrf);await read();},
  api, actor, actorId: actor, userName: 'Synthetic', password: 'ephemeral-only', reauthPassword: 'ephemeral-only', session: { user: { id: actor, userName: 'Synthetic' } }, draft: { actorId: actor, userName: 'Synthetic' },
  scope, scopeRef, requestLock, locked: { current: false }, ApiError, busy: false,
  inContext: () => scope.live && api.actorId === actor,
  current: () => scope.live && api.actorId === actor, same: () => scope.live, sameScope: () => scope.live,
  ensure: () => { if (!scope.live || api.actorId !== actor) throw new ApiError(409, 'actor_changed'); },
  load: read, read, favoriteJournal: journal, privateTemplateJournal: journal, sharedTemplateJournal: journal, configurationJournal: journal, userJournal: journal,
  setError: error => { if (error) errors.push(error); }, reportError: error => errors.push(error),
  setBusy() {}, setPassword() {}, setNewPassword() {}, setSessions() {}, setSessionId() {}, setReady() {}, setUsername() {},
  setReauthPassword() {}, setStatus() {}, setPending: value => { assert.equal(value, intention); }, keep: value => { assert.equal(value, intention); },
  onAuthenticationInvalidated: () => effects.push('invalidate'),
  task: async action => { try { return await action(new AbortController().signal); } catch (error) { errors.push(error); } },
 };
 const fn = new Function('env', 'const {' + Object.keys(env).join(',') + '}=env;\n' + body + '\nreturn ' + name + ';')(env);
 return { api, scope, calls, effects, errors, intention, gate, challenged, invoke: () => fn(name === 'login' || name === 'reauthenticate' && file === 'AdminUsers.jsx' ? { preventDefault() {} } : name === 'authenticate' && !['OperationDialog.jsx'].includes(file) ? 'ephemeral-only' : undefined) };
}

for (const [label, file, name] of families) for (const mode of ['same', 'other', 'cancel']) test(`${label}: ${mode} actor after a real pending MFA coordinator`, async () => {
 const h = await harness(file, name, mode), before = structuredClone(h.intention), work = h.invoke();
 const challenge = await h.challenged.promise;
 assert.equal(h.api.actorId, ''); assert.equal(h.api.csrf, ''); assert.deepEqual(h.effects, []);
 assert.deepEqual(h.calls.map(x => x.path), ['/api/v1/auth/login']);
 if (mode === 'cancel') { h.api.cancelAuthentication(); h.gate.reject(new ApiError(401, 'mfa_cancelled')); }
 else h.gate.resolve(h.api.verifyMfa(challenge, '012345'));
 await work;
 assert.deepEqual(h.intention, before);
 assert.equal(h.calls.filter(x => x.path.endsWith('/auth/login')).length, 1);
 assert.equal(h.calls.filter(x => !['/api/v1/auth/login', '/api/v1/auth/mfa/verify', '/api/v1/me', '/api/v1/auth/logout'].includes(x.path)).length, 0);
 if (mode === 'same') {
  assert.equal(h.errors.length, 0); assert.equal(h.api.actorId, actor);
  if (label !== 'base operation') assert.ok(h.effects.includes('read'));
 } else {
  assert.equal(h.api.actorId, ''); assert.equal(h.api.csrf, '');
  assert.equal(h.effects.some(x => x === 'read' || x === 'journal-read'), false);
  // NameDialog maps every 401 to its existing credentials message; parent cancellation
  // unmounts it. This test asserts rejection/no continuation, not that wording.
  const expected = mode === 'cancel' ? label === 'base operation' ? 'credentials_invalid' : 'mfa_cancelled' : 'actor_changed';
  assert.ok(h.errors.some(e => e.code === expected));
 }
});

test('user creation: a stale callback cannot log out or clear a different completed identity', async () => {
 const h = await harness('AdminUsers.jsx', 'reauthenticate', 'other'), work = h.invoke();
 const challenge = await h.challenged.promise;
 h.scope.live = false;
 h.gate.resolve(h.api.verifyMfa(challenge, '012345'));await work;
 assert.equal(h.calls.some(c => c.path.endsWith('/auth/logout')), false);
 assert.equal(h.api.actorId, other);assert.equal(h.effects.length, 0);
});

test('user creation: scope reset clears the separate operator password as well as the new-user password', async () => {
 const source = await readFile(new URL('../src/AdminUsers.jsx', import.meta.url), 'utf8');
 const marker = 'React.useLayoutEffect(()=>{', start = source.indexOf(marker), end = source.indexOf('},[actor,api]);', start);
 assert.ok(start >= 0 && end > start);
 const body = source.slice(start + marker.length, end);
 let operatorPassword = 'in-memory-operator', newUserPassword = 'in-memory-new-user';
 const env = { setReauthPassword: value => { operatorPassword = value; }, setPassword: value => { newUserPassword = value; }, requestLock: { current: null }, markList() {} };
 for (const name of body.match(/\bset[A-Z]\w*/g) ?? []) if (!env[name]) env[name] = () => {};
 new Function('env', 'const {' + Object.keys(env).join(',') + '}=env;\n' + body)(env);
 assert.equal(operatorPassword, '');assert.equal(newUserPassword, '');
});

for (const [label,file,name] of [families[0],families[2]]) test(`${label}: an old failed logout cannot clear a replacement login on the same API`, async()=>{
 const h=await harness(file,name,'other'), logout=deferred(), entered=deferred();
 h.api.logout=async()=>{entered.resolve();await logout.promise;};
 const work=h.invoke(),challenge=await h.challenged.promise;
 h.gate.resolve(h.api.verifyMfa(challenge,'012345'));await entered.promise;
 h.api.actorId=actor;h.api.csrf='replacement-session';logout.reject(new ApiError(0,'network_unconfirmed',true));await work;
 assert.equal(h.api.actorId,actor);assert.equal(h.api.csrf,'replacement-session');
 assert.equal(h.effects.length,0,'The original reauthentication cannot continue as the replacement session.');
});
