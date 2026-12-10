import {DocumentTransferEffect} from './InventoryDocumentTransfer.jsx';
import {ApiError} from './api.ts';
import {inventoryDataWords} from './admin-inventory-data-words.ts';
import {inventoryDataCountKeys,INVENTORY_ARCHIVE_MAX_BYTES,readInventoryData,readInventoryDataFile} from './admin-inventory-data.ts';
import {downloadToolBlob} from './inventory-tools-journal.ts';
import {inventoryGlobalRestoreWords} from './admin-inventory-global-restore-words.ts';
import {INVENTORY_GLOBAL_RESTORE_CONFIRMATION,inventoryGlobalRestoreAllowed,prepareInventoryGlobalRestoreIntent,confirmedInventoryGlobalRestore,inventoryGlobalRestoreJournal,executeInventoryGlobalRestoreIntent,inventoryGlobalRestoreStatus,cancelInventoryGlobalRestore,verifyInventoryGlobalRestoreRescue} from './admin-inventory-global-restore.ts';

const {useState,useRef,useEffect,useLayoutEffect}=React;
function GlobalRestoreCounts({counts,labels,title}){
 return <details data-global-restore-counts><summary>{title}</summary><dl className="rc-session">{inventoryDataCountKeys.map(k=><React.Fragment key={k}><dt>{labels[k]}</dt><dd data-global-restore-count={k}>{counts[k]}</dd></React.Fragment>)}</dl></details>;
}
export function AdminInventoryGlobalRestore({api,session,lang,blocked=false,onBlockedChange,onInventoryChanged}){
 const w=inventoryGlobalRestoreWords[lang]||inventoryGlobalRestoreWords.en,labels=(inventoryDataWords[lang]||inventoryDataWords.en).labels;
 const allowed=inventoryGlobalRestoreAllowed(session),context={origin:window.location.origin,houseId:session.user.houseId,actorId:session.user.id};
 const key=JSON.stringify([context,api.csrf,session.csrf,session.permissions,allowed]),scopeRef=useRef(null),lock=useRef(false),fileInput=useRef(null),latest=useRef(null),blockCallback=useRef(onBlockedChange);
 blockCallback.current=onBlockedChange;latest.current={blocked,onInventoryChanged};
 if(!scopeRef.current||scopeRef.current.api!==api||scopeRef.current.key!==key)scopeRef.current={api,key,csrf:api.csrf,live:false,invalid:false,receipt:null,plan:null,notified:new Set()};
 const scope=scopeRef.current,current=()=>scopeRef.current===scope&&scope.live&&!scope.invalid&&allowed&&api.actorId===context.actorId&&api.csrf===scope.csrf;
 const [expanded,setExpanded]=useState(false),[ready,setReady]=useState(false),[busy,setBusy]=useState(false),[error,setError]=useState(null),[snapshot,setSnapshot]=useState(null),[selected,setSelected]=useState(null),[fileName,setFileName]=useState(''),[pending,setPending]=useState(null),[plan,setPlan]=useState(null),[rescued,setRescued]=useState(null),[confirmed,setConfirmed]=useState(false),[literal,setLiteral]=useState(''),[receipt,setReceipt]=useState(null),[cancelled,setCancelled]=useState(false),[unknown,setUnknown]=useState(false),[cancelAck,setCancelAck]=useState(false),[stale,setStale]=useState(false),[page,setPage]=useState(0);
 const ownBlock=allowed&&(!ready||busy||!!pending||!!plan);
 useLayoutEffect(()=>{blockCallback.current?.(ownBlock);},[ownBlock,onBlockedChange]);
 useLayoutEffect(()=>()=>{blockCallback.current?.(false);},[]);
 function resetConfirmations(){setRescued(null);setConfirmed(false);setLiteral('');setCancelAck(false);}
 function clearFile(){setSelected(null);setFileName('');if(fileInput.current)fileInput.current.value='';}
 function fail(e){
  if(scopeRef.current!==scope||!scope.live)return;setError(e);
  if(e.status===412){setStale(true);resetConfirmations();}
  if(e.code==='inventory_global_restore_storage')setReady(false);
  if(e.status===401||e.status===403||['actor_changed','authentication_changed'].includes(e.code)){scope.invalid=true;setPlan(null);setSnapshot(null);clearFile();resetConfirmations();lock.current=false;setBusy(false);}
 }
 function done(){if(current()){lock.current=false;setBusy(false);}}
 async function load(){const value=await readInventoryData(api,context);if(current()){setSnapshot(value);if(scope.plan&&value.systemhausRevision!==scope.plan.systemhausRevision){setStale(true);resetConfirmations();}}}
 async function accept(value,ref){
  if(!current())return;if(!value){setUnknown(true);return;}
  if(value.state==='cancelled'){
   if(value.requestId!==ref.requestId||value.operation!==null||scope.receipt||receipt)throw new ApiError(200,'response_invalid',true);
   setUnknown(false);setCancelled(true);scope.plan=null;setPlan(null);resetConfirmations();clearFile();
   await inventoryGlobalRestoreJournal('remove',context,ref);if(current())setPending(null);return;
  }
  const result=confirmedInventoryGlobalRestore(value,ref);setUnknown(false);setCancelled(false);setCancelAck(false);
  if(result.kind==='inventoryGlobalRestorePlan'){
   scope.plan=result;setPlan(result);setPending(ref);setReceipt(null);setStale(false);setPage(0);resetConfirmations();clearFile();return;
  }
  if(plan&&plan.planId===result.planId&&(result.customers.length!==plan.impact.length||result.customers.some((c,i)=>c.customerId!==plan.impact[i].customerId||c.revision!==plan.impact[i].revisionAfter||c.disposition!==plan.impact[i].disposition)))throw new ApiError(200,'response_invalid',true);
  // The committed receipt is remembered before local cleanup. Storage failure
  // cannot turn a confirmed restoration into a claimed cancellation.
  scope.receipt=result;setReceipt(result);scope.plan=null;setPlan(null);resetConfirmations();clearFile();
  if(!scope.notified.has(result.operationId)&&latest.current.onInventoryChanged){
   if(!current())return;await latest.current.onInventoryChanged(result);if(!current())return;scope.notified.add(result.operationId);
  }
  await inventoryGlobalRestoreJournal('remove',context,ref);if(current())setPending(null);
 }
 useLayoutEffect(()=>{
  scope.live=true;lock.current=allowed;setReady(false);setBusy(allowed);setError(null);setSnapshot(null);setPending(null);setPlan(null);setReceipt(null);setUnknown(false);setCancelled(false);setStale(false);clearFile();resetConfirmations();
  if(allowed)(async()=>{
   try{
    const ref=await inventoryGlobalRestoreJournal('read',context);if(!current())return;setPending(ref);setReady(true);
    if(ref){setExpanded(true);const result=await inventoryGlobalRestoreStatus(api,ref,context);if(!current())return;await accept(result,ref);if(!current())return;}
    await load();
   }catch(e){fail(e);}finally{done();}
  })();
  return()=>{scope.live=false;};
 },[scope]);
 useEffect(()=>{
  if(!pending&&!plan)return;const warn=e=>{e.preventDefault();e.returnValue='';};window.addEventListener('beforeunload',warn);return()=>window.removeEventListener('beforeunload',warn);
 },[pending,plan]);
 async function choose(e){
  if(lock.current||pending||plan||latest.current.blocked||!current())return;
  // FileList is live: retain the File before clearFile resets the DOM control.
  const file=e.target.files?.[0];clearFile();resetConfirmations();setError(null);setReceipt(null);setCancelled(false);setStale(false);if(!file)return;
  lock.current=true;setBusy(true);try{const input=await readInventoryDataFile(file,INVENTORY_ARCHIVE_MAX_BYTES);if(current()){setSelected(input);setFileName(file.name);}}catch(err){fail(err);if(current())clearFile();}finally{done();}
 }
 async function run(step){
  if(lock.current||!current()||!ready||latest.current.blocked)return;
  if(pending&&!(step==='commit'&&pending.step==='preview'&&plan&&pending.requestId===plan.planId&&!unknown))return;
  lock.current=true;setBusy(true);setError(null);
  try{
   let ref,input=null,expected;
   if(step==='preview'){
    if(plan||!selected||!snapshot)throw new ApiError(422,'request_invalid');
    ref=prepareInventoryGlobalRestoreIntent(session,'preview',snapshot.systemhausRevision,context.origin,selected);input=selected;
   }else if(step==='commit'){
    if(!plan||stale||unknown||!pending||pending.step!=='preview'||!confirmed||literal!==INVENTORY_GLOBAL_RESTORE_CONFIRMATION||rescued?.planId!==plan.planId||rescued?.planSha256!==plan.planSha256||rescued?.sha256!==plan.rescue.sha256)throw new ApiError(422,'confirmation_required');
    ref=prepareInventoryGlobalRestoreIntent(session,'commit',plan.systemhausRevision,context.origin,{archiveSha256:plan.archiveSha256,planId:plan.planId,planSha256:plan.planSha256,rescueSha256:plan.rescue.sha256});expected=pending;
   }else throw new ApiError(422,'request_invalid');
   setReceipt(null);setCancelled(false);setUnknown(false);scope.receipt=null;
   const result=await executeInventoryGlobalRestoreIntent(api,ref,context,input,{current:()=>current()&&!latest.current.blocked,write:()=>inventoryGlobalRestoreJournal('write',context,ref,expected),pending:value=>{setPending(value);setUnknown(true);resetConfirmations();}});
   if(!current())return;await accept(result,ref);if(current()&&result.kind==='inventoryGlobalRestore')await load();
  }catch(e){fail(e);}finally{done();}
 }
 async function query(cancel=false){
  if(lock.current||!pending||!current()||cancel&&!cancelAck)return;lock.current=true;setBusy(true);setError(null);
  try{const ref=pending,result=cancel?await cancelInventoryGlobalRestore(api,ref,context):await inventoryGlobalRestoreStatus(api,ref,context);if(current()){await accept(result,ref);if(current()&&result&&result.kind!=='inventoryGlobalRestorePlan')await load();}}catch(e){fail(e);}finally{done();}
 }
 async function rescue(){
  if(lock.current||!plan||!pending||pending.step!=='preview'||unknown||stale||latest.current.blocked||!current())return;lock.current=true;setBusy(true);setError(null);resetConfirmations();
  try{const verified=await verifyInventoryGlobalRestoreRescue(api,context,plan);if(!current()||latest.current.blocked)return;downloadToolBlob(verified.blob,verified.filename);if(current())setRescued(verified);}catch(e){fail(e);}finally{done();}
 }
 async function closePlan(){
  if(lock.current||!current()||!plan||!pending||pending.step!=='preview'||unknown)return;lock.current=true;setBusy(true);setError(null);
  try{await inventoryGlobalRestoreJournal('remove',context,pending);if(!current())return;scope.plan=null;setPlan(null);setPending(null);setStale(false);resetConfirmations();clearFile();await load();}catch(e){fail(e);}finally{done();}
 }
 async function refresh(){
  if(lock.current||!current())return;lock.current=true;setBusy(true);setError(null);
  try{const ref=await inventoryGlobalRestoreJournal('read',context);if(!current())return;setReady(true);setPending(ref);if(ref){setExpanded(true);await accept(await inventoryGlobalRestoreStatus(api,ref,context),ref);}if(current())await load();}catch(e){fail(e);}finally{done();}
 }
 if(!allowed)return null;
 const visible=current(),disabled=busy||blocked||!ready||!visible,verified=rescued?.planId===plan?.planId&&rescued?.planSha256===plan?.planSha256&&rescued?.sha256===plan?.rescue.sha256;
 const code=typeof error?.code==='string'?error.code:'',message=error&&(error.status===401||['actor_changed','authentication_changed'].includes(code)?w.expired:error.status===403?w.forbidden:error.status===412?w.conflict:code==='inventory_global_restore_storage'?w.storage:['response_invalid','inventory_archive_integrity','inventory_archive_changed'].includes(code)?w.integrity:code.includes('archive')?w.archive:w.error);
 return <details data-p05-global-restore className="rc-admin-section rc-group-creation" open={expanded} onToggle={e=>setExpanded(e.currentTarget.open)}><summary>{w.title}</summary>{expanded&&<section aria-label={w.title} aria-busy={busy}>
  <p>{w.help}</p><p className="ir-warning">{w.scope}</p><p>{w.security}</p><p>{w.replaceHelp}</p>
  {busy&&<p role="status">{w.working}</p>}{message&&<p role="alert" data-global-restore-error>{message}</p>}{blocked&&<p role="status">{w.blocked}</p>}
  <button type="button" data-p05-action="global.refresh" disabled={busy||!visible} onClick={refresh}>{w.refresh}</button>
  {snapshot&&visible&&<p>{w.revision}: <strong data-global-restore-revision>{snapshot.systemhausRevision}</strong></p>}
  {visible&&!pending&&!plan&&<div className="rc-form"><label>{w.file}<input ref={fileInput} type="file" name="globalRestoreFile" accept=".json,application/json" disabled={disabled||!snapshot} onChange={choose}/></label>{fileName&&<p>{fileName}</p>}{selected&&<p>{w.selected} · {w.bytes}: {selected.byteLength} · {w.hash}: {selected.archiveSha256}</p>}<button type="button" data-p05-action="global.preview" disabled={disabled||!selected||!snapshot} onClick={()=>run('preview')}>{w.preview}</button></div>}
  {pending&&visible&&(!plan||pending.step==='commit'||unknown)&&<div className="ir-warning" data-global-restore-pending><p>{w.pending}</p><p>{w.request}: {pending.requestId}</p>{unknown&&<p role="status" data-global-restore-unknown>{w.unknown}</p>}<button type="button" data-p05-action="global.query" disabled={busy} onClick={()=>query()}>{w.query}</button><p>{w.cancelHelp}</p><label><input type="checkbox" name="globalRestoreCancelConfirm" checked={cancelAck} disabled={busy||!!receipt} onChange={e=>setCancelAck(e.target.checked)}/>{w.cancelAck}</label><button type="button" data-p05-action="global.cancel" disabled={busy||!cancelAck||!!receipt} onClick={()=>query(true)}>{w.cancel}</button></div>}
  {plan&&visible&&<article className="rc-detail" data-global-restore-plan><h3>{w.plan}</h3><dl className="rc-session"><dt>{w.request}</dt><dd>{plan.planId}</dd><dt>{w.operation}</dt><dd>{plan.operationId}</dd><dt>{w.revision}</dt><dd>{plan.systemhausRevision}</dd><dt>{w.hash}</dt><dd>{plan.planSha256}</dd></dl>
   {[['currentCounts',w.current],['incomingCounts',w.incoming],['resultCounts',w.result]].map(([k,title])=><GlobalRestoreCounts key={k} counts={plan[k]} labels={labels} title={title}/>)}
   <details data-global-restore-impact><summary>{w.impact} ({plan.impact.length})</summary>{plan.impact.length===0&&<p>{w.emptyList}</p>}{plan.impact.slice(page*20,page*20+20).map(c=><article key={c.customerId} className="rc-detail" data-global-restore-customer={c.customerId} data-global-restore-disposition={c.disposition}><h4>{w[c.disposition]}</h4><dl className="rc-session"><dt>{w.customer}</dt><dd>{c.customerId}</dd><dt>{w.before}</dt><dd>{c.nameBefore??'—'}</dd><dt>{w.after}</dt><dd>{c.nameAfter}</dd><dt>{w.revisions}</dt><dd>{c.revisionBefore??'—'} → {c.revisionAfter}</dd></dl>{c.writesDocumentProfile&&<DocumentTransferEffect writes lang={lang}/>}<GlobalRestoreCounts counts={c.beforeCounts} labels={labels} title={w.current}/><GlobalRestoreCounts counts={c.incomingCounts} labels={labels} title={w.incoming}/></article>)}<button type="button" disabled={page===0} onClick={()=>setPage(n=>n-1)}>{w.previous}</button><span> {w.page} {page+1} / {Math.max(1,Math.ceil(plan.impact.length/20))} </span><button type="button" disabled={(page+1)*20>=plan.impact.length} onClick={()=>setPage(n=>n+1)}>{w.next}</button></details>
   <p>{w.rescueHelp}</p><p>{w.hash}: {plan.rescue.sha256} · {w.bytes}: {plan.rescue.byteLength}</p><button type="button" data-p05-action="global.rescue" disabled={disabled||unknown||stale||pending?.step!=='preview'} onClick={rescue}>{w.rescue}</button>{verified&&<p role="status" data-global-restore-rescued>{w.rescueVerified}</p>}
   {stale&&<p role="alert">{w.conflict}</p>}<div className="rc-form"><label><input name="globalRestoreConfirm" type="checkbox" checked={confirmed} disabled={disabled||unknown||stale||!verified||pending?.step!=='preview'} onChange={e=>setConfirmed(e.target.checked)}/>{w.confirm}</label><label>{w.literal}: <strong>{INVENTORY_GLOBAL_RESTORE_CONFIRMATION}</strong><input name="globalRestoreLiteral" autoComplete="off" value={literal} disabled={disabled||unknown||stale||!verified||pending?.step!=='preview'} onChange={e=>setLiteral(e.target.value)}/></label><button type="button" data-p05-action="global.commit" disabled={disabled||unknown||stale||!verified||!confirmed||literal!==INVENTORY_GLOBAL_RESTORE_CONFIRMATION||pending?.step!=='preview'} onClick={()=>run('commit')}>{w.commit}</button></div>
   <p>{w.closeHelp}</p><button type="button" data-p05-action="global.close" disabled={busy||unknown||pending?.step!=='preview'} onClick={closePlan}>{w.close}</button>
  </article>}
  {receipt&&visible&&<article className="rc-detail" data-global-restore-receipt><h3>{w.receipt}</h3><p role="status">{w.confirmed}</p><dl className="rc-session"><dt>{w.request}</dt><dd>{receipt.requestId}</dd><dt>{w.operation}</dt><dd>{receipt.operationId}</dd><dt>{w.revision}</dt><dd>{receipt.systemhausRevision}</dd></dl><GlobalRestoreCounts counts={receipt.counts} labels={labels} title={w.result}/></article>}
  {cancelled&&visible&&<p role="status" data-global-restore-cancelled>{w.cancelled}</p>}
 </section>}</details>;
}
