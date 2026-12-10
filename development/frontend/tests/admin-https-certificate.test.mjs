import test from 'node:test';
import assert from 'node:assert/strict';
import { RackClickApi } from '../src/api.ts';
import { httpsCertificateAllowed, readHttpsCertificate } from '../src/admin-https-certificate.ts';
import { httpsCertificateWords } from '../src/https-certificate-words.ts';

const actor = '12345678-1234-1234-1234-123456789abc';
const origin = 'https://127.0.0.1:43872';
const certificate = {
  subject: '', issuer: 'CN=RackClick <lab>', notBeforeUtc: '2026-10-01T10:00:00+00:00',
  notAfterUtc: '2027-10-01T10:00:00Z', fingerprintSha256: 'AB'.repeat(32), keyAlgorithm: 'RSA'
};
function apiFor(payload, status = 200) {
  const api = new RackClickApi(async (path, init) => {
    assert.equal(path, '/api/v1/admin/https-certificate');
    assert.equal(init.method ?? 'GET', 'GET');
    assert.equal(init.cache, 'no-store');
    assert.equal(init.body, undefined);
    return Response.json(payload, {status});
  });
  api.actorId = actor;
  return api;
}

test('only both global capabilities expose the dashboard entry', () => {
  const capabilities = ['security.manage', 'systemhaus.manage'];
  for (const granted of [[], ...capabilities.map(c => [c]), capabilities]) {
    const session = {permissions: {systemhausCapabilities: granted, customers: [{customerId: 'c', capabilities}]}};
    assert.equal(httpsCertificateAllowed(session), granted.length === 2);
  }
  assert.equal(httpsCertificateAllowed(null), false);
});

for (const status of ['valid','expired','notYetValid','unavailable','http']) {
  test('reads certificate status ' + status, async () => {
    const payload = {origin: status === 'http' ? 'http://localhost:5000' : origin, status, certificate: ['unavailable','http'].includes(status) ? null : certificate};
    assert.deepEqual(await readHttpsCertificate(apiFor(payload), actor), payload);
  });
}

test('rejects inconsistent or malformed metadata', async () => {
  for (const patch of [{status: 'active'}, {certificate: null}, {status: 'http'}, {status: 'unavailable'},
      {origin: 'javascript:example'}, {labOperatorAvailable: 'true'}, {certificate: {...certificate, fingerprintSha256: 'x'}},
      {certificate: {...certificate, notBeforeUtc: 'yesterday'}}]) {
    await assert.rejects(readHttpsCertificate(apiFor({origin, status: 'valid', certificate, ...patch}), actor), {code: 'response_invalid'});
  }
});

test('preserves explicit lab operator availability and offers complete ES/DE/EN labels', async () => {
  for (const labOperatorAvailable of [false, true]) {
    const data = await readHttpsCertificate(apiFor({origin, status: 'valid', certificate, labOperatorAvailable}), actor);
    assert.equal(data.labOperatorAvailable, labOperatorAvailable);
  }
  for (const words of Object.values(httpsCertificateWords)) {
    assert.deepEqual(Object.keys(words).sort(), Object.keys(httpsCertificateWords.en).sort());
    assert.ok(Object.values(words).every(text => text.length > 0));
  }
});

test('propagates denied or expired sessions and rejects a different signed-in actor', async () => {
  for (const status of [401,403]) {
    await assert.rejects(readHttpsCertificate(apiFor({error: 'denied'}, status), actor), {status});
  }
  await assert.rejects(readHttpsCertificate(apiFor(null), 'another-account'), {code: 'actor_changed'});
});
