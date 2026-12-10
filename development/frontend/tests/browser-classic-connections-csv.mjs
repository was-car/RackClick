import assert from 'node:assert/strict';
import path from 'node:path';
import {readFile,readdir} from 'node:fs/promises';
import {runScenario,poll} from './browser-quince-support.mjs';

await runScenario(async ({first,browser,fixture,out,origin,checks})=>{
  const {targetInfo}=await first.send('Target.getTargetInfo');
  await browser.send('Browser.setDownloadBehavior',{behavior:'allow',browserContextId:targetInfo.browserContextId,downloadPath:path.resolve(out)});
  await first.wait("!!document.querySelector('.ir-client-cards')",'home');
  await first.click('[data-customer-id="'+fixture.customer+'"]');
  await first.wait("!!document.querySelector('[data-print-toggle]')",'print actions');
  await first.click('[data-print-toggle]');await first.click('[data-graphic-reports] summary');
  assert.equal(await first.evaluate("!!document.querySelector('[data-classic-connections-csv]')"),false);
  await first.field('[data-graphic-layout]','classic');
  async function get(id){
    await first.click('[data-classic-connections-csv]');
    await first.wait("!!document.querySelector('[data-classic-csv-status=done]')",'classic CSV completed');
    const name=await poll(async()=>(await readdir(out)).find(n=>n.startsWith('rackclick-classic-'+id)&&n.endsWith('.csv')),'CSV on disk');
    const bytes=await readFile(path.join(out,name));
    assert.equal(bytes.subarray(0,3).toString('hex'),'efbbbf');return bytes.subarray(3).toString('utf8');
  }
  const project=await get(fixture.customer);
  assert.match(project,/^"Rack","From Device","From Port#","From Type","To Device","To Port#","To Type","Cable\/Note","Cross-Rack","Patch Status","Created"\n/);
  assert.equal(project.split('\n').length,5);
  assert.ok(project.includes('"Rack A → Rack B"')&&project.includes('"🧪 Tested"'));
  assert.ok(project.includes('"\'=1+1"')&&project.includes('"📋 Planned","2026-03-01T04:05:06.789Z"'));
  assert.ok(project.includes('Sala: Sala homónima 東京 ['+fixture.roomA+']'));
  await first.field('[data-graphic-scope]','rack');
  await first.field('[data-graphic-rack]',fixture.rackA);
  const rack=await get(fixture.rackA);
  assert.ok(rack.startsWith('"From Device","From Port#"'));assert.equal(rack.split('\n').length,4);
  assert.ok(rack.includes('"→ Rack B"')&&rack.includes('"→ Sala: Sala homónima 東京 ['+fixture.roomA+']"'));
  assert.ok(!rack.includes('Room literal <img> Ω'));
  checks.push('Direct GUI downloads: client 11 columns and four connections, rack 10 columns and three incident connections. Correct remote rack, room, literal created timestamp, classic patch labels, quoted UTF-8 BOM and protected formula.');
  first.paused=[];
  await first.send('Fetch.enable',{patterns:[{urlPattern:origin+'/api/v1/customers/*/reports/operations/*',requestStage:'Response'}]});
  await first.click('[data-classic-connections-csv]');
  const held=await poll(()=>first.paused?.shift(),'last permission check');
  await first.send('Fetch.fulfillRequest',{requestId:held.requestId,responseCode:403,responseHeaders:[{name:'Content-Type',value:'application/json'}],body:Buffer.from('{"code":"forbidden"}').toString('base64')});
  await first.send('Fetch.disable');
  await first.wait("!!document.querySelector('[data-classic-csv-status=failed]')",'final permission refusal');
  assert.equal((await readdir(out)).filter(n=>n.endsWith('.csv')).length,2);
  checks.push('Denied final receipt prevents the third CSV download.');
});
