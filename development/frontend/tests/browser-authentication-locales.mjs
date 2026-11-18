// Real Edge/CDP against a Kestrel + PostgreSQL laboratory. No new npm dependency.
// Capture only public synthetic screens before setup or with empty verification fields. Never capture QR/setup material, passwords, TOTP, cookies or raw response bodies.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {createServer} from 'node:net';
import {once} from 'node:events';
import {mkdir,writeFile,readFile,readdir} from 'node:fs/promises';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
import {words} from '../src/words.ts';
import {mfaWords} from '../src/mfa-words.ts';
import {mfaRecoveryWords} from '../src/mfa-recovery-words.ts';
import {createHmac,randomUUID} from 'node:crypto';

const origin=process.env.RACKCLICK_TEST_ORIGIN,username=process.env.RACKCLICK_TEST_USERNAME,password=process.env.RACKCLICK_TEST_PASSWORD;
const out=process.env.RACKCLICK_TEST_OUTPUT;
if(!origin||!username||!password||!out||new URL(origin).hostname!=='127.0.0.1')throw Error('Explicit isolated loopback laboratory required.');
await mkdir(out,{recursive:true});
const root=path.resolve('../..'),profile=path.join(root,'.local','browser-authentication-locales',randomUUID());
await mkdir(profile,{recursive:true});
const probe=createServer();probe.listen(0,'127.0.0.1');await once(probe,'listening');const port=probe.address().port;await new Promise(r=>probe.close(r));
const edge=spawn(process.env.RACKCLICK_EDGE_PATH||'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',[
 '--headless=new','--disable-gpu','--no-first-run','--no-default-browser-check','--remote-debugging-address=127.0.0.1',
 '--remote-debugging-port='+port,'--user-data-dir='+profile,'about:blank'
],{windowsHide:true,stdio:'ignore'});
const sockets=[],checks=[],responses=[],exceptions=[],requests=[],paused=[];
let expectedConfirmation=false,confirmations=0;
const delay=ms=>new Promise(resolve=>setTimeout(resolve,ms));
async function poll(fn,label,ms=20000){const end=Date.now()+ms;while(Date.now()<end){try{const v=await fn();if(v)return v;}catch{}await delay(80);}throw Error('Timeout at '+label);}
class CDP {
 constructor(ws){this.ws=ws;this.id=0;this.pending=new Map();ws.addEventListener('message',event=>{
  const m=JSON.parse(event.data);if(m.id){const p=this.pending.get(m.id);if(!p)return;this.pending.delete(m.id);clearTimeout(p.timer);m.error?p.reject(Error('CDP command failed')):p.resolve(m.result);}
  else if(m.method==='Runtime.exceptionThrown')exceptions.push('runtime_exception');
  else if(m.method==='Page.javascriptDialogOpening'){
   const accept=expectedConfirmation&&m.params.type==='confirm';expectedConfirmation=false;
   if(accept)confirmations++;else exceptions.push('unexpected_dialog');
   this.send('Page.handleJavaScriptDialog',{accept}).catch(()=>exceptions.push('dialog_handling_failed'));
  }
  else if(m.method==='Fetch.requestPaused')paused.push(m.params);
  else if(m.method==='Network.requestWillBeSent'){const u=new URL(m.params.request.url);if(u.origin===origin)requests.push({path:u.pathname,method:m.params.request.method});}
  else if(m.method==='Network.responseReceived'){const u=new URL(m.params.response.url);if(u.origin===origin)responses.push({path:u.pathname,status:m.params.response.status});}
 });}
 static async connect(url){const ws=new WebSocket(url);await new Promise((resolve,reject)=>{ws.addEventListener('open',resolve,{once:true});ws.addEventListener('error',()=>reject(Error('CDP connection failed')),{once:true});});sockets.push(ws);return new CDP(ws);}
 send(method,params={}){const id=++this.id;return new Promise((resolve,reject)=>{const timer=setTimeout(()=>{this.pending.delete(id);reject(Error('CDP timeout at '+method));},15000);this.pending.set(id,{resolve,reject,timer});this.ws.send(JSON.stringify({id,method,params}));});}
 async evaluate(expression){const result=await this.send('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(result.exceptionDetails)throw Error('Browser evaluation failed');return result.result.value;}
 wait(expression,label){return poll(()=>this.evaluate(expression),label);}
 async field(selector,value){return this.evaluate(`(()=>{const el=document.querySelector(${JSON.stringify(selector)});if(!el)throw Error('field');const p=el.tagName==='SELECT'?HTMLSelectElement.prototype:HTMLInputElement.prototype;Object.getOwnPropertyDescriptor(p,'value').set.call(el,${JSON.stringify(value)});el.dispatchEvent(new Event('input',{bubbles:true}));el.dispatchEvent(new Event('change',{bubbles:true}));return true})()`);}
 async click(selector){await this.evaluate(`document.querySelector(${JSON.stringify(selector)}).click()`);}
}

function decodeBase32(secret){const chars='ABCDEFGHIJKLMNOPQRSTUVWXYZ234567';let bits=0,value=0;const bytes=[];for(const c of secret.replace(/=+$/,'')){const n=chars.indexOf(c.toUpperCase());if(n<0)throw Error('Unexpected Base32 fixture encoding');value=(value<<5)|n;bits+=5;if(bits>=8){bytes.push((value>>>(bits-8))&255);bits-=8;}}return Buffer.from(bytes);}
function totp(secret,step=Math.floor(Date.now()/30000)){const key=decodeBase32(secret),counter=Buffer.alloc(8);counter.writeBigUInt64BE(BigInt(step));const mac=createHmac('sha1',key).update(counter).digest();key.fill(0);const offset=mac[19]&15;return String((mac.readUInt32BE(offset)&0x7fffffff)%1e6).padStart(6,'0');}
function invalidCode(secret){const step=Math.floor(Date.now()/30000),valid=new Set([-1,0,1].map(offset=>totp(secret,step+offset)));for(let n=0;n<10;n++){const code=String(n).padStart(6,'0');if(!valid.has(code))return code;}throw Error('No invalid code candidate');}
function privateStorageCheck(tab,secret){return tab.evaluate(`(()=>{const forbidden=${JSON.stringify(secret)};return [localStorage,sessionStorage].every(s=>Object.values(s).every(v=>!v.includes(forbidden)&&!v.includes('otpauth://')))})()`);}

let browser,tab,secret='',stage='startup',lastStep=-1;
const geometry=[],captures=[];
try{
 const info=await poll(async()=>{const r=await fetch(`http://127.0.0.1:${port}/json/version`);return r.ok?r.json():null;},'Edge startup');
 browser=await CDP.connect(info.webSocketDebuggerUrl);const context=(await browser.send('Target.createBrowserContext')).browserContextId;
 async function page(url){
  const target=await browser.send('Target.createTarget',{url,browserContextId:context});
  const entry=await poll(async()=>(await(await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find(x=>x.id===target.targetId),'page target');
  const p=await CDP.connect(entry.webSocketDebuggerUrl);for(const d of ['Runtime','Network','Page'])await p.send(d+'.enable');return p;
 }
 tab=await page(origin);
 const locales=['en','de','es'],setting='.ir-clients-home .rc-settings select',modal='.rc-mfa-dialog';
 async function viewport(width){await tab.send('Emulation.setDeviceMetricsOverride',{width,height:900,deviceScaleFactor:1,mobile:false});}
 async function key(name){await tab.send('Input.dispatchKeyEvent',{type:'keyDown',key:name,code:name,windowsVirtualKeyCode:name==='Tab'?9:27});await tab.send('Input.dispatchKeyEvent',{type:'keyUp',key:name,code:name,windowsVirtualKeyCode:name==='Tab'?9:27});}
 async function layout(selector,label){
  const value=await tab.evaluate(`(()=>{const e=document.querySelector(${JSON.stringify(selector)}),r=e.getBoundingClientRect(),s=getComputedStyle(e);return{width:innerWidth,root:{x:r.x,right:r.right,width:r.width},overflow:document.documentElement.scrollWidth>innerWidth+2,font:s.fontFamily,background:s.backgroundColor,controls:[...e.querySelectorAll('input,select,button')].filter(n=>n.getBoundingClientRect().width>0&&!n.matches(':disabled')).map(n=>{const b=n.getBoundingClientRect();return{x:b.x,right:b.right,width:b.width,height:b.height,label:!!(n.labels?.length||n.getAttribute('aria-label')||n.textContent.trim())}})}})()`);
  assert.equal(value.overflow,false,label+': page horizontal overflow');assert.ok(value.root.x>=-2&&value.root.right<=value.width+2,label+': container within viewport');
  for(const c of value.controls){assert.ok(c.x>=-2&&c.right<=value.width+2,label+': control within viewport');assert.ok(c.label,label+': named control');}
  geometry.push({label,...value});return value;
 }
 async function screenshot(name){
  assert.equal(await tab.evaluate(`!!document.querySelector('[data-mfa-secret],[data-mfa-qr]')||[...document.querySelectorAll('input[type=password],[data-mfa-code]')].some(e=>e.value)`),false,'No private material may be captured.');
  const result=await tab.send('Page.captureScreenshot',{format:'png',captureBeyondViewport:false});await writeFile(path.join(out,name),Buffer.from(result.data,'base64'));captures.push(name);
 }
 async function modalFocus(selector){
  // Edge's native dialog cycles through a BODY/viewport sentinel before
  // returning to its first control. A separate minimal native-dialog canary
  // reproduces it without RackClick. It must never focus a background control.
  assert.equal(await tab.evaluate(`(()=>{const top=document.querySelector(${JSON.stringify(selector)}),outside=[...document.querySelectorAll('button,input')].find(e=>!top.contains(e));if(!outside)return false;outside.focus();return document.activeElement===outside})()`),false,'Background control remains inert.');
  await tab.evaluate(`document.querySelector(${JSON.stringify(selector)}).querySelector('select,button,input').focus()`);
  let wrapped=false;
  for(let i=0;i<9;i++){
   await key('Tab');const focus=await tab.evaluate(`(()=>{const e=document.activeElement;return{inside:!!document.querySelector(${JSON.stringify(selector)})?.contains(e),hasDocumentFocus:document.hasFocus(),activeTag:e?.tagName,activeId:e?.id,modalCount:document.querySelectorAll(':modal').length}})()`);
   if(!focus.inside){assert.equal(wrapped,false,'Native viewport sentinel cannot retain focus for two consecutive Tab steps.');assert.equal(focus.activeTag,'BODY');assert.ok(focus.modalCount>=1);wrapped=true;}else wrapped=false;
  }
  if(wrapped){await key('Tab');assert.equal(await tab.evaluate(`document.querySelector(${JSON.stringify(selector)}).contains(document.activeElement)`),true,'Next Tab returns to the top modal.');}
 }
 async function home(){await tab.wait(`!!document.querySelector(${JSON.stringify(setting)})&&!document.querySelector(${JSON.stringify(setting)}).disabled`,'personal settings ready');}
 async function choose(lang){await home();await tab.field(setting,lang);await tab.wait(`document.documentElement.lang===${JSON.stringify(lang)}&&!document.querySelector(${JSON.stringify(setting)}).disabled`,'confirmed language');}
 async function logoutCookie(){assert.equal(await tab.evaluate(`(async()=>{const me=await(await fetch('/api/v1/me')).json();return(await fetch('/api/v1/auth/logout',{method:'POST',headers:{'X-RackClick-CSRF':me.csrf}})).status})()`),204);}
 async function factor(){await poll(()=>Math.floor(Date.now()/30000)+1>lastStep,'unused TOTP step',35000);lastStep=Math.max(Math.floor(Date.now()/30000),lastStep+1);await tab.field('[data-mfa-code]',totp(secret,lastStep));await tab.click('[data-mfa-submit]');await tab.wait(`!document.querySelector('[data-mfa-challenge]')`,'MFA completion');}
 stage='anonymous_locales';await tab.wait(`!!document.querySelector('[name=password]')&&!document.querySelector('[name=password]').form.querySelector('[type=submit]').disabled`,'login ready');
 for(const lang of locales){
  await tab.field('select',lang);await tab.wait(`document.documentElement.lang===${JSON.stringify(lang)}`,'anonymous locale');
  const labels=await tab.evaluate(`({user:document.querySelector('[name=username]').labels[0].textContent.trim(),password:document.querySelector('[name=password]').labels[0].textContent.trim(),submit:document.querySelector('[name=password]').form.querySelector('[type=submit]').textContent.trim()})`);
  assert.deepEqual(labels,{user:words[lang].username,password:words[lang].password,submit:words[lang].signIn});
  for(const width of [1280,390,320]){await viewport(width);await layout('.rc-login','login-'+lang+'-'+width);}
  await viewport(1280);await screenshot('login-'+lang+'.png');
 }
 checks.push('EN/DE/ES login labels and RC9 card at1280/390/320px; empty private fields in screenshots.');
 stage='enrollment_locales';await tab.field('select','en');await tab.field('[name=username]',username);await tab.field('[name=password]',password);await tab.evaluate(`document.querySelector('[name=password]').form.requestSubmit()`);await tab.wait(`!!document.querySelector('[data-mfa-start]')`,'enroll challenge');
 for(const lang of locales){
  await tab.field(modal+' select',lang);await tab.wait(`document.querySelector('[data-mfa-challenge] h2').textContent===${JSON.stringify(mfaWords[lang].enrollTitle)}`,'enroll locale');
  assert.equal(await tab.evaluate(`document.querySelector('[data-mfa-start]').textContent`),mfaWords[lang].start);
  for(const width of [1280,390,360,320]){await viewport(width);await layout(modal,'enroll-'+lang+'-'+width);}
  if(lang==='de')await screenshot('enroll-de-320.png');
  await viewport(1280);await screenshot('enroll-'+lang+'.png');await modalFocus(modal);
 }
 // First Escape can be prevented, but Edge's second close request is explicitly
 // non-cancelable. Returning to an enabled login must cancel this challenge,
 // never leave an invisible pending dialog or grant application access.
 await key('Escape');assert.equal(await tab.evaluate(`document.querySelector(${JSON.stringify(modal)}).matches(':modal')`),true);
 await key('Escape');await tab.wait(`!document.querySelector('.rc-mfa-dialog')&&!document.querySelector('[name=password]').form.querySelector('[type=submit]').disabled`,'native close returns to enabled login');
 assert.equal(await tab.evaluate(`!!document.querySelector('.ir-nav')`),false);
 await tab.field('[name=username]',username);await tab.field('[name=password]',password);await tab.evaluate(`document.querySelector('[name=password]').form.requestSubmit()`);await tab.wait(`!!document.querySelector('[data-mfa-start]')`,'new challenge after native cancellation');
 await tab.click('[data-mfa-start]');await tab.wait(`!!document.querySelector('[data-mfa-secret]')`,'setup material');secret=await tab.evaluate(`document.querySelector('[data-mfa-secret]').textContent.trim()`);
 for(const lang of locales){
  await tab.field(modal+' select',lang);const expected=mfaWords[lang];
  assert.deepEqual(await tab.evaluate(`(()=>{const i=document.querySelector('[data-mfa-code]'),q=document.querySelector('[data-mfa-qr]');return{label:i.labels[0].textContent.trim(),autocomplete:i.autocomplete,mode:i.inputMode,qr:q.getAttribute('aria-label'),submit:document.querySelector('[data-mfa-submit]').textContent}})()`),{label:expected.code,autocomplete:'one-time-code',mode:'numeric',qr:expected.qr,submit:expected.confirm});
  await viewport(320);await layout(modal,'setup-'+lang+'-320');
 }
 assert.ok(await privateStorageCheck(tab,secret));await factor();await viewport(1280);await home();
 checks.push('Enrollment EN/DE/ES keeps labeled local QR, numeric one-time-code input, modal focus and Escape protection; setup material never photographed/stored.');
 stage='authenticated_names_and_dialogs';
 const originalHouse=await tab.evaluate(`document.querySelector('.ir-org strong').textContent`);
 for(const lang of locales){
  await choose(lang);assert.equal(await tab.evaluate(`document.querySelector('.ir-clients-home h1').textContent`),words[lang].clients);
  assert.equal(await tab.evaluate(`document.querySelector('.rc-session p').textContent`),username);assert.equal(await tab.evaluate(`document.querySelector('.ir-org strong').textContent`),originalHouse);
  // HTMLElement.click() alone does not focus its target. Model the focused
  // operator button before opening, so native dialog restoration is meaningful.
  await tab.evaluate(`document.querySelector('.ir-org').focus()`);await tab.click('.ir-org');await tab.wait(`!!document.querySelector('dialog[aria-labelledby=name-title]')`,'name dialog');
  const nameDialog='dialog[aria-labelledby=name-title]';assert.equal(await tab.evaluate(`document.querySelector('[name=name]').value`),originalHouse);assert.equal(await tab.evaluate(`document.querySelector('#name-title').textContent`),words[lang].house);
  for(const width of [1280,360,320]){await viewport(width);await layout(nameDialog,'name-'+lang+'-'+width);}
  await viewport(1280);await modalFocus(nameDialog);await key('Escape');await tab.wait(`!document.querySelector('dialog[aria-labelledby=name-title]')`,'close name dialog');
  assert.equal(await tab.evaluate(`document.activeElement===document.querySelector('.ir-org')`),true,'Focus returns to the actual opener.');
 }
 checks.push('Confirmed locale changes preserve literal operator/Systemhaus names and RC9 navigation; name dialog keyboard/open/close at1280/360/320px.');
 stage='nested_name_reauth';await choose('de');await tab.evaluate(`document.querySelector('.ir-org').focus()`);await tab.click('.ir-org');await logoutCookie();
 await tab.evaluate(`document.querySelector('[name=name]').form.requestSubmit()`);await tab.wait(`!!document.querySelector('dialog[aria-labelledby=name-title] input[type=password]')`,'name reauth');
 const namePosts=requests.filter(r=>r.path==='/api/v1/systemhaus'&&r.method==='POST').length;
 await tab.field('dialog[aria-labelledby=name-title] input[type=password]',password);await tab.evaluate(`(()=>{const d=document.querySelector('dialog[aria-labelledby=name-title]');[...d.querySelectorAll('button')].find(b=>b.textContent.trim()===${JSON.stringify(words.de.signIn)}).click()})()`);
 await tab.wait(`!!document.querySelector('[data-mfa-purpose=verify]')`,'nested MFA');
 for(const lang of locales){
  await tab.field(modal+' select',lang);await tab.wait(`document.querySelector('[data-mfa-challenge] h2').textContent===${JSON.stringify(mfaWords[lang].verifyTitle)}`,'verify locale');
  assert.equal(await tab.evaluate(`document.querySelector('[data-mfa-submit]').textContent`),mfaWords[lang].verify);
  await tab.click('[data-mfa-use-recovery]');assert.equal(await tab.evaluate(`document.querySelector('[data-mfa-code]').labels[0].textContent.trim()`),mfaRecoveryWords[lang].code);assert.equal(await tab.evaluate(`document.querySelector('[data-mfa-submit]').textContent`),mfaRecoveryWords[lang].submit);
  await viewport(320);await layout(modal,'recovery-mode-'+lang+'-320');await tab.click('[data-mfa-use-recovery]');
  await viewport(1280);await screenshot('verify-'+lang+'.png');await modalFocus(modal);
  assert.equal(await tab.evaluate(`document.querySelectorAll('dialog[open]').length`),2,'Underlying operation remains open behind the top modal.');
 }
 await factor();await tab.wait(`!document.querySelector('.rc-mfa-dialog')`,'top modal closed');
 assert.equal(requests.filter(r=>r.path==='/api/v1/systemhaus'&&r.method==='POST').length,namePosts,'Reauth does not automatically retry the name write.');
 assert.equal(await tab.evaluate(`document.querySelector('[name=name]').value`),originalHouse);await key('Escape');await home();
 checks.push('Nested name-operation reauth: EN/DE/ES verify/recovery controls remain accessible at320px, top modal traps keyboard, MFA completes without automatic write. Recovery redemption itself reused from39.');
 stage='admin_local_reauth';await tab.click('[data-admin-users]');await tab.wait(`!!document.querySelector('[name=newUsername]')&&!document.querySelector('[name=newUsername]').matches(':disabled')`,'admin ready');
 await tab.field('[name=newUsername]','Synthetic-Ñ-Ü');await logoutCookie();await tab.click('[data-admin-account-controls]>button');await tab.wait(`!!document.querySelector('[data-admin-users-login]')`,'admin local reauth');
 assert.equal(await tab.evaluate(`document.querySelector('[data-admin-users-login] button').textContent`),words.de.signIn);
 await viewport(390);await layout('[data-admin-users-login]','admin-reauth-de-390');await screenshot('admin-reauth-de-390.png');await viewport(1280);
 await tab.field('[name=adminUsersLoginPassword]',password);await tab.evaluate(`document.querySelector('[data-admin-users-login]').requestSubmit()`);await tab.wait(`!!document.querySelector('[data-mfa-purpose=verify]')`,'admin MFA');await factor();
 await tab.wait(`!document.querySelector('[data-admin-users-login]')&&!document.querySelector('[name=newUsername]').matches(':disabled')`,'admin restored');
 assert.equal(await tab.evaluate(`document.querySelector('[name=newUsername]').value`),'Synthetic-Ñ-Ü');assert.equal(await tab.evaluate(`document.querySelector('[name=newPassword]').value`),'');
 assert.equal(requests.filter(r=>r.path==='/api/v1/admin/users'&&r.method==='POST').length,0);
 checks.push('German local user-creation reauth preserves an unsent Unicode draft through MFA, keeps new/operator passwords separate and creates no account.');
 stage='qa_observations';
 const downloads=path.join(out,'downloads');await mkdir(downloads);await browser.send('Browser.setDownloadBehavior',{behavior:'allow',browserContextId:context,downloadPath:downloads,eventsEnabled:true});
 const guidePath=path.join(root,'GUIA-QA-WASCAR.html'),guide=await page(pathToFileURL(guidePath).href),storageKey='RackClick.QA.Wascar.results.v1';
 const old={result:'Not Pass',notes:'Synthetic preserved observation <tag> Ñ Ü',updated:'2026-11-16',hash:'old-case',bundle:'old-synthetic-bundle',revision:'previous'};
 await guide.evaluate(`localStorage.setItem(${JSON.stringify(storageKey)},JSON.stringify({'QA-181':${JSON.stringify(old)},'QA-999999':${JSON.stringify(old)}}))`);await guide.send('Page.reload');
 await guide.wait(`document.querySelector('[data-case="QA-181"] [data-notes]')?.value===${JSON.stringify(old.notes)}`,'prior observations retained');
 assert.ok(await guide.evaluate(`document.querySelector('[data-case="QA-181"] [data-stamp]').textContent.includes('conservar notas y volver a probar')`));
 for(const id of ['QA-181','QA-182','QA-183','QA-184','QA-185','QA-186'])assert.equal(await guide.evaluate(`document.querySelector('[data-case="${id}"] .module strong').textContent`),'NO DISPONIBLE · pendiente');
 await guide.field('[data-case="QA-184"] [data-result]','Bloqueado');await guide.send('Runtime.evaluate',{expression:`document.querySelector('#export').click()`,userGesture:true});
 const file=await poll(async()=>{const names=await readdir(downloads);return names.find(n=>n.endsWith('.json'))},'observations export');
 const saved=JSON.parse(await readFile(path.join(downloads,file),'utf8'));assert.deepEqual(saved.records['QA-181'],old);assert.deepEqual(saved.records['QA-999999'],old);assert.equal(saved.records['QA-184'].result,'Bloqueado');
 const invalidPath=path.join(out,'invalid-observations.private.json');await writeFile(invalidPath,JSON.stringify({...saved,profile:'wrong-profile'}));
 async function upload(filePath){const doc=await guide.send('DOM.getDocument');const node=await guide.send('DOM.querySelector',{nodeId:doc.root.nodeId,selector:'#import'});await guide.send('DOM.setFileInputFiles',{nodeId:node.nodeId,files:[filePath]});}
 await upload(invalidPath);await guide.wait(`document.querySelector('#notice').textContent.includes('No se pudo importar')`,'invalid import rejected');assert.equal(await guide.evaluate(`document.querySelector('[data-case="QA-181"] [data-notes]').value`),old.notes);
 expectedConfirmation=true;await upload(path.join(downloads,file));await guide.wait(`document.querySelector('#notice').textContent.includes('Notas guardadas')`,'explicit confirmed import');assert.equal(confirmations,1);
 assert.equal(await guide.evaluate(`document.querySelector('[data-case="QA-181"] [data-notes]').value`),old.notes);assert.equal(await guide.evaluate(`!!document.querySelector('tag')`),false);assert.equal(exceptions.length,0);
 checks.push('Fresh browser-only QA profile preserves old/retired synthetic notes, flags changed versions, keeps planned cases unavailable, exports/imports explicitly and rejects invalid imports without loss. No Wascar storage accessed.');
 await writeFile(path.join(out,'browser-authentication-locales-result.json'),JSON.stringify({result:'PASS',checks,geometry,captures,requests,responses,provider:'synthetic-test-DI',transport:'real-Kestrel-loopback-HTTP',vmAccessed:false,recoveryRedemptionReused:true,allThirteenMounted:false},null,2)+'\n');console.log(JSON.stringify({result:'PASS',checks:checks.length}));
}catch(error){
 await writeFile(path.join(out,'browser-authentication-locales-result.json'),JSON.stringify({result:'FAIL',stage,checks,geometry,captures,requests,responses,diagnostic:String(error?.message||'fixture_failure').replaceAll(password,'[redacted]').replaceAll(secret||'__none__','[redacted]'),runtimeExceptions:exceptions.length},null,2)+'\n');console.error('Authentication locale scenario failed; sanitized stage retained.');process.exitCode=1;
}finally{for(const ws of sockets)try{ws.close()}catch{}try{edge.kill()}catch{}secret='';}

