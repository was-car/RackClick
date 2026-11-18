// Real Edge/CDP against a Kestrel + PostgreSQL laboratory. No new npm dependency.
// Deliberately does not capture screenshots, body text, requests, cookies, QR or secret values in its artifacts.
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {createServer} from 'node:net';
import {once} from 'node:events';
import {mkdir,writeFile} from 'node:fs/promises';
import path from 'node:path';
import {createHmac,randomUUID} from 'node:crypto';

const origin=process.env.RACKCLICK_TEST_ORIGIN,username=process.env.RACKCLICK_TEST_USERNAME,password=process.env.RACKCLICK_TEST_PASSWORD;
const out=process.env.RACKCLICK_TEST_OUTPUT;
if(!origin||!username||!password||!out||new URL(origin).hostname!=='127.0.0.1')throw Error('Explicit isolated loopback laboratory required.');
await mkdir(out,{recursive:true});
const root=path.resolve('../..'),profile=path.join(root,'.local','browser-auth-recovery-context',randomUUID());
await mkdir(profile,{recursive:true});
const probe=createServer();probe.listen(0,'127.0.0.1');await once(probe,'listening');const port=probe.address().port;await new Promise(r=>probe.close(r));
const edge=spawn(process.env.RACKCLICK_EDGE_PATH||'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',[
 '--headless=new','--disable-gpu','--no-first-run','--no-default-browser-check','--remote-debugging-address=127.0.0.1',
 '--remote-debugging-port='+port,'--user-data-dir='+profile,'about:blank'
],{windowsHide:true,stdio:'ignore'});
const sockets=[],checks=[],responses=[],exceptions=[],requests=[],paused=[];
let expectedConfirmation=false,expectedReload=false,confirmations=0;
const delay=ms=>new Promise(resolve=>setTimeout(resolve,ms));
async function poll(fn,label,ms=20000){const end=Date.now()+ms;while(Date.now()<end){try{const v=await fn();if(v)return v;}catch{}await delay(80);}throw Error('Timeout at '+label);}
class CDP {
 constructor(ws){this.ws=ws;this.id=0;this.pending=new Map();ws.addEventListener('message',event=>{
  const m=JSON.parse(event.data);if(m.id){const p=this.pending.get(m.id);if(!p)return;this.pending.delete(m.id);clearTimeout(p.timer);m.error?p.reject(Error('CDP command failed')):p.resolve(m.result);}
  else if(m.method==='Runtime.exceptionThrown')exceptions.push('runtime_exception');
  else if(m.method==='Page.javascriptDialogOpening'){
   const accept=expectedConfirmation&&m.params.type==='confirm'||expectedReload&&m.params.type==='beforeunload';expectedConfirmation=false;expectedReload=false;
   if(accept)confirmations++;else exceptions.push('unexpected_dialog');
   this.send('Page.handleJavaScriptDialog',{accept}).catch(()=>exceptions.push('dialog_handling_failed'));
  }
  else if(m.method==='Fetch.requestPaused')paused.push(m.params);
  else if(m.method==='Network.requestWillBeSent'){const u=new URL(m.params.request.url);if(u.origin===origin)requests.push({label:this.label,path:u.pathname,method:m.params.request.method,...(u.pathname==='/api/v1/me/preferences'&&m.params.request.method==='POST'?{body:m.params.request.postData,actor:m.params.request.headers['X-RackClick-Actor'],requestId:m.params.request.headers['Idempotency-Key'],revision:m.params.request.headers['If-Match']}:{} )});}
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
try {
 const info=await poll(async()=>{const r=await fetch(`http://127.0.0.1:${port}/json/version`);return r.ok?r.json():null;},'Edge startup');
 browser=await CDP.connect(info.webSocketDebuggerUrl);
 async function page(context,label){
  const target=await browser.send('Target.createTarget',{url:origin,browserContextId:context});
  const entry=await poll(async()=>(await(await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find(t=>t.id===target.targetId),'page target');
  const p=await CDP.connect(entry.webSocketDebuggerUrl);p.label=label;
  for(const domain of ['Runtime','Network','Page'])await p.send(domain+'.enable');return p;
 }
 const c1=(await browser.send('Target.createBrowserContext')).browserContextId;
 tab=await page(c1,'A1');
 const prefsRoute='/api/v1/me/preferences';
 const posts=label=>requests.filter(r=>r.label===label&&r.path===prefsRoute&&r.method==='POST');
 const setting='.ir-clients-home .rc-settings button[aria-label]';
 async function home(p,pendingAllowed=false){await p.wait(`!!document.querySelector(${JSON.stringify(setting)})&&${pendingAllowed?"document.querySelector('[data-preferences-status]')?.dataset.preferencesStatus!=='loading'":'!document.querySelector('+JSON.stringify(setting)+').disabled'}`,'preferences ready');}
 async function identity(p){return p.evaluate(`fetch('/api/v1/me').then(async r=>r.ok?(await r.json()).user.id:null)`);}
 async function logoutCookie(p){assert.equal(await p.evaluate(`(async()=>{const s=await(await fetch('/api/v1/me')).json();return(await fetch('/api/v1/auth/logout',{method:'POST',headers:{'X-RackClick-CSRF':s.csrf}})).status})()`),204);}
 async function factor(p){
  await poll(()=>Math.floor(Date.now()/30000)+1>lastStep,'unused TOTP step',35000);
  lastStep=Math.max(Math.floor(Date.now()/30000),lastStep+1);
  await p.field('[data-mfa-code]',totp(secret,lastStep));await p.click('[data-mfa-submit]');
  await p.wait(`!document.querySelector('[data-mfa-challenge]')`,'MFA completed');
 }
 async function login(p,user,initial=false){
  await p.wait(`!!document.querySelector('[name=password]')&&!document.querySelector('[name=password]').form.querySelector('button[type=submit]').disabled`,'login form');
  await p.field('select','en');await p.field('[name=username]',user);await p.field('[name=password]',password);
  await p.evaluate(`document.querySelector('[name=password]').form.requestSubmit()`);
  if(initial){await p.wait(`!!document.querySelector('[data-mfa-start]')`,'enrollment start');await p.click('[data-mfa-start]');await p.wait(`!!document.querySelector('[data-mfa-secret]')`,'enrollment material');secret=await p.evaluate(`document.querySelector('[data-mfa-secret]').textContent.trim()`);await factor(p);}
  else if(user===username){await p.wait(`!!document.querySelector('[data-mfa-purpose="verify"]')`,'verification');await factor(p);}
  await home(p,true);
 }
 async function journal(p,actor){return p.evaluate(`(async()=>{const db=await new Promise((r,j)=>{const q=indexedDB.open('RackClick.UserPreferences.v1',1);q.onsuccess=()=>r(q.result);q.onerror=()=>j(Error('journal open'));});try{return await new Promise((r,j)=>{const tx=db.transaction('pending','readonly');let value;tx.objectStore('pending').get(${JSON.stringify(actor)}).onsuccess=e=>value=e.target.result;tx.oncomplete=()=>r(value??null);tx.onerror=()=>j(Error('journal read'));});}finally{db.close();}})()`);}
 async function lose(p,at,action){
  paused.length=0;await p.send('Fetch.enable',{patterns:[{urlPattern:origin+prefsRoute,requestStage:at}]});await action();
  const stopped=await poll(()=>paused.find(x=>x.request.method==='POST'),'original POST intercepted');
  if(at==='Response')assert.equal(stopped.responseStatusCode,200,'Commit response reached the network boundary before deliberate loss.');
  await p.send('Fetch.failRequest',{requestId:stopped.requestId,errorReason:'Aborted'});await p.send('Fetch.disable');
  await p.wait(`!!document.querySelector('[data-preferences-pending]')&&!document.querySelector('[data-preferences-query]').disabled`,'durable pending intention');
 }
 async function reload(p){expectedReload=true;await p.send('Page.reload',{ignoreCache:true});await home(p,true);expectedReload=false;}
 await login(tab,username,true);const actor=await identity(tab);assert.ok(actor);
 stage='initial_user_draft';
 // Hold every users GET, while allowing the independent data-panel status to settle.
 // This avoids treating an inherited disabled fieldset as proof of input readiness.
 paused.length=0;await tab.send('Fetch.enable',{patterns:[{urlPattern:origin+'/api/v1/admin/users',requestStage:'Response'}]});
 await tab.click('[data-admin-users]');await poll(()=>paused.some(x=>x.request.method==='GET'),'initial users read held');
 await tab.wait(`!!document.querySelector('[name=newUsername]')&&!document.querySelector('[data-admin-account-controls]').disabled`,'account fieldset ready independently');
 const blocked=await tab.evaluate(`['newUsername','newPassword'].map(name=>document.querySelector('[name='+name+']').matches(':disabled'))`);
 assert.deepEqual(blocked,[true,true],'Initial list/journal restoration must finish before accepting a new draft.');
 for(const x of [...paused])await tab.send('Fetch.continueRequest',{requestId:x.requestId});await tab.send('Fetch.disable');
 await tab.wait(`!document.querySelector('[name=newUsername]').matches(':disabled')&&!document.querySelector('[name=newUsername]').form.querySelector('[type=submit]').matches(':disabled')`,'initial user list restored');
 await tab.field('[name=newUsername]','Unsent synthetic draft');await tab.field('[name=newPassword]',password);
 assert.equal(await tab.evaluate(`document.querySelector('[name=newUsername]').value`),'Unsent synthetic draft');
 assert.equal(requests.some(r=>r.path==='/api/v1/admin/users'&&r.method==='POST'),false);
 checks.push('Initial user inputs stay disabled until real read/journal restoration; a new in-view draft is then retained without sending.');
 // Create an independent synthetic actor with no group/client grants through the real API.
 const otherName='context.synthetic.other';
 assert.equal(await tab.evaluate(`(async()=>{const me=await(await fetch('/api/v1/me')).json(),s=await(await fetch('/api/v1/admin/users')).json();return(await fetch('/api/v1/admin/users',{method:'POST',headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':me.user.id,'If-Match':'"'+s.revision+'"','Idempotency-Key':crypto.randomUUID()},body:JSON.stringify({username:${JSON.stringify(otherName)},password:${JSON.stringify(password)}})})).status;})()`),201);
 await tab.click('.rc-admin-users header button');await home(tab);
 stage='postcommit_loss_reload';
 await lose(tab,'Response',()=>tab.click(setting));assert.equal(posts('A1').length,1);
 const committedIntent=await journal(tab,actor);assert.ok(committedIntent);assert.equal(committedIntent.requestId,posts('A1')[0].requestId);
 await reload(tab);assert.deepEqual(await journal(tab,actor),committedIntent);assert.equal(posts('A1').length,1);
 await tab.wait(`!!document.querySelector('[data-preferences-pending]')`,'pending after reload');
 checks.push('A committed preference with a deliberately lost response survives actual page reload in IndexedDB; no automatic POST.');
 stage='second_session';
 const c2=(await browser.send('Target.createBrowserContext')).browserContextId,p2=await page(c2,'A2');await login(p2,username);
 const seen=await p2.evaluate(`fetch('/api/v1/me/preferences').then(r=>r.json())`);
 assert.equal(seen.revision,1);assert.equal(seen[committedIntent.key],committedIntent.value);assert.equal(await journal(p2,actor),null,'Independent browser storage has no A1 journal.');
 await p2.click(setting);await p2.wait(`document.querySelector('[data-preferences-revision]').textContent==='2'&&!document.querySelector('[data-preferences-pending]')`,'second session commits next revision');
 await tab.click('[data-preferences-query]');await tab.wait(`!document.querySelector('[data-preferences-pending]')&&document.querySelector('[data-preferences-revision]').textContent==='2'`,'original historical commit reconciled against current revision');
 assert.equal(await journal(tab,actor),null);assert.equal(posts('A1').length,1);assert.equal(posts('A2').length,1);
 checks.push('Independent MFA session observes the committed value and advances revision; explicit original lookup reconciles the historical receipt without re-sending.');
 stage='other_identity';
 await lose(tab,'Request',()=>tab.field('.ir-clients-home .rc-settings select','es'));
 const pending=await journal(tab,actor),originalRequest=posts('A1')[1];assert.ok(pending);assert.equal(pending.revision,2);assert.equal(posts('A1').length,2);
 await logoutCookie(tab);const pb=await page(c1,'B');await login(pb,otherName);const other=await identity(pb);assert.notEqual(other,actor);
 await reload(tab);assert.equal(await identity(tab),other);assert.equal(await tab.evaluate(`!!document.querySelector('[data-preferences-pending]')`),false);
 assert.deepEqual(await journal(tab,actor),pending);assert.equal(posts('A1').length,2);
 // Deliberate, separately classified server negative: B cannot submit A's header.
 assert.equal(await pb.evaluate(`(async()=>{const me=await(await fetch('/api/v1/me')).json();return(await fetch('/api/v1/me/preferences',{method:'POST',headers:{'Content-Type':'application/json','X-RackClick-CSRF':me.csrf,'X-RackClick-Actor':${JSON.stringify(actor)},'If-Match':'"preferences-2"','Idempotency-Key':${JSON.stringify(pending.requestId)}},body:JSON.stringify({key:'language',value:'es'})})).status;})()`),409);
 assert.equal((await pb.evaluate(`fetch('/api/v1/me/preferences').then(r=>r.json())`)).revision,0);
 checks.push('Another identity in the same browser storage cannot see, send or remove A’s pending intention; a deliberate forged-actor API call is rejected.');
 stage='return_original_identity';
 await logoutCookie(pb);expectedReload=true;await tab.send('Page.reload',{ignoreCache:true});expectedReload=false;await login(tab,username);
 await tab.wait(`!!document.querySelector('[data-preferences-pending]')&&!document.querySelector('[data-preferences-query]').disabled`,'original actor restores its pending journal');
 assert.deepEqual(await journal(tab,actor),pending);assert.equal(posts('A1').length,2);
 await tab.click('[data-preferences-query]');await tab.wait(`document.querySelector('[data-preferences-status]').dataset.preferencesStatus==='notRecorded'`,'notRecorded preserves uncertainty');
 assert.deepEqual(await journal(tab,actor),pending);assert.equal(posts('A1').length,2);
 await tab.click('[data-preferences-retry]');await tab.wait(`!document.querySelector('[data-preferences-pending]')&&document.querySelector('[data-preferences-revision]').textContent==='3'`,'one explicit retry commits');
 assert.equal(posts('A1').length,3);assert.deepEqual(posts('A1')[2],originalRequest,'Explicit retry keeps actor, requestId, body and revision byte for byte.');
 assert.equal(await journal(tab,actor),null);await reload(p2);
 const persisted=await p2.evaluate(`fetch('/api/v1/me/preferences').then(r=>r.json())`);assert.equal(persisted.language,'es');assert.equal(persisted.revision,3);
 assert.ok(await privateStorageCheck(tab,secret));assert.equal(exceptions.length,0);
 checks.push('Returning original actor completes MFA, restores original intent, keeps notRecorded pending and explicitly retries exact immutable request once; second session sees persistence.');
 await writeFile(path.join(out,'browser-auth-recovery-context-result.json'),JSON.stringify({result:'PASS',checks,requests,responses,provider:'synthetic-test-DI',transport:'real-Kestrel-loopback-HTTP',serviceTokenTested:false,vmAccessed:false},null,2)+'\n');
 console.log(JSON.stringify({result:'PASS',checks:checks.length}));
}catch(error){
 await writeFile(path.join(out,'browser-auth-recovery-context-result.json'),JSON.stringify({result:'FAIL',stage,checks,requests,responses,diagnostic:String(error?.message||'fixture_failure').replaceAll(password,'[redacted]').replaceAll(secret||'__none__','[redacted]'),runtimeExceptions:exceptions.length},null,2)+'\n');
 console.error('Authentication recovery browser scenario failed; sanitized stage retained.');process.exitCode=1;
}finally{for(const ws of sockets)try{ws.close()}catch{}try{edge.kill()}catch{}secret='';}

