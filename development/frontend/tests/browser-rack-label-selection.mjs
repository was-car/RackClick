import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {writeFile} from 'node:fs/promises';
import path from 'node:path';
import {fixture, infrastructure, poll, runScenario} from './browser-quince-support.mjs';

await runScenario(async ({first, origin, out, checks, shot}) => {
  await infrastructure(first);
  await first.click('[data-rack-id="'+fixture.rackA+'"] .rc-rack-open');
  await first.wait("!!document.querySelector('[data-rack-label-shortcut]:not(:disabled)')", 'rack label shortcut');
  await first.click('[data-rack-label-shortcut]');
  const selected=()=>first.evaluate("[...document.querySelectorAll('[data-print-label-rack]:checked')].map(e=>e.dataset.printLabelRack).sort()");
  const all=await first.evaluate("[...document.querySelectorAll('[data-print-label-rack]')].map(e=>e.dataset.printLabelRack)");
  assert.equal(all.length,fixture.labelRackCount);
  assert.equal(await first.evaluate("document.querySelector('[data-print-kind]').value"),'rackLabels');
  assert.deepEqual(await selected(),[fixture.rackA]);
  async function generate(name, ids) {
    await first.send('Fetch.enable',{patterns:[{urlPattern:origin+'/api/v1/customers/'+fixture.customer+'/reports/printable',requestStage:'Response'}]});
    await first.click('[data-print-generate]');
    const paused=await poll(()=>first.paused?.shift(),'label response');
    assert.equal(paused.responseStatusCode,200);
    const body=await first.send('Fetch.getResponseBody',{requestId:paused.requestId});
    await first.send('Fetch.continueRequest',{requestId:paused.requestId});
    await first.send('Fetch.disable');
    const receipt=JSON.parse(body.base64Encoded?Buffer.from(body.body,'base64').toString('utf8'):body.body).report;
    await first.wait("document.querySelector('[data-print-status]')?.dataset.printStatus==='confirmed'",'confirmed receipt');
    assert.deepEqual(receipt.rackIds,ids.slice().sort());
    const bytes=Buffer.from(receipt.contentBase64,'base64');
    assert.equal(createHash('sha256').update(bytes).digest('hex'),receipt.sha256);
    const html=bytes.toString('utf8');
    assert.equal(html.match(/class="ir-label-title"/g)?.length,ids.length);
    // Keep the host's Trusted Types policy in effect; inspect the downloaded
    // supplier format in Node, without inserting report HTML into the app.
    const blocks=html.split('<div class="ir-label-title">').slice(1);
    for (const [i,raw] of blocks.entries()) {
      const block=raw.split('</section>',1)[0].replace(/&#x([a-f0-9]+);/gi,(_,hex)=>String.fromCodePoint(parseInt(hex,16)));
      const positions=['RACK: ','ir-label-location','ir-label-info','Equipos',' U','Conexiones','ir-label-id',receipt.rackIds[i],'ir-label-footer','RackClick |','Revisión fuente'].map(s=>block.indexOf(s));
      assert.ok(positions.every((p,j)=>p>=0&&(!j||p>positions[j-1])),name+' field sequence '+JSON.stringify(positions));
    }
    await writeFile(path.join(out,name+'.html'),bytes);
  }
  if(all.length<=64) {
    await generate('single',[fixture.rackA]);
    await first.click('[data-label-all]');
    assert.deepEqual(await selected(),all.slice().sort());
    await generate('all',all);
    await first.click('[data-back-to-racks]');
    assert.ok(await first.evaluate("!!document.querySelector('[data-rack-label-shortcut]')"));
    assert.deepEqual(await selected(),all.slice().sort());
    await first.click('[data-label-clear]');
    assert.deepEqual(await selected(),[]);
    assert.equal(await first.evaluate("document.querySelector('[data-print-generate]').disabled"),true);
    checks.push('Direct active-rack and all-rack receipts; clearing disables generation; returning to racks preserves customer, rack and selection.');
  } else {
    assert.equal(await first.evaluate("!!document.querySelector('[data-label-all]')"),false);
    await first.field('[data-label-batch]','0');
    assert.deepEqual(await selected(),all.slice(0,64).sort());
    assert.equal(await first.evaluate("document.querySelectorAll('[data-print-label-rack]:disabled').length"),all.length-64);
    await generate('batch-1',all.slice(0,64));
    await first.field('[data-label-batch]','64');
    assert.deepEqual(await selected(),all.slice(64).sort());
    await generate('batch-2',all.slice(64));
    await shot(first,'labels-lote.png');
    checks.push('65 racks in two disjoint batches, 64 and 1; counts, disabled 65th checkbox, both receipts, label content and order match.');
  }
});
