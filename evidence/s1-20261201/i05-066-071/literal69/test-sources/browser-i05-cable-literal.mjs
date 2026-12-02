// I-05.04: five actual GUI inventory commands, exact identities and four reports.
// Catch palette recoloring, HTML interpretation/translation, or changed endpoints.
import assert from 'node:assert/strict';
import {mkdir,readFile,writeFile} from 'node:fs/promises';
import {createHash} from 'node:crypto';
import {pathToFileURL} from 'node:url';
import path from 'node:path';
import {runScenario,infrastructure,snapshot,saved,submit,normalize,poll,CDP} from './browser-quince-support.mjs';

await runScenario(async({first,session,browser,info,fixture:f,out,origin,checks,shot})=>{
 const commands=[],reports=[],measurements={portPrecedence:[],uiLanguages:[],htmlLanguages:[]};
 first.ws.addEventListener('message',e=>{const d=JSON.parse(e.data);if(d.method==='Network.requestWillBeSent'&&new URL(d.params.request.url).pathname.endsWith('/commands')&&d.params.request.postData)commands.push(JSON.parse(d.params.request.postData));});
 const initial=await snapshot(first);let expected=structuredClone(initial);
 const pair='Other↔Other';
 async function palette(tab,type,categoryColor,portColor){
  if(await tab.evaluate(`!!document.querySelector('.ir-crumb-home')`))await tab.click('.ir-crumb-home');
  await tab.wait(`!!document.querySelector('[data-port-colors-open]')&&!document.querySelector('[data-port-colors-open]').disabled`,'palette available');
  await tab.click('[data-port-colors-open]');
  await tab.wait(`!!document.querySelector('[data-port-colors-panel]')&&!document.querySelector('[data-port-colors-save]').disabled`,'port palette');
  await tab.field('[data-port-colors-input="rj45"]',portColor);
  await tab.click('[data-port-colors-save]');
  await tab.wait(`document.querySelector('[data-port-colors-status]')?.dataset.portColorsStatus==='saved'&&!document.querySelector('[data-port-colors-save]').disabled`,'port palette saved');
  assert.equal((await tab.evaluate(`fetch('/api/v1/me/port-colors').then(r=>r.json())`)).colors.rj45,portColor);
  await tab.click('dialog[open] [data-palette-tab="categories"]');
  await tab.wait(`!!document.querySelector('[data-category-colors-panel][open]')&&!document.querySelector('[data-category-colors-save]').disabled`,'category palette');
  await tab.click(`[data-category-colors-key="${pair}"][data-category-colors-swatch="${categoryColor}"]`);
  await tab.click('[data-category-colors-save]');
  await tab.wait(`document.querySelector('[data-category-colors-status]')?.dataset.categoryColorsStatus==='saved'&&!document.querySelector('[data-category-colors-save]').disabled`,'category palette saved');
  assert.deepEqual((await tab.evaluate(`fetch('/api/v1/me/category-colors').then(r=>r.json())`)).colors,{[pair]:categoryColor});
  await tab.click('[data-category-colors-close]');await tab.wait(`!document.querySelector('dialog[open]')`,'palette closed');
 }
 async function rack(tab,id=f.rackA){await infrastructure(tab);await tab.click(`[data-rack-id="${id}"] .rc-rack-open`);await tab.wait(`!!document.querySelector('#rack-detail-export [data-vport]')`,'rack face');}
 const hit=(tab,id)=>tab.evaluate(`document.querySelector('[data-vport="${id}"]').dispatchEvent(new MouseEvent('click',{bubbles:true}))`);
 const strokes=tab=>tab.evaluate(`Object.fromEntries([...document.querySelectorAll('[data-ir-hit]')].map(e=>[e.dataset.irHit,e.getAttribute('stroke')]))`);
 async function portLabel(id,value){
  await first.evaluate(`document.querySelector('[data-vport="${id}"]').dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,cancelable:true}))`);
  await first.wait(`!!document.querySelector('dialog .rc-port-selection')`,'port editor');
  assert.equal(await first.evaluate(`document.querySelectorAll('dialog .rc-port-selection input:checked').length`),1);
  await first.field('dialog section > label:nth-of-type(2) select','label');
  await first.field('dialog section > label:last-child input',value);await submit(first);await saved(first);
  expected.ports.find(p=>p.id===id).label=value;expected.revision++;
  assert.deepEqual(normalize(await snapshot(first)),normalize(expected));
 }
 async function language(tab,lang){await tab.click('.ir-crumb-home');await tab.wait(`!!document.querySelector('.rc-settings select')&&!document.querySelector('.rc-settings select').disabled`,'language ready on clients home');await tab.field('.rc-settings select',lang);await tab.wait(`document.documentElement.lang===${JSON.stringify(lang)}&&!document.querySelector('.rc-settings select').disabled`,'language saved');await rack(tab);}
 async function literalUi(tab,lang){
  const dom=await tab.evaluate(`({connections:document.querySelector('.rc-connections').textContent,titles:[...document.querySelectorAll('[data-vport] title')].map(e=>e.textContent),active:document.querySelectorAll('.rc-inventory img,.rc-inventory script,.rc-inventory [onerror],.rc-inventory [onload]').length,pwned:globalThis.i05Pwned||0})`);
  assert.ok(dom.connections.includes(f.literalNote));assert.ok(dom.connections.includes(f.literalLabelA));assert.ok(dom.connections.includes(f.literalLabelB));
  assert.ok(dom.titles.some(t=>t.includes(f.literalLabelA)));assert.ok(dom.titles.some(t=>t.includes(f.literalLabelB)));
  assert.equal(dom.active,0);assert.equal(dom.pwned,0);assert.deepEqual(normalize(await snapshot(tab)),normalize(expected));
  measurements.uiLanguages.push(lang);
 }

 await palette(first,'initial','#10b981','#aabbcc');await rack(first);
 let visual=await strokes(first);assert.equal(visual[f.pa],'#654321');assert.equal(visual[f.pb],'#abcdef');assert.equal(visual[f.pa2],'#aabbcc');
 measurements.portPrecedence.push({phase:'before-edit',explicitPort:visual[f.pa],cable:visual[f.pb],personalPalette:visual[f.pa2]});
 await portLabel(f.pa,f.literalLabelA);await portLabel(f.pb,f.literalLabelB);
 await first.click('.rc-connections .ir-connection-card');await first.click('.rc-connections .ir-inspector .rc-inline-buttons button');await first.wait(`!!document.querySelector('dialog[open] [name=note]')`,'cable editor');
 await first.field('[name=note]',f.literalNote);await first.field('[name=color]','#12ab34');await first.field('[name=patch]','tested');await submit(first);await saved(first);
 Object.assign(expected.connections.find(c=>c.id===f.cable),{note:f.literalNote,color:'#12ab34',patch:'tested'});expected.revision++;
 assert.deepEqual(normalize(await snapshot(first)),normalize(expected));
 await hit(first,f.pa2);await hit(first,f.pb2);await saved(first);
 let current=await snapshot(first),auto=current.connections.find(c=>c.fromPortId===f.pa2);assert.ok(auto);assert.ok(Number.isFinite(Date.parse(auto.createdAt)));const {createdAt:autoCreated,...autoFields}=auto;assert.deepEqual(autoFields,{id:auto.id,fromPortId:f.pa2,toPortId:f.pb2,note:'',color:'#10b981',patch:'none',properties:{}});
 expected.connections.push(auto);expected.revision++;assert.deepEqual(normalize(current),normalize(expected));
 await first.click('.ir-next .ir-swatches button[title="#60a5fa"]');await hit(first,f.pa3);await hit(first,f.pb3);await saved(first);
 current=await snapshot(first);const manual=current.connections.find(c=>c.fromPortId===f.pa3);assert.ok(manual);assert.ok(Number.isFinite(Date.parse(manual.createdAt)));const {createdAt:manualCreated,...manualFields}=manual;assert.deepEqual(manualFields,{id:manual.id,fromPortId:f.pa3,toPortId:f.pb3,note:'',color:'#60a5fa',patch:'none',properties:{}});
 expected.connections.push(manual);expected.revision++;assert.deepEqual(normalize(current),normalize(expected));await first.click('.ir-next .ir-auto');
 assert.equal(commands.length,5);assert.deepEqual(commands.map(c=>c.type),['ports.update','ports.update','connections.update','connections.create','connections.create']);
 assert.equal(commands[3].payload.color,null);assert.equal(commands[4].payload.color,'#60a5fa');
 checks.push('Five actual GUI commits: two literal port labels, one cable note/manual color edit, automatic creation from category palette and explicit creation overriding it. Exact entire snapshots/revisions after every commit.');

 await palette(first,'changed','#ef4444','#112233');await rack(first);assert.deepEqual(normalize(await snapshot(first)),normalize(expected));
 visual=await strokes(first);for(const [id,color] of [[f.pa,'#654321'],[f.pb,'#12ab34'],[f.pa2,'#10b981'],[f.pb2,'#10b981'],[f.pa3,'#60a5fa'],[f.pb3,'#60a5fa']])assert.equal(visual[id],color);
 measurements.portPrecedence.push({phase:'after-palette-change',explicitPort:visual[f.pa],editedCable:visual[f.pb],automaticCable:visual[f.pa2],manualCable:visual[f.pa3]});
 checks.push('Explicit port > cable > personal type palette; both stored cable colors survive changed category/type palettes, with original UUIDs, endpoint order and properties intact.');
 for(const lang of ['en','de','es']){await language(first,lang);await literalUi(first,lang);}
 await first.evaluate(`document.querySelector('#rack-detail-export').scrollIntoView({block:'start'})`);await shot(first,'literal-colors.png');
 await first.evaluate(`document.querySelector('.rc-connections').scrollIntoView({block:'start'})`);await shot(first,'literal-ui-es.png');
 await first.send('Page.reload');await first.wait(`!!document.querySelector('[data-customer-id="${f.customer}"]')`,'page reload');await rack(first);await literalUi(first,'es-after-reload');
 const second=await session('move-second');await rack(second);await literalUi(second,'es-second-account');
 const secondPalettes=await second.evaluate(`Promise.all([fetch('/api/v1/me/port-colors').then(r=>r.json()),fetch('/api/v1/me/category-colors').then(r=>r.json())])`);assert.deepEqual(secondPalettes.map(p=>p.colors),[{},{}]);
 visual=await strokes(second);assert.equal(visual[f.pa],'#654321');assert.equal(visual[f.pb],'#12ab34');assert.equal(visual[f.pa2],'#10b981');assert.equal(visual[f.pa3],'#60a5fa');
 checks.push('Notes and labels remain exact literal HTML/Unicode in UI/tooltips EN/DE/ES, after reload and for a distinct account with empty own palettes; no injected image, handler, script or executed sentinel.');

 const downloads=path.join(out,'downloads');await mkdir(downloads,{recursive:true});const context=(await first.send('Target.getTargetInfo')).targetInfo.browserContextId;
 await browser.send('Browser.setDownloadBehavior',{behavior:'allow',downloadPath:downloads,browserContextId:context,eventsEnabled:true});
 async function generate(family){
  const print=family==='printable',prefix=print?'print':'report';
  await first.send('Fetch.enable',{patterns:[{urlPattern:origin+'/api/v1/customers/'+f.customer+'/reports/'+(print?'printable':'csv'),requestStage:'Response'}]});
  await first.click(`[data-${prefix}-generate]`);const held=await poll(()=>first.paused?.shift(),'real report response');assert.equal(held.responseStatusCode,200);
  const raw=await first.send('Fetch.getResponseBody',{requestId:held.requestId}),result=JSON.parse(raw.base64Encoded?Buffer.from(raw.body,'base64').toString('utf8'):raw.body);reports.push(result);
  await first.send('Fetch.continueRequest',{requestId:held.requestId});await first.send('Fetch.disable');
  await first.wait(`document.querySelector('[data-${prefix}-status]')?.dataset.${print?'printStatus':'reportStatus'}==='confirmed'&&!!document.querySelector('[data-${prefix}-download]')`,'report committed before download');
  await first.click(`[data-${prefix}-download]`);await first.wait(`document.querySelector('[data-${prefix}-status]')?.dataset.${print?'printStatus':'reportStatus'}==='started'`,'download started');
  const bytes=Buffer.from(result.report.contentBase64,'base64');const actual=await poll(async()=>{try{const b=await readFile(path.join(downloads,result.report.filename));return b.length===bytes.length?b:null}catch{return null}},'exact downloaded bytes');
  assert.deepEqual(actual,bytes);assert.equal(createHash('sha256').update(actual).digest('hex'),result.report.sha256);assert.deepEqual(normalize(await snapshot(first)),normalize(expected));return result;
 }
 await first.click('[data-read-toggle]');await first.wait(`!!document.querySelector('[data-read-summary]')&&!document.querySelector('[data-inventory-read] [aria-busy=true]')`,'read ready');await first.click('[data-read-tab="connections"]');await first.wait(`!!document.querySelector('[data-report-generate]')&&!document.querySelector('[data-inventory-read] [aria-busy=true]')`,'connections read ready');
 const csv=await generate('csv');assert.equal(csv.report.reportKind,'connections');assert.equal(csv.report.rowCount,3);
 checks.push('One connections CSV generated/downloaded through real GUI; exact server byteLength/SHA256 retained. Technical English CSV columns are language-neutral, not three translated CSV formats.');
 await first.click('[data-print-toggle]');await first.field('[data-print-kind]','client');
 async function renderHtml(result){
  const target=await browser.send('Target.createTarget',{url:'about:blank',browserContextId:context}),endpoint=new URL(info.webSocketDebuggerUrl);endpoint.protocol='http:';endpoint.pathname='/json/list';endpoint.search='';
  const tabInfo=await poll(async()=>(await(await fetch(endpoint)).json()).find(t=>t.id===target.targetId),'report tab'),tab=await CDP.open(tabInfo.webSocketDebuggerUrl),requested=[];
  tab.ws.addEventListener('message',e=>{const d=JSON.parse(e.data);if(d.method==='Network.requestWillBeSent')requested.push(d.params.request.url);});
  for(const domain of ['Runtime','Network','Page'])await tab.send(domain+'.enable');
  await tab.send('Page.navigate',{url:pathToFileURL(path.join(downloads,result.report.filename)).href});await tab.wait(`document.body?.dataset.reportKind==='client'`,'downloaded HTML parsed');
  const dom=await tab.evaluate(`({lang:document.documentElement.lang,rows:document.querySelectorAll('[data-report-row]').length,active:document.querySelectorAll('script,img,iframe,object,embed,form,link,svg,[onerror],[onload]').length,pwned:globalThis.i05Pwned||0,ports:Object.fromEntries([...document.querySelectorAll('[data-report-row="port"]')].map(e=>[e.dataset.id,e.textContent])),cables:Object.fromEntries([...document.querySelectorAll('[data-report-row="connection"]')].map(e=>[e.dataset.id,[...e.cells].map(c=>c.textContent)])),headings:[...document.querySelectorAll('h2')].map(e=>e.textContent)})`);
  assert.equal(dom.lang,result.report.language);assert.equal(dom.rows,result.report.rowCount);assert.equal(dom.active,0);assert.equal(dom.pwned,0);
  assert.ok(dom.ports[f.pa].includes(f.literalLabelA));assert.ok(dom.ports[f.pb].includes(f.literalLabelB));
  const cable=dom.cables[f.cable];assert.equal(cable[3],f.literalNote);assert.ok(cable[1].includes(f.pa)&&cable[1].includes(f.literalLabelA));assert.ok(cable[2].includes(f.pb)&&cable[2].includes(f.literalLabelB));assert.ok(cable[4].includes('#12ab34'));
  assert.deepEqual(Object.keys(dom.cables).sort(),expected.connections.map(c=>c.id).sort());
  assert.ok(dom.headings.includes(result.report.language==='de'?'Verbindungen':result.report.language==='es'?'Conexiones':'Connections'));
  assert.deepEqual(requested.filter(url=>!url.startsWith('file:')&&!url.startsWith('about:')),[]);
  measurements.htmlLanguages.push({language:dom.lang,rowCount:dom.rows,connectionIds:Object.keys(dom.cables).sort(),literalNoteAndLabels:true,activeElements:0,remoteRequests:0});
  await tab.evaluate(`document.querySelector('[data-report-section="connections"]').scrollIntoView({block:'start'})`);await shot(tab,'literal-client-'+dom.lang+'.png');await browser.send('Target.closeTarget',{targetId:target.targetId});
 }
 for(const lang of ['en','de','es']){await first.field('[data-print-language]',lang);const result=await generate('printable');assert.equal(result.report.reportKind,'client');assert.equal(result.report.language,lang);await renderHtml(result);}
 assert.deepEqual(normalize(await snapshot(first)),normalize(expected));assert.deepEqual(normalize(await snapshot(second)),normalize(expected));
 checks.push('Three client HTML reports EN/DE/ES generated/downloaded and parsed in separate Edge file tabs. Notes/labels remain exact text; UUIDs/endpoints/colors preserved, translated headings verified, no active payload or remote requests.');
 await writeFile(path.join(out,'expected-project.json'),JSON.stringify(expected,null,2)+'\n');
 await writeFile(path.join(out,'gui-commands.json'),JSON.stringify(commands,null,2)+'\n');
 await writeFile(path.join(out,'downloaded-reports.json'),JSON.stringify(reports,null,2)+'\n');
 await writeFile(path.join(out,'measurements.json'),JSON.stringify(measurements,null,2)+'\n');
});
