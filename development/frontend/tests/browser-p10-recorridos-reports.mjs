import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {mkdir,readFile,writeFile} from 'node:fs/promises';
import path from 'node:path';
import {infrastructure,poll,runScenario,snapshot} from './browser-quince-support.mjs';
import {inventoryWords} from '../src/inventory-words.ts';
import {printWords} from '../src/inventory-print-words.ts';
import {rc9ExcelWords} from '../src/inventory-rc9-excel-words.ts';

const reportTitles = {es:'Informe de rack · tablas',de:'Rackbericht · Tabellen',en:'Rack report · tables'};
const headings = {es:'Equipos',de:'Geräte',en:'Devices'};
const excelHeaders = [
  ['Name','Preset','Size (U)','Ports','Connected','Icon','Color'],
  ['From Device','From Port#','From Type','From Label','To Device','To Port#','To Type','To Label','Cable/Note','Cross-Rack','Color','Created'],
  ['Property','Value']
];

await runScenario(async ({first,session,browser,checks,fixture,out,origin,shot,responses}) => {
  const {customer,rackA,literalRack} = fixture;
  const second = await session('move-second');
  const actor = await second.evaluate("fetch('/api/v1/me').then(r=>r.json()).then(x=>x.user.id)");
  const downloads = path.join(out,'downloads');
  await mkdir(downloads);
  const context = (await first.send('Target.getTargetInfo')).targetInfo.browserContextId;
  await browser.send('Browser.setDownloadBehavior',{behavior:'allow',downloadPath:downloads,browserContextId:context});
  const rows = {};

  async function download(resource, selector, lang, family) {
    await first.send('Fetch.enable',{patterns:[{urlPattern:origin+'/api/v1/customers/'+customer+'/reports/'+resource,requestStage:'Response'}]});
    let response;
    try {
      await first.click('[data-'+selector+'-generate]');
      const request = await poll(()=>first.paused?.shift(), 'response for '+resource);
      assert.equal(request.responseStatusCode,200);
      const body = await first.send('Fetch.getResponseBody',{requestId:request.requestId});
      response = JSON.parse(body.base64Encoded?Buffer.from(body.body,'base64').toString('utf8'):body.body);
      await first.send('Fetch.continueRequest',{requestId:request.requestId});
    } finally { await first.send('Fetch.disable'); }
    await first.wait(`!!document.querySelector('[data-${selector}-download]')`, 'explicit download');
    await first.click('[data-'+selector+'-download]');
    const bytes = await poll(async()=>{
      try {
        const file=await readFile(path.join(downloads,response.report.filename));
        if (createHash('sha256').update(file).digest('hex') === response.report.sha256) return file;
      } catch {}
    },'saved bytes match generated report');
    const summary = await first.evaluate(`(() => {
      const doc = new DOMParser().parseFromString(${JSON.stringify(bytes.toString('utf8'))},'text/html');
      return {lang:doc.documentElement.lang, title:doc.querySelector('h1')?.textContent,
        sections:[...doc.querySelectorAll('h2')].map(e=>e.textContent),
        tables:[...doc.querySelectorAll('table')].map(t=>[...t.querySelectorAll('th')].map(h=>h.textContent)),
        literal:doc.body.textContent.includes(${JSON.stringify(literalRack)})}
    })()`);
    assert.ok(summary.literal);
    if (family==='print') {
      assert.equal(summary.lang,lang);
      assert.equal(summary.title,reportTitles[lang]);
      assert.ok(summary.sections.includes(headings[lang]));
    } else assert.deepEqual(summary.tables,excelHeaders);
    return {sha256:response.report.sha256,bytes:bytes.length,literalRackPreserved:summary.literal,...(
      family==='print'?{title:summary.title,devicesHeading:headings[lang]}:{columnHeadings:summary.tables})};
  }

  for (const language of Object.keys(reportTitles)) {
    const inv = inventoryWords[language], print = printWords[language], excel = rc9ExcelWords[language];
    await first.wait("document.querySelector('.rc-settings select')?.disabled === false",'settings enabled');
    await first.field('.rc-settings select',language);
    await first.wait(`document.documentElement.lang === "${language}" && !document.querySelector('.rc-settings select').disabled`,'language persisted');
    await infrastructure(first);
    await first.click('[data-print-toggle]');
    await first.field('[data-print-rack]',rackA);
    await first.field('[data-print-language]',language);
    assert.equal(await first.evaluate("document.querySelector('[data-print-generate]').textContent"),print.generate);
    const printed = await download('printable','print',language,'print');
    await first.click('[data-rc9-excel-toggle]');
    await first.field('[data-rc9-excel-rack]',rackA);
    assert.equal(await first.evaluate("document.querySelector('[data-rc9-excel-format]').textContent"),excel.format);
    assert.equal(await first.evaluate("document.querySelector('[data-rc9-excel-generate]').textContent"),excel.generate);
    const sheet = await download('xls-html','rc9-excel',language,'xls');

    // Keep the first operator's draft open while the other account commits a location note on the same rack.
    await first.click('[data-rack-id="'+rackA+'"] .rc-inline-buttons button:first-child');
    await first.wait("!!document.querySelector('dialog[open] [name=location]')",'rack edit');
    const draft = 'P10 · O\'Brian · Nürnberg 東京';
    await first.field('dialog[open] [name=location]',draft);
    const revision = (await snapshot(first)).revision;
    const writes = responses.filter(r=>r.path.endsWith('/commands')&&r.status===412).length;
    const rival = await second.evaluate(`(async()=>{
      const base='/api/v1/customers/'+${JSON.stringify(customer)};
      const me=await (await fetch('/api/v1/me')).json();
      const r=await fetch(base+'/commands',{method:'POST',
        headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,'If-Match':'"${revision}"','Idempotency-Key':crypto.randomUUID()},
        body:JSON.stringify({type:'rack.update',payload:{id:${JSON.stringify(rackA)},name:${JSON.stringify(literalRack)},sizeU:12,
          location:${JSON.stringify('Remote '+language)}}})});
      return {status:r.status,sameActor:me.user.id===${JSON.stringify(actor)}};
    })()`);
    assert.deepEqual(rival,{status:200,sameActor:true});
    await first.evaluate("document.querySelector('dialog[open] form').requestSubmit()");
    await first.wait("!!document.querySelector('dialog[open] [role=alert]')", 'conflict alert');
    assert.equal(await first.evaluate("document.querySelector('dialog[open] [role=alert]').textContent"),inv.conflict);
    assert.equal(await first.evaluate("document.querySelector('dialog[open] [name=location]').value"),draft);
    assert.equal(await first.evaluate("document.querySelector('dialog[open] button[type=submit]').disabled"),true);
    assert.equal(responses.filter(r=>r.path.endsWith('/commands')&&r.status===412).length,writes+1);
    if (language==='de') await shot(first,'conflicto-de.png');
    await first.button(inv.reload);
    await first.wait("!document.querySelector('dialog[open] [role=alert]')", 'refreshed revision');
    assert.equal(await first.evaluate("document.querySelector('dialog[open] [name=location]').value"),draft);
    const after=await snapshot(first);
    assert.equal(after.revision,revision+1);
    assert.equal(after.racks.find(r=>r.id===rackA).location,'Remote '+language);
    await first.button(inv.cancel);
    await first.click('.ir-all-clients');
    rows[language] = {printed,sheet,conflict:{status:412,message:inv.conflict,draftPreserved:true,remoteValueUnchanged:true}};
    checks.push(language+' – printable output, 21 fixed XLS-HTML headings, genuine 412 and preserved Unicode draft');
  }
  await writeFile(path.join(out,'paths.json'),JSON.stringify(rows,null,2)+'\n');
});
