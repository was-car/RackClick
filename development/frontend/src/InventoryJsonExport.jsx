import {inventoryJsonExportAllowed,prepareInventoryJsonExport,sendInventoryJsonExport,recoverInventoryJsonExport,downloadInventoryJsonExport} from './inventory-json-export.ts';
import {prepareInventoryRackJsonExport,sendInventoryRackJsonExport,recoverInventoryRackJsonExport,downloadInventoryRackJsonExport} from './inventory-rack-json-export.ts';
import {inventoryJsonExportJournal,inventoryExportReference,inventoryExportOperation,executeInventoryExport} from './inventory-json-export-journal.ts';
import {inventoryJsonExportWords} from './inventory-json-export-words.ts';
import {inventoryRackJsonExportWords} from './inventory-rack-json-export-words.ts';
import {ApiError} from './api.ts';
const {useState,useRef,useEffect,useLayoutEffect}=React;

export function InventoryJsonExport({api,session,project,lang,onRefresh,blocked=false,authorityLost=false,rackId=null,expectedRequestId=null}){
 const rackMode=rackId!==null,dictionaries=rackMode?inventoryRackJsonExportWords:inventoryJsonExportWords,w=dictionaries[lang]||dictionaries.en;
 const actor=session.user.id,house=session.user.houseId,origin=window.location.origin,allowed=!authorityLost&&inventoryJsonExportAllowed(api,session,project.customerId);
 const context={origin,houseId:house,actorId:actor,customerId:project.customerId,scope:rackMode?'rack':'customer',rackId};
 const scopeRef=useRef(null),lock=useRef(false),revisionRef=useRef(project.revision);revisionRef.current=project.revision;
 const securityKey=JSON.stringify([actor,house,api.csrf,session.csrf,session.permissions,project.customerId,rackId,expectedRequestId,allowed]);
 if(!scopeRef.current||scopeRef.current.api!==api||scopeRef.current.key!==securityKey||scopeRef.current.origin!==origin)scopeRef.current={api,key:securityKey,origin,csrf:api.csrf,live:false,invalid:false};
 const scope=scopeRef.current,current=()=>scopeRef.current===scope&&scope.live&&!scope.invalid&&allowed&&api.actorId===actor&&api.csrf===scope.csrf;
 const [expanded,setExpanded]=useState(false),[ack,setAck]=useState(false),[ready,setReady]=useState(false),[checkpoint,setCheckpoint]=useState(null),[pending,setPending]=useState(null),[confirmed,setConfirmed]=useState(null),[busy,setBusy]=useState(false),[error,setError]=useState(null),[status,setStatus]=useState(null);
 const historicalMessage=confirmed&&confirmed.result.revision!==project.revision?w.historical.replace('{sourceRevision}',String(confirmed.result.revision)).replace('{currentRevision}',String(project.revision)):null;
 const attr=(name,value='')=>({['data-'+(rackMode?'rack-json-export-':'json-export-')+name]:value});
 const recover=(operation,signal)=>rackMode?recoverInventoryRackJsonExport(api,operation,signal):recoverInventoryJsonExport(api,operation,signal);
 const send=(operation,signal)=>rackMode?sendInventoryRackJsonExport(api,operation,signal):sendInventoryJsonExport(api,operation,signal);
 function failed(e){
  if(scopeRef.current!==scope||!scope.live)return;setError(e);
  if(e.status===401||e.status===403||['actor_changed','authentication_changed'].includes(e.code)||api.actorId!==actor||api.csrf!==scope.csrf){
   scope.invalid=true;setReady(false);setCheckpoint(null);setPending(null);setConfirmed(null);setAck(false);setStatus(null);setBusy(false);lock.current=false;
  }
 }
 function settled(){if(current()){lock.current=false;setBusy(false);}else failed(new ApiError(409,'actor_changed'));}
 function accept(value,reference){
  if(!current())throw new ApiError(409,'actor_changed');
  if(!value){setPending(reference);setConfirmed(null);setStatus('unknown');return;}
  setConfirmed({...value,operation:inventoryExportOperation(reference)});setPending(null);setStatus('confirmed');
 }
 useLayoutEffect(()=>{
  scope.live=true;lock.current=true;setReady(false);setBusy(allowed);setCheckpoint(null);setPending(null);setConfirmed(null);setAck(false);setError(null);setStatus(null);
  if(!allowed){lock.current=false;return()=>{scope.live=false;};}
  (async()=>{try{
   const reference=await inventoryJsonExportJournal('read',context);if(!current())throw new ApiError(409,'actor_changed');
   if(expectedRequestId&&reference?.requestId!==expectedRequestId)throw new ApiError(0,'inventory_export_storage');setReady(true);
   if(reference){setExpanded(true);setCheckpoint(reference);setPending(reference);accept(await recover(inventoryExportOperation(reference)),reference);}
  }catch(e){failed(e);}finally{settled();}})();
  return()=>{scope.live=false;};
 },[scope]);
 useLayoutEffect(()=>{setAck(false);},[project.revision]);
 useEffect(()=>{if(!pending)return;const warn=e=>{e.preventDefault();e.returnValue='';};window.addEventListener('beforeunload',warn);return()=>window.removeEventListener('beforeunload',warn);},[pending]);
 async function run(mode){
  if(lock.current||busy||blocked||!ready||!current()||!pending&&(!ack||checkpoint||expectedRequestId)||rackMode&&!pending&&!project.racks.some(r=>r.id===rackId))return;
  if(!pending&&project.revision!==revisionRef.current){setAck(false);setError(new ApiError(412,'revision_conflict'));return;}
  lock.current=true;setBusy(true);setError(null);setStatus(null);
  let reference=pending,started=false;
  try{
   if(reference){const operation=inventoryExportOperation(reference);accept(await (mode==='check'?recover(operation):send(operation)),reference);}
   else{
    const operation=rackMode?prepareInventoryRackJsonExport(api,actor,project.customerId,rackId,project.revision):prepareInventoryJsonExport(api,actor,project.customerId,project.revision);
    reference=inventoryExportReference(context,operation);
    const value=await executeInventoryExport(api,reference,{current,write:()=>inventoryJsonExportJournal('write',context,reference),pending:()=>{started=true;setCheckpoint(reference);setPending(reference);setAck(false);},send:()=>send(operation)});
    accept(value,reference);
   }
  }catch(e){
   // Only the first definitely rejected attempt can discard its own new local reference.
   // An earlier uncertain attempt remains queryable even if a later retry is rejected.
   if(started&&current()&&!e.uncertain&&e.status>=400&&e.status<500){try{await inventoryJsonExportJournal('remove',context,reference);if(current()){setCheckpoint(null);setPending(null);}}catch(cleanup){failed(cleanup);}}
   failed(e);
  }finally{settled();}
 }
 async function download(){
  if(lock.current||busy||blocked||!confirmed||!checkpoint||!current())return;lock.current=true;setBusy(true);setError(null);
  try{
   const value=await recover(inventoryExportOperation(checkpoint));if(!value)throw new ApiError(200,'response_invalid');if(!current())throw new ApiError(409,'actor_changed');
   if(rackMode)downloadInventoryRackJsonExport(value,api,session,project.customerId,rackId);else downloadInventoryJsonExport(value,api,session,project.customerId);
   setConfirmed({...value,operation:inventoryExportOperation(checkpoint)});setStatus('started');
  }catch(e){if(scopeRef.current===scope&&scope.live){setConfirmed(null);setPending(checkpoint);setStatus(null);}failed(e);}finally{settled();}
 }
 async function closeConfirmed(){
  if(lock.current||busy||blocked||!confirmed||!checkpoint||!current())return;lock.current=true;setBusy(true);setError(null);
  try{await inventoryJsonExportJournal('remove',context,checkpoint);if(!current())throw new ApiError(409,'actor_changed');setCheckpoint(null);setPending(null);setConfirmed(null);setStatus(null);setAck(false);}
  catch(e){failed(e);}finally{settled();}
 }
 if(!allowed)return null;
 const counts=confirmed?.document.inventory,rackAvailable=!rackMode||project.racks.some(r=>r.id===rackId);
 return <section className="ir-location" {...(rackMode?{'data-rack-json-export':''}:{'data-inventory-json-export':''})} style={{minWidth:0,overflowWrap:'anywhere'}}>
  <button type="button" {...attr('toggle')} disabled={busy} aria-expanded={expanded} onClick={()=>setExpanded(value=>!value)}>{w.title}</button>
  {expanded&&<div><p>{w.scope}</p>{rackMode&&<p>{project.racks.find(r=>r.id===rackId)?.name||rackId}</p>}<p {...attr('warning')}>{w.warning}</p><p className="rc-muted">{w.limits}</p>{!rackAvailable&&<p role="status">{w.missingRack}</p>}
   {!checkpoint&&<><label><input {...attr('ack')} type="checkbox" checked={ack} disabled={busy||blocked||!ready||scope.invalid||!rackAvailable||!!expectedRequestId} onChange={e=>setAck(e.target.checked)}/>{w.ack}</label><button type="button" {...attr('generate')} disabled={busy||blocked||!ready||!ack||scope.invalid||!rackAvailable||!!expectedRequestId} onClick={()=>run('send')}>{busy?w.working:w.generate}</button></>}
   {pending&&<><p role="status" {...attr('pending')}>{w.pending}</p><button type="button" {...attr('check')} disabled={busy||blocked||scope.invalid} onClick={()=>run('check')}>{w.check}</button><button type="button" {...attr('retry')} disabled={busy||blocked||scope.invalid} onClick={()=>run('send')}>{w.retry}</button></>}
   {confirmed&&<><dl className="rc-session" {...attr('counts')}><dt>{w.rows}</dt><dd>{confirmed.result.archive.rowCount}</dd><dt>{w.racks}</dt><dd>{counts.racks.length}</dd><dt>{w.devices}</dt><dd>{counts.devices.length}</dd><dt>{w.connections}</dt><dd>{counts.connections.length}</dd></dl>{historicalMessage&&<p role="status" {...attr('history')}>{historicalMessage}</p>}<button type="button" {...attr('download')} disabled={busy||blocked||scope.invalid} onClick={download}>{w.download}</button><button type="button" {...attr('close')} disabled={busy||blocked||scope.invalid} onClick={closeConfirmed}>{w.close}</button></>}
   {status&&<p role="status" {...attr('status',status)}>{w[status]}</p>}
   {error&&<div role="alert" {...attr('error')}><p>{error.code==='inventory_export_storage'?w.storage:error.status===412?w.stale:error.code==='report_too_large'?w.large:w.error}</p>{error.status===412&&!pending&&<button type="button" disabled={busy||blocked} onClick={()=>onRefresh()}>{w.refresh}</button>}</div>}
   <details><summary>{w.details}</summary><p>{w.revision}: {checkpoint?.revision||project.revision}</p>{checkpoint&&<p>{w.request}: <span {...attr('request')}>{checkpoint.requestId}</span></p>}{confirmed&&<p>SHA256: {confirmed.result.archive.sha256}</p>}</details>
  </div>}
 </section>;
}
