import {allows,ApiError} from './api.ts';
import {loadDocumentProfile} from './customer-document-profile.ts';
import {prepareGraphicReport,collectGraphicSources,graphicDocument} from './graphic-report.ts';
import {graphicWords} from './graphic-report-words.ts';
import {ClassicConnectionsCsv} from './ClassicConnectionsCsv.jsx';
import {printableAllowed,recoverPrintable} from './inventory-print-reports.ts';
const {useState,useRef,useEffect}=React;

function pngUrl(blob){
  if(blob.type!=='image/png'||blob.size>16*1024*1024)throw new ApiError(422,'report_too_large');
  return new Promise((resolve,reject)=>{const reader=new FileReader();reader.onerror=()=>reject(new ApiError(422,'capture_failed'));
    reader.onload=()=>resolve(reader.result);reader.readAsDataURL(blob);});
}
function download(html,name){
  const url=URL.createObjectURL(new Blob([html],{type:'text/html;charset=utf-8'})),link=document.createElement('a');
  try{link.href=url;link.download=name;document.body.append(link);link.click();}
  finally{link.remove();setTimeout(()=>URL.revokeObjectURL(url),2000);}
}

export function InventoryGraphicalReports({api,session,project,lang,language,activeRackId,activeFace,blocked}){
  const w=graphicWords[lang];
  const [layout,setLayout]=useState('modern'),[scope,setScope]=useState('client'),[selected,setSelected]=useState(''),[history,setHistory]=useState(false);
  const [preview,setPreview]=useState(null),[busy,setBusy]=useState(false),[error,setError]=useState(null);
  const run=useRef(null),plan=useRef(null),live=useRef(null),sequence=useRef(0);
  const rackId=scope==='client'?null:selected||activeRackId||null;
  const canAudit=allows(session,'security.manage'),withHistory=layout==='classic'&&history&&canAudit;
  const signature=JSON.stringify([session.user.id,api.csrf,api.actorId,project.customerId,project.revision,language,layout,scope,rackId,withHistory,activeRackId,activeFace,blocked]);
  live.current=signature;
  const allowed=printableAllowed(api,session,project.customerId);
  useEffect(()=>{
    setPreview(null);setBusy(false);setError(null);plan.current=null;
    return ()=>{run.current?.abort();run.current=null;};
  },[signature]);
  function close(){++sequence.current;run.current?.abort();run.current=null;plan.current=null;setBusy(false);setError(null);setPreview(null);}
  async function act(kind){
    if(run.current||!allowed||blocked||scope==='rack'&&!rackId)return;
    const ctrl=new AbortController();run.current=ctrl;setBusy(true);setError(null);
    const check=()=>{
      if(ctrl.signal.aborted||live.current!==signature||!printableAllowed(api,session,project.customerId))throw new ApiError(409,'report_context_changed');
    };
    try{
      check();
      const current=plan.current??=prepareGraphicReport(api,session.user.id,project,language,layout,rackId,withHistory);
      const openCapture=layout==='classic'&&rackId&&rackId===activeRackId&&['front','rear'].includes(activeFace);
      let capture=null;
      if(openCapture){
        const surface=document.getElementById('rack-detail-export'),context=document.getElementById('rc-primary-'+project.customerId);
        const captureCheck=()=>{check();if(!surface||!context?.contains(surface)||!surface.isConnected||document.getElementById('rack-detail-export')!==surface)throw new ApiError(409,'png_view_changed');};
        captureCheck();
        if(kind!=='preview'&&!await recoverPrintable(api,current.paper,ctrl.signal))throw new ApiError(409,'report_missing');
        const {captureAuthorizedRackPng}=await import('./RackPngExport.ts');
        const result=await captureAuthorizedRackPng({api,operation:current.paper,surface,variant:'standard',assertCurrent:captureCheck,signal:ctrl.signal,retry:true});
        capture={url:await pngUrl(result.blob),face:activeFace};captureCheck();
      }
      const sources=await collectGraphicSources(api,current,kind==='preview',ctrl.signal,check);
      const html=graphicDocument(current,project,sources,capture);
      check();
      if(kind==='download')download(html,'rackclick-'+layout+'-'+(rackId||project.customerId)+'-r'+project.revision+'-'+language+'.html');
      else setPreview({signature,html,print:kind==='print',id:++sequence.current,plan:current});
    }catch(e){if(!ctrl.signal.aborted&&live.current===signature){setPreview(null);setError(e.code||'unknown');}}
    finally{if(run.current===ctrl){run.current=null;setBusy(false);}}
  }
  async function frameLoaded(event,view){
    if(!view.print||view.signature!==live.current||view.id!==sequence.current)return;
    const frame=event.currentTarget,doc=frame.contentDocument;
    try{
      if(!doc||!doc.body.dataset.graphicLayout)return;
      await Promise.all(Array.from(doc.images,img=>img.decode()));
      if(doc.fonts)await doc.fonts.ready;
      // The DOM (and printing permission) must still belong to this exact report after layout.
      if((await loadDocumentProfile(api,project.customerId)).revision!==project.revision)throw new ApiError(412,'revision_conflict');
      if(view.plan.history){const {readAuditPage}=await import('./admin-audit.ts');await readAuditPage(api,null,view.plan.actor,{actorId:'',resourceId:view.plan.rackId||view.plan.customerId});}
      if(!await recoverPrintable(api,view.plan.paper))throw new ApiError(409,'report_missing');
      if(view.signature===live.current&&frame.isConnected&&view.id===sequence.current){frame.contentWindow.focus();frame.contentWindow.print();}
    }catch(e){if(view.signature===live.current&&frame.isConnected){setPreview(null);setError(e.code||'unknown');}}
  }
  if(!allowed)return null;
  return <details data-graphic-reports onToggle={e=>{if(e.target===e.currentTarget&&!e.currentTarget.open)close();}}>
    <summary>{w.title}</summary>
    <div className="rc-inline-buttons">
      <label>{w.layout}<select data-graphic-layout value={layout} disabled={busy||blocked} onChange={e=>setLayout(e.target.value)}><option value="modern">{w.modern}</option><option value="classic">{w.classic}</option></select></label>
      <label>{w.scope}<select data-graphic-scope value={scope} disabled={busy||blocked} onChange={e=>setScope(e.target.value)}><option value="client">{w.client}</option><option value="rack">{w.rack}</option></select></label>
      {scope==='rack'&&<label>{w.rack}<select data-graphic-rack value={rackId||''} disabled={busy||blocked} onChange={e=>setSelected(e.target.value)}><option value="">{w.choose}</option>{project.racks.map(r=><option key={r.id} value={r.id}>{r.name}</option>)}</select></label>}
    </div>
    {layout==='classic'&&canAudit&&<label><input type="checkbox" data-graphic-history checked={history} disabled={busy||blocked} onChange={e=>setHistory(e.target.checked)}/>{w.history}</label>}
    {layout==='classic'&&(scope==='client'||rackId)&&<ClassicConnectionsCsv api={api} session={session} project={project} rackId={rackId} lang={language} blocked={blocked||busy}/>}
    <div className="rc-inline-buttons"><button type="button" disabled={busy||blocked||scope==='rack'&&!rackId} data-graphic-open onClick={()=>act('preview')}>{w.preview}</button>
    {preview?.signature===signature&&<><button type="button" data-graphic-download disabled={blocked||busy} onClick={()=>act('download')}>{w.save}</button><button type="button" data-graphic-print disabled={blocked||busy} onClick={()=>act('print')}>{w.print}</button><button type="button" data-graphic-back onClick={close}>{w.back}</button></>}</div>
    {busy&&<p role="status">{w.working}</p>}{error&&<p role="alert" data-graphic-error={error}>{error==='report_too_large'?w.large:w.failed}</p>}
    {preview?.signature===signature&&<iframe key={preview.id} title={w.title+' · '+w[layout]} data-graphic-view sandbox="allow-same-origin allow-modals" srcDoc={preview.html} style={{width:'100%',height:'min(76vh,760px)',border:'1px solid currentColor'}} onLoad={e=>frameLoaded(e,preview)}/>}
  </details>;
}
