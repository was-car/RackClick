import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { RackClickApi, ApiError, mutationRemainsUnconfirmed } from '../src/api.ts';
import { pendingRecord } from '../src/pending-journal.ts';
import { words } from '../src/words.ts';
import { inventoryWords } from '../src/inventory-words.ts';
const source = await readFile(new URL('../src/ServerApp.jsx', import.meta.url), 'utf8');
const id = n => '41000000-0000-4000-8000-' + String(n).padStart(12, '0');
const pause = () => { let resolve, entered; const wait = new Promise(r => { resolve = r; }), started = new Promise(r => { entered = r; });return { started, release: resolve, async block() { entered();await wait; } }; };
const tick = () => new Promise(r => setTimeout(r, 0));

async function dialogHarness(options = {}) {
 const start = source.indexOf('function NameDialog('), end = source.indexOf('\n const locked =', start);
 assert.ok(start >= 0 && end > start);
 const body = source.slice(start, end) + '\n return {submit,reauthenticate,rebase,operation,unconfirmed};}\nreturn NameDialog;';
 const slots = [], effects = [], events = [], records = new Map();let cursor = 0;
 const api = Object.assign(new RackClickApi(), { actorId: id(1), csrf: 'synthetic' });
 const originalPrepare = api.prepare.bind(api);api.prepare = (...args) => originalPrepare(...args);
 api.execute = async operation => { events.push('send');await options.execute?.();return { requestId: operation.requestId, resource: { id: id(4), name: 'Committed', revision: 1 }, systemhausRevision: 2 }; };
 api.login = async () => { await options.login?.();api.actorId = options.loginActor || id(1);api.csrf = 'renewed';return { user: { id: api.actorId }, csrf: api.csrf }; };
 api.logout = async () => { events.push('logout');await options.logout?.();api.actorId = '';api.csrf = ''; };
 let props = { draft: { actorId: id(1), userName: 'Synthetic', kind: 'create', name: 'Unsent', revision: 1 }, lang: 'en', setDraft: value => { events.push('draft');props.draft = value; }, onClose: () => events.push('close'), onCommitted: () => events.push('commit'), onPendingChange: async () => { events.push('pending');await options.pending?.(); }, reload: async () => { events.push('reload');await options.reload?.();return { house: { revision: 2, name: 'House' }, customers: [] }; } };
 const useState = initial => { const n = cursor++;if (!(n in slots)) slots[n] = typeof initial === 'function' ? initial() : initial;return [slots[n], v => { slots[n] = typeof v === 'function' ? v(slots[n]) : v; }]; };
 const useRef = initial => { const n = cursor++;return slots[n] ??= { current: initial === null ? { showModal() {}, close() {}, focus() {} } : initial }; };
 const useEffect = (fn, deps) => { const n = cursor++, old = slots[n];if (!old || deps.some((v, i) => v !== old.deps[i])) effects.push(() => { old?.cleanup?.();slots[n] = { deps, cleanup: fn() }; }); };
 const env = { api, words, inventoryWords, ApiError, useState, useRef, useEffect, mutationRemainsUnconfirmed, pendingRecord, window: { addEventListener() {}, removeEventListener() {} }, pendingJournal: { async put(record) { records.set(record.requestId, structuredClone(record));await options.put?.(); }, async remove(requestId) { await options.remove?.();events.push('remove');records.delete(requestId); } } };
 const component = new Function('env', 'const {' + Object.keys(env).join(',') + '}=env;\n' + body)(env);
 let value;const render = patch => { props = { ...props, ...patch };cursor = 0;value = component(props);while (effects.length) effects.shift()();return value; };
 render();
 function change(kind) {
  if (kind === 'unmount') { for (const slot of slots) slot?.cleanup?.();return; }
  if (kind === 'resource') render({ draft: { ...props.draft, kind: 'customer', id: id(99), name: 'Other' } });
  else if (kind === 'actor') { api.actorId = id(99);render({ draft: { ...props.draft, actorId: id(99), userName: 'Other' } }); }
  else { change('actor');api.actorId = id(1);render({ draft: { ...props.draft, actorId: id(1), userName: 'Synthetic' } }); }
 }
 return { api, render, change, events, records, submit: () => value.submit({ preventDefault() {} }), get value() { return value; } };
}
for (const boundary of ['put', 'pending']) for (const context of ['unmount', 'actor', 'resource', 'aba']) test(`name draft: ${boundary} finishing after ${context} cannot dispatch or discard the original`, async () => {
 const gate = pause(), h = await dialogHarness({ [boundary]: () => gate.block() }), work = h.submit();await gate.started;
 const original = structuredClone([...h.records.values()]);h.change(context);gate.release();await work;
 assert.equal(h.events.includes('send'), false);assert.deepEqual([...h.records.values()], original);
 assert.equal(h.events.includes('commit'), false);assert.equal(h.events.includes('close'), false);
});
for (const boundary of ['execute', 'remove']) for (const context of ['unmount', 'actor', 'resource', 'aba']) test(`name draft: ${boundary} finishing after ${context} cannot apply a commit to the new view`, async () => {
 const gate = pause(), h = await dialogHarness({ [boundary]: () => gate.block() }), work = h.submit();await gate.started;
 h.change(context);gate.release();await work;
 assert.equal(h.events.includes('commit'), false);assert.equal(h.events.includes('close'), false);
 if (boundary === 'execute') assert.equal(h.records.size, 1, 'Undelivered result keeps the original intention.');
});
test('name draft: a normal commit keeps one immutable request and clears only its confirmed journal entry', async () => {
 const h = await dialogHarness();await h.submit();assert.equal(h.events.filter(e => e === 'send').length, 1);assert.equal(h.records.size, 0);assert.equal(h.events.filter(e => e === 'commit').length, 1);
});

function extract(name) {
 const marker = source.includes('async function ' + name + '(') ? 'async function ' + name + '(' : 'function ' + name + '(';
 const start = source.indexOf(marker), open = source.indexOf('{', start);assert.ok(start >= 0);
 let depth = 0, quote = '', comment = false;
 for (let i = open; i < source.length; i++) { const c = source[i];if (comment) { if (c === '\n') comment = false;continue; }if (quote) { if (c === '\\') i++;else if (c === quote) quote = '';continue; }if (c === '/' && source[i + 1] === '/') { comment = true;i++;continue; }if ('\'"`'.includes(c)) { quote = c;continue; }if (c === '{') depth++;if (c === '}' && --depth === 0) return source.slice(start, i + 1); }
 assert.fail('Unclosed function');
}
function parentHarness(options = {}) {
 const events = [], authEpoch = { current: 0 }, session = { user: { id: id(1) } }, gate = pause();
 const api = { actorId: id(1), csrf: 'old', async me() { await options.me?.();const userId = options.meActor || id(1);api.actorId = userId;return { user: { id: userId } }; }, async house() { events.push('house');return { id: id(3) }; }, async customers() { events.push('customers');return []; }, cancelAuthentication() { api.actorId = '';api.csrf = ''; } };
 const env = { api, session, authEpoch, ApiError, allows: () => true, pendingJournal: { async list() { await gate.block();return [{ actorId: id(1) }]; } }, setFoundationPending: () => events.push('journal'), setJournalReady: () => events.push('ready'), setError: () => events.push('error'), setLoading: () => events.push('loading'), setStatus: () => events.push('status'), setSession: identity => events.push('session:' + identity.user.id), setHouse() {}, setCustomers() {}, setActiveId() {}, setDraft() {}, forget() { events.push('forget');authEpoch.current++;api.cancelAuthentication(); } };
 const helpers = ['refreshJournal', 'reload', 'refresh', 'committed'];
 // A future shared identity guard remains production code, not a test rewrite.
 if (source.includes('function acceptIdentity(')) helpers.unshift('acceptIdentity');
 const code = helpers.map(extract).join('\n');
 const methods = new Function('env', 'const {' + Object.keys(env).join(',') + '}=env;\n' + code + '\nreturn {refreshJournal,reload,refresh,committed};')(env);
 return { events, api, gate, authEpoch, methods };
}
test('foundation journal: an old owner read cannot appear under a replacement actor', async () => {
 const h = parentHarness(), work = h.methods.refreshJournal();await h.gate.started;h.api.actorId = id(99);h.gate.release();await work;assert.deepEqual(h.events, []);
});
test('foundation reload: another cookie identity clears the old view instead of installing it with old drafts', async () => {
 const h = parentHarness({ meActor: id(99) });
 const work = h.methods.reload();const rejected = assert.rejects(work, error => error.code === 'actor_changed');
 // The old implementation reaches this journal; release to allow its wrongful success to be observed.
 h.gate.release();await rejected;
 assert.equal(h.events.includes('forget'), true);assert.equal(h.events.some(e => e.startsWith('session:')), false);assert.equal(h.events.includes('customers'), false);
});
test('foundation committed refresh cannot switch to another actor while retaining the previous draft context', async () => {
 const h = parentHarness({ meActor: id(99) });h.methods.committed({ resource: { id: id(4), name: 'Saved', revision: 1 }, systemhausRevision: 2 }, 'create');await tick();
 assert.equal(h.events.some(e => e.startsWith('session:')), false);assert.equal(h.events.includes('forget'), true);
});
