import { ApiError, type RackClickApi } from './api.ts';
import { graphicWords } from './graphic-report-words.ts';
import { inventoryWords } from './inventory-words.ts';
import { type AuditEvent, readAuditPage } from './admin-audit.ts';
import { loadDocumentProfile } from './customer-document-profile.ts';
import { roomPath, type Project } from './inventory-model.ts';
import { preparePrintable, sendPrintable, recoverPrintable } from './inventory-print-reports.ts';
import { prepareRackSvg, sendRackSvg, recoverRackSvg } from './inventory-rack-svg.ts';

type Language = keyof typeof graphicWords;
type Style = 'modern'|'classic';
type Page = {rackId:string;face:'front'|'rear';src:string};
export function prepareGraphicReport(api:RackClickApi, actor:string, project:Project, lang:Language, layout:Style, rackId:string|null, history:boolean) {
  const {customerId,revision} = project;
  const racks = project.racks.filter(r=>!rackId || r.id===rackId);
  if (rackId && racks.length!==1) throw new ApiError(422,'request_invalid');
  if (racks.length>20) throw new ApiError(422,'report_too_large');
  const paper=preparePrintable(api,actor,customerId,revision,{reportKind:rackId?'rack':'client',language:lang,rackIds:rackId?[rackId]:[]});
  const nestedRacks=new Set(project.devices.filter(d=>d.mountParentId&&d.rackId).map(d=>d.rackId));
  const pages=racks.filter(r=>!nestedRacks.has(r.id)).flatMap(r=>(['front','rear'] as const).map(face=>({rackId:r.id,face,op:prepareRackSvg(api,actor,customerId,revision,{rackId:r.id,face,language:lang})})));
  const mounted=racks.filter(r=>nestedRacks.has(r.id));
  return {actor,customerId,revision,rackId,lang,layout,history:history&&layout==='classic',paper,pages,mounted};
}
type Plan=ReturnType<typeof prepareGraphicReport>;

// Each user's retry first recovers the *same* keys. Downloads may only read receipts.
async function source<T>(recover:()=>Promise<T|null>,send:()=>Promise<T>,post:boolean){
  const committed=await recover();
  if(committed)return committed;
  if(!post)throw new ApiError(409,'report_missing');
  return send();
}
export async function collectGraphicSources(api:RackClickApi, plan:Plan, allowPost:boolean, signal:AbortSignal, check:()=>void) {
  const paper=await source(()=>recoverPrintable(api,plan.paper,signal),()=>sendPrintable(api,plan.paper,signal),allowPost);
  const pages:Page[]=[];
  let bytes=paper.bytes.length;
  for(let i=0;i<plan.pages.length;i+=2){
    check();
    const pair=await Promise.all(plan.pages.slice(i,i+2).map(async p=>{
      const {result}=await source(()=>recoverRackSvg(api,p.op,signal),()=>sendRackSvg(api,p.op,signal),allowPost);
      return {rackId:p.rackId,face:p.face,src:'data:image/svg+xml;base64,'+result.report.contentBase64,size:result.report.byteLength};
    }));
    for (const p of pair) {bytes+=p.size; if(bytes>16*1024*1024)throw new ApiError(422,'report_too_large'); pages.push(p);}
  }
  check();
  const events=plan.history?(await readAuditPage(api,null,plan.actor,{actorId:'',resourceId:plan.rackId||plan.customerId})).events:[];
  if((await loadDocumentProfile(api,plan.customerId,signal)).revision!==plan.revision)throw new ApiError(412,'revision_conflict');
  check();
  const confirmed=await recoverPrintable(api,plan.paper,signal);
  if(!confirmed||confirmed.result.operationId!==paper.result.operationId||confirmed.result.report.sha256!==paper.result.report.sha256)
    throw new ApiError(409,'report_missing');
  check();
  return {paper:paper.bytes,pages,events};
}

export function graphicSummary(project:Project,rackId:string|null){
  const devices=project.devices.filter(d=>!rackId||d.rackId===rackId);
  const ids=new Set(devices.map(d=>d.id));
  const ports=project.ports.filter(p=>ids.has(p.deviceId));
  const portIds=new Set(ports.map(p=>p.id));
  const cables=project.connections.filter(c=>portIds.has(c.fromPortId)||portIds.has(c.toPortId));
  const legend=new Map<string,{color:string;patch:string;count:number}>();
  const states=new Map<string,number>();
  for(const p of ports)states.set(p.status,(states.get(p.status)||0)+1);
  for(const cable of cables){
    const color=cable.color||'',patch=cable.patch||'',key=JSON.stringify([color,patch]);
    const row=legend.get(key)||{color,patch,count:0};row.count++;legend.set(key,row);
  }
  const poe=ports.filter(p=>p.poe), powers=poe.flatMap(p=>typeof p.watts==='number'?[p.watts]:[]);
  return {devices,ports,cables,states,legend:[...legend.values()],poe:poe.length,unknownWatts:poe.length-powers.length,watts:powers.reduce((sum,n)=>sum+n,0)};
}

type Sources={paper:Uint8Array;pages:Page[];events:AuditEvent[]};
export function graphicDocument(plan:Plan,project:Project,sources:Sources,capture:{url:string;face:'front'|'rear'}|null) {
  if(project.customerId!==plan.customerId||project.revision!==plan.revision)throw new ApiError(412,'revision_conflict');
  const w=graphicWords[plan.lang],data=graphicSummary(project,plan.rackId);
  // Only collectGraphicSources produces paper/pages: its source adapters check the passive grammar, SHA, revision and actor.
  const doc=new DOMParser().parseFromString(new TextDecoder().decode(sources.paper),'text/html');
  const header=doc.querySelector('header'),h1=doc.querySelector('h1'),policy=doc.querySelector('meta[http-equiv]'),template=doc.querySelector('meta[name="rackclick-template"]');
  if(!header||!h1||!policy||!template)throw new ApiError(200,'response_invalid');
  policy.setAttribute('content',"default-src 'none'; script-src 'none'; style-src 'unsafe-inline'; img-src data:; font-src 'none'; connect-src 'none'; object-src 'none'; frame-src 'none'; base-uri 'none'; form-action 'none'");
  template.setAttribute('content','rackclick-graphic-'+plan.layout+'-v1');
  const title=w[plan.layout]+' · '+(plan.rackId?w.rack:w.client);
  h1.textContent=title;doc.title=title+' · '+w.revision+' '+plan.revision;
  doc.body.dataset.graphicLayout=plan.layout;
  function node(tag:string,parent:Element,text?:string) {const e=doc.createElement(tag);if(text!==undefined)e.textContent=text;parent.appendChild(e);return e;}
  const style=node('style',doc.head);
  style.textContent=':root{color-scheme:light}body{max-width:1180px;margin:auto;padding:16px;color:#152336;background:white}header{border-bottom:3px solid #146185}h1,h2{color:#164867}h2,h3,figcaption{break-after:avoid}.graphic-layout section{margin:1rem 0}.graphic-layout figure{margin:.5rem 0;break-inside:avoid}.graphic-layout img{max-width:100%;height:auto;max-height:215mm;object-fit:contain;display:block;margin:auto}.graphic-layout figcaption{font-weight:bold;padding:.3rem}.graphic-layout th{text-align:left}.graphic-layout td,.graphic-layout th{overflow-wrap:anywhere}.graphic-layout .swatch{display:inline-block;width:1em;height:.8em;border:1px solid #555;margin-right:.4em}body[data-graphic-layout="classic"] header{border-bottom:3px double #333}body[data-graphic-layout="classic"] h2{color:#24282b}@media print{body{padding:0}thead{display:table-header-group}.graphic-layout tr{break-inside:avoid}}';
  const intro=doc.createElement('div');intro.className='graphic-layout';header.after(intro);
  function section(id:string,label:string){const s=node('section',intro);s.dataset.graphicSection=id;node('h2',s,label);return s;}
  function table(parent:Element,cols:string[],rows:string[][]) {
    const t=node('table',parent),row=node('tr',node('thead',t));
    for(const c of cols)node('th',row,c).setAttribute('scope','col');
    const body=node('tbody',t);
    for(const values of rows){const r=node('tr',body);values.forEach(v=>node('td',r,v));}
    if(!rows.length)node('p',parent,w.empty);return body;
  }
  const overview=section('summary',w.summary),num=(n:number)=>new Intl.NumberFormat(plan.lang,{maximumFractionDigits:2}).format(n);
  table(overview,[w.racks,w.devices,w.ports,w.poe,w.watts],[[(plan.rackId?1:project.racks.length).toString(),num(data.devices.length),num(data.ports.length),num(data.poe),num(data.watts)+' W · '+w.unknown+': '+num(data.unknownWatts)]]);
  node('small',overview,w.notes);
  const figures=section('views',w.drawing);
  function figure(name:string,src:string){const f=node('figure',figures);node('figcaption',f,name);const image=node('img',f);image.setAttribute('alt',name);image.setAttribute('src',src);}
  if(capture)figure(w.capture+' · '+w[capture.face],capture.url);
  const racks=new Map(project.racks.map(r=>[r.id,r]));
  for(const p of sources.pages)figure((racks.get(p.rackId)?.name||'')+' · '+w[p.face],p.src);
  const assembly={en:'Mounting diagram · devices on supports',de:'Montageschema · Geräte auf Trägern',es:'Esquema de montaje · equipos sobre soportes'}[plan.lang];
  for(const rack of plan.mounted){
    const fig=node('figure',figures);fig.dataset.mountedDiagram=rack.id;node('figcaption',fig,rack.name+' · '+assembly);
    const devices=data.devices.filter(d=>d.rackId===rack.id),top=node('ul',fig),shown=new Set();
    const children=new Map<string,typeof devices>();
    for(const d of devices)if(d.mountParentId){const group=children.get(d.mountParentId)||[];group.push(d);children.set(d.mountParentId,group);}
    for(const device of devices.filter(d=>!d.mountParentId).sort((a,b)=>a.sortOrder-b.sortOrder)){
      const li=node('li',top,device.name+(device.sizeU?' · '+device.sizeU+' U':''));shown.add(device.id);
      if(children.has(device.id)){
        const ul=node('ul',li);
        for(const child of children.get(device.id)){node('li',ul,child.name+(child.mountSlotKey?' · '+child.mountSlotKey:''));shown.add(child.id);}
      }
    }
    if(shown.size!==devices.length)throw new ApiError(409,'report_missing');
  }
  if(!sources.pages.length&&!plan.mounted.length)node('p',figures,w.empty);
  if(plan.layout==='classic'){
    const states=section('states',w.states);
    table(states,[w.states,w.count],Array.from(data.states,([state,count])=>[Object.hasOwn(w,state)?w[state as keyof typeof w]:state,num(count)]));
    const technical=section('technical',w.technical);
    table(technical,[w.equipment,w.model,w.position,w.size],data.devices.map(d=>{
      const model=d.properties.hardwareIdentity,rack=d.rackId?racks.get(d.rackId):null;
      return [d.name, [model?.manufacturer,model?.model,model?.sku].filter(s=>typeof s==='string'&&s).join(' · ')||w.unknown,
        [...roomPath(project,d.roomId||rack?.roomId||null),rack?.name].filter(Boolean).join(' / ')||w.unknown,
        d.sizeU===null?w.unknown:num(d.sizeU)+' U'];
    }));
    const noteTitles={
      es:['Número de serie','Modelo registrado','Dirección IP','Firmware','Notas del equipo'],
      en:['Serial number','Recorded model','IP address','Firmware','Device notes'],
      de:['Seriennummer','Erfasstes Modell','IP-Adresse','Firmware','Gerätenotizen']
    }[plan.lang];
    const fields=['sn','model','ip','firmware','text'];
    const entries=data.devices.flatMap(d=>fields.flatMap((field,i)=>{
      const value=d.properties.notes?.[field];
      return typeof value==='string'&&value.trim()?[[d.name,noteTitles[i],value]]:[];
    }));
    if(entries.length)table(technical,[w.equipment,w.technical,{en:'Value',es:'Valor',de:'Wert'}[plan.lang]],entries);
    const inventory=inventoryWords[plan.lang], patchStates=['none','planned','progress','done','tested'] as const;
    const body=table(section('legend',w.cables),[w.color,inventory.patch,w.count],data.legend.map(row=>{
      const state=patchStates.find(s=>s===row.patch);
      return [row.color||w.unknown,state?inventory[state]:w.unknown,num(row.count)];
    }));
    data.legend.forEach((row,i)=>{if(/^#[a-f0-9]{6}$/i.test(row.color)){const swatch=doc.createElement('span');swatch.className='swatch';swatch.style.backgroundColor=row.color;body.children[i].firstElementChild?.prepend(swatch);}});
    if(plan.history)table(section('history',w.audit),[w.timestamp,w.user,w.action],sources.events.map(e=>[e.occurredAt,e.actor.userName,e.action]));
  }
  return '<!doctype html>'+doc.documentElement.outerHTML;
}
