// Documentation capture only: real application DOM + temporary numbered SVG arrows.
// Every guard precedes the driver import (which starts its own headless Edge).
import assert from 'node:assert/strict';
import {readFile,writeFile,mkdir,readdir,stat} from 'node:fs/promises';
import {createHash} from 'node:crypto';
import path from 'node:path';
import {fileURLToPath} from 'node:url';

const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'../..');
const input=process.env.RACKCLICK_TEST_ORIGIN,url=input&&new URL(input),out=process.env.RACKCLICK_TEST_OUTPUT;
const privatePath=value=>typeof value==='string'&&path.isAbsolute(value)&&path.resolve(value).replaceAll('\\','/').toLowerCase().split('/').includes('.local');
if(process.env.RACKCLICK_DOCS_APPROVED!=='1'||!url||!['http:','https:'].includes(url.protocol)||!['127.0.0.1','localhost','[::1]'].includes(url.hostname)||url.port==='55018'||url.pathname!=='/'||url.search||url.hash||url.username||url.password)throw Error('Explicit disposable loopback documentation laboratory approval required; port55018 excluded.');
if(!privatePath(out))throw Error('A new private absolute .local output directory is required.');
if(!process.env.RACKCLICK_TEST_USERNAME||!process.env.RACKCLICK_TEST_PASSWORD)throw Error('Locally supplied synthetic account credentials required.');
const fixturePath=process.env.RACKCLICK_DOCS_FIXTURE_PATH;
if(fixturePath){if(!privatePath(fixturePath))throw Error('Private fixture path required.');process.env.RACKCLICK_FIXTURE=await readFile(fixturePath,'utf8');}
const fixture=JSON.parse(process.env.RACKCLICK_FIXTURE||'null');
if(fixture?.documentationLab!==true)throw Error('Fixture must declare documentationLab:true.');
try{assert.ok((await stat(out)).isDirectory());assert.deepEqual(await readdir(out),[],'capture output must be new or empty');}catch(e){if(e.code!=='ENOENT')throw e;await mkdir(out,{recursive:true});}
const origin=url.origin;process.env.RACKCLICK_TEST_ORIGIN=origin;
const digest=bytes=>createHash('sha256').update(bytes).digest('hex');
const scriptSha256=digest(await readFile(fileURLToPath(import.meta.url)));
const collections=['sites','buildings','rooms','racks','devices','portGroups','ports','connections'];
const normalize=p=>Object.fromEntries(['customerId','revision',...collections].map(k=>[k,collections.includes(k)?[...p[k]].sort((a,b)=>a.id.localeCompare(b.id)):p[k]]));
// Serialized into the browser; this measures rendered content, not a fabricated
// position. Wide headings use their first visible text range, and cable arrows
// land on the actual SVG geometry rather than an empty bounding-box centre.
function readCaptureTarget(selector,checkPoint=false){
 const node=document.querySelector(selector);if(!node)throw Error('Capture target absent');let box=node.getBoundingClientRect(),textRange=false;
 if(node.matches('.ir-rack-title,h1,h2,h3,h4,strong,small')){
  const walker=document.createTreeWalker(node,NodeFilter.SHOW_TEXT);let text;
  while((text=walker.nextNode())){if(!text.textContent.trim())continue;const range=document.createRange();range.selectNodeContents(text);const measured=range.getBoundingClientRect();if(measured.width>0&&measured.height>0){box=measured;textRange=true;break;}}
 }
 let x=box.x+box.width/2,y=box.y+box.height/2;const wire=node.matches('path[data-wire]');
 if(wire&&typeof node.getPointAtLength==='function'){const p=node.getPointAtLength(node.getTotalLength()/2),matrix=node.getScreenCTM();if(!matrix)throw Error('Cable screen transform missing');const screen=new DOMPoint(p.x,p.y).matrixTransform(matrix);x=screen.x;y=screen.y;}
 if(checkPoint&&!wire){const hit=document.elementFromPoint(x,y);if(!hit||!(node===hit||node.contains(hit)||hit.contains(node)))throw Error('A capture target is covered by another control');}
 return {selector,x:box.x,y:box.y,width:box.width,height:box.height,left:box.left,right:box.right,top:box.top,bottom:box.bottom,pointer:{x,y},textRange,occlusionChecked:checkPoint&&!wire};
}
process.chdir(path.join(root,'development/frontend'));
const {runScenario,poll}=await import('../../development/frontend/tests/browser-client-changes-support.mjs');

await runScenario(async({first,browser,checks})=>{
 const records=[],requests=[],downloads=new Map(),consumed=new Set();
 first.ws.addEventListener('message',event=>{const m=JSON.parse(event.data),r=m.params?.request;if(m.method!=='Network.requestWillBeSent')return;const u=new URL(r.url);requests.push({path:u.pathname,method:r.method,requestId:r.headers['Idempotency-Key']||r.headers['idempotency-key']||null});});
 async function get(route){return first.evaluate(`fetch(${JSON.stringify(route)}).then(async r=>{if(!r.ok)throw Error('Read failed '+r.status);return r.json();})`);}
 const ready=await get('/health/ready');assert.equal(ready.status,'ready');assert.equal(ready.schemaVersion,51,'documentation is bound to the reviewed source schema');
 const ownMfa=await get('/api/v1/me/mfa');assert.equal(ownMfa.available,false,'this is a source HTTP demonstration, never native MFA activation');
 const customers=await get('/api/v1/customers');assert.equal(customers.length,50,'documentation requires the complete synthetic Demo50');
 const projects=[];let selected;
 for(const customer of customers.slice(0,8)){
  const project=await get('/api/v1/customers/'+customer.id+'/project');projects.push(project);
  const devices=new Map(project.devices.map(d=>[d.id,d])),ports=new Map(project.ports.map(p=>[p.id,p]));
  const cable=project.connections.find(c=>{const p=ports.get(c.fromPortId),q=ports.get(c.toPortId),a=devices.get(p?.deviceId),b=devices.get(q?.deviceId);return a?.rackId&&a.rackId===b?.rackId&&p.face===q.face;});
  if(cable){const port=ports.get(cable.fromPortId),device=devices.get(port.deviceId);selected={customer,rack:project.racks.find(r=>r.id===device.rackId),project,cable};break;}
 }
 assert.ok(selected,'at least one synthetic populated rack with an existing cable is required');
 const before=normalize(selected.project),cid=selected.customer.id,rid=selected.rack.id;
 const downloadDir=path.join(out,'downloads');await mkdir(downloadDir);
 browser.ws.addEventListener('message',event=>{const m=JSON.parse(event.data),p=m.params;if(m.method==='Browser.downloadWillBegin')downloads.set(p.guid,{guid:p.guid,filename:p.suggestedFilename});if(m.method==='Browser.downloadProgress'&&downloads.has(p.guid))Object.assign(downloads.get(p.guid),p);});
 const {targetInfo}=await first.send('Target.getTargetInfo');await browser.send('Browser.setDownloadBehavior',{behavior:'allow',downloadPath:downloadDir,browserContextId:targetInfo.browserContextId,eventsEnabled:true});
 async function enabled(selector){await first.wait(`!!document.querySelector(${JSON.stringify(selector)})&&!document.querySelector(${JSON.stringify(selector)}).disabled`,'enabled documentation control');}
 async function home(){if(!await first.evaluate(`!!document.querySelector('.rc-settings select')`)){await enabled('.ir-all-clients');await first.click('.ir-all-clients');}await enabled('.rc-settings select');}
 async function locale(lang){await home();await first.field('.rc-settings select',lang);await first.wait(`document.querySelector('.rc-settings select').value===${JSON.stringify(lang)}&&!document.querySelector('.rc-settings select').disabled`,'persisted documentation language');}
 async function customer(){await home();await first.click('[data-customer-id="'+cid+'"]');await first.wait(`!!document.querySelector('.rc-inventory-toolbar')`,'customer inventory');}
 async function rack(){await customer();await enabled('[data-rack-id="'+rid+'"] .rc-rack-open');await first.click('[data-rack-id="'+rid+'"] .rc-rack-open');await first.wait(`!!document.querySelector('#rack-detail-export')`,'physical rack');}
 async function admin(){await enabled('[data-admin-users]');await first.click('[data-admin-users]');await first.wait(`!!document.querySelector('[data-admin-inventory-data]')&&document.querySelector('[data-admin-inventory-data]').getAttribute('aria-busy')==='false'`,'inventory administration');}
 async function capture(name,anchors){
  assert.equal(anchors.length,3);
  // React navigation retains document scroll. Reset the camera before measuring
  // fixed navigation together with page content; do not alter application state.
  await first.evaluate(`(async()=>{window.scrollTo({top:0,left:0,behavior:'instant'});await new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)));})()`);
  await first.send('Emulation.setDeviceMetricsOverride',{width:1600,height:1200,deviceScaleFactor:1,mobile:false});
  const frame=await first.evaluate(`(async()=>{
   if([...document.querySelectorAll('input[type=password]')].some(n=>n.value))throw Error('A password field must never be captured');
   if(document.querySelector('[data-mfa-qr],canvas[data-mfa],img[alt*=QR]'))throw Error('No MFA setup material may be captured');
   const selectors=${JSON.stringify(anchors)},target=${readCaptureTarget.toString()};
   await document.fonts.ready;
   const initial=selectors.map(s=>target(s));
   if(initial.some(r=>r.width===0||r.height===0))throw Error('A capture anchor is hidden');
   const low=Math.min(...initial.map(r=>r.top+scrollY)),high=Math.max(...initial.map(r=>r.bottom+scrollY));
   window.scrollTo({top:Math.max(0,low-90),behavior:'instant'});
   await new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)));
   return {span:high-low,anchors:selectors.map(s=>target(s))};
  })()`);
  if(frame.span>1010){assert.ok(frame.span<1900,'documentation targets must fit a bounded viewport');await first.send('Emulation.setDeviceMetricsOverride',{width:1600,height:Math.ceil(frame.span+190),deviceScaleFactor:1,mobile:false});}
  const geometry=await first.evaluate(`(async()=>{await new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)));const target=${readCaptureTarget.toString()};return {width:innerWidth,height:innerHeight,anchors:${JSON.stringify(anchors)}.map(selector=>{const r=target(selector,true);if(r.top<0||r.bottom>innerHeight||r.left<0||r.right>innerWidth)throw Error('A numbered target is outside the viewport');return r})};})()`);
  const raw=Buffer.from((await first.send('Page.captureScreenshot',{format:'png',captureBeyondViewport:false})).data,'base64');await writeFile(path.join(out,name+'.raw.png'),raw);
  const callouts=await first.evaluate(`(()=>{
   document.querySelector('[data-docs-annotations]')?.remove();const ns='http://www.w3.org/2000/svg',svg=document.createElementNS(ns,'svg'),host=document.createElement('div');host.dataset.docsAnnotations='true';host.setAttribute('popover','manual');host.setAttribute('aria-hidden','true');
   Object.assign(host.style,{position:'fixed',inset:'0',width:'100vw',height:'100vh',margin:'0',padding:'0',border:'0',background:'transparent',overflow:'visible',pointerEvents:'none',zIndex:'2147483647'});
   Object.assign(svg.style,{display:'block',width:'100%',height:'100%',pointerEvents:'none'});svg.setAttribute('viewBox','0 0 '+innerWidth+' '+innerHeight);
   const make=(tag,attrs,text)=>{const n=document.createElementNS(ns,tag);for(const [k,v]of Object.entries(attrs))n.setAttribute(k,String(v));if(text!==undefined)n.textContent=text;return n;};
   const defs=make('defs',{}),marker=make('marker',{id:'docs-pointer-arrow',markerWidth:10,markerHeight:10,refX:8,refY:5,orient:'auto',markerUnits:'strokeWidth'});marker.append(make('path',{d:'M0 0L10 5L0 10Z',fill:'#dc2626'}));defs.append(marker);svg.append(defs);
   const target=${readCaptureTarget.toString()},circles=[],items=[];for(const [i,s]of ${JSON.stringify(anchors)}.entries()){
    const r=target(s,true),tx=r.pointer.x,ty=r.pointer.y;
    const candidates=[[tx+140,ty-70],[tx-140,ty-70],[innerWidth-45,80+i*130],[45,80+i*130],[innerWidth-45,innerHeight-90-i*130]];
    let c=candidates.map(([x,y])=>({x:Math.min(innerWidth-28,Math.max(28,x)),y:Math.min(innerHeight-28,Math.max(28,y))})).find(c=>!(c.x>r.left-24&&c.x<r.right+24&&c.y>r.top-24&&c.y<r.bottom+24)&&circles.every(p=>Math.hypot(p.x-c.x,p.y-c.y)>65));if(!c)throw Error('No clear annotation origin');circles.push(c);
    const line='M'+c.x+' '+c.y+'L'+tx+' '+ty;svg.append(make('path',{d:line,fill:'none',stroke:'#fff','stroke-width':7,'stroke-linecap':'round'}));svg.append(make('path',{d:line,fill:'none',stroke:'#dc2626','stroke-width':3,'marker-end':'url(#docs-pointer-arrow)'}));
    svg.append(make('circle',{cx:c.x,cy:c.y,r:21,fill:'#fff',stroke:'#dc2626','stroke-width':3}));svg.append(make('text',{x:c.x,y:c.y+7,'text-anchor':'middle',fill:'#b91c1c','font-size':22,'font-weight':800,'font-family':'Arial, sans-serif'},String(i+1)));
    items.push({number:i+1,selector:s,target:{x:r.x,y:r.y,width:r.width,height:r.height},pointer:{x:tx,y:ty},origin:c});
   }host.append(svg);document.body.append(host);if(typeof host.showPopover!=='function')throw Error('Native top-layer popover support required for documentary pointers');host.showPopover();if(!host.matches(':popover-open'))throw Error('Documentary pointer layer not open');return items;
  })()`);
  let annotated;try{annotated=Buffer.from((await first.send('Page.captureScreenshot',{format:'png',captureBeyondViewport:false})).data,'base64');await writeFile(path.join(out,name+'.png'),annotated);}finally{await first.evaluate(`document.querySelector('[data-docs-annotations]')?.remove()`);}
  records.push({name:name+'.png',capturedUtc:new Date().toISOString(),rawSha256:digest(raw),annotatedSha256:digest(annotated),viewport:geometry,callouts,annotationTopLayer:true,technique:'Unmodified real application view; temporary manual popover in native top layer containing pointer-events:none SVG numbers/arrows; no image generation or raster editing'});
 }
 async function getBackup(){
  await enabled('[data-inventory-data-backup]');const count=requests.filter(r=>r.method==='POST'&&r.path==='/api/v1/admin/inventory-data/backup').length;await first.click('[data-inventory-data-backup]');
  await first.wait(`!!document.querySelector('[data-inventory-data-download]')&&!document.querySelector('[data-inventory-data-download]').disabled`,'confirmed verified inventory backup');
  const sent=requests.filter(r=>r.method==='POST'&&r.path==='/api/v1/admin/inventory-data/backup');assert.equal(sent.length,count+1,'never retry a backup POST automatically');assert.ok(sent.at(-1).requestId);
  const response=await get('/api/v1/admin/inventory-data/operations/'+sent.at(-1).requestId);const backup=response.operation||response;assert.equal(backup.action,'backup');
  await first.click('[data-inventory-data-download]');const d=await poll(()=>[...downloads.values()].find(x=>x.filename===backup.archive.filename&&x.state==='completed'&&!consumed.has(x.guid)),'actual private backup download',60000);
  const filename=d.filePath||path.join(downloadDir,d.filename);assert.equal(path.resolve(path.dirname(filename)),path.resolve(downloadDir));const bytes=await readFile(filename);assert.equal(bytes.length,backup.archive.byteLength);assert.equal(digest(bytes),backup.archive.sha256);consumed.add(d.guid);
  const native=JSON.parse(bytes.toString('utf8'));assert.equal(native.kind,'RackClickInventoryBackup');assert.equal(native.customers.length,50);return {filename,backup,downloadGuid:d.guid};
 }
 async function previewGlobal(file){
  const panel='[data-p05-global-restore]';await first.evaluate(`(()=>{const n=document.querySelector(${JSON.stringify(panel)});if(!n)throw Error('Global restore absent');if(!n.open)n.querySelector(':scope>summary').click();})()`);
  await enabled('[name=globalRestoreFile]');const d=await first.send('DOM.getDocument'),q=await first.send('DOM.querySelector',{nodeId:d.root.nodeId,selector:'[name=globalRestoreFile]'});assert.ok(q.nodeId);await first.send('DOM.setFileInputFiles',{nodeId:q.nodeId,files:[file]});await enabled('[data-p05-action="global.preview"]');
  await first.click('[data-p05-action="global.preview"]');await first.wait(`!!document.querySelector('[data-global-restore-plan]')&&document.querySelector('[data-p05-global-restore] section').getAttribute('aria-busy')==='false'`,'global preview only');
  assert.equal(await first.evaluate(`document.querySelector('[data-p05-action="global.commit"]').disabled`),true,'no rescue/recognition/literal => commit disabled');
 }
 for(const lang of ['en','de','es']){
  await locale(lang);await capture('01-clients-'+lang,['.ir-all-clients','[data-customer-id="'+cid+'"]','.rc-settings select']);
  await rack();await capture('02-rack-'+lang,['.ir-rack-title','[data-face="rear"]','[data-secondary-tools]']);
  await enabled('[data-add-hardware]');await first.click('[data-add-hardware]');await enabled('dialog[open] [data-hardware-profile]');await first.field('dialog[open] [data-hardware-profile]','FRITZ');await first.wait(`!!document.querySelector('dialog[open] [data-hardware-choice]')`,'real manufacturer search');
  await capture('03-catalogue-'+lang,['dialog[open] [data-hardware-profile]','dialog[open] [data-hardware-choice] strong','dialog[open] [data-hardware-choice] small']);await first.click('dialog[open] footer button[type=button]');await first.wait(`!document.querySelector('dialog[open]')`,'unsaved catalogue dialog closed');
  // Inspect an existing cable only. No connection is created, changed or removed.
  // Rank real visible endpoint pairs; the page-wide toolbar may be many rack
  // units away and is deliberately not an annotation target for this view.
  const cableChoices=[];
  for(const face of ['front','rear']){
   if(await first.evaluate(`!!document.querySelector('[data-face="${face}"]')`))await first.click('[data-face="'+face+'"]');
   const choice=await first.evaluate(`(async()=>{
    await new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)));
    const rect=selector=>{const n=document.querySelector(selector);if(!n)return null;const r=n.getBoundingClientRect();return r.width>0&&r.height>0?r:null;};
    return ${JSON.stringify(selected.project.connections)}.map(c=>{
     const a=rect('[data-vport="'+c.fromPortId+'"]'),b=rect('[data-vport="'+c.toPortId+'"]'),wire=rect('[data-wire="'+c.id+'"]');if(!a||!b||!wire)return null;
     const span=Math.max(a.bottom,b.bottom,wire.bottom)-Math.min(a.top,b.top,wire.top),distance=Math.hypot(a.x+a.width/2-b.x-b.width/2,a.y+a.height/2-b.y-b.height/2);
     return {cable:c,span,distance};
    }).filter(Boolean).sort((a,b)=>a.span-b.span||a.distance-b.distance)[0]||null;
   })()`);if(choice)cableChoices.push({...choice,face});
  }
  const chosen=cableChoices.sort((a,b)=>a.span-b.span||a.distance-b.distance)[0];assert.ok(chosen,'an actual displayed cable and two nearby port UUIDs on one face are required');const cable=chosen.cable;
  await first.click('[data-face="'+chosen.face+'"]');await first.evaluate(`document.querySelector(${JSON.stringify('[data-vport="'+cable.fromPortId+'"]')}).dispatchEvent(new MouseEvent('click',{bubbles:true,cancelable:true}))`);
  await first.wait(`!!document.querySelector(${JSON.stringify('[data-wire="'+cable.id+'"]')})`,'selected real cable SVG');
  await capture('04-ports-'+lang,['[data-vport="'+cable.fromPortId+'"]','[data-vport="'+cable.toPortId+'"]','[data-wire="'+cable.id+'"]']);
  await admin();const source=await getBackup();await capture('05-inventory-backups-'+lang,['[data-admin-inventory-data]>h2','[data-inventory-data-backup]','[data-inventory-data-download]']);
  await previewGlobal(source.filename);await capture('06-global-preview-'+lang,['[data-global-restore-impact]>summary','[data-p05-action="global.rescue"]','[data-p05-action="global.commit"]']);
  await enabled('[data-p05-action="global.close"]');await first.click('[data-p05-action="global.close"]');await first.wait(`!document.querySelector('[data-global-restore-plan]')`,'confirmed plan closed locally without applying');
  assert.deepEqual(normalize(await get('/api/v1/customers/'+cid+'/project')),before);assert.equal((await get('/api/v1/customers')).length,50);
  checks.push('Documentation '+lang+': six real annotated screens; existing ports inspected, backup verified/downloaded, same-dataset global preview closed without commit; inventory unchanged.');
 }
 assert.equal(requests.filter(r=>r.method==='POST'&&/\/replacement\/plans\/[^/]+\/commit$/.test(r.path)).length,0,'no global restoration is executed for documentation');
 assert.equal(requests.filter(r=>r.method==='POST'&&/\/customers\/[^/]+\/commands$/.test(r.path)).length,0,'no inventory edits for screenshots');
 const result={result:'PASS',schema:51,customers:50,scriptSha256,screenCount:records.length,selectedCustomerId:cid,selectedRackId:rid,records,requests:requests.filter(r=>r.path.startsWith('/api/v1/admin/inventory-data')),inventoryUnchanged:true,mfaAvailable:false,originMode:'disposable HTTP loopback source-demo50 laboratory',nativeWindowsInstallClaimed:false,dAccessed:false,vmAccessed:false,limits:['Captures are source-demo51 with intentionally disabled MFA; not Online20/schema48 screenshots.','Only temporary documentation overlays are added to the DOM, then removed; actual controls and values are not fabricated.','Backups and global plans create their own audit/operation records; no inventory commit or customer edit is sent.']};
 await writeFile(path.join(out,'screenshots-metadata.json'),JSON.stringify(result,null,2)+'\n');
});
