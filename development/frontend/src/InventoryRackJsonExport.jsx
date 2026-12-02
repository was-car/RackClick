import {InventoryJsonExport} from './InventoryJsonExport.jsx';
import {inventoryJsonExportAllowed} from './inventory-json-export.ts';
import {inventoryRackExportReferences,validInventoryExportReference} from './inventory-json-export-journal.ts';
import {inventoryRackJsonExportWords} from './inventory-rack-json-export-words.ts';
import {ApiError} from './api.ts';
const {useState,useRef,useLayoutEffect}=React;
// Reuse the guarded lifecycle. Locally saved references remain reachable if their rack was deleted.
export function InventoryRackJsonExport(props){
 const {api,session,project,lang,blocked=false,authorityLost=false}=props,w=inventoryRackJsonExportWords[lang]||inventoryRackJsonExportWords.en;
 const actor=session.user.id,house=session.user.houseId,origin=window.location.origin,allowed=!authorityLost&&inventoryJsonExportAllowed(api,session,project.customerId);
 const context={origin,houseId:house,actorId:actor,customerId:project.customerId},key=JSON.stringify([origin,house,actor,project.customerId,api.csrf,session.csrf,session.permissions,allowed]);
 const scopeRef=useRef(null),lock=useRef(false);if(!scopeRef.current||scopeRef.current.api!==api||scopeRef.current.key!==key)scopeRef.current={api,key,csrf:api.csrf,live:false,invalid:false};
 const scope=scopeRef.current,current=()=>scopeRef.current===scope&&scope.live&&!scope.invalid&&allowed&&api.actorId===actor&&api.csrf===scope.csrf&&inventoryJsonExportAllowed(api,session,project.customerId);
 const [references,setReferences]=useState([]),[choice,setChoice]=useState(''),[selected,setSelected]=useState(null),[busy,setBusy]=useState(false),[error,setError]=useState(null);
 function fail(e){if(scopeRef.current!==scope||!scope.live)return;setReferences([]);setChoice('');setSelected(null);setError(e);if(api.actorId!==actor||api.csrf!==scope.csrf)scope.invalid=true;}
 async function refreshSaved(){
  if(lock.current||!current())return;lock.current=true;setBusy(true);setError(null);
  try{const values=await inventoryRackExportReferences(context);if(!current())throw new ApiError(409,'actor_changed');setReferences(values);setChoice('');}
  catch(e){fail(e);}finally{if(scopeRef.current===scope&&scope.live){lock.current=false;setBusy(false);}}
 }
 function selectSaved(){if(busy||blocked||!current())return;const reference=references.find(r=>r.requestId===choice);if(!validInventoryExportReference(reference)||reference.scope!=='rack')return;setSelected(reference);}
 useLayoutEffect(()=>{scope.live=true;lock.current=false;setReferences([]);setChoice('');setSelected(null);setError(null);if(allowed)refreshSaved();return()=>{scope.live=false;};},[scope]);
 useLayoutEffect(()=>{setSelected(null);setChoice('');},[props.rackId]);
 const effectiveRackId=selected?.rackId||props.rackId||null;
 if(!allowed)return null;
 return <section data-rack-json-export-area style={{minWidth:0,overflowWrap:'anywhere'}}>
  <details className="ir-location" data-rack-json-export-recovery><summary>{w.savedTitle}</summary>
   <p>{w.savedDescription}</p><label>{w.savedPrompt}<select data-rack-json-export-saved value={choice} disabled={busy||blocked||scope.invalid} style={{maxWidth:'100%'}} onChange={e=>setChoice(e.target.value)}><option value="">—</option>{references.map(r=><option key={r.requestId} value={r.requestId}>{r.rackId} · {w.revision} {r.revision} · {r.requestId}</option>)}</select></label>
   {!busy&&!references.length&&<p>{w.savedEmpty}</p>}
   <button type="button" data-rack-json-export-recover-saved disabled={busy||blocked||!choice||scope.invalid} onClick={selectSaved}>{w.savedRecover}</button><button type="button" data-rack-json-export-refresh-saved disabled={busy||scope.invalid} onClick={refreshSaved}>{w.savedRefresh}</button>
   {selected&&props.rackId&&<button type="button" data-rack-json-export-use-current disabled={busy||blocked} onClick={()=>{setSelected(null);setChoice('');}}>{w.useCurrent}</button>}
   {error&&<p role="alert" data-rack-json-export-recovery-error>{w.storage}</p>}
  </details>
  {effectiveRackId&&<InventoryJsonExport {...props} key={effectiveRackId+':'+(selected?.requestId||'current')} rackId={effectiveRackId} expectedRequestId={selected?.requestId||null}/>}
 </section>;
}
