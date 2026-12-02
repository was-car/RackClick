import {ApiError,type RackClickApi,type Session} from './api.ts';
import {inventoryJsonExportAllowed,validateInventoryJsonCollections} from './inventory-json-export.ts';

export type InventoryRackJsonExportRequest=Readonly<{actorId:string;customerId:string;rackId:string;revision:number;requestId:string;body:string}>;
const uuid=(v:any)=>typeof v==='string'&&/^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(v)&&v!=='00000000-0000-0000-0000-000000000000';
const keys=(v:any,wanted:string)=>!!v&&typeof v==='object'&&!Array.isArray(v)&&Object.keys(v).sort().join()===wanted.split(',').sort().join();
const invalid=():never=>{throw new ApiError(200,'response_invalid',true);};
export function prepareInventoryRackJsonExport(api:RackClickApi,actorId:string,customerId:string,rackId:string,revision:number):InventoryRackJsonExportRequest{
 if(api.actorId!==actorId||!uuid(actorId))throw new ApiError(409,'actor_changed');
 if(!uuid(customerId)||!uuid(rackId)||!Number.isSafeInteger(revision)||revision<1)throw new ApiError(422,'request_invalid');
 return Object.freeze({actorId,customerId,rackId,revision,requestId:crypto.randomUUID(),body:JSON.stringify({formatVersion:1,scope:'rack'})});
}
function validOperation(operation:InventoryRackJsonExportRequest){
 return keys(operation,'actorId,customerId,rackId,revision,requestId,body')&&[operation.actorId,operation.customerId,operation.rackId,operation.requestId].every(uuid)&&Number.isSafeInteger(operation.revision)&&operation.revision>0&&operation.body==='{"formatVersion":1,"scope":"rack"}';
}
// A closed component may include other racks and room objects. It never silently includes a disconnected device.
function validateComponent(inventory:any,rackId:string){
 const devices=new Map<string,any>(inventory.devices.map((d:any)=>[d.id,d])),owners=new Map<string,string>(inventory.ports.map((p:any)=>[p.id,p.deviceId]));
 if(!inventory.racks.some((r:any)=>r.id===rackId))invalid();
 const edges=new Map<string,string[]>();
 const edge=(a:string,b:string)=>{if(!devices.has(a)||!devices.has(b))invalid();if(!edges.has(a))edges.set(a,[]);if(!edges.has(b))edges.set(b,[]);edges.get(a)!.push(b);edges.get(b)!.push(a);};
 for(const d of devices.values())if(d.mountParentId)edge(d.id,d.mountParentId);
 for(const c of inventory.connections){const a=owners.get(c.fromPortId),b=owners.get(c.toPortId);if(!a||!b)invalid();edge(a!,b!);}
 const selected=new Set<string>(),queue:string[]=[];
 for(const d of devices.values())if(d.rackId===rackId){selected.add(d.id);queue.push(d.id);}
 for(let offset=0;offset<queue.length;offset++)for(const target of edges.get(queue[offset])||[])if(!selected.has(target)){selected.add(target);queue.push(target);}
 if(selected.size!==devices.size)invalid();
 const racks=new Set([rackId]);for(const d of devices.values())if(d.rackId)racks.add(d.rackId);
 if(inventory.racks.length!==racks.size||inventory.racks.some((r:any)=>!racks.has(r.id)))invalid();
 const rooms=new Set<string>();for(const d of devices.values())if(d.roomId)rooms.add(d.roomId);for(const r of inventory.racks)if(r.roomId)rooms.add(r.roomId);
 if(inventory.rooms.length!==rooms.size||inventory.rooms.some((r:any)=>!rooms.has(r.id)))invalid();
 const buildings=new Set<string>(inventory.rooms.map((r:any)=>r.buildingId));
 if(inventory.buildings.length!==buildings.size||inventory.buildings.some((b:any)=>!buildings.has(b.id)))invalid();
 const sites=new Set<string>(inventory.buildings.map((b:any)=>b.siteId));
 if(inventory.sites.length!==sites.size||inventory.sites.some((s:any)=>!sites.has(s.id)))invalid();
}
export async function validateInventoryRackJsonExport(data:any,operation:InventoryRackJsonExportRequest){
 const a=data?.archive;
 if(!validOperation(operation)||!keys(data,'kind,customerId,rackId,revision,requestId,operationId,archive')||data.kind!=='inventoryRackExport'||data.customerId!==operation.customerId||data.rackId!==operation.rackId||data.revision!==operation.revision||data.requestId!==operation.requestId||!uuid(data.operationId)||!keys(a,'format,scope,filename,contentType,encoding,rowCount,byteLength,sha256,contentBase64')||!['RackClickInventoryRack-v1','RackClickInventoryRack-v2'].includes(a.format)||a.scope!=='rack'||a.filename!==`rackclick-rack-${operation.rackId}-r${operation.revision}.json`||a.contentType!=='application/json; charset=utf-8'||a.encoding!=='utf-8'||!Number.isSafeInteger(a.rowCount)||a.rowCount<0||a.rowCount>100000||!Number.isSafeInteger(a.byteLength)||a.byteLength<1||a.byteLength>4194304||typeof a.sha256!=='string'||!/^[a-f0-9]{64}$/.test(a.sha256)||typeof a.contentBase64!=='string'||a.contentBase64.length>5592408||a.contentBase64.length%4!==0||!/^[A-Za-z0-9+/]*={0,2}$/.test(a.contentBase64))invalid();
 let bytes:Uint8Array;
 try{const text=atob(a.contentBase64);if(btoa(text)!==a.contentBase64)invalid();bytes=Uint8Array.from(text,c=>c.charCodeAt(0));}catch{invalid();}
 if(bytes!.length!==a.byteLength||bytes![0]===239&&bytes![1]===187&&bytes![2]===191)invalid();
 const digest=Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',bytes!)),n=>n.toString(16).padStart(2,'0')).join('');if(digest!==a.sha256)invalid();
 let document:any;try{document=JSON.parse(new TextDecoder('utf-8',{fatal:true}).decode(bytes!));}catch{invalid();}
 const topology=document?.formatVersion===2;
 if(!keys(document,topology?'formatVersion,kind,scope,customerId,rackId,revision,closure,inventory,features':'formatVersion,kind,scope,customerId,rackId,revision,closure,inventory')||(!topology&&document.formatVersion!==1)||a.format!=='RackClickInventoryRack-v'+document.formatVersion||document.kind!=='RackClickInventoryRack'||document.scope!=='rack'||document.customerId!==operation.customerId||document.rackId!==operation.rackId||document.revision!==operation.revision||document.closure!=='connectedComponentV1'||topology&&(!Array.isArray(document.features)||document.features.length!==1||document.features[0]!=='internalTopologyV1'))invalid();
 validateInventoryJsonCollections(document.inventory,operation.customerId,document.revision,a.rowCount,topology);validateComponent(document.inventory,operation.rackId);
 return {result:data,bytes:bytes!,document};
}
function capture(api:RackClickApi,operation:InventoryRackJsonExportRequest,signal?:AbortSignal){
 const csrf=api.csrf;
 const check=()=>{if(signal?.aborted||!validOperation(operation)||api.actorId!==operation.actorId||api.csrf!==csrf)throw new ApiError(409,'actor_changed');};check();return check;
}
const route=(operation:InventoryRackJsonExportRequest)=>'/customers/'+operation.customerId+'/racks/'+operation.rackId+'/exports/inventory-json';
export async function sendInventoryRackJsonExport(api:RackClickApi,operation:InventoryRackJsonExportRequest,signal?:AbortSignal){
 const check=capture(api,operation,signal);if(!api.csrf)throw new ApiError(401,'authentication_required');
 const {data}=await api.request(route(operation),{method:'POST',signal,headers:{'Content-Type':'application/json','X-RackClick-CSRF':api.csrf,'X-RackClick-Actor':operation.actorId,'If-Match':'"'+operation.revision+'"','Idempotency-Key':operation.requestId},body:operation.body});check();const value=await validateInventoryRackJsonExport(data,operation);check();return value;
}
export async function recoverInventoryRackJsonExport(api:RackClickApi,operation:InventoryRackJsonExportRequest,signal?:AbortSignal){
 const check=capture(api,operation,signal);const {data}=await api.request(route(operation)+'/operations/'+operation.requestId,{signal});check();
 if(!keys(data,'state,customerId,rackId,requestId,operation')||data.customerId!==operation.customerId||data.rackId!==operation.rackId||data.requestId!==operation.requestId||!['committed','notRecorded'].includes(data.state))invalid();
 if(data.state==='notRecorded'){if(data.operation!==null)invalid();return null;}
 const value=await validateInventoryRackJsonExport(data.operation,operation);check();return value;
}
export function downloadInventoryRackJsonExport(value:Awaited<ReturnType<typeof validateInventoryRackJsonExport>>,api:RackClickApi,session:Session,customerId:string,rackId:string){
 if(!inventoryJsonExportAllowed(api,session,customerId)||value.result.customerId!==customerId||value.result.rackId!==rackId)throw new ApiError(403,'forbidden');
 const url=URL.createObjectURL(new Blob([value.bytes],{type:'application/json;charset=utf-8'})),link=document.createElement('a');
 try{link.href=url;link.download=value.result.archive.filename;document.body.appendChild(link);link.click();}finally{link.remove();setTimeout(()=>URL.revokeObjectURL(url),2000);}
}
