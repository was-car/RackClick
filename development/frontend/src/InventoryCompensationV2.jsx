import {allows} from './api.ts';
import {loadCompensationEligibility,loadCompensationPreview,prepareCompensationMutation} from './inventory-compensation-v2.ts';
import {compensationRequiredCapability,compensationUiWords} from './inventory-compensation-ui.ts';
const {useState,useRef,useEffect}=React;

function Scope({preview,form,setForm,disabled,lang}) {
 const w=compensationUiWords[lang]||compensationUiWords.en;
 const [visible,setVisible]=useState(50),[reservedVisible,setReservedVisible]=useState(50);
 return <section data-compensation-v2-scope style={{overflowWrap:'anywhere'}}>
  <p>{w.scope}</p><p>{w.operation}: {preview.causalOperationId}</p>
  <p>{w.revision}: {preview.revision} · {w.expires}: <time dateTime={preview.expiresAtUtc}>{new Date(preview.expiresAtUtc).toLocaleString(lang)}</time></p>
  <h3>{w.impact}: {preview.impactCount}</h3>
  <ol data-compensation-impact>{preview.impact.changes.slice(0,visible).map(change=><li key={change.table+':'+change.id+':'+change.ordinal} data-compensation-change={change.id}>
   <details><summary>{w[change.effect]} · {change.table} · {change.id}{change.table==='inventory_connection_endpoint'?' / '+change.ordinal:''}</summary>
    <dl><dt>{w.before}</dt><dd><pre style={{whiteSpace:'pre-wrap'}}>{JSON.stringify(change.before,null,2)}</pre></dd><dt>{w.after}</dt><dd><pre style={{whiteSpace:'pre-wrap'}}>{JSON.stringify(change.after,null,2)}</pre></dd></dl>
   </details>
  </li>)}</ol>
  {visible<preview.impact.changes.length&&<button type="button" data-impact-more onClick={()=>setVisible(count=>count+50)}>{w.more} ({visible}/{preview.impactCount})</button>}
  <p>{w.omitted}</p>
  <h3>{w.reserved}: {preview.reservedCount}</h3>
  {preview.reservedCount>0&&<><ul data-compensation-reserved>{preview.reservedPortIds.slice(0,reservedVisible).map(id=><li key={id}>{id}</li>)}</ul>
   {reservedVisible<preview.reservedCount&&<button type="button" onClick={()=>setReservedVisible(count=>count+50)}>{w.more} ({reservedVisible}/{preview.reservedCount})</button>}
   <label><input type="checkbox" data-confirm-v2-reserved checked={!!form.reservedConfirmed} disabled={disabled} onChange={e=>setForm({...form,reservedConfirmed:e.target.checked})}/>{w.confirmReserved}</label></>}
  <label><input type="checkbox" data-confirm-v2-impact checked={!!form.confirmed} disabled={disabled} onChange={e=>setForm({...form,confirmed:e.target.checked})}/>{w.confirmImpact}</label>
 </section>;
}

export function InventoryCompensationV2({api,session,project,lang,knownRevision,blocked,onOpen,onAvailability}) {
 const w=compensationUiWords[lang]||compensationUiWords.en;
 const [state,setState]=useState({loading:true}),[preparing,setPreparing]=useState(false),[attempt,setAttempt]=useState(0);
 const origin=useRef({api,actorId:session.user.id,customerId:project.customerId}),current=useRef(null),alive=useRef(true),controller=useRef(null);
 current.current={api,actorId:session.user.id,customerId:project.customerId,revision:project.revision,knownRevision,blocked,session};
 const permissions=JSON.stringify(session.permissions);
 function valid(context,signal){const latest=current.current;return alive.current&&!signal?.aborted&&latest.api===context.api&&latest.actorId===context.actorId&&latest.customerId===context.customerId&&api.actorId===context.actorId&&context.api===origin.current.api&&context.actorId===origin.current.actorId&&context.customerId===origin.current.customerId;}
 useEffect(()=>{alive.current=true;return()=>{alive.current=false;controller.current?.abort();}},[]);
 useEffect(()=>{
  const context={...current.current},abort=new AbortController();controller.current?.abort();controller.current=abort;
  setState({loading:true});setPreparing(false);
  loadCompensationEligibility(api,context.customerId,abort.signal).then(value=>{
   if(!valid(context,abort.signal))return;
   onAvailability?.(true);
   setState({loading:false,value});
  }).catch(error=>{
   if(!valid(context,abort.signal))return;
   // Only a missing feature route retains the historical v1 UI. A malformed,
   // unauthorized or interrupted response never becomes a legacy write path.
   if(error.status===404){onAvailability?.(false);setState({loading:false,legacy:true});}
   else{onAvailability?.(true);setState({loading:false,error});}
  });
  return()=>abort.abort();
 },[api,session.user.id,project.customerId,project.revision,knownRevision,permissions,attempt]);

 async function open(redo){
  const context={...current.current},eligibility=state.value,abort=new AbortController();
  controller.current?.abort();controller.current=abort;
  if(!eligibility||context.blocked||context.knownRevision>context.revision||eligibility.revision!==context.revision||!valid(context,abort.signal))return;
  const requiredCapability=compensationRequiredCapability(eligibility.sourceCommand,redo);
  if(!requiredCapability||!allows(context.session,requiredCapability,context.customerId))return;
  setPreparing(true);setState(old=>({...old,error:null}));
  try{
   const loaded=await loadCompensationPreview(api,context.customerId,eligibility.causalOperationId,context.revision,redo,abort.signal);
   if(!valid(context,abort.signal)||current.current.blocked||current.current.revision!==context.revision||current.current.knownRevision>context.revision)return;
   const preview=Object.freeze({...loaded,requiredCapability});
   const command={type:redo?'operations.redo':'operations.compensate',payload:{operationId:preview.causalOperationId}};
   function check(form,snapshot){
    if(snapshot.customerId!==context.customerId||snapshot.revision!==preview.revision)throw {status:412,code:'revision_conflict'};
    if(Date.now()>=Date.parse(preview.expiresAtUtc))throw {status:409,code:'compensation_preview_expired'};
    if(!form.confirmed||preview.reservedCount>0&&!form.reservedConfirmed)throw {status:422,code:'confirmation_required'};
    return command;
   }
   onOpen({label:redo?'redoInventory':'undoInventory',title:redo?w.redo:w.undo,submitLabel:w.save,requiredCapability,
    initial:{confirmed:false,reservedConfirmed:false},fields:[],build:check,
    prepareOperation:async(form,snapshot)=>{check(form,snapshot);return prepareCompensationMutation(api,preview,context.actorId);},
    render:(form,setForm,disabled)=><Scope preview={preview} form={form} setForm={setForm} disabled={disabled} lang={lang}/>});
  }catch(error){if(valid(context,abort.signal))setState(old=>({...old,error}));}
  finally{if(valid(context,abort.signal))setPreparing(false);}
 }
 if(state.legacy)return null;
 const value=state.value,stale=!value||value.revision!==project.revision||knownRevision>project.revision;
 const canUndo=value?.canUndo||value?.requiresLegacyPreview&&value.causalOperationId===value.originalOperationId;
 const canRedo=value?.canRedo||value?.requiresLegacyPreview&&value.causalOperationId!==value.originalOperationId;
 const permitted=redo=>{const cap=compensationRequiredCapability(value?.sourceCommand,redo);return cap&&allows(session,cap,project.customerId);};
 const disabled=blocked||state.loading||preparing||stale;
 const errorText=state.error?.status===412?w.stale:state.error?.status===403?w.permission:state.error?.code==='response_invalid'?w.invalid:w.failed;
 return <section data-compensation-v2 aria-label={w.title} style={{display:'flex',flexWrap:'wrap',gap:8,alignItems:'center'}}>
  <button type="button" data-compensation-undo disabled={disabled||!canUndo||!permitted(false)} onClick={()=>open(false)}>{w.undo}</button>
  <button type="button" data-compensation-redo disabled={disabled||!canRedo||!permitted(true)} onClick={()=>open(true)}>{w.redo}</button>
  <button type="button" data-compensation-refresh disabled={blocked||state.loading||preparing} onClick={()=>setAttempt(value=>value+1)}>{w.refresh}</button>
  <span role="status">{state.loading||preparing?w.loading:canUndo||canRedo?w.ready:w.unavailable}</span>
  {state.error&&<p role="alert">{errorText}</p>}
 </section>;
}
