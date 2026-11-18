import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';

// Actual component prefixes, effects and handlers run against controlled hook,
// journal and adapter seams. This is not React/DOM, IndexedDB or network evidence.
const families = [
 { name: 'password', component: 'AdminUserPassword', journal: 'passwordJournal', mutate: 'resetUserPassword', check: 'passwordStatus', cancel: 'cancelPassword', words: 'passwordWords' },
 { name: 'state', component: 'AdminUserState', journal: 'stateJournal', mutate: 'setUserState', check: 'stateStatus', cancel: 'cancelState', words: 'stateWords' },
 { name: 'sessions', component: 'AdminUserSessions', journal: 'sessionJournal', mutate: 'revokeUserSession', check: 'sessionStatus', cancel: 'cancelSession', words: 'sessionWords' },
];
const actor = '10000000-0000-4000-8000-000000000001', other = '10000000-0000-4000-8000-000000000002';
const target = '10000000-0000-4000-8000-000000000003', sessionId = '10000000-0000-4000-8000-000000000004';
const snapshot = { revision: 7, users: [{ id: target, userName: 'Synthetic target', active: true }] };
const sessions = { revision: 7, user: snapshot.users[0], sessions: [{ id: sessionId, expiresAt: '2026-12-01T00:00:00Z', current: false }] };
const deferred = () => { let resolve, reject; const promise = new Promise((a, b) => { resolve = a; reject = b; }); return { promise, resolve, reject }; };
const flush = async () => { for (let n = 0; n < 12; n++) await Promise.resolve(); };
const event = { preventDefault() {} };

function braceEnd(source, open) {
 let depth = 0, quote = '';
 for (let i = open; i < source.length; i++) {
  const c = source[i];
  if (quote) { if (c === '\\') i++; else if (c === quote) quote = ''; continue; }
  if (c === '"' || c === "'" || c === '`') { quote = c; continue; }
  if (c === '{') depth++;
  if (c === '}' && --depth === 0) return i;
 }
 assert.fail('Unclosed component handler');
}

async function harness(family, options = {}) {
 const source = await readFile(new URL('../src/' + family.component + '.jsx', import.meta.url), 'utf8');
 const start = source.indexOf('export function ' + family.component + '('), end = source.indexOf(' return <section', start);
 assert.ok(start >= 0 && end > start, 'Missing component prefix');
 const prefix = source.slice(start, end).replace('export function', 'function');
 const stateNames = [...prefix.matchAll(/\[(\w+),\s*set\w+\]\s*=\s*useState/g)].map(match => match[1]);
 let query = '';
 if (family.name === 'sessions') {
  const marker = 'data-session-select onSubmit={async e=>', begin = source.indexOf(marker);
  assert.ok(begin >= 0, 'Missing session query handler');
  const open = source.indexOf('{', begin + marker.length);
  query = ',query:async e=>' + source.slice(open, braceEnd(source, open) + 1);
 }
 const states = new Map(), refs = [], effects = [], applications = [], calls = [], journals = new Map();
 let stateCursor, refCursor, effectCursor, queued, props, panel, mounted = true;
 const api = { actorId: actor, csrf: 'synthetic-session',
  async login() { calls.push('login'); return options.login ? options.login() : { user: { id: actor } }; },
  async logout() { calls.push('logout'); return options.logout?.(); },
 };
 const React = {
  useState(initial) { const key = stateNames[stateCursor++]; assert.ok(key, 'Unnamed state seam'); if (!states.has(key)) states.set(key, initial); return [states.get(key), value => { const next = typeof value === 'function' ? value(states.get(key)) : value; states.set(key, next); applications.push({ key, value: next }); }]; },
  useRef(initial) { const slot = refCursor++; return refs[slot] ||= { current: initial }; },
  useEffect: (setup, deps) => queueEffect('passive', setup, deps),
  useLayoutEffect: (setup, deps) => queueEffect('layout', setup, deps),
 };
 function queueEffect(kind, setup, deps) { const slot = effectCursor++, old = effects[slot]; if (!old || !deps || deps.some((value, i) => value !== old.deps?.[i])) queued.push({ slot, kind, setup, deps }); }
 const journal = async (action, owner, draft) => {
  calls.push('journal-' + action);
  if (action === 'write') { journals.set(owner, draft); await options.write?.(draft); return draft; }
  if (action === 'remove') { await options.remove?.(draft); if (journals.get(owner)?.requestId === draft.requestId) journals.delete(owner); return null; }
  return options.read ? options.read(owner) : journals.get(owner) || null;
 };
 const env = {
  React, useState: React.useState, useRef: React.useRef, useEffect: React.useEffect,
  [family.words]: { en: {} }, useAdminSelectionGuard() {},
  [family.journal]: journal,
  [family.mutate]: async (...args) => { calls.push('mutate'); return options.mutate ? options.mutate(...args) : { resource: { wasCurrent: false } }; },
  [family.check]: async (...args) => { calls.push('check'); return options.check ? options.check(...args) : null; },
  [family.cancel]: async (...args) => { calls.push('cancel'); return options.cancel ? options.cancel(...args) : { state: 'cancelled' }; },
  readUsers: async passedApi => { calls.push('read-users'); return options.load ? options.load(passedApi) : snapshot; },
  readUserSessions: async (...args) => { calls.push('read-sessions'); return options.query ? options.query(...args) : sessions; },
  window: { addEventListener() {}, removeEventListener() {} },
 };
 const make = new Function(...Object.keys(env), prefix + '\nreturn {run,load,refresh,login,confirmed,locked' + query + '};\n}\nreturn ' + family.component + ';')(...Object.values(env));
 function render(next = {}) {
  assert.ok(mounted); props = { api, actor, userName: 'Synthetic actor', lang: 'en', onChanged: async () => { calls.push('changed'); }, ...props, ...next };
  stateCursor = refCursor = effectCursor = 0; queued = []; panel = make(props);
  for (const kind of ['layout', 'passive']) for (const item of queued.filter(item => item.kind === kind)) { effects[item.slot]?.cleanup?.(); effects[item.slot] = { deps: item.deps, cleanup: item.setup() }; }
  return panel;
 }
 async function seed(values = {}) { Object.entries({ data: snapshot, ready: true, userId: target, sessions, sessionId, newPassword: 'Synthetic-only-password', password: 'Synthetic-login-password', ...values }).forEach(([key, value]) => states.set(key, value)); return render(); }
 async function leave(mode) {
  if (mode === 'unmount') { effects.forEach(effect => effect.cleanup?.()); mounted = false; }
  else if (mode === 'api') { render({ api: { ...api, actorId: actor, csrf: 'replacement-session' } }); }
  else { api.actorId = other; render({ actor: other }); api.actorId = actor; render({ actor }); }
  await flush(); applications.length = calls.length = 0;
 }
 render(); await flush();
 return { api, journals, states, applications, calls, render, seed, leave, get panel() { return panel; } };
}

// Removing a scope check after the first journal await would dispatch stale intent.
for (const family of families) for (const mode of ['aba', 'api', 'unmount']) test(family.name + ': durable journal completion cannot send after ' + mode, async () => {
 const gate = deferred(), h = await harness(family, { write: () => gate.promise }); await h.seed({ password: '' });
 const running = h.panel.run('save'); await flush();
 const original = h.journals.get(actor); assert.ok(original); assert.equal('password' in original, false); assert.equal('newPassword' in original, false);
 await h.leave(mode); gate.resolve(); await running;
 assert.deepEqual(h.calls, [], 'Stale callback must not dispatch or remove the journal'); assert.deepEqual(h.applications, []); assert.equal(h.journals.get(actor), original);
});

// A shared live ref can revive the first actor's delayed journal read on A→B→A.
for (const family of families) test(family.name + ': journal read from an earlier actor scope cannot apply or load', async () => {
 const gate = deferred(); let first = true;
 const h = await harness(family, { read: () => { if (first) { first = false; return gate.promise; } return null; } });
 await h.leave('aba'); gate.resolve({ actorId: actor, userId: target, requestId: target, revision: 7 }); await flush();
 assert.deepEqual(h.applications, []); assert.deepEqual(h.calls, []);
});

for (const family of families) for (const mode of ['aba', 'unmount']) for (const result of ['same', 'wrong', 'error']) test(family.name + ': late login ' + result + ' is inert after ' + mode, async () => {
 const gate = deferred(), h = await harness(family, { login: () => gate.promise }); await h.seed();
 const running = h.panel.login(event); await flush(); await h.leave(mode);
 if (result === 'error') gate.reject({ status: 401, code: 'session_expired' }); else gate.resolve({ user: { id: result === 'same' ? actor : other } });
 await running; assert.deepEqual(h.calls, [], 'No late read/logout'); assert.deepEqual(h.applications, []); assert.equal(h.api.actorId, actor);
});

for (const family of families) test(family.name + ': stale operation response preserves the journal and replacement lock', async () => {
 const gate = deferred(); let first = true;
 const h = await harness(family, { mutate: () => { if (first) { first = false; return gate.promise; } return new Promise(() => {}); } }); await h.seed({ password: '' });
 const running = h.panel.run('save'); await flush(); const original = h.journals.get(actor);
 await h.leave('aba'); await h.seed({ pending: original, password: '' }); h.panel.run('save'); await flush(); const replacement = h.panel;
 h.calls.length = h.applications.length = 0; gate.resolve({ resource: { wasCurrent: false } }); await running;
 assert.deepEqual(h.calls, []); assert.deepEqual(h.applications, []); assert.equal(h.journals.get(actor), original); assert.equal(replacement.locked.current, true);
});

for (const family of families) for (const action of ['check', 'cancel']) test(family.name + ': a late ' + action + ' outcome cannot report success or unknown in another scope', async () => {
 const gate = deferred(), h = await harness(family, { check: () => gate.promise, cancel: () => gate.promise });
 const draft = { actorId: actor, userId: target, requestId: target, revision: 7 };
 h.journals.set(actor, draft); await h.seed({ pending: draft, password: '' });
 const running = h.panel.run(action); await flush(); await h.leave('aba'); gate.resolve(action === 'check' ? null : { state: 'cancelled' }); await running;
 assert.deepEqual(h.calls, []); assert.deepEqual(h.applications, []); assert.equal(h.journals.get(actor), draft);
});

for (const family of families) test(family.name + ': a late journal storage failure cannot disable another scope', async () => {
 const gate = deferred(), h = await harness(family, { write: () => gate.promise }); await h.seed({ password: '' });
 const running = h.panel.run('save'); await flush(); await h.leave('aba'); gate.reject({ code: 'draft_storage_unavailable' }); await running;
 assert.deepEqual(h.calls, []); assert.deepEqual(h.applications, []);
});

for (const family of families) test(family.name + ': logout already requested for a wrong identity cannot erase a replacement session', async () => {
 const gate = deferred(), h = await harness(family, { login: () => ({ user: { id: other } }), logout: () => gate.promise }); await h.seed();
 const running = h.panel.login(event); await flush(); assert.ok(h.calls.includes('logout'));
 await h.leave('aba'); h.api.csrf = 'replacement-session'; gate.resolve(); await running;
 assert.equal(h.api.actorId, actor); assert.equal(h.api.csrf, 'replacement-session'); assert.deepEqual(h.calls, []); assert.deepEqual(h.applications, []);
});

for (const family of families) test(family.name + ': failed old logout cannot clear newer credentials on the same API and actor scope', async () => {
 const gate = deferred(), h = await harness(family, { login: () => ({ user: { id: other } }), logout: () => gate.promise }); await h.seed();
 const running = h.panel.login(event); await flush(); assert.ok(h.calls.includes('logout'));
 h.api.actorId = actor; h.api.csrf = 'new-authentication-same-scope'; gate.reject({ code: 'authentication_changed' }); await running;
 assert.equal(h.api.actorId, actor); assert.equal(h.api.csrf, 'new-authentication-same-scope');
});

for (const family of families) test(family.name + ': journal removal completion cannot clear the next scope', async () => {
 const gate = deferred(), h = await harness(family, { remove: () => gate.promise }); await h.seed({ password: '' });
 const running = h.panel.run('save'); await flush(); await h.leave('aba'); gate.resolve(); await running;
 assert.deepEqual(h.applications, []); assert.deepEqual(h.calls, []);
});

for (const family of families) for (const outcome of ['resolve', 'reject']) test(family.name + ': stale refresh ' + outcome + ' cannot apply or clear busy state', async () => {
 const gate = deferred(); let loading = false;
 const h = await harness(family, { load: () => loading ? gate.promise : snapshot }); await h.seed({ password: '' }); loading = true;
 const running = h.panel.refresh(); await flush(); loading = false; await h.leave('aba');
 if (outcome === 'resolve') gate.resolve({ ...snapshot, revision: 99 }); else gate.reject({ status: 403 });
 await running; assert.deepEqual(h.applications, []);
});

for (const family of families) test(family.name + ': a delayed reload cannot notify another actor scope', async () => {
 const gate = deferred(); let loading = false;
 const h = await harness(family, { load: () => loading ? gate.promise : snapshot }); await h.seed({ password: '' }); loading = true;
 const running = h.panel.run('save'); await flush(); loading = false; await h.leave('aba'); gate.resolve(snapshot); await running;
 assert.deepEqual(h.calls, []); assert.deepEqual(h.applications, []);
});

for (const outcome of ['resolve', 'reject']) test('sessions: selected-user query ' + outcome + ' cannot apply to a replacement actor scope', async () => {
 const gate = deferred(), h = await harness(families[2], { query: () => gate.promise }); await h.seed({ pending: null, password: '' });
 const running = h.panel.query(event); await flush(); await h.leave('aba');
 if (outcome === 'resolve') gate.resolve(sessions); else gate.reject({ status: 403 });
 await running; assert.deepEqual(h.applications, []);
});

for (const family of families) test(family.name + ': live scope still confirms original metadata and notifies once', async () => {
 const h = await harness(family); await h.seed({ password: '' }); h.calls.length = 0;
 await h.panel.run('save');
 assert.deepEqual(h.calls, ['journal-write', 'mutate', 'journal-remove', 'read-users', 'changed']);
 assert.equal(h.journals.has(actor), false); assert.equal(h.states.get('pending'), null); assert.equal(h.states.get('busy'), false); assert.equal(h.panel.locked.current, false);
});
