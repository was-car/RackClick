import {ApiError} from './api.ts';
import {preparePrintable,printableAllowed} from './inventory-print-reports.ts';
import {captureAuthorizedRackPng} from './RackPngExport.ts';

const {useLayoutEffect,useRef,useState}=React;
const words={
  es:['Imagen PNG del rack abierto','Resolución y fondo','Normal · 3×','HD · 4×','Transparente · 4×','Descargar PNG','Preparando imagen…','Descarga iniciada','Reintentar con la misma operación','La vista cambió. Vuelve a abrir el rack.','Esta imagen supera el tamaño admitido.','No se pudo exportar la imagen.'],
  de:['PNG des geöffneten Racks','Auflösung und Hintergrund','Standard · 3×','HD · 4×','Transparent · 4×','PNG herunterladen','Bild wird vorbereitet…','Download gestartet','Denselben Vorgang erneut versuchen','Die Ansicht hat sich geändert. Rack erneut öffnen.','Das Bild überschreitet die zulässige Größe.','Bildexport fehlgeschlagen.'],
  en:['Open rack PNG','Resolution and background','Standard · 3×','HD · 4×','Transparent · 4×','Download PNG','Preparing image…','Download started','Retry the same operation','The view has changed. Reopen the rack.','This image exceeds the size limit.','Image export failed.']
};
export function RackPngExportPanel({api,session,customerId,rackId,face,revision,lang,blocked}){
  const [expanded,setExpanded]=useState(false),[mode,setMode]=useState('standard'),[status,setStatus]=useState('');
  const [pending,setPending]=useState(null),job=useRef(null),live=useRef(false);
  const w=words[lang]||words.en, allowed=printableAllowed(api,session,customerId);
  live.current=allowed&&!blocked;
  useLayoutEffect(()=>()=>{live.current=false;job.current?.abort();},[]);
  if(!rackId||!allowed)return null;
  async function download(){
    if(job.current||!live.current)return;
    const surface=document.getElementById('rack-detail-export'),actor=session.user.id,csrf=api.csrf;
    const controller=new AbortController();job.current=controller;setStatus('busy');
    let operation;
    const assertCurrent=()=>{
      if(controller.signal.aborted||!live.current||api.actorId!==actor||api.csrf!==csrf||
        !surface?.isConnected||document.getElementById('rack-detail-export')!==surface)
        throw new ApiError(409,'png_view_changed');
    };
    try {
      assertCurrent();
      operation=pending||preparePrintable(api,actor,customerId,revision,{reportKind:'rack',rackIds:[rackId],language:lang});
      const {blob}=await captureAuthorizedRackPng({api,operation,surface,variant:mode,assertCurrent,signal:controller.signal,retry:!!pending});
      assertCurrent();
      const url=URL.createObjectURL(blob),link=document.createElement('a');
      try{
        link.download=`rackclick-${rackId}-${face}-r${revision}-${mode}.png`;
        link.href=url;document.body.append(link);link.click();
      }finally{link.remove();setTimeout(()=>URL.revokeObjectURL(url),1000);}
      setPending(null);setStatus('done');
    }catch(error){
      if(controller.signal.aborted)return;
      setPending(error.uncertain||error.status===0?operation:null);
      setStatus(error.status===412||error.code==='png_view_changed'?'stale':error.code==='png_too_large'?'large':'failed');
    }finally{if(job.current===controller)job.current=null;}
  }
  return <section className="ir-location" data-rack-png-panel>
    <button type="button" aria-expanded={expanded} data-rack-png-toggle disabled={status==='busy'} onClick={()=>setExpanded(!expanded)}>{w[0]}</button>
    {expanded&&<div><label>{w[1]} <select data-rack-png-mode value={mode} disabled={status==='busy'||!!pending} onChange={e=>{setMode(e.target.value);setStatus('');}}>
      {['standard','hd','transparent'].map((value,index)=><option key={value} value={value}>{w[2+index]}</option>)}</select></label>
      <button type="button" disabled={blocked||status==='busy'} data-rack-png-download onClick={download}>{pending?w[8]:w[5]}</button>
      {status&&<p role="status" data-rack-png-status={status}>{w[{busy:6,done:7,stale:9,large:10,failed:11}[status]]}</p>}
    </div>}
  </section>;
}
