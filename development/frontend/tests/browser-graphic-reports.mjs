import assert from 'node:assert/strict';
import path from 'node:path';
import {writeFile,readFile} from 'node:fs/promises';
import {pathToFileURL} from 'node:url';
import {runScenario,poll} from './browser-quince-support.mjs';

await runScenario(async({first,session,fixture,checks,out,shot,origin})=>{
  async function enter(tab,rack){
    await tab.wait("!!document.querySelector('[data-customer-id]')",'customer list');
    await tab.click('[data-customer-id="'+fixture.customer+'"]');
    if(rack){await tab.wait("!!document.querySelector('[data-rack-id]')",'rack list');await tab.click('[data-rack-id="'+fixture.mixedRack+'"] button');await tab.wait("!!document.getElementById('rack-detail-export')",'rack surface');}
    await tab.wait("!!document.querySelector('[data-print-toggle]')",'inventory print panel');
    await tab.click('[data-print-toggle]');
    await tab.click('[data-graphic-reports] summary');
  }
  const frame="document.querySelector('[data-graphic-view]')?.contentDocument";
  async function preview(tab,layout,scope,language,audit){
    await tab.field('[data-print-language]',language);
    await tab.field('[data-graphic-layout]',layout);
    await tab.field('[data-graphic-scope]',scope);
    if(audit)await tab.click('[data-graphic-history]');
    await tab.click('[data-graphic-open]');
    await poll(async()=>{
      const state=await tab.evaluate("({error:document.querySelector('[data-graphic-error]')?.dataset.graphicError,ready:"+frame+"?.body.dataset.graphicLayout})");
      if(state.error)return 'error';return state.ready===layout;
    },'receipt-backed '+layout+' '+scope,90000);
    assert.equal(await tab.evaluate("document.querySelector('[data-graphic-error]')?.dataset.graphicError||null"),null);
    assert.equal(await tab.evaluate(frame+".documentElement.lang"),language);
    assert.equal(await tab.evaluate(frame+".querySelectorAll('script,iframe,object').length"),0);
    assert.equal(await tab.evaluate(frame+".querySelectorAll('[data-graphic-section=views] img[src^=\"data:image/svg+xml;base64,\"]').length"),2);
    if(scope==='client'){
      const mounted=await tab.evaluate(frame+".querySelector('[data-mounted-diagram] li ul li')?.textContent");
      assert.ok(mounted?.includes('Synthetic desktop-firewall-6')&&mounted.includes('main'));
    }
    assert.equal(await tab.evaluate(frame+".querySelectorAll('[data-graphic-section=views] img[src^=\"data:image/png;base64,\"]').length"),layout==='classic'&&scope==='rack'?1:0);
    assert.equal(await tab.evaluate("!!"+frame+".querySelector('[data-graphic-section=history]')"),audit);
    assert.equal(await tab.evaluate(frame+".querySelectorAll('[data-graphic-section=technical]').length"),layout==='classic'?1:0);
    if(layout==='classic'){
      const sheet=await tab.evaluate(frame+".querySelector('[data-graphic-section=technical]').innerText");
      for(const field of ['RC-P07-0123','Équipe Ω','192.0.2.19','v1.1','<b>literal p07</b>'])assert.ok(sheet.includes(field),field);
      const legend=await tab.evaluate(frame+".querySelector('[data-graphic-section=legend]').innerText");
      for(const field of ['#3200bf','#ab560d',language==='en'?'Tested':'Probado',language==='en'?'Planned':'Planificado'])
        assert.ok(legend.includes(field),field);
    }
    const connections=await tab.evaluate(frame+".querySelector('[data-report-section=connections]').innerText");
    for (const endpoint of ['NAS legacy preservado','Synthetic desktop-firewall-6','Dose Δ'])assert.ok(connections.includes(endpoint),endpoint);
    const html=await tab.evaluate("document.querySelector('[data-graphic-view]').srcdoc");
    await writeFile(path.join(out,layout+'-'+scope+'-'+language+'.html'),html);
    return html;
  }
  await enter(first,true);
  for(const [layout,scope,language] of [['modern','client','es'],['modern','rack','de'],['classic','client','en'],['classic','rack','es']]){
    const html=await preview(first,layout,scope,language,false);
    assert.ok(html.includes('NAS legacy preservado'));
    if(layout==='classic'&&scope==='rack')await shot(first,'classic-rack.png');
    await first.click('[data-graphic-download]');
    await first.wait("!document.querySelector('[data-graphic-open]').disabled",'download rechecked');
    assert.equal(await first.evaluate("!!document.querySelector('[data-graphic-error]')"),false);
    await first.click('[data-graphic-back]');
    assert.equal(await first.evaluate("!!document.getElementById('rack-detail-export') && !document.querySelector('[data-graphic-view]')"),true);
    checks.push(layout+' '+scope+' '+language+': opened, passive graphics, download rechecked, returned to the same rack');
  }
  const reader=await session('hardware-reader');await enter(reader,false);
  await reader.field('[data-graphic-layout]','classic');
  assert.equal(await reader.evaluate("!!document.querySelector('[data-graphic-history]')"),false);
  assert.equal(await reader.evaluate("fetch('/api/v1/admin/audit?limit=50&resourceId="+fixture.customer+"').then(r=>r.status)"),403);
  await preview(first,'classic','client','es',true);
  await writeFile(path.join(out,'revoke.request'),'1');
  await poll(async()=>{try{return await readFile(path.join(out,'revoked.ok'),'utf8')==='1';}catch{return false;}},'revoke test grant');
  await first.click('[data-graphic-download]');
  await first.wait("!!document.querySelector('[data-graphic-error]') && !document.querySelector('[data-graphic-view]')",'revoked audit closes preview and blocks download');
  checks.push('Export-only user cannot see or read audit. Revoking security.manage after preview prevents download and clears the previously visible report.');
  await preview(reader,'modern','client','en',false);
  reader.paused=[];
  await reader.send('Fetch.enable',{patterns:[{urlPattern:origin+'/api/v1/customers/'+fixture.customer+'/document-profile',requestStage:'Response'}]});
  await reader.click('[data-graphic-download]');
  const held=await poll(()=>reader.paused.shift(),'inventory revision held after per-face receipt checks');
  await writeFile(path.join(out,'revoke-export.request'),'1');
  await poll(async()=>{try{return await readFile(path.join(out,'export-revoked.ok'),'utf8')==='1';}catch{return false;}},'revoke test export at the final gate');
  await reader.send('Fetch.continueRequest',{requestId:held.requestId});await reader.send('Fetch.disable');
  await reader.wait("!!document.querySelector('[data-graphic-error]') && !document.querySelector('[data-graphic-view]')",'final receipt denies export');
  checks.push('The restricted reader loses reports.export after all SVG checks and document-profile GET. The final printable receipt refuses the download.');
  for(const base of ['modern-client-es','modern-rack-de','classic-client-en','classic-rack-es']){
    await first.send('Page.navigate',{url:pathToFileURL(path.resolve(out,base+'.html')).href});
    await first.wait("document.readyState==='complete' && !!document.body.dataset.graphicLayout",'passive file opened');
    await first.send('Emulation.setEmulatedMedia',{media:'print'});
    const loaded=await first.evaluate("(async()=>{await Promise.all([...document.images].map(i=>i.decode())); return [...document.images].every(i=>i.naturalWidth>0)})()");
    assert.equal(loaded,true);
    const {data}=await first.send('Page.printToPDF',{printBackground:true,preferCSSPageSize:true});
    const pdf=Buffer.from(data,'base64');assert.equal(pdf.subarray(0,5).toString(),'%PDF-');await writeFile(path.join(out,base+'.pdf'),pdf);
    checks.push(base+': all embedded images decoded, Edge print media and browser PDF produced');
  }
});
