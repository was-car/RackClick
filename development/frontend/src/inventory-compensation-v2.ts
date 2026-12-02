import {ApiError,type RackClickApi,type CompensationV2Intent} from './api.ts';
import {prepareCommand,type InventoryMutation} from './inventory-api.ts';
import {compensationUuid as uuid} from './inventory-compensation.ts';

export type CompensationEligibility={formatVersion:2;customerId:string;revision:number;causalOperationId:string|null;originalOperationId:string|null;sourceCommand:string|null;canUndo:boolean;canRedo:boolean;requiresLegacyPreview:boolean;unavailableCode:string|null};
export type CompensationImpactChange={table:string;id:string;ordinal:number;effect:'restore'|'delete'|'update';before:Record<string,unknown>|null;after:Record<string,unknown>|null};
export type CompensationImpact={formatVersion:2;direction:'undoV2'|'redoV2';originalOperationId:string;causalOperationId:string;evidenceRootSha256:string;impactCount:number;changes:CompensationImpactChange[]};
export type CompensationPreview={formatVersion:2;customerId:string;revision:number;previewId:string;expiresAtUtc:string;direction:'undoV2'|'redoV2';originalOperationId:string;causalOperationId:string;evidenceKind:'group'|'journal';evidenceOrigin:string;evidenceRootSha256:string;reservedCount:number;reservedProfile:'group-array-v2'|'native-uuid-stream-v1';impactCount:number;actorId:string;reservedPortIds:string[];impact:CompensationImpact;requiredCapability?:'inventory.edit'|'inventory.delete'};
const invalid=()=>new ApiError(200,'response_invalid');
const object=(value:any)=>!!value&&typeof value==='object'&&!Array.isArray(value);
const shape=(value:any,keys:string)=>object(value)&&Object.keys(value).sort().join()===keys.split(',').sort().join();
const count=(value:any)=>Number.isSafeInteger(value)&&value>=0;
const revision=(value:any)=>Number.isSafeInteger(value)&&value>0;
const digest=(value:any)=>typeof value==='string'&&/^[a-f0-9]{64}$/.test(value);
const utc=(value:any)=>typeof value==='string'&&/^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(?:\.\d{1,7})?Z$/.test(value)&&Number.isFinite(Date.parse(value));
const nullable=(value:any,check:(value:any)=>boolean)=>value===null||check(value);
const tables=new Set(['inventory_site','inventory_building','inventory_room','inventory_rack','inventory_device','inventory_port_group','inventory_port','inventory_connection','inventory_connection_endpoint']);
function current(api:RackClickApi,actorId:string,signal?:AbortSignal){
 if(signal?.aborted)throw new ApiError(409,'compensation_request_aborted');
 if(!uuid(actorId)||api.actorId!==actorId)throw new ApiError(409,'actor_changed');
}
function freeze<T>(value:T):T {if(value&&typeof value==='object'){for(const item of Object.values(value))freeze(item);Object.freeze(value);}return value;}
function validatePreview(p:any,customerId:string,operationId:string,expected:number,redo:boolean){
 if(!shape(p,'formatVersion,customerId,revision,previewId,expiresAtUtc,direction,originalOperationId,causalOperationId,evidenceKind,evidenceOrigin,evidenceRootSha256,reservedCount,reservedProfile,impactCount')
  ||p.formatVersion!==2||p.customerId!==customerId||p.revision!==expected||!uuid(p.previewId)||!utc(p.expiresAtUtc)||Date.parse(p.expiresAtUtc)<=Date.now()
  ||p.direction!==(redo?'redoV2':'undoV2')||!uuid(p.originalOperationId)||p.causalOperationId!==operationId
  ||!['group','journal'].includes(p.evidenceKind)||typeof p.evidenceOrigin!=='string'||!p.evidenceOrigin||!digest(p.evidenceRootSha256)
  ||!count(p.reservedCount)||!count(p.impactCount)||p.impactCount===0
  ||p.reservedProfile!==(p.evidenceKind==='group'?'group-array-v2':'native-uuid-stream-v1'))throw invalid();
}
function validateScopes(preview:any,reserved:any,impact:any){
 if(!Array.isArray(reserved)||reserved.length!==preview.reservedCount||!reserved.every(uuid)||new Set(reserved.map(id=>id.toLowerCase())).size!==reserved.length)throw invalid();
 if(!shape(impact,'formatVersion,direction,originalOperationId,causalOperationId,evidenceRootSha256,impactCount,changes')||impact.formatVersion!==2
  ||impact.direction!==preview.direction||impact.originalOperationId!==preview.originalOperationId||impact.causalOperationId!==preview.causalOperationId
  ||impact.evidenceRootSha256!==preview.evidenceRootSha256||impact.impactCount!==preview.impactCount||!Array.isArray(impact.changes)||impact.changes.length!==preview.impactCount)throw invalid();
 const seen=new Set<string>();
 for(const change of impact.changes){
  if(!shape(change,'table,id,ordinal,effect,before,after')||!tables.has(change.table)||!uuid(change.id)||!Number.isSafeInteger(change.ordinal)
   ||(change.table==='inventory_connection_endpoint'?![0,1].includes(change.ordinal):change.ordinal!==-1)
   ||!nullable(change.before,object)||!nullable(change.after,object)
   ||change.effect!==(change.before===null&&change.after!==null?'restore':change.before!==null&&change.after===null?'delete':change.before!==null&&change.after!==null?'update':null))throw invalid();
  const key=change.table+'/'+change.id.toLowerCase()+'/'+change.ordinal;if(seen.has(key))throw invalid();seen.add(key);
 }
}
export async function loadCompensationEligibility(api:RackClickApi,customerId:string,signal?:AbortSignal):Promise<CompensationEligibility>{
 const actor=api.actorId;current(api,actor,signal);if(!uuid(customerId))throw new ApiError(422,'request_invalid');
 const {data:p,etag}=await api.request('/customers/'+encodeURIComponent(customerId)+'/compensation/eligibility',{signal});current(api,actor,signal);
 if(!shape(p,'formatVersion,customerId,revision,causalOperationId,originalOperationId,sourceCommand,canUndo,canRedo,requiresLegacyPreview,unavailableCode')||p.formatVersion!==2
  ||p.customerId!==customerId||!revision(p.revision)||etag!=='"'+p.revision+'"'||!nullable(p.causalOperationId,uuid)||!nullable(p.originalOperationId,uuid)
  ||!nullable(p.sourceCommand,v=>typeof v==='string'&&!!v)||typeof p.canUndo!=='boolean'||typeof p.canRedo!=='boolean'||typeof p.requiresLegacyPreview!=='boolean'
  ||!nullable(p.unavailableCode,v=>typeof v==='string'&&!!v)||p.canUndo&&p.canRedo
  ||(p.canUndo||p.canRedo||p.requiresLegacyPreview)&&(!uuid(p.causalOperationId)||!uuid(p.originalOperationId)||!p.sourceCommand)
  ||(p.canUndo||p.canRedo)&&(p.requiresLegacyPreview||p.unavailableCode!==null))throw invalid();
 return freeze(p);
}
export async function loadCompensationPreview(api:RackClickApi,customerId:string,operationId:string,expected:number,redo:boolean,signal?:AbortSignal):Promise<CompensationPreview>{
 const actor=api.actorId;current(api,actor,signal);if(!uuid(customerId)||!uuid(operationId)||!revision(expected)||typeof redo!=='boolean')throw new ApiError(422,'request_invalid');
 const path='/customers/'+encodeURIComponent(customerId),type=redo?'operations.redo':'operations.compensate';
 const {data:preview,etag}=await api.request(path+'/commands/preview',{method:'POST',signal,headers:{'Content-Type':'application/json','X-RackClick-CSRF':api.csrf,'X-RackClick-Actor':actor,'If-Match':'"'+expected+'"'},body:JSON.stringify({type,payload:{operationId}})});
 current(api,actor,signal);validatePreview(preview,customerId,operationId,expected,redo);if(etag!=='"'+expected+'"')throw invalid();
 const base=path+'/compensation/previews/'+encodeURIComponent(preview.previewId);
 const [{data:reservedPortIds},{data:impact}]=await Promise.all([api.request(base+'/reserved-port-ids',{signal}),api.request(base+'/impact',{signal})]);
 current(api,actor,signal);validateScopes(preview,reservedPortIds,impact);
 return freeze({...preview,actorId:actor,reservedPortIds,impact});
}
export async function prepareCompensationMutation(api:RackClickApi,preview:CompensationPreview,actorId:string,signal?:AbortSignal):Promise<InventoryMutation>{
 current(api,actorId,signal);if(preview.actorId!==actorId)throw new ApiError(409,'actor_changed');
 const {actorId:_,reservedPortIds,impact,requiredCapability='inventory.edit',...header}=preview;
 if(requiredCapability!=='inventory.edit'&&requiredCapability!=='inventory.delete')throw new ApiError(422,'compensation_request_invalid');
 validatePreview(header,preview.customerId,preview.causalOperationId,preview.revision,preview.direction==='redoV2');validateScopes(header,reservedPortIds,impact);
 const body=JSON.stringify({previewId:preview.previewId,expectedRevision:preview.revision,acknowledgedImpact:true,reservedPortIds,acknowledgedReserved:reservedPortIds.length>0});
 const {data:ack}=await api.request('/customers/'+encodeURIComponent(preview.customerId)+'/compensation/previews/'+encodeURIComponent(preview.previewId)+'/ack',{
  method:'POST',signal,headers:{'Content-Type':'application/json','X-RackClick-CSRF':api.csrf,'X-RackClick-Actor':actorId},body});current(api,actorId,signal);
 if(!shape(ack,'consentId,previewId,expiresAtUtc')||!uuid(ack.consentId)||ack.previewId!==preview.previewId||!utc(ack.expiresAtUtc)
  ||Date.parse(ack.expiresAtUtc)!==Date.parse(preview.expiresAtUtc)||Date.parse(ack.expiresAtUtc)<=Date.now())throw invalid();
 const compensationV2:CompensationV2Intent=Object.freeze({previewId:preview.previewId,originalOperationId:preview.originalOperationId,causalOperationId:preview.causalOperationId,
  direction:preview.direction,evidenceRootSha256:preview.evidenceRootSha256,impactCount:preview.impactCount,requiredCapability});
 return Object.freeze({...prepareCommand(api,preview.customerId,preview.direction==='redoV2'?'operations.redo':'operations.compensate',{operationId:preview.causalOperationId},preview.revision,actorId),consentId:ack.consentId,compensationV2});
}
