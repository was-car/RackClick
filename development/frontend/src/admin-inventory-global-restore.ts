import {ApiError,allows,type RackClickApi,type Session} from './api.ts';
import {INVENTORY_ARCHIVE_MAX_BYTES,inventoryDataCountKeys,verifyInventoryDataArchive,type InventoryDataContext,type InventoryDataFile} from './admin-inventory-data.ts';

export const INVENTORY_GLOBAL_RESTORE_CONFIRMATION='REPLACE GLOBAL INVENTORY';
export const INVENTORY_GLOBAL_RESTORE_PREVIEW_MAX_BYTES=45*1024*1024;
export type GlobalRestoreIntent=InventoryDataContext & {requestId:string;step:'preview'|'commit';revision:number;archiveSha256:string;byteLength?:number;planId?:string;planSha256?:string;rescueSha256?:string};
const base='/admin/inventory-data/replacement';
const uuid=(v:unknown):v is string=>typeof v==='string'&&/^[a-f0-9]{8}(-[a-f0-9]{4}){3}-[a-f0-9]{12}$/.test(v)&&v!=='00000000-0000-0000-0000-000000000000';
const hash=(v:unknown):v is string=>typeof v==='string'&&/^[a-f0-9]{64}$/.test(v);
const positive=(v:unknown):v is number=>Number.isSafeInteger(v)&&(v as number)>0&&(v as number)<=Number.MAX_SAFE_INTEGER;
const exact=(v:any,keys:readonly string[])=>v&&typeof v==='object'&&!Array.isArray(v)&&Object.keys(v).sort().join() === [...keys].sort().join();
const validOrigin=(v:unknown)=>{try{const u=new URL(v as string);return ['http:','https:'].includes(u.protocol)&&u.origin===v;}catch{return false;}};
const validContext=(v:any):v is InventoryDataContext=>v&&uuid(v.actorId)&&uuid(v.houseId)&&validOrigin(v.origin);
const same=(a:InventoryDataContext,b:InventoryDataContext)=>a.origin===b.origin&&a.houseId===b.houseId&&a.actorId===b.actorId;
const name=(v:unknown)=>typeof v==='string'&&v.length>0&&v.length<=200;
const counts=(v:any)=>exact(v,inventoryDataCountKeys)&&inventoryDataCountKeys.every(k=>Number.isSafeInteger(v[k])&&v[k]>=0)&&v.customers<=500&&inventoryDataCountKeys.reduce((n,k)=>n+v[k],0)<=100000;
const equalCounts=(a:any,b:any)=>inventoryDataCountKeys.every(k=>a[k]===b[k]);
const emptyCounts=()=>Object.fromEntries(inventoryDataCountKeys.map(k=>[k,0]));
const invalid=():never=>{throw new ApiError(200,'response_invalid',true);};
export const inventoryGlobalRestoreAllowed=(session:Session|null)=>!!session&&Array.isArray(session.permissions?.systemhausCapabilities)&&['systemhaus.manage','security.manage','customer.create','inventory.read','inventory.edit','inventory.delete','reports.export'].every(c=>allows(session,c));
export function validInventoryGlobalRestoreIntent(v:any):v is GlobalRestoreIntent{
 return exact(v,['actorId','houseId','origin','requestId','step','revision','archiveSha256',...(v?.step==='preview'?['byteLength']:['planId','planSha256','rescueSha256'])])&&validContext(v)&&uuid(v.requestId)&&positive(v.revision)&&v.revision<Number.MAX_SAFE_INTEGER&&hash(v.archiveSha256)&&(v.step==='preview'?positive(v.byteLength)&&v.byteLength<=INVENTORY_ARCHIVE_MAX_BYTES:v.step==='commit'&&uuid(v.planId)&&hash(v.planSha256)&&hash(v.rescueSha256));
}
export function prepareInventoryGlobalRestoreIntent(session:Session,step:GlobalRestoreIntent['step'],revision:number,origin:string,value:any):GlobalRestoreIntent{
 if(!inventoryGlobalRestoreAllowed(session))throw new ApiError(403,'inventory_global_restore_forbidden');
 const ref={actorId:session.user.id,houseId:session.user.houseId,origin,requestId:crypto.randomUUID(),step,revision,archiveSha256:value?.archiveSha256,...(step==='preview'?{byteLength:value?.byteLength}:{planId:value?.planId,planSha256:value?.planSha256,rescueSha256:value?.rescueSha256})};
 if(!validInventoryGlobalRestoreIntent(ref))throw new ApiError(422,'request_invalid');return Object.freeze(ref);
}
function capture(api:RackClickApi,context:InventoryDataContext,ref?:GlobalRestoreIntent){
 const csrf=api.csrf;
 const check=(uncertain=false)=>{if(!validContext(context)||api.actorId!==context.actorId||!csrf||api.csrf!==csrf||ref&&(!validInventoryGlobalRestoreIntent(ref)||!same(ref,context)))throw new ApiError(409,'actor_changed',uncertain);};check();return check;
}
function rescueMetadata(v:any,operationId?:string){
 if(!exact(v,['format','filename','contentType','encoding','byteLength','sha256'])||!['RackClickInventoryBackup-v1','RackClickInventoryBackup-v2','RackClickInventoryBackup-v3'].includes(v.format)||v.contentType!=='application/json; charset=utf-8'||v.encoding!=='utf-8'||!positive(v.byteLength)||v.byteLength>INVENTORY_ARCHIVE_MAX_BYTES||!hash(v.sha256))return false;
 const match=/^rackclick-inventory-backup-([a-f0-9-]{36})\.json$/.exec(v.filename);return !!match&&uuid(match[1])&&(!operationId||match[1]===operationId);
}
function validImpact(list:any,incoming:any,current:any,result:any){
 if(!Array.isArray(list)||list.length>500)return false;
 const before=emptyCounts(),source=emptyCounts();let last='';
 for(const x of list){
  if(!exact(x,['customerId','disposition','nameBefore','nameAfter','revisionBefore','revisionAfter','beforeCounts','incomingCounts',...(x.writesDocumentProfile===true&&x.disposition!=='empty'?['writesDocumentProfile']:[])])||!uuid(x.customerId)||x.customerId<=last||!['replace','empty','create'].includes(x.disposition)||!name(x.nameAfter)||!positive(x.revisionAfter)||!counts(x.beforeCounts)||!counts(x.incomingCounts))return false;
  last=x.customerId;
  if(x.disposition==='create'){
   if(x.nameBefore!==null||x.revisionBefore!==null||x.revisionAfter!==1||!equalCounts(x.beforeCounts,emptyCounts())||x.incomingCounts.customers!==1)return false;
  }else{
   if(!name(x.nameBefore)||!positive(x.revisionBefore)||x.revisionBefore>=Number.MAX_SAFE_INTEGER||x.revisionAfter!==x.revisionBefore+1||x.beforeCounts.customers!==1)return false;
   if(x.disposition==='empty'?(x.nameBefore!==x.nameAfter||!equalCounts(x.incomingCounts,emptyCounts())):x.incomingCounts.customers!==1)return false;
  }
  for(const k of inventoryDataCountKeys){before[k]+=x.beforeCounts[k];source[k]+=x.incomingCounts[k];}
 }
 return equalCounts(before,current)&&equalCounts(source,incoming)&&result.customers===list.length&&inventoryDataCountKeys.every(k=>k==='customers'||result[k]===incoming[k]);
}
export function confirmedInventoryGlobalRestore(data:any,ref:GlobalRestoreIntent){
 if(!validInventoryGlobalRestoreIntent(ref)||data?.requestId!==ref.requestId||!uuid(data.operationId)||!uuid(data.planId)||data.archiveSha256!==ref.archiveSha256||!hash(data.planSha256)||data.systemhausRevision!==ref.revision+(ref.step==='commit'?1:0))invalid();
 if(ref.step==='preview'){
  if(!exact(data,['kind','requestId','planId','operationId','systemhausRevision','archiveSha256','planSha256','incomingCounts','currentCounts','resultCounts','impact','rescue'])||data.kind!=='inventoryGlobalRestorePlan'||data.planId!==ref.requestId||!counts(data.incomingCounts)||!counts(data.currentCounts)||!counts(data.resultCounts)||!validImpact(data.impact,data.incomingCounts,data.currentCounts,data.resultCounts)||!rescueMetadata(data.rescue,data.operationId))invalid();
 }else{
  if(!exact(data,['kind','requestId','operationId','planId','systemhausRevision','archiveSha256','planSha256','rescue','counts','customers'])||data.kind!=='inventoryGlobalRestore'||data.planId!==ref.planId||data.planSha256!==ref.planSha256||!rescueMetadata(data.rescue)||data.rescue.sha256!==ref.rescueSha256||!counts(data.counts)||!Array.isArray(data.customers)||data.customers.length!==data.counts.customers)invalid();
  let last='';for(const c of data.customers){if(!exact(c,['customerId','revision','disposition'])||!uuid(c.customerId)||c.customerId<=last||!positive(c.revision)||!['replace','empty','create'].includes(c.disposition)||(c.disposition==='create'?c.revision!==1:c.revision<2))invalid();last=c.customerId;}
 }
 return data;
}
async function checkInput(input:InventoryDataFile|null|undefined,ref:GlobalRestoreIntent){
 if(!exact(input,['archiveSha256','byteLength','contentBase64'])||input!.archiveSha256!==ref.archiveSha256||input!.byteLength!==ref.byteLength||!positive(input!.byteLength)||input!.byteLength>INVENTORY_ARCHIVE_MAX_BYTES)throw new ApiError(422,'inventory_archive_changed');
 // Reuse the native canonical base64/SHA/UTF8 verifier, with metadata only in memory.
 await verifyInventoryDataArchive({format:'RackClickInventoryBackup-v2',filename:`rackclick-inventory-backup-${ref.requestId}.json`,contentType:'application/json; charset=utf-8',encoding:'utf-8',byteLength:input!.byteLength,sha256:input!.archiveSha256,contentBase64:input!.contentBase64},ref.requestId);
}
export async function sendInventoryGlobalRestore(api:RackClickApi,ref:GlobalRestoreIntent,context:InventoryDataContext,input?:InventoryDataFile|null){
 if(!validInventoryGlobalRestoreIntent(ref))throw new ApiError(422,'request_invalid');const check=capture(api,context,ref);let body:any,path=base;
 if(ref.step==='preview'){await checkInput(input,ref);check();body={contentBase64:input!.contentBase64,archiveSha256:ref.archiveSha256};path+='/preview';}
 else{body={planSha256:ref.planSha256,archiveSha256:ref.archiveSha256,rescueSha256:ref.rescueSha256,confirmation:INVENTORY_GLOBAL_RESTORE_CONFIRMATION};path+='/plans/'+ref.planId+'/commit';}
 const serialized=JSON.stringify(body);if(serialized.length>INVENTORY_GLOBAL_RESTORE_PREVIEW_MAX_BYTES)throw new ApiError(422,'inventory_archive_size');check();
 const data=await api.sendMutation({path,method:'POST',body:serialized,etag:'"'+ref.revision+'"',actorId:ref.actorId,requestId:ref.requestId});check(true);return confirmedInventoryGlobalRestore(data,ref);
}
function outcome(data:any,ref:GlobalRestoreIntent){
 if(!exact(data,['state','requestId','operation'])||data.requestId!==ref.requestId||!['committed','notRecorded','cancelled'].includes(data.state)||data.state!=='committed'&&data.operation!==null)invalid();
 return data.state==='committed'?confirmedInventoryGlobalRestore(data.operation,ref):data.state==='cancelled'?data:null;
}
export async function inventoryGlobalRestoreStatus(api:RackClickApi,ref:GlobalRestoreIntent,context:InventoryDataContext){
 if(!validInventoryGlobalRestoreIntent(ref))throw new ApiError(422,'request_invalid');const check=capture(api,context,ref);const {data}=await api.request(base+'/operations/'+ref.requestId,{headers:{'X-RackClick-Actor':ref.actorId}});check(true);return outcome(data,ref);
}
export async function cancelInventoryGlobalRestore(api:RackClickApi,ref:GlobalRestoreIntent,context:InventoryDataContext){
 if(!validInventoryGlobalRestoreIntent(ref))throw new ApiError(422,'request_invalid');const check=capture(api,context,ref);
 const body={step:ref.step,archiveSha256:ref.archiveSha256,planId:ref.step==='preview'?null:ref.planId,planSha256:ref.step==='preview'?null:ref.planSha256,rescueSha256:ref.step==='preview'?null:ref.rescueSha256};
 const data=await api.sendMutation({path:base+'/operations/'+ref.requestId+'/cancel',method:'POST',body:JSON.stringify(body),etag:'"'+ref.revision+'"',actorId:ref.actorId,requestId:ref.requestId});check(true);const value=outcome(data,ref);if(!value)invalid();return value;
}
async function freshAuthority(api:RackClickApi,context:InventoryDataContext,check:(uncertain?:boolean)=>void){
 const {data}=await api.request('/me');check();if(data?.user?.id!==context.actorId||data?.user?.houseId!==context.houseId||data?.csrf!==api.csrf)throw new ApiError(409,'actor_changed');if(!inventoryGlobalRestoreAllowed(data))throw new ApiError(403,'inventory_global_restore_forbidden');
}
export async function verifyInventoryGlobalRestoreRescue(api:RackClickApi,context:InventoryDataContext,plan:any){
 const ref={...context,requestId:plan?.planId,step:'preview',revision:plan?.systemhausRevision,archiveSha256:plan?.archiveSha256,byteLength:1} as GlobalRestoreIntent;
 confirmedInventoryGlobalRestore(plan,ref);const check=capture(api,context);await freshAuthority(api,context,check);
 const {data}=await api.request(base+'/plans/'+plan.planId+'/rescue',{headers:{'X-RackClick-Actor':context.actorId}});check();
 if(!exact(data,['kind','requestId','operationId','systemhausRevision','counts','archive'])||data.kind!=='inventoryGlobalRestoreRescue'||data.requestId!==plan.planId||data.operationId!==plan.operationId||data.systemhausRevision!==plan.systemhausRevision||!counts(data.counts)||!equalCounts(data.counts,plan.currentCounts)||!exact(data.archive,['format','filename','contentType','encoding','byteLength','sha256','contentBase64'])||!Object.keys(plan.rescue).every(k=>data.archive[k]===plan.rescue[k]))invalid();
 const verified=await verifyInventoryDataArchive(data.archive,data.operationId);check();await freshAuthority(api,context,check);check();return {...verified,planId:plan.planId,planSha256:plan.planSha256,sha256:plan.rescue.sha256};
}
// One closed intention per origin/House/actor; never inventory, names or authority material.
export async function inventoryGlobalRestoreJournal(action:'read'|'write'|'remove',context:InventoryDataContext,intent?:GlobalRestoreIntent,expected?:GlobalRestoreIntent):Promise<GlobalRestoreIntent|null>{
 const fail=()=>new ApiError(0,'inventory_global_restore_storage');
 if(!validContext(context)||!['read','write','remove'].includes(action)||action!=='read'&&(!validInventoryGlobalRestoreIntent(intent)||!same(intent,context))||expected&&(!validInventoryGlobalRestoreIntent(expected)||!same(expected,context)))throw fail();
 const key=JSON.stringify([context.origin,context.houseId,context.actorId]);let db:IDBDatabase;
 try{db=await new Promise((resolve,reject)=>{let blocked=false;const open=indexedDB.open('RackClick.GlobalInventoryRestore.v1',1);open.onupgradeneeded=()=>open.result.createObjectStore('pending',{keyPath:'key'});open.onsuccess=()=>{if(blocked)open.result.close();else resolve(open.result);};open.onerror=open.onblocked=()=>{blocked=true;reject(fail());};});}catch{throw fail();}
 const equal=(a:any,b:any)=>a&&b&&Object.keys(a).every(k=>a[k]===b[k])&&Object.keys(a).length===Object.keys(b).length;
 try{return await new Promise((resolve,reject)=>{const tx=db.transaction('pending',action==='read'?'readonly':'readwrite',{durability:'strict'}),store=tx.objectStore('pending');let result:GlobalRestoreIntent|null=null;tx.oncomplete=()=>resolve(result);tx.onerror=tx.onabort=()=>reject(fail());const read=store.get(key);read.onsuccess=()=>{const old=read.result;if(old&&(!exact(old,['key','intent'])||old.key!==key||!validInventoryGlobalRestoreIntent(old.intent)||!same(old.intent,context))){tx.abort();return;}if(action==='read'){result=old?.intent||null;return;}if(expected?!old||!equal(old.intent,expected):old&&!equal(old.intent,intent)){tx.abort();return;}if(action==='write'){store.put({key,intent});result=intent!;}else store.delete(key);};});}catch{throw fail();}finally{db.close();}
}
export async function executeInventoryGlobalRestoreIntent(api:RackClickApi,ref:GlobalRestoreIntent,context:InventoryDataContext,input:InventoryDataFile|null,steps:{write:()=>Promise<unknown>;pending:(r:GlobalRestoreIntent)=>void;current?:()=>boolean}){
 if(!validInventoryGlobalRestoreIntent(ref))throw new ApiError(422,'request_invalid');const check=capture(api,context,ref);
 if(ref.step==='preview')await checkInput(input,ref);check();if(steps.current&&!steps.current())throw new ApiError(409,'actor_changed');
 await steps.write();check();if(steps.current&&!steps.current())throw new ApiError(409,'actor_changed');steps.pending(ref);check();if(steps.current&&!steps.current())throw new ApiError(409,'actor_changed');
 // One send only. Status recovery is always GET and never reuses local file bytes.
 return sendInventoryGlobalRestore(api,ref,context,input);
}
