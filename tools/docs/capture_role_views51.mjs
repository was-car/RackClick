// Real documentation role views. Guards precede the Edge driver import.
import assert from 'node:assert/strict';
import {readFile,writeFile,mkdir,readdir,stat} from 'node:fs/promises';
import {createHash} from 'node:crypto';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'../..');
const input=process.env.RACKCLICK_TEST_ORIGIN,url=input&&new URL(input),out=process.env.RACKCLICK_TEST_OUTPUT;
const privatePath=v=>typeof v==='string'&&path.isAbsolute(v)&&path.resolve(v).replaceAll('\\','/').toLowerCase().split('/').includes('.local');
if(process.env.RACKCLICK_DOCS_APPROVED!=='1'||!url||url.protocol!=='http:'||url.hostname!=='127.0.0.1'||url.port==='55018'||url.pathname!=='/'||url.search||url.hash||url.username||url.password)throw Error('Fresh explicitly approved HTTP loopback documentation lab required; port55018 excluded');
if(!privatePath(out)||!privatePath(process.env.RACKCLICK_DOCS_FIXTURE_PATH))throw Error('Private absolute .local paths required');
if(!process.env.RACKCLICK_TEST_USERNAME||!process.env.RACKCLICK_TEST_PASSWORD)throw Error('Synthetic local credentials required');
const fixture=JSON.parse(await readFile(process.env.RACKCLICK_DOCS_FIXTURE_PATH,'utf8'));
if(fixture.documentationLab!==true||fixture.roleViews!==true||fixture.origin!==url.origin||fixture.technician!=='docs-technician'||fixture.client!=='docs-client'||!/^([a-f0-9]{8}-){1}[a-f0-9-]{27}$/.test(fixture.customer)||!/^([a-f0-9]{8}-){1}[a-f0-9-]{27}$/.test(fixture.rack))throw Error('Role fixture contract invalid');
try{assert.ok((await stat(out)).isDirectory());assert.deepEqual(await readdir(out),[]);}catch(e){if(e.code!=='ENOENT')throw e;await mkdir(out,{recursive:true});}
process.env.RACKCLICK_FIXTURE=JSON.stringify(fixture);process.env.RACKCLICK_TEST_ORIGIN=url.origin;
const digest=b=>createHash('sha256').update(b).digest('hex'),scriptSha256=digest(await readFile(fileURLToPath(import.meta.url)));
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
const {runScenario}=await import('../../development/frontend/tests/browser-client-changes-support.mjs');
await runScenario(async({first,session,checks})=>{
 const records=[],requests=[];
 const listen=tab=>tab.ws.addEventListener('message',event=>{const m=JSON.parse(event.data),r=m.params?.request;if(m.method==='Network.requestWillBeSent'&&r){const u=new URL(r.url);requests.push({path:u.pathname,method:r.method});}});
 listen(first);
 const get=(tab,route)=>tab.evaluate(`fetch(${JSON.stringify(route)}).then(async r=>{if(!r.ok)throw Error('Read failed '+r.status);return r.json();})`);
 assert.equal((await get(first,'/health/ready')).schemaVersion,51);assert.equal((await get(first,'/api/v1/me/mfa')).available,false);
 const all=await get(first,'/api/v1/customers');assert.equal(all.length,50);assert.ok(all.some(c=>c.id===fixture.customer));
 const snapshots=[];for(const c of all)snapshots.push(await get(first,'/api/v1/customers/'+c.id+'/project'));
 const canonical=x=>JSON.stringify(x,(_k,v)=>Array.isArray(v)&&v.every(r=>r&&typeof r==='object'&&typeof r.id==='string')?[...v].sort((a,b)=>a.id.localeCompare(b.id)):v);
 const baseline=digest(Buffer.from(canonical(snapshots)));
 const tech=await session(fixture.technician),client=await session(fixture.client);listen(tech);listen(client);
 for(const [role,tab] of [['technician',tech],['client',client]]){const cs=await get(tab,'/api/v1/customers');assert.deepEqual(cs.map(c=>c.id),[fixture.customer]);assert.equal(await tab.evaluate(`!!document.querySelector('[data-admin-users]')`),false);checks.push({role,oneScopedCustomer:true,adminNavigationAbsent:true});}
 const enabled=async(tab,s)=>tab.wait(`!!document.querySelector(${JSON.stringify(s)})&&!document.querySelector(${JSON.stringify(s)}).disabled`,'enabled real control');
 const home=async tab=>{if(!await tab.evaluate(`!!document.querySelector('.rc-settings select')`)){await enabled(tab,'.ir-all-clients');await tab.click('.ir-all-clients');}await enabled(tab,'.rc-settings select');};
 const locale=async(tab,lang)=>{await home(tab);await tab.field('.rc-settings select',lang);await tab.wait(`document.querySelector('.rc-settings select').value===${JSON.stringify(lang)}&&!document.querySelector('.rc-settings select').disabled`,'saved role language');};
 const openRack=async tab=>{await tab.click('[data-customer-id="'+fixture.customer+'"]');await tab.wait(`!!document.querySelector('.rc-inventory-toolbar')`,'customer inventory');await enabled(tab,'[data-rack-id="'+fixture.rack+'"] .rc-rack-open');await tab.click('[data-rack-id="'+fixture.rack+'"] .rc-rack-open');await tab.wait(`!!document.querySelector('#rack-detail-export [data-hardware-edit]')`,'mounted equipment');};
 async function capture(tab,name,anchors,focus){
  assert.equal(anchors.length,3);await tab.send('Emulation.setDeviceMetricsOverride',{width:1600,height:1200,deviceScaleFactor:1,mobile:false});
  const geometry=await tab.evaluate(`(async()=>{
   if([...document.querySelectorAll('input[type=password]')].some(n=>n.value))throw Error('Nonempty password field is forbidden in documentation');
   if(document.querySelector('[data-mfa-qr],canvas[data-mfa],img[alt*=QR],input[name=otp]'))throw Error('MFA material is forbidden');
   await document.fonts.ready;const f=document.querySelector(${JSON.stringify(focus)});if(!f)throw Error('Camera focus absent');window.scrollTo({top:Math.max(0,f.getBoundingClientRect().top+scrollY-80),left:0,behavior:'instant'});await new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)));
   const target=${readCaptureTarget.toString()};return {width:innerWidth,height:innerHeight,anchors:${JSON.stringify(anchors)}.map(s=>{const r=target(s,true);if(r.width<=0||r.height<=0||r.top<0||r.bottom>innerHeight||r.left<0||r.right>innerWidth)throw Error('Role callout target outside actual viewport');return r})};})()`);
  const raw=Buffer.from((await tab.send('Page.captureScreenshot',{format:'png',captureBeyondViewport:false})).data,'base64');await writeFile(path.join(out,name+'.raw.png'),raw);
  const callouts=await tab.evaluate(`(()=>{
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
  let annotated;try{annotated=Buffer.from((await tab.send('Page.captureScreenshot',{format:'png',captureBeyondViewport:false})).data,'base64');await writeFile(path.join(out,name+'.png'),annotated);}finally{await tab.evaluate(`document.querySelector('[data-docs-annotations]')?.remove()`);}
  records.push({name:name+'.png',capturedUtc:new Date().toISOString(),rawSha256:digest(raw),annotatedSha256:digest(annotated),viewport:geometry,callouts,annotationTopLayer:true,technique:'Unmodified real application view; temporary manual popover in native top layer containing pointer-events:none SVG numbers/arrows; no image generation or raster editing'});
 }

 for(const lang of ['en','de','es']){
  await locale(first,lang);await enabled(first,'[data-admin-users]');await first.click('[data-admin-users]');await enabled(first,'[data-admin-section-link="account-create"]');await first.click('[data-admin-section-link="account-create"]');await enabled(first,'#rc-admin-account-create input[name=newUsername]');
  assert.equal(await first.evaluate(`document.querySelector('[name=newUsername]').value`),'');assert.equal(await first.evaluate(`document.querySelector('[name=newPassword]').value`),'');
  await capture(first,'01-admin-create-'+lang,['[data-admin-section-link="account-create"]','#rc-admin-account-create input[name=newUsername]','#rc-admin-account-create button[type=submit]'],'#rc-admin-account-create h2');
  for(const [role,tab,number] of [['technician',tech,'02'],['client',client,'03']]){
   await locale(tab,lang);await openRack(tab);const selector='#rack-detail-export [data-hardware-edit]';
   const disabled=await tab.evaluate(`document.querySelector(${JSON.stringify(selector)}).disabled`);assert.equal(disabled,role==='client');
   checks.push({role,lang,editControlDisabled:disabled,adminNavigationAbsent:!await tab.evaluate(`!!document.querySelector('[data-admin-users]')`)});
   await capture(tab,number+'-'+role+'-rack-'+lang,['.ir-rack-title','[data-face="rear"]',selector],'.ir-rack-title');
  }
 }
 const final=[];for(const c of all)final.push(await get(first,'/api/v1/customers/'+c.id+'/project'));const after=digest(Buffer.from(canonical(final)));assert.equal(after,baseline,'all 50 inventory projects must remain exact');
 const forbidden=requests.filter(r=>r.method==='POST'&&(r.path.endsWith('/commands')||r.path.includes('/inventory-data/')||r.path.includes('/inventory-global-restore')||r.path==='/api/v1/admin/users'));assert.deepEqual(forbidden,[],'camera does not create users or change inventory');
 assert.equal(records.length,9);const receipt={schemaVersion:1,kind:'RackClickDocumentationRoleViews',origin:url.origin,edition:'source51',mfaEnabled:false,synthetic:true,installed:false,roleSetup:'Isolated SQL fixture only; not a user-creation GUI test',scriptSha256,allInventoryBeforeSha256:baseline,allInventoryAfterSha256:after,allInventoryExact:true,forbiddenPostCount:0,records,checks};await writeFile(path.join(out,'role-capture-metadata.json'),JSON.stringify(receipt,null,2)+'\n');checks.push('9 actual role views; all 50 inventory projects unchanged; passwords empty in all captures');
});
