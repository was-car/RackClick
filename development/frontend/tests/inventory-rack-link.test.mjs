import test from 'node:test';
import assert from 'node:assert/strict';
import {readRackLink, makeRackAddress, rackQrModules} from '../src/inventory-rack-link.ts';

const customer='2a2eb0dc-ae68-4f4f-a7bd-bf08c31f6cb1';
const rack='17f2dd9d-d7f7-4609-ac37-f5a57da95b3a';
test('QR contains exactly the same-origin rack link, with a round trip through its fragment',()=>{
  const url=makeRackAddress('https://rack.example:5443',customer,rack);
  assert.equal(url,'https://rack.example:5443/#rack/'+customer+'/'+rack);
  assert.deepEqual(readRackLink(new URL(url).hash),{customerId:customer,rackId:rack});
  const matrix=rackQrModules('https://rack.example:5443',customer,rack);
  assert.ok(matrix.length>=21 && matrix.length%4===1 && matrix.every(row=>row.length===matrix.length));
  assert.ok(matrix.every(row=>row.every(bit=>typeof bit==='boolean')));
});
test('malformed fragments, unknown formats and empty IDs never select a customer or a rack',()=>{
  for(const hash of ['', '#rack/'+customer, '#rack/'+customer+'/'+rack+'?to=elsewhere','#rack/'+customer+'/%2f'+rack,
      '#rack/'+customer+'/00000000-0000-0000-0000-000000000000','#https://other.invalid']) assert.equal(readRackLink(hash),null);
});
test('the maker accepts only an origin, plain HTTPS or HTTP loopback and two UUIDs',()=>{
  for(const origin of ['https://u:p@rack.example','http://rack.example','https://rack.example/path','https://rack.example?q=1','https://rack.example/#hi','file:///c:/','otpauth://totp/foo']) {
    assert.throws(()=>makeRackAddress(origin,customer,rack));
  }
  assert.throws(()=>makeRackAddress('https://rack.example',customer,'data'));
  assert.ok(makeRackAddress('http://127.0.0.1:12345',customer,rack).startsWith('http://127.0.0.1:12345/#rack/'));
});
