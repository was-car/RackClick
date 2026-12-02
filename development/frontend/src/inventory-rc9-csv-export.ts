import {ApiError,allows,type RackClickApi,type Session,type Resource} from './api.ts';

type Target=Readonly<{customerId:string;revision:number}>;
type Intent=Readonly<{formatVersion:1;scope:'customer'|'customers';language:'en'|'de'|'es';customers:readonly Target[]}>;
export type InventoryRc9CsvExportContext=Readonly<{origin:string;houseId:string;actorId:string}>;
export type InventoryRc9CsvExportOperation=Readonly<{houseId:string;actorId:string;requestId:string;intentSha256:string;body:string}>;
export type InventoryRc9CsvExportReference=Readonly<InventoryRc9CsvExportContext&{scope:Intent['scope'];language:Intent['language'];customers:readonly Target[];requestId:string;intentSha256:string}>;
export type InventoryRc9CsvExportValidated={result:any;bytes:Uint8Array;houseId:string;actorId:string};
export type InventoryRc9CsvExportStatus={state:'committed'|'notRecorded'|'cancelled';operation:InventoryRc9CsvExportValidated|null};
const uuid=(v:any):v is string=>typeof v==='string'&&/^[a-f0-9]{8}(-[a-f0-9]{4}){3}-[a-f0-9]{12}$/.test(v)&&v!=='00000000-0000-0000-0000-000000000000';
const hash=(v:any)=>typeof v==='string'&&/^[a-f0-9]{64}$/.test(v);
const keys=(v:any,names:string[])=>!!v&&typeof v==='object'&&!Array.isArray(v)&&Object.keys(v).sort().join()===names.slice().sort().join();
const invalid=():never=>{throw new ApiError(200,'response_invalid',true);};
const badRequest=():never=>{throw new ApiError(422,'request_invalid');};
const baseFields=['origin','houseId','actorId'];
const referenceFields=[...baseFields,'scope','language','customers','requestId','intentSha256'];
const positive=(v:any)=>Number.isSafeInteger(v)&&v>0;
const targetValid=(v:any)=>keys(v,['customerId','revision'])&&uuid(v.customerId)&&positive(v.revision);
function intentValid(v:any):v is Intent {
 return keys(v,['formatVersion','scope','language','customers'])&&v.formatVersion===1&&['customer','customers'].includes(v.scope)&&['en','de','es'].includes(v.language)&&Array.isArray(v.customers)&&v.customers.length>=1&&v.customers.length<=500&&(v.scope!=='customer'||v.customers.length===1)&&v.customers.every(targetValid)&&v.customers.every((t:Target,i:number)=>i===0||v.customers[i-1].customerId<t.customerId);
}
function contextValid(v:any):boolean {
 try {const u=new URL(v.origin);return ['http:','https:'].includes(u.protocol)&&u.origin===v.origin&&uuid(v.houseId)&&uuid(v.actorId);}catch{return false;}
}
const canonical=(v:any):string=>v===null||typeof v!=='object'?JSON.stringify(v):Array.isArray(v)?'['+v.map(canonical).join(',')+']':'{'+Object.keys(v).sort().map(k=>JSON.stringify(k)+':'+canonical(v[k])).join(',')+'}';
const sha256=async(bytes:Uint8Array)=>Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',bytes)),b=>b.toString(16).padStart(2,'0')).join('');
const intentHash=(houseId:string,actorId:string,intent:Intent)=>sha256(new TextEncoder().encode(canonical({version:1,houseId,actorId,action:'reports.rc9Csv.export',intent})));
const intentOf=(reference:InventoryRc9CsvExportReference):Intent=>({formatVersion:1,scope:reference.scope,language:reference.language,customers:reference.customers});
const freezeTargets=(customers:readonly Target[])=>Object.freeze(customers.map(t=>Object.freeze({customerId:t.customerId,revision:t.revision})));

export function inventoryRc9CsvExportAllowed(api:RackClickApi,session:Session,customerId:string) {
 return !!session&&api.actorId===session.user.id&&!!api.csrf&&api.csrf===session.csrf&&uuid(customerId)&&allows(session,'inventory.read',customerId)&&allows(session,'reports.export',customerId);
}
export function authorizedInventoryRc9CsvCustomers(api:RackClickApi,session:Session,resources:Resource[]):Resource[] {
 if(!Array.isArray(resources)||resources.length>10000||resources.some(r=>!uuid(r?.id)||typeof r.name!=='string'||!positive(r.revision))||new Set(resources.map(r=>r.id)).size!==resources.length)throw new ApiError(200,'response_invalid');
 return resources.filter(r=>inventoryRc9CsvExportAllowed(api,session,r.id)).slice().sort((a,b)=>a.id<b.id?-1:a.id>b.id?1:0);
}
export async function prepareInventoryRc9CsvExport(api:RackClickApi,session:Session,input:{scope:Intent['scope'];language:Intent['language'];customers:readonly Target[]}):Promise<InventoryRc9CsvExportOperation> {
 if(!session||!uuid(session.user?.id)||!uuid(session.user.houseId)||api.actorId!==session.user.id||!api.csrf||api.csrf!==session.csrf)throw new ApiError(409,'actor_changed');
 if(!keys(input,['scope','language','customers'])||!Array.isArray(input.customers)||input.customers.length>500||!input.customers.every(targetValid))badRequest();
 const customers=freezeTargets(input.customers.slice().sort((a,b)=>a.customerId<b.customerId?-1:a.customerId>b.customerId?1:0));
 const intent:Intent={formatVersion:1,scope:input.scope,language:input.language,customers};if(!intentValid(intent))badRequest();
 if(!customers.every(t=>inventoryRc9CsvExportAllowed(api,session,t.customerId)))throw new ApiError(403,'forbidden');
 const actorId=api.actorId,houseId=session.user.houseId,csrf=api.csrf,intentSha256=await intentHash(houseId,actorId,intent);
 if(api.actorId!==actorId||api.csrf!==csrf||session.csrf!==csrf)throw new ApiError(409,'actor_changed');
 return Object.freeze({houseId,actorId,requestId:crypto.randomUUID(),intentSha256,body:JSON.stringify(intent)});
}
export function validInventoryRc9CsvExportReference(v:any):v is InventoryRc9CsvExportReference {
 return keys(v,referenceFields)&&contextValid(v)&&uuid(v.requestId)&&hash(v.intentSha256)&&intentValid({formatVersion:1,scope:v.scope,language:v.language,customers:v.customers});
}
function operationIntent(operation:InventoryRc9CsvExportOperation):Intent {
 let intent:any;try {intent=JSON.parse(operation.body);}catch{badRequest();}
 if(!keys(operation,['houseId','actorId','requestId','intentSha256','body'])||!uuid(operation.houseId)||!uuid(operation.actorId)||!uuid(operation.requestId)||!hash(operation.intentSha256)||!intentValid(intent)||operation.body!==JSON.stringify(intent))badRequest();
 return intent;
}
export function inventoryRc9CsvExportReference(context:InventoryRc9CsvExportContext,operation:InventoryRc9CsvExportOperation):InventoryRc9CsvExportReference {
 const intent=operationIntent(operation),reference={...context,scope:intent.scope,language:intent.language,customers:freezeTargets(intent.customers),requestId:operation.requestId,intentSha256:operation.intentSha256};
 if(!keys(context,baseFields)||!validInventoryRc9CsvExportReference(reference)||context.actorId!==operation.actorId||context.houseId!==operation.houseId)badRequest();
 return Object.freeze(reference);
}
export function inventoryRc9CsvExportOperation(reference:InventoryRc9CsvExportReference):InventoryRc9CsvExportOperation {
 if(!validInventoryRc9CsvExportReference(reference))badRequest();
 return Object.freeze({houseId:reference.houseId,actorId:reference.actorId,requestId:reference.requestId,intentSha256:reference.intentSha256,body:JSON.stringify(intentOf(reference))});
}

const headers=['Rack','From Device','From Port#','From Type','To Device','To Port#','To Type','Cable/Note','Cross-Rack','Patch Status','Created'];
// Match .NET TrimStart/Unicode White_Space, which includes NEL and excludes BOM.
const protectedValue=(value:string)=>value.startsWith("'")||/^[\t\r\n]/.test(value)||/^\p{White_Space}*[=+@-]/u.test(value)?"'"+value:value;
function safeCell(value:string) {
 if(value.includes('\0'))invalid();
 const raw=value.startsWith("'")?value.slice(1):value;if(protectedValue(raw)!==value)invalid();
}
// Closed wire dialect: quoted fields, doubled quotes and a final CRLF, including zero data rows.
function validateCsv(text:string,intent:Intent,rowCount:number) {
 const expected=intent.scope==='customers'?[({en:'Client',de:'Kunde',es:'Cliente'})[intent.language],...headers]:headers;
 let i=0,rows=0;
 while(i<text.length) {
  const cells:string[]=[];
  for(;;) {
   if(text[i++]!=='"')invalid();let value='',closed=false;
   while(i<text.length) {const c=text[i++];if(c!=='"'){value+=c;continue;}if(text[i]==='"'){value+='"';i++;}else{closed=true;break;}}
   if(!closed)invalid();cells.push(value);if(cells.length>expected.length)invalid();
   if(text[i]===','){i++;continue;}if(text[i]!=='\r'||text[i+1]!=='\n')invalid();i+=2;break;
  }
  if(cells.length!==expected.length)invalid();
  if(rows===0){if(cells.some((v,n)=>v!==expected[n]))invalid();}else cells.forEach(safeCell);
  if(++rows>10001)invalid();
 }
 if(rows!==rowCount+1)invalid();
}
export async function validateInventoryRc9CsvExport(data:any,operation:InventoryRc9CsvExportOperation,check:()=>void=()=>{}):Promise<InventoryRc9CsvExportValidated> {
 const intent=operationIntent(operation),computed=await intentHash(operation.houseId,operation.actorId,intent);check();if(computed!==operation.intentSha256)invalid();
 const a=data?.report;
 if(!keys(data,['kind','requestId','operationId','intentSha256','scope','language','customers','report'])||data.kind!=='inventoryRc9CsvExport'||data.requestId!==operation.requestId||!uuid(data.operationId)||data.intentSha256!==operation.intentSha256||data.scope!==intent.scope||data.language!==intent.language||canonical(data.customers)!==canonical(intent.customers)||!keys(a,['format','filename','contentType','encoding','csvValueEncoding','rowCount','byteLength','sha256','contentBase64'])||a.format!=='rc9-integrated-connections-v1'||a.filename!=='rackclick-connections-'+operation.requestId+'.csv'||a.contentType!=='text/csv; charset=utf-8'||a.encoding!=='utf-8-bom'||a.csvValueEncoding!=='spreadsheet-safe-apostrophe-v1'||!Number.isSafeInteger(a.rowCount)||a.rowCount<0||a.rowCount>10000||!positive(a.byteLength)||a.byteLength>4194304||!hash(a.sha256)||typeof a.contentBase64!=='string'||a.contentBase64.length>5592408||a.contentBase64.length%4!==0||!/^[A-Za-z0-9+/]*={0,2}$/.test(a.contentBase64))invalid();
 let bytes:Uint8Array;try {const decoded=atob(a.contentBase64);if(btoa(decoded)!==a.contentBase64)invalid();bytes=Uint8Array.from(decoded,c=>c.charCodeAt(0));}catch{invalid();}
 if(bytes!.length!==a.byteLength||bytes![0]!==239||bytes![1]!==187||bytes![2]!==191)invalid();
 const digest=await sha256(bytes!);check();if(digest!==a.sha256)invalid();
 let text:string;try{text=new TextDecoder('utf-8',{fatal:true,ignoreBOM:true}).decode(bytes!.subarray(3));}catch{invalid();}
 validateCsv(text!,intent,a.rowCount);return {result:data,bytes:bytes!,houseId:operation.houseId,actorId:operation.actorId};
}
function fence(api:RackClickApi,operation:InventoryRc9CsvExportOperation,signal?:AbortSignal,current?:()=>boolean) {
 const csrf=api.csrf;const check=()=>{if(signal?.aborted||!csrf||api.actorId!==operation.actorId||api.csrf!==csrf||current&&!current())throw new ApiError(409,'actor_changed');};check();return {csrf,check};
}
async function boundIntent(operation:InventoryRc9CsvExportOperation,check:()=>void) {
 const intent=operationIntent(operation),computed=await intentHash(operation.houseId,operation.actorId,intent);check();if(computed!==operation.intentSha256)badRequest();
}
export async function sendInventoryRc9CsvExport(api:RackClickApi,operation:InventoryRc9CsvExportOperation,signal?:AbortSignal,current?:()=>boolean) {
 const {csrf,check}=fence(api,operation,signal,current);await boundIntent(operation,check);check();
 const {data}=await api.request('/exports/rc9-connections-csv',{method:'POST',signal,headers:{'Content-Type':'application/json','X-RackClick-CSRF':csrf,'X-RackClick-Actor':operation.actorId,'Idempotency-Key':operation.requestId},body:operation.body});check();
 const result=await validateInventoryRc9CsvExport(data,operation,check);check();return result;
}
async function validateStatus(data:any,operation:InventoryRc9CsvExportOperation,check:()=>void):Promise<InventoryRc9CsvExportStatus> {
 if(!keys(data,['state','requestId','intentSha256','operation'])||!['committed','notRecorded','cancelled'].includes(data.state)||data.requestId!==operation.requestId||data.intentSha256!==operation.intentSha256)invalid();
 if(data.state!=='committed'){if(data.operation!==null)invalid();return {state:data.state,operation:null};}
 const value=await validateInventoryRc9CsvExport(data.operation,operation,check);check();return {state:'committed',operation:value};
}
export async function recoverInventoryRc9CsvExport(api:RackClickApi,operation:InventoryRc9CsvExportOperation,signal?:AbortSignal,current?:()=>boolean) {
 const {check}=fence(api,operation,signal,current);await boundIntent(operation,check);check();
 const {data}=await api.request('/exports/rc9-connections-csv/operations/'+operation.requestId+'?intentSha256='+operation.intentSha256,{signal});check();
 const result=await validateStatus(data,operation,check);check();return result;
}
export async function cancelInventoryRc9CsvExport(api:RackClickApi,operation:InventoryRc9CsvExportOperation,signal?:AbortSignal,current?:()=>boolean) {
 const {csrf,check}=fence(api,operation,signal,current);await boundIntent(operation,check);check();
 const {data}=await api.request('/exports/rc9-connections-csv/operations/'+operation.requestId+'/cancel?intentSha256='+operation.intentSha256,{method:'POST',signal,headers:{'Content-Type':'application/json','X-RackClick-CSRF':csrf,'X-RackClick-Actor':operation.actorId,'Idempotency-Key':operation.requestId},body:operation.body});check();
 const result=await validateStatus(data,operation,check);check();return result;
}

const journalKey=(context:InventoryRc9CsvExportContext)=>JSON.stringify([context.origin,context.houseId,context.actorId]);
const sameContext=(reference:InventoryRc9CsvExportReference,context:InventoryRc9CsvExportContext)=>baseFields.every(k=>(reference as any)[k]===(context as any)[k]);
export async function inventoryRc9CsvExportJournal(action:'read'|'write'|'remove',context:InventoryRc9CsvExportContext,reference?:InventoryRc9CsvExportReference):Promise<InventoryRc9CsvExportReference|null> {
 const fail=()=>new ApiError(0,'inventory_rc9_csv_storage');
 if(!keys(context,baseFields)||!contextValid(context)||!['read','write','remove'].includes(action)||action!=='read'&&(!validInventoryRc9CsvExportReference(reference)||!sameContext(reference!,context)))throw fail();
 let db:IDBDatabase;try {db=await new Promise((resolve,reject)=>{let blocked=false;const request=indexedDB.open('RackClick.InventoryRc9CsvExport.v1',1);request.onupgradeneeded=()=>request.result.createObjectStore('pending',{keyPath:'key'});request.onsuccess=()=>{if(blocked)request.result.close();else resolve(request.result);};request.onerror=request.onblocked=()=>{blocked=true;reject(fail());};});}catch{throw fail();}
 try {return await new Promise((resolve,reject)=>{const key=journalKey(context),tx=db.transaction('pending',action==='read'?'readonly':'readwrite',{durability:'strict'}),store=tx.objectStore('pending');let result:InventoryRc9CsvExportReference|null=null;
  tx.oncomplete=()=>resolve(result);tx.onerror=tx.onabort=()=>reject(fail());const read=store.get(key);
  read.onsuccess=()=>{const old=read.result;if(old&&(!keys(old,['key','reference'])||old.key!==key||!validInventoryRc9CsvExportReference(old.reference)||!sameContext(old.reference,context))){tx.abort();return;}
   if(action==='read'){result=old?.reference||null;return;}if(old&&canonical(old.reference)!==canonical(reference)){tx.abort();return;}
   if(action==='write'){store.put({key,reference});result=reference!;}else store.delete(key);
  };
 });}catch{throw fail();}finally{db.close();}
}
export async function executeInventoryRc9CsvExport<T>(api:RackClickApi,reference:InventoryRc9CsvExportReference,steps:{write:()=>Promise<unknown>;pending?:(r:InventoryRc9CsvExportReference)=>void;send:()=>Promise<T>;current?:()=>boolean}):Promise<T> {
 if(!validInventoryRc9CsvExportReference(reference))badRequest();const {check}=fence(api,inventoryRc9CsvExportOperation(reference),undefined,steps.current);
 check();await steps.write();check();steps.pending?.(reference);check();const result=await steps.send();check();return result;
}
export function downloadInventoryRc9CsvExport(validated:InventoryRc9CsvExportValidated,api:RackClickApi,session:Session) {
 const data=validated.result;
 if(session.user.houseId!==validated.houseId||session.user.id!==validated.actorId||!Array.isArray(data?.customers)||!data.customers.length||!data.customers.every((t:Target)=>inventoryRc9CsvExportAllowed(api,session,t.customerId)))throw new ApiError(403,'forbidden');
 const url=URL.createObjectURL(new Blob([validated.bytes],{type:'text/csv;charset=utf-8'})),link=document.createElement('a');
 try {link.href=url;link.download=data.report.filename;document.body.appendChild(link);link.click();}finally{link.remove();setTimeout(()=>URL.revokeObjectURL(url),2000);}
}
