import {ApiError,type RackClickApi} from './api.ts';
export type InventoryExportContext=Readonly<{origin:string;houseId:string;actorId:string;customerId:string;scope:'customer'|'rack';rackId:string|null}>;
export type InventoryExportReference=Readonly<InventoryExportContext&{revision:number;requestId:string}>;
const uuid=(v:any)=>typeof v==='string'&&/^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(v)&&v!=='00000000-0000-0000-0000-000000000000';
const exact=(v:any,names:string[])=>!!v&&typeof v==='object'&&!Array.isArray(v)&&Object.keys(v).sort().join()===names.sort().join();
const contextFields=['origin','houseId','actorId','customerId','scope','rackId'];
const storageKey=(context:InventoryExportContext)=>JSON.stringify(contextFields.map(key=>(context as any)[key]));
function contextValid(value:any){try{return typeof value.origin==='string'&&new URL(value.origin).origin===value.origin&&/^https?:/.test(value.origin)&&[value.houseId,value.actorId,value.customerId].every(uuid)&&(value.scope==='customer'?value.rackId===null:value.scope==='rack'&&uuid(value.rackId));}catch{return false;}}
export function validInventoryExportReference(value:any):value is InventoryExportReference{return exact(value,[...contextFields,'revision','requestId'])&&contextValid(value)&&Number.isSafeInteger(value.revision)&&value.revision>0&&uuid(value.requestId);}
const same=(reference:InventoryExportReference,context:InventoryExportContext)=>contextFields.every(key=>(reference as any)[key]===(context as any)[key]);
export function inventoryExportReference(context:InventoryExportContext,operation:{actorId:string;customerId:string;rackId?:string;revision:number;requestId:string}):InventoryExportReference{
 const reference={...context,revision:operation.revision,requestId:operation.requestId};
 if(!validInventoryExportReference(reference)||operation.actorId!==context.actorId||operation.customerId!==context.customerId||(operation.rackId??null)!==context.rackId)throw new ApiError(422,'request_invalid');
 return Object.freeze(reference);
}
export function inventoryExportOperation(reference:InventoryExportReference){
 if(!validInventoryExportReference(reference))throw new ApiError(422,'request_invalid');
 return Object.freeze({actorId:reference.actorId,customerId:reference.customerId,...(reference.scope==='rack'?{rackId:reference.rackId!}:{}),revision:reference.revision,requestId:reference.requestId,body:JSON.stringify({formatVersion:1,scope:reference.scope})});
}
async function openExportJournal():Promise<IDBDatabase>{
 const fail=()=>new ApiError(0,'inventory_export_storage');
 try{return await new Promise((resolve,reject)=>{let blocked=false;const request=indexedDB.open('RackClick.InventoryExportReferences.v1',1);request.onupgradeneeded=()=>request.result.createObjectStore('references',{keyPath:'key'});request.onsuccess=()=>{if(blocked)request.result.close();else resolve(request.result);};request.onerror=request.onblocked=()=>{blocked=true;reject(fail());};});}catch{throw fail();}
}
// Query a bounded key prefix belonging to this customer context only. No global store scan.
export async function inventoryRackExportReferences(context:Readonly<{origin:string;houseId:string;actorId:string;customerId:string}>):Promise<InventoryExportReference[]>{
 const fail=()=>new ApiError(0,'inventory_export_storage');
 if(!exact(context,['origin','houseId','actorId','customerId'])||!contextValid({...context,scope:'customer',rackId:null}))throw fail();
 const prefix=JSON.stringify([context.origin,context.houseId,context.actorId,context.customerId]).slice(0,-1)+',';
 const db=await openExportJournal();
 try{return await new Promise((resolve,reject)=>{
  const tx=db.transaction('references','readonly'),store=tx.objectStore('references'),result:InventoryExportReference[]=[];let count=0;
  tx.oncomplete=()=>resolve(result);tx.onerror=tx.onabort=()=>reject(fail());
  const cursor=store.openCursor(IDBKeyRange.bound(prefix,prefix+'\uffff'));
  cursor.onerror=()=>tx.abort();cursor.onsuccess=()=>{const row=cursor.result?.value;if(!cursor.result)return;
   if(++count>1000||!exact(row,['key','reference'])||!validInventoryExportReference(row.reference)||row.key!==storageKey(row.reference)||!['origin','houseId','actorId','customerId'].every(k=>(row.reference as any)[k]===(context as any)[k])){tx.abort();return;}
   if(row.reference.scope==='rack')result.push(Object.freeze({...row.reference}));cursor.result.continue();
  };
 });}catch{throw fail();}finally{db.close();}
}
// A bounded opaque reference, never inventory, bytes, display names or session authority.
export async function inventoryJsonExportJournal(action:'read'|'write'|'remove',context:InventoryExportContext,reference?:InventoryExportReference):Promise<InventoryExportReference|null>{
 const fail=()=>new ApiError(0,'inventory_export_storage');
 if(!exact(context,[...contextFields])||!contextValid(context)||!['read','write','remove'].includes(action)||action!=='read'&&(!validInventoryExportReference(reference)||!same(reference!,context)))throw fail();
 const key=storageKey(context),db=await openExportJournal();
 try{return await new Promise((resolve,reject)=>{
  const tx=db.transaction('references',action==='read'?'readonly':'readwrite',{durability:'strict'}),store=tx.objectStore('references');let result:InventoryExportReference|null=null;
  tx.oncomplete=()=>resolve(result);tx.onerror=tx.onabort=()=>reject(fail());const read=store.get(key);
  read.onsuccess=()=>{const old=read.result;if(old&&(!exact(old,['key','reference'])||old.key!==key||!validInventoryExportReference(old.reference)||!same(old.reference,context))){tx.abort();return;}
   if(action==='read'){result=old?.reference||null;return;}
   if(old&&JSON.stringify(old.reference)!==JSON.stringify(reference)){tx.abort();return;}
   if(action==='write'){store.put({key,reference});result=reference!;}else store.delete(key);
  };
 });}catch{throw fail();}finally{db.close();}
}
export async function executeInventoryExport<T>(api:RackClickApi,reference:InventoryExportReference,steps:{write:()=>Promise<unknown>;pending:()=>void;send:()=>Promise<T>;current?:()=>boolean}):Promise<T>{
 if(!validInventoryExportReference(reference))throw new ApiError(422,'request_invalid');
 const csrf=api.csrf,check=()=>{if(!csrf||api.actorId!==reference.actorId||api.csrf!==csrf||steps.current&&!steps.current())throw new ApiError(409,'actor_changed');};
 check();await steps.write();check();steps.pending();check();return steps.send();
}
