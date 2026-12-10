import test from 'node:test';
import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import {RackClickApi,ApiError} from '../src/api.ts';
import {inventoryImportWords} from '../src/admin-inventory-import-words.ts';
let adapter;
try { adapter=await import('../src/admin-inventory-import.ts'); } catch(e) { if(e.code!=='ERR_MODULE_NOT_FOUND')throw e; }
const subject=()=>{assert.ok(adapter,'P01 import adapter is absent');return adapter;};
const actor='12345678-1234-1234-1234-123456789abc',house='22345678-1234-1234-1234-123456789abc',requestId='32345678-1234-1234-1234-123456789abc',operationId='42345678-1234-1234-1234-123456789abc',stageId='52345678-1234-1234-1234-123456789abc',customerId='62345678-1234-1234-1234-123456789abc';
const context={actorId:actor,houseId:house,origin:'https://rackclick.test'},hash='44136fa355b3678a1146ad16f7e8649e94fb4fc21fe77e8310c060f61caaff8a',planHash='b'.repeat(64);
const caps=['systemhaus.manage','security.manage','customer.create','inventory.edit','reports.export'];
const session=(grants=caps)=>({user:{id:actor,houseId:house,userName:'literal'},permissions:{systemhausCapabilities:grants,customers:[]}});
const counts={customers:1,sites:1,buildings:1,rooms:1,racks:2,devices:0,portGroups:0,ports:0,connections:0};
const sources=[{sourceKey:'r0',name:'Rack A',customerName:'Same',site:'S',building:'B',room:'R'},{sourceKey:'r1',name:'Rack B',customerName:'Same',site:'S',building:'B',room:'R'}];
const stage={kind:'inventoryImportStage',requestId,stageId:requestId,operationId,systemhausRevision:7,originalSha256:hash,byteLength:2,format:'rc9-project-0.8',sources,blockingCodes:[]};
const plan={kind:'inventoryImportPlan',requestId,planId:requestId,stageId,operationId,systemhausRevision:7,originalSha256:hash,planSha256:planHash,format:'rc9-project-0.8',counts,customers:[{id:customerId,name:'Same <名>',sourceKeys:['r0','r1']}],identityMap:[{kind:'racks',sourceKey:'r0',sourceId:'legacy rack / 0',targetId:operationId}]};
const intent=(step='stage',extra={})=>({...context,requestId,step,revision:7,...(step==='stage'?{originalSha256:hash,byteLength:2}:step==='preview'?{stageId,originalSha256:hash,mappingSha256:planHash}:{stageId,planId:stageId,originalSha256:hash,planSha256:planHash}),...extra});
const json=data=>new Response(JSON.stringify(data),{headers:{'Content-Type':'application/json'}});
const apiFor=fn=>{const api=new RackClickApi(fn);api.actorId=actor;api.csrf='synthetic';return api;};

test('all five global grants required, scoped grants do not authorize import',()=>{
 const {inventoryImportAllowed}=subject();assert.equal(inventoryImportAllowed(session()),true);
 for(const cap of caps)assert.equal(inventoryImportAllowed(session(caps.filter(x=>x!==cap))),false);
 const scoped=session([]);scoped.permissions.customers=[{customerId,capabilities:caps}];assert.equal(inventoryImportAllowed(scoped),false);
});
test('equal RC9 labels never select a document profile until the operator chooses its source key',()=>{
 const {confirmedInventoryImport,suggestInventoryImportMapping,validateInventoryImportMapping}=subject();
 const archived=confirmedInventoryImport({...stage,documentSources:[{key:'meta:0',label:'Same'},{key:'meta:1',label:'Same'}]},intent());
 const mapping=suggestInventoryImportMapping(archived);
 assert.equal(mapping.customers[0].documentSource,undefined);
 mapping.customers[0].documentSource='meta:1';
 assert.equal(validateInventoryImportMapping(archived,mapping),true);
 mapping.customers[0].documentSource='root';
 assert.equal(validateInventoryImportMapping(archived,mapping),false);
});
test('suggested groups are separate stable keys; homonyms can be split and native names require confirmation',()=>{
 const {suggestInventoryImportMapping,validateInventoryImportMapping}=subject();const mapping=suggestInventoryImportMapping(stage);
 assert.equal(mapping.customers.length,1);const key=mapping.customers[0].key;
 mapping.customers[0].name='Changed';assert.ok(mapping.assignments.every(x=>x.customerKey===key));
 mapping.customers.push({key:'another',name:'Changed'});mapping.assignments[1].customerKey='another';
 assert.equal(validateInventoryImportMapping(stage,mapping),true);
 assert.equal(validateInventoryImportMapping(stage,{...mapping,assignments:mapping.assignments.slice(1)}),false);
 assert.equal(validateInventoryImportMapping(stage,{...mapping,assignments:[mapping.assignments[0],mapping.assignments[0]]}),false);
 assert.equal(validateInventoryImportMapping(stage,{...mapping,assignments:[{...mapping.assignments[0],room:''},mapping.assignments[1]]}),false);
 const native={...stage,format:'RackClickInventory-v2'};const n=suggestInventoryImportMapping(native);assert.ok(n.customers.every(x=>x.name===''));assert.equal(validateInventoryImportMapping(native,n),false);
});
test('closed durable intents exclude files, mappings, tokens and cross scope context',()=>{
 const {validInventoryImportIntent}=subject();for(const step of ['stage','preview','commit'])assert.equal(validInventoryImportIntent(intent(step)),true);
 for(const field of ['contentBase64','mapping','csrf','password'])assert.equal(validInventoryImportIntent({...intent(),[field]:'hidden'}),false);
 assert.equal(validInventoryImportIntent({...intent(),origin:'https://rackclick.test/path'}),false);
});
test('stage and plan receipts bind UUID revision hashes; legacy IDs stay literal',()=>{
 const {confirmedInventoryImport}=subject();assert.deepEqual(confirmedInventoryImport(stage,intent()),stage);
 assert.deepEqual(confirmedInventoryImport(plan,intent('preview')),plan);
 for(const value of [{...stage,stageId},{...stage,originalSha256:planHash},{...plan,planId:house},{...plan,counts:{...counts,ports:-1}},{...plan,identityMap:[{...plan.identityMap[0],targetId:'legacy'}]}])assert.throws(()=>confirmedInventoryImport(value,intent(value.kind==='inventoryImportStage'?'stage':'preview')),e=>e.code==='response_invalid'&&e.uncertain);
});
test('journal is durable before exactly one send and authority is rechecked after storage',async()=>{
 const {executeInventoryImport}=subject(),events=[];const api=apiFor(async()=>{events.push('POST');throw Error('lost response');});
 await assert.rejects(executeInventoryImport(api,intent(),context,{contentBase64:'e30=',archiveSha256:hash,byteLength:2},{write:async()=>{events.push('write');throw Error('disk');},pending:()=>events.push('pending')}),/disk/);assert.deepEqual(events,['write']);
 events.length=0;await assert.rejects(executeInventoryImport(api,intent(),context,{contentBase64:'e30=',archiveSha256:hash,byteLength:2},{write:async()=>events.push('write'),pending:()=>events.push('pending')}),e=>e.uncertain);assert.deepEqual(events,['write','pending','POST']);
 events.length=0;await assert.rejects(executeInventoryImport(api,intent(),context,{contentBase64:'e30=',archiveSha256:hash,byteLength:2},{write:async()=>{api.actorId=house;events.push('write');},pending:()=>events.push('pending')}),e=>e.code==='actor_changed');assert.deepEqual(events,['write']);
});
test('notRecorded keeps original stage preview and commit intents and never resends',async()=>{
 const {inventoryImportStatus}=subject();let reads=0;
 for(const step of ['stage','preview','commit'])assert.equal(await inventoryImportStatus(apiFor(async(url,init)=>{reads++;assert.equal(init.method,undefined);return json({requestId,state:'notRecorded',operation:null});}),intent(step),context),null);
 assert.equal(reads,3);
 await assert.rejects(inventoryImportStatus(apiFor(async()=>json({requestId,state:'notRecorded',operation:stage})),intent(),context),e=>e.code==='response_invalid');
});
test('commit binds plan fingerprint and original UUID; cancellation preserves original intent',async()=>{
 const {sendInventoryImport,cancelInventoryImport}=subject();const committed={kind:'inventoryImport',requestId,operationId,stageId,planId:stageId,systemhausRevision:8,counts,customers:plan.customers,originalSha256:hash,planSha256:planHash};let sent;
 const api=apiFor(async(url,init)=>{sent={url,init};return json(committed);});
 assert.deepEqual(await sendInventoryImport(api,intent('commit'),context),committed);assert.equal(sent.init.headers['Idempotency-Key'],requestId);assert.equal(sent.init.headers['If-Match'],'"7"');assert.deepEqual(JSON.parse(sent.init.body),{planSha256:planHash,originalSha256:hash,confirmation:'IMPORT NEW CUSTOMERS'});
 await cancelInventoryImport(apiFor(async(url,init)=>{sent={url,init};return json({requestId,state:'cancelled',operation:null});}),intent('commit'),context);
 assert.equal(sent.init.headers['Idempotency-Key'],requestId);assert.deepEqual(JSON.parse(sent.init.body),{planId:stageId,planSha256:planHash,originalSha256:hash});
 for(const step of ['stage','preview']){
  assert.deepEqual(await cancelInventoryImport(apiFor(async(url,init)=>{sent={url,init};return json({requestId,state:'cancelled',operation:null});}),intent(step),context),{requestId,state:'cancelled',operation:null});
  assert.deepEqual(JSON.parse(sent.init.body),step==='stage'?{step:'stage',originalSha256:hash}:{step:'preview',stageId,mappingSha256:planHash});assert.equal(sent.init.headers['Idempotency-Key'],requestId);assert.equal(sent.init.headers['If-Match'],'"7"');
 }
});
test('download uses protected same-origin no-store fetch and validates exact bytes without executing JSON',async()=>{
 const {downloadInventoryImportOriginal}=subject();const bytes=new TextEncoder().encode('<html>literal</html>'),sha=Buffer.from(await crypto.subtle.digest('SHA-256',bytes)).toString('hex');let sent;
 const info={...stage,originalSha256:sha,byteLength:bytes.length};const api=apiFor(async(url,init)=>{sent={url,init};return new Response(bytes,{headers:{'Content-Disposition':'attachment; filename="original.json"'}});});
 const file=await downloadInventoryImportOriginal(api,context,info);assert.equal(await file.blob.text(),'<html>literal</html>');assert.equal(file.blob.type,'application/octet-stream');assert.equal(sent.init.cache,'no-store');assert.equal(sent.init.redirect,'error');assert.equal(sent.init.credentials,'same-origin');assert.equal(sent.init.headers['X-RackClick-Actor'],actor);
 await assert.rejects(downloadInventoryImportOriginal(api,context,{...info,originalSha256:hash}),e=>e.code==='inventory_import_integrity');
 const revoked=apiFor(async()=>new Response('',{status:403}));await assert.rejects(downloadInventoryImportOriginal(revoked,context,info),e=>e.status===403);
});

test('safe projections discard unexpected archive and security fields while preserving finite collision evidence',()=>{
 const {confirmedInventoryImport}=subject();const findings=[{code:'import_connection_occupied',portId:'literal port',connectionIds:['link A','link B'],contentBase64:'excluded'}];
 const result=confirmedInventoryImport({...stage,contentBase64:'excluded',users:['excluded'],sources:[{...sources[0],findings,password:'excluded'}],blockingCodes:['import_connection_occupied']},intent());
 assert.deepEqual(result.sources[0].findings,[{code:'import_connection_occupied',portId:'literal port',connectionIds:['link A','link B']}]);
 assert.equal(JSON.stringify(result).includes('excluded'),false);
 const mapped=confirmedInventoryImport({...plan,identityMap:[{kind:'topologyNodes',sourceKey:'r0',sourceId:'device/node',targetId:operationId}]},intent('preview'));assert.equal(mapped.identityMap[0].kind,'topologyNodes');
 assert.throws(()=>confirmedInventoryImport({...stage,sources:[{...sources[0],findings:[{code:'occupied',portId:null,connectionIds:[]}]}]},intent()),e=>e.code==='response_invalid');
});

test('preview sends explicit grouping and destination with new plan UUID; no name matching',async()=>{
 const {sendInventoryImport,suggestInventoryImportMapping,prepareInventoryImportMapping}=subject();const source={...stage,requestId:stageId,stageId};const mapping=suggestInventoryImportMapping(source),prepared=await prepareInventoryImportMapping(mapping);let sent;
 assert.deepEqual(await sendInventoryImport(apiFor(async(url,init)=>{sent={url,init};return json(plan);}),intent('preview',{mappingSha256:prepared.mappingSha256}),context,{stage:source,mapping}),plan);
 assert.equal(sent.url,'/api/v1/imports/'+stageId+'/preview');assert.deepEqual(JSON.parse(sent.init.body),{mapping});assert.equal(sent.init.headers['Idempotency-Key'],requestId);
 await assert.rejects(sendInventoryImport(apiFor(async()=>{throw Error('must not send');}),intent('preview'),context,{stage:source,mapping:{...mapping,assignments:[]}}),e=>e.code==='inventory_import_mapping');
});

test('scope changes during durable write or protected download discard late authority',async()=>{
 const {executeInventoryImport,downloadInventoryImportOriginal,inventoryImportStatus}=subject();let sent=0;
 await assert.rejects(executeInventoryImport(apiFor(async()=>{sent++;return json(stage);}),intent(),context,{contentBase64:'e30=',archiveSha256:hash,byteLength:2},{write:async()=>{},pending:()=>{},current:()=>false}),e=>e.code==='actor_changed');assert.equal(sent,0);
 const bytes=new TextEncoder().encode('{}');const api=apiFor(async()=>{api.actorId=house;return new Response(bytes,{headers:{'Content-Disposition':'attachment'}});});
 await assert.rejects(downloadInventoryImportOriginal(api,context,stage),e=>e.code==='actor_changed');
 await assert.rejects(inventoryImportStatus(apiFor(async()=>new Response('{}',{status:403})),intent(),context),e=>e.status===403);
});

// Small IndexedDB protocol double exercises CAS/transaction behavior without a browser dependency.
function journalStorage(){
 const records=new Map();let initialized=false;
 const db={close(){},createObjectStore(){},transaction(){let aborted=false;const tx={abort(){aborted=true;queueMicrotask(()=>tx.onabort?.());},objectStore(){return {
  get(key){const request={};queueMicrotask(()=>{request.result=records.get(key);request.onsuccess?.();queueMicrotask(()=>{if(!aborted)tx.oncomplete?.();});});return request;},
  put(row){records.set(row.key,structuredClone(row));},delete(key){records.delete(key);}
 };}};return tx;}};
 return {records,open(){const request={result:db};queueMicrotask(()=>{if(!initialized){initialized=true;request.onupgradeneeded?.();}request.onsuccess?.();});return request;}};
}
test('durable journal isolates origin house actor; compare and swap cannot replace a foreign intention',async()=>{
 const {inventoryImportJournal}=subject();const prior=globalThis.indexedDB,storage=journalStorage();globalThis.indexedDB=storage;
 try{
  assert.equal(await inventoryImportJournal('read',context),null);await inventoryImportJournal('write',context,intent());assert.deepEqual(await inventoryImportJournal('read',context),intent());
  for(const scope of [{...context,houseId:actor},{...context,actorId:house},{...context,origin:'https://other.test'}])assert.equal(await inventoryImportJournal('read',scope),null);
  await assert.rejects(inventoryImportJournal('write',context,intent('preview')),e=>e.code==='inventory_import_storage');assert.deepEqual(await inventoryImportJournal('read',context),intent());
  await inventoryImportJournal('write',context,intent('preview'),intent());assert.deepEqual(await inventoryImportJournal('read',context),intent('preview'));
  await assert.rejects(inventoryImportJournal('remove',context,intent()),e=>e.code==='inventory_import_storage');
  const persisted=JSON.stringify([...storage.records.values()]);for(const forbidden of ['contentBase64','"mapping":','synthetic','password'])assert.equal(persisted.includes(forbidden),false);
  await inventoryImportJournal('remove',context,intent('preview'));assert.equal(await inventoryImportJournal('read',context),null);
 }finally{if(prior===undefined)delete globalThis.indexedDB;else globalThis.indexedDB=prior;}
});
test('corrupt persisted record blocks new writes rather than overwriting evidence',async()=>{
 const {inventoryImportJournal}=subject();const prior=globalThis.indexedDB,storage=journalStorage();globalThis.indexedDB=storage;
 try{await inventoryImportJournal('write',context,intent());const record=[...storage.records.values()][0];record.intent.contentBase64='forbidden';await assert.rejects(inventoryImportJournal('read',context),e=>e.code==='inventory_import_storage');await assert.rejects(inventoryImportJournal('write',context,intent()),e=>e.code==='inventory_import_storage');assert.equal([...storage.records.values()][0].intent.contentBase64,'forbidden');}
 finally{if(prior===undefined)delete globalThis.indexedDB;else globalThis.indexedDB=prior;}
});
test('unsupported and invalid long source metadata remain recoverable without inventing destination names',()=>{
 const {confirmedInventoryImport,suggestInventoryImportMapping,validateInventoryImportMapping}=subject();
 const long='Literal <名>'.repeat(1000),blocked={...stage,format:'unsupported',sources:[{...sources[0],name:long,customerName:long}],blockingCodes:['import_source_version_unsupported']};
 const safe=confirmedInventoryImport(blocked,intent());assert.equal(safe.sources[0].name,long);
 const rc9={...stage,sources:[{...sources[0],name:long,customerName:long}]};const mapping=suggestInventoryImportMapping(rc9);assert.equal(mapping.customers[0].name,'');assert.equal(mapping.assignments[0].rackName,'');assert.equal(validateInventoryImportMapping(rc9,mapping),false);
 const good=suggestInventoryImportMapping(stage);good.customers[0].name='😀'.repeat(100);assert.equal(validateInventoryImportMapping(stage,good),true);good.customers[0].name='a'.repeat(101);assert.equal(validateInventoryImportMapping(stage,good),false);good.customers[0].name='name\u0001';assert.equal(validateInventoryImportMapping(stage,good),false);
});
test('destination names preserve existing Names Unicode and .NET trim semantics',()=>{
 const {suggestInventoryImportMapping,validateInventoryImportMapping}=subject(),mapping=suggestInventoryImportMapping(stage);
 for(const value of [' \tLiteral\u0085','\ufeff','\u0085Ω\u3000']){mapping.customers[0].name=value;assert.equal(validateInventoryImportMapping(stage,mapping),true,JSON.stringify(value));}
 for(const value of ['\u0085\u3000','x\ud800','x\ninside']){mapping.customers[0].name=value;assert.equal(validateInventoryImportMapping(stage,mapping),false,JSON.stringify(value));}
});
test('native customer identities cannot be flattened into one new customer',()=>{
 const {suggestInventoryImportMapping,validateInventoryImportMapping}=subject(),native={...stage,format:'RackClickInventoryBackup-v2'};
 const mapping=suggestInventoryImportMapping(native);mapping.customers.forEach(c=>c.name='Same literal name');assert.equal(validateInventoryImportMapping(native,mapping),true);
 const flattened={customers:[mapping.customers[0]],assignments:mapping.assignments.map(a=>({...a,customerKey:mapping.customers[0].key}))};assert.equal(validateInventoryImportMapping(native,flattened),false);
});
test('unsupported oversized identity mapping cannot be confirmed as a plan',()=>{
 const {confirmedInventoryImport}=subject(),identityMap=Array.from({length:100001},(_,i)=>({kind:'ports',sourceKey:'r0',sourceId:'port-'+i,targetId:'10000000-0000-4000-8000-'+String(i+1).padStart(12,'0')}));
 assert.throws(()=>confirmedInventoryImport({...plan,counts:{...counts,devices:1,portGroups:1,ports:99992},identityMap},intent('preview')),e=>e.code==='response_invalid'&&e.uncertain);
});
test('changed bytes cannot create an orphan journal or reach the server',async()=>{
 const {executeInventoryImport}=subject(),events=[];
 await assert.rejects(executeInventoryImport(apiFor(async()=>events.push('POST')),intent(),context,{contentBase64:'W10=',archiveSha256:hash,byteLength:2},{write:async()=>events.push('write'),pending:()=>events.push('pending')}),e=>e.code==='inventory_archive_changed');assert.deepEqual(events,[]);
});
test('same actor CSRF rotation during journal durability cannot send under replacement authority',async()=>{
 const {executeInventoryImport}=subject(),events=[];const api=apiFor(async()=>events.push('POST'));
 await assert.rejects(executeInventoryImport(api,intent(),context,{contentBase64:'e30=',archiveSha256:hash,byteLength:2},{write:async()=>{events.push('write');api.csrf='replacement';},pending:()=>events.push('pending')}),e=>e.code==='actor_changed');assert.deepEqual(events,['write']);
});

// Run actual component handlers with controlled hooks, not a copied implementation.
// This proves handler state transitions only; React DOM and browser evidence are separate.
async function importPanelHarness(readInput=async()=>({archiveSha256:hash,byteLength:2,contentBase64:'e30='}),initial={},overrides={}){
 const source=await readFile(new URL('../src/AdminInventoryImport.jsx',import.meta.url),'utf8'),start=source.indexOf('export function AdminInventoryImport('),end=source.indexOf(' return <details data-admin-inventory-import',start);
 assert.ok(start>=0&&end>start);const prefix=source.slice(start,end).replace('export function','function'),stateNames=[...prefix.matchAll(/\[(\w+),\s*set\w+\]\s*=\s*useState/g)].map(m=>m[1]);
 const states=new Map([['fileName','private source name.json'],['authorized',true],['ready',true],['busy',false],...Object.entries(initial)]),refs=[];let cursor=0,refCursor=0;
 const useState=initial=>{const key=stateNames[cursor++];assert.ok(key);if(!states.has(key))states.set(key,initial);return [states.get(key),value=>states.set(key,typeof value==='function'?value(states.get(key)):value)];};
 const api={actorId:actor,csrf:'synthetic'},env={ApiError,useState,useRef:initial=>refs[refCursor++]??=( {current:initial}),useEffect(){},useLayoutEffect(){},inventoryImportWords,inventoryDataWords:{en:{labels:{}}},inventoryImportAllowed:subject().inventoryImportAllowed,readInventoryDataFile:readInput,INVENTORY_ARCHIVE_MAX_BYTES:33554432,inventoryImportIsRc9:subject().inventoryImportIsRc9,window:{location:{origin:context.origin}},...overrides};
 const component=new Function('env','const {'+Object.keys(env).join(',')+'}=env;'+prefix+'return {report,selectFile,scope,current,message,cancel};};return AdminInventoryImport;')(env);
 const panel=component({api,session:session(),lang:'en',revision:7});panel.scope.live=true;return {panel,api,states};
}
test('permission loss clears the selected file name with other protected import state',async()=>{
 const h=await importPanelHarness();h.panel.report(new ApiError(403,'forbidden'));assert.equal(h.states.get('fileName'),'');assert.equal(h.panel.scope.invalid,true);assert.equal(h.states.get('authorized'),false);
});
test('a late actor change during file reading invalidates its own scope and clears protected state',async()=>{
 let rejectRead;const reading=new Promise((_,reject)=>{rejectRead=reject;});const h=await importPanelHarness(()=>reading);
 const pending=h.panel.selectFile({target:{files:[{name:'private source name.json'}]}});h.api.actorId=house;rejectRead(new ApiError(409,'actor_changed'));await pending;
 assert.equal(h.panel.scope.invalid,true);assert.equal(h.states.get('fileName'),'');assert.equal(h.states.get('busy'),false);assert.equal(h.states.get('authorized'),false);
});
test('closed identity mapping rejection has a descriptive actionable UI message in every language',async()=>{
 const h=await importPanelHarness(undefined,{error:new ApiError(422,'import_mapping_too_large')});assert.equal(h.panel.message,inventoryImportWords.en.mappingTooLarge);
 for(const lang of ['en','de','es'])assert.ok(inventoryImportWords[lang].mappingTooLarge.length>40);
});
test('confirmed cancellation clears stage and preview uncertainty; notRecorded alone cannot clear them',async()=>{
 for(const step of ['stage','preview']){
  const calls=[],d=intent(step),h=await importPanelHarness(undefined,{pending:d,checkpoint:d,cancelAck:true},{cancelInventoryImport:async(api,original)=>{assert.deepEqual(original,d);return {requestId,state:'cancelled',operation:null};},inventoryImportJournal:async(action,ctx,original)=>{calls.push(action);assert.deepEqual(original,d);}});
  await h.panel.cancel();assert.equal(h.states.get('pending'),null);assert.equal(h.states.get('checkpoint'),null);assert.deepEqual(calls,['remove']);
  assert.equal(await subject().inventoryImportStatus(apiFor(async()=>json({requestId,state:'notRecorded',operation:null})),d,context),null);
  await assert.rejects(subject().cancelInventoryImport(apiFor(async()=>json({requestId,state:'notRecorded',operation:null})),d,context),e=>e.code==='response_invalid'&&e.uncertain);
 }
});
test('preview fingerprint binds the exact UTF8 fragment and snapshots mutable input before await',async()=>{
 const {prepareInventoryImportMapping,suggestInventoryImportMapping,sendInventoryImport}=subject(),source={...stage,stageId,requestId:stageId},mapping=suggestInventoryImportMapping(source),original=JSON.stringify(mapping),preparing=prepareInventoryImportMapping(mapping);
 mapping.customers[0].name='Changed after hashing started';const prepared=await preparing;assert.equal(JSON.stringify(prepared.mapping),original);assert.equal(prepared.mappingSha256,Buffer.from(await crypto.subtle.digest('SHA-256',new TextEncoder().encode(original))).toString('hex'));
 await assert.rejects(sendInventoryImport(apiFor(async()=>assert.fail('Changed proposal must not be sent')),intent('preview',{mappingSha256:prepared.mappingSha256}),context,{stage:source,mapping}),e=>e.code==='inventory_import_mapping');
});
