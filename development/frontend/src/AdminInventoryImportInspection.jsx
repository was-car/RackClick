import {ApiError} from './api.ts';
import {downloadInventoryImportOriginal,readInventoryImportStage} from './admin-inventory-import.ts';
import {readInventoryImportInspection,decodeInventoryImportOriginal,inventoryImportOriginalPage} from './admin-inventory-import-inspection.ts';
import {inventoryImportInspectionWords} from './admin-inventory-import-inspection-words.ts';

const {useState,useRef,useLayoutEffect}=React;
function Metadata({value,w}){let shown='',count=0,truncated=false;for(const scalar of value){if(count++===160){truncated=true;break;}shown+=scalar;}return <>{shown}{truncated&&<em> … {w.truncated}</em>}</>;}
function Reference({item,w,onFilter}){return <div data-import-inspection-reference={item.referenceKey}><p>{w.reference}: {item.referenceKey}</p><pre>{item.rawReference}</pre>{item.referenceTruncated&&<p className="ir-warning">{w.truncated}</p>}<p>{w.owners}: {item.owners} · {w.uses}: {item.uses}</p><button type="button" data-import-reference-owners onClick={()=>onFilter('records',item.referenceKey)}>{w.showOwners}</button><button type="button" data-import-reference-uses onClick={()=>onFilter('connections',item.referenceKey)}>{w.showUses}</button></div>;}
function Record({item,w,onFilter}){return <article className="rc-detail" data-import-inspection-record={item.index}><h5>{w.occurrence}: {item.index}</h5><dl className="rc-session"><dt>{w.source}</dt><dd><Metadata value={item.sourceKey} w={w}/></dd><dt>{w.path}</dt><dd><Metadata value={item.path} w={w}/></dd><dt>{w.collection}</dt><dd><Metadata value={item.collection} w={w}/></dd><dt>{w.kind}</dt><dd>{item.valueKind}</dd></dl><details open><summary>{w.raw}</summary><pre>{item.rawJson}</pre>{item.rawTruncated&&<p className="ir-warning">{w.truncated} ({item.rawJson.length}/{item.rawLength})</p>}</details>{item.ids.length>0&&<details><summary>{w.ids}</summary>{item.ids.map((id,n)=><div key={n}><p>{w.field}: <Metadata value={id.field} w={w}/> / {id.ordinal}</p><pre>{id.rawJson}</pre>{id.rawTruncated&&<p className="ir-warning">{w.truncated} ({id.rawJson.length}/{id.rawLength})</p>}</div>)}</details>}{item.endpoints&&<details open><summary>{w.endpoints}</summary>{item.endpoints.map((endpoint,n)=><div key={n}><p>{w.field}: {endpoint.field} / {endpoint.ordinal}</p><Reference item={endpoint} w={w} onFilter={onFilter}/></div>)}</details>}</article>;}

export function AdminInventoryImportInspection({api,context,source,securityKey,current,lang,blocked=false,onAuthorityError}){
 const w=inventoryImportInspectionWords[lang]||inventoryImportInspectionWords.en;
 const scopeRef=useRef(null),authorityRef=useRef(current),blockedRef=useRef(blocked);authorityRef.current=current;blockedRef.current=blocked;
 const sourceKey=source.stageId+':'+source.originalSha256;
 if(!scopeRef.current||scopeRef.current.api!==api||scopeRef.current.securityKey!==securityKey||scopeRef.current.sourceKey!==sourceKey)scopeRef.current={api,securityKey,sourceKey,live:false,invalid:false,loading:false,controller:null,stage:null};
 const scope=scopeRef.current;
 const [mounted,setMounted]=useState(null),[page,setPage]=useState(null),[raw,setRaw]=useState(null),[rawOffset,setRawOffset]=useState(0),[offsetInput,setOffsetInput]=useState('0'),[rawOffsetInput,setRawOffsetInput]=useState('0');
 const [reference,setReference]=useState(''),[busy,setBusy]=useState(false),[error,setError]=useState(null);
 const active=()=>scopeRef.current===scope&&scope.live&&!scope.invalid&&authorityRef.current();
 useLayoutEffect(()=>{
  scope.live=true;setMounted(scope);setPage(null);setRaw(null);setRawOffset(0);setReference('');setOffsetInput('0');setRawOffsetInput('0');setBusy(false);setError(null);
  return()=>{scope.live=false;scope.controller?.abort();scope.stage=null;};
 },[scope]);
 function fail(e){
  if(scopeRef.current!==scope||!scope.live)return;
  if(e.code==='inventory_import_inspection_cancelled')return;
  if(!active()||e.status===401||e.status===403||['actor_changed','authentication_changed'].includes(e.code)){
   scope.invalid=true;scope.controller?.abort();scope.stage=null;setPage(null);setRaw(null);setReference('');setRawOffset(0);setRawOffsetInput('0');setOffsetInput('0');setBusy(false);onAuthorityError?.(e);return;
  }
  setError(e);
 }
 function scopedApi(signal){
  // Keep P01 verification and live actor/CSRF checks; add cancellation without
  // copying authority values into a frozen replacement client.
  const client=Object.create(api);client.fetcher=(url,init)=>api.fetcher.call(globalThis,url,{...init,signal});return client;
 }
 async function resolveStage(signal){
  if(!scope.stage){const info=source.byteLength?source:await readInventoryImportStage(scopedApi(signal),context,source.stageId,source.originalSha256);if(!active())throw new ApiError(409,'actor_changed');scope.stage=info;}
  return scope.stage;
 }
 async function read(operation){
  if(scope.loading||blockedRef.current||!active())return;
  scope.loading=true;scope.controller=new AbortController();setBusy(true);setError(null);
  try{const info=await resolveStage(scope.controller.signal);if(!active())throw new ApiError(409,'actor_changed');await operation(info,scope.controller.signal);}catch(e){fail(e);}finally{scope.loading=false;scope.controller=null;if(scopeRef.current===scope&&scope.live)setBusy(false);}
 }
 async function load(view='records',offset=0,filter=''){
  await read(async(info,signal)=>{const value=await readInventoryImportInspection(api,context,info,{view,offset,limit:25,...(filter?{reference:filter}:{})},{current:active,signal});if(!active())throw new ApiError(409,'actor_changed');setPage(value);setReference(filter);setOffsetInput(String(value.offset));});
 }
 async function showOriginal(){
  await read(async(info,signal)=>{const file=await downloadInventoryImportOriginal(scopedApi(signal),context,info);if(!active())throw new ApiError(409,'actor_changed');const value=await decodeInventoryImportOriginal(file.blob);if(!active())throw new ApiError(409,'actor_changed');setRaw(value);setRawOffset(0);setRawOffsetInput('0');});
 }
 function originalOffset(offset){if(!raw||!active()||blockedRef.current||scope.loading)return;try{const p=inventoryImportOriginalPage(raw,offset);setRawOffset(p.offset);setRawOffsetInput(String(p.offset));}catch(e){fail(e);}}
 const visible=mounted===scope&&active(),disabled=busy||blocked||!visible;
 const originalPage=visible&&raw?inventoryImportOriginalPage(raw,rawOffset):null;
 const filter=(view,key)=>{if(!disabled)void load(view,0,key);};
 const message=error&&(error.code==='response_invalid'||error.code==='inventory_import_integrity'?w.integrity:w.error);
 return <details data-import-inspection><summary>{w.title}</summary>{visible&&<section aria-label={w.title} aria-busy={busy}><p>{w.help}</p>{busy&&<p role="status">{w.working}</p>}{message&&<p role="alert" className="rc-error">{message}</p>}{blocked&&<p role="status">{w.blocked}</p>}<fieldset disabled={disabled}><div className="rc-form">{['records','connections','occupations'].map(view=><button type="button" key={view} data-import-inspection-view={view} aria-pressed={page?.view===view&&!reference} onClick={()=>load(view,0,'')}>{w[view]}</button>)}<button type="button" data-import-source-text onClick={showOriginal}>{w.original}</button></div>
  {page&&<div data-import-inspection-page><p>{page.parse.validJson?w.syntaxOnly:w.invalid}</p>{page.parse.code==='import_inspection_record_limit'&&<p role="status" className="ir-warning">{w.incomplete}</p>}{!page.parse.validJson&&<p>{page.parse.code} · {w.line}: {page.parse.lineNumber} · {w.position}: {page.parse.bytePositionInLine}</p>}<p>{w.records}: {page.counts.records} · {w.connections}: {page.counts.connections} · {w.occupations}: {page.counts.occupations}</p>{reference&&<p>{w.reference}: {reference} <button type="button" data-import-reference-clear onClick={()=>load(page.view,0,'')}>{w.clear}</button></p>}<p>{w.page}: {page.offset}–{page.offset+page.items.length} / {page.total} {w.total}</p><div className="rc-form"><button type="button" data-import-inspection-previous disabled={disabled||page.offset===0} onClick={()=>load(page.view,Math.max(0,page.offset-page.limit),reference)}>{w.previous}</button><button type="button" data-import-inspection-next disabled={disabled||page.nextOffset===null} onClick={()=>load(page.view,page.nextOffset,reference)}>{w.next}</button><label>{w.offset}<input name="importInspectionOffset" inputMode="numeric" value={offsetInput} onChange={e=>setOffsetInput(e.target.value)}/></label><button type="button" data-import-inspection-go disabled={!/^\d+$/.test(offsetInput)||!Number.isSafeInteger(Number(offsetInput))} onClick={()=>load(page.view,Number(offsetInput),reference)}>{w.go}</button></div>{page.items.length===0&&<p>{w.empty}</p>}{page.items.map(item=>page.view==='occupations'?<article className="rc-detail" key={item.referenceKey}><p>{w.source}: <Metadata value={item.sourceKey} w={w}/></p><Reference item={item} w={w} onFilter={filter}/></article>:<Record key={item.index} item={item} w={w} onFilter={filter}/>)}</div>}
  {originalPage&&<article className="rc-detail" data-import-original-viewer><h5>{raw.mode==='text'?w.text:w.hex}</h5><p>{w.originalHelp}</p>{raw.mode==='text'&&<p data-import-original-bom>{raw.bom?w.bom:w.noBom}</p>}<p>{w.page}: {originalPage.offset}–{originalPage.endOffset} / {originalPage.total} {raw.mode==='text'?w.characters:w.bytes} · {raw.byteLength} {w.bytes}</p><div className="rc-form"><button type="button" data-import-original-previous disabled={disabled||originalPage.offset===0} onClick={()=>originalOffset(Math.max(0,originalPage.offset-(raw.mode==='text'?8192:2048)))}>{w.previous}</button><button type="button" data-import-original-next disabled={disabled||originalPage.nextOffset===null} onClick={()=>originalOffset(originalPage.nextOffset)}>{w.next}</button><label>{w.offset}<input name="importOriginalOffset" inputMode="numeric" value={rawOffsetInput} onChange={e=>setRawOffsetInput(e.target.value)}/></label><button type="button" data-import-original-go disabled={!/^\d+$/.test(rawOffsetInput)||!Number.isSafeInteger(Number(rawOffsetInput))||Number(rawOffsetInput)>originalPage.total} onClick={()=>originalOffset(Number(rawOffsetInput))}>{w.go}</button></div><pre data-import-original-text>{originalPage.content}</pre></article>}
 </fieldset></section>}</details>;
}
