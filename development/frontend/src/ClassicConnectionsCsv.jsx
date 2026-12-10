import {ApiError} from './api.ts';
import {PT} from '../generated/rc9.jsx';
import {loadDocumentProfile} from './customer-document-profile.ts';
import {prepareReport,sendReport,recoverReport,reportAllowed} from './inventory-reports.ts';
import {classicConnectionsCsv} from './classic-connections-csv.ts';

const {useLayoutEffect,useRef,useState}=React;
const words={
  es:['Descargar CSV clásico de conexiones','Reintentar el mismo CSV','Preparando CSV…','Descarga iniciada','No se pudo confirmar la descarga.'],
  de:['Klassische Verbindungs-CSV herunterladen','Dieselbe CSV erneut versuchen','CSV wird vorbereitet…','Download gestartet','Download konnte nicht bestätigt werden.'],
  en:['Download classic connections CSV','Retry the same CSV','Preparing CSV…','Download started','The download could not be confirmed.']
};
export function ClassicConnectionsCsv(props){
  const {api,session,project,rackId,lang}=props;
  return <ClassicCsvAction key={[session.user.id,project.customerId,project.revision,rackId,lang,api.csrf].join(':')} {...props}/>;
}
function ClassicCsvAction({api,session,project,rackId,lang,blocked}){
  const button=useRef(null),active=useRef(null),live=useRef(false),pending=useRef(null);
  const [status,setStatus]=useState('');
  const w=words[lang]||words.en, allowed=reportAllowed(api,session,project.customerId);
  live.current=allowed&&!blocked;
  useLayoutEffect(()=>()=>{live.current=false;active.current?.abort();},[]);
  if(!allowed)return null;
  async function save(){
    if(!live.current||active.current)return;
    const ctrl=new AbortController(),actor=session.user.id,csrf=api.csrf;active.current=ctrl;setStatus('busy');
    const check=()=>{
      if(ctrl.signal.aborted||!live.current||api.actorId!==actor||api.csrf!==csrf||!button.current?.closest('details')?.open)
        throw new ApiError(409,'report_context_changed');
    };
    try{
      check();
      const retry=!!pending.current;
      const op=pending.current??=prepareReport(api,actor,project.customerId,project.revision,{reportKind:'connections',rackId,query:'',status:'all',family:'all'});
      const previous=retry?await recoverReport(api,op,ctrl.signal):null;
      check();
      const source=previous||await sendReport(api,op,ctrl.signal);check();
      const csv=classicConnectionsCsv(source.rows,project,rackId,lang,PT);
      if((await loadDocumentProfile(api,project.customerId,ctrl.signal)).revision!==op.revision)throw new ApiError(412,'revision_conflict');
      check();
      const final=await recoverReport(api,op,ctrl.signal);check();
      if(final?.result.operationId!==source.result.operationId||final.result.report.sha256!==source.result.report.sha256)
        throw new ApiError(409,'report_source_invalid');
      const url=URL.createObjectURL(new Blob([csv],{type:'text/csv;charset=utf-8'})),link=document.createElement('a');
      try{
        link.download='rackclick-classic-'+(rackId||project.customerId)+'-r'+op.revision+'.csv';
        link.href=url;document.body.append(link);link.click();
      }finally{link.remove();setTimeout(()=>URL.revokeObjectURL(url),1000);}
      pending.current=null;setStatus('done');
    }catch(error){
      if(!ctrl.signal.aborted){
        if(!error.uncertain&&error.status!==0)pending.current=null;
        setStatus('failed');
      }
    }finally{if(active.current===ctrl)active.current=null;}
  }
  return <span><button ref={button} type="button" disabled={blocked||status==='busy'} data-classic-connections-csv onClick={save}>{status==='busy'?w[2]:pending.current?w[1]:w[0]}</button>
    {status==='done'||status==='failed'?<span role="status" data-classic-csv-status={status}>{status==='done'?w[3]:w[4]}</span>:null}</span>;
}
