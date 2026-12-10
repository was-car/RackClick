import assert from 'node:assert/strict';
import path from 'node:path';
import {readFile,readdir,writeFile} from 'node:fs/promises';
import {runScenario,poll} from './browser-quince-support.mjs';

await runScenario(async ({first,browser,session,fixture,checks,out,origin})=>{
  async function rack(tab,rackId=fixture.mixedRack){
    await tab.wait("!!document.querySelector('.ir-client-cards')",'customers');
    await tab.click('[data-customer-id="'+fixture.customer+'"]');
    const tile='[data-rack-id="'+rackId+'"] .rc-rack-open';
    await tab.wait('!!document.querySelector('+JSON.stringify(tile)+')','mixed rack');
    await tab.click(tile);
    await tab.wait("!!document.querySelector('#rack-detail-export [data-devid]')",'actual rack equipment');
  }
  await rack(first);
  const {targetInfo}=await first.send('Target.getTargetInfo');
  await browser.send('Browser.setDownloadBehavior',{behavior:'allow',browserContextId:targetInfo.browserContextId,downloadPath:path.resolve(out)});
  async function panel(){
    await first.click('[data-rack-png-toggle]');
    await first.wait("!!document.querySelector('[data-rack-png-download]') && !document.querySelector('[data-rack-png-download]').disabled",'PNG action');
  }
  await panel();
  const sizes=await first.evaluate("(()=>{const e=document.getElementById('rack-detail-export'),r=e.getBoundingClientRect();return [Math.ceil(Math.max(e.scrollWidth,r.width)),Math.ceil(Math.max(e.scrollHeight,r.height))]})()");
  const images=[];
  async function download(mode,face){
    await first.field('[data-rack-png-mode]',mode);
    await first.click('[data-rack-png-download]');
    await first.wait("!!document.querySelector('[data-rack-png-status=done]')",'PNG download approved');
    const filename=await poll(async()=>(await readdir(out)).find(name=>name.startsWith('rackclick-'+fixture.mixedRack+'-'+face+'-')&&name.endsWith('-'+mode+'.png')),'PNG file');
    const bytes=await readFile(path.join(out,filename));
    assert.equal(bytes.subarray(0,8).toString('hex'),'89504e470d0a1a0a');
    const [width,height]=[bytes.readUInt32BE(16),bytes.readUInt32BE(20)];
    if(face==='front')assert.deepEqual([width,height],sizes.map(n=>n*(mode==='standard'?3:4)));
    const pixels=await first.evaluate(`(async()=>{const image=await createImageBitmap(new Blob([Uint8Array.from(atob(${JSON.stringify(bytes.toString('base64'))}),ch=>ch.charCodeAt(0))],{type:'image/png'}));const canvas=document.createElement('canvas');canvas.width=160;canvas.height=120;const c=canvas.getContext('2d');c.drawImage(image,0,0,160,120);image.close();const data=c.getImageData(0,0,160,120).data;let transparent=0,opaque=0;const colors=new Set();for(let i=0;i<data.length;i+=4){if(data[i+3]===0)transparent++;if(data[i+3]===255){opaque++;colors.add(data[i]*65536+data[i+1]*256+data[i+2]);}}const middle=4*(45*160),right=middle+4*159;const marginMatches=data.subarray(middle,middle+4).every((v,i)=>v===data[right+i]);return {transparent,opaque,colors:colors.size,marginMatches};})()`);
    assert.ok(pixels.colors>25&&pixels.opaque>500,'visible detail');
    assert.ok(pixels.marginMatches,'the complete right margin of the rack stays in the PNG');
    if(mode==='transparent')assert.ok(pixels.transparent>0,'transparent rack perimeter');else assert.equal(pixels.transparent,0);
    images.push({mode,face,width,height,bytes:bytes.length,...pixels});
  }
  for(const mode of ['standard','hd','transparent'])await download(mode,'front');
  await first.click('.ir-face-switch [data-face=rear]');
  await panel();
  await download('standard','rear');
  checks.push('Edge saved and decoded the actual NAS rack front at 3×, 4× and 4× with alpha, and the rear at 3×; both faces contain visual detail.');
  await first.send('Fetch.enable',{patterns:[{urlPattern:origin+'/api/v1/customers/*/reports/printable/operations/*',requestStage:'Response'}]});
  await first.click('[data-rack-png-download]');
  const held=await poll(()=>first.paused?.shift(),'final receipt');
  await first.send('Fetch.fulfillRequest',{requestId:held.requestId,responseCode:403,responseHeaders:[{name:'Content-Type',value:'application/json'}],body:Buffer.from('{"code":"forbidden"}').toString('base64')});
  await first.send('Fetch.disable');
  await first.wait("!!document.querySelector('[data-rack-png-status=failed]')",'revoked final check');
  assert.equal((await readdir(out)).filter(n=>n.endsWith('.png')).length,4);
  first.paused=[];
  await first.send('Fetch.enable',{patterns:[{urlPattern:origin+'/api/v1/customers/*/reports/printable/operations/*',requestStage:'Response'}]});
  await first.click('[data-rack-png-download]');
  const delayed=await poll(()=>first.paused?.shift(),'held rack receipt');
  await first.click('.ir-all-clients');
  await first.wait("!document.querySelector('[data-rack-png-panel]')",'left customer');
  try {await first.send('Fetch.continueRequest',{requestId:delayed.requestId});}catch{/* scope change aborts the HTTP request */}
  await first.send('Fetch.disable');
  assert.equal((await readdir(out)).filter(n=>n.endsWith('.png')).length,4);
  checks.push('Navigating away while the final authorised receipt is held cancels the download.');
  if(fixture.tallRack){
    await rack(first,fixture.tallRack);await panel();
    const actualHeight=await first.evaluate("(()=>{const e=document.getElementById('rack-detail-export');return Math.ceil(Math.max(e.scrollHeight,e.getBoundingClientRect().height));})()");
    assert.ok(actualHeight>1000,'longer than the browser viewport');
    await first.click('[data-rack-png-download]');
    await first.wait("!!document.querySelector('[data-rack-png-status=done]')",'long rack approved');
    const name=await poll(async()=>(await readdir(out)).find(n=>n.startsWith('rackclick-'+fixture.tallRack+'-')&&n.endsWith('.png')),'long rack download');
    const bytes=await readFile(path.join(out,name));
    const width=bytes.readUInt32BE(16),height=bytes.readUInt32BE(20);
    assert.equal(height,actualHeight*3);
    images.push({mode:'standard',face:'front',rackSizeU:42,deviceCount:11,width,height,bytes:bytes.length});
    checks.push('42U rack with eleven devices: the PNG includes all rows beyond the 1000 CSS pixel viewport at the documented 3× scale.');
  }
  const reader=await session('hardware-reader');
  await rack(reader);
  assert.equal(await reader.evaluate("!!document.querySelector('[data-rack-png-toggle]')"),false);
  checks.push('A denied final receipt holds back a fifth file; a separate inventory-only session can view the rack and has no PNG export control.');
  await writeFile(path.join(out,'png-measurements.json'),JSON.stringify(images,null,2));
});
