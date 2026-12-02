import test from 'node:test';
import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import {RackClickApi} from '../src/api.ts';
const modules={};
for(const name of ['inventory-client-import','inventory-csv-import','inventory-snapshots','inventory-tools-journal','inventory-tools-words','inventory-client-import-words'])try{modules[name]=await import('../src/'+name+'.ts');}catch(e){if(e.code!=='ERR_MODULE_NOT_FOUND')throw e;}
const subject=name=>{assert.ok(modules[name],name+' missing P05 implementation');return modules[name];};
const id=n=>'10000000-0000-4000-8000-'+String(n).padStart(12,'0');
const actor=id(1),house=id(2),customer=id(3),rack=id(4),stage=id(5),hash='a'.repeat(64),origin='https://rackclick.test';
const context={origin,houseId:house,actorId:actor,customerId:customer};
const session={user:{id:actor,houseId:house},permissions:{systemhausCapabilities:['systemhaus.manage','security.manage','customer.create','inventory.edit','reports.export'],customers:[{customerId:customer,capabilities:['inventory.read','inventory.edit','reports.export']}]}};
const apiFor=()=>{const api=new RackClickApi();api.actorId=actor;api.csrf='synthetic';return api;};
test('P05 existing-client authority requires all five GLOBAL capabilities',()=>{
 const a=subject('inventory-client-import');assert.equal(a.inventoryClientImportAllowed(session),true);
 for(const cap of session.permissions.systemhausCapabilities){const s=structuredClone(session);s.permissions.systemhausCapabilities=s.permissions.systemhausCapabilities.filter(c=>c!==cap);s.permissions.customers[0].capabilities.push(cap);assert.equal(a.inventoryClientImportAllowed(s),false);}
});
test('P05 replacement additionally requires target delete while append remains available',()=>{
 const a=subject('inventory-client-import');assert.equal(a.inventoryClientImportAllowed(session,customer),true);assert.equal(a.inventoryClientReplaceAllowed(session,customer),false);const permitted=structuredClone(session);permitted.permissions.customers[0].capabilities.push('inventory.delete');assert.equal(a.inventoryClientReplaceAllowed(permitted,customer),true);permitted.permissions.customers[0].customerId=rack;assert.equal(a.inventoryClientReplaceAllowed(permitted,customer),false);
});
test('P05 source preparation binds ordered original and raw mapping hashes, never chooses a target by name',async()=>{
 const a=subject('inventory-client-import'),mapping={customers:[{key:'one',name:'Literal Ω'}],assignments:[{sourceKey:'r1',customerKey:'one',site:'S',building:'B',room:'R',rackName:'Rack'}]},s={stageId:stage,originalSha256:hash,format:'rc9-rack-legacy',sources:[{sourceKey:'r1'}],blockingCodes:[]};
 const p=await a.prepareInventoryClientSources([{stage:s,mapping}],true);assert.equal(p.sources[0].stageId,stage);assert.match(p.sourcesSha256,/^[a-f0-9]{64}$/);assert.match(p.references[0].mappingSha256,/^[a-f0-9]{64}$/);assert.equal(JSON.stringify(p.references).includes('Literal'),false);
 await assert.rejects(a.prepareInventoryClientSources([{stage:s,mapping}],false),e=>e.code==='mapping_review_required');
});
test('P05 client preview request binds explicit UUID and two revisions; lost responses only GET',async()=>{
 const a=subject('inventory-client-import'),api=apiFor(),ref=a.prepareInventoryClientIntent(context,{step:'preview',mode:'append',revision:7,customerRevision:19,sourcesSha256:hash,sources:[{stageId:stage,originalSha256:hash,mappingSha256:hash}]}),calls=[];
 api.request=async(path,init={})=>{calls.push({path,init});return {data:{state:'notRecorded',customerId:customer,requestId:ref.requestId,operation:null}};};
 assert.equal(await a.inventoryClientImportStatus(api,ref),null);assert.equal(calls[0].path,'/customers/'+customer+'/imports/operations/'+ref.requestId);assert.equal(calls[0].init.method,undefined);assert.equal(ref.customerRevision,19);assert.equal(ref.revision,7);assert.equal(Object.hasOwn(ref,'mapping'),false);
});
test('P05 CSV source remains byte exact including BOM and CRLF, and rejects malformed UTF8 before stage',async()=>{
 const a=subject('inventory-csv-import'),bytes=new Uint8Array([239,187,191,...new TextEncoder().encode('From Device,From Port#,To Device,To Port#\r\nA,1,B,1\r\n')]);
 const file=new Blob([bytes]);Object.defineProperty(file,'name',{value:'c.csv'});const value=await a.readInventoryCsvFile(file);assert.deepEqual(Buffer.from(value.contentBase64,'base64'),Buffer.from(bytes));assert.equal(value.byteLength,bytes.length);
 const broken=new Blob([new Uint8Array([0xc3,0x28])]);Object.defineProperty(broken,'name',{value:'bad.txt'});await assert.rejects(a.readInventoryCsvFile(broken),e=>e.code==='csv_utf8');
});
function csv(){const endpoint=n=>({portId:id(n),deviceId:id(n+10),deviceName:'Ω <img>',groupId:id(n+20),groupName:'LAN',type:'rj45',typeLabel:'RJ45',gn:1,label:'P1',status:'free'});return {kind:'inventoryCsvPreview',customerId:customer,rackId:rack,stageId:stage,revision:19,originalSha256:hash,rowCount:1,pairs:[{fromPortId:id(40),toPortId:id(41),note:'literal'}],reservedPortIds:[id(40)],rows:[{rowNumber:2,from:endpoint(40),to:endpoint(41),note:'literal'}]};}
test('P05 CSV preview accepts only the selected context and complete server-resolved pairs; no chunks',()=>{
 const a=subject('inventory-csv-import'),p=csv(),bound={...context,rackId:rack,stageId:stage,originalSha256:hash,revision:19};assert.equal(a.validateInventoryCsvPreview(p,bound).rowCount,1);
 for(const change of [{customerId:id(90)},{rackId:id(90)},{revision:20},{rowCount:129},{pairs:[]},{reservedPortIds:[id(90)]}])assert.throws(()=>a.validateInventoryCsvPreview({...p,...change},bound));
 assert.throws(()=>a.prepareInventoryCsvCommand(apiFor(),p,false),e=>e.code==='reserved_confirmation_required');const op=a.prepareInventoryCsvCommand(apiFor(),p,true);assert.deepEqual(JSON.parse(op.body),{type:'connections.importCsv',payload:{rackId:rack,stageId:stage,originalSha256:hash,confirmedReservedPortIds:[id(40)]}});
});
test('P05 snapshot list is finite actor-owned metadata, wrong contexts and embedded bodies fail',()=>{
 const a=subject('inventory-snapshots'),value={customerId:customer,offset:0,limit:20,total:1,nextOffset:null,items:[{requestId:id(9),operationId:id(10),label:'<img> Ω',createdAt:'2026-12-01T10:00:00Z',revision:19,sha256:hash,byteLength:100,retired:false}]};assert.equal(a.validateInventorySnapshotList(value,customer,0).items[0].label,'<img> Ω');
 assert.throws(()=>a.validateInventorySnapshotList({...value,customerId:rack},customer,0));assert.throws(()=>a.validateInventorySnapshotList({...value,items:[{...value.items[0],contentBase64:'bad'}]},customer,0));
});
test('P05 accepts the maximum safe revision and rejects larger non-safe values',()=>{
 const a=subject('inventory-tools-journal');assert.equal(a.toolPositive(Number.MAX_SAFE_INTEGER),true);assert.equal(a.toolPositive(Number.MAX_SAFE_INTEGER+1),false);
 const value={customerId:customer,offset:0,limit:20,total:1,nextOffset:null,items:[{requestId:id(9),operationId:id(10),label:'Maximum revision',createdAt:'2026-12-01T10:00:00Z',revision:Number.MAX_SAFE_INTEGER,sha256:hash,byteLength:100,retired:false}]};assert.equal(subject('inventory-snapshots').validateInventorySnapshotList(value,customer,0).items[0].revision,Number.MAX_SAFE_INTEGER);assert.throws(()=>subject('inventory-snapshots').validateInventorySnapshotList({...value,items:[{...value.items[0],revision:Number.MAX_SAFE_INTEGER+1}]},customer,0));
});
test('P05 durable execution writes before POST, blocks storage or authority failure and never retries',async()=>{
 const a=subject('inventory-tools-journal'),api=apiFor(),ref={...context,kind:'csv',step:'commit',requestId:id(9),revision:19,rackId:rack,stageId:stage,originalSha256:hash},events=[];
 await assert.rejects(a.executeInventoryTool(api,ref,{write:async()=>{events.push('write');throw Error('disk');},send:async()=>events.push('POST')}),/disk/);assert.deepEqual(events,['write']);events.length=0;
 await assert.rejects(a.executeInventoryTool(api,ref,{write:async()=>{events.push('write');api.csrf='rotated';},send:async()=>events.push('POST')}),e=>e.code==='actor_changed');assert.deepEqual(events,['write']);events.length=0;
 await a.executeInventoryTool(api,ref,{write:async()=>events.push('write'),pending:()=>events.push('pending'),send:async()=>events.push('POST')});assert.deepEqual(events,['write','pending','POST']);
});
function storage(){const records=new Map();let fresh=true;const db={close(){},createObjectStore(){},transaction(){let aborted=false;const tx={abort(){aborted=true;queueMicrotask(()=>tx.onabort?.());},objectStore(){return {get(key){const q={};queueMicrotask(()=>{q.result=records.get(key);q.onsuccess?.();queueMicrotask(()=>{if(!aborted)tx.oncomplete?.();});});return q;},put(row){records.set(row.key,structuredClone(row));},delete(key){records.delete(key);}};}};return tx;}};return {records,open(){const q={result:db};queueMicrotask(()=>{if(fresh){fresh=false;q.onupgradeneeded?.();}q.onsuccess?.();});return q;}};}
test('P05 journal has its own namespace, CAS and complete context; corrupt entries are preserved',async()=>{
 const a=subject('inventory-tools-journal'),prior=globalThis.indexedDB,s=storage(),ref={...context,kind:'csv',step:'commit',requestId:id(9),revision:19,rackId:rack,stageId:stage,originalSha256:hash};globalThis.indexedDB=s;
 try{await a.inventoryToolsJournal('write',context,'csv',ref);assert.deepEqual(await a.inventoryToolsJournal('read',context,'csv'),ref);assert.equal(await a.inventoryToolsJournal('read',{...context,actorId:house},'csv'),null);assert.equal(await a.inventoryToolsJournal('read',{...context,customerId:house},'csv'),null);assert.equal(await a.inventoryToolsJournal('read',context,'client'),null);await assert.rejects(a.inventoryToolsJournal('write',context,'csv',{...ref,requestId:id(8)}));await assert.rejects(a.inventoryToolsJournal('remove',context,'csv',{...ref,requestId:id(8)}));[...s.records.values()][0].reference.body='secret';await assert.rejects(a.inventoryToolsJournal('read',context,'csv'));assert.equal([...s.records.values()][0].reference.body,'secret');}finally{if(prior===undefined)delete globalThis.indexedDB;else globalThis.indexedDB=prior;}
});
test('P05 reference rescue is a closed public allowlist with a constant error code and no restorable claim',()=>{
 const a=subject('inventory-tools-journal'),ref={...context,kind:'csv',step:'commit',requestId:id(9),revision:19,rackId:rack,stageId:stage,originalSha256:hash};assert.equal(a.validInventoryToolReference(ref),true);for(const field of ['body','csrf','inventory','password','mapping','contentBase64','error','stack'])assert.equal(a.validInventoryToolReference({...ref,[field]:'secret'}),false);
 const rescue=a.inventoryToolReferenceRescue(context,[ref],'arbitrary sensitive error');assert.equal(rescue.restorable,false);assert.equal(rescue.confirmedInventoryIncluded,false);assert.equal(rescue.code,'P05_UI_RECOVERY');assert.equal(JSON.stringify(rescue).includes('arbitrary'),false);assert.throws(()=>a.inventoryToolReferenceRescue({...context,actorId:house},[ref]));
});
test('P05 dictionaries are complete EN DE ES and panels remain folded with finite action metadata',async()=>{
 for(const name of ['inventory-tools-words','inventory-client-import-words']){const values=Object.values(subject(name)).find(v=>v?.en);for(const lang of ['en','de','es'])assert.deepEqual(Object.keys(values[lang]).sort(),Object.keys(values.en).sort());}
 for(const file of ['InventoryClientImport','InventoryCsvImport','InventorySnapshots']){const src=await readFile(new URL('../src/'+file+'.jsx',import.meta.url),'utf8');assert.match(src,/<details/);assert.match(src,/\[expanded,setExpanded\]=useState\(false\)/);assert.doesNotMatch(src,/<details[^>]*\bopen(?:\s|>)/);assert.match(src,/data-p05-/);assert.doesNotMatch(src,/dangerouslySetInnerHTML|localStorage|error\.stack|error\.message/);}
});
async function panelHarness(file,initial={},overrides={}){
 const src=await readFile(new URL('../src/'+file+'.jsx',import.meta.url),'utf8'),start=src.indexOf('export function '+file+'('),end=src.indexOf(' if(!allowed)return null;',start),prefix=src.slice(start,end).replace('export function','function');assert.ok(start>=0&&end>start);const names=[...prefix.matchAll(/\[(\w+),\s*set\w+\]\s*=\s*useState/g)].map(x=>x[1]),states=new Map(Object.entries(initial)),refs=[];let cursor=0,refCursor=0;const api=apiFor();
 const env={ApiError:(await import('../src/api.ts')).ApiError,allows:(await import('../src/api.ts')).allows,...subject('inventory-client-import'),...subject('inventory-csv-import'),...subject('inventory-snapshots'),...subject('inventory-tools-journal'),...(await import('../src/admin-inventory-import.ts')),...(await import('../src/admin-inventory-data.ts')),...(await import('../src/inventory-api.ts')),inventoryToolsWords:subject('inventory-tools-words').inventoryToolsWords,inventoryClientImportWords:subject('inventory-client-import-words').inventoryClientImportWords,inventoryDataWords:{en:{labels:{}}},useState:value=>{const key=names[cursor++];assert.ok(key);if(!states.has(key))states.set(key,value);return [states.get(key),v=>states.set(key,typeof v==='function'?v(states.get(key)):v)];},useRef:value=>refs[refCursor++]??={current:value},useEffect(){},useLayoutEffect(){},window:{location:{origin}},...overrides};
 const component=new Function('env','const {'+Object.keys(env).join(',')+'}=env;'+prefix+'return {accept,run,query,current,scope};};return '+file+';')(env),panel=component({api,session,project:{customerId:customer,revision:19,racks:[{id:rack,name:'Literal'}]},rackId:rack,lang:'en'});panel.scope.live=true;return {panel,api,states};
}
test('P05 stage cancellation is a terminal fence receipt, never treated as a staged file',async()=>{
 for(const file of ['InventoryClientImport','InventoryCsvImport']){const calls=[],h=await panelHarness(file,{ready:true},{inventoryToolsJournal:async(action)=>calls.push(action)}),ref={...context,kind:file==='InventoryClientImport'?'client':'csv',step:'stage',requestId:id(9),revision:7,originalSha256:hash,byteLength:20};await h.panel.accept({state:'cancelled',requestId:ref.requestId,operation:null},ref);assert.equal(h.states.get('receipt').cancelled,true);assert.equal(h.states.get('pending'),null);assert.deepEqual(calls,['remove']);}
});
test('P05 stale actor and same-actor authority replacement cannot publish a stage or receipt',async()=>{
 for(const file of ['InventoryClientImport','InventoryCsvImport'])for(const replacement of ['actor','csrf']){let writes=0;const h=await panelHarness(file,{ready:true},{inventoryToolsJournal:async()=>writes++});if(replacement==='actor')h.api.actorId=house;else h.api.csrf='rotated';await h.panel.accept({state:'cancelled',operation:null},{step:'stage'});assert.equal(writes,0);assert.equal(h.states.get('receipt'),null);}
});
test('P05 replacement cannot journal or POST until rescue, checkbox and exact literal all match the plan',async()=>{
 const plan={planId:id(60),customerId:customer,mode:'replace',customerRevision:19,systemhausRevision:7,sourcesSha256:hash,planSha256:hash,sources:[{stageId:stage,originalSha256:hash,mappingSha256:hash}]};
 for(const change of [{rescued:null},{confirmed:false},{literal:'replace customer inventory'},{rescued:{planId:id(61)}}]){const calls=[],h=await panelHarness('InventoryClientImport',{ready:true,mode:'replace',plan,houseRevision:7,confirmed:true,literal:'REPLACE CUSTOMER INVENTORY',rescued:{planId:plan.planId},...change},{inventoryClientReplaceAllowed:()=>true,inventoryToolsJournal:async()=>calls.push('journal'),sendInventoryClientImport:async()=>calls.push('POST')});await h.panel.run('commit');assert.deepEqual(calls,[]);assert.ok(h.states.get('error'));}
});
test('P05 client body includes target revision and original House IfMatch, while cancellation carries no source mapping',async()=>{
 const a=subject('inventory-client-import'),api=apiFor(),ref=a.prepareInventoryClientIntent(context,{step:'commit',mode:'replace',revision:7,customerRevision:19,sourcesSha256:hash,sources:[{stageId:stage,originalSha256:hash,mappingSha256:hash}],planId:id(60),planSha256:hash});let captured;
 api.sendMutation=async op=>{captured=op;throw Object.assign(Error('lost'),{uncertain:true});};await assert.rejects(a.sendInventoryClientImport(api,ref),/lost/);assert.equal(captured.path,'/customers/'+customer+'/imports/'+ref.planId+'/commit');assert.equal(captured.etag,'"7"');assert.deepEqual(JSON.parse(captured.body),{planSha256:hash,sourcesSha256:hash,customerRevision:19,confirmation:'REPLACE CUSTOMER INVENTORY'});
 api.sendMutation=async op=>{captured=op;return {state:'cancelled',customerId:customer,requestId:ref.requestId,operation:null};};assert.equal((await a.cancelInventoryClientImport(api,ref)).state,'cancelled');assert.equal(captured.requestId,ref.requestId);assert.equal(JSON.stringify(JSON.parse(captured.body)).includes('mapping'),false);
});
