// Real Edge and the compiled dashboard, with isolated synthetic HTTP responses.
import assert from 'node:assert/strict';
import { execFileSync, spawn } from 'node:child_process';
import { once } from 'node:events';
import { readFile, mkdir, writeFile } from 'node:fs/promises';
import { createServer } from 'node:http';
import { createServer as createHttpsServer } from 'node:https';
import { createHash, X509Certificate } from 'node:crypto';
import path from 'node:path';
import { setTimeout as delay } from 'node:timers/promises';
import { httpsCertificateWords } from '../src/https-certificate-words.ts';
import { certificateUploadWords } from '../src/https-certificate-upload-words.ts';

const dist = path.resolve('dist');
const output = path.resolve(process.env.RACKCLICK_TEST_OUTPUT || '../../.local/tls-dashboard-browser');
const profile = path.join(output, 'edge-' + crypto.randomUUID());
await mkdir(profile, {recursive: true});
const id = '62999784-4bf1-47c6-8194-94b6edcc593c';
const globalRights = ['security.manage', 'systemhaus.manage'];
const fingerprint = '9876ABCD'.repeat(8);
const cert = {subject: 'CN=<Lab>', issuer: 'CN=Example issuer', keyAlgorithm: 'RSA',
  notBeforeUtc: '2026-01-01T10:00:00Z', notAfterUtc: '2027-01-01T10:00:00Z', fingerprintSha256: fingerprint};
const uploadTrial=process.argv.includes('--upload');
const nextPin='ab'.repeat(32);
let pinnedKey, upload, operation, dropped=false, posts=0, writes=0, lookups=0, requestChecks=[];
const receiptIds=new Set();
let rights, lang, available, denied, reads;
const respond=async (req, res) => {
  const {pathname} = new URL(req.url, 'http://localhost');
  const json = (body, status = 200, headers = {}) => {
    res.writeHead(status, {'Content-Type': 'application/json', 'Cache-Control': 'no-store', ...headers});
    res.end(JSON.stringify(body));
  };
  if (pathname === '/api/v1/me') return json({user: {id, houseId:id, userName:'Lab'}, csrf:'fixture',
    permissions:{systemhausCapabilities:rights, customers:[{customerId:id, capabilities:globalRights}]}});
  if (pathname === '/api/v1/customers') return json([]);
  if (pathname === '/api/v1/me/mfa') return json({
    userId:id, userName:'Lab', available:false, required:false, enrollmentPending:false, factorState:'none',
    globalPolicyEnabled:false, graceDays:null, deadlineUtc:null, daysRemaining:null, deadlineReached:false,
    globalAdministratorExempt:true, sessionMfaVerified:false, canEnable:false, canDisable:false, canReset:false,
    revision:1, serverNowUtc:'2026-12-10T12:00:00Z'
  });
  if (pathname === '/api/v1/me/preferences') return json({kind:'userPreferences', ownerId:id, revision:1, language:lang, theme:'light'}, 200, {ETag:'"preferences-1"'});
  if (pathname === '/api/v1/admin/https-certificate') {
    reads++;
    if (denied) return json({error: 'forbidden'}, 403);
    return json({origin:'https://127.0.0.1:43872', status:'valid', certificate:cert, labOperatorAvailable:available,certificateUploadAvailable:upload});
  }
  if(upload && pathname.startsWith('/api/v1/admin/https-certificate/')) {
    if(req.method==='GET' && pathname.endsWith('/operations/'+operation)) {
      lookups++;
      return json({operationId:operation,status:'applied',code:'https_verified',activeSha256:nextPin});
    }
    if(req.method!=='POST' || req.headers.origin!==origin || req.headers['x-rackclick-csrf']!=='fixture') return json({error:'forbidden'},403);
    let raw='';for await(const chunk of req) raw+=chunk;
    const body=JSON.parse(raw);
    if(body.pfxBase64!=='MDIz'||body.password!=='synthetic-file') return json({error:'pfx_invalid'},422);
    if(pathname.endsWith('/preview')) return json({subject:'CN=New fixture',issuer:'CN=Issuer fixture',
      notBeforeUtc:cert.notBeforeUtc,expiresUtc:cert.notAfterUtc,activeSha256:fingerprint,candidateSha256:nextPin});
    if(pathname.endsWith('/apply')) {
      if(body.accountPassword!=='synthetic-account')return json({error:'https_certificate_reauthentication_required'},401);
      if(body.expectedActiveSha256!==fingerprint || body.expectedCandidateSha256!==nextPin)return json({error:'lab_selection_changed'},409);
      operation=body.operationId;posts++;
      const first=!receiptIds.has(operation);
      if(first){writes++;receiptIds.add(operation);}
      if(dropped==='before_headers' && first){res.destroy();return;}
      if(dropped==='during_body' && first){
        res.writeHead(202,{'Content-Type':'application/json','Content-Length':128});
        res.write('{"');setTimeout(()=>res.destroy(),40);return;
      }
      return json({operationId:operation,status:'pending'},202);
    }
  }
  if (pathname.startsWith('/api/')) return json({}, 404);
  const file = path.resolve(dist, '.' + (pathname === '/' ? '/index.html' : pathname));
  if (!file.startsWith(dist + path.sep)) return json({}, 404);
  try {
    const body = await readFile(file);
    const mime = {'.html':'text/html','.js':'text/javascript','.css':'text/css'}[path.extname(file)] || 'application/octet-stream';
    res.writeHead(200, {'Content-Type':mime}); res.end(body);
  } catch { json({}, 404); }
};
function syntheticHttps() {
  const pem=execFileSync(process.env.RACKCLICK_OPENSSL || 'C:/Program Files/Git/usr/bin/openssl.exe',
    ['req','-x509','-newkey','rsa:2048','-nodes','-keyout','-','-out','-','-days','1',
      '-subj','/CN=RackClick browser fixture','-addext','subjectAltName=IP:127.0.0.1'],{stdio:['ignore','pipe','ignore'],encoding:'utf8'});
  const leaf=pem.match(/-----BEGIN CERTIFICATE-----[\s\S]+?-----END CERTIFICATE-----/)[0];
  pinnedKey=createHash('sha256').update(new X509Certificate(leaf).publicKey.export({format:'der',type:'spki'})).digest('base64');
  return createHttpsServer({key:pem.match(/-----BEGIN PRIVATE KEY-----[\s\S]+?-----END PRIVATE KEY-----/)[0],cert:leaf},respond);
}
const server=uploadTrial?syntheticHttps():createServer(respond);
server.listen(0, '127.0.0.1');
await once(server, 'listening');
const origin = (uploadTrial?'https':'http')+'://127.0.0.1:' + server.address().port;
const edge = spawn(process.env.RACKCLICK_EDGE_PATH || 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', [
  '--headless=new','--no-first-run','--disable-gpu','--remote-debugging-port=0','--remote-debugging-address=127.0.0.1',
  ...(pinnedKey?['--ignore-certificate-errors-spki-list='+pinnedKey]:[]),'--user-data-dir=' + profile, 'about:blank'
], {windowsHide:true, stdio:'ignore'});
async function until(fn, label) {
  const end = Date.now() + 15000;
  while (Date.now() < end) { const result = await fn(); if (result) return result; await delay(80); }
  throw Error('Timed out waiting for ' + label);
}
let socket, seq = 0;
const pending = new Map(), exceptions = [];
function send(method, params = {}) {
  const id = ++seq;
  return new Promise((resolve, reject) => {
    const timeout = setTimeout(() => { pending.delete(id); reject(Error(method)); }, 15000);
    pending.set(id, message => { clearTimeout(timeout); message.error ? reject(Error(message.error.message)) : resolve(message.result); });
    socket.send(JSON.stringify({id, method, params}));
  });
}
async function evaluate(expression) {
  const result = await send('Runtime.evaluate', {expression, returnByValue:true});
  if (result.exceptionDetails) throw Error(result.exceptionDetails.text);
  return result.result.value;
}
const checks = [];
try {
  const port = await until(async () => (await readFile(path.join(profile, 'DevToolsActivePort'), 'utf8').catch(() => '')).split('\n')[0], 'Edge');
  const pages = await (await fetch('http://127.0.0.1:' + port + '/json/list')).json();
  socket = new WebSocket(pages.find(page => page.type === 'page').webSocketDebuggerUrl);
  await once(socket, 'open');
  socket.onmessage = ({data}) => {
    const message = JSON.parse(data);
    if (message.id) { pending.get(message.id)?.(message); pending.delete(message.id); }
    if (message.method === 'Runtime.exceptionThrown') exceptions.push(message.params.exceptionDetails.text);
  };
  await send('Runtime.enable');
  await send('Page.enable');
  if(uploadTrial) await send('Page.addScriptToEvaluateOnNewDocument',{source:`
    window.fixtureApplyFetches=0;
    const fetchImpl=window.fetch;
    window.fetch=function(url,init){
      if(typeof url==='string'&&url.endsWith('/https-certificate/apply'))window.fixtureApplyFetches++;
      return fetchImpl.apply(this,arguments);
    };`});
  for (const [language, caps, lab, width] of [
    ['es', globalRights, true, 1440], ['de', globalRights, true, 390], ['de', globalRights, false, 390], ['en', globalRights, undefined, 1440],
    ['en', ['security.manage'], false, 1440], ['es', ['systemhaus.manage'], false, 1440]
  ]) {
    lang = language; rights = caps; available = lab; reads = 0; denied = false;
    await send('Emulation.setDeviceMetricsOverride', {width, height:920, deviceScaleFactor:1, mobile:false});
    await send('Page.navigate', {url:origin + '/?case=' + checks.length});
    await until(() => evaluate(`!!document.querySelector('.ir-nav') && document.documentElement.lang === ${JSON.stringify(lang)}`), 'dashboard');
    const link = '[data-https-certificates-open]';
    const w = httpsCertificateWords[lang];
    const reminders = () => evaluate("document.querySelectorAll('[data-mfa-reminder]').length");
    await until(reminders, 'MFA reminder on home');
    assert.equal(await evaluate(`document.querySelector('${link}')?.textContent ?? null`), rights.length === 2 ? w.title : null);
    assert.equal(reads, 0);
    const reminderCounts = [await reminders()];
    if (rights.length === 2) {
      if (width === 390) await evaluate("document.querySelector('.ir-mobile-nav').click()");
      await evaluate(`document.querySelector('${link}').click()`);
      await until(() => evaluate("!!document.querySelector('[data-https-certificate-status=valid]')"), 'certificate');
      assert.equal(await evaluate("document.activeElement.id"), 'rc-https-certificates-title');
      assert.equal(await evaluate(`document.querySelector('${link}').getAttribute('aria-current')`), 'page');
      assert.equal(await evaluate("document.querySelector('[data-https-certificate-fingerprint]').textContent"), fingerprint);
      assert.equal(await evaluate("document.querySelector('.rc-https-certificates').innerText.includes('CN=<Lab>')"), true);
      assert.equal(await evaluate("document.querySelectorAll('.rc-https-certificates time').length"), 2);
      reminderCounts.push(await reminders());
      assert.equal(await evaluate("document.querySelector('.rc-https-help summary')?.textContent ?? null"), lab ? w.change : null);
      assert.equal(await evaluate("document.documentElement.scrollWidth <= innerWidth"), true);
      if (lab) {
        assert.ok(await evaluate("document.querySelector('.rc-https-help summary').getBoundingClientRect().bottom < innerHeight"));
        await evaluate("document.querySelector('.rc-https-help summary').click()");
        assert.ok(await evaluate("document.querySelector('.rc-https-help').innerText.includes('ABRIR-CERTIFICADOS-LAB.cmd')"));
        const shot = await send('Page.captureScreenshot', {format:'png'});
        await writeFile(path.join(output, 'certificados-' + lang + '.png'), Buffer.from(shot.data, 'base64'));
      }
      await evaluate("document.querySelector('.rc-https-certificates header button').click()");
      await until(() => evaluate("!document.querySelector('.rc-https-certificates')"), 'back to clients');
      reminderCounts.push(await reminders());
      if (width === 390) await evaluate("document.querySelector('.ir-mobile-nav').click()");
      await evaluate(`document.querySelector('${link}').click()`);
      await until(() => evaluate("!!document.querySelector('[data-https-certificate-status=valid]')"), 'reopened certificate');
      reminderCounts.push(await reminders());
      assert.deepEqual(reminderCounts, [1,1,1,1], 'MFA reminders on home, certificates, home and reopened certificates');
      denied = true;
      await evaluate("document.querySelector('.rc-https-certificates section button').click()");
      await until(() => evaluate("!!document.querySelector('.rc-https-certificates [role=alert]')"), 'permission change');
      assert.equal(await evaluate("document.querySelector('.rc-https-certificates [role=alert]').textContent"), w.denied);
      assert.equal(await evaluate("!!document.querySelector('[data-https-certificate-fingerprint],.rc-https-help')"), false);
      assert.equal(reads, 3);
    }
    checks.push({lang, rights, lab:lab ?? 'absent', width, reads, reminderCounts});
  }
  if(uploadTrial) {
    for (const [language,width,loseResponse] of [['es',1440,false],['de',390,'before_headers'],['en',1440,'during_body']]) {
      lang=language;rights=globalRights;available=true;upload=true;denied=false;dropped=loseResponse;
      const before=posts, beforeWrites=writes, prevLookups=lookups, words=certificateUploadWords[lang];
      await send('Emulation.setDeviceMetricsOverride',{width,height:920,deviceScaleFactor:1,mobile:false});
      await send('Page.navigate',{url:origin+'/?upload='+lang});
      await until(()=>evaluate("!!document.querySelector('[data-https-certificates-open]')"),'admin nav');
      if(width===390) await evaluate("document.querySelector('.ir-mobile-nav').click()");
      await evaluate("document.querySelector('[data-https-certificates-open]').click()");
      await until(()=>evaluate("!!document.querySelector('[data-cert-file]')"),'certificate upload form');
      const select=async name=>evaluate(`(()=>{const e=document.querySelector('[data-cert-file]'),t=new DataTransfer();t.items.add(new File([Uint8Array.of(48,50,51)],${JSON.stringify(name)}));e.files=t.files;e.dispatchEvent(new Event('change',{bubbles:true}));})()`);
      await select('public.cer');
      assert.equal(await evaluate("document.querySelector('[data-cert-result]').textContent"),words.invalidFile);
      await select('private.p12');
      await evaluate("document.querySelector('[data-cert-pfx-password]').value='synthetic-file';document.querySelector('[data-cert-preview]').click()");
      await until(()=>evaluate("document.querySelector('[data-cert-candidate-pin]')?.textContent"),'candidate');
      assert.equal(await evaluate("document.querySelector('[data-cert-candidate-pin]').textContent"),nextPin);
      assert.equal(await evaluate("document.querySelector('[data-cert-candidate]').innerText.includes('CN=Issuer fixture')"),true);
      assert.equal(await evaluate('document.documentElement.scrollWidth <= innerWidth'),true);
      await evaluate("document.querySelector('[data-cert-account-password]').value='wrong';document.querySelector('[data-cert-apply]').click()");
      await until(()=>evaluate(`document.querySelector('[data-cert-result]')?.textContent===${JSON.stringify(words.auth)}`),'separate account password');
      const shot=await send('Page.captureScreenshot',{format:'png'});
      await writeFile(path.join(output,'upload-preview-'+lang+'.png'),Buffer.from(shot.data,'base64'));
      await evaluate("document.querySelector('[data-cert-account-password]').value='synthetic-account';document.querySelector('[data-cert-apply]').click()");
      const applied="[data-cert-operation-state=applied]";
      await until(()=>evaluate(`!!document.querySelector('${applied}')`),'verified operation after apply');
      assert.strictEqual(await evaluate('document.querySelectorAll("input[type=password]").length'),0);
      assert.equal(await evaluate("Object.values(sessionStorage).some(v=>v.includes('synthetic-')||v.includes('MDIz'))"),false);
      const done=await send('Page.captureScreenshot',{format:'png'});
      await writeFile(path.join(output,'upload-applied-'+lang+'.png'),Buffer.from(done.data,'base64'));
      assert.equal(await evaluate('window.fixtureApplyFetches'),2); // One rejected account password, one authorized submission.
      if(loseResponse==='during_body'){
        await send('Page.navigate',{url:origin+'/?return-to-operation=1'});
        await until(()=>evaluate("!!document.querySelector('[data-https-certificates-open]')"),'nav after reconnect');
        await evaluate("document.querySelector('[data-https-certificates-open]').click()");
        await until(()=>evaluate(`!!document.querySelector('${applied}')`),'receipt restored after reconnect');
        assert.equal(await evaluate('window.fixtureApplyFetches'),0);
      }
      await evaluate(`[...document.querySelectorAll('${applied} button')].find(e=>e.textContent===${JSON.stringify(words.done)}).click()`);
      assert.equal(writes-beforeWrites,1);assert.ok(lookups>prevLookups);
      requestChecks.push({language,width,responseLost:loseResponse,authorizedFetches:1,authorizedHttpRequests:posts-before,writes:writes-beforeWrites,verified:true,checkedAfterReload:loseResponse==='during_body'});
    }
    assert.equal(receiptIds.size,3);
  }
  assert.deepEqual(exceptions, []);
  const report = {result:'PASS', environment:'Windows Edge, synthetic '+(uploadTrial?'HTTPS':'HTTP')+' API', checks,requestChecks,exceptions};
  await writeFile(path.join(output,'result.json'), JSON.stringify(report,null,2));
  console.log(JSON.stringify(report));
} finally {
  if (socket?.readyState === WebSocket.OPEN) {
    socket.send(JSON.stringify({id:++seq, method:'Browser.close'})); socket.close();
  } else edge.kill();
  server.closeAllConnections(); server.close();
}
