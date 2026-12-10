import assert from 'node:assert/strict';
import test from 'node:test';
import { RackClickApi } from '../src/api.ts';
import { validDocumentLogo, validDocumentProfile, loadDocumentProfile, prepareDocumentProfile, saveDocumentProfile } from '../src/customer-document-profile.ts';

const customer = '10000000-0000-4000-8000-000000000001';
const actor = '10000000-0000-4000-8000-000000000002';
const png = 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAAC0lEQVR42mNgAAIAAAUAAen63NgAAAAASUVORK5CYII=';
const profile = { technician: 'José 東京 👩‍🔬', projectTitle: '<b>literal</b>', notes: '1\r\n2\t3', logoPngBase64: png };

test('literal strings are bounded by Unicode scalars and PNG content is bounded by bytes and dimensions', () => {
  assert.ok(validDocumentLogo(png));
  assert.ok(validDocumentProfile(profile));
  assert.ok(validDocumentProfile({ ...profile, technician: '😀'.repeat(160), logoPngBase64: null }));
  for (const change of [{ technician: '😀'.repeat(161) }, { technician: 'first\nsecond' },
    { notes: 'a\0b' }, { notes: '\ud800' }, { technician: 'x\x7f' }, { projectTitle: null },
    { technician: '\ufffe' }, { projectTitle: '\uffff' }, { notes: '\u{1ffff}' }, { notes: 'a'.repeat(2001) }, { logoPngBase64: png+'\n' }, { extra: 'unexpected' }]) {
    assert.equal(validDocumentProfile({ ...profile, ...change }), false);
  }
  const tooWide = Buffer.from(png,'base64'); tooWide.writeUInt32BE(513,16);
  for (const value of [null, '', 'https://example.test/logo', 'data:image/png;base64,'+png,
    Buffer.from('<svg/>').toString('base64'), Buffer.alloc(131073).toString('base64'),
    tooWide.toString('base64'), Buffer.concat([Buffer.from(png,'base64'),Buffer.from('x')]).toString('base64')]) {
    assert.equal(validDocumentLogo(value), false);
  }
});

test('fresh reads check customer, revision, ETag and profile; exact writes survive lost-response retry', async () => {
  const calls = [];
  const now = '2026-12-02T18:09:10.123456+00:00';
  let answer = { customerId: customer, revision: 6, profile, createdAt: now, updatedAt: now };
  let etag = '"6"';
  const api = new RackClickApi(async (path,init) => {
    calls.push({path,init});
    return Response.json(answer,{ headers: { ETag: etag } });
  });
  api.csrf = 'synthetic'; api.actorId = actor;
  assert.deepEqual(await loadDocumentProfile(api,customer), answer);
  assert.equal(calls[0].path,'/api/v1/customers/'+customer+'/document-profile');
  answer.updatedAt = 'invalid';
  await assert.rejects(loadDocumentProfile(api,customer),e=>e.code==='response_invalid');
  calls.pop();
  answer.updatedAt = now;
  const operation = prepareDocumentProfile(actor,customer,6,profile);
  answer = { ...answer, revision: 7 }; etag = '"7"';
  assert.deepEqual(await saveDocumentProfile(api,operation),answer);
  assert.deepEqual(await saveDocumentProfile(api,operation),answer);
  assert.deepEqual(calls[1],calls[2]);
  assert.equal(calls[1].init.headers['If-Match'],'"6"');
  assert.equal(calls[1].init.headers['X-RackClick-Actor'],actor);
  assert.equal(calls[1].init.body,JSON.stringify(profile));
  etag = '"9"';
  await assert.rejects(saveDocumentProfile(api,operation), e=>e.uncertain && e.code==='response_invalid');
  etag = '"7"'; answer = {...answer,customerId:actor};
  await assert.rejects(loadDocumentProfile(api,customer), e=>e.code==='response_invalid');
  answer = {...answer,customerId:customer,profile:{...profile,technician:'wrong'}};
  await assert.rejects(saveDocumentProfile(api,operation), e=>e.uncertain && e.code==='response_invalid');
  api.actorId = customer;
  const count = calls.length;
  await assert.rejects(saveDocumentProfile(api,operation),e=>e.code==='actor_changed');
  assert.equal(calls.length,count);
});
