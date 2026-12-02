import test from 'node:test';
import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import {RackClickApi} from '../src/api.ts';
import {readInventoryDataFile} from '../src/admin-inventory-data.ts';
let adapter,words;
try {adapter=await import('../src/admin-inventory-global-restore.ts');}catch(e){if(e.code!=='ERR_MODULE_NOT_FOUND')throw e;}
try {words=await import('../src/admin-inventory-global-restore-words.ts');}catch(e){if(e.code!=='ERR_MODULE_NOT_FOUND')throw e;}
const subject=()=>{assert.ok(adapter,'Global inventory restore adapter is absent');return adapter;};
const id=n=>n.toString(16).padStart(8,'0')+'-1234-1234-1234-123456789abc';
const actor=id(1),house=id(2),request=id(3),operation=id(4),customer=id(5),empty=id(6),created=id(7),origin='https://rackclick.test',hash='a'.repeat(64),planHash='b'.repeat(64),rescueHash='c'.repeat(64);
const context={origin,houseId:house,actorId:actor},caps=['systemhaus.manage','security.manage','customer.create','inventory.read','inventory.edit','inventory.delete','reports.export'];
const session=(grants=caps)=>({csrf:'synthetic-csrf',user:{id:actor,houseId:house,userName:'Literal <名>'},permissions:{systemhausCapabilities:grants,customers:[]}});
const counts=(customers=0,sites=0)=>({customers,sites,buildings:0,rooms:0,racks:0,devices:0,portGroups:0,ports:0,connections:0});
const rescue=()=>({format:'RackClickInventoryBackup-v2',filename:`rackclick-inventory-backup-${operation}.json`,contentType:'application/json; charset=utf-8',encoding:'utf-8',byteLength:20,sha256:rescueHash});
const intent=(step='preview',extra={})=>({...context,requestId:request,step,revision:7,archiveSha256:hash,...(step==='preview'?{byteLength:20}:{planId:request,planSha256:planHash,rescueSha256:rescueHash}),...extra});
const impact=()=>[
 {customerId:customer,disposition:'replace',nameBefore:'Before <名>',nameAfter:'Restored Ä',revisionBefore:19,revisionAfter:20,beforeCounts:counts(1,1),incomingCounts:counts(1,2)},
 {customerId:empty,disposition:'empty',nameBefore:'Keep literal',nameAfter:'Keep literal',revisionBefore:6,revisionAfter:7,beforeCounts:counts(1,1),incomingCounts:counts()},
 {customerId:created,disposition:'create',nameBefore:null,nameAfter:'New',revisionBefore:null,revisionAfter:1,beforeCounts:counts(),incomingCounts:counts(1,1)}
];
const plan=(extra={})=>({kind:'inventoryGlobalRestorePlan',requestId:request,planId:request,operationId:operation,systemhausRevision:7,archiveSha256:hash,planSha256:planHash,incomingCounts:counts(2,3),currentCounts:counts(2,2),resultCounts:counts(3,3),impact:impact(),rescue:rescue(),...extra});
const committed=(ref=intent('commit'),extra={})=>({kind:'inventoryGlobalRestore',requestId:ref.requestId,operationId:operation,planId:ref.planId,systemhausRevision:8,archiveSha256:hash,planSha256:planHash,rescue:rescue(),counts:counts(3,3),customers:impact().map(x=>({customerId:x.customerId,revision:x.revisionAfter,disposition:x.disposition})),...extra});
const json=data=>new Response(JSON.stringify(data),{headers:{'Content-Type':'application/json'}});
const apiFor=fn=>{const api=new RackClickApi(fn);api.actorId=actor;api.csrf='synthetic-csrf';return api;};
function storage(){const records=new Map(),names=[];let initialized=false;const db={close(){},createObjectStore(){},transaction(_store,mode,options){assert.equal(options.durability,'strict');let aborted=false;const tx={abort(){aborted=true;queueMicrotask(()=>tx.onabort?.());},objectStore(){return {get(key){const req={};queueMicrotask(()=>{req.result=records.get(key);req.onsuccess?.();queueMicrotask(()=>{if(!aborted)tx.oncomplete?.();});});return req;},put(row){assert.equal(mode,'readwrite');records.set(row.key,structuredClone(row));},delete(key){assert.equal(mode,'readwrite');records.delete(key);}};}};return tx;}};return {records,names,open(name){names.push(name);const req={result:db};queueMicrotask(()=>{if(!initialized){initialized=true;req.onupgradeneeded?.();}req.onsuccess?.();});return req;}};}

test('all seven global capabilities are required; scoped grants never substitute',()=>{
 const a=subject();assert.equal(a.inventoryGlobalRestoreAllowed(session()),true);assert.equal(a.inventoryGlobalRestoreAllowed(null),false);
 for(const cap of caps){const s=session(caps.filter(x=>x!==cap));s.permissions.customers=[{customerId:customer,capabilities:caps}];assert.equal(a.inventoryGlobalRestoreAllowed(s),false);assert.throws(()=>a.prepareInventoryGlobalRestoreIntent(s,'preview',7,origin,{archiveSha256:hash,byteLength:20}),e=>e.status===403);}
 const ref=a.prepareInventoryGlobalRestoreIntent(session(),'preview',7,origin,{archiveSha256:hash,byteLength:20});assert.equal(a.validInventoryGlobalRestoreIntent(ref),true);assert.equal(Object.isFrozen(ref),true);
});
test('intent allowlist holds only opaque preview/commit references and rejects files credentials and unsafe revisions',()=>{
 const a=subject();for(const step of ['preview','commit']){assert.equal(a.validInventoryGlobalRestoreIntent(intent(step)),true);for(const field of ['contentBase64','sources','body','csrf','inventory','password','error','stack','customerId'])assert.equal(a.validInventoryGlobalRestoreIntent({...intent(step),[field]:'sensitive'}),false);}
 for(const value of [intent('stage'),intent('preview',{byteLength:33554433}),intent('commit',{revision:Number.MAX_SAFE_INTEGER}),intent('commit',{planId:null}),intent('preview',{origin:origin+'/path'})])assert.equal(a.validInventoryGlobalRestoreIntent(value),false);
});
test('plan validates full current/source/new/empty impact vector and preserves literal names',()=>{
 const a=subject();assert.deepEqual(a.confirmedInventoryGlobalRestore(plan(),intent()),plan());
 const invalid=[{impact:[...impact()].reverse()},{impact:[impact()[0],impact()[0]]},{impact:impact().map((x,i)=>i===1?{...x,nameAfter:'changed'}:x)},{impact:impact().map((x,i)=>i===0?{...x,revisionAfter:19}:x)},{impact:impact().map((x,i)=>i===2?{...x,beforeCounts:counts(1)}:x)},{currentCounts:counts(2,0)},{incomingCounts:counts(2,2)},{resultCounts:counts(2,3)},{archiveSha256:rescueHash},{rescue:{...rescue(),contentBase64:'e30='}},{original:{contentBase64:'e30='}},{impact:impact().map((x,i)=>i?x:{...x,security:'hidden'})}];
 for(const change of invalid)assert.throws(()=>a.confirmedInventoryGlobalRestore(plan(change),intent()),e=>e.code==='response_invalid'&&e.uncertain);
});
test('plan accepts final safe customer revision MAX from valid current MAX-1',()=>{
 const a=subject(),max=Number.MAX_SAFE_INTEGER,value=plan({impact:impact().map((c,i)=>i===0?{...c,revisionBefore:max-1,revisionAfter:max}:c)});assert.deepEqual(a.confirmedInventoryGlobalRestore(value,intent()),value);
});
test('committed receipt accepts final safe customer and House revisions MAX',()=>{
 const a=subject(),max=Number.MAX_SAFE_INTEGER,ref=intent('commit',{revision:max-1}),value=committed(ref,{systemhausRevision:max,customers:impact().map((c,i)=>({customerId:c.customerId,revision:i===0?max:c.revisionAfter,disposition:c.disposition}))});assert.deepEqual(a.confirmedInventoryGlobalRestore(value,ref),value);
});
test('intent at MAX and unsafe result revisions remain rejected without overflowing increments',()=>{
 const a=subject(),max=Number.MAX_SAFE_INTEGER;
 for(const step of ['preview','commit'])for(const revision of [max,max+1,Infinity])assert.equal(a.validInventoryGlobalRestoreIntent(intent(step,{revision})),false);
 for(const [revisionBefore,revisionAfter] of [[max,max+1],[max-1,max+1],[max+1,max+2]])assert.throws(()=>a.confirmedInventoryGlobalRestore(plan({impact:impact().map((c,i)=>i===0?{...c,revisionBefore,revisionAfter}:c)}),intent()),e=>e.code==='response_invalid');
 assert.throws(()=>a.confirmedInventoryGlobalRestore(committed(intent('commit'),{customers:impact().map((c,i)=>({customerId:c.customerId,revision:i===0?max+1:c.revisionAfter,disposition:c.disposition}))}),intent('commit')),e=>e.code==='response_invalid');
});
test('preview sends exact bytes hash actor CSRF revision and key; changed archive never reaches POST',async()=>{
 const a=subject(),input=await readInventoryDataFile(new Blob(['{"name":"Literal <名> Ä"}']),33554432),ref=intent('preview',{archiveSha256:input.archiveSha256,byteLength:input.byteLength}),calls=[];
 await a.sendInventoryGlobalRestore(apiFor(async(url,init)=>{calls.push({url,init});return json(plan({archiveSha256:input.archiveSha256}));}),ref,context,input);
 assert.equal(calls[0].url,'/api/v1/admin/inventory-data/replacement/preview');assert.deepEqual(JSON.parse(calls[0].init.body),{contentBase64:input.contentBase64,archiveSha256:input.archiveSha256});for(const [key,value] of Object.entries({'If-Match':'"7"','X-RackClick-Actor':actor,'X-RackClick-CSRF':'synthetic-csrf','Idempotency-Key':request}))assert.equal(calls[0].init.headers[key],value);
 await assert.rejects(a.sendInventoryGlobalRestore(apiFor(async()=>assert.fail('no POST')),ref,context,{...input,contentBase64:'e30='}),e=>['inventory_archive_changed','inventory_archive_integrity','response_invalid'].includes(e.code));
});
test('commit has no body bytes and requires exact plan/hash/rescue receipt',async()=>{
 const a=subject(),ref=intent('commit'),calls=[];assert.deepEqual(await a.sendInventoryGlobalRestore(apiFor(async(url,init)=>{calls.push({url,init});return json(committed(ref));}),ref,context),committed(ref));
 assert.equal(calls[0].url,'/api/v1/admin/inventory-data/replacement/plans/'+request+'/commit');assert.deepEqual(JSON.parse(calls[0].init.body),{planSha256:planHash,archiveSha256:hash,rescueSha256:rescueHash,confirmation:'REPLACE GLOBAL INVENTORY'});
 for(const change of [{archive:{}},{rescue:{...rescue(),contentBase64:'e30='}},{planId:id(100)},{systemhausRevision:7},{rescue:{...rescue(),sha256:hash}},{customers:[{customerId:customer,revision:1,disposition:'replace'}]},{counts:counts(4,3)}])await assert.rejects(a.sendInventoryGlobalRestore(apiFor(async()=>json(committed(ref,change))),ref,context),e=>e.code==='response_invalid'&&e.uncertain);
});
test('journal uses separate namespace, origin/House/actor isolation and CAS preview→commit',async()=>{
 const a=subject(),prior=globalThis.indexedDB,s=storage();globalThis.indexedDB=s;try{
  await a.inventoryGlobalRestoreJournal('write',context,intent());assert.deepEqual(await a.inventoryGlobalRestoreJournal('read',context),intent());assert.ok(s.names.every(x=>x==='RackClick.GlobalInventoryRestore.v1'));
  for(const change of [{origin:'https://other.test'},{houseId:actor},{actorId:house}])assert.equal(await a.inventoryGlobalRestoreJournal('read',{...context,...change}),null);
  await assert.rejects(a.inventoryGlobalRestoreJournal('write',context,intent('commit')),e=>e.code==='inventory_global_restore_storage');await a.inventoryGlobalRestoreJournal('write',context,intent('commit'),intent());
  await assert.rejects(a.inventoryGlobalRestoreJournal('remove',context,intent()),e=>e.code==='inventory_global_restore_storage');assert.deepEqual(await a.inventoryGlobalRestoreJournal('read',context),intent('commit'));
  const persisted=JSON.stringify([...s.records.values()]);for(const secret of ['contentBase64','sources','synthetic-csrf','password','nameBefore'])assert.equal(persisted.includes(secret),false);
  await a.inventoryGlobalRestoreJournal('remove',context,intent('commit'));assert.equal(await a.inventoryGlobalRestoreJournal('read',context),null);
 }finally{if(prior===undefined)delete globalThis.indexedDB;else globalThis.indexedDB=prior;}
});
test('corrupt journal blocks and preserves evidence instead of overwriting it',async()=>{
 const a=subject(),prior=globalThis.indexedDB,s=storage();globalThis.indexedDB=s;try{await a.inventoryGlobalRestoreJournal('write',context,intent());[...s.records.values()][0].intent.body='do not overwrite';for(const action of ['read','write','remove'])await assert.rejects(a.inventoryGlobalRestoreJournal(action,context,intent()),e=>e.code==='inventory_global_restore_storage');assert.equal([...s.records.values()][0].intent.body,'do not overwrite');}finally{if(prior===undefined)delete globalThis.indexedDB;else globalThis.indexedDB=prior;}
});
test('durable intention precedes one POST; failed storage, rotated CSRF or unmount prevents sending',async()=>{
 const a=subject(),ref=intent('commit');for(const mode of ['storage','csrf','unmount','lost']){const events=[],api=apiFor(async()=>{events.push('POST');throw Error('lost reply');});let live=true;
  await assert.rejects(a.executeInventoryGlobalRestoreIntent(api,ref,context,null,{write:async()=>{events.push('journal');if(mode==='storage')throw Error('storage');if(mode==='csrf')api.csrf='rotated';if(mode==='unmount')live=false;},current:()=>live,pending:()=>events.push('pending')}));assert.deepEqual(events,mode==='lost'?['journal','pending','POST']:['journal']);}
});
test('replay is GET-only without local file; notRecorded and 403 never imply cancellation',async()=>{
 const a=subject(),ref=intent('commit'),calls=[],api=apiFor(async(url,init)=>{calls.push({url,init});return json({state:'committed',requestId:request,operation:committed(ref)});});
 assert.deepEqual(await a.inventoryGlobalRestoreStatus(api,ref,context),committed(ref));assert.equal(calls.length,1);assert.equal(calls[0].init.method,undefined);assert.equal(calls[0].url,'/api/v1/admin/inventory-data/replacement/operations/'+request);
 assert.equal(await a.inventoryGlobalRestoreStatus(apiFor(async()=>json({state:'notRecorded',requestId:request,operation:null})),ref,context),null);
 await assert.rejects(a.inventoryGlobalRestoreStatus(apiFor(async()=>new Response('{"error":"forbidden"}',{status:403})),ref,context),e=>e.status===403);
 for(const bad of [{state:'cancelled',requestId:request,operation:committed(ref)},{state:'committed',requestId:house,operation:committed(ref)},{state:'notRecorded',requestId:request,operation:null,archive:{}}])await assert.rejects(a.inventoryGlobalRestoreStatus(apiFor(async()=>json(bad)),ref,context),e=>e.code==='response_invalid');
});
test('explicit cancellation binds original step digest and nullable plan fields; committed wins',async()=>{
 const a=subject();for(const step of ['preview','commit']){const ref=intent(step);let sent;assert.deepEqual(await a.cancelInventoryGlobalRestore(apiFor(async(url,init)=>{sent={url,init};return json({state:'cancelled',requestId:request,operation:null});}),ref,context),{state:'cancelled',requestId:request,operation:null});assert.deepEqual(JSON.parse(sent.init.body),{step,archiveSha256:hash,planId:step==='preview'?null:request,planSha256:step==='preview'?null:planHash,rescueSha256:step==='preview'?null:rescueHash});assert.equal(sent.init.headers['Idempotency-Key'],request);assert.equal(sent.init.headers['If-Match'],'"7"');}
 assert.deepEqual(await a.cancelInventoryGlobalRestore(apiFor(async()=>json({state:'committed',requestId:request,operation:committed()})),intent('commit'),context),committed());
 await assert.rejects(a.cancelInventoryGlobalRestore(apiFor(async()=>json({state:'notRecorded',requestId:request,operation:null})),intent(),context),e=>e.code==='response_invalid');
});
test('actor House origin and same actor CSRF changes reject stale responses',async()=>{
 const a=subject();for(const change of [{actorId:house},{houseId:actor},{origin:'https://other.test'}])await assert.rejects(a.sendInventoryGlobalRestore(apiFor(async()=>assert.fail('no POST')),intent('commit'),{...context,...change}),e=>e.code==='actor_changed');
 for(const field of ['actorId','csrf']){const api=apiFor(async()=>{api[field]=field==='actorId'?house:'rotated';return json(committed());});await assert.rejects(a.sendInventoryGlobalRestore(api,intent('commit'),context),e=>e.code==='actor_changed');}
});
test('rescue requires fresh global authority, exact private archive metadata and SHA before exposing blob',async()=>{
 const a=subject(),input=await readInventoryDataFile(new Blob(['{"native":"rescue Ä"}']),33554432),archive={...rescue(),byteLength:input.byteLength,sha256:input.archiveSha256,contentBase64:input.contentBase64},p=plan({rescue:(({contentBase64,...meta})=>meta)(archive)}),calls=[];
 const reply={kind:'inventoryGlobalRestoreRescue',requestId:request,operationId:operation,systemhausRevision:7,counts:p.currentCounts,archive};
 const api=apiFor(async(url,init)=>{calls.push(url);assert.equal(init.method,undefined);return json(url==='/api/v1/me'?session():reply);});const verified=await a.verifyInventoryGlobalRestoreRescue(api,context,p);assert.equal(await verified.blob.text(),'{"native":"rescue Ä"}');assert.equal(verified.planId,request);assert.equal(verified.planSha256,planHash);assert.equal(verified.sha256,input.archiveSha256);assert.deepEqual(calls,['/api/v1/me','/api/v1/admin/inventory-data/replacement/plans/'+request+'/rescue','/api/v1/me']);
 for(const change of [{archive:{...archive,sha256:rescueHash}},{archive:{...archive,contentBase64:(archive.contentBase64[0]==='e'?'f':'e')+archive.contentBase64.slice(1)}},{counts:counts()},{operationId:house},{archive:{...archive,filename:'../rescue.json'}}])await assert.rejects(a.verifyInventoryGlobalRestoreRescue(apiFor(async url=>json(url==='/api/v1/me'?session():{...reply,...change})),context,p));
 await assert.rejects(a.verifyInventoryGlobalRestoreRescue(apiFor(async()=>json(session(caps.filter(x=>x!=='inventory.delete')))),context,p),e=>e.status===403);
});
test('commit operation UUID may differ from the immutable preview rescue filename',async()=>{
 const a=subject(),ref=intent('commit'),result=committed(ref,{operationId:id(100)});assert.deepEqual(a.confirmedInventoryGlobalRestore(result,ref),result);assert.equal(result.rescue.filename,`rackclick-inventory-backup-${operation}.json`);
});
test('folded panel and complete EN DE ES dictionaries expose no raw error or HTML interpolation',async()=>{
 assert.ok(words,'Global restore dictionaries are absent');for(const lang of ['en','de','es'])assert.deepEqual(Object.keys(words.inventoryGlobalRestoreWords[lang]).sort(),Object.keys(words.inventoryGlobalRestoreWords.en).sort());
 let src='';try{src=await readFile(new URL('../src/AdminInventoryGlobalRestore.jsx',import.meta.url),'utf8');}catch(e){if(e.code!=='ENOENT')throw e;}assert.ok(src,'Global restore panel is absent');assert.match(src,/<details/);assert.match(src,/\[expanded,setExpanded\]=useState\(false\)/);assert.doesNotMatch(src,/dangerouslySetInnerHTML|localStorage|error\.stack|error\.message/);
});
async function panelHarness(initial={},overrides={}){
 let src='';try{src=await readFile(new URL('../src/AdminInventoryGlobalRestore.jsx',import.meta.url),'utf8');}catch(e){if(e.code!=='ENOENT')throw e;}assert.ok(src,'Global restore panel is absent');
 const start=src.indexOf('export function AdminInventoryGlobalRestore('),end=src.indexOf(' if(!allowed)return null;',start),prefix=src.slice(start,end).replace('export function','function');assert.ok(start>=0&&end>start);
 const names=[...prefix.matchAll(/\[(\w+),\s*set\w+\]\s*=\s*useState/g)].map(x=>x[1]),states=new Map(Object.entries(initial)),refs=[];let cursor=0,refCursor=0;const api=apiFor();
 const env={...(await import('../src/api.ts')),...subject(),...(await import('../src/admin-inventory-data.ts')),inventoryGlobalRestoreWords:words.inventoryGlobalRestoreWords,inventoryDataWords:{en:{labels:{}}},useState:value=>{const key=names[cursor++];assert.ok(key);if(!states.has(key))states.set(key,value);return [states.get(key),v=>states.set(key,typeof v==='function'?v(states.get(key)):v)];},useRef:value=>refs[refCursor++]??={current:value},useEffect(){},useLayoutEffect(){},window:{location:{origin}},...overrides};
 const component=new Function('env','const {'+Object.keys(env).join(',')+'}=env;'+prefix+'return {accept,run,query,rescue,closePlan,load,current,scope};};return AdminInventoryGlobalRestore;')(env),panel=component({api,session:session(),lang:'en',onInventoryChanged:overrides.onInventoryChanged});panel.scope.live=true;return {panel,api,states};
}
test('panel commit requires matching verified rescue, checkbox and exact literal before journalling',async()=>{
 for(const change of [{rescued:null},{confirmed:false},{literal:'replace global inventory'},{rescued:{planId:house,planSha256:planHash,sha256:rescueHash}},{rescued:{planId:request,planSha256:hash,sha256:rescueHash}},{rescued:{planId:request,planSha256:planHash,sha256:hash}}]){
  const calls=[],h=await panelHarness({ready:true,plan:plan(),pending:intent(),confirmed:true,literal:'REPLACE GLOBAL INVENTORY',rescued:{planId:request,planSha256:planHash,sha256:rescueHash},...change},{inventoryGlobalRestoreJournal:async()=>calls.push('journal'),executeInventoryGlobalRestoreIntent:async()=>calls.push('POST')});await h.panel.run('commit');assert.deepEqual(calls,[]);assert.ok(h.states.get('error'));
 }
});
test('unknown outcome keeps reference and plan; only confirmed global commit notifies inventory change',async()=>{
 const events=[],h=await panelHarness({ready:true,pending:intent('commit'),plan:plan()},{inventoryGlobalRestoreJournal:async action=>events.push(action),onInventoryChanged:async()=>events.push('notify')});await h.panel.accept(null,intent('commit'));assert.equal(h.states.get('unknown'),true);assert.deepEqual(events,[]);assert.deepEqual(h.states.get('pending'),intent('commit'));
 await h.panel.accept(plan(),intent());assert.deepEqual(events,[]);assert.equal(h.states.get('receipt')||null,null);assert.equal(h.states.get('plan').kind,'inventoryGlobalRestorePlan');await h.panel.accept(committed(),intent('commit'));assert.deepEqual(events,['notify','remove']);assert.equal(h.states.get('plan'),null);assert.equal(h.states.get('pending'),null);
});
test('late response after CSRF rotation or unmount cannot publish or remove references',async()=>{
 for(const mode of ['csrf','unmount']){const events=[],h=await panelHarness({ready:true,pending:intent('commit')},{inventoryGlobalRestoreJournal:async()=>events.push('remove'),onInventoryChanged:async()=>events.push('notify')});if(mode==='csrf')h.api.csrf='rotated';else h.panel.scope.live=false;await h.panel.accept(committed(),intent('commit'));assert.deepEqual(events,[]);assert.equal(h.states.get('receipt')||null,null);}
});
test('a recovered preview becomes stale if the following current read changed revision',async()=>{
 const h=await panelHarness({ready:true,confirmed:true,literal:'REPLACE GLOBAL INVENTORY',rescued:{planId:request,planSha256:planHash,sha256:rescueHash}});
 await h.panel.accept(plan(),intent());h.api.request=async()=>({data:{systemhausRevision:8,empty:false,counts:counts(2,2),demo:{available:false,counts:counts()},maxArchiveBytes:33554432}});await h.panel.load();assert.equal(h.states.get('stale'),true);assert.equal(h.states.get('confirmed'),false);assert.equal(h.states.get('literal'),'');assert.equal(h.states.get('rescued'),null);
});
test('cleanup failure preserves a confirmed receipt and only one notification across GET recovery',async()=>{
 const events=[];let failRemove=true;const h=await panelHarness({ready:true,pending:intent('commit')},{inventoryGlobalRestoreJournal:async()=>{events.push('remove');if(failRemove)throw Error('storage');},onInventoryChanged:async()=>events.push('notify')});
 await assert.rejects(h.panel.accept(committed(),intent('commit')),/storage/);assert.equal(h.states.get('receipt').kind,'inventoryGlobalRestore');assert.deepEqual(h.states.get('pending'),intent('commit'));failRemove=false;await h.panel.accept(committed(),intent('commit'));assert.deepEqual(events,['notify','remove','remove']);await assert.rejects(h.panel.accept({state:'cancelled',requestId:request,operation:null},intent('commit')),e=>e.code==='response_invalid');
});
test('changed preview input cannot leave an orphan durable intention',async()=>{
 const a=subject(),events=[],input=await readInventoryDataFile(new Blob(['{}']),33554432),ref=intent('preview',{archiveSha256:input.archiveSha256,byteLength:input.byteLength});
 await assert.rejects(a.executeInventoryGlobalRestoreIntent(apiFor(async()=>events.push('POST')),ref,context,{...input,contentBase64:'W10='},{write:async()=>events.push('journal'),pending:()=>events.push('pending')}));assert.deepEqual(events,[]);
});
