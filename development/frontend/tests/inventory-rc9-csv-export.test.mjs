import test from 'node:test';
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {readFile} from 'node:fs/promises';
import {RackClickApi} from '../src/api.ts';
let loaded;
try { loaded=await import('../src/inventory-rc9-csv-export.ts'); }
catch(error) { if(error.code!=='ERR_MODULE_NOT_FOUND')throw error; }
const subject=()=>{assert.ok(loaded,'P05 integrated CSV export implementation is missing');return loaded;};
const id=n=>'10000000-0000-4000-8000-'+String(n).padStart(12,'0');
const actor=id(1),house=id(2),customer=id(3),other=id(4),origin='https://rackclick.test';
const context={origin,houseId:house,actorId:actor};
const session=()=>({user:{id:actor,houseId:house,userName:'synthetic'},csrf:'synthetic',permissions:{systemhausCapabilities:[],customers:[{customerId:customer,capabilities:['inventory.read','reports.export']},{customerId:other,capabilities:['inventory.read','reports.export']}]}});
const apiFor=()=>Object.assign(new RackClickApi(),{actorId:actor,csrf:'synthetic'});
const input=(scope='customer',language='en')=>({scope,language,customers:[{customerId:customer,revision:7}]});
const headers='"Rack","From Device","From Port#","From Type","To Device","To Port#","To Type","Cable/Note","Cross-Rack","Patch Status","Created"\r\n';
const row='"Räck Ω <img>","Switch","1","RJ45","Panel","2","RJ45","literal ""quoted""","","Planned","2026-12-01T10:00:00Z"\r\n';
const hash=bytes=>createHash('sha256').update(bytes).digest('hex');
async function setup(scope='customer',language='en') {
 const a=subject(),api=apiFor(),identity=session();
 return {a,api,identity,operation:await a.prepareInventoryRc9CsvExport(api,identity,input(scope,language))};
}
function artifact(operation,csv='\ufeff'+headers+row,rowCount=1) {
 const bytes=Buffer.from(csv,'utf8'),body=JSON.parse(operation.body);
 return {kind:'inventoryRc9CsvExport',requestId:operation.requestId,operationId:id(8),intentSha256:operation.intentSha256,scope:body.scope,language:body.language,customers:body.customers,
  report:{format:'rc9-integrated-connections-v1',filename:'rackclick-connections-'+operation.requestId+'.csv',contentType:'text/csv; charset=utf-8',encoding:'utf-8-bom',csvValueEncoding:'spreadsheet-safe-apostrophe-v1',rowCount,byteLength:bytes.length,sha256:hash(bytes),contentBase64:bytes.toString('base64')}};
}

test('CSV export needs both customer capabilities and filters explicit listed customers without global administration',()=>{
 const a=subject(),api=apiFor(),identity=session(),resources=[{id:other,name:'literal Ω',revision:9},{id:customer,name:'first',revision:7},{id:id(90),name:'inaccessible',revision:2}];
 assert.equal(a.inventoryRc9CsvExportAllowed(api,identity,customer),true);
 assert.deepEqual(a.authorizedInventoryRc9CsvCustomers(api,identity,resources),[resources[1],resources[0]]);
 identity.permissions.customers[1].capabilities=['reports.export'];
 assert.deepEqual(a.authorizedInventoryRc9CsvCustomers(api,identity,resources),[resources[1]]);
 identity.permissions.systemhausCapabilities=['systemhaus.manage','security.manage','reports.export','inventory.read'];
 assert.equal(a.inventoryRc9CsvExportAllowed(api,identity,other),false);
 api.actorId=id(90);assert.equal(a.inventoryRc9CsvExportAllowed(api,identity,customer),false);
});

test('CSV intent sorts UUIDs, retains every selected revision and hashes the canonical actor and house binding',async()=>{
 const a=subject(),api=apiFor(),identity=session(),operation=await a.prepareInventoryRc9CsvExport(api,identity,{scope:'customers',language:'de',customers:[{customerId:other,revision:9},{customerId:customer,revision:7}]});
 assert.deepEqual(JSON.parse(operation.body),{formatVersion:1,scope:'customers',language:'de',customers:[{customerId:customer,revision:7},{customerId:other,revision:9}]});
 const canonical='{"action":"reports.rc9Csv.export","actorId":"10000000-0000-4000-8000-000000000001","houseId":"10000000-0000-4000-8000-000000000002","intent":{"customers":[{"customerId":"10000000-0000-4000-8000-000000000003","revision":7},{"customerId":"10000000-0000-4000-8000-000000000004","revision":9}],"formatVersion":1,"language":"de","scope":"customers"},"version":1}';
 assert.equal(operation.intentSha256,hash(canonical));assert.ok(Object.isFrozen(operation));assert.match(operation.requestId,/^[a-f0-9-]{36}$/);
});

test('CSV preparation rejects duplicate, stale, unauthorized, malformed and oversized target manifests before sending',async()=>{
 const a=subject(),api=apiFor(),identity=session();let requests=0;api.request=async()=>requests++;
 for(const change of [{scope:'all'},{language:'fr'},{customers:[]},{customers:[{customerId:customer,revision:0}]},{customers:[{customerId:customer,revision:Number.MAX_SAFE_INTEGER+1}]},{scope:'customer',customers:[{customerId:customer,revision:7},{customerId:other,revision:9}]},{scope:'customers',customers:[{customerId:customer,revision:7},{customerId:customer,revision:7}]},{customers:[{customerId:id(90),revision:1}]},{customers:[{customerId:customer,revision:7,name:'not an opaque target'}]},{scope:'customers',customers:Array.from({length:501},(_,n)=>({customerId:id(n+100),revision:1}))}]) {
  await assert.rejects(a.prepareInventoryRc9CsvExport(api,identity,{...input(),...change}));
 }
 assert.equal(requests,0);
});

test('CSV customer artifact validates exact BOM bytes, quoting and receipt references without rebuilding names',async()=>{
 const {a,operation}=await setup(),value=artifact(operation),valid=await a.validateInventoryRc9CsvExport(value,operation);
 assert.deepEqual(Buffer.from(valid.bytes),Buffer.from(value.report.contentBase64,'base64'));assert.deepEqual(valid.result,value);
 assert.equal(new TextDecoder().decode(valid.bytes).includes('Räck Ω <img>'),true);
});

test('CSV union has only its localized Client heading in addition to the eleven integrated columns',async()=>{
 const a=subject(),api=apiFor(),identity=session();
 for(const [language,label] of [['en','Client'],['de','Kunde'],['es','Cliente']]) {
  const operation=await a.prepareInventoryRc9CsvExport(api,identity,input('customers',language));
  const value=artifact(operation,'\ufeff"'+label+'",'+headers+'"Literal Kunde Ω",'+row);
  assert.equal((await a.validateInventoryRc9CsvExport(value,operation)).result.report.rowCount,1);
  await assert.rejects(a.validateInventoryRc9CsvExport(artifact(operation,'\ufeff"Client wrong",'+headers+'"Literal Kunde Ω",'+row),operation),e=>e.code==='response_invalid');
 }
});

test('CSV receipt rejects mismatched manifest, intent, request, format, encoding, base64, size and digest',async()=>{
 const {a,operation}=await setup(),value=artifact(operation);
 for(const mutate of [v=>v.requestId=id(90),v=>v.operationId='bad',v=>v.intentSha256='0'.repeat(64),v=>v.scope='customers',v=>v.language='de',v=>v.customers[0].revision++,v=>v.customers.push({customerId:other,revision:9}),v=>v.report.format='native',v=>v.report.filename='../file.csv',v=>v.report.encoding='utf-8',v=>v.report.csvValueEncoding='none',v=>v.report.contentType='text/html',v=>v.report.rowCount++,v=>v.report.rowCount=10001,v=>v.report.byteLength++,v=>v.report.byteLength=4194305,v=>v.report.sha256='0'.repeat(64),v=>v.report.contentBase64='AB==',v=>v.report.extra='secret',v=>v.extra='secret']) {
  const bad=structuredClone(value);mutate(bad);await assert.rejects(a.validateInventoryRc9CsvExport(bad,operation),e=>e.code==='response_invalid'&&e.uncertain);
 }
});

test('CSV parser rejects malformed rows and unprotected spreadsheet formulas even when digest is valid',async()=>{
 const {a,operation}=await setup();
 for(const csv of [headers+row,'\ufeff'+headers.replace('From Port#','Port')+row,'\ufeff'+headers+row.replace('"Switch"','Switch'),'\ufeff'+headers+row.replace('"Panel",',''),'\ufeff'+headers+row.replace('"literal ""quoted"""','"=HYPERLINK(1)"'),'\ufeff'+headers+row.replace('"literal ""quoted"""','"\tbad"'),'\ufeff'+headers+row.replace('"literal ""quoted"""','"\'ambiguous"'),'\ufeff'+headers+row.slice(0,-2),'\ufeff'+headers.replaceAll('\r\n','\n')+row,'\ufeff'+headers+row+'\r\n']) {
  await assert.rejects(a.validateInventoryRc9CsvExport(artifact(operation,csv),operation),e=>e.code==='response_invalid');
 }
 const bytes=Buffer.from([239,187,191,0xc3,0x28]),bad=artifact(operation);Object.assign(bad.report,{byteLength:bytes.length,sha256:hash(bytes),contentBase64:bytes.toString('base64')});await assert.rejects(a.validateInventoryRc9CsvExport(bad,operation));
});

test('CSV accepts reversible protected formulas, literal apostrophes, multiline notes and zero-row reports',async()=>{
 const {a,operation}=await setup();
 for(const note of ["'=SUM(1)","''literal","'\tvalue",'line one\r\nline two']) {
  const csv='\ufeff'+headers+row.replace('literal ""quoted""',note);assert.equal((await a.validateInventoryRc9CsvExport(artifact(operation,csv),operation)).result.report.rowCount,1);
 }
 assert.equal((await a.validateInventoryRc9CsvExport(artifact(operation,'\ufeff'+headers,0),operation)).result.report.rowCount,0);
});

test('CSV sends exact body, actor, CSRF and idempotency key with no scalar IfMatch',async()=>{
 const {a,api,operation}=await setup(),value=artifact(operation),calls=[];
 api.request=async(path,init={})=>{calls.push({path,init});return {data:value};};
 await a.sendInventoryRc9CsvExport(api,operation);assert.equal(calls.length,1);assert.equal(calls[0].path,'/exports/rc9-connections-csv');assert.equal(calls[0].init.method,'POST');assert.equal(calls[0].init.body,operation.body);
 assert.deepEqual(calls[0].init.headers,{'Content-Type':'application/json','X-RackClick-CSRF':'synthetic','X-RackClick-Actor':actor,'Idempotency-Key':operation.requestId});
});

test('CSV uncertain response recovery only GETs the exact hash-bound receipt and never posts or retries',async()=>{
 const {a,api,operation}=await setup(),calls=[];api.request=async(path,init={})=>{calls.push({path,init});if(init.method==='POST')throw Object.assign(Error('lost'),{uncertain:true});return {data:{state:'notRecorded',requestId:operation.requestId,intentSha256:operation.intentSha256,operation:null}};};
 await assert.rejects(a.sendInventoryRc9CsvExport(api,operation),/lost/);assert.equal((await a.recoverInventoryRc9CsvExport(api,operation)).state,'notRecorded');assert.equal(calls.length,2);assert.equal(calls[1].init.method,undefined);assert.equal(calls[1].path,'/exports/rc9-connections-csv/operations/'+operation.requestId+'?intentSha256='+operation.intentSha256);
 api.request=async()=>({data:{state:'committed',requestId:operation.requestId,intentSha256:operation.intentSha256,operation:artifact(operation)}});assert.equal((await a.recoverInventoryRc9CsvExport(api,operation)).operation.result.requestId,operation.requestId);
 for(const bad of [{state:'cancelled',requestId:operation.requestId,intentSha256:operation.intentSha256,operation:artifact(operation)},{state:'notRecorded',requestId:operation.requestId,intentSha256:'0'.repeat(64),operation:null}]) {api.request=async()=>({data:bad});await assert.rejects(a.recoverInventoryRc9CsvExport(api,operation));}
});

test('CSV cancel carries the original body and key and accepts committed race or persisted cancelled fence',async()=>{
 const {a,api,operation}=await setup();let sent;api.request=async(path,init)=>{sent={path,init};return {data:{state:'cancelled',requestId:operation.requestId,intentSha256:operation.intentSha256,operation:null}};};
 assert.equal((await a.cancelInventoryRc9CsvExport(api,operation)).state,'cancelled');assert.equal(sent.path,'/exports/rc9-connections-csv/operations/'+operation.requestId+'/cancel?intentSha256='+operation.intentSha256);assert.equal(sent.init.method,'POST');assert.equal(sent.init.body,operation.body);assert.equal(sent.init.headers['Idempotency-Key'],operation.requestId);
 api.request=async()=>({data:{state:'committed',requestId:operation.requestId,intentSha256:operation.intentSha256,operation:artifact(operation)}});assert.equal((await a.cancelInventoryRc9CsvExport(api,operation)).operation.result.requestId,operation.requestId);
});

test('CSV fences same-actor CSRF replacement and scope disposal after network and digest awaits',async()=>{
 for(const kind of ['actor','csrf','scope']) {
  const {a,api,operation}=await setup();let live=true;api.request=async()=>{if(kind==='actor')api.actorId=other;if(kind==='csrf')api.csrf='rotated';if(kind==='scope')live=false;return {data:artifact(operation)};};
  await assert.rejects(a.sendInventoryRc9CsvExport(api,operation,undefined,()=>live),e=>e.code==='actor_changed');
 }
 const {a,api,operation}=await setup(),original=crypto.subtle.digest.bind(crypto.subtle);api.request=async()=>({data:artifact(operation)});
 crypto.subtle.digest=async(...args)=>{const digest=await original(...args);api.csrf='rotated';return digest;};
 try {await assert.rejects(a.sendInventoryRc9CsvExport(api,operation),e=>e.code==='actor_changed');} finally {crypto.subtle.digest=original;}
});

test('CSV reference is closed and opaque, reconstructed intent remains exact and hostile extras fail',async()=>{
 const {a,operation}=await setup(),ref=a.inventoryRc9CsvExportReference(context,operation);
 assert.equal(a.validInventoryRc9CsvExportReference(ref),true);assert.deepEqual(Object.keys(ref).sort(),['origin','houseId','actorId','scope','language','customers','requestId','intentSha256'].sort());
 assert.deepEqual(a.inventoryRc9CsvExportOperation(ref),operation);
 for(const name of ['body','csrf','contentBase64','name','password','bytes','report'])assert.equal(a.validInventoryRc9CsvExportReference({...ref,[name]:'private'}),false);
 assert.throws(()=>a.inventoryRc9CsvExportReference({...context,actorId:other},operation));
});

test('CSV durable execution blocks POST on storage failure or authority replacement and never retries a lost send',async()=>{
 const {a,api,operation}=await setup(),ref=a.inventoryRc9CsvExportReference(context,operation),events=[];
 await assert.rejects(a.executeInventoryRc9CsvExport(api,ref,{write:async()=>{events.push('write');throw Error('disk');},send:async()=>events.push('POST')}),/disk/);assert.deepEqual(events,['write']);events.length=0;
 await assert.rejects(a.executeInventoryRc9CsvExport(api,ref,{write:async()=>{events.push('write');api.csrf='rotated';},send:async()=>events.push('POST')}),e=>e.code==='actor_changed');assert.deepEqual(events,['write']);events.length=0;
 await assert.rejects(a.executeInventoryRc9CsvExport(api,ref,{write:async()=>events.push('write'),pending:()=>events.push('pending'),send:async()=>{events.push('POST');throw Error('lost');}}),/lost/);assert.deepEqual(events,['write','pending','POST']);
});

// Transaction completion is controlled here; browser integration tests cover native IndexedDB.
function storage(){const records=new Map();let fresh=true;const db={close(){},createObjectStore(){},transaction(){let aborted=false;const tx={abort(){aborted=true;queueMicrotask(()=>tx.onabort?.());},objectStore(){return {get(key){const q={};queueMicrotask(()=>{q.result=records.get(key);q.onsuccess?.();queueMicrotask(()=>{if(!aborted)tx.oncomplete?.();});});return q;},put(row){records.set(row.key,structuredClone(row));},delete(key){records.delete(key);}};}};return tx;}};return {records,open(){const q={result:db};queueMicrotask(()=>{if(fresh){fresh=false;q.onupgradeneeded?.();}q.onsuccess?.();});return q;}};}
test('CSV journal isolates house actor origin, compares exact pending operation and preserves corrupt entries',async()=>{
 const {a,operation}=await setup(),ref=a.inventoryRc9CsvExportReference(context,operation),prior=globalThis.indexedDB,s=storage();globalThis.indexedDB=s;
 try {
  await a.inventoryRc9CsvExportJournal('write',context,ref);assert.deepEqual(await a.inventoryRc9CsvExportJournal('read',context),ref);
  for(const changed of [{actorId:other},{houseId:other},{origin:'https://other.test'}])assert.equal(await a.inventoryRc9CsvExportJournal('read',{...context,...changed}),null);
  await assert.rejects(a.inventoryRc9CsvExportJournal('write',context,{...ref,requestId:id(90)}));await assert.rejects(a.inventoryRc9CsvExportJournal('remove',context,{...ref,requestId:id(90)}));
  [...s.records.values()][0].reference.contentBase64='private';await assert.rejects(a.inventoryRc9CsvExportJournal('read',context));assert.equal([...s.records.values()][0].reference.contentBase64,'private');
 } finally {if(prior===undefined)delete globalThis.indexedDB;else globalThis.indexedDB=prior;}
});

test('CSV download refuses revoked capability on any historical target without creating a Blob URL',async()=>{
 const {a,api,identity}=await setup(),operation=await a.prepareInventoryRc9CsvExport(api,identity,{scope:'customers',language:'en',customers:[{customerId:customer,revision:7},{customerId:other,revision:9}]}),value=artifact(operation,'\ufeff"Client",'+headers+'"Literal",'+row),valid=await a.validateInventoryRc9CsvExport(value,operation),old=URL.createObjectURL;let urls=0;URL.createObjectURL=()=>{urls++;return 'blob:synthetic';};
 identity.permissions.customers[1].capabilities=['inventory.read'];try {assert.throws(()=>a.downloadInventoryRc9CsvExport(valid,api,identity),e=>e.code==='forbidden');assert.equal(urls,0);}finally {URL.createObjectURL=old;}
});

test('CSV validated bytes cannot be downloaded by a different actor or house even with the same customer capabilities',async()=>{
 const {a,api,identity,operation}=await setup(),valid=await a.validateInventoryRc9CsvExport(artifact(operation),operation),old=URL.createObjectURL;let urls=0;URL.createObjectURL=()=>{urls++;return 'blob:synthetic';};
 try {for(const change of [{id:other},{houseId:other}]){const next=structuredClone(identity);Object.assign(next.user,change);api.actorId=next.user.id;assert.throws(()=>a.downloadInventoryRc9CsvExport(valid,api,next),e=>e.code==='forbidden');}assert.equal(urls,0);}finally{URL.createObjectURL=old;}
});

// Execute the actual hook, replacing only React slots and durable/network boundaries.
async function hookHarness(reference,recovery,overrides={}) {
 const a=subject();let source='';try{source=await readFile(new URL('../src/InventoryRc9CsvExport.jsx',import.meta.url),'utf8');}catch(e){if(e.code!=='ENOENT')throw e;}
 assert.ok(source,'P05 integrated CSV panel implementation is missing');
 const start=source.indexOf('export function useInventoryRc9CsvExport('),end=source.indexOf('export function InventoryRc9CsvExport(');assert.ok(start>=0&&end>start,'CSV lifecycle hook missing');
 const body=source.slice(start,end).replace('export function','function'),slots=[],effects=[],events=[];let cursor=0;
 const useState=initial=>{const i=cursor++;if(!(i in slots))slots[i]=typeof initial==='function'?initial():initial;return [slots[i],v=>{slots[i]=typeof v==='function'?v(slots[i]):v;}];};
 const useRef=initial=>{const i=cursor++;return slots[i]??={current:initial};};
 const useLayoutEffect=(fn,deps)=>{const i=cursor++,old=slots[i];if(!old||deps.some((d,j)=>d!==old.deps[j]))effects.push(()=>{old?.cleanup?.();slots[i]={deps,cleanup:fn()};});};
 const env={...a,useState,useRef,useEffect:useLayoutEffect,useLayoutEffect,ApiError:(await import('../src/api.ts')).ApiError,window:{location:{origin},addEventListener(){},removeEventListener(){}},inventoryRc9CsvExportJournal:async(action)=>{events.push(action);return action==='read'?reference:null;},recoverInventoryRc9CsvExport:async()=>{events.push('GET');if(recovery instanceof Error)throw recovery;return recovery;},sendInventoryRc9CsvExport:async()=>{events.push('POST');throw Error('unexpected POST');},...overrides};
 const hook=new Function('env','const {'+Object.keys(env).join(',')+'}=env;'+body+';return useInventoryRc9CsvExport;')(env),api=apiFor(),identity=session();let props={api,session:identity,project:{customerId:customer,revision:7},lang:'en'};
 const render=(next=props)=>{props=next;cursor=0;const value=hook(props);while(effects.length)effects.shift()();return value;};
 render();for(let i=0;i<24;i++)await Promise.resolve();return {render,events,api,identity,props};
}
test('CSV panel reload queries a durable pending reference once and keeps notRecorded without automatic POST',async()=>{
 const {a,operation}=await setup(),ref=a.inventoryRc9CsvExportReference(context,operation),h=await hookHarness(ref,{state:'notRecorded',operation:null});
 assert.deepEqual(h.events,['read','GET']);assert.equal(h.render().state.pending.requestId,ref.requestId);assert.equal(h.render().state.status,'unknown');assert.equal(h.render().state.expanded,true);
});
test('CSV panel keeps a forbidden pending reference visible and clears it only after a definite cancellation',async()=>{
 const {a,operation}=await setup(),ref=a.inventoryRc9CsvExportReference(context,operation),forbidden=Object.assign(Error('forbidden'),{status:403,code:'forbidden'}),h=await hookHarness(ref,forbidden,{cancelInventoryRc9CsvExport:async()=>({state:'cancelled',operation:null})});
 assert.equal(h.render().state.pending.requestId,ref.requestId);assert.deepEqual(h.events,['read','GET']);
 await h.render().query(true,true);assert.equal(h.render().state.pending,null);assert.equal(h.render().state.status,'cancelled');assert.deepEqual(h.events,['read','GET','remove']);
});
test('CSV spreadsheet protection follows Unicode White_Space instead of JavaScript BOM whitespace',async()=>{
 const {a,operation}=await setup();
 for(const note of ["'\u0085=SUM(1)",'\ufeff=literal'])assert.equal((await a.validateInventoryRc9CsvExport(artifact(operation,'\ufeff'+headers+row.replace('literal ""quoted""',note)),operation)).result.report.rowCount,1);
 await assert.rejects(a.validateInventoryRc9CsvExport(artifact(operation,'\ufeff'+headers+row.replace('literal ""quoted""','\u0085=SUM(1)')),operation),e=>e.code==='response_invalid');
});
test('CSV panel exposes a reference durably saved during a revision change without sending it',async()=>{
 let h,saved=null;h=await hookHarness(null,null,{inventoryRc9CsvExportJournal:async(action,ctx,ref)=>{if(action==='read')return null;if(action==='write'){saved=ref;h.render({...h.props,project:{customerId:customer,revision:8}});}},sendInventoryRc9CsvExport:async()=>{throw Error('must not POST');}});
 h.render().acknowledge(true);await h.render().generate();assert.ok(saved);assert.equal(h.render().state.pending?.requestId,saved.requestId);assert.equal(h.render().state.error.code,'actor_changed');
});
test('CSV authorization and scope disposal during journal loading cannot trigger recovery',async()=>{
 const {a,operation}=await setup(),ref=a.inventoryRc9CsvExportReference(context,operation);let resolve;const gate=new Promise(r=>resolve=r),h=await hookHarness(null,null,{inventoryRc9CsvExportJournal:async()=>gate});
 h.api.csrf='rotated';resolve(ref);for(let n=0;n<24;n++)await Promise.resolve();assert.equal(h.render().state.pending,null);assert.equal(h.events.includes('GET'),false);
});
test('CSV dictionaries provide EN DE ES scope, recovery and protection messages with the same vocabulary',async()=>{
 const {inventoryRc9CsvExportWords:w}=await import('../src/inventory-rc9-csv-export-words.ts');
 for(const lang of ['en','de','es']){assert.deepEqual(Object.keys(w[lang]).sort(),Object.keys(w.en).sort());for(const key of ['warning','pending','unknown','cancelAck','storage','forbidden','limits'])assert.equal(typeof w[lang][key],'string');}
});
