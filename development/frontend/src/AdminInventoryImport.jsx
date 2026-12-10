import {DocumentSourceSelect,DocumentTransferEffect} from './InventoryDocumentTransfer.jsx';
import {inventoryImportWords} from './admin-inventory-import-words.ts';
import {AdminInventoryImportInspection} from './AdminInventoryImportInspection.jsx';
import {inventoryImportInspectionWords} from './admin-inventory-import-inspection-words.ts';
import {ApiError} from './api.ts';
import {inventoryDataWords} from './admin-inventory-data-words.ts';
import {inventoryDataCountKeys, readInventoryDataFile, INVENTORY_ARCHIVE_MAX_BYTES} from './admin-inventory-data.ts';
import {inventoryImportAllowed,inventoryImportIsRc9,suggestInventoryImportMapping,validateInventoryImportMapping,prepareInventoryImportIntent,prepareInventoryImportMapping,inventoryImportJournal,executeInventoryImport,inventoryImportStatus,cancelInventoryImport,downloadInventoryImportOriginal,readInventoryImportStage} from './admin-inventory-import.ts';

const {useState,useRef,useEffect,useLayoutEffect}=React;
function displayMetadata(value){let shown='',count=0;for(const scalar of value){if(count++>=160)return shown+'…';shown+=scalar;}return shown;}
function ImportCounts({counts,w,labels}){return <details data-import-counts><summary>{w.counts}</summary><dl className="rc-session">{inventoryDataCountKeys.map(key=><React.Fragment key={key}><dt>{labels[key]}</dt><dd data-import-count={key}>{counts[key]}</dd></React.Fragment>)}</dl></details>;}
function ImportCustomers({customers,w,lang}){return <details data-import-customers open><summary>{w.customers}</summary>{customers.map(customer=><article key={customer.id} className="rc-detail"><p>{customer.name}</p><p>{w.newId}: <strong>{customer.id}</strong></p><p>{w.source}: {customer.sourceKeys.join(', ')}</p>{customer.writesDocumentProfile&&<DocumentTransferEffect writes lang={lang}/>}</article>)}</details>;}

export function AdminInventoryImport({api,session,lang,revision,blocked=false,onBlockedChange,onInventoryChanged}){
 const w=inventoryImportWords[lang]||inventoryImportWords.en,labels=(inventoryDataWords[lang]||inventoryDataWords.en).labels;
 const actor=session.user.id,house=session.user.houseId,origin=window.location.origin,allowed=inventoryImportAllowed(session);
 const securityKey=JSON.stringify([actor,house,api.csrf,session.csrf,[...session.permissions.systemhausCapabilities].sort()]);
 const scopeRef=useRef(null),lock=useRef(false),fileRef=useRef(null),notified=useRef(new Set()),revisionRef=useRef(revision);revisionRef.current=revision;
 if(!scopeRef.current||scopeRef.current.api!==api||scopeRef.current.securityKey!==securityKey||scopeRef.current.origin!==origin)scopeRef.current={api,securityKey,origin,csrf:api.csrf,live:false,invalid:false};
 const scope=scopeRef.current,context={actorId:actor,houseId:house,origin};
 const current=()=>scopeRef.current===scope&&scope.live&&!scope.invalid&&api.actorId===actor&&api.csrf===scope.csrf&&allowed;
 const [ready,setReady]=useState(false),[authorized,setAuthorized]=useState(false),[busy,setBusy]=useState(true),[error,setError]=useState(null);
 const [selected,setSelected]=useState(null),[fileName,setFileName]=useState(''),[stage,setStage]=useState(null),[mapping,setMapping]=useState(null),[plan,setPlan]=useState(null),[receipt,setReceipt]=useState(null);
 const [checkpoint,setCheckpoint]=useState(null),[pending,setPending]=useState(null),[unknown,setUnknown]=useState(false),[confirm,setConfirm]=useState(false),[cancelAck,setCancelAck]=useState(false),[cancelled,setCancelled]=useState(false);
 useLayoutEffect(()=>{onBlockedChange?.(allowed&&(busy||!!checkpoint||!!pending));},[allowed,busy,checkpoint,pending,onBlockedChange]);
 useEffect(()=>()=>onBlockedChange?.(false),[onBlockedChange]);
 function report(e){setError(e);if(e.status===401||e.status===403||['actor_changed','authentication_changed'].includes(e.code)){scope.invalid=true;setAuthorized(false);setSelected(null);setFileName('');setStage(null);setMapping(null);setPlan(null);setReceipt(null);setConfirm(false);setBusy(false);lock.current=false;if(fileRef.current)fileRef.current.value='';}if(e.code==='inventory_import_storage')setReady(false);}
 function failed(e){if(scopeRef.current!==scope||!scope.live||scope.invalid)return;if(current()||e.status===401||e.status===403||['actor_changed','authentication_changed'].includes(e.code))report(e);}
 function settled(){if(current()){lock.current=false;setBusy(false);}else failed(new ApiError(409,'actor_changed'));}
 async function accept(value,intent){
  if(!current())return;if(!value){setUnknown(true);return;}setAuthorized(true);setUnknown(false);setCancelAck(false);
  if(value.kind==='inventoryImportStage'){setStage(value);setMapping(suggestInventoryImportMapping(value));setPlan(null);setPending(null);setSelected(null);setFileName('');if(fileRef.current)fileRef.current.value='';return;}
  if(value.kind==='inventoryImportPlan'){setPlan(value);setPending(null);setConfirm(false);return;}
  if(value.kind==='inventoryImport'){
   setReceipt(value);setConfirm(false);
   if(!notified.current.has(value.operationId)){notified.current.add(value.operationId);await onInventoryChanged?.(value);if(!current())return;}
  }else if(value.state==='cancelled')setCancelled(true);
  else throw Error('response_invalid');
  // Receipt survives journal cleanup errors. Only confirmed commit/cancel clears the intention.
  await inventoryImportJournal('remove',context,intent);if(!current())return;
  setCheckpoint(null);setPending(null);setStage(null);setPlan(null);setMapping(null);setSelected(null);setFileName('');
 }
 useLayoutEffect(()=>{
  scope.live=true;lock.current=true;notified.current=new Set();setReady(false);setAuthorized(false);setBusy(allowed);setError(null);setSelected(null);setFileName('');setStage(null);setMapping(null);setPlan(null);setReceipt(null);setCheckpoint(null);setPending(null);setUnknown(false);setConfirm(false);setCancelAck(false);setCancelled(false);if(fileRef.current)fileRef.current.value='';
  if(!allowed){lock.current=false;return()=>{scope.live=false;};}
  (async()=>{try{
   const intent=await inventoryImportJournal('read',context);if(!current())return;setReady(true);setAuthorized(true);setCheckpoint(intent);
   if(intent){setPending(intent);const result=await inventoryImportStatus(api,intent,context);if(!current())return;await accept(result,intent);}
  }catch(e){failed(e);}finally{settled();}})();
  return()=>{scope.live=false;};
 },[scope]);
 const stalePlan=!!plan&&!receipt&&plan.systemhausRevision!==revision;
 useLayoutEffect(()=>{if(stalePlan)setConfirm(false);},[stalePlan,plan,revision]);
 useEffect(()=>{if(!pending)return;const warn=e=>{e.preventDefault();e.returnValue='';};window.addEventListener('beforeunload',warn);return()=>window.removeEventListener('beforeunload',warn);},[pending]);
 async function selectFile(e){
  if(lock.current||checkpoint||pending||blocked||!current())return;const file=e.target.files?.[0];setSelected(null);setFileName(file?.name||'');setError(null);setReceipt(null);setCancelled(false);if(!file)return;
  lock.current=true;setBusy(true);try{const input=await readInventoryDataFile(file,INVENTORY_ARCHIVE_MAX_BYTES);if(current())setSelected(input);}catch(e){failed(e);}finally{settled();}
 }
 async function run(step){
  if(lock.current||!current()||!authorized||!ready||pending||blocked||!Number.isSafeInteger(revision)||step==='stage'&&!selected||step==='preview'&&(!stage||!validateInventoryImportMapping(stage,mapping))||step==='commit'&&(!plan||!confirm||plan.systemhausRevision!==revisionRef.current))return;
  lock.current=true;setBusy(true);setError(null);setUnknown(false);setCancelled(false);
  try{
   let source=step==='stage'?selected:step==='preview'?stage:plan,input=step==='stage'?selected:undefined;const rev=step==='commit'?plan.systemhausRevision:revision;
   if(step==='preview'){const proposal=await prepareInventoryImportMapping(mapping);if(!current())throw new ApiError(409,'actor_changed');source={...stage,mappingSha256:proposal.mappingSha256};input={stage,mapping:proposal.mapping};}
   const intent=prepareInventoryImportIntent(session,step,rev,origin,source),previous=checkpoint;
   const result=await executeInventoryImport(api,intent,context,input,{
    current,write:()=>inventoryImportJournal('write',context,intent,previous),pending:value=>{setCheckpoint(value);setPending(value);}
   });if(current())await accept(result,intent);
  }catch(e){failed(e);}finally{settled();}
 }
 async function check(){if(lock.current||!pending||!current())return;lock.current=true;setBusy(true);setError(null);try{const value=await inventoryImportStatus(api,pending,context);if(current())await accept(value,pending);}catch(e){failed(e);}finally{settled();}}
 async function cancel(){if(lock.current||!pending||!cancelAck||!current())return;lock.current=true;setBusy(true);setError(null);try{const value=await cancelInventoryImport(api,pending,context);if(current())await accept(value,pending);}catch(e){failed(e);}finally{settled();}}
 async function reset(){if(lock.current||pending||!checkpoint||checkpoint.step==='commit'||!current())return;lock.current=true;setBusy(true);setError(null);try{await inventoryImportJournal('remove',context,checkpoint);if(current()){setCheckpoint(null);setStage(null);setMapping(null);setPlan(null);setConfirm(false);}}catch(e){failed(e);}finally{settled();}}
 async function download(){
  const info=stage||plan||receipt;if(lock.current||!info||!current()||!authorized)return;lock.current=true;setBusy(true);setError(null);
  try{const source=stage||await readInventoryImportStage(api,context,info.stageId,info.originalSha256);if(!current())return;const file=await downloadInventoryImportOriginal(api,context,source);if(!current())return;const url=URL.createObjectURL(file.blob),anchor=document.createElement('a');anchor.href=url;anchor.download=file.filename;anchor.click();setTimeout(()=>URL.revokeObjectURL(url),1000);}catch(e){failed(e);}finally{settled();}
 }
 async function edit(){if(lock.current||pending||!plan||!current())return;lock.current=true;setBusy(true);setError(null);try{const source=stage||await readInventoryImportStage(api,context,plan.stageId,plan.originalSha256);if(current()){setStage(source);setMapping(suggestInventoryImportMapping(source));setPlan(null);setConfirm(false);}}catch(e){failed(e);}finally{settled();}}
 function changeCustomer(index,value){setMapping(old=>({...old,customers:old.customers.map((c,n)=>n===index?{...c,name:value}:c)}));}
 function changeAssignment(index,field,value){setMapping(old=>({...old,assignments:old.assignments.map((a,n)=>n===index?{...a,[field]:value}:a)}));}
 if(!allowed)return null;
 const visible=authorized&&current(),disabled=!ready||!visible||busy||!!pending||blocked;
 const message=error&&(error.status===401||['actor_changed','authentication_changed'].includes(error.code)?w.expired:error.status===403?w.denied:[409,412].includes(error.status)?w.conflict:error.code==='inventory_import_storage'?w.storage:error.code==='import_mapping_too_large'?w.mappingTooLarge:['response_invalid','inventory_import_integrity'].includes(error.code)?w.integrity:w.error);
 return <details data-admin-inventory-import className="rc-admin-section"><summary>{w.title}</summary><section aria-label={w.title} aria-busy={busy}>
  <p>{w.help}</p><p className="ir-warning">{w.additive}</p><p>{(inventoryImportInspectionWords[lang]||inventoryImportInspectionWords.en).metadataSummary}</p>
  {busy&&<p role="status"><progress aria-label={w.working}/> {w.working}</p>}{message&&<p role="alert" className="rc-error" data-import-error>{message}</p>}{blocked&&!pending&&<p role="status">{w.blocked}</p>}
  {pending&&<div className="ir-warning" data-import-pending><p>{w.pending}</p><p>{w.request}: <strong>{pending.requestId}</strong></p><button type="button" data-import-check onClick={check} disabled={busy||!current()}>{w.check}</button>{unknown&&<p role="status" data-import-unknown>{w.unknown}</p>}{<><p>{w.cancelHelp}</p><label><input name="importCancelConfirm" type="checkbox" checked={cancelAck} onChange={e=>setCancelAck(e.target.checked)} disabled={busy||!current()}/>{w.cancelConfirm}</label><button type="button" data-import-cancel disabled={busy||!cancelAck||!current()} onClick={cancel}>{w.cancel}</button></>}</div>}
  {cancelled&&visible&&<p role="status" data-import-cancelled>{w.cancelled}</p>}
  {!checkpoint&&!pending&&<div className="rc-form"><label>{w.file}<input ref={fileRef} name="inventoryImportFile" type="file" accept=".json,application/json" disabled={disabled} onChange={selectFile}/></label>{fileName&&<p>{fileName}</p>}{selected&&visible&&<p>{w.bytes}: {selected.byteLength} · {w.hash}: {selected.archiveSha256}</p>}<button type="button" data-import-stage onClick={()=>run('stage')} disabled={disabled||!selected||!revision}>{w.stage}</button></div>}
  {stage&&visible&&<article data-import-stage-result className="rc-detail"><p role="status">{w.staged}</p><p>{w.format}: <strong data-import-format>{stage.format}</strong></p>{stage.format==='rc9-project-0.8'&&<p className="ir-warning">{w.ambiguous}</p>}<p>{w.hash}: {stage.originalSha256}</p><p>{w.bytes}: {stage.byteLength}</p>{stage.blockingCodes.length>0&&<><p>{w.unsupported}</p><details data-import-diagnostics><summary>{w.blockedCodes}</summary><ul>{stage.blockingCodes.map(code=><li key={code}>{code}</li>)}</ul></details></>}</article>}
  {stage&&visible&&stage.sources.some(source=>source.findings?.length)&&<details data-import-source-diagnostics><summary>{w.blockedCodes}</summary>{stage.sources.filter(source=>source.findings?.length).map(source=><article key={source.sourceKey}><p>{w.source}: {displayMetadata(source.name)} · {source.sourceKey}</p><table><thead><tr><th scope="col">{w.kind}</th><th scope="col">{labels.ports}</th><th scope="col">{labels.connections}</th></tr></thead><tbody>{source.findings.map((finding,index)=><tr key={index}><td>{finding.code}</td><td>{displayMetadata(finding.portId)}</td><td>{finding.connectionIds.map(displayMetadata).join(', ')}</td></tr>)}</tbody></table></article>)}</details>}
  {stage&&mapping&&!plan&&visible&&stage.blockingCodes.length===0&&stage.format!=='unsupported'&&<div data-import-mapping>
   <p>{inventoryImportIsRc9(stage.format)?w.suggestions:w.native}</p><h4>{w.groups}</h4>
   {mapping.customers.map((customer,index)=><div className="rc-form" key={customer.key} data-import-group={customer.key}><label>{w.customer}<input name={'importCustomer-'+customer.key} value={customer.name} maxLength={200} disabled={disabled} onChange={e=>changeCustomer(index,e.target.value)}/></label><p>{w.groupKey}: {customer.key}</p><DocumentSourceSelect sources={stage.documentSources} lang={lang} value={customer.documentSource} disabled={disabled} onChange={value=>setMapping(old=>({...old,customers:old.customers.map((c,i)=>i===index?{...c,documentSource:value}:c)}))}/>{!mapping.assignments.some(a=>a.customerKey===customer.key)&&<button type="button" disabled={disabled} onClick={()=>setMapping(old=>({...old,customers:old.customers.filter(c=>c.key!==customer.key)}))}>{w.remove}</button>}</div>)}
   <button type="button" data-import-add-customer disabled={disabled||!inventoryImportIsRc9(stage.format)||mapping.customers.length>=500} onClick={()=>setMapping(old=>({...old,customers:[...old.customers,{key:'group-'+crypto.randomUUID(),name:''}]}))}>{w.add}</button>
   <details data-import-assignments open><summary>{w.assignments}</summary>{mapping.assignments.map((assignment,index)=>{const source=stage.sources[index];return <article className="rc-detail" key={assignment.sourceKey} data-import-assignment={assignment.sourceKey}><p>{w.source}: {displayMetadata(source.name)} · {displayMetadata(source.customerName)} · {source.sourceKey}</p><div className="rc-form"><label>{w.customer}<select name={'importDestination-'+assignment.sourceKey} value={assignment.customerKey} onChange={e=>changeAssignment(index,'customerKey',e.target.value)} disabled={disabled||!inventoryImportIsRc9(stage.format)}>{mapping.customers.map(customer=><option key={customer.key} value={customer.key}>{customer.name||w.customer} · {customer.key}</option>)}</select></label>{inventoryImportIsRc9(stage.format)&&['site','building','room','rackName'].map(field=><label key={field}>{w[field]}<input name={'import-'+field+'-'+assignment.sourceKey} maxLength={200} value={assignment[field]} disabled={disabled} onChange={e=>changeAssignment(index,field,e.target.value)}/></label>)}</div></article>;})}</details>
   {!validateInventoryImportMapping(stage,mapping)&&<p role="status">{w.mappingInvalid}</p>}<button type="button" data-import-preview disabled={disabled||!validateInventoryImportMapping(stage,mapping)||!revision} onClick={()=>run('preview')}>{w.preview}</button>
  </div>}
  {plan&&visible&&<article className="rc-detail" data-import-plan><h4>{w.plan}</h4><dl className="rc-session"><dt>{w.request}</dt><dd>{plan.planId}</dd><dt>{w.hash}</dt><dd>{plan.originalSha256}</dd><dt>{w.planHash}</dt><dd>{plan.planSha256}</dd><dt>{w.revision}</dt><dd>{plan.systemhausRevision}</dd></dl><ImportCustomers customers={plan.customers} w={w} lang={lang}/><ImportCounts counts={plan.counts} w={w} labels={labels}/><details data-import-identities><summary>{w.identity}</summary>{plan.identityMap.map((item,index)=><dl className="rc-session" key={index}><dt>{w.kind}</dt><dd>{item.kind}</dd><dt>{w.source}</dt><dd>{item.sourceKey}</dd><dt>{w.sourceId}</dt><dd>{displayMetadata(item.sourceId)}</dd><dt>{w.newId}</dt><dd>{item.targetId}</dd></dl>)}</details>{stalePlan&&<p role="alert" className="ir-warning" data-import-revision-changed>{(inventoryImportInspectionWords[lang]||inventoryImportInspectionWords.en).revisionChanged}</p>}<div className="rc-form"><label><input type="checkbox" name="inventoryImportConfirm" checked={confirm&&!stalePlan} disabled={disabled||stalePlan} onChange={e=>{if(plan.systemhausRevision===revisionRef.current)setConfirm(e.target.checked);}}/>{w.confirm}</label><button type="button" data-import-commit disabled={disabled||!confirm||stalePlan} onClick={()=>run('commit')}>{w.commit}</button><button type="button" data-import-edit disabled={disabled} onClick={edit}>{w.edit}</button></div></article>}
  {receipt&&visible&&<article className="rc-detail" data-import-receipt><h4>{w.receipt}</h4><p role="status">{w.committed}</p><p>{w.request}: {receipt.requestId}</p><p>{w.operation}: {receipt.operationId}</p><p>{w.revision}: {receipt.systemhausRevision}</p><p>{w.hash}: {receipt.originalSha256}</p><p>{w.planHash}: {receipt.planSha256}</p><ImportCustomers customers={receipt.customers} w={w} lang={lang}/><ImportCounts counts={receipt.counts} w={w} labels={labels}/></article>}
  {(stage||plan||receipt)&&visible&&<button type="button" data-import-original onClick={download} disabled={busy}>{w.original}</button>}
  {(stage||plan||receipt)&&visible&&<AdminInventoryImportInspection api={api} context={context} source={stage||plan||receipt} securityKey={securityKey} current={current} lang={lang} blocked={busy||blocked} onAuthorityError={failed}/>}
  {checkpoint&&!pending&&checkpoint.step!=='commit'&&visible&&<button type="button" data-import-reset onClick={reset} disabled={busy}>{w.reset}</button>}
 </section></details>;
}
