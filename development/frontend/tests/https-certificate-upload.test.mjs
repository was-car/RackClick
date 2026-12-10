import test from 'node:test';
import assert from 'node:assert/strict';
import { RackClickApi } from '../src/api.ts';
import * as cert from '../src/admin-https-certificate.ts';

const actor='62999784-4bf1-47c6-8194-94b6edcc593c';
const op='34657525-50ec-4d4a-9b3b-b4dd2ca908bc';
const active='ab'.repeat(32), candidate='fe'.repeat(32);
const preview={activeSha256:active,candidateSha256:candidate,expiresUtc:'2027-01-01T10:00:00Z',
  subject:'CN=<laboratorio>',issuer:'CN=Emisor',notBeforeUtc:'2026-01-01T10:00:00Z'};
const pfx=new File([Uint8Array.of(48,50,51)],'laboratorio.p12');
function apiFor(replies) {
  const calls=[];
  const api=new RackClickApi(async(url,init)=>{
    calls.push({url,init}); const reply=replies.shift(); assert.ok(reply,'unexpected request');
    return Response.json(reply,{status:url.endsWith('/apply')?202:200});
  });
  api.csrf='fixture-token';api.actorId=actor;
  return {api,calls};
}

test('rejects public-only, empty and oversized files before reading', async()=>{
  const {api,calls}=apiFor([]);
  for(const [file,password,code] of [
    [new File(['x'],'hoja.cer'),'p','pfx_file_type'],[new File([],'a.pfx'),'p','pfx_size_invalid'],
    [new File([new Uint8Array(1048577)],'a.pfx'),'p','pfx_size_invalid'],[pfx,'','pfx_password_required']
  ]) await assert.rejects(cert.previewHttpsCertificate(api,actor,file,password),{code});
  assert.equal(calls.length,0);
});

test('previews and explicitly applies the same file with CSRF and both pinned identities',async()=>{
  const {api,calls}=apiFor([preview,{operationId:op,status:'pending'},{operationId:op,status:'applied',code:'https_verified',activeSha256:candidate}]);
  const inspected=await cert.previewHttpsCertificate(api,actor,pfx,'file-secret');
  assert.deepEqual(inspected,preview);
  await cert.applyHttpsCertificate(api,actor,pfx,'file-secret',inspected,'account-secret',op);
  const result=await cert.readCertificateOperation(api,actor,op,candidate);
  assert.equal(result.status,'applied');
  assert.deepEqual(calls.map(c=>c.url),['/api/v1/admin/https-certificate/preview','/api/v1/admin/https-certificate/apply','/api/v1/admin/https-certificate/operations/'+op]);
  assert.deepEqual(JSON.parse(calls[0].init.body),{pfxBase64:'MDIz',password:'file-secret'});
  assert.deepEqual(JSON.parse(calls[1].init.body),{pfxBase64:'MDIz',password:'file-secret',
    expectedActiveSha256:active,expectedCandidateSha256:candidate,accountPassword:'account-secret',operationId:op});
  for(const {init} of calls.slice(0,2)) assert.equal(init.headers['X-RackClick-CSRF'],'fixture-token');
  assert.equal(calls[2].init.body,undefined);
});

test('rejects an incorrect preview, another receipt and an unverified applied fingerprint',async()=>{
  for(const patch of [{activeSha256:'?'},{candidateSha256:null},{expiresUtc:'bad'}]) {
    const {api}=apiFor([{...preview,...patch}]);
    await assert.rejects(cert.previewHttpsCertificate(api,actor,pfx,'p'),{code:'response_invalid'});
  }
  for(const patch of [{operationId:actor},{activeSha256:active},{code:'started'}]) {
    const {api}=apiFor([{operationId:op,status:'applied',code:'https_verified',activeSha256:candidate,...patch}]);
    await assert.rejects(cert.readCertificateOperation(api,actor,op,candidate),{code:'response_invalid'});
  }
});

test('preserves a valid preview from an operator that omits optional public metadata',async()=>{
  const partial={...preview,subject:null,issuer:null,notBeforeUtc:null};
  const {api}=apiFor([partial]);
  assert.deepEqual(await cert.previewHttpsCertificate(api,actor,pfx,'p'),partial);
});

test('refuses another actor, including an identity change while reading the file',async()=>{
  const {api,calls}=apiFor([]);
  await assert.rejects(cert.previewHttpsCertificate(api,'other',pfx,'p'),{code:'actor_changed'});
  const slow=new File(['synthetic'],'race.pfx');
  slow.arrayBuffer=async()=>{api.actorId='other';return new ArrayBuffer(9);};
  await assert.rejects(cert.previewHttpsCertificate(api,actor,slow,'p'),{code:'actor_changed'});
  assert.equal(calls.length,0);
});
