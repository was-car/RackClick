// A03 finite public metadata; synthetic SQL reader fixtures are not writer proof.
import assert from 'node:assert/strict';
import {readFile, writeFile} from 'node:fs/promises';
import path from 'node:path';

assert.equal(process.env.RACKCLICK_A03_SCOPE,'a03-091-095-external-audit-schema51');
const {runScenario,poll}=await import('./browser-client-changes-support.mjs');
const canaries=JSON.parse(process.env.RACKCLICK_A03_REDACTION_CANARIES_JSON||'[]');
assert.equal(canaries.length,3,'Private redaction canaries must be explicitly supplied');

await runScenario(async({first,session,fixture:f,checks,shot,out})=>{
 const panel='[data-admin-audit]',result='[data-audit-result]';
 const observations={result:'FAIL',readerFixturesAreWriterEvidence:false,reads:[],languages:[],
   errorsInjected:[],realRevocation:null,readOnlyTablesUnchanged:false,
   limits:['Five SQL external rows, including unknown action, test publication and rendering only.',
     'One real HTTP self theme preference and one real HTTP v1 rename; no external producer family coverage inferred.',
     'Authority401 is CDP-injected; final context403 and direct403 reads follow real membership removal.',
     'Developer Edge/PG evidence, not Wascar acceptance, installation or all21-form regression.']};
 async function click(tab,selector){
  await tab.wait(`!!document.querySelector(${JSON.stringify(selector)})&&!document.querySelector(${JSON.stringify(selector)}).matches(':disabled')`,'enabled control');
  await tab.click(selector);
 }
 async function stable(tab){await tab.wait(`!!document.querySelector('${result}')&&document.querySelector('${panel}').getAttribute('aria-busy')==='false'`,'audit page ready');}
 async function audit(tab){await click(tab,'[data-audit-navigation]');await stable(tab);}
 async function open(tab,id){
  await click(tab,`[data-open-audit-detail="${id}"]`);
  await tab.wait(`!!document.querySelector('[data-audit-detail="${id}"] [data-detail-result]')&&!!document.querySelector('[data-audit-detail="${id}"] [data-context-not-recorded],[data-audit-detail="${id}"] [data-context-values]')`,'detail and context ready');
 }
 function redacted(value){
  const text=typeof value==='string'?value:JSON.stringify(value);
  for(const canary of canaries)assert.equal(text.includes(canary),false,'Private JSON canary reached a public surface');
  for(const key of ['before_json','after_json','password_hash','privateCanary'])assert.equal(text.includes(key),false,'Raw private field reached a public surface');
 }
 async function cleanDom(tab){
  redacted(await tab.evaluate(`document.querySelector('${panel}').textContent`));
  assert.equal(await tab.evaluate(`document.querySelectorAll('${panel} img,${panel} script,${panel} iframe,${panel} svg').length`),0,'User values must remain literal text');
 }
 async function unavailable(tab,id){
  await open(tab,id);
  assert.equal(await tab.evaluate(`!!document.querySelector('[data-audit-detail="${id}"] [data-detail-unavailable]')&&!!document.querySelector('[data-audit-detail="${id}"] [data-context-not-recorded]')`),true);
  assert.equal(await tab.evaluate(`document.querySelectorAll('[data-audit-detail] [data-recorded-name],[data-audit-detail] [data-recorded-revision],[data-audit-detail] [data-admin-detail-fields],[data-audit-detail] [data-context-values]').length`),0,'No typed value or prior context may carry into an external event');
  assert.equal(await tab.evaluate(`document.querySelectorAll('[data-audit-detail]').length`),1);
  assert.equal(await tab.evaluate(`document.querySelector('[data-audit-detail]').dataset.auditDetail`),id);
  await cleanDom(tab);
 }
 async function cleared(tab){
  await tab.wait(`!!document.querySelector('${panel} [role=alert]')&&!document.querySelector('${result}')`,'authority failure clears page');
  assert.equal(await tab.evaluate(`!!document.querySelector('[data-audit-detail],[data-detail-result],[data-audit-context],[data-context-values],[data-context-not-recorded]')`),false);
  await cleanDom(tab);
 }
 async function read(tab,url){
  const response=await tab.evaluate(`fetch(${JSON.stringify(url)}).then(async r=>({status:r.status,body:await r.json()}))`);
  redacted(response.body);assert.equal(response.status,200);return response.body;
 }
 async function pending(tab){return poll(()=>tab.paused?.shift(),'controlled audit response');}
 async function intercept(tab,url){tab.paused=[];await tab.send('Fetch.enable',{patterns:[{urlPattern:'*'+url,requestStage:'Response'}]});}
 async function deny(tab,request,status){
  await tab.send('Fetch.fulfillRequest',{requestId:request.requestId,responseCode:status,
    responseHeaders:[{name:'Content-Type',value:'application/json'}],body:Buffer.from(JSON.stringify({error:'synthetic_a03_authority'})).toString('base64')});
  await tab.send('Fetch.disable');
 }

 await first.wait(`!!document.querySelector('.rc-settings select')&&!document.querySelector('.rc-settings select').matches(':disabled')`,'initial preferences settled');
 const second=await session(f.currentName);
 await second.wait(`!!document.querySelector('.rc-settings select')&&!document.querySelector('.rc-settings select').matches(':disabled')`,'second session preferences settled');
 await audit(first);
 await writeFile(path.join(process.env.RACKCLICK_SIGNALS,'readonly.begin'),'begin');
 await poll(()=>readFile(path.join(process.env.RACKCLICK_SIGNALS,'readonly.ready'),'utf8'),'SQL read-only baseline');

 const page=await read(first,'/api/v1/admin/audit?limit=50');
 assert.deepEqual(Object.keys(page).sort(),['events','nextBeforeId','revision']);
 const targets=[...f.externalRows.map(row=>row.id),f.livePreferenceEvent,f.liveNameEvent,f.details.rename];
 assert.equal(targets.every(id=>page.events.some(row=>row.id===id)),true,'All focus events must be in the first real page');
 for(const row of f.externalRows){
  const event=page.events.find(event=>event.id===row.id);
  assert.deepEqual(Object.keys(event).sort(),['action','actor','id','occurredAt','requestId','resourceId']);
  assert.deepEqual(Object.keys(event.actor).sort(),['id','userName']);
  assert.equal(event.actor.id,row.actorId);assert.equal(event.actor.userName,f.currentName);
  assert.notEqual(event.actor.userName,f.formerName);
  assert.equal(event.requestId,row.requestId);assert.equal(event.resourceId,row.resourceId);assert.equal(event.action,row.action);
  assert.match(event.occurredAt,/Z$/);assert.equal(Number.isFinite(Date.parse(event.occurredAt)),true);
  const detail=await read(first,`/api/v1/admin/audit/${row.id}`),context=await read(first,`/api/v1/admin/audit/${row.id}/context`);
  assert.deepEqual(Object.keys(detail).sort(),['detail','event','revision']);
  assert.deepEqual(detail.detail,{status:'unavailable',revisionScope:null,customerId:null,before:null,after:null});
  assert.equal(context.context.status,'notRecorded');assert.deepEqual(context.context.objects,[]);
  assert.equal(Object.entries(context.context).filter(([key])=>!['status','objects'].includes(key)).every(([,value])=>value===null),true);
  observations.reads.push({provenance:'synthetic SQL reader fixture',action:row.action,list:200,detail:200,detailStatus:'unavailable',context:200,contextStatus:'notRecorded'});
 }
 const preference=await read(first,`/api/v1/admin/audit/${f.livePreferenceEvent}`),preferenceContext=await read(first,`/api/v1/admin/audit/${f.livePreferenceEvent}/context`);
 assert.equal(preference.event.action,'user.preference.set');assert.equal(preference.event.actor.id,f.admin);
 assert.equal(preference.detail.status,'unavailable');assert.equal(preferenceContext.context.status,'notRecorded');
 observations.reads.push({provenance:'real HTTP self theme preference',action:'user.preference.set',detail:200,detailStatus:'unavailable',context:200,contextStatus:'notRecorded'});

 // Establish visible typed fields and available v1 context, then change selection.
 await open(first,f.liveNameEvent);
 assert.equal(await first.evaluate(`document.querySelector('[data-audit-detail] [data-name-state="after"] [data-recorded-name]').textContent`),'A03 v1 recorded name Ω <b>literal</b>');
 assert.equal(await first.evaluate(`document.querySelector('[data-context-actor]').textContent`),f.admin);
 assert.equal(await first.evaluate(`document.querySelectorAll('[data-context-object]').length`),1);
 await cleanDom(first);
 // Old SQL row has finite recorded names but no context, even with live resources.
 await open(first,f.details.rename);
 assert.equal(await first.evaluate(`!!document.querySelector('[data-recorded-name]')&&!!document.querySelector('[data-context-not-recorded]')&&!document.querySelector('[data-context-values]')`),true);
 observations.reads.push({provenance:'pre-context SQL name fixture; no backfill',action:'customer.rename',detailStatus:'available',contextStatus:'notRecorded'});
 for(const row of f.externalRows){
  await unavailable(first,row.id);
  const metadata=await first.evaluate(`document.querySelector('[data-audit-event="${row.id}"] > dl').textContent`);
  for(const value of [row.id,row.requestId,row.resourceId,row.action,row.actorId,f.currentName])assert.equal(metadata.includes(value),true,'Recorded public metadata remains visible');
  assert.equal(metadata.includes(f.formerName),false);
 }
 await unavailable(first,f.livePreferenceEvent);
 await writeFile(path.join(process.env.RACKCLICK_SIGNALS,'readonly.end'),'end');
 const equality=await poll(async()=>JSON.parse(await readFile(path.join(process.env.RACKCLICK_SIGNALS,'readonly.result'),'utf8')),'SQL read-only final comparison');
 assert.equal(equality.unchanged,true);observations.readOnlyTablesUnchanged=true;
 checks.push('Real list/detail/context GETs: metadata only for five explicit SQL external fixtures and one actual HTTP preference; detail unavailable, absent context notRecorded, arbitrary private JSON/canaries absent. All public tables identical across the read-only segment after both logins.');
 checks.push('Current account name differs from the name present in private before/after JSON; historical actor UUID unchanged. Literal HTML/Unicode in current names, recorded names and unknown action are escaped. Selecting unavailable events removes the previously visible v1 names/revisions/context.');

 const localized={
  en:{title:'Audit log',actor:'Recorded account (current name)',help:'including cancellations',unavailable:'No typed detail is published here for this event. Historical values have not been reconstructed.',missing:'Context was not recorded or cannot be published coherently. This does not mean that no change occurred.'},
  de:{title:'Änderungsprotokoll',actor:'Protokolliertes Konto (aktueller Name)',help:'einschließlich Abbrüchen',unavailable:'Für dieses Ereignis ist hier kein typisiertes Detail veröffentlicht. Historische Werte wurden nicht rekonstruiert.',missing:'Kontext wurde nicht erfasst oder ist nicht konsistent veröffentlichbar. Dies bedeutet nicht, dass keine Änderung stattfand.'},
  es:{title:'Auditoría',actor:'Cuenta registrada (nombre actual)',help:'incluidas cancelaciones',unavailable:'Aquí no hay detalle tipado publicado para este evento. No se han reconstruido valores históricos.',missing:'El contexto no se registró o no se puede publicar de forma coherente. No significa que no hubo cambio.'}
 };
 for(const lang of ['en','de','es']){
  await click(first,'.rc-admin-audit-page header button');
  await first.wait(`!!document.querySelector('.rc-settings select')&&!document.querySelector('.rc-settings select').matches(':disabled')`,'locale selector');
  await first.field('.rc-settings select',lang);
  await first.wait(`!document.querySelector('.rc-settings select').matches(':disabled')`,'locale preference acknowledged');
  await audit(first);await unavailable(first,f.externalRows[0].id);
  const w=localized[lang];
  assert.equal(await first.evaluate(`document.querySelector('${panel} h3').textContent`),w.title);
  assert.equal(await first.evaluate(`document.querySelector('${panel} > p').textContent.includes(${JSON.stringify(w.help)})`),true);
  assert.equal(await first.evaluate(`document.querySelector('[data-audit-event] > dl').textContent.includes(${JSON.stringify(w.actor)})`),true);
  assert.equal(await first.evaluate(`document.querySelector('[data-detail-unavailable]').textContent`),w.unavailable);
  assert.equal(await first.evaluate(`document.querySelector('[data-context-not-recorded]').textContent`),w.missing);
  assert.equal(await first.evaluate(`document.querySelector('[data-audit-detail]').textContent.includes(${JSON.stringify(f.currentName)})`),true);
  await first.evaluate(`document.querySelector('[data-audit-detail]').scrollIntoView({block:'start'})`);
  assert.equal(await first.evaluate('document.documentElement.scrollWidth<=innerWidth'),true);
  await shot(first,`a03-external-${lang}-1440x1000.png`);
  observations.languages.push({language:lang,metadata:true,detailUnavailable:true,contextNotRecorded:true,accountNamePreserved:true});
 }
 checks.push('EN/DE/ES switched through the real settings control, with self preference persistence outside the read-only interval. New account/cancellation wording, generic typed-detail limitation and notRecorded context are visible; three sanitized desktop screenshots, no overflow.');

 // Explicitly label the injected failure. It is not evidence of session revocation.
 const selected=f.externalRows[0].id;
 await intercept(first,`/api/v1/admin/audit/${selected}`);
 await click(first,`[data-open-audit-detail="${selected}"]`);
 const held=await pending(first);
 assert.equal(new URL(held.request.url).pathname,`/api/v1/admin/audit/${selected}`);
 assert.equal(await first.evaluate(`!!document.querySelector('[data-detail-result]')`),false,'Reread immediately clears old detail');
 await deny(first,held,401);await cleared(first);
 observations.errorsInjected.push({target:'event detail',status:401,via:'CDP Fetch.fulfillRequest',pageDetailAndContextCleared:true});
 await click(first,'[data-refresh-audit]');await stable(first);await unavailable(first,selected);

 // A different live account removes the original admin path by real API.
 const changed=await second.evaluate(`(async()=>{
  const me=await fetch('/api/v1/me').then(r=>r.json()),house=await fetch('/api/v1/systemhaus').then(r=>r.json());
  return (await fetch('/api/v1/admin/user-groups/${f.group}/members',{method:'POST',headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,'If-Match':'"'+house.revision+'"','Idempotency-Key':crypto.randomUUID()},body:JSON.stringify({userId:${JSON.stringify(f.admin)},assigned:false})})).status;
 })()`);
 assert.equal(changed,200);
 await click(first,'[data-refresh-context]');await cleared(first);
 assert.equal(await first.evaluate(`document.querySelector('${panel} [role=alert]').textContent`),'Se requiere permiso global de administración.');
 const statuses=await first.evaluate(`Promise.all(['/api/v1/admin/audit','/api/v1/admin/audit/${selected}','/api/v1/admin/audit/${selected}/context','/api/v1/me'].map(async url=>({path:url,status:(await fetch(url)).status})))`);
 assert.deepEqual(statuses.map(row=>row.status),[403,403,403,200]);
 observations.realRevocation={via:'POST user-group members assigned=false from independent live account',mutation:200,
   contextRefresh:403,list:403,detail:403,context:403,session:200,pageDetailAndContextCleared:true};
 await first.evaluate('window.scrollTo(0,0)');await shot(first,'a03-authority-cleared-es-1440x1000.png');
 checks.push('CDP detail401 clears list, detail and context. Separately, a real membership-removal API200 from another live administrator causes real context-refresh403 and clears all displayed audit data; direct list/detail/context403, /me200. No claim to revoke the session or erase previously delivered data.');
 observations.result='PASS';
 await writeFile(path.join(out,'a03-sanitized.json'),JSON.stringify(observations,null,2)+'\n');
});
