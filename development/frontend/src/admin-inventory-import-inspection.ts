import {ApiError,type RackClickApi} from './api.ts';
import {INVENTORY_ARCHIVE_MAX_BYTES,type InventoryDataContext} from './admin-inventory-data.ts';

export type InspectionView='records'|'connections'|'occupations';
export type InspectionQuery={view:InspectionView;offset:number;limit:number;reference?:string};
type Stage={stageId:string;originalSha256:string;byteLength:number};
type Authority={current?:()=>boolean;signal?:AbortSignal};
const hash=(v:unknown):v is string=>typeof v==='string'&&/^[a-f0-9]{64}$/.test(v);
const uuid=(v:unknown)=>typeof v==='string'&&/^[a-f0-9]{8}(-[a-f0-9]{4}){3}-[a-f0-9]{12}$/.test(v)&&v!=='00000000-0000-0000-0000-000000000000';
const integer=(v:unknown):v is number=>Number.isSafeInteger(v)&&(v as number)>=0;
const text=(v:unknown):v is string=>typeof v==='string'&&v.length<=INVENTORY_ARCHIVE_MAX_BYTES;
const exact=(v:any,keys:string[])=>!!v&&typeof v==='object'&&!Array.isArray(v)&&Object.keys(v).sort().join()===keys.slice().sort().join();
const boundedRaw=(raw:any,length:any,truncated:any)=>typeof raw==='string'&&raw.length<=8192&&integer(length)&&length>0&&typeof truncated==='boolean'&&(truncated?length>raw.length:length===raw.length);
function validQuery(v:any):v is InspectionQuery{
 return exact(v,['view','offset','limit',...(v?.reference===undefined?[]:['reference'])])&&['records','connections','occupations'].includes(v.view)&&integer(v.offset)&&integer(v.limit)&&v.limit>=1&&v.limit<=50&&(v.reference===undefined||v.reference===''||hash(v.reference))&&!(v.view==='occupations'&&v.reference);
}
function validStage(v:any):v is Stage{return uuid(v?.stageId)&&hash(v.originalSha256)&&integer(v.byteLength)&&v.byteLength>0&&v.byteLength<=INVENTORY_ARCHIVE_MAX_BYTES;}
function validContext(v:InventoryDataContext){try{const u=new URL(v.origin);return uuid(v.actorId)&&uuid(v.houseId)&&u.origin===v.origin&&['http:','https:'].includes(u.protocol);}catch{return false;}}
function validReference(v:any,endpoint=false){
 return exact(v,endpoint?['field','ordinal','referenceKey','rawReference','referenceTruncated','uses','owners']:['referenceKey','sourceKey','rawReference','referenceTruncated','uses','owners'])&&hash(v.referenceKey)&&typeof v.rawReference==='string'&&v.rawReference.length<=8192&&typeof v.referenceTruncated==='boolean'&&integer(v.uses)&&integer(v.owners)&&(endpoint?['fp','tp','fromPortId','toPortId'].includes(v.field)&&integer(v.ordinal):text(v.sourceKey)&&v.sourceKey.length>0);
}
function validRecord(v:any,connection:boolean){
 return exact(v,['index','sourceKey','path','collection','valueKind','rawJson','rawLength','rawTruncated','ids',...(connection?['endpoints']:[])])&&integer(v.index)&&text(v.sourceKey)&&v.sourceKey.length>0&&text(v.path)&&v.path.startsWith('$')&&text(v.collection)&&v.collection.length>0&&['object','array','string','number','true','false','null'].includes(v.valueKind)&&boundedRaw(v.rawJson,v.rawLength,v.rawTruncated)&&Array.isArray(v.ids)&&v.ids.every((id:any)=>exact(id,['field','ordinal','rawJson','rawLength','rawTruncated'])&&text(id.field)&&integer(id.ordinal)&&boundedRaw(id.rawJson,id.rawLength,id.rawTruncated))&&(!connection||Array.isArray(v.endpoints)&&v.endpoints.every((e:any)=>validReference(e,true)));
}
export function confirmedInventoryImportInspection(data:any,stage:Stage,query:InspectionQuery){
 const fail=()=>{throw new ApiError(200,'response_invalid');};
 if(!validStage(stage)||!validQuery(query)||!exact(data,['kind','inspectionVersion','stageId','originalSha256','byteLength','normalization','view','offset','limit','total','nextOffset','parse','recordsComplete','rawTextLimit','counts','items'])||data.kind!=='inventoryImportInspection'||data.inspectionVersion!==1||data.stageId!==stage.stageId||data.originalSha256!==stage.originalSha256||data.byteLength!==stage.byteLength||data.normalization!=='notApplied'||data.view!==query.view||data.offset!==query.offset||data.limit!==query.limit||!integer(data.total)||data.rawTextLimit!==8192||typeof data.recordsComplete!=='boolean'||!exact(data.counts,['records','connections','occupations'])||!Object.values(data.counts).every(integer)||data.counts.records>100000||data.counts.connections>data.counts.records||!Array.isArray(data.items)||data.items.length!==Math.min(query.limit,Math.max(0,data.total-query.offset))||data.total>data.counts[query.view]||!query.reference&&data.total!==data.counts[query.view])return fail();
 const next=query.offset+data.items.length<data.total?query.offset+data.items.length:null;
 if(data.nextOffset!==next)return fail();
 const p=data.parse;
 if(!exact(p,['validJson','code','lineNumber','bytePositionInLine'])||typeof p.validJson!=='boolean'||!(p.lineNumber===null||integer(p.lineNumber))||!(p.bytePositionInLine===null||integer(p.bytePositionInLine)))return fail();
 if(p.validJson){if(p.lineNumber!==null||p.bytePositionInLine!==null||p.code!==(data.recordsComplete?null:'import_inspection_record_limit'))return fail();}
 else if(p.code!=='import_inspection_json_invalid'||!integer(p.lineNumber)||!integer(p.bytePositionInLine)||Object.values(data.counts).some(n=>n!==0)||data.items.length)return fail();
 let prior=-1;const references=new Set<string>();
 for(const item of data.items){
  if(query.view==='occupations'){if(!validReference(item)||references.has(item.referenceKey))return fail();references.add(item.referenceKey);}
  else{if(!validRecord(item,query.view==='connections')||item.index<=prior||query.reference&&(query.view==='records'?item.collection!=='ports':!item.endpoints.some((e:any)=>e.referenceKey===query.reference)))return fail();prior=item.index;}
 }
 return data;
}
export async function readInventoryImportInspection(api:RackClickApi,context:InventoryDataContext,stage:Stage,query:InspectionQuery={view:'records',offset:0,limit:25},authority:Authority={}){
 if(!validContext(context)||!validStage(stage)||!validQuery(query))throw new ApiError(422,'request_invalid');
 const csrf=api.csrf;
 const check=()=>{if(api.actorId!==context.actorId||api.csrf!==csrf||authority.current&&!authority.current())throw new ApiError(409,'actor_changed');if(authority.signal?.aborted)throw new ApiError(409,'inventory_import_inspection_cancelled');if(!csrf)throw new ApiError(401,'authentication_required');};
 check();const params=new URLSearchParams({view:query.view,offset:String(query.offset),limit:String(query.limit)});if(query.reference)params.set('reference',query.reference);
 const snapshot={...query},info={...stage};
 let response;try{response=await api.request('/imports/'+info.stageId+'/inspection?'+params,{method:'GET',signal:authority.signal,headers:{'X-RackClick-Actor':context.actorId,'X-RackClick-CSRF':csrf}});}catch(e){check();throw e;}
 check();return confirmedInventoryImportInspection(response.data,info,snapshot);
}

export type InventoryImportOriginal={mode:'text';text:string;bom:boolean;byteLength:number}|{mode:'hex';bytes:Uint8Array;bom:false;byteLength:number};
// Only consume the P01 download's verified Blob. Never reconstruct JSON: duplicate
// properties and malformed input must remain visible exactly as submitted.
export async function decodeInventoryImportOriginal(blob:Blob):Promise<InventoryImportOriginal>{
 if(!(blob instanceof Blob)||blob.size<1||blob.size>INVENTORY_ARCHIVE_MAX_BYTES)throw new ApiError(422,'request_invalid');
 const bytes=new Uint8Array(await blob.arrayBuffer());
 try{return {mode:'text',text:new TextDecoder('utf-8',{fatal:true,ignoreBOM:true}).decode(bytes),bom:bytes[0]===239&&bytes[1]===187&&bytes[2]===191,byteLength:bytes.length};}
 catch{return {mode:'hex',bytes,bom:false,byteLength:bytes.length};}
}
export function inventoryImportOriginalPage(original:InventoryImportOriginal,offset=0){
 const total=original.mode==='text'?original.text.length:original.bytes.length;
 if(!integer(offset)||offset>total)throw new ApiError(422,'request_invalid');
 if(original.mode==='hex'){
  const endOffset=Math.min(total,offset+2048),lines=[];
  for(let n=offset;n<endOffset;n+=16)lines.push(n.toString(16).padStart(8,'0')+'  '+Array.from(original.bytes.subarray(n,Math.min(n+16,endOffset)),b=>b.toString(16).padStart(2,'0')).join(' '));
  return {offset,endOffset,total,nextOffset:endOffset<total?endOffset:null,content:lines.join('\n')};
 }
 // A cursor landing inside a pair starts at the preceding scalar. Forward
 // cursors never split it, so traversing every page loses no character.
 if(offset>0&&offset<total&&original.text.charCodeAt(offset)>=0xdc00&&original.text.charCodeAt(offset)<=0xdfff&&original.text.charCodeAt(offset-1)>=0xd800&&original.text.charCodeAt(offset-1)<=0xdbff)offset--;
 let endOffset=Math.min(total,offset+8192);
 if(endOffset<total&&original.text.charCodeAt(endOffset-1)>=0xd800&&original.text.charCodeAt(endOffset-1)<=0xdbff&&original.text.charCodeAt(endOffset)>=0xdc00&&original.text.charCodeAt(endOffset)<=0xdfff)endOffset--;
 return {offset,endOffset,total,nextOffset:endOffset<total?endOffset:null,content:original.text.slice(offset,endOffset)};
}
