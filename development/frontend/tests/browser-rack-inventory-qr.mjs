import assert from 'node:assert/strict';
import path from 'node:path';
import {mkdir,readFile,readdir,writeFile} from 'node:fs/promises';
import {runScenario,poll} from './browser-quince-support.mjs';

await runScenario(async ({first,session,browser,checks,fixture,origin,out,username,password,shot})=>{
  const {customer,rack}=fixture;
  const target=origin+'/#rack/'+customer+'/'+rack;
  async function visit(tab,url) { await tab.send('Page.navigate',{url}); }
  async function rackOpen(tab){
    await tab.wait("!!document.querySelector('#rack-detail-export')",'authorised rack diagram');
    await tab.wait("document.querySelector('.ir-racks button.active')?.textContent.includes('Rack montaje 4U')",'correct rack selected');
  }
  await first.click('[data-customer-id="'+customer+'"]');
  await first.wait('!!document.querySelector(\'[data-rack-id="'+rack+'"] .rc-rack-open\')','rack listed');
  await first.click('[data-rack-id="'+rack+'"] .rc-rack-open');
  await rackOpen(first);
  const download=path.join(out,'downloads');
  await mkdir(download,{recursive:true});
  const {targetInfo}=await first.send('Target.getTargetInfo');
  await browser.send('Browser.setDownloadBehavior',{behavior:'allow',downloadPath:download,browserContextId:targetInfo.browserContextId});
  await first.wait("document.querySelector('[data-download-rack-qr]')?.disabled===false",'QR ready');
  await first.click('[data-download-rack-qr]');
  const name='rackclick-rack-'+rack+'-qr.png';
  const bytes=await poll(async()=>{try{return await readFile(path.join(download,name))}catch{return false}},'QR PNG download');
  assert.equal(bytes.subarray(0,8).toString('hex'),'89504e470d0a1a0a');
  assert.ok(bytes.readUInt32BE(16)>=210 && bytes.readUInt32BE(16)===bytes.readUInt32BE(20));
  await writeFile(path.join(out,'qr-target.json'),JSON.stringify({name,target,width:bytes.readUInt32BE(16)}));
  await first.evaluate("document.querySelector('[data-inventory-rack-qr]').scrollIntoView({block:'center'})");
  await shot(first,'descarga-qr.png');
  checks.push('Scoped label export generated a square PNG in Edge.');
  await first.send('Fetch.enable',{patterns:[{urlPattern:origin+'/api/v1/customers/*/reports/printable/operations/*',requestStage:'Response'}]});
  await first.click('[data-download-rack-qr]');
  const held=await poll(()=>first.paused?.shift(),'last permission check before QR download');
  await first.send('Fetch.fulfillRequest',{requestId:held.requestId,responseCode:403,
    responseHeaders:[{name:'Content-Type',value:'application/json'}],body:Buffer.from('{"code":"forbidden"}').toString('base64')});
  await first.wait("!!document.querySelector('[data-inventory-rack-qr] [role=alert]')",'rejected QR export');
  await first.send('Fetch.disable');
  assert.deepEqual(await readdir(download),[name]);
  checks.push('A simulated denial at the last permission check prevented a second QR download.');
  await first.button('Cerrar sesión');
  await first.wait("!!document.querySelector('[name=username]')",'signed out');
  await visit(first,target);
  await first.wait("!!document.querySelector('[name=username]')",'scan requires login');
  await first.field('[name=username]',username);
  await first.field('[name=password]',password);
  await first.evaluate("document.querySelector('form').requestSubmit()");
  await rackOpen(first);
  assert.equal(await first.evaluate('location.hash'),'');
  checks.push('A signed-out scanner had to log in and reached the scoped rack.');
  const reader=await session('hardware-reader');
  await visit(reader,target);await rackOpen(reader);
  assert.equal(await reader.evaluate("!!document.querySelector('[data-download-rack-qr]')"),false);
  checks.push('A scoped reader opened the rack; export was unavailable without reports.export.');
  const outsider=await session('hardware-qr-outsider');
  await visit(outsider,target);
  await outsider.wait("!!document.querySelector('[data-rack-link-unavailable]')",'inaccessible link');
  assert.equal(await outsider.evaluate("!!document.querySelector('#rack-detail-export,[data-download-rack-qr]')"),false);
  checks.push('The same link reveals no rack to an account without customer access.');
  await visit(reader,origin+'/#rack/'+customer+'/00000000-0000-4000-8000-000000000001');
  await reader.wait("!!document.querySelector('[data-rack-link-unavailable]')",'unknown rack');
  assert.equal(await reader.evaluate("!!document.querySelector('#rack-detail-export')"),false);
  checks.push('Unknown rack and inaccessible customer both give a generic status.');
});
