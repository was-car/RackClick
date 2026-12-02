import {ApiError} from './api.ts';
import {inventoryRc9CsvExportAllowed,authorizedInventoryRc9CsvCustomers,prepareInventoryRc9CsvExport,inventoryRc9CsvExportReference,inventoryRc9CsvExportOperation,inventoryRc9CsvExportJournal,executeInventoryRc9CsvExport,sendInventoryRc9CsvExport,recoverInventoryRc9CsvExport,cancelInventoryRc9CsvExport,downloadInventoryRc9CsvExport} from './inventory-rc9-csv-export.ts';
import {inventoryRc9CsvExportWords} from './inventory-rc9-csv-export-words.ts';
const {useState,useRef,useEffect,useLayoutEffect}=React;

export function useInventoryRc9CsvExport({api,session,project,lang,blocked=false,authorityLost=false,onRefresh}) {
 const context={origin:window.location.origin,houseId:session.user.houseId,actorId:session.user.id};
 const allowed=!authorityLost&&inventoryRc9CsvExportAllowed(api,session,project.customerId),scopeRef=useRef(null),lock=useRef(false),latest=useRef(null);
 const securityKey=JSON.stringify([context,project.customerId,api.csrf,session.csrf,session.permissions,authorityLost]);
 if(!scopeRef.current||scopeRef.current.api!==api||scopeRef.current.key!==securityKey)scopeRef.current={api,key:securityKey,csrf:api.csrf,live:false};
 const scope=scopeRef.current,current=()=>scopeRef.current===scope&&scope.live&&api.actorId===context.actorId&&api.csrf===scope.csrf&&session.csrf===scope.csrf;
 const initial=()=>({expanded:false,ready:false,busy:false,error:null,scope:'customer',selected:[],customers:null,filter:'',ack:false,cancelAck:false,pending:null,confirmed:null,checkpoint:null,status:null});
 const [state,setState]=useState(initial);latest.current={state,project,lang,blocked,authorityLost};
 const update=values=>{if(scopeRef.current===scope&&scope.live)setState(s=>({...s,...values}));};
 const check=()=>{if(!current())throw new ApiError(409,'actor_changed');};
 function fail(error){if(scopeRef.current!==scope||!scope.live)return;update({error,...(error.status===401||error.status===403||!current()?{confirmed:null,ack:false}:{} )});}
 function done(){if(scopeRef.current===scope&&scope.live){lock.current=false;update({busy:false});}}
 async function accept(value,reference) {
  check();if(value.state==='notRecorded'){update({pending:reference,checkpoint:reference,confirmed:null,status:'unknown'});return;}
  if(!['committed','cancelled'].includes(value.state))throw new ApiError(200,'response_invalid',true);
  // Only definite commit/cancel removes its own opaque reference. Unknown/errors retain it.
  await inventoryRc9CsvExportJournal('remove',context,reference);check();
  update({pending:null,checkpoint:reference,confirmed:value.state==='committed'?value.operation:null,status:value.state==='committed'?'confirmed':'cancelled',ack:false,cancelAck:false});
 }
 useLayoutEffect(()=>{
  scope.live=true;lock.current=true;setState(s=>({...initial(),expanded:s.expanded,busy:true}));
  (async()=>{try {
   const reference=await inventoryRc9CsvExportJournal('read',context);check();update({ready:true});
   if(reference){update({expanded:true,pending:reference,checkpoint:reference});if(authorityLost){update({error:new ApiError(403,'forbidden')});return;}
    const value=await recoverInventoryRc9CsvExport(api,inventoryRc9CsvExportOperation(reference),undefined,current);check();await accept(value,reference);check();}
  }catch(error){fail(error);}finally{done();}})();
  return()=>{scope.live=false;};
 },[scope]);
 useLayoutEffect(()=>{update({ack:false});},[project.revision]);
 useEffect(()=>{if(!state.pending)return;const warn=e=>{e.preventDefault();e.returnValue='';};window.addEventListener('beforeunload',warn);return()=>window.removeEventListener('beforeunload',warn);},[state.pending]);
 function edit(values){if(lock.current||latest.current.blocked||!current()||latest.current.state.pending||latest.current.state.checkpoint)return;update({...values,ack:false,error:null,status:null});}
 async function loadCustomers(){
  if(lock.current||latest.current.blocked||!current()||latest.current.authorityLost||latest.current.state.pending||latest.current.state.checkpoint)return;
  lock.current=true;update({busy:true,error:null});try{const resources=await api.customers();check();const customers=authorizedInventoryRc9CsvCustomers(api,session,resources);update({customers,selected:[],ack:false});}catch(error){fail(error);}finally{done();}
 }
 function chooseAll(){
  const customers=latest.current.state.customers||[];if(customers.length>500){update({error:new ApiError(422,'csv_selection_limit')});return;}edit({selected:customers.map(c=>c.id)});
 }
 function choose(customerId,checked){const ids=latest.current.state.selected.filter(id=>id!==customerId);if(checked)ids.push(customerId);if(ids.length>500){update({error:new ApiError(422,'csv_selection_limit')});return;}edit({selected:ids});}
 async function generate(){
  const before=latest.current,s=before.state;if(lock.current||before.blocked||before.authorityLost||!current()||!s.ready||s.pending||s.checkpoint||!s.ack)return;
  lock.current=true;update({busy:true,error:null,status:null});let reference=null,durable=false;try {
   let customers;if(s.scope==='customer'){if(!allowed)throw new ApiError(403,'forbidden');customers=[{customerId:before.project.customerId,revision:before.project.revision}];}
   else {if(!s.customers||!s.selected.length)throw new ApiError(422,'request_invalid');customers=s.selected.map(id=>{const c=s.customers.find(c=>c.id===id);if(!c)throw new ApiError(422,'request_invalid');return {customerId:c.id,revision:c.revision};});}
   const operation=await prepareInventoryRc9CsvExport(api,session,{scope:s.scope,language:before.lang,customers});check();
   if(latest.current.project.customerId!==before.project.customerId||latest.current.project.revision!==before.project.revision||latest.current.blocked||latest.current.authorityLost)throw new ApiError(412,'revision_conflict');
   reference=inventoryRc9CsvExportReference(context,operation);const value=await executeInventoryRc9CsvExport(api,reference,{current:()=>current()&&!latest.current.blocked&&!latest.current.authorityLost&&latest.current.project.revision===before.project.revision,write:async()=>{await inventoryRc9CsvExportJournal('write',context,reference);durable=true;},pending:r=>update({pending:r,checkpoint:r,ack:false}),send:()=>sendInventoryRc9CsvExport(api,operation,undefined,current)});check();
   await accept({state:'committed',operation:value},reference);check();
  }catch(error){if(durable&&reference&&current())update({pending:reference,checkpoint:reference,ack:false});fail(error);}finally{done();}
 }
 async function query(cancel=false,acknowledged=false){
  const s=latest.current.state,reference=s.pending||s.checkpoint;if(lock.current||latest.current.blocked||latest.current.authorityLost||!reference||!current()||cancel&&!acknowledged)return;
  lock.current=true;update({busy:true,error:null});try{
   const operation=inventoryRc9CsvExportOperation(reference),value=await (cancel?cancelInventoryRc9CsvExport(api,operation,undefined,current):recoverInventoryRc9CsvExport(api,operation,undefined,current));check();await accept(value,reference);check();
  }catch(error){fail(error);}finally{done();}
 }
 async function download(){
  const s=latest.current.state;if(lock.current||latest.current.blocked||latest.current.authorityLost||!s.checkpoint||!s.confirmed||!current())return;
  lock.current=true;update({busy:true,error:null});try{
   // Historical bytes are reauthorized by the server over every target immediately before download.
   const value=await recoverInventoryRc9CsvExport(api,inventoryRc9CsvExportOperation(s.checkpoint),undefined,current);check();
   if(value.state!=='committed'||!value.operation)throw new ApiError(200,'response_invalid');downloadInventoryRc9CsvExport(value.operation,api,session);check();update({confirmed:value.operation,status:'started'});
  }catch(error){fail(error);}finally{done();}
 }
 function close(){if(lock.current||latest.current.blocked||!current()||latest.current.state.pending)return;update({checkpoint:null,confirmed:null,status:null,ack:false,error:null});}
 function acknowledge(value){if(!lock.current&&!latest.current.state.checkpoint&&current())update({ack:value});}
 function toggle(value){update({expanded:value});}
 function cancellation(value){if(!lock.current&&current())update({cancelAck:value});}
 return {state,allowed,current,edit,choose,chooseAll,loadCustomers,generate,query,download,close,acknowledge,toggle,cancellation,onRefresh};
}

export function InventoryRc9CsvExport(props) {
 const h=useInventoryRc9CsvExport(props),s=h.state,w=inventoryRc9CsvExportWords[props.lang]||inventoryRc9CsvExportWords.en;
 if(!h.allowed&&!s.pending&&!s.checkpoint&&!s.error)return null;
 const disabled=s.busy||props.blocked||!s.ready||!h.current()||props.authorityLost,locked=disabled||!!s.pending||!!s.checkpoint;
 const filtered=(s.customers||[]).filter(c=>(c.name+' '+c.id).toLocaleLowerCase().includes(s.filter.toLocaleLowerCase())),ref=s.pending||s.checkpoint;
 const error=s.error&&(s.error.code==='inventory_rc9_csv_storage'?w.storage:s.error.status===412?w.stale:s.error.status===401||s.error.status===403?w.forbidden:s.error.code==='report_too_large'?w.large:s.error.code==='csv_selection_limit'?w.selectionLimit:w.error);
 return <details data-p05-rc9-csv-export className="rc-admin-section" open={s.expanded} onToggle={e=>h.toggle(e.currentTarget.open)}><summary>{w.title}</summary>{s.expanded&&<section aria-label={w.title} aria-busy={s.busy} style={{minWidth:0,overflowWrap:'anywhere'}}>
  <p>{w.help}</p><p className="rc-muted">{w.warning}</p><p className="rc-muted">{w.limits}</p>{s.busy&&<p role="status">{w.working}</p>}{error&&<p role="alert" data-p05-rc9-csv-error>{error}</p>}
  {!ref&&<><label>{w.scope}<select name="p05Rc9CsvScope" value={s.scope} disabled={locked} onChange={e=>h.edit({scope:e.target.value,selected:[],customers:null,filter:''})}><option value="customer" disabled={!h.allowed}>{w.customer}</option><option value="customers">{w.customers}</option></select></label>
   {s.scope==='customer'?<p>{props.project.customerId} · {w.revision}: {props.project.revision}</p>:<div><button type="button" data-p05-action="rc9Csv.loadCustomers" disabled={locked} onClick={h.loadCustomers}>{w.loadCustomers}</button>{s.customers&&<><label>{w.filter}<input name="p05Rc9CsvFilter" type="search" value={s.filter} disabled={locked} onChange={e=>h.edit({filter:e.target.value})}/></label><p>{w.selected}: {s.selected.length} / 500</p><button type="button" data-p05-action="rc9Csv.selectAll" disabled={locked||s.customers.length===0||s.customers.length>500} onClick={h.chooseAll}>{w.selectAll}</button>{!s.customers.length&&<p>{w.empty}</p>}<ul style={{maxHeight:280,overflowY:'auto'}}>{filtered.map(c=><li key={c.id}><label><input type="checkbox" name={'p05Rc9CsvCustomer-'+c.id} checked={s.selected.includes(c.id)} disabled={locked} onChange={e=>h.choose(c.id,e.target.checked)}/>{c.name} · {c.id} · {w.revision}: {c.revision}</label></li>)}</ul></>}</div>}
   <label><input name="p05Rc9CsvConfirm" type="checkbox" checked={s.ack} disabled={locked||s.scope==='customers'&&!s.selected.length} onChange={e=>h.acknowledge(e.target.checked)}/>{w.ack}</label><button type="button" data-p05-action="rc9Csv.generate" disabled={locked||!s.ack||s.scope==='customers'&&!s.selected.length} onClick={h.generate}>{w.generate}</button>
  </>}
  {s.pending&&<div className="ir-warning" data-p05-rc9-csv-pending><p>{w.pending}</p><button type="button" data-p05-action="rc9Csv.query" disabled={disabled} onClick={()=>h.query()}>{w.query}</button><label><input name="p05Rc9CsvCancel" type="checkbox" checked={s.cancelAck} disabled={disabled} onChange={e=>h.cancellation(e.target.checked)}/>{w.cancelAck}</label><button type="button" data-p05-action="rc9Csv.cancel" disabled={disabled||!s.cancelAck} onClick={()=>h.query(true,s.cancelAck)}>{w.cancel}</button></div>}
  {s.confirmed&&!props.authorityLost&&<div data-p05-rc9-csv-receipt><p>{w.rows}: {s.confirmed.result.report.rowCount} · {w.bytes}: {s.confirmed.result.report.byteLength}</p><p>SHA256: {s.confirmed.result.report.sha256}</p><button type="button" data-p05-action="rc9Csv.download" disabled={disabled} onClick={h.download}>{w.download}</button></div>}
  {s.checkpoint&&!s.pending&&<><button type="button" data-p05-action="rc9Csv.queryReceipt" disabled={disabled} onClick={()=>h.query()}>{w.query}</button><button type="button" data-p05-action="rc9Csv.close" disabled={disabled} onClick={h.close}>{w.close}</button></>}
  {s.status&&<p role="status" data-p05-rc9-csv-status={s.status}>{w[s.status]}</p>}{ref&&<details><summary>{w.details}</summary><p>{w.request}: {ref.requestId}</p><p>{w.intent}: {ref.intentSha256}</p><p>{w.scope}: {ref.scope==='customer'?w.customer:w.customers} · {ref.language.toUpperCase()}</p><ul>{ref.customers.map(c=><li key={c.customerId}>{c.customerId} · {w.revision}: {c.revision}</li>)}</ul></details>}
  {s.error?.status===412&&<button type="button" disabled={s.busy||props.blocked||!h.current()} onClick={()=>props.onRefresh?.()}>{w.refresh}</button>}
 </section>}</details>;
}
