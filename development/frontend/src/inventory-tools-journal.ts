import {ApiError,allows,type RackClickApi,type Session} from './api.ts';
export type InventoryToolContext={origin:string;houseId:string;actorId:string;customerId:string};
export const toolUuid=(v:any):v is string=>typeof v==='string'&&/^[a-f0-9]{8}(-[a-f0-9]{4}){3}-[a-f0-9]{12}$/.test(v)&&v!=='00000000-0000-0000-0000-000000000000';
export const toolHash=(v:any):v is string=>typeof v==='string'&&/^[a-f0-9]{64}$/.test(v);
export const toolPositive=(v:any):v is number=>Number.isSafeInteger(v)&&v>0;
export const toolKeys=(v:any,keys:string[])=>!!v&&typeof v==='object'&&!Array.isArray(v)&&Object.keys(v).sort().join()===keys.slice().sort().join();
export function validToolContext(v:any):v is InventoryToolContext{try{const u=new URL(v.origin);return ['http:','https:'].includes(u.protocol)&&u.origin===v.origin&&[v.houseId,v.actorId,v.customerId].every(toolUuid);}catch{return false;}}
export const sameToolContext=(a:InventoryToolContext,b:InventoryToolContext)=>a.origin===b.origin&&a.houseId===b.houseId&&a.actorId===b.actorId&&a.customerId===b.customerId;
export function inventoryToolStageIntent(ref:any){if(!validInventoryToolReference(ref)||ref.step!=='stage')throw new ApiError(422,'request_invalid');return {origin:ref.origin,houseId:ref.houseId,actorId:ref.actorId,requestId:ref.requestId,step:'stage' as const,revision:ref.revision,originalSha256:ref.originalSha256,byteLength:ref.byteLength};}
const base=['origin','houseId','actorId','customerId','kind','step','requestId','revision'];
export function validInventoryToolReference(v:any):boolean{
 if(!validToolContext(v)||!toolUuid(v.requestId)||!toolPositive(v.revision))return false;
 let extra:string[]=[];
 if(['client','csv'].includes(v.kind)&&v.step==='stage')extra=['originalSha256','byteLength'];
 else if(v.kind==='client'&&['preview','commit'].includes(v.step))extra=['mode','customerRevision','sourcesSha256','sources',...(v.step==='commit'?['planId','planSha256']:[])];
 else if(v.kind==='csv'&&v.step==='commit')extra=['rackId','stageId','originalSha256',...(Object.hasOwn(v,'confirmedReservedPortIds')?['confirmedReservedPortIds']:[])];
 else if(v.kind==='snapshot'&&['create','retire'].includes(v.step))extra=v.step==='retire'?['snapshotRequestId']:[];
 else return false;
 if(!toolKeys(v,[...base,...extra]))return false;
 if(v.step==='stage')return toolHash(v.originalSha256)&&toolPositive(v.byteLength)&&v.byteLength<=33554432;
 if(v.kind==='client')return ['append','replace'].includes(v.mode)&&toolPositive(v.customerRevision)&&toolHash(v.sourcesSha256)&&Array.isArray(v.sources)&&v.sources.length>=1&&v.sources.length<=(v.mode==='replace'?1:32)&&new Set(v.sources.map((s:any)=>s.stageId)).size===v.sources.length&&v.sources.every((s:any)=>toolKeys(s,['stageId','originalSha256','mappingSha256'])&&toolUuid(s.stageId)&&toolHash(s.originalSha256)&&toolHash(s.mappingSha256))&&(v.step!=='commit'||toolUuid(v.planId)&&toolHash(v.planSha256));
 if(v.kind==='csv')return toolUuid(v.rackId)&&toolUuid(v.stageId)&&toolHash(v.originalSha256)&&(v.confirmedReservedPortIds===undefined||Array.isArray(v.confirmedReservedPortIds)&&v.confirmedReservedPortIds.length<=256&&new Set(v.confirmedReservedPortIds).size===v.confirmedReservedPortIds.length&&v.confirmedReservedPortIds.every(toolUuid));
 return v.step==='create'||toolUuid(v.snapshotRequestId);
}
export async function inventoryToolsJournal(action:'read'|'write'|'remove',context:InventoryToolContext,kind:'client'|'csv'|'snapshot',reference?:any):Promise<any>{
 const fail=()=>new ApiError(0,'inventory_tools_storage');
 if(!validToolContext(context)||!['client','csv','snapshot'].includes(kind)||!['read','write','remove'].includes(action)||action!=='read'&&(!validInventoryToolReference(reference)||reference.kind!==kind||!sameToolContext(reference,context)))throw fail();
 const key=JSON.stringify([context.origin,context.houseId,context.actorId,context.customerId,kind]);let db:IDBDatabase;
 try{db=await new Promise((resolve,reject)=>{let blocked=false;const open=indexedDB.open('RackClick.InventoryTools.v1',1);open.onupgradeneeded=()=>open.result.createObjectStore('pending',{keyPath:'key'});open.onsuccess=()=>{if(blocked)open.result.close();else resolve(open.result);};open.onerror=open.onblocked=()=>{blocked=true;reject(fail());};});}catch{throw fail();}
 try{return await new Promise((resolve,reject)=>{const tx=db.transaction('pending',action==='read'?'readonly':'readwrite',{durability:'strict'}),store=tx.objectStore('pending');let result:any=null;tx.oncomplete=()=>resolve(result);tx.onerror=tx.onabort=()=>reject(fail());const read=store.get(key);read.onsuccess=()=>{const old=read.result;if(old&&(!toolKeys(old,['key','reference'])||old.key!==key||!validInventoryToolReference(old.reference)||old.reference.kind!==kind||!sameToolContext(old.reference,context))){tx.abort();return;}if(action==='read'){result=old?.reference||null;return;}if(old&&JSON.stringify(old.reference)!==JSON.stringify(reference)){tx.abort();return;}if(action==='write'){store.put({key,reference});result=reference;}else store.delete(key);};});}catch{throw fail();}finally{db.close();}
}
export async function executeInventoryTool(api:RackClickApi,reference:any,steps:{write:()=>Promise<any>;pending?:(r:any)=>void;send:()=>Promise<any>;current?:()=>boolean}){
 if(!validInventoryToolReference(reference))throw new ApiError(422,'request_invalid');const csrf=api.csrf;
 const check=()=>{if(!csrf||api.actorId!==reference.actorId||api.csrf!==csrf||steps.current&&!steps.current())throw new ApiError(409,'actor_changed');};
 check();await steps.write();check();steps.pending?.(reference);check();return steps.send();
}
export async function freshInventoryToolAuthority(api:RackClickApi,context:InventoryToolContext,globalImport=false):Promise<Session>{
 if(!validToolContext(context)||api.actorId!==context.actorId)throw new ApiError(409,'actor_changed');const csrf=api.csrf;
 const {data}=await api.request('/me');
 if(api.actorId!==context.actorId||api.csrf!==csrf||data?.csrf!==csrf||data?.user?.id!==context.actorId||data?.user?.houseId!==context.houseId)throw new ApiError(409,'actor_changed');
 if(!Array.isArray(data.permissions?.systemhausCapabilities)||!Array.isArray(data.permissions?.customers))throw new ApiError(200,'response_invalid');
 const caps=globalImport?['systemhaus.manage','security.manage','customer.create','inventory.edit','reports.export']:[];
 if(!caps.every(c=>allows(data,c))||!allows(data,'inventory.read',context.customerId)||!allows(data,globalImport?'inventory.edit':'reports.export',context.customerId))throw new ApiError(403,'forbidden');return data;
}
export function inventoryToolReferenceRescue(context:InventoryToolContext,references:any[],_ignoredError?:unknown){
 if(!validToolContext(context)||!Array.isArray(references)||references.length>3||!references.every(r=>validInventoryToolReference(r)&&sameToolContext(r,context)))throw new ApiError(422,'request_invalid');
 return {kind:'RackClickOperationReferences',formatVersion:1,code:'P05_UI_RECOVERY',restorable:false,confirmedInventoryIncluded:false,context:{origin:context.origin,houseId:context.houseId,actorId:context.actorId,customerId:context.customerId},operations:references.map(r=>JSON.parse(JSON.stringify(r)))};
}
export async function downloadInventoryToolReferences(api:RackClickApi,context:InventoryToolContext){
 const csrf=api.csrf;await freshInventoryToolAuthority(api,context);const refs=(await Promise.all((['client','csv','snapshot'] as const).map(kind=>inventoryToolsJournal('read',context,kind)))).filter(Boolean);
 if(api.actorId!==context.actorId||api.csrf!==csrf)throw new ApiError(409,'actor_changed');const rescue=inventoryToolReferenceRescue(context,refs);downloadToolBlob(new Blob([JSON.stringify(rescue,null,2)],{type:'application/json;charset=utf-8'}),'rackclick-operation-references-'+context.customerId+'.json');return rescue;
}
export function downloadToolBlob(blob:Blob,filename:string){const url=URL.createObjectURL(blob),link=document.createElement('a');try{link.href=url;link.download=filename;document.body.appendChild(link);link.click();}finally{link.remove();setTimeout(()=>URL.revokeObjectURL(url),2000);}}
