import test from 'node:test';
import assert from 'node:assert/strict';
import {RackClickApi} from '../src/api.ts';
import {readFile} from 'node:fs/promises';
import * as customerAdapter from '../src/inventory-json-export.ts';
import {inventoryJsonExportWords} from '../src/inventory-json-export-words.ts';
let adapter,journal;
try { adapter=await import('../src/inventory-rack-json-export.ts'); } catch(e) { if(e.code!=='ERR_MODULE_NOT_FOUND')throw e; }
try { journal=await import('../src/inventory-json-export-journal.ts'); } catch(e) { if(e.code!=='ERR_MODULE_NOT_FOUND')throw e; }
const subject=()=>{assert.ok(adapter,'P03 rack export adapter absent');return adapter;};
const storageSubject=()=>{assert.ok(journal,'P03 export reference journal absent');return journal;};
const id=n=>'10000000-0000-4000-8000-'+String(n).padStart(12,'0'),actor=id(1),customer=id(2),rack=id(3),house=id(20);
const context={origin:'https://rackclick.test',houseId:house,actorId:actor,customerId:customer,scope:'rack',rackId:rack};
const apiFor=()=>{const api=new RackClickApi();api.actorId=actor;api.csrf='synthetic';return api;};
const intent=(extra={})=>({...context,revision:7,requestId:id(21),...extra});
function inventory(){return {sites:[],buildings:[],rooms:[],racks:[{id:rack,name:'Literal Ω <img>',roomId:null,location:'',sizeU:42,properties:{extension:{literal:'=text'}}}],devices:[{id:id(4),kind:'rackEquipment',rackId:rack,roomId:null,name:'Device',sizeU:1,sortOrder:0,poeBudget:null,hardwareProfileKey:null,mountParentId:null,mountSlotKey:null,properties:{notes:'text'}}],portGroups:[{id:id(5),deviceId:id(4),type:'rj45',name:'LAN',prefix:'',sortOrder:0}],ports:[{id:id(6),deviceId:id(4),groupId:id(5),type:'rj45',gn:1,sortOrder:0,label:'P1',status:'free',poe:false,watts:null,color:null,face:'front',powerRole:'unspecified',properties:{}}],connections:[]};}
async function result(operation,change=()=>{},receipt=()=>{}){
 const document={formatVersion:1,kind:'RackClickInventoryRack',scope:'rack',customerId:customer,rackId:rack,revision:7,closure:'connectedComponentV1',inventory:inventory()};change(document);
 const bytes=new TextEncoder().encode(JSON.stringify(document));
 const data={kind:'inventoryRackExport',customerId:customer,rackId:rack,revision:7,requestId:operation.requestId,operationId:id(8),archive:{format:'RackClickInventoryRack-v'+document.formatVersion,scope:'rack',filename:`rackclick-rack-${rack}-r7.json`,contentType:'application/json; charset=utf-8',encoding:'utf-8',rowCount:Object.values(document.inventory).reduce((n,v)=>n+v.length,0),byteLength:bytes.length,sha256:Buffer.from(await crypto.subtle.digest('SHA-256',bytes)).toString('hex'),contentBase64:Buffer.from(bytes).toString('base64')}};receipt(data);return data;
}
test('rack intention binds customer rack revision and closed scope without browser inventory',()=>{
 const api=apiFor(),operation=subject().prepareInventoryRackJsonExport(api,actor,customer,rack,7);
 assert.deepEqual(JSON.parse(operation.body),{formatVersion:1,scope:'rack'});assert.equal(operation.rackId,rack);assert.equal(operation.revision,7);assert.ok(Object.isFrozen(operation));
 for(const [a,c,r,v] of [[house,customer,rack,7],[actor,'no',rack,7],[actor,customer,'no',7],[actor,customer,rack,0],[actor,customer,rack,Number.MAX_SAFE_INTEGER+1]])assert.throws(()=>subject().prepareInventoryRackJsonExport(api,a,c,r,v));
});
test('rack archive validates exact bytes preserves UUID values and connected empty rack',async()=>{
 const operation=subject().prepareInventoryRackJsonExport(apiFor(),actor,customer,rack,7),data=await result(operation);
 const value=await subject().validateInventoryRackJsonExport(data,operation);assert.equal(value.document.inventory.racks[0].name,'Literal Ω <img>');assert.equal(value.document.closure,'connectedComponentV1');assert.equal(value.document.inventory.ports[0].id,id(6));assert.equal(Buffer.from(value.bytes).toString('base64'),data.archive.contentBase64);
 const empty=await subject().validateInventoryRackJsonExport(await result(operation,d=>{d.inventory.devices=[];d.inventory.portGroups=[];d.inventory.ports=[];}),operation);assert.equal(empty.document.inventory.racks.length,1);
});
test('receipt or document identities scope closure filename length and hash cannot be substituted',async()=>{
 const operation=subject().prepareInventoryRackJsonExport(apiFor(),actor,customer,rack,7),data=await result(operation);
 for(const alter of [d=>d.kind='inventoryExport',d=>d.rackId=id(99),d=>d.customerId=id(99),d=>d.revision++,d=>d.requestId=id(99),d=>d.archive.scope='customer',d=>d.archive.byteLength++,d=>d.archive.rowCount++,d=>d.archive.sha256='0'.repeat(64),d=>d.archive.filename='../escape',d=>d.archive.byteLength=4194305,d=>d.archive.contentBase64='bad!',d=>d.archive.extra=true]){const bad=structuredClone(data);alter(bad);await assert.rejects(subject().validateInventoryRackJsonExport(bad,operation),e=>e.code==='response_invalid');}
 for(const alter of [d=>d.rackId=id(99),d=>d.closure='guessByName',d=>d.scope='customer',d=>d.app_session=[],d=>d.inventory.racks=[],d=>d.inventory.ports.push({...d.inventory.ports[0]}),d=>d.inventory.connections.push({id:id(9),fromPortId:id(6),toPortId:id(99),note:'',color:null,patch:'none',createdAt:'2026-01-01T00:00:00Z',properties:{}})])await assert.rejects(subject().validateInventoryRackJsonExport(await result(operation,alter),operation),e=>e.code==='response_invalid');
});
test('connected cross-rack context remains explicit; disconnected rack is rejected',async()=>{
 const operation=subject().prepareInventoryRackJsonExport(apiFor(),actor,customer,rack,7);
 const withConnection=d=>{d.inventory.racks.push({...d.inventory.racks[0],id:id(10),name:'Other rack'});d.inventory.devices.push({...d.inventory.devices[0],id:id(11),rackId:id(10)});d.inventory.portGroups.push({...d.inventory.portGroups[0],id:id(12),deviceId:id(11)});d.inventory.ports.push({...d.inventory.ports[0],id:id(13),deviceId:id(11),groupId:id(12)});d.inventory.connections.push({id:id(14),fromPortId:id(6),toPortId:id(13),note:'cross rack literal',color:null,patch:'none',createdAt:'2026-01-01T00:00:00Z',properties:{}});};
 const valid=await subject().validateInventoryRackJsonExport(await result(operation,withConnection),operation);assert.equal(valid.document.inventory.connections[0].toPortId,id(13));assert.equal(valid.document.inventory.racks.length,2);
 await assert.rejects(subject().validateInventoryRackJsonExport(await result(operation,d=>{withConnection(d);d.inventory.connections=[];}),operation),e=>e.code==='response_invalid');
});
test('connected room device keeps room hierarchy and v2 feature profile without inventing rack membership',async()=>{
 const operation=subject().prepareInventoryRackJsonExport(apiFor(),actor,customer,rack,7);
 const data=await result(operation,d=>{d.formatVersion=2;d.features=['internalTopologyV1'];d.inventory.sites.push({id:id(30),name:'S',properties:{}});d.inventory.buildings.push({id:id(31),siteId:id(30),name:'B',properties:{}});d.inventory.rooms.push({id:id(32),buildingId:id(31),name:'R',properties:{}});d.inventory.devices.push({...d.inventory.devices[0],id:id(33),kind:'dose',roomId:id(32),rackId:null,sizeU:null});d.inventory.portGroups.push({...d.inventory.portGroups[0],id:id(34),deviceId:id(33)});d.inventory.ports.push({...d.inventory.ports[0],id:id(35),groupId:id(34),deviceId:id(33)});d.inventory.connections.push({id:id(36),fromPortId:id(6),toPortId:id(35),note:'wall',color:null,patch:'none',createdAt:'2026-01-01T00:00:00Z',properties:{}});});
 const value=await subject().validateInventoryRackJsonExport(data,operation);assert.equal(value.document.inventory.devices[1].rackId,null);assert.equal(value.document.inventory.rooms[0].id,id(32));assert.equal(value.result.archive.format,'RackClickInventoryRack-v2');
});
for(let depth=1;depth<=3;depth++)test('rack component refuses unreferenced hierarchy depth '+depth+' with valid graph and matching hash',async()=>{
 const operation=subject().prepareInventoryRackJsonExport(apiFor(),actor,customer,rack,7);assert.equal((await subject().validateInventoryRackJsonExport(await result(operation),operation)).document.inventory.sites.length,0);
 await assert.rejects(subject().validateInventoryRackJsonExport(await result(operation,d=>{d.inventory.sites.push({id:id(40),name:'Unrelated site',properties:{}});if(depth>=2)d.inventory.buildings.push({id:id(41),siteId:id(40),name:'Unrelated building',properties:{}});if(depth>=3)d.inventory.rooms.push({id:id(42),buildingId:id(41),name:'Unrelated room',properties:{}});}),operation),e=>e.code==='response_invalid');
});
test('send and recovery use bound endpoint and headers; notRecorded never resends',async()=>{
 const api=apiFor(),operation=subject().prepareInventoryRackJsonExport(api,actor,customer,rack,7),data=await result(operation),calls=[];
 api.request=async(path,init)=>{calls.push({path,init});return {data:path.includes('/operations/')?{state:'committed',customerId:customer,rackId:rack,requestId:operation.requestId,operation:data}:data};};
 assert.deepEqual((await subject().sendInventoryRackJsonExport(api,operation)).result,data);assert.equal(calls[0].path,`/customers/${customer}/racks/${rack}/exports/inventory-json`);assert.equal(calls[0].init.headers['If-Match'],'"7"');assert.equal(calls[0].init.headers['Idempotency-Key'],operation.requestId);assert.equal(calls[0].init.headers['X-RackClick-CSRF'],'synthetic');assert.deepEqual((await subject().recoverInventoryRackJsonExport(api,operation)).result,data);
 api.request=async(path,init)=>{assert.equal(init.method,undefined);return {data:{state:'notRecorded',customerId:customer,rackId:rack,requestId:operation.requestId,operation:null}};};assert.equal(await subject().recoverInventoryRackJsonExport(api,operation),null);
 api.request=async()=>({data:{state:'committed',customerId:customer,rackId:id(99),requestId:operation.requestId,operation:data}});await assert.rejects(subject().recoverInventoryRackJsonExport(api,operation));
});
test('actor or same-actor authority replacement during validation cannot return protected bytes',async()=>{
 const api=apiFor(),operation=subject().prepareInventoryRackJsonExport(api,actor,customer,rack,7),data=await result(operation);
 api.request=async()=>{api.actorId=house;return {data};};await assert.rejects(subject().sendInventoryRackJsonExport(api,operation),e=>e.code==='actor_changed');api.actorId=actor;
 api.request=async()=>{api.csrf='replacement';return {data};};await assert.rejects(subject().sendInventoryRackJsonExport(api,operation),e=>e.code==='actor_changed');
});
function journalStorage(){const records=new Map();let initialized=false;const db={close(){},createObjectStore(){},transaction(){let aborted=false;const tx={abort(){aborted=true;queueMicrotask(()=>tx.onabort?.());},objectStore(){return {get(key){const request={};queueMicrotask(()=>{request.result=records.get(key);request.onsuccess?.();queueMicrotask(()=>{if(!aborted)tx.oncomplete?.();});});return request;},put(row){records.set(row.key,structuredClone(row));},delete(key){records.delete(key);},openCursor(range){const request={},rows=[...records.entries()].filter(([key])=>key>=range.lower&&key<=range.upper).sort(([a],[b])=>a.localeCompare(b));let index=0;const next=()=>queueMicrotask(()=>{if(aborted)return;request.result=index<rows.length?{value:rows[index++][1],continue:next}:null;request.onsuccess?.();if(request.result===null)queueMicrotask(()=>{if(!aborted)tx.oncomplete?.();});});next();return request;}};}};return tx;}};return {records,open(){const request={result:db};queueMicrotask(()=>{if(!initialized){initialized=true;request.onupgradeneeded?.();}request.onsuccess?.();});return request;}};}
test('journal stores only closed opaque reference and separates origin house actor customer scope rack',async()=>{
 const s=storageSubject(),prior=globalThis.indexedDB,storage=journalStorage();globalThis.indexedDB=storage;
 try{assert.equal(s.validInventoryExportReference(intent()),true);for(const field of ['body','contentBase64','name','password','csrf','inventory'])assert.equal(s.validInventoryExportReference({...intent(),[field]:'forbidden'}),false);await s.inventoryJsonExportJournal('write',context,intent());assert.deepEqual(await s.inventoryJsonExportJournal('read',context),intent());
  for(const other of [{...context,origin:'https://another.test'},{...context,houseId:actor},{...context,actorId:house},{...context,customerId:house},{...context,scope:'customer',rackId:null},{...context,rackId:house}])assert.equal(await s.inventoryJsonExportJournal('read',other),null);
  const saved=JSON.stringify([...storage.records.values()]);for(const x of ['contentBase64','password','csrf','synthetic','inventory":'])assert.equal(saved.includes(x),false);
 }finally{if(prior===undefined)delete globalThis.indexedDB;else globalThis.indexedDB=prior;}
});
test('journal CAS preserves different and corrupt references rather than replacing or removing them',async()=>{
 const s=storageSubject(),prior=globalThis.indexedDB,storage=journalStorage();globalThis.indexedDB=storage;
 try{await s.inventoryJsonExportJournal('write',context,intent());const other=intent({requestId:id(22)});await assert.rejects(s.inventoryJsonExportJournal('write',context,other),e=>e.code==='inventory_export_storage');await assert.rejects(s.inventoryJsonExportJournal('remove',context,other),e=>e.code==='inventory_export_storage');assert.deepEqual(await s.inventoryJsonExportJournal('read',context),intent());await s.inventoryJsonExportJournal('remove',context,intent());assert.equal(await s.inventoryJsonExportJournal('read',context),null);
  await s.inventoryJsonExportJournal('write',context,intent());[...storage.records.values()][0].reference.contentBase64='do not erase';await assert.rejects(s.inventoryJsonExportJournal('read',context),e=>e.code==='inventory_export_storage');await assert.rejects(s.inventoryJsonExportJournal('write',context,other),e=>e.code==='inventory_export_storage');assert.equal([...storage.records.values()][0].reference.contentBase64,'do not erase');
 }finally{if(prior===undefined)delete globalThis.indexedDB;else globalThis.indexedDB=prior;}
});
test('bounded saved-rack list reads only the current origin house actor customer and survives deleted rack',async()=>{
 const s=storageSubject();assert.equal(typeof s.inventoryRackExportReferences,'function');const prior=globalThis.indexedDB,priorRange=globalThis.IDBKeyRange,storage=journalStorage();globalThis.indexedDB=storage;globalThis.IDBKeyRange={bound:(lower,upper)=>({lower,upper})};
 try{await s.inventoryJsonExportJournal('write',context,intent());for(const other of [{...context,origin:'https://other.test'},{...context,actorId:house},{...context,houseId:actor},{...context,customerId:house},{...context,scope:'customer',rackId:null}])await s.inventoryJsonExportJournal('write',other,{...other,revision:7,requestId:id(22)});const listContext={origin:context.origin,houseId:house,actorId:actor,customerId:customer};const refs=await s.inventoryRackExportReferences(listContext);assert.deepEqual(refs,[intent()]);assert.equal(Object.hasOwn(refs[0],'name'),false);assert.equal(refs[0].rackId,rack);assert.deepEqual(Object.keys(refs[0]).sort(),Object.keys(intent()).sort());assert.equal(storage.records.size,6);
  const own=[...storage.records.values()].find(r=>r.reference.requestId===id(21));own.reference.contentBase64='must preserve';await assert.rejects(s.inventoryRackExportReferences(listContext),e=>e.code==='inventory_export_storage');assert.equal(own.reference.contentBase64,'must preserve');
 }finally{if(prior===undefined)delete globalThis.indexedDB;else globalThis.indexedDB=prior;if(priorRange===undefined)delete globalThis.IDBKeyRange;else globalThis.IDBKeyRange=priorRange;}
});
test('saved-rack list refuses more than 1000 records without truncating or modifying references',async()=>{
 const s=storageSubject();assert.equal(typeof s.inventoryRackExportReferences,'function');const prior=globalThis.indexedDB,priorRange=globalThis.IDBKeyRange,storage=journalStorage();globalThis.indexedDB=storage;globalThis.IDBKeyRange={bound:(lower,upper)=>({lower,upper})};
 try{for(let n=0;n<1001;n++){const ref=intent({rackId:id(n+100),requestId:id(n+2000)}),key=JSON.stringify([ref.origin,ref.houseId,ref.actorId,ref.customerId,ref.scope,ref.rackId]);storage.records.set(key,{key,reference:ref});}await assert.rejects(s.inventoryRackExportReferences({origin:context.origin,houseId:house,actorId:actor,customerId:customer}),e=>e.code==='inventory_export_storage');assert.equal(storage.records.size,1001);}finally{if(prior===undefined)delete globalThis.indexedDB;else globalThis.indexedDB=prior;if(priorRange===undefined)delete globalThis.IDBKeyRange;else globalThis.IDBKeyRange=priorRange;}
});
test('journal failure or authority rotation prevents POST; confirmed write precedes a single send',async()=>{
 const s=storageSubject(),api=apiFor(),events=[];
 await assert.rejects(s.executeInventoryExport(api,intent(),{write:async()=>{events.push('write');throw Error('disk');},pending:()=>events.push('pending'),send:async()=>events.push('POST')}),/disk/);assert.deepEqual(events,['write']);
 events.length=0;await assert.rejects(s.executeInventoryExport(api,intent(),{write:async()=>{events.push('write');api.csrf='replacement';},pending:()=>events.push('pending'),send:async()=>events.push('POST')}),e=>e.code==='actor_changed');assert.deepEqual(events,['write']);
 events.length=0;await s.executeInventoryExport(api,intent(),{write:async()=>events.push('write'),pending:()=>events.push('pending'),send:async()=>events.push('POST')});assert.deepEqual(events,['write','pending','POST']);
});
test('rack native versions are accepted by import UI without inventing RC9 destination fields',async()=>{
 subject();const {inventoryImportFormats,inventoryImportIsRc9}=await import('../src/admin-inventory-import.ts');for(const f of ['RackClickInventoryRack-v1','RackClickInventoryRack-v2']){assert.ok(inventoryImportFormats.includes(f));assert.equal(inventoryImportIsRc9(f),false);}
});
test('journal reconstruction restores only fixed request body and UUID metadata for either scope',()=>{
 const s=storageSubject(),rackOperation=s.inventoryExportOperation(intent());assert.equal(rackOperation.body,'{"formatVersion":1,"scope":"rack"}');assert.equal(rackOperation.rackId,rack);assert.ok(Object.isFrozen(rackOperation));
 const ctx={...context,scope:'customer',rackId:null},ref=s.inventoryExportReference(ctx,{actorId:actor,customerId:customer,revision:7,requestId:id(21)}),operation=s.inventoryExportOperation(ref);assert.equal(operation.body,'{"formatVersion":1,"scope":"customer"}');assert.equal(Object.hasOwn(operation,'rackId'),false);assert.throws(()=>s.inventoryExportReference(ctx,{actorId:actor,customerId:customer,rackId:rack,revision:7,requestId:id(21)}));
});
test('rack download requires current read and transfer grant and preserves confirmed bytes and filename',async()=>{
 const api=apiFor(),operation=subject().prepareInventoryRackJsonExport(api,actor,customer,rack,7),value=await subject().validateInventoryRackJsonExport(await result(operation),operation),session={user:{id:actor},permissions:{systemhausCapabilities:[],customers:[{customerId:customer,capabilities:['inventory.read']}]}};
 const previous={create:URL.createObjectURL,revoke:URL.revokeObjectURL,document:globalThis.document,timer:globalThis.setTimeout};let blob,link,clicked=false,removed=false,revoked=false;
 URL.createObjectURL=value=>{blob=value;return 'blob:synthetic';};URL.revokeObjectURL=()=>{revoked=true;};globalThis.setTimeout=fn=>{fn();return 0;};globalThis.document={body:{appendChild(){}},createElement(){link={click(){clicked=true;},remove(){removed=true;}};return link;}};
 try{assert.throws(()=>subject().downloadInventoryRackJsonExport(value,api,session,customer,rack),e=>e.code==='forbidden');assert.equal(blob,undefined);session.permissions.customers[0].capabilities.push('reports.export');assert.throws(()=>subject().downloadInventoryRackJsonExport(value,api,session,customer,id(99)),e=>e.code==='forbidden');subject().downloadInventoryRackJsonExport(value,api,session,customer,rack);assert.equal(Buffer.from(await blob.arrayBuffer()).toString('base64'),value.result.archive.contentBase64);assert.equal(link.download,value.result.archive.filename);assert.ok(clicked&&removed&&revoked);}finally{URL.createObjectURL=previous.create;URL.revokeObjectURL=previous.revoke;globalThis.setTimeout=previous.timer;if(previous.document===undefined)delete globalThis.document;else globalThis.document=previous.document;}
});
async function panelHarness(initial={},overrides={},props={}){
 const source=await readFile(new URL('../src/InventoryJsonExport.jsx',import.meta.url),'utf8'),start=source.indexOf('export function InventoryJsonExport('),end=source.indexOf(' if(!allowed)return null;',start);assert.ok(start>=0&&end>start);
 const prefix=source.slice(start,end).replace('export function','function'),stateNames=[...prefix.matchAll(/\[(\w+),\s*set\w+\]\s*=\s*useState/g)].map(m=>m[1]);
 const states=new Map([['expanded',true],['ack',true],['ready',true],['busy',false],...Object.entries(initial)]),effects=[],refs=[];let cursor=0,refCursor=0;
 const useState=initial=>{const key=stateNames[cursor++];assert.ok(key);if(!states.has(key))states.set(key,initial);return [states.get(key),v=>states.set(key,typeof v==='function'?v(states.get(key)):v)];};
 const api=apiFor(),session={user:{id:actor,houseId:house},csrf:'synthetic',permissions:{systemhausCapabilities:['inventory.read','reports.export'],customers:[{customerId:customer,capabilities:['inventory.read','reports.export']}]}};
 const env={...customerAdapter,...subject(),...storageSubject(),ApiError:(await import('../src/api.ts')).ApiError,useState,useRef:v=>refs[refCursor++]??={current:v},useEffect:fn=>effects.push(fn),useLayoutEffect:fn=>effects.push(fn),inventoryJsonExportWords,inventoryRackJsonExportWords:{en:inventoryJsonExportWords.en},window:{location:{origin:context.origin},addEventListener(){},removeEventListener(){}},...overrides};
 const component=new Function('env','const {'+Object.keys(env).join(',')+'}=env;'+prefix+'return {run,download,closeConfirmed:typeof closeConfirmed==="function"?closeConfirmed:null,scope:typeof scope==="object"?scope:null,historicalMessage:typeof historicalMessage==="string"?historicalMessage:null};};return InventoryJsonExport;')(env);
 const panel=component({api,session,project:{customerId:customer,revision:7,racks:[{id:rack,name:'Literal'}]},lang:'en',rackId:rack,...props});if(panel.scope)panel.scope.live=true;return {panel,api,session,states,effects};
}
test('component mount restores a stored reference with GET only and no automatic POST',async()=>{
 const operation=subject().prepareInventoryRackJsonExport(apiFor(),actor,customer,rack,7),data=await result(operation),calls=[];
 const reference={...context,revision:7,requestId:operation.requestId};
 const h=await panelHarness({}, {inventoryJsonExportJournal:async(action)=>{calls.push(action);assert.equal(action,'read');return reference;},recoverInventoryRackJsonExport:async(api,op)=>{calls.push('GET');assert.equal(op.requestId,reference.requestId);return subject().validateInventoryRackJsonExport(data,op);},sendInventoryRackJsonExport:async()=>assert.fail('reload must never POST')});
 h.effects.forEach(fn=>fn());for(let i=0;i<20&&!h.states.get('confirmed');i++)await new Promise(r=>setTimeout(r,5));
 assert.deepEqual(calls,['read','GET']);assert.equal(h.states.get('confirmed').result.requestId,reference.requestId);assert.deepEqual(h.states.get('checkpoint'),reference);
});
test('component cannot POST when durable reference fails; late actor change clears protected UI',async()=>{
 let sends=0;const send=async()=>{sends++;throw Error('POST should not occur');};const h=await panelHarness({}, {inventoryJsonExportJournal:async()=>{throw Error('disk');},sendInventoryRackJsonExport:send,sendInventoryJsonExport:send});await h.panel.run('send');assert.equal(sends,0);assert.ok(h.states.get('error'));
 const h2=await panelHarness({}, {inventoryJsonExportJournal:async()=>{},sendInventoryRackJsonExport:async(api)=>{api.actorId=house;throw {code:'actor_changed',status:409};}});await h2.panel.run('send');assert.equal(h2.states.get('confirmed'),null);assert.equal(h2.states.get('pending'),null);assert.equal(h2.panel.scope.invalid,true);
});
test('confirmed reference is not forgotten if CAS cleanup fails',async()=>{
 const operation=subject().prepareInventoryRackJsonExport(apiFor(),actor,customer,rack,7),value=await subject().validateInventoryRackJsonExport(await result(operation),operation),reference={...context,revision:7,requestId:operation.requestId};
 const h=await panelHarness({confirmed:{...value,operation},checkpoint:reference},{inventoryJsonExportJournal:async(action)=>{assert.equal(action,'remove');throw Error('CAS');}});assert.equal(typeof h.panel.closeConfirmed,'function');await h.panel.closeConfirmed();assert.equal(h.states.get('confirmed').result.requestId,reference.requestId);assert.deepEqual(h.states.get('checkpoint'),reference);assert.ok(h.states.get('error'));
});
test('historical selection cannot silently retrieve a replacement request in the same rack context',async()=>{
 let gets=0;const h=await panelHarness({}, {inventoryJsonExportJournal:async()=>intent({requestId:id(22)}),recoverInventoryRackJsonExport:async()=>{gets++;return null;}},{expectedRequestId:id(21)});h.effects.forEach(fn=>fn());for(let n=0;n<10&&!h.states.get('error');n++)await new Promise(r=>setTimeout(r,5));assert.equal(gets,0);assert.equal(h.states.get('ready'),false);assert.equal(h.states.get('error').code,'inventory_export_storage');
});
test('historical receipt displays both source and current revision next to its actions',async()=>{
 const operation=subject().prepareInventoryRackJsonExport(apiFor(),actor,customer,rack,7),value=await subject().validateInventoryRackJsonExport(await result(operation),operation),reference={...context,revision:7,requestId:operation.requestId};
 const h=await panelHarness({confirmed:{...value,operation},checkpoint:reference},{},{project:{customerId:customer,revision:8,racks:[{id:rack,name:'Literal'}]}});assert.equal(typeof h.panel.historicalMessage,'string');assert.match(h.panel.historicalMessage,/7/);assert.match(h.panel.historicalMessage,/8/);
});
async function recoveryPanelHarness(overrides={}){
 const source=await readFile(new URL('../src/InventoryRackJsonExport.jsx',import.meta.url),'utf8'),start=source.indexOf('export function InventoryRackJsonExport('),end=source.indexOf('return <',start);assert.ok(start>=0&&end>start);
 const prefix=source.slice(start,end).replace('export function','function'),stateNames=[...prefix.matchAll(/\[(\w+),\s*set\w+\]\s*=\s*useState/g)].map(m=>m[1]),states=new Map(),refs=[],effects=[];let cursor=0,refCursor=0;
 const api=apiFor(),session={user:{id:actor,houseId:house},csrf:'synthetic',permissions:{systemhausCapabilities:[],customers:[{customerId:customer,capabilities:['inventory.read','reports.export']}]}},props={api,session,project:{customerId:customer,revision:8,racks:[]},rackId:null,lang:'en'};
 const env={...customerAdapter,...storageSubject(),ApiError:(await import('../src/api.ts')).ApiError,useState:initial=>{const key=stateNames[cursor++];assert.ok(key);if(!states.has(key))states.set(key,initial);return [states.get(key),v=>states.set(key,typeof v==='function'?v(states.get(key)):v)];},useRef:v=>refs[refCursor++]??={current:v},useLayoutEffect:fn=>effects.push(fn),useEffect:fn=>effects.push(fn),inventoryRackJsonExportWords:{en:inventoryJsonExportWords.en},window:{location:{origin:context.origin}},...overrides};
 const component=new Function('env','const {'+Object.keys(env).join(',')+'}=env;'+prefix+'return {refreshSaved:typeof refreshSaved==="function"?refreshSaved:null,selectSaved:typeof selectSaved==="function"?selectSaved:null,effectiveRackId:typeof effectiveRackId==="string"?effectiveRackId:null};};return InventoryRackJsonExport;')(env);
 const render=()=>{cursor=0;refCursor=0;return component(props);};return {render,states,effects,api,props};
}
test('recovery selector remains available without a rack and requires manual own-reference selection',async()=>{
 let reads=0;const h=await recoveryPanelHarness({inventoryRackExportReferences:async(ctx)=>{reads++;assert.deepEqual(ctx,{origin:context.origin,houseId:house,actorId:actor,customerId:customer});return [intent()];}}),panel=h.render();assert.equal(typeof panel.refreshSaved,'function');h.effects.forEach(fn=>fn());for(let n=0;n<10&&!h.states.get('references')?.length;n++)await new Promise(r=>setTimeout(r,5));assert.equal(reads,1);assert.equal(h.states.get('selected'),null);assert.equal(h.render().effectiveRackId,null);h.states.set('choice',id(21));h.render().selectSaved();assert.equal(h.states.get('selected').rackId,rack);assert.equal(h.render().effectiveRackId,rack);
});
