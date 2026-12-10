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
const root=path.resolve('../..'),profile=path.join(root,'.local','browser-mfa-reauth',randomUUID());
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
try {
 const info=await poll(async()=>{const r=await fetch(`http://127.0.0.1:${port}/json/version`);return r.ok?r.json():null;},'Edge startup');
 browser=await CDP.connect(info.webSocketDebuggerUrl);
 const context=await browser.send('Target.createBrowserContext');
 const target=await browser.send('Target.createTarget',{url:origin,browserContextId:context.browserContextId});
 const entry=await poll(async()=>(await(await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find(t=>t.id===target.targetId),'page target');
 tab=await CDP.connect(entry.webSocketDebuggerUrl);
 for(const domain of ['Runtime','Network','Page'])await tab.send(domain+'.enable');
 async function currentIdentity(){return tab.evaluate(`fetch('/api/v1/me').then(async r=>r.ok?(await r.json()).user.id:null)`);}
 async function logoutCookie(){assert.equal(await tab.evaluate(`(async()=>{const s=await(await fetch('/api/v1/me')).json();return(await fetch('/api/v1/auth/logout',{method:'POST',headers:{'X-RackClick-CSRF':s.csrf}})).status})()`),204);}
 async function confirmFactor(){
  // Reauthentication must not reuse a consumed TOTP time step. Wait for the next
  // acceptable step instead of changing the DB, disabling replay checks or retrying codes.
  await poll(()=>Math.floor(Date.now()/30000)+1>lastStep,'unused TOTP step',35000);
  lastStep=Math.max(Math.floor(Date.now()/30000),lastStep+1);
  await tab.field('[data-mfa-code]',totp(secret,lastStep));await tab.click('[data-mfa-submit]');
  await tab.wait(`!document.querySelector('[data-mfa-challenge]')`,'MFA completed');
 }
 const postCount=route=>requests.filter(r=>r.method==='POST'&&r.path===route).length;
 async function loseBeforeCommit(route,action){
  paused.length=0;await tab.send('Fetch.enable',{patterns:[{urlPattern:origin+route,requestStage:'Request'}]});
  await action();const stopped=await poll(()=>paused.find(x=>x.request.method==='POST'),'paused original POST');
  await tab.send('Fetch.failRequest',{requestId:stopped.requestId,errorReason:'Aborted'});await tab.send('Fetch.disable');
 }
 await tab.wait(`!!document.querySelector('[name=password]')&&!document.querySelector('[name=password]').form.querySelector('button[type=submit]').disabled`,'initial password form');
 await tab.field('select','en');await tab.field('[name=username]',username);await tab.field('[name=password]',password);
 await tab.evaluate(`document.querySelector('[name=password]').form.requestSubmit()`);
 await tab.wait(`!!document.querySelector('[data-mfa-start]')`,'first enrollment');await tab.click('[data-mfa-start]');
 await tab.wait(`!!document.querySelector('[data-mfa-secret]')`,'synthetic enrollment material');secret=await tab.evaluate(`document.querySelector('[data-mfa-secret]').textContent.trim()`);
 await confirmFactor();await tab.wait(`!!document.querySelector('.ir-nav')`,'authenticated application');
 const actor=await currentIdentity();assert.ok(actor);
 checks.push('Synthetic actor completes initial enrollment before any operation.');

 if (process.env.RACKCLICK_TEST_P09_NOTICES==='1') {
  stage='p09_change_channel';
  const {verifyExpiredNoticeSession}=await import('./p09-expired-notice.mjs');
  await verifyExpiredNoticeSession({tab,username,password,currentIdentity,confirmFactor,actor,checks,responses,out});
 } else {
 stage='user_creation';await tab.click('[data-admin-users]');
 await tab.wait(`(()=>{const n=document.querySelector('[name=newUsername]');return n&&!n.matches(':disabled')&&!n.form.querySelector('button[type=submit]').matches(':disabled')})()`,'user creation initial load complete');
 await tab.field('[name=newUsername]','reauth.synthetic.pending');await tab.field('[name=newPassword]',password);
 await tab.wait(`(()=>{const p=document.querySelector('[name=newPassword]');return p&&!p.matches(':disabled')&&!p.form.querySelector('button[type=submit]').matches(':disabled')&&p.form.checkValidity()})()`,'creation form enabled and valid');
 await loseBeforeCommit('/api/v1/admin/users',()=>tab.evaluate(`document.querySelector('[name=newPassword]').form.requestSubmit()`));
 await tab.wait(`!!document.querySelector('[data-cancel-user]')`,'pending original user creation');
 const originalName=await tab.evaluate(`document.querySelector('[name=newUsername]').value`),initialCreates=postCount('/api/v1/admin/users');
 assert.equal(initialCreates,1);await logoutCookie();
 await tab.evaluate(`(()=>{const b=[...document.querySelectorAll('.rc-admin-users button')].find(b=>b.textContent.trim()==='Check original result');if(!b)throw Error('check action');b.click()})()`);
 await tab.wait(`!!document.querySelector('[data-admin-users-login]')`,'local user creation reauth form');
 await tab.field('[name=adminUsersLoginPassword]',password);await tab.evaluate(`document.querySelector('[data-admin-users-login]').requestSubmit()`);
 await tab.wait(`!!document.querySelector('[data-mfa-purpose="verify"]')`,'user creation MFA verification');
 assert.equal(await currentIdentity(),null);assert.equal(postCount('/api/v1/admin/users'),initialCreates);
 await confirmFactor();await tab.wait(`!document.querySelector('[data-admin-users-login]')&&!!document.querySelector('[data-cancel-user]')&&!document.querySelector('[data-cancel-user]').matches(':disabled')`,'original creation recovered after MFA');
 assert.equal(await currentIdentity(),actor);assert.equal(postCount('/api/v1/admin/users'),initialCreates);
 assert.equal(await tab.evaluate(`document.querySelector('[name=newUsername]').value`),originalName);
 assert.equal(await tab.evaluate(`document.querySelector('[name=newPassword]').value`),'');
 const beforeQuery=responses.length;
 await tab.evaluate(`(()=>{const b=[...document.querySelectorAll('.rc-admin-users button')].find(b=>b.textContent.trim()==='Check original result');if(!b||b.matches(':disabled'))throw Error('Original query is not ready');b.click()})()`);
 await poll(()=>responses.slice(beforeQuery).some(r=>r.path.startsWith('/api/v1/admin/users/operations/')&&r.status===200),'explicit original status response');
 await tab.wait(`!!document.querySelector('[data-cancel-user]')&&!document.querySelector('[data-cancel-user]').matches(':disabled')`,'explicit original status query ready');
 assert.equal(postCount('/api/v1/admin/users'),initialCreates);
 await tab.click('[data-cancel-user]');await tab.wait(`!document.querySelector('[data-cancel-user]')`,'explicit cancellation of unsent creation');
 checks.push('Expired user creation reauth waits for MFA; same actor and original intention recovered, password cleared, no automatic creation, explicit query/cancel.');

 stage='preferences';await tab.click('.rc-admin-users header button');
 await tab.wait(`!!document.querySelector('.ir-clients-home .rc-settings button[aria-label]')&&!document.querySelector('.ir-clients-home .rc-settings select').disabled`,'preferences ready');
 await loseBeforeCommit('/api/v1/me/preferences',()=>tab.click('.ir-clients-home .rc-settings button[aria-label]'));
 await tab.wait(`!!document.querySelector('[data-preferences-pending]')`,'pending personal preference');
 const initialPreferences=postCount('/api/v1/me/preferences');assert.equal(initialPreferences,1);
 await logoutCookie();await tab.click('[data-preferences-query]');await tab.wait(`!!document.querySelector('[data-preferences-password]')`,'preference reauth form');
 await tab.field('[data-preferences-password]',password);await tab.click('[data-preferences-authenticate]');
 await tab.wait(`!!document.querySelector('[data-mfa-purpose="verify"]')`,'preferences MFA verification');
 assert.equal(await currentIdentity(),null);assert.equal(postCount('/api/v1/me/preferences'),initialPreferences);
 await confirmFactor();await tab.wait(`!!document.querySelector('[data-preferences-pending]')&&!document.querySelector('[data-preferences-query]').disabled&&!document.querySelector('[data-preferences-password]')`,'preference original recovered');
 assert.equal(await currentIdentity(),actor);assert.equal(postCount('/api/v1/me/preferences'),initialPreferences);
 await tab.click('[data-preferences-query]');await tab.wait(`document.querySelector('[data-preferences-status]')?.dataset.preferencesStatus==='notRecorded'`,'explicit original preference lookup');
 expectedConfirmation=true;await tab.click('[data-preferences-cancel]');await tab.wait(`!document.querySelector('[data-preferences-pending]')`,'explicit preference cancellation');
 assert.equal(confirmations,1,'The operator explicitly accepts the actual native cancel confirmation.');
 assert.equal(postCount('/api/v1/me/preferences'),initialPreferences);
 assert.ok(await privateStorageCheck(tab,secret));assert.equal(exceptions.length,0);
 checks.push('Expired preferences reauth waits for MFA, retains same actor and pending intention, performs no automatic setting write and allows explicit lookup/cancel.');
 if(process.env.RACKCLICK_TEST_P08_FAVORITE==='1'){
  stage='p08_favorite_mfa';
  const {verifyFavoriteThroughMfa}=await import('./p08-favorite-mfa-focus.mjs');
  await verifyFavoriteThroughMfa({tab,password,currentIdentity,logoutCookie,confirmFactor,loseBeforeCommit,postCount,actor,checks});
 }
 }
 const report={result:'PASS',checks,requests,responses,provider:'synthetic-test-DI',transport:'real-Kestrel-loopback-HTTP',serviceTokenTested:false,productionOrQaEnabled:false};
 await writeFile(path.join(out,'browser-mfa-reauthentication-result.json'),JSON.stringify(report,null,2)+'\n');
 console.log(JSON.stringify({result:'PASS',checks:checks.length}));
}catch(error){
 const creationState=await tab?.evaluate(`(()=>{const p=document.querySelector('[name=newPassword]'),n=document.querySelector('[name=newUsername]'),b=p?.form.querySelector('button[type=submit]'),f=document.querySelector('[data-admin-account-controls]');return{hasForm:!!p,usernameValid:n?.validity.valid,passwordValid:p?.validity.valid,submitDisabled:b?.matches(':disabled'),inputDisabled:p?.matches(':disabled'),fieldsetDisabled:f?.disabled,formValid:p?.form.checkValidity()}})()`).catch(()=>null);
 await writeFile(path.join(out,'browser-mfa-reauthentication-result.json'),JSON.stringify({result:'FAIL',stage,checks,requests,responses,creationState,diagnostic:String(error?.message||'fixture_failure').replaceAll(password,'[redacted]').replaceAll(secret||'__none__','[redacted]'),runtimeExceptions:exceptions.length},null,2)+'\n');
 console.error('Reauthentication browser scenario failed; sanitized stage retained.');process.exitCode=1;
}finally{for(const ws of sockets)try{ws.close()}catch{}try{edge.kill()}catch{}secret='';}
