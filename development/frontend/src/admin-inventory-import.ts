import {ApiError, allows, type RackClickApi, type Session} from './api.ts';
import {INVENTORY_ARCHIVE_MAX_BYTES, inventoryDataCountKeys, type InventoryDataContext, type InventoryDataFile} from './admin-inventory-data.ts';
import {validPrivateTemplateName} from './private-templates.ts';

export const inventoryImportFormats=['rc9-project-0.8','rc9-rack-0.8-rack','rc9-rack-legacy','RackClickInventoryBackup-v1','RackClickInventoryBackup-v2','RackClickInventoryBackup-v3','RackClickInventory-v1','RackClickInventory-v2','RackClickInventory-v3','RackClickInventoryRack-v1','RackClickInventoryRack-v2','unsupported'] as const;
export type ImportSource={sourceKey:string;name:string;customerName:string;site:string;building:string;room:string};
export type ImportMapping={customers:{key:string;name:string;documentSource?:string}[];assignments:{sourceKey:string;customerKey:string;site?:string;building?:string;room?:string;rackName?:string}[]};
export type InventoryImportIntent=InventoryDataContext & {requestId:string;step:'stage'|'preview'|'commit';revision:number;originalSha256:string;byteLength?:number;stageId?:string;mappingSha256?:string;planId?:string;planSha256?:string};
const uuid=(v:unknown):v is string=>typeof v==='string'&&/^[a-f0-9]{8}(-[a-f0-9]{4}){3}-[a-f0-9]{12}$/.test(v)&&v!=='00000000-0000-0000-0000-000000000000';
const hash=(v:unknown):v is string=>typeof v==='string'&&/^[a-f0-9]{64}$/.test(v);
const positive=(v:unknown):v is number=>Number.isSafeInteger(v)&&(v as number)>0&&(v as number)<Number.MAX_SAFE_INTEGER;
const text=(v:unknown):v is string=>typeof v==='string'&&v.length<=INVENTORY_ARCHIVE_MAX_BYTES;
const name=(v:unknown):v is string=>text(v)&&v.length<=200&&validPrivateTemplateName(v);
const key=(v:unknown):v is string=>typeof v==='string'&&/^[A-Za-z0-9_.:-]{1,128}$/.test(v);
const exact=(v:any,keys:string[])=>v&&typeof v==='object'&&!Array.isArray(v)&&Object.keys(v).sort().join()===keys.sort().join();
const validOrigin=(v:unknown)=>{try {const u=new URL(v as string);return ['http:','https:'].includes(u.protocol)&&u.origin===v;}catch{return false;}};
const contextValid=(v:any):v is InventoryDataContext=>v&&uuid(v.actorId)&&uuid(v.houseId)&&validOrigin(v.origin);
const same=(a:InventoryDataContext,b:InventoryDataContext)=>a.actorId===b.actorId&&a.houseId===b.houseId&&a.origin===b.origin;
function requireContext(api:RackClickApi,context:InventoryDataContext,intent?:InventoryImportIntent,uncertain=false){if(!contextValid(context)||api.actorId!==context.actorId||intent&&!same(intent,context))throw new ApiError(409,'actor_changed',uncertain);}
function captureAuthority(api:RackClickApi,context:InventoryDataContext,intent:InventoryImportIntent){const csrf=api.csrf;requireContext(api,context,intent);return ()=>{requireContext(api,context,intent);if(api.csrf!==csrf)throw new ApiError(409,'actor_changed');};}
const countsValid=(v:any)=>exact(v,[...inventoryDataCountKeys])&&inventoryDataCountKeys.every(k=>Number.isSafeInteger(v[k])&&v[k]>=0)&&Number.isSafeInteger(inventoryDataCountKeys.reduce((n,k)=>n+v[k],0));
const findingsValid=(v:any)=>v===undefined||Array.isArray(v)&&v.length<=100000&&v.every(f=>typeof f?.code==='string'&&/^[A-Za-z0-9_.:-]{1,100}$/.test(f.code)&&text(f.portId)&&Array.isArray(f.connectionIds)&&f.connectionIds.length<=100000&&f.connectionIds.every(text));
export const inventoryImportAllowed=(session:Session|null)=>['systemhaus.manage','security.manage','customer.create','inventory.edit','reports.export'].every(cap=>allows(session,cap));
export const inventoryImportIsRc9=(format:string)=>format.startsWith('rc9-');
export function validInventoryImportIntent(v:any):v is InventoryImportIntent{
 const extra=v?.step==='stage'?['byteLength']:v?.step==='preview'?['stageId','mappingSha256']:v?.step==='commit'?['stageId','planId','planSha256']:[];
 return exact(v,['actorId','houseId','origin','requestId','step','revision','originalSha256',...extra])&&contextValid(v)&&uuid(v.requestId)&&positive(v.revision)&&hash(v.originalSha256)&&(['stage','preview','commit'].includes(v.step))&&(v.step==='stage'?positive(v.byteLength)&&v.byteLength<=INVENTORY_ARCHIVE_MAX_BYTES:uuid(v.stageId))&&(v.step!=='preview'||hash(v.mappingSha256))&&(v.step!=='commit'||uuid(v.planId)&&hash(v.planSha256));
}
export function prepareInventoryImportIntent(session:Session,step:InventoryImportIntent['step'],revision:number,origin:string,value:any):InventoryImportIntent{
 if(!inventoryImportAllowed(session))throw new ApiError(403,'inventory_import_forbidden');
 const intent={actorId:session.user.id,houseId:session.user.houseId,origin,requestId:crypto.randomUUID(),step,revision,originalSha256:value.originalSha256??value.archiveSha256,...(step==='stage'?{byteLength:value.byteLength}:step==='preview'?{stageId:value.stageId,mappingSha256:value.mappingSha256}:{stageId:value.stageId,planId:value.planId,planSha256:value.planSha256})};
 if(!validInventoryImportIntent(intent))throw new ApiError(422,'request_invalid');return Object.freeze(intent);
}
export function suggestInventoryImportMapping(stage:any):ImportMapping{
 const customers:ImportMapping['customers']=[],assignments:ImportMapping['assignments']=[],groups=new Map<string,string>();
 for(const source of stage.sources as ImportSource[]){
  // Labels are only an editable suggestion. These independent keys survive renaming.
  const label=source.customerName||'',group=inventoryImportIsRc9(stage.format)?label:source.sourceKey;
  let customerKey=groups.get(group);if(!customerKey){customerKey='group-'+(customers.length+1);groups.set(group,customerKey);customers.push({key:customerKey,name:inventoryImportIsRc9(stage.format)&&name(label)?label:''});}
  assignments.push({sourceKey:source.sourceKey,customerKey,...(inventoryImportIsRc9(stage.format)?{site:name(source.site)?source.site:'',building:name(source.building)?source.building:'',room:name(source.room)?source.room:'',rackName:name(source.name)?source.name:''}:{})});
 }
 return {customers,assignments};
}
export function validateInventoryImportMapping(stage:any,mapping:any):mapping is ImportMapping{
 if(!stage||!inventoryImportFormats.includes(stage.format)||stage.format==='unsupported'||stage.blockingCodes?.length||!exact(mapping,['customers','assignments'])||!Array.isArray(mapping.customers)||!mapping.customers.length||mapping.customers.length>500||!Array.isArray(mapping.assignments)||mapping.assignments.length!==stage.sources?.length)return false;
 const keys=new Set<string>(),sources=new Set<string>(),used=new Set<string>();
 const choices=new Set((stage.documentSources??[]).map((s:any)=>s.key)),assigned=new Set<string>();
 for(const c of mapping.customers){if(c?.documentSource!==undefined){if(!choices.has(c.documentSource)||assigned.has(c.documentSource)||c.documentSource==='root'&&mapping.customers.length!==1)return false;assigned.add(c.documentSource);}
 if(!exact(c,Object.hasOwn(c??{},'documentSource')?['key','name','documentSource']:['key','name'])||!key(c.key)||!name(c.name)||keys.has(c.key))return false;keys.add(c.key);}
 const sourceKeys=new Set(stage.sources.map((s:ImportSource)=>s.sourceKey));
 for(const a of mapping.assignments){if(!exact(a,['sourceKey','customerKey',...(inventoryImportIsRc9(stage.format)?['site','building','room','rackName']:[])])||!sourceKeys.has(a.sourceKey)||sources.has(a.sourceKey)||!keys.has(a.customerKey)||inventoryImportIsRc9(stage.format)&&!['site','building','room','rackName'].every(k=>name(a[k])))return false;sources.add(a.sourceKey);used.add(a.customerKey);}
 return used.size===keys.size&&(inventoryImportIsRc9(stage.format)||used.size===mapping.assignments.length);
}
export async function prepareInventoryImportMapping(mapping:ImportMapping){
 // Snapshot the exact fragment before the await. Its UTF-8 bytes, including key order,
 // bind preview and cancellation without retaining names or full mapping in the journal.
 const fragment=JSON.stringify(mapping);if(typeof fragment!=='string')throw new ApiError(422,'inventory_import_mapping');
 const bytes=new TextEncoder().encode(fragment);if(bytes.length>INVENTORY_ARCHIVE_MAX_BYTES)throw new ApiError(422,'import_mapping_too_large');
 const snapshot=JSON.parse(fragment);if(!crypto.subtle)throw new ApiError(0,'inventory_crypto_unavailable');
 const digest=Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',bytes)),b=>b.toString(16).padStart(2,'0')).join('');
 return {mapping:snapshot as ImportMapping,mappingSha256:digest};
}
function validCustomers(value:any){return Array.isArray(value)&&value.length<=500&&new Set(value.map(v=>v?.id)).size===value.length&&value.every(c=>uuid(c?.id)&&name(c.name)&&(c.writesDocumentProfile===undefined||c.writesDocumentProfile===true)&&Array.isArray(c.sourceKeys)&&c.sourceKeys.length>0&&new Set(c.sourceKeys).size===c.sourceKeys.length&&c.sourceKeys.every(key));}
export function confirmedInventoryImport(data:any,intent:InventoryImportIntent):any{
 const fail=()=>{throw new ApiError(200,'response_invalid',true);};
 if(!validInventoryImportIntent(intent)||data?.requestId!==intent.requestId||!uuid(data.operationId)||data.systemhausRevision!==intent.revision+(intent.step==='commit'?1:0)||data.originalSha256!==intent.originalSha256)return fail();
 if(intent.step==='stage'){
  if(data.kind!=='inventoryImportStage'||data.stageId!==intent.requestId||data.byteLength!==intent.byteLength||!inventoryImportFormats.includes(data.format)||!Array.isArray(data.sources)||data.sources.length>100000||new Set(data.sources.map((s:any)=>s?.sourceKey)).size!==data.sources.length||!data.sources.every((s:any)=>key(s?.sourceKey)&&['name','customerName','site','building','room'].every(k=>text(s[k]))&&findingsValid(s.findings))||!Array.isArray(data.blockingCodes)||data.blockingCodes.length>100||!data.blockingCodes.every((c:any)=>typeof c==='string'&&/^[A-Za-z0-9_.:-]{1,100}$/.test(c)))return fail();
  const options=data.documentSources;
  if(options!==undefined&&(data.format!=='rc9-project-0.8'||!Array.isArray(options)||options.length>500||!options.every(s=>exact(s,['key','label'])&&/^(root|meta:(0|[1-9][0-9]{0,2}))$/.test(s.key)&&typeof s.label==='string'&&s.label.length<=200)||new Set(options.map(s=>s.key)).size!==options.length))return fail();
  return {kind:data.kind,...(options?{documentSources:options.map(s=>({key:s.key,label:s.label}))}:{}),requestId:data.requestId,stageId:data.stageId,operationId:data.operationId,systemhausRevision:data.systemhausRevision,originalSha256:data.originalSha256,byteLength:data.byteLength,format:data.format,sources:data.sources.map((s:any)=>({sourceKey:s.sourceKey,name:s.name,customerName:s.customerName,site:s.site,building:s.building,room:s.room,...(s.findings===undefined?{}:{findings:s.findings.map((f:any)=>({code:f.code,portId:f.portId,connectionIds:[...f.connectionIds]}))})})),blockingCodes:[...data.blockingCodes]};
 }
 if(data.kind!==(intent.step==='preview'?'inventoryImportPlan':'inventoryImport')||data.stageId!==intent.stageId||data.planId!==(intent.step==='preview'?intent.requestId:intent.planId)||!hash(data.planSha256)||intent.step==='commit'&&data.planSha256!==intent.planSha256||!countsValid(data.counts)||!validCustomers(data.customers)||data.counts.customers!==data.customers.length)return fail();
 const value={kind:data.kind,requestId:data.requestId,stageId:data.stageId,planId:data.planId,operationId:data.operationId,systemhausRevision:data.systemhausRevision,originalSha256:data.originalSha256,planSha256:data.planSha256,counts:{...data.counts},customers:data.customers.map((c:any)=>({id:c.id,name:c.name,sourceKeys:[...c.sourceKeys],...(c.writesDocumentProfile?{writesDocumentProfile:true}:{})}))};
 if(intent.step==='commit')return value;
 if(!inventoryImportFormats.includes(data.format)||data.format==='unsupported'||!Array.isArray(data.identityMap)||data.identityMap.length>100000||!data.identityMap.every((m:any)=>(inventoryDataCountKeys.includes(m?.kind)||m?.kind==='topologyNodes')&&key(m.sourceKey)&&text(m.sourceId)&&m.sourceId.length>0&&uuid(m.targetId)))return fail();
 return {...value,format:data.format,identityMap:data.identityMap.map((m:any)=>({kind:m.kind,sourceKey:m.sourceKey,sourceId:m.sourceId,targetId:m.targetId}))};
}
async function prepareRequest(intent:InventoryImportIntent,input?:InventoryDataFile|{mapping:ImportMapping;stage:any}){
 if(!validInventoryImportIntent(intent))throw new ApiError(422,'request_invalid');
 let body:any,path='/imports/';
 if(intent.step==='stage'){
  const file=input as InventoryDataFile;if(!file||file.archiveSha256!==intent.originalSha256||file.byteLength!==intent.byteLength||typeof file.contentBase64!=='string'||file.contentBase64.length!==4*Math.ceil(file.byteLength/3)||!/^[A-Za-z0-9+/]*={0,2}$/.test(file.contentBase64))throw new ApiError(422,'inventory_archive_changed');
  let binary:string;try{binary=atob(file.contentBase64);}catch{throw new ApiError(422,'inventory_archive_changed');}
  if(binary.length!==file.byteLength||btoa(binary)!==file.contentBase64)throw new ApiError(422,'inventory_archive_changed');
  if(!crypto.subtle)throw new ApiError(0,'inventory_crypto_unavailable');
  const digest=Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',Uint8Array.from(binary,c=>c.charCodeAt(0)))),b=>b.toString(16).padStart(2,'0')).join('');
  if(digest!==intent.originalSha256)throw new ApiError(422,'inventory_archive_changed');
  body={contentBase64:file.contentBase64};path+='stage';
 }else if(intent.step==='preview'){
  const proposal=input as {mapping:ImportMapping;stage:any};if(!proposal||proposal.stage?.stageId!==intent.stageId||proposal.stage?.originalSha256!==intent.originalSha256||!validateInventoryImportMapping(proposal.stage,proposal.mapping))throw new ApiError(422,'inventory_import_mapping');
  const prepared=await prepareInventoryImportMapping(proposal.mapping);if(prepared.mappingSha256!==intent.mappingSha256)throw new ApiError(422,'inventory_import_mapping');
  body={mapping:prepared.mapping};path+=intent.stageId+'/preview';
 }else{body={planSha256:intent.planSha256,originalSha256:intent.originalSha256,confirmation:'IMPORT NEW CUSTOMERS'};path+=intent.planId+'/commit';}
 return {path,body:JSON.stringify(body)};
}
async function sendPrepared(api:RackClickApi,intent:InventoryImportIntent,context:InventoryDataContext,request:{path:string;body:string}){
 requireContext(api,context,intent);const data=await api.sendMutation({...request,method:'POST',actorId:intent.actorId,requestId:intent.requestId,etag:'"'+intent.revision+'"'});requireContext(api,context,intent,true);return confirmedInventoryImport(data,intent);
}
export async function sendInventoryImport(api:RackClickApi,intent:InventoryImportIntent,context:InventoryDataContext,input?:InventoryDataFile|{mapping:ImportMapping;stage:any}):Promise<any>{
 const check=captureAuthority(api,context,intent),request=await prepareRequest(intent,input);check();return sendPrepared(api,intent,context,request);
}
function outcome(data:any,intent:InventoryImportIntent){
 if(data?.requestId!==intent.requestId||!['committed','cancelled','notRecorded'].includes(data.state)||data.state!=='committed'&&data.operation!==null)throw new ApiError(200,'response_invalid',true);
 return data.state==='committed'?confirmedInventoryImport(data.operation,intent):data.state==='cancelled'?{state:'cancelled',requestId:intent.requestId,operation:null}:null;
}
export async function inventoryImportStatus(api:RackClickApi,intent:InventoryImportIntent,context:InventoryDataContext){if(!validInventoryImportIntent(intent))throw new ApiError(422,'request_invalid');requireContext(api,context,intent);const {data}=await api.request('/imports/operations/'+intent.requestId);requireContext(api,context,intent,true);return outcome(data,intent);}
export async function readInventoryImportStage(api:RackClickApi,context:InventoryDataContext,stageId:string,originalSha256:string){
 if(!uuid(stageId)||!hash(originalSha256))throw new ApiError(422,'request_invalid');requireContext(api,context);const {data}=await api.request('/imports/operations/'+stageId);requireContext(api,context);
 if(data?.state!=='committed'||data.requestId!==stageId)throw new ApiError(200,'response_invalid');
 return confirmedInventoryImport(data.operation,{...context,requestId:stageId,step:'stage',revision:data.operation?.systemhausRevision,originalSha256,byteLength:data.operation?.byteLength});
}
export async function cancelInventoryImport(api:RackClickApi,intent:InventoryImportIntent,context:InventoryDataContext){
 if(!validInventoryImportIntent(intent))throw new ApiError(422,'request_invalid');requireContext(api,context,intent);
 const body=intent.step==='stage'?{step:'stage',originalSha256:intent.originalSha256}:intent.step==='preview'?{step:'preview',stageId:intent.stageId,mappingSha256:intent.mappingSha256}:{planId:intent.planId,planSha256:intent.planSha256,originalSha256:intent.originalSha256};
 const data=await api.sendMutation({path:'/imports/operations/'+intent.requestId+'/cancel',method:'POST',actorId:intent.actorId,requestId:intent.requestId,etag:'"'+intent.revision+'"',body:JSON.stringify(body)});requireContext(api,context,intent,true);const result=outcome(data,intent);if(!result)throw new ApiError(200,'response_invalid',true);return result;
}
export async function executeInventoryImport(api:RackClickApi,intent:InventoryImportIntent,context:InventoryDataContext,input:any,steps:{write:()=>Promise<unknown>;pending:(v:InventoryImportIntent)=>void;current?:()=>boolean}){
 if(!validInventoryImportIntent(intent))throw new ApiError(422,'request_invalid');const check=captureAuthority(api,context,intent),request=await prepareRequest(intent,input);check();if(steps.current&&!steps.current())throw new ApiError(409,'actor_changed');await steps.write();check();if(steps.current&&!steps.current())throw new ApiError(409,'actor_changed');steps.pending(intent);check();return sendPrepared(api,intent,context,request);
}
// One bounded original intention/checkpoint. Never persist names, mapping, file or authority.
export async function inventoryImportJournal(action:'read'|'write'|'remove',context:InventoryDataContext,intent?:InventoryImportIntent,previous?:InventoryImportIntent|null):Promise<InventoryImportIntent|null>{
 const fail=()=>new ApiError(0,'inventory_import_storage');if(!contextValid(context)||!['read','write','remove'].includes(action)||action!=='read'&&(!validInventoryImportIntent(intent)||!same(intent,context))||previous&&(!validInventoryImportIntent(previous)||!same(previous,context)))throw fail();
 const storageKey=JSON.stringify([context.origin,context.houseId,context.actorId]);let db:IDBDatabase;
 try{db=await new Promise((resolve,reject)=>{let blocked=false;const open=indexedDB.open('RackClick.InventoryImport.v1',1);open.onupgradeneeded=()=>open.result.createObjectStore('pending',{keyPath:'key'});open.onsuccess=()=>{if(blocked)open.result.close();else resolve(open.result);};open.onerror=open.onblocked=()=>{blocked=true;reject(fail());};});}catch{throw fail();}
 try{return await new Promise((resolve,reject)=>{
  const tx=db.transaction('pending',action==='read'?'readonly':'readwrite',{durability:'strict'}),store=tx.objectStore('pending');let result:InventoryImportIntent|null=null;
  tx.oncomplete=()=>resolve(result);tx.onerror=tx.onabort=()=>reject(fail());const read=store.get(storageKey);
  read.onsuccess=()=>{const old=read.result;if(old&&(!exact(old,['key','intent'])||old.key!==storageKey||!validInventoryImportIntent(old.intent)||!same(old.intent,context))){tx.abort();return;}
   if(action==='read'){result=old?.intent||null;return;}const expected=action==='remove'?intent:previous??intent;
   if(old&&JSON.stringify(old.intent)!==JSON.stringify(expected)||!old&&previous){tx.abort();return;}
   if(action==='write'){store.put({key:storageKey,intent});result=intent!;}else store.delete(storageKey);
  };
 });}catch{throw fail();}finally{db.close();}
}
export async function downloadInventoryImportOriginal(api:RackClickApi,context:InventoryDataContext,stage:any){
 requireContext(api,context);if(!uuid(stage?.stageId)||!hash(stage.originalSha256)||!positive(stage.byteLength)||stage.byteLength>INVENTORY_ARCHIVE_MAX_BYTES)throw new ApiError(422,'request_invalid');
 const csrf=api.csrf;if(!csrf)throw new ApiError(401,'authentication_required');const check=()=>{requireContext(api,context);if(api.csrf!==csrf)throw new ApiError(409,'actor_changed');};
 let response:Response;try{response=await api.fetcher.call(globalThis,'/api/v1/imports/'+stage.stageId+'/original',{method:'GET',credentials:'same-origin',cache:'no-store',redirect:'error',headers:{'X-RackClick-Actor':context.actorId,'X-RackClick-CSRF':csrf}});}catch{check();throw new ApiError(0,'network_unconfirmed');}check();
 if(!response.ok)throw new ApiError(response.status,'inventory_import_download');if(!/^attachment(?:;|$)/i.test(response.headers.get('Content-Disposition')||''))throw new ApiError(200,'response_invalid');
 const declared=response.headers.get('Content-Length');if(declared!==null&&Number(declared)!==stage.byteLength)throw new ApiError(200,'inventory_import_integrity');
 // Bound allocation even if an endpoint returns an unexpected stream.
 const reader=response.body?.getReader();if(!reader)throw new ApiError(200,'response_invalid');const chunks:Uint8Array[]=[];let size=0;
 try{while(true){const {done,value}=await reader.read();check();if(done)break;size+=value.byteLength;if(size>stage.byteLength)throw new ApiError(200,'inventory_import_integrity');chunks.push(value);}}catch(e){await reader.cancel().catch(()=>{});throw e;}finally{reader.releaseLock();}
 if(size!==stage.byteLength||!crypto.subtle)throw new ApiError(200,'inventory_import_integrity');const bytes=new Uint8Array(size);let offset=0;for(const chunk of chunks){bytes.set(chunk,offset);offset+=chunk.length;}
 const digest=Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',bytes)),b=>b.toString(16).padStart(2,'0')).join('');check();if(digest!==stage.originalSha256)throw new ApiError(200,'inventory_import_integrity');
 return {filename:'rackclick-import-original-'+stage.stageId+'.json',blob:new Blob([bytes],{type:'application/octet-stream'})};
}
