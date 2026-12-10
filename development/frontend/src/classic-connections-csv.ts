import {ApiError} from './api.ts';
import {decodeReportValue,encodeReportValue} from './inventory-reports.ts';
import type {Project} from './inventory-model.ts';

const headings=['Rack','From Device','From Port#','From Type','To Device','To Port#','To Type','Cable/Note','Cross-Rack','Patch Status','Created'];
const patchLabels:Record<string,string>={none:'—',planned:'📋 Planned',progress:'🔧 In Progress',done:'✅ Done',tested:'🧪 Tested'};
const roomLabels={en:'Room',es:'Sala',de:'Raum'};
type Metadata=Pick<Project,'racks'|'connections'>;

/** Project the authorised, validated native CSV onto the two classic RC9 layouts. */
export function classicConnectionsCsv(rows:string[][],project:Metadata,rackId:string|null,language:keyof typeof roomLabels,types:Record<string,{label:string}>) {
  const [technical,...data]=rows;
  const columns=new Map(technical.map((key,i)=>[key,i]));
  const dates=new Map(project.connections.map((item,i)=>[item.id,{item,index:i}]));
  const rackOrder=new Map(project.racks.map((rack,i)=>[rack.id,i]));
  if(rackId&&!rackOrder.has(rackId))throw new ApiError(409,'report_context_changed');
  const encode=(values:string[])=>values.map(value=>'"'+encodeReportValue(value).replaceAll('"','""')+'"').join(',');
  const ordered=data.map(row=>{
    const get=(key:string)=>{
      const i=columns.get(key);
      if(i===undefined||typeof row[i]!=='string')throw new ApiError(409,'report_source_invalid');
      return decodeReportValue(row[i]);
    };
    const source=dates.get(get('connection_id'));
    if(!source)throw new ApiError(409,'report_source_invalid');
    const from=get('from_rack_id'),to=get('to_rack_id');
    if(rackId&&from!==rackId&&to!==rackId||from&&!rackOrder.has(from)||to&&!rackOrder.has(to))
      throw new ApiError(409,'report_source_invalid');
    const location=(side:'from'|'to')=>get(side+'_rack_id')?get(side+'_rack_name'):
      roomLabels[language]+': '+get(side+'_room_name')+' ['+get(side+'_room_id')+']';
    const endpoint=(side:'from'|'to')=>{
      const type=get(side+'_type');
      return [get(side+'_device_name'),get(side+'_gn'),types[type]?.label||type];
    };
    const local=!!from&&from===to;
    const cross=local?'':rackId?'→ '+location(from===rackId?'to':'from'):location('from')+' → '+location('to');
    const original=source.item.properties?.createdAt;
    const stored=(source.item as typeof source.item & {createdAt?:string}).createdAt;
    const ms=stored&&Date.parse(stored);
    if(original!==undefined&&typeof original!=='string'||original===undefined&&(typeof ms!=='number'||!Number.isFinite(ms)))
      throw new ApiError(409,'report_source_invalid');
    const created=original??new Date(ms as number).toISOString();
    const patch=patchLabels[get('patch')];
    if(!patch)throw new ApiError(409,'report_source_invalid');
    const fields=[...(rackId?[]:[location('from')]),...endpoint('from'),...endpoint('to'),get('note'),cross,patch,created];
    return {bucket:local?rackOrder.get(from)!:project.racks.length,position:source.index,line:encode(fields)};
  });
  ordered.sort((a,b)=>a.bucket-b.bucket||a.position-b.position);
  const csv='\uFEFF'+[encode(rackId?headings.slice(1):headings),...ordered.map(x=>x.line)].join('\n');
  if(new TextEncoder().encode(csv).length>4*1024*1024)throw new ApiError(422,'report_too_large');
  return csv;
}
