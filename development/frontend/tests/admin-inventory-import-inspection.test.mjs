import test from 'node:test';
import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import {RackClickApi,ApiError} from '../src/api.ts';
import {inventoryImportWords} from '../src/admin-inventory-import-words.ts';
import {downloadInventoryImportOriginal,readInventoryImportStage} from '../src/admin-inventory-import.ts';
let adapter;
try{adapter=await import('../src/admin-inventory-import-inspection.ts');}catch(e){if(e.code!=='ERR_MODULE_NOT_FOUND')throw e;}
const subject=()=>{assert.ok(adapter,'P02 inspection adapter is absent');return adapter;};
const actor='12345678-1234-1234-1234-123456789abc',house='22345678-1234-1234-1234-123456789abc',stageId='32345678-1234-1234-1234-123456789abc';
const hash='a'.repeat(64),reference='b'.repeat(64),otherReference='c'.repeat(64);
const context={actorId:actor,houseId:house,origin:'https://rackclick.test'},stage={stageId,originalSha256:hash,byteLength:4096};
const json=value=>new Response(JSON.stringify(value),{headers:{'Content-Type':'application/json'}});
const apiFor=fn=>{const api=new RackClickApi(fn);api.actorId=actor;api.csrf='synthetic';return api;};
const record=(index=0)=>({index,sourceKey:'rc9rack:0',path:'$/p0:racks/i0/p2:ports/i'+index,collection:'ports',valueKind:'object',rawJson:'{"id":"p","id":"p"}',rawLength:19,rawTruncated:false,ids:[{field:'id',ordinal:0,rawJson:'"p"',rawLength:3,rawTruncated:false},{field:'id',ordinal:1,rawJson:'"p"',rawLength:3,rawTruncated:false}]});
const endpoint=(field='fp',ordinal=0)=>({field,ordinal,referenceKey:reference,rawReference:'"p"',referenceTruncated:false,uses:2,owners:2});
const connection=(index=2)=>({...record(index),collection:'conns',endpoints:[endpoint(),endpoint('tp',1)]});
const occupation=()=>({referenceKey:reference,sourceKey:'rc9project',rawReference:'"p"',referenceTruncated:false,uses:2,owners:2});
const page=(view='records',items=[record()],extra={})=>({kind:'inventoryImportInspection',inspectionVersion:1,...stage,normalization:'notApplied',view,offset:0,limit:25,total:items.length,nextOffset:null,parse:{validJson:true,code:null,lineNumber:null,bytePositionInLine:null},recordsComplete:true,rawTextLimit:8192,counts:{records:view==='records'?items.length:4,connections:view==='connections'?items.length:0,occupations:view==='occupations'?items.length:0},items,...extra});

test('inspection sends a protected closed GET and preserves duplicate IDs and both endpoints',async()=>{
 const {readInventoryImportInspection}=subject();let sent;
 const api=apiFor(async(url,init)=>{sent={url,init};return json(page('connections',[connection()]));});
 const value=await readInventoryImportInspection(api,context,stage,{view:'connections',offset:0,limit:25});
 assert.equal(sent.url,'/api/v1/imports/'+stageId+'/inspection?view=connections&offset=0&limit=25');
 assert.equal(sent.init.cache,'no-store');assert.equal(sent.init.redirect,'error');assert.equal(sent.init.credentials,'same-origin');assert.equal(sent.init.headers['X-RackClick-Actor'],actor);assert.equal(sent.init.headers['X-RackClick-CSRF'],'synthetic');
 assert.deepEqual(value.items[0].endpoints.map(e=>e.field),['fp','tp']);assert.equal(value.items[0].ids.length,2);
});
test('every page and every owner/use filter remain reachable without choosing an owner',async()=>{
 const {readInventoryImportInspection}=subject(),visited=[];
 const api=apiFor(async(url)=>{const u=new URL(url,context.origin),offset=Number(u.searchParams.get('offset')),view=u.searchParams.get('view');visited.push([view,offset,u.searchParams.get('reference')]);
  if(view==='occupations')return json(page(view,[occupation()]));
  const items=offset===0?Array.from({length:25},(_,i)=>view==='records'?record(i):connection(i)):Array.from({length:2},(_,i)=>view==='records'?record(25+i):connection(25+i));
  return json(page(view,items,{offset,total:27,nextOffset:offset===0?25:null,counts:{records:60,connections:28,occupations:1}}));});
 for(const view of ['records','connections']){let offset=0,all=[];do{const p=await readInventoryImportInspection(api,context,stage,{view,offset,limit:25,reference});all.push(...p.items);offset=p.nextOffset;}while(offset!==null);assert.deepEqual(all.map(r=>r.index),Array.from({length:27},(_,i)=>i));}
 assert.equal((await readInventoryImportInspection(api,context,stage,{view:'occupations',offset:0,limit:25})).items[0].owners,2);
 assert.deepEqual(visited,[['records',0,reference],['records',25,reference],['connections',0,reference],['connections',25,reference],['occupations',0,null]]);
});
test('malformed JSON stays pending with finite diagnostics and no invented records',async()=>{
 const {readInventoryImportInspection}=subject(),invalid=page('records',[],{total:0,parse:{validJson:false,code:'import_inspection_json_invalid',lineNumber:2,bytePositionInLine:4},counts:{records:0,connections:0,occupations:0}});
 const result=await readInventoryImportInspection(apiFor(async()=>json(invalid)),context,stage,{view:'records',offset:0,limit:25});assert.equal(result.parse.validJson,false);assert.deepEqual(result.items,[]);assert.equal(result.normalization,'notApplied');
});
test('response validation rejects mixed modes fingerprints shapes cursors and misleading truncation',async()=>{
 const {readInventoryImportInspection}=subject();
 for(const changed of [{originalSha256:otherReference},{stageId:house},{byteLength:2},{view:'connections'},{normalization:'applied'},{offset:1},{limit:50},{nextOffset:0},{total:2},{rawTextLimit:8193},{counts:{records:NaN,connections:2,occupations:1}},{extra:'private'},{items:[{...record(),secret:'private'}]},{items:[{...record(),rawTruncated:false,rawLength:40}]},{parse:{validJson:false,code:'x',lineNumber:Infinity,bytePositionInLine:0}}]){
  await assert.rejects(readInventoryImportInspection(apiFor(async()=>json(page('records',[record()],changed))),context,stage,{view:'records',offset:0,limit:25}),e=>e.code==='response_invalid',JSON.stringify(changed));
 }
 await assert.rejects(readInventoryImportInspection(apiFor(async()=>json(page('connections',[{...connection(),endpoints:[{...endpoint(),referenceKey:otherReference}]}]))),context,stage,{view:'connections',offset:0,limit:25,reference}),e=>e.code==='response_invalid');
});
test('closed query validation rejects unbounded or ambiguous requests before sending',async()=>{
 const {readInventoryImportInspection}=subject();let sent=0;const api=apiFor(async()=>{sent++;return json(page());});
 for(const query of [{view:'all',offset:0,limit:25},{view:'records',offset:-1,limit:25},{view:'records',offset:0,limit:51},{view:'records',offset:0,limit:1.5},{view:'records',offset:0,limit:25,reference:'x'},{view:'occupations',offset:0,limit:25,reference},{view:'records',offset:0,limit:25,unknown:true}])await assert.rejects(readInventoryImportInspection(api,context,stage,query),e=>e.code==='request_invalid');
 assert.equal(sent,0);
});
test('changed actor CSRF capabilities or cancelled authority discards a late protected response',async()=>{
 const {readInventoryImportInspection}=subject();
 for(const change of ['actor','csrf','current','abort']){let live=true;const controller=new AbortController();let api;api=apiFor(async()=>{if(change==='actor')api.actorId=house;if(change==='csrf')api.csrf='replacement';if(change==='current')live=false;if(change==='abort')controller.abort();return json(page());});
  await assert.rejects(readInventoryImportInspection(api,context,stage,{view:'records',offset:0,limit:25},{current:()=>live,signal:controller.signal}),e=>['actor_changed','inventory_import_inspection_cancelled'].includes(e.code));}
 for(const status of [401,403])await assert.rejects(readInventoryImportInspection(apiFor(async()=>jsonError(status)),context,stage,{view:'records',offset:0,limit:25}),e=>e.status===status);
 const mutable={...context};let api;api=apiFor(async()=>{mutable.actorId=house;api.actorId=house;return json(page());});await assert.rejects(readInventoryImportInspection(api,mutable,stage,{view:'records',offset:0,limit:25}),e=>e.code==='actor_changed');
});
const jsonError=status=>new Response(JSON.stringify({error:'forbidden'}),{status,headers:{'Content-Type':'application/json'}});
test('the original viewer preserves duplicate text BOM and all surrogate-safe pages without parsing JSON',async()=>{
 const {decodeInventoryImportOriginal,inventoryImportOriginalPage}=subject();
 const text='\ufeff{"same":1,"same":2,"html":"<img src=x onerror=alert(1)>"}'+ 'x'.repeat(8142)+'😀tail';
 const original=await decodeInventoryImportOriginal(new Blob([new TextEncoder().encode(text)]));assert.equal(original.mode,'text');assert.equal(original.bom,true);
 let offset=0,joined='';do{const p=inventoryImportOriginalPage(original,offset);assert.ok(p.content.length<=8192);assert.equal(/[\uD800-\uDBFF]$/.test(p.content),false);joined+=p.content;offset=p.nextOffset;}while(offset!==null);assert.equal(joined,text);assert.equal(joined.includes('"same":1,"same":2'),true);
 const edge=await decodeInventoryImportOriginal(new Blob(['x'.repeat(8191)+'😀z']));const first=inventoryImportOriginalPage(edge);assert.equal(first.nextOffset,8191);assert.equal(inventoryImportOriginalPage(edge,first.nextOffset).content,'😀z');
});
test('invalid UTF8 has a complete paginated hex view instead of replacement characters',async()=>{
 const {decodeInventoryImportOriginal,inventoryImportOriginalPage}=subject();const bytes=new Uint8Array(4100).fill(255);bytes[4099]=128;
 const original=await decodeInventoryImportOriginal(new Blob([bytes]));assert.equal(original.mode,'hex');let offset=0,total=0,pages=[];
 do{const p=inventoryImportOriginalPage(original,offset);pages.push(p.content);assert.ok(p.content.length<=8192);total+=p.endOffset-p.offset;offset=p.nextOffset;}while(offset!==null);assert.equal(total,4100);assert.equal(pages.length,3);assert.match(pages.at(-1),/ff ff ff 80$/);
});

async function inspectionHarness(fetcher,initial={},source=stage){
 let sourceText;try{sourceText=await readFile(new URL('../src/AdminInventoryImportInspection.jsx',import.meta.url),'utf8');}catch(e){if(e.code!=='ENOENT')throw e;}assert.ok(sourceText,'P02 real inspection component is absent');
 const words=(await import('../src/admin-inventory-import-inspection-words.ts')).inventoryImportInspectionWords;
 const start=sourceText.indexOf('export function AdminInventoryImportInspection('),end=sourceText.indexOf(' return <details data-import-inspection',start),prefix=sourceText.slice(start,end).replace('export function','function');assert.ok(end>start);
 const names=[...prefix.matchAll(/\[(\w+),\s*set\w+\]\s*=\s*useState/g)].map(m=>m[1]),states=new Map(Object.entries(initial)),refs=[],effects=[],errors=[];let cursor=0,refCursor=0,live=true;
 const api=apiFor(fetcher),env={ApiError,inventoryImportInspectionWords:words,...subject(),readInventoryImportStage,downloadInventoryImportOriginal,AbortController,useState:value=>{const name=names[cursor++];assert.ok(name);if(!states.has(name))states.set(name,value);return[states.get(name),v=>states.set(name,typeof v==='function'?v(states.get(name)):v)];},useRef:value=>refs[refCursor++]??={current:value},useLayoutEffect:fn=>effects.push(fn),useEffect(){}};
 const component=new Function('env','const {'+Object.keys(env).join(',')+'}=env;'+prefix+'return {load,showOriginal,scope,visible};};return AdminInventoryImportInspection;')(env);
 function render(securityKey='first',blocked=false){cursor=0;refCursor=0;effects.length=0;const value=component({api,context,source,securityKey,current:()=>live,blocked,lang:'en',onAuthorityError:e=>errors.push(e)});value.scope.live=true;return value;}
 return{render,states,errors,effects,api,invalidate:()=>{live=false;}};
}
test('real inspection handlers retain both links and clear protected records and text on forbidden',async()=>{
 let forbidden=false;const h=await inspectionHarness(async()=>forbidden?jsonError(403):json(page('connections',[connection(2),connection(3)])),{raw:{mode:'text',text:'private',bom:false,byteLength:7}});
 await h.render().load('connections',0,'');assert.equal(h.states.get('page').items.length,2);
 forbidden=true;await h.render().load('records',0,'');assert.equal(h.states.get('page'),null);assert.equal(h.states.get('raw'),null);assert.equal(h.states.get('busy'),false);assert.equal(h.errors[0].status,403);
});
test('real inspection scope replacement cancels a late result and parent blocking never latches loading',async()=>{
 let finish,entered;const started=new Promise(resolve=>{entered=resolve;}),h=await inspectionHarness(()=>new Promise(resolve=>{finish=resolve;entered();})),old=h.render(),pending=old.load('records',0,'');await started;h.render('replacement');h.effects[0]();finish(json(page()));await pending;assert.equal(h.states.get('page'),null);assert.equal(h.states.get('raw'),null);assert.equal(h.states.get('busy'),false);
 await h.render('replacement',true).load('records',0,'');assert.equal(h.states.get('busy'),false);
});
test('real original handler consumes the verified P01 blob while preserving malformed duplicate text',async()=>{
 const bytes=new TextEncoder().encode('{"id":1,"id":2,broken <img>'),sha=Buffer.from(await crypto.subtle.digest('SHA-256',bytes)).toString('hex');
 const h=await inspectionHarness(async(url)=>{assert.match(url,/\/original$/);return new Response(bytes,{headers:{'Content-Disposition':'attachment'}});},{},{...stage,originalSha256:sha,byteLength:bytes.length});await h.render().showOriginal();assert.equal(h.states.get('raw').text,'{"id":1,"id":2,broken <img>');assert.equal(h.states.get('busy'),false);
});
test('scope cleanup aborts the original P01 download transport and discards its late bytes',async()=>{
 const bytes=new TextEncoder().encode('{}'),sha=Buffer.from(await crypto.subtle.digest('SHA-256',bytes)).toString('hex');let entered,finish,signal;
 const started=new Promise(resolve=>{entered=resolve;}),h=await inspectionHarness(async(url,init)=>{signal=init.signal;entered();return new Promise(resolve=>{finish=()=>resolve(new Response(bytes,{headers:{'Content-Disposition':'attachment'}}));});},{},{...stage,originalSha256:sha,byteLength:2});
 const old=h.render(),cleanup=h.effects[0](),pending=old.showOriginal();await started;cleanup();h.render('replacement');h.effects[0]();finish();await pending;assert.equal(signal?.aborted,true);assert.equal(h.states.get('raw'),null);assert.equal(h.states.get('busy'),false);
});

// Invoke the real panel closures with persistent controlled hooks. No JSX or copy of run().
async function panelHarness(initial={},onInventoryChanged){
 const source=await readFile(new URL('../src/AdminInventoryImport.jsx',import.meta.url),'utf8'),start=source.indexOf('export function AdminInventoryImport('),end=source.indexOf(' return <details data-admin-inventory-import',start),prefix=source.slice(start,end).replace('export function','function');
 const names=[...prefix.matchAll(/\[(\w+),\s*set\w+\]\s*=\s*useState/g)].map(m=>m[1]);const states=new Map([['authorized',true],['ready',true],['busy',false],['confirm',true],...Object.entries(initial)]),refs=[],effects=[],events=[];let cursor=0,refCursor=0;
 const api=apiFor(async()=>assert.fail('stale commit reached transport')),session={user:{id:actor,houseId:house},permissions:{systemhausCapabilities:['systemhaus.manage','security.manage','customer.create','inventory.edit','reports.export']}};
 const env={ApiError,inventoryImportWords,inventoryImportInspectionWords:{en:{revisionChanged:'revision changed'}},inventoryDataWords:{en:{labels:{}}},inventoryImportAllowed:()=>true,useState:value=>{const name=names[cursor++];if(!states.has(name))states.set(name,value);return[states.get(name),v=>states.set(name,typeof v==='function'?v(states.get(name)):v)];},useRef:value=>refs[refCursor++]??={current:value},useEffect(){},useLayoutEffect:fn=>effects.push(fn),window:{location:{origin:context.origin}},inventoryImportIsRc9:()=>true,prepareInventoryImportIntent:()=>events.push('intent'),executeInventoryImport:async()=>events.push('send'),inventoryImportJournal:async(action)=>events.push(action)};
 const component=new Function('env','const {'+Object.keys(env).join(',')+'}=env;'+prefix+'return {run,scope,accept,stalePlan:typeof stalePlan===\'undefined\'?undefined:stalePlan};};return AdminInventoryImport;')(env);
 function render(revision){cursor=0;refCursor=0;effects.length=0;const value=component({api,session,lang:'en',revision,onInventoryChanged});value.scope.live=true;return value;}
 return{render,states,events,effects};
}
test('revision changes withdraw confirmation and reject even an obsolete commit handler without deleting its journal',async()=>{
 const plan={systemhausRevision:7,stageId,originalSha256:hash},checkpoint={step:'preview',requestId:stageId};const h=await panelHarness({plan,checkpoint}),old=h.render(7);h.render(8);await old.run('commit');assert.deepEqual(h.events,[]);
 // The revision effect only resets confirmation; the checkpoint remains queryable/resettable.
 h.effects.at(-1)?.();assert.equal(h.states.get('confirm'),false);assert.equal(h.states.get('checkpoint'),checkpoint);
});
test('a confirmed own commit receipt is not presented as a stale plan after its revision callback',async()=>{
 let finish,observed=false;const gate=new Promise(resolve=>{finish=resolve;}),receipt={kind:'inventoryImport',operationId:stageId,systemhausRevision:8};
 const h=await panelHarness({plan:{systemhausRevision:7}},async value=>{assert.equal(value,receipt);observed=true;assert.equal(h.render(value.systemhausRevision).stalePlan,false);await gate;});const accepting=h.render(7).accept(receipt,{step:'commit'});assert.equal(observed,true);assert.equal(h.states.get('receipt'),receipt);finish();await accepting;
});
