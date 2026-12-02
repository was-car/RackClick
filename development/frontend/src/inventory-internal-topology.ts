import {ApiError,type RackClickApi} from './api.ts';
import {inventoryPath} from './inventory-read-views.ts';
import type {Project,Port} from './inventory-model.ts';

export const internalTopologyKey='rackclickInternalTopologyV1';
export const topologyModes=['data','ac-upstream','ac-downstream'] as const;
export const topologyStatuses=['documented_path','open_end','continuity_not_documented','cycle_detected','ambiguous_topology','limit_reached'] as const;
export type TopologyMode=typeof topologyModes[number];
export type DataStep={id:string;kind:'data';name:string;source:'manual'|'catalog';ports:[string,string]};
export type AcStep={id:string;kind:'ac';name:string;source:'manual';inputs:string[];outputs:string[];selection:'unknown'};
export type InternalStep=DataStep|AcStep;
export type InternalTopology={version:1;nodes:InternalStep[]};
const uuid=(x:any):x is string=>typeof x==='string'&&/^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(x)&&x!=='00000000-0000-0000-0000-000000000000';
const keys=(x:any,names:string)=>!!x&&typeof x==='object'&&!Array.isArray(x)&&Object.keys(x).sort().join(',')===names.split(',').sort().join(',');
const invalid=()=>new ApiError(422,'internal_topology_invalid');
const family=(p:Port)=>p.type==='rj45_poe'?'rj45':p.type;
const eq=(a:any,b:any)=>JSON.stringify(a)===JSON.stringify(b);

export function topologyDocument(project:Project,deviceId:string):InternalTopology {
 const stored=project.devices.find(d=>d.id===deviceId)?.properties?.[internalTopologyKey];
 return stored&&stored.version===1&&Array.isArray(stored.nodes)?structuredClone(stored):{version:1,nodes:[]};
}
export function topologyPortLabel(project:Project,port:Port,labels:Record<string,string>={}):string {
 const group=project.portGroups.find(g=>g.id===port.groupId);
 return [group?.name,`${group?.prefix||''}${port.gn}`,port.label,port.type,port.powerRole==='inlet'||port.powerRole==='outlet'?(labels[port.powerRole]||port.powerRole):'',port.face==='front'||port.face==='rear'?(labels[port.face]||port.face):''].filter(Boolean).join(' · ');
}
export function topologyDevicePorts(project:Project,deviceId:string):Port[] {
 const groups=new Map(project.portGroups.map(g=>[g.id,g]));
 return project.ports.filter(p=>p.deviceId===deviceId).sort((a,b)=>(groups.get(a.groupId)?.sortOrder||0)-(groups.get(b.groupId)?.sortOrder||0)||a.sortOrder-b.sortOrder||a.gn-b.gn||a.id.localeCompare(b.id));
}
export function topologyUpdateCommand(project:Project,deviceId:string,document:InternalTopology,confirmedRemoval:boolean) {
 const device=project.devices.find(d=>d.id===deviceId);
 if(!device||!keys(document,'version,nodes')||document.version!==1||!Array.isArray(document.nodes)||document.nodes.length>256)throw invalid();
 const ports=new Map(project.ports.filter(p=>p.deviceId===deviceId).map(p=>[p.id,p])),nodes=new Set(),terminals=new Set();
 for(const n of document.nodes){
  if(!uuid(n?.id)||nodes.has(n.id.toLowerCase())||typeof n.name!=='string'||!n.name.trim()||n.name.length>120)throw invalid();nodes.add(n.id.toLowerCase());
  let members:string[];
  if(n.kind==='data'){
   if(!keys(n,'id,kind,name,source,ports')||!['manual','catalog'].includes(n.source)||!Array.isArray(n.ports)||n.ports.length!==2||n.source==='manual'&&!!device.hardwareProfileKey)throw invalid();
   members=n.ports;
   const a=ports.get(members[0]),b=ports.get(members[1]);
   if(!a||!b||!((family(a)==='rj45'&&['rj45','idc'].includes(family(b)))||(family(b)==='rj45'&&family(a)==='idc')))throw invalid();
  }else if(n.kind==='ac'){
   if(!keys(n,'id,kind,name,source,inputs,outputs,selection')||n.source!=='manual'||n.selection!=='unknown'||!Array.isArray(n.inputs)||!Array.isArray(n.outputs)||n.inputs.length<1||n.inputs.length>8||n.outputs.length<1||n.outputs.length>256)throw invalid();
   if(!n.inputs.every(id=>ports.get(id)?.type==='power'&&ports.get(id)?.powerRole==='inlet')||!n.outputs.every(id=>ports.get(id)?.type==='power'&&ports.get(id)?.powerRole==='outlet'))throw invalid();
   members=[...n.inputs,...n.outputs];
  }else throw invalid();
  for(const id of members){if(!uuid(id)||!ports.has(id)||terminals.has(id.toLowerCase()))throw invalid();terminals.add(id.toLowerCase());}
 }
 if(terminals.size>512||new TextEncoder().encode(JSON.stringify(document)).length>65536)throw invalid();
 const nextIds=new Set(document.nodes.map(n=>n.id));
 if(!confirmedRemoval&&topologyDocument(project,deviceId).nodes.some(n=>!nextIds.has(n.id)))throw new ApiError(422,'internal_topology_removal_confirmation');
 return {type:'device.update',payload:{id:deviceId,internalTopology:structuredClone(document)}};
}
export function topologyCatalogCommand(project:Project,deviceId:string){
 const d=project.devices.find(d=>d.id===deviceId);if(!d?.hardwareProfileKey)throw invalid();
 if(topologyDocument(project,deviceId).nodes.length)throw new ApiError(409,'internal_topology_exists');
 return {type:'device.update',payload:{id:deviceId,internalTopology:{fromCatalog:true}}};
}
export function validTopologyTrace(data:any,etag:string|null,p:Project,portId:string,mode:TopologyMode):boolean {
 const ac=mode!=='data';
 if(!keys(data,'customerId,revision,originPortId,mode,status,paths,warnings,serviceVerification'+(ac?',energization,activeFeed':''))||!topologyModes.includes(mode)||data.customerId!==p.customerId||data.revision!==p.revision||etag!=='"'+p.revision+'"'||data.originPortId!==portId||data.mode!==mode||!p.ports.some(x=>x.id===portId)||!topologyStatuses.includes(data.status)||data.serviceVerification!=='not_verified'||ac&&(data.energization!=='not_verified'||data.activeFeed!=='not_determined')||!Array.isArray(data.paths)||data.paths.length<1||data.paths.length>64||!Array.isArray(data.warnings)||data.warnings.length>4096||!data.warnings.every((w:any)=>typeof w==='string'&&w.length<=256))return false;
 const ports=new Map(p.ports.map(x=>[x.id,x])),cables=new Map(p.connections.map(x=>[x.id,x]));
 const origin=ports.get(portId)!;
 if(mode==='data'?['power','power_dc'].includes(origin.type):origin.type!=='power')return false;
 for(const path of data.paths){
  if(!keys(path,'status,portIds,hops')||!topologyStatuses.includes(path.status)||!Array.isArray(path.portIds)||!Array.isArray(path.hops)||path.hops.length>256||path.portIds.length!==path.hops.length+1||path.portIds[0]!==portId||!path.portIds.every((id:any)=>uuid(id)&&ports.has(id)))return false;
  for(let i=0;i<path.hops.length;i++){
   const h=path.hops[i];
   if(!keys(h,'kind,id,fromPortId,toPortId,deviceId,fromRoute,toRoute')||!uuid(h.id)||h.fromPortId!==path.portIds[i]||h.toPortId!==path.portIds[i+1]||h.fromPortId===h.toPortId||!eq(h.fromRoute,inventoryPath(p,'port',h.fromPortId))||!eq(h.toRoute,inventoryPath(p,'port',h.toPortId)))return false;
   if(h.kind==='cable'){
    const c=cables.get(h.id);if(h.deviceId!==null||!c||!([c.fromPortId,c.toPortId].includes(h.fromPortId)&&[c.fromPortId,c.toPortId].includes(h.toPortId)))return false;
    const from=ports.get(h.fromPortId)!,to=ports.get(h.toPortId)!;
    if(mode==='data'){
     if([from,to].some(p=>['power','power_dc'].includes(p.type)))return false;
    }else if(from.type!=='power'||to.type!=='power'||from.powerRole!==(mode==='ac-upstream'?'inlet':'outlet')||to.powerRole!==(mode==='ac-upstream'?'outlet':'inlet'))return false;
   }else{
    const d=p.devices.find(d=>d.id===h.deviceId),n=d?.properties?.[internalTopologyKey]?.nodes?.find((n:any)=>n.id===h.id);
    if(!d||!n||ports.get(h.fromPortId)?.deviceId!==d.id||ports.get(h.toPortId)?.deviceId!==d.id)return false;
    if(h.kind==='data-step'){if(mode!=='data'||n.kind!=='data'||!n.ports.includes(h.fromPortId)||!n.ports.includes(h.toPortId))return false;}
    else if(h.kind==='ac-dependency'){if(!ac||n.kind!=='ac'||!(mode==='ac-upstream'?n.outputs.includes(h.fromPortId)&&n.inputs.includes(h.toPortId):n.inputs.includes(h.fromPortId)&&n.outputs.includes(h.toPortId)))return false;}
    else return false;
   }
  }
 }
 return true;
}
export async function loadTopologyTrace(api:RackClickApi,actorId:string,p:Project,portId:string,mode:TopologyMode,signal?:AbortSignal){
 if(!actorId||api.actorId!==actorId)throw new ApiError(409,'actor_changed');
 if(!topologyModes.includes(mode)||!p.ports.some(x=>x.id===portId))throw new ApiError(422,'internal_topology_invalid');
 const params=new URLSearchParams({portId,mode});
 const {data,etag}=await api.request('/customers/'+encodeURIComponent(p.customerId)+'/inventory/trace?'+params,{signal,headers:{'If-Match':'"'+p.revision+'"'}});
 if(signal?.aborted||api.actorId!==actorId)throw new ApiError(409,'actor_changed');
 if(!validTopologyTrace(data,etag,p,portId,mode))throw new ApiError(200,'response_invalid');
 return data;
}
