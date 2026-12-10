import {InventoryRc9CsvExport} from './InventoryRc9CsvExport.jsx';
import {irPortFace} from '../generated/rc9.jsx';
import { MountedPhysicalRack } from './MountedPhysicalRack.jsx';
import {HardwareRoomFace} from './HardwareRoomFace.jsx';
import {hardwareProfile} from './hardware-mounting.ts';
import { HardwareCreationFields } from './HardwareCreationFields.jsx';
import { hardwareCreateCommand, expandMountOrder, hardwareReference } from './hardware-mounting.ts';
import { hardwareWords } from './hardware-words.ts';
import { inventoryReadWords } from './inventory-read-words.ts';
import { InventoryReadViews } from './InventoryReadViews.jsx';
import { InventoryInternalTopology } from './InventoryInternalTopology.jsx';
import { InventoryPrintExport } from './InventoryPrintExport.jsx';
import { CustomerDocumentProfile } from './CustomerDocumentProfile.jsx';
import { RackInventoryQr } from './RackInventoryQr.jsx';
import { InventoryJsonExport } from './InventoryJsonExport.jsx';
import { InventoryClientImport } from './InventoryClientImport.jsx';
import { InventoryCsvImport } from './InventoryCsvImport.jsx';
import { InventorySnapshots } from './InventorySnapshots.jsx';
import { InventoryToolsBoundary } from './InventoryToolsBoundary.jsx';
import { inventoryClientReplaceAllowed } from './inventory-client-import.ts';
import { InventoryRackJsonExport } from './InventoryRackJsonExport.jsx';
import { InventoryRackSvgExport } from './InventoryRackSvgExport.jsx';
import {RackPngExportPanel} from './RackPngExportPanel.jsx';
import { InventoryRc9ExcelExport } from './InventoryRc9ExcelExport.jsx';
import { compensationCandidate, candidateMatches } from './inventory-compensation.ts';
import { InventoryGroupCompensationScope } from './InventoryGroupCompensationScope.jsx';
import {InventoryCompensationV2} from './InventoryCompensationV2.jsx';
import { groupCompensationWords } from './inventory-group-compensation-words.ts';
import { ClientChangeNotice } from './ClientChangeNotice.jsx';
import { readClientChangeDetails } from './client-change-details.ts';
import { PoeBudgetSummary } from './PoeBudgetSummary.jsx';
import { prepareDeleteBatch } from './delete-batch.ts';
import { prepareConnectionBatch } from './connection-batch.ts';
import { ConnectionBatchFields, emptyBatchPair, batchWords } from './ConnectionBatchFields.jsx';
import { allows } from './api.ts';
import { inventoryWriteCapability } from './inventory-operation-permission.ts';
import { inventoryEntityOption } from './inventory-choice-labels.ts';
import { loadProject, prepareCommand, executeCommand, rememberCompensation } from './inventory-api.ts';
import { projectToRc9, roomPath, batchPortIds, reservedPortIds, internalCablePortIds } from './inventory-model.ts';
import { pendingJournal, pendingRecord } from './pending-journal.ts';
import { RevisionGate } from './revision-gate.ts';
import { OperationDialog, inventoryError } from './OperationDialog.jsx';
import { inventoryWords } from './inventory-words.ts';
import { inventoryLayoutWords } from './inventory-layout-words.ts';
import { InventoryCatalogFields } from './InventoryCatalogFields.jsx';
import { catalogCreateCommand } from './inventory-catalog.ts';
import { InventoryCatalogDialog } from './InventoryCatalogDialog.jsx';
import { catalogWords } from './inventory-catalog-words.ts';
import { InventorySharedTemplates } from './InventorySharedTemplates.jsx';
import { sharedTemplateWords } from './shared-template-words.ts';
import { sharedTemplateCreateCommand } from './shared-templates.ts';
import { sharedTemplateJournal } from './shared-templates-journal.ts';
import { PrivateTemplatePreview } from './InventoryPrivateTemplates.jsx';
import { InventoryPrivateTemplates } from './InventoryPrivateTemplates.jsx';
import { privateTemplateCreateCommand } from './private-templates.ts';
import { privateTemplateWords } from './private-template-words.ts';
import { configurationJournal } from './private-template-configurations-journal.ts';
import { configurationWords } from './private-template-config-words.ts';
import { IRIcon, IntegratedPhysicalRack, IntegratedInspector, IRPortShape, irPortTooltip, PT } from '../generated/rc9.jsx';
const { useState, useEffect, useRef, useMemo, useCallback } = React;
const option = (value, label) => ({ value, label });
const named = { key: 'name', required: true };
const number = (key, min = 0, max = 1000) => ({ key, type: 'number', min, max, ...(['watts','poeBudget'].includes(key) ? {step:'any'} : {}) });
const select = (key, options, extra = {}) => ({ key, type: 'select', options, ...extra });
const nullableNumber = value => value === '' || value == null ? null : Number(value);
// Capture the opener before React disables the toolbar button that opened the dialog.
function useInventoryDialogState(initial, opener) {
 const [value, setValue] = useState(initial);
 function change(next) {
  const active = document.activeElement;
  if (next && !opener.current && active && active !== document.body && !active.closest('dialog')) opener.current = active;
  setValue(next);
 }
 return [value, change];
}
export function InventoryPanel({ api, session, customer, lang, onNavigation, onRevision, onSessionRevalidated, pollSuspended = false, ptColors = {} }) {
 const w = inventoryWords[lang], [snapshot, setSnapshot] = useState(null), [loading, setLoading] = useState(true), [busy, setBusy] = useState(false), [error, setError] = useState(null), [status, setStatus] = useState('loaded');
 const [labelToolbar,setLabelToolbar]=useState(null);
 const [activeRackId, setActiveRackId] = useState(null), [face, setFace] = useState('front'), [selection, setSelection] = useState(null), [inspected, setInspected] = useState(null), [wire, setWire] = useState(null), [nextColor, setNextColor] = useState(null), [collapsed, setCollapsed] = useState(new Set()), [selectedDevices, setSelectedDevices] = useState(new Set()), [search, setSearch] = useState('');
 const dialogOpener = useRef(null);
 const [draft, setDraft] = useInventoryDialogState(null, dialogOpener), [recovery, setRecovery] = useInventoryDialogState(null, dialogOpener), [pending, setPending] = useState([]), [journalReady, setJournalReady] = useState(false), [reconnect, setReconnect] = useState(null);
 const [authorityLoss, setAuthorityLoss] = useState(null), [channelEpoch,setChannelEpoch] = useState(0);
 const authority = useRef({epoch:0,denied:false}), readAuthorityLost = authorityLoss !== null;
 const [hierarchyOpen, setHierarchyOpen] = useState(false);
 const [p05Blocked,setP05Blocked]=useState({client:false,csv:false,snapshot:false}),[p05Restore,setP05Restore]=useState(null),[p05Fault,setP05Fault]=useState(false);
 const p05ClientBlockedChange=useCallback(value=>setP05Blocked(old=>old.client===value?old:{...old,client:value}),[]);
 const p05CsvBlockedChange=useCallback(value=>setP05Blocked(old=>old.csv===value?old:{...old,csv:value}),[]);
 const p05SnapshotBlockedChange=useCallback(value=>setP05Blocked(old=>old.snapshot===value?old:{...old,snapshot:value}),[]);
 const hw = hardwareWords[lang] || hardwareWords.en;
 const layoutWords = inventoryLayoutWords[lang] || inventoryLayoutWords.en;
 function focusSection(name) { const node = document.getElementById('rc-'+name+'-'+customer.id); if (node) { node.focus(); node.scrollIntoView({block:'start'}); } }
 function showHierarchy() { setActiveRackId(null); setHierarchyOpen(true); requestAnimationFrame(()=>{const node=document.querySelector('[data-hierarchy-details]');if(node){node.querySelector('summary')?.focus();node.scrollIntoView({block:'start'});}}); }
 const [sharedTemplatesOpen,setSharedTemplatesOpen]=useInventoryDialogState(false,dialogOpener),[sharedPending,setSharedPending]=useState(null),[sharedJournalReady,setSharedJournalReady]=useState(false);
 const sharedEpoch=useRef(0);
 const [catalogOpen,setCatalogOpen]=useInventoryDialogState(false,dialogOpener),[privateTemplatesOpen,setPrivateTemplatesOpen]=useInventoryDialogState(false,dialogOpener);
 const dialogOpen = !!(draft || recovery || catalogOpen || privateTemplatesOpen || sharedTemplatesOpen);
 React.useLayoutEffect(() => {
  if (dialogOpen || !dialogOpener.current) return;
  const opener = dialogOpener.current;
  dialogOpener.current = null;
  if (document.activeElement !== document.body || document.querySelector('dialog[open]')) return;
  if (opener.isConnected && !opener.matches(':disabled')) opener.focus();
  else document.getElementById('rc-primary-' + customer.id)?.focus();
 }, [dialogOpen, customer.id]);
 const [configurationPending,setConfigurationPending]=useState(null),[configurationJournalReady,setConfigurationJournalReady]=useState(false);
 const configurationEpoch=useRef(0);
 const [undoCandidate, setUndoCandidate] = useState(null), [undoStale, setUndoStale] = useState(false);
 const [nativeCompensation,setNativeCompensation]=useState(null);
 const [observedRevision,setObservedRevision]=useState(0);
 const pendingEpoch = useRef(0), mounted = useRef(true), touchDrag = useRef(null), reads = useRef(new RevisionGate());
 const canEdit = allows(session, 'inventory.edit', customer.id), canDelete = allows(session, 'inventory.delete', customer.id), baseBlocked = busy || !journalReady || pending.length > 0 || !configurationJournalReady || !!configurationPending || !sharedJournalReady || !!sharedPending || sharedTemplatesOpen, p05AnyBlocked=p05Blocked.client||p05Blocked.csv||p05Blocked.snapshot||p05Fault, blocked=baseBlocked||p05AnyBlocked;
 const panelOrigin=useRef({api,actorId:session.user.id,customerId:customer.id}),panelContext=useRef(null),instantInFlight=useRef(false),instantIntent=useRef(null);
 panelContext.current={api,actorId:session.user.id,customerId:customer.id,canEdit,blocked,readAuthorityLost,knownRevision:Math.max(snapshot?.revision||0,customer.revision,observedRevision),invalidated:!!panelContext.current?.invalidated||api!==panelOrigin.current.api||session.user.id!==panelOrigin.current.actorId||customer.id!==panelOrigin.current.customerId};
 function panelInContext(){const context=panelContext.current,origin=panelOrigin.current;if(api.actorId&&api.actorId!==origin.actorId)context.invalidated=true;return mounted.current&&!context.invalidated&&context.api===api&&context.actorId===origin.actorId&&context.customerId===origin.customerId&&api.actorId===origin.actorId;}
 function requirePanelWrite(revision,uncertain=false){if(!panelInContext())return false;const context=panelContext.current;if(!context.canEdit||context.readAuthorityLost)throw {status:403,code:'permission_changed',uncertain};if(context.knownRevision>revision)throw {status:412,code:'revision_conflict',uncertain};return true;}
 function loseAuthority(error, epoch) {
  if (!mounted.current || epoch !== authority.current.epoch) return;
  if (error.status === 403 || error.status === 404 || (api.actorId && api.actorId !== session.user.id))
   authority.current.denied = true;
  setUndoCandidate(null); setUndoStale(false);
  setAuthorityLoss(authority.current.denied ? 'denied' : 'expired');
 }
 async function revalidateDraftAuthority(identity) {
  const expectedActor=panelOrigin.current.actorId, expectedCustomer=panelOrigin.current.customerId;
  const sameSession=()=>panelInContext() && expectedActor===identity.user.id && api.csrf===identity.csrf;
  const requireSession=()=>{if(!sameSession())throw {status:409,code:'actor_changed'};};
  requireSession();
  // login already bound this identity to an authenticated /me and its new CSRF.
  onSessionRevalidated(identity);
  const epoch=authority.current.epoch;
  setAuthorityLoss(authority.current.denied ? 'denied' : 'expired');
  try {
   const capability=inventoryWriteCapability(draft,recovery);
   if(authority.current.denied || !capability || !allows(identity,'inventory.read',expectedCustomer) || !allows(identity,capability,expectedCustomer))
    throw {status:403,code:'permission_changed'};
   const current=await loadProject(api,expectedCustomer);
   requireSession();
   const channel=await readClientChangeDetails(api,expectedCustomer,snapshot.revision,expectedActor);
   requireSession();
   if(authority.current.denied || epoch!==authority.current.epoch)throw {status:403,code:'permission_changed'};
   // Preserve the draft's original revision and its operation. An intervening change
   // is shown as a conflict until the user expressly refreshes the form.
   setObservedRevision(previous=>Math.max(previous,current.revision,channel.currentRevision));
   authority.current.epoch++;
   setChannelEpoch(authority.current.epoch);
   setAuthorityLoss(null);
  } catch(error) {
   if(sameSession())loseAuthority(error,epoch);
   throw error;
  }
 }
 const refreshPending = useCallback(async () => { if(!panelInContext())return;const epoch = ++pendingEpoch.current; try { const items = await pendingJournal.list(session.user.id); if (panelInContext() && epoch === pendingEpoch.current) { if(instantIntent.current&&!items.some(x=>x.requestId===instantIntent.current))instantIntent.current=null;setPending(items.filter(x => x.customerId === customer.id)); setJournalReady(true); } } catch (e) { if (panelInContext() && epoch === pendingEpoch.current) { setJournalReady(false); setError(e); } } }, [customer.id, session.user.id]);
 const refreshSharedPending=useCallback(async()=>{const epoch=++sharedEpoch.current;try{const item=await sharedTemplateJournal('read',session.user.id);if(mounted.current&&epoch===sharedEpoch.current){setSharedPending(item);setSharedJournalReady(true)}}catch(e){if(mounted.current&&epoch===sharedEpoch.current){setSharedJournalReady(false);setError(e)}}},[session.user.id]);
 useEffect(()=>{setSharedJournalReady(false);setSharedPending(null);refreshSharedPending();const focus=()=>refreshSharedPending();window.addEventListener('focus',focus);return()=>{sharedEpoch.current++;window.removeEventListener('focus',focus)}},[session.user.id]);
 const refreshConfigurationPending=useCallback(async()=>{const epoch=++configurationEpoch.current;try{const item=await configurationJournal('read',session.user.id);if(mounted.current&&epoch===configurationEpoch.current){setConfigurationPending(item?.customerId===customer.id?item:null);setConfigurationJournalReady(true)}}catch(e){if(mounted.current&&epoch===configurationEpoch.current){setConfigurationJournalReady(false);setError(e)}}},[session.user.id,customer.id]);
 useEffect(()=>{setConfigurationJournalReady(false);setConfigurationPending(null);refreshConfigurationPending();const focus=()=>refreshConfigurationPending();window.addEventListener('focus',focus);return()=>{configurationEpoch.current++;window.removeEventListener('focus',focus)}},[session.user.id,customer.id]);
 async function refresh(preserveUndo = false) {
  if(!panelInContext())throw {status:409,code:'actor_changed'};
  if (preserveUndo !== true) { setUndoCandidate(null); setUndoStale(false); }
  const sequence = reads.current.begin(); setLoading(true); try { const data = await loadProject(api, customer.id); if (panelInContext() && reads.current.accept(sequence, data.revision)) { setSnapshot(data); setActiveRackId(id => data.racks.some(r => r.id === id) ? id : null); onRevision?.(data.revision); } return data; } catch (e) { if (panelInContext() && sequence === reads.current.sequence) setError(e); throw e; } finally { if (panelInContext() && sequence === reads.current.sequence) setLoading(false); }
 }
 useEffect(() => { mounted.current = true; refresh().catch(() => {}); refreshPending(); const focus = () => refreshPending(); window.addEventListener('focus', focus); return () => { mounted.current = false; window.removeEventListener('focus', focus); }; }, [customer.id]);
 useEffect(() => { if (snapshot && snapshot.revision !== customer.revision && !configurationPending && !privateTemplatesOpen && !sharedTemplatesOpen && !sharedPending) refresh().catch(() => {}); }, [customer.revision,configurationPending,privateTemplatesOpen,sharedTemplatesOpen,sharedPending]);
 const project = useMemo(() => snapshot ? projectToRc9(snapshot, customer.name) : null, [snapshot, customer.name]);
 const rack = project?.racks.find(r => r.id === activeRackId), allConns = rack ? project.connections.filter(c => c.rackFrom === rack.id || c.rackTo === rack.id) : [];
 const inspectedDevice = rack?.devs.find(device => device.id === inspected?.did);
 const inspectedPort = inspectedDevice?.ports.find(port => port.id === inspected?.pid);
 const portInspectorId = rack ? 'rc-port-inspector-' + rack.id : undefined;
 function inspectFocusedPort(event) {
  const port = event.target.closest('[data-vport]');
  const device = port?.closest('[data-devid]');
  if (!device) return;
  const did = device.dataset.devid, pid = port.getAttribute('data-vport');
  const keyboard = port.matches(':focus-visible');
  setInspected(previous => previous?.did === did && previous?.pid === pid && previous.keyboard === keyboard
   ? previous : {did, pid, keyboard});
 }
 useEffect(() => { if (snapshot) onNavigation?.({ customerId: customer.id, racks: snapshot.racks.map(r => ({ ...r, path: roomPath(snapshot, r.roomId).join(' / ') })), activeRackId, onRack: setActiveRackId, blocked }); }, [snapshot, activeRackId, blocked]);
 useEffect(() => () => onNavigation?.(null), []);
 useEffect(() => { setUndoCandidate(null); setUndoStale(false); }, [session.user.id, customer.id]);
 useEffect(() => { if (undoCandidate && (!candidateMatches(undoCandidate, snapshot, session.user.id, customer.id) || api.actorId !== session.user.id || !canEdit || pending.length > 0)) { setUndoCandidate(null); setUndoStale(true); } }, [snapshot, session.user.id, customer.id, api.actorId, canEdit, pending.length]);
 function undoPorts() {
  if (!candidateMatches(undoCandidate, snapshot, session.user.id, customer.id) || api.actorId !== session.user.id) { setUndoCandidate(null); setUndoStale(true); return; }
  const candidate = undoCandidate;
  if(candidate.compensationKind){
   open({label:'undoGroups',summary:groupCompensationWords[lang][candidate.compensationKind],initial:{confirmed:false},fields:[],
    render:(form,setForm,disabled,_words,current)=><InventoryGroupCompensationScope candidate={candidate} project={current} lang={lang} confirmed={form.confirmed} disabled={disabled} onConfirm={confirmed=>setForm({...form,confirmed})}/>,
    build:(form,current)=>{if(!candidateMatches(candidate,current,session.user.id,customer.id))throw {status:409,code:'compensation_not_latest'};if(!form.confirmed)throw {status:422,code:'confirmation_required'};return {type:'operations.compensate',payload:{operationId:candidate.operationId}};}});
   return;
  }
  open({ label:'undoPorts', summary:w.undoScope, initial:{}, fields:[], render:()=> <section data-compensation-scope style={{overflowWrap:'anywhere'}}><p>{w.undoScope}</p><p>{w.device}: {snapshot.devices.find(d=>d.id===candidate.deviceId)?.name} · {candidate.deviceId}</p><p>{w.group}: {snapshot.portGroups.find(g=>g.id===candidate.groupId)?.name} · {candidate.groupId}</p><ul>{candidate.portIds.map(id=>{const p=snapshot.ports.find(p=>p.id===id);return <li key={id} data-undo-port={id}>{p?.label} · {p?.type} #{p?.gn}<br/>{id}</li>})}</ul></section>, build:(_form,current)=>{if(!candidateMatches(candidate,current,session.user.id,customer.id))throw {status:409,code:'compensation_not_latest'};return {type:'operations.compensate',payload:{operationId:candidate.operationId}};} });
 }
 async function committed(result, operation) {
  if(!panelInContext())return;
  setUndoCandidate(null); setUndoStale(false);
  const sourceSnapshot=snapshot;
  const command = operation ? JSON.parse(operation.body) : draft?.label === 'removeSelected' ? {type:'devices.delete',payload:draft.initial} : recovery ? JSON.parse(recovery.operation.body) : null;
  if (command?.type === 'devices.delete') { const removed = new Set(command.payload.deviceIds); setSelectedDevices(previous => new Set([...previous].filter(id => !removed.has(id)))); }
  reads.current.confirm(result.revision); setStatus('saved'); setError(null); setSelection(null); setReconnect(null); try { const current = await refresh(true);if(!panelInContext())return;const candidate=compensationCandidate(operation,result,sourceSnapshot,session.user.id,customer.id,current); if (candidate && api.actorId === session.user.id) { if (candidateMatches(candidate, current, session.user.id, customer.id)) { rememberCompensation(candidate); setUndoCandidate(candidate); } else setUndoStale(true); } } catch {} if(panelInContext())await refreshPending(); }
 async function instant(type, payload, label = 'save', summary = '') {
  if(instantInFlight.current||instantIntent.current||!panelInContext())return false;
  if (!panelContext.current.canEdit || panelContext.current.blocked || !snapshot) { setError({ status: 403 }); return false; }
  instantInFlight.current=true;setBusy(true);setError(null);let operation;
  try {
   if(!requirePanelWrite(snapshot.revision))return false;
   operation=prepareCommand(api,customer.id,type,payload,snapshot.revision,panelOrigin.current.actorId);
   await pendingJournal.put(pendingRecord(operation,label,summary));instantIntent.current=operation.requestId;if(!panelInContext())return false;
   await refreshPending();if(!requirePanelWrite(snapshot.revision,true))return false;
   const result=await executeCommand(api,operation);if(!panelInContext())return false;
   try{await pendingJournal.remove(operation.requestId,operation.actorId);}catch{}
   if(!panelInContext())return false;await committed(result,operation);return panelInContext();
  }catch(e){
   if(!panelInContext())return false;setError(e);
   if(operation&&!e.uncertain){try{await pendingJournal.remove(operation.requestId,operation.actorId);}catch{}}
   if(panelInContext())await refreshPending();return false;
  }finally{instantInFlight.current=false;if(panelInContext())setBusy(false);}
 }
 function open(value) { const capability=inventoryWriteCapability(value,null); if (!capability || !allows(session,capability,customer.id) || blocked) { setError({ status: 403 }); return; } if(!['undoPorts','undoGroups'].includes(value.label)) { setUndoCandidate(null); setUndoStale(false); } setDraft(value); }
 function hierarchy(entity, value, parentId) {
  const parentKey = entity === 'building' ? 'siteId' : entity === 'room' ? 'buildingId' : null, choices = entity === 'building' ? snapshot.sites : snapshot.buildings;
  open({ label: value ? 'edit' : 'create', summary: value?.name, initial: { name: value?.name || '', [parentKey]: value?.[parentKey] || parentId || choices?.[0]?.id || '' }, fields: [named, ...(parentKey ? [select(parentKey, choices.map(p => inventoryEntityOption(p.id, p.name)), { label: entity === 'building' ? 'site' : 'building', required: true })] : [])], build: form => ({ type: entity + (value ? '.update' : '.create'), payload: { ...(value ? { id: value.id } : {}), name: form.name, ...(parentKey ? { [parentKey]: form[parentKey] } : {}) } }) });
 }
 function rackEditor(value) {
  open({ label: value ? 'edit' : 'create', summary: value?.name, initial: { name: value?.name || '', roomId: value?.roomId || '', sizeU: value?.sizeU || 42, location: value?.location || '' }, fields: [named, select('roomId', [option('', 'unassigned'), ...snapshot.rooms.map(r => inventoryEntityOption(r.id, roomPath(snapshot, r.id).join(' / ')))], { label: 'room' }), {...number('sizeU', 1),disabled:!!value?.hardwareProfileKey}, { key: 'location' }], build: form => ({ type: value ? 'rack.update' : 'rack.create', payload: { ...(value ? { id: value.id } : {}), name: form.name, roomId: form.roomId || null, sizeU: Number(form.sizeU), location: form.location } }) });
 }
 function removeEntity(entity, value) {
  if (!canDelete) { setError({ status: 403 }); return; }
  open({ label: 'remove', requiredCapability: 'inventory.delete', summary: value.name, initial: { name: value.name }, fields: [{ ...named, disabled: true }], destructive: entity === 'rack' || entity === 'device', build: () => ({ type: entity + '.delete', payload: { id: value.id } }) });
 }
 function removeSelectedDevices() {
  if (!canDelete || blocked || loading || !snapshot) { setError({status:403}); return; }
  const deviceIds = [...selectedDevices];
  try { prepareDeleteBatch(snapshot, deviceIds); } catch (error) { setError(error); return; }
  setDraft({label:'removeSelected',requiredCapability:'inventory.delete',summary:w.removeSelected+' · '+deviceIds.length,initial:{deviceIds},fields:[],destructive:true,
   render:(form,setForm,disabled,words,current)=> <section data-delete-batch-selection style={{overflowWrap:'anywhere'}}><p>{w.deleteBatchScope}</p><p>{w.deleteBatchExternal}</p><ul>{form.deviceIds.map(id=>{const d=current.devices.find(d=>d.id===id),r=current.racks.find(r=>r.id===d?.rackId);return <li key={id} data-delete-device={id}>{d?.name || w.missingSelected} · {d ? w[d.kind] : ''}<br/>{r ? w.rack+': '+r.name+' · '+r.id+' / '+roomPath(current,r.roomId).join(' / ')+' · '+(r.roomId||w.unassigned) : d ? roomPath(current,d.roomId).join(' / ')+' · '+d.roomId : w.missingSelected}<br/>{w.device}: {id}</li>})}</ul></section>,
   build:(form,current)=>prepareDeleteBatch(current,form.deviceIds)});
 }
 function duplicateRack(r) {
  const reserved = reservedPortIds(snapshot, internalCablePortIds(snapshot,r.id));
  open({ label:'duplicate',initial:{name:r.name,includeConnections:'true',confirmReserved:false},fields:[named,select('includeConnections',[option('true','yes'),option('false','no')])],render:(form,setForm,disabled)=>form.includeConnections==='true'&&reserved.length>0?<label><input type="checkbox" required disabled={disabled} checked={form.confirmReserved} onChange={e=>setForm({...form,confirmReserved:e.target.checked})}/>{w.reservedConfirm}</label>:null,build:form=>({type:'rack.duplicate',payload:{id:r.id,name:form.name,includeConnections:form.includeConnections==='true',confirmedReservedPortIds:form.includeConnections==='true'&&form.confirmReserved?reserved:[]}}) });
 }
 function hardwareEditor() {
  open({label:hw.add,initial:{profileKey:'shelf-2u',profileVersion:hardwareReference.version,name:'',rackId:activeRackId||snapshot.racks[0]?.id||'',roomId:snapshot.rooms[0]?.id||'',mountParentId:'',mountSlotKey:''},fields:[],
   render:(form,setForm,disabled,_words,current)=><HardwareCreationFields form={form} setForm={setForm} disabled={disabled} project={current} lang={lang}/>,
   build:(form,current)=>hardwareCreateCommand(form,current)});
 }
 function deviceEditor(value, kind = 'rackEquipment', roomId = '') {
  const notes = value?.properties?.notes || {};
  const initial = { name: value?.name || '', kind: value?.kind || kind, rackId: value?.rackId || activeRackId || snapshot.racks[0]?.id || '', roomId: value?.roomId || roomId || snapshot.rooms[0]?.id || '', sizeU: value?.sizeU || 1, poeBudget: value?.poeBudget ?? '', sn: notes.sn || '', model: notes.model || '', ip: notes.ip || '', firmware: notes.firmware || '', notes: notes.text || '', groups: [{ type: 'rj45', count: 2, name: '', prefix: '' }], creationMode:'catalog',catalogKind:kind,catalogKey:'',catalogCategory:'',catalogQuery:'',catalogue:null,catalogueActor:'',color:'',privateTemplateId:'',privateDetail:null,privateActor:'' };
  const fields = value ? [named, { ...number('sizeU', 1), show: f => f.kind === 'rackEquipment' && !value?.hardwareProfileKey }, {...number('poeBudget', 0, 9999),show:()=>!value?.hardwareProfileKey}, { key:'sn',label:'serial' },{key:'model'},{key:'ip'},{key:'firmware'},{key:'notes',type:'textarea'}] : [];
  open({ label:value?'edit':'addDevice',summary:value?.name,initial,fields,
   render:value?null:(form,setForm,disabled,_words,current,onRefresh)=><InventoryCatalogFields api={api} actorId={session.user.id} userName={session.user.userName} project={current} lang={lang} form={form} setForm={setForm} disabled={disabled} onRefresh={onRefresh}/>,
   build:(form,current)=>{
    if(!value&&form.creationMode==='private')return privateTemplateCreateCommand(api,session.user.id,current,form);
    if(!value&&form.creationMode==='catalog')return catalogCreateCommand(api,session.user.id,current,lang,form);
    if(value?.hardwareProfileKey)return {type:'device.update',payload:{id:value.id,name:form.name,properties:{notes:{sn:form.sn,model:form.model,ip:form.ip,firmware:form.firmware,text:form.notes}}}};
    return {type:value?'device.update':'device.create',payload:{...(value?{id:value.id}:{kind:form.kind,...(form.kind==='rackEquipment'?{rackId:form.rackId}:{roomId:form.roomId}),portGroups:form.groups}),name:form.name,...(form.kind==='rackEquipment'?{sizeU:Number(form.sizeU)}:{}),poeBudget:nullableNumber(form.poeBudget),properties:{notes:{sn:form.sn,model:form.model,ip:form.ip,firmware:form.firmware,text:form.notes}}}};
   }
  });
 }
 function sharedDeviceEditor(detail){
  const t=sharedTemplateWords[lang],kind=detail.template.kind;
  if(!canEdit||busy||pending.length||configurationPending||!sharedJournalReady||sharedPending)return;
  setSharedTemplatesOpen(false);
  setDraft({label:t.newEquipment,summary:detail.template.name,initial:{name:'',rackId:activeRackId||snapshot.racks[0]?.id||'',roomId:snapshot.rooms[0]?.id||'',color:detail.template.definition.color,poeBudget:detail.template.definition.poeBudget??'',sn:'',model:'',ip:'',firmware:'',notes:'',sharedDetail:detail,sharedActor:session.user.id,sharedTemplateId:detail.template.id},fields:[named,select(kind==='rackEquipment'?'rackId':'roomId',(kind==='rackEquipment'?snapshot.racks:snapshot.rooms).map(x=>inventoryEntityOption(x.id,x.name)),{label:kind==='rackEquipment'?'rack':'room',required:true}),number('poeBudget',0,999999),{key:'sn',label:'serial'},{key:'model'},{key:'ip'},{key:'firmware'},{key:'notes',type:'textarea'}],render:()=> <section data-shared-equipment-preview style={{minWidth:0,overflowWrap:'anywhere'}}><p>{t.fresh}</p><PrivateTemplatePreview definition={detail.template.definition} lang={lang}/></section>,build:(form,current)=>sharedTemplateCreateCommand(api,session.user.id,current,form)});
 }
 function moveDevice(id) {
  const device = snapshot.devices.find(d => d.id === id);
  if (device.kind === 'rackEquipment') {
   open({ label: 'move', summary: device.name, initial: { rackId: device.rackId }, fields: [select('rackId', snapshot.racks.map(r => inventoryEntityOption(r.id, r.name)), { label: 'rack', required: true })], build: form => ({ type: 'device.move', payload: { id, rackId: form.rackId } }) });
   return;
  }
  open({ label: 'move', summary: device.name, initial: { roomId: '' }, fields: [],
   render: (form, setForm, disabled, words, current) => {
    const active = current.devices.find(d => d.id === id), destinations = current.rooms.filter(r => r.id !== active?.roomId);
    return <section data-room-move style={{overflowWrap:'anywhere'}}><p>{active?.name || device.name}</p><p data-current-room>{words.currentRoom}: {roomPath(current,active?.roomId).join(' / ')} · {active?.roomId}</p><label style={{minWidth:0}}>{words.destinationRoom}<select style={{width:'100%',minWidth:0,maxWidth:'100%'}} name="roomId" required disabled={disabled || !destinations.length} value={form.roomId} onChange={e => setForm({...form,roomId:e.target.value})}><option value="">{words.chooseRoom}</option>{destinations.map(r=><option key={r.id} value={r.id}>{roomPath(current,r.id).join(' / ')} · {r.id}</option>)}</select></label>{!destinations.length && <p role="status">{words.noDestinationRoom}</p>}</section>;
   },
   build: (form, current) => {
    const active = current.devices.find(d => d.id === id);
    if (!active || !['dose','endDevice'].includes(active.kind) || !current.rooms.some(r => r.id === form.roomId && r.id !== active.roomId)) throw {status:422};
    return {type:'device.move',payload:{id,roomId:form.roomId}};
   }
  });
 }
 function reorder(id, delta) { const ids = rack.devs.filter(d=>!d.mountParentId).map(d => d.id), index = ids.indexOf(id), next = index + delta; if (index < 0 || next < 0 || next >= ids.length) return; [ids[index], ids[next]] = [ids[next], ids[index]]; instant('device.reorder', { rackId: rack.id, deviceIds: expandMountOrder(rack.devs,ids) }, 'move'); }
 function drop(source, target) { if (!rack) return; const ids = rack.devs.filter(d=>!d.mountParentId).map(d => d.id), from = ids.indexOf(source), to = ids.indexOf(target); if (from < 0 || to < 0 || from === to) return; ids.splice(from, 1); ids.splice(to, 0, source); instant('device.reorder', { rackId: rack.id, deviceIds: expandMountOrder(rack.devs,ids) }, 'move'); }
 function groupEditor(deviceId) {
  const device = snapshot.devices.find(d => d.id === deviceId), groups = snapshot.portGroups.filter(g => g.deviceId === deviceId);
  open({ label:'editGroups',summary:device.name,initial:{groups:groups.map(g=>({...g,retainedPortIds:snapshot.ports.filter(p=>p.groupId===g.id).map(p=>p.id),addCount:0})),confirmed:false},fields:[],destructive:command=>command.payload.removedPortIds.length>0,render:(form,setForm,disabled)=> <section className="rc-port-groups"><p>{w.groupScope}</p>{form.groups.map((g,index)=><div key={g.id||index}><label>{w.name}<input disabled={disabled} value={g.name||''} onChange={e=>setForm({...form,groups:form.groups.map((x,i)=>i===index?{...x,name:e.target.value}:x)})}/></label><label>{w.type}<select disabled={disabled||!!g.id} value={g.type} onChange={e=>setForm({...form,groups:form.groups.map((x,i)=>i===index?{...x,type:e.target.value}:x)})}>{Object.entries(PT).map(([key,p])=><option key={key} value={key}>{p.label}</option>)}</select></label><label>{w.prefix}<input disabled={disabled} value={g.prefix||''} onChange={e=>setForm({...form,groups:form.groups.map((x,i)=>i===index?{...x,prefix:e.target.value}:x)})}/></label><label>{w.addPorts}<input type="number" min={0} max={96} disabled={disabled} value={g.addCount} onChange={e=>setForm({...form,groups:form.groups.map((x,i)=>i===index?{...x,addCount:Number(e.target.value)}:x)})}/></label><div className="rc-port-selection">{snapshot.ports.filter(p=>p.groupId===g.id).map(p=><label key={p.id}><input type="checkbox" disabled={disabled} checked={g.retainedPortIds.includes(p.id)} onChange={e=>setForm({...form,groups:form.groups.map((x,i)=>i===index?{...x,retainedPortIds:e.target.checked?[...x.retainedPortIds,p.id]:x.retainedPortIds.filter(id=>id!==p.id)}:x)})}/>{w.retained} #{p.gn} {p.label}</label>)}</div><button type="button" disabled={disabled} onClick={()=>setForm({...form,groups:form.groups.filter((_,i)=>i!==index)})}>{w.remove} {w.group}</button></div>)}<button type="button" disabled={disabled} onClick={()=>setForm({...form,groups:[...form.groups,{type:'rj45',name:'',prefix:'',retainedPortIds:[],addCount:1}]})}>{w.addGroup}</button></section>,build:form=>{const retained=new Set(form.groups.flatMap(g=>g.retainedPortIds));return {type:'device.editPortGroups',payload:{deviceId,groups:form.groups.map(g=>({...(g.id?{id:g.id}:{}),type:g.type,name:g.name||'',prefix:g.prefix||'',retainedPortIds:g.retainedPortIds,addCount:g.addCount})),removedPortIds:snapshot.ports.filter(p=>p.deviceId===deviceId&&!retained.has(p.id)).map(p=>p.id)}}} });
 }
 function portEditor(deviceId, portId, field = 'status') {
  const port = snapshot.ports.find(p => p.id === portId), groups = snapshot.portGroups.filter(g => g.deviceId === deviceId), groupId = port?.groupId || groups[0]?.id;
  if (!groupId) return;
  open({ label: 'ports', summary: snapshot.devices.find(d => d.id === deviceId)?.name, initial: { groupId, portIds: port ? [port.id] : snapshot.ports.filter(p => p.groupId === groupId).map(p => p.id), field, value: port ? String(port[field] ?? '') : field === 'face' ? 'front' : 'free' }, fields: [], render: (form, setForm, disabled) => {
   const groupPorts = snapshot.ports.filter(p => p.groupId === form.groupId), values = { status: ['free','reserved','disabled','faulty'], poe: ['true','false'], face: ['auto','front','rear'], powerRole: ['unspecified','inlet','outlet'] }[form.field];
   return <section className="rc-form"><p>{w.groupScope}</p><label>{w.group}<select disabled={disabled} value={form.groupId} onChange={e => { const id = e.target.value; setForm({ ...form, groupId: id, portIds: snapshot.ports.filter(p => p.groupId === id).map(p => p.id) }); }}>{groups.map(g => <option key={g.id} value={g.id}>{g.name || PT[g.type]?.label || g.type} · {g.prefix || ''} · {g.id.slice(0,8)}</option>)}</select></label><div className="rc-port-selection">{groupPorts.map(p => <label key={p.id}><input type="checkbox" disabled={disabled} checked={form.portIds.includes(p.id)} onChange={e => setForm({ ...form, portIds: e.target.checked ? [...form.portIds, p.id] : form.portIds.filter(id => id !== p.id) })}/>{PT[p.type]?.label} #{p.gn} {p.label}</label>)}</div><label>{w.fields}<select disabled={disabled} value={form.field} onChange={e => setForm({ ...form, field: e.target.value, value: ({ status:'free',poe:'true',face:'auto',powerRole:'unspecified' })[e.target.value] || '' })}>{['status','poe','watts','color','label','face','powerRole'].map(key => <option key={key} value={key}>{w[key]}</option>)}</select></label><label>{w[form.field]}{values ? <select disabled={disabled} value={form.value} onChange={e => setForm({ ...form, value: e.target.value })}>{values.map(value => <option key={value} value={value}>{value === 'true' ? w.yes : value === 'false' ? w.no : w[value]}</option>)}</select> : <input disabled={disabled} type={form.field === 'watts' ? 'number' : 'text'} step={form.field === 'watts' ? 'any' : undefined} min={0} max={90} value={form.value} onChange={e => setForm({ ...form, value: e.target.value })}/>}</label></section>;
  }, build: form => { const scope = batchPortIds(snapshot, deviceId, form.groupId, form.portIds), value = form.field === 'poe' ? form.value === 'true' : form.field === 'watts' ? nullableNumber(form.value) : form.field === 'color' ? form.value || null : form.value; return { type: 'ports.update', payload: { deviceId, groupId: form.groupId, groupType: scope.expectedType, portIds: form.portIds, changes: { [form.field]: value } } }; } });
 }
 async function choosePort(deviceId, portId) {
  setInspected(previous => previous?.did === deviceId && previous?.pid === portId ? previous : {did:deviceId, pid:portId});
  const port = snapshot.ports.find(p => p.id === portId), linked = snapshot.connections.find(c => c.fromPortId === portId || c.toPortId === portId);
  if (!canEdit) { if (linked) setWire(linked.id); return; }
  if (blocked) { setError({ status: 403 }); return; }
  if (reconnect) { if (['disabled','faulty'].includes(port.status)) { setError({ code:'blocked_port' }); return; } const reserved = reservedPortIds(snapshot,[reconnect.keepPortId,port.id]); if (reserved.length && !window.confirm(w.reservedConfirm)) return; if (await instant('connections.reconnect', { connectionId: reconnect.id, keepPortId: reconnect.keepPortId, newPortId: portId, confirmedReservedPortIds: reserved }, 'reconnect')&&panelInContext()) setReconnect(null); return; }
  if (linked) { setWire(linked.id); return; }
  if (['disabled','faulty'].includes(port.status)) { setError({ code:'blocked_port' }); return; }
  if (!selection) { setSelection({ did: deviceId, pid: portId }); return; }
  if (selection.pid === portId) { setSelection(null); return; }
  const previous = snapshot.ports.find(p => p.id === selection.pid), reserved = [previous, port].filter(p => p.status === 'reserved').map(p => p.id);
  if (reserved.length && !window.confirm(w.reservedConfirm)) return;
  await instant('connections.create', { fromPortId: selection.pid, toPortId: portId, color: nextColor, confirmedReservedPortIds: reserved }, 'connections');
 }
 function connectionBatch(){open({label:batchWords[lang].title,initial:{pairs:[emptyBatchPair()],confirmReserved:false},fields:[],resetOnRefresh:form=>({...form,confirmReserved:false}),render:(form,setForm,disabled,_words,current)=><ConnectionBatchFields snapshot={current} project={projectToRc9(current,customer.name)} form={form} setForm={setForm} disabled={disabled} lang={lang}/>,build:(form,current)=>prepareConnectionBatch(current,form.pairs,form.confirmReserved,nextColor)})}
 function connectionEditor(id) { const c = snapshot.connections.find(c => c.id === id); open({ label: 'connections', initial: { note: c.note, color: c.color || '', patch: c.patch }, fields: [{ key:'note',type:'textarea' }, { key:'color' }, select('patch',['none','planned','progress','done','tested'].map(v => option(v,v)))], build: form => ({ type:'connections.update',payload:{connectionId:id,note:form.note,color:form.color||null,patch:form.patch} }) }); }
 if (!snapshot) return <section className="rc-client-section"><p role="status">{loading ? w.loading : w.error}</p>{error && <div role="alert" className="rc-error">{inventoryError(error,w)}</div>}<button onClick={() => refresh().catch(() => {})}>{w.refresh}</button></section>;
 const chosenCable = snapshot.connections.find(c => c.id === wire), colors = Object.fromEntries(project.connections.map(c => [c.id,c.color || '#34d399'])), dialogCapability = inventoryWriteCapability(draft,recovery);
 return <section className="rc-inventory"><div className="ir-project-toolbar rc-inventory-toolbar">{rack&&<span ref={setLabelToolbar} style={{display:'contents'}}/>}<button onClick={showHierarchy}>{w.manage}</button><button type="button" data-secondary-tools onClick={()=>focusSection('secondary')}>{layoutWords.tools}</button>{canEdit && <><button disabled={blocked} onClick={() => hierarchy('site')}>{w.create} {w.site}</button><button disabled={blocked} onClick={() => rackEditor()}>{w.create} {w.rack}</button><button disabled={blocked} onClick={() => deviceEditor()}>{w.addDevice}</button><button type="button" data-add-hardware disabled={blocked} onClick={hardwareEditor}>{hw.add}</button></>}{canDelete && selectedDevices.size>0 && <button data-delete-selected disabled={blocked||loading||selectedDevices.size===0||selectedDevices.size>64} onClick={removeSelectedDevices}>{w.removeSelected} ({selectedDevices.size}/64)</button>}{canDelete&&selectedDevices.size>0&&<button data-clear-selected disabled={blocked} onClick={()=>setSelectedDevices(new Set())}>{w.clearDevices}</button>}{selectedDevices.size>64&&<span role="alert">{w.deleteBatchScope}</span>}<button type="button" data-open-catalog disabled={blocked||loading||!!draft||!!recovery||catalogOpen||privateTemplatesOpen||sharedTemplatesOpen||!!sharedPending||!sharedJournalReady} onClick={()=>setCatalogOpen(true)}>{catalogWords[lang].catalog}</button><button type="button" data-open-private-templates disabled={p05AnyBlocked||busy||!journalReady||pending.length>0||loading||!!draft||!!recovery||catalogOpen||privateTemplatesOpen||sharedTemplatesOpen||!!sharedPending||!sharedJournalReady} onClick={()=>setPrivateTemplatesOpen(true)}>{privateTemplateWords[lang].title}</button><button type="button" data-open-shared-templates disabled={p05AnyBlocked||busy||!journalReady||pending.length>0||loading||!!draft||!!recovery||catalogOpen||privateTemplatesOpen||sharedTemplatesOpen||!!configurationPending||!sharedJournalReady} onClick={()=>setSharedTemplatesOpen(true)}>{sharedTemplateWords[lang].title}</button><button disabled={p05AnyBlocked||busy||!!configurationPending||privateTemplatesOpen||sharedTemplatesOpen||!!sharedPending} onClick={() => { setError(null); refresh().then(() => setStatus('loaded')).catch(() => {}); }}>{w.refresh}</button><input data-rack-search aria-label={inventoryReadWords[lang].search} placeholder={inventoryReadWords[lang].search} value={search} onChange={e => setSearch(e.target.value)}/><span role="status">{busy || loading ? w.loading : w[status]}</span></div>{nativeCompensation===false&&canEdit&&undoCandidate&&<button data-undo-ports={undoCandidate.compensationKind?undefined:true} data-undo-groups={undoCandidate.compensationKind?true:undefined} disabled={blocked||loading||!!draft||!!recovery} onClick={undoPorts}>{undoCandidate.compensationKind?groupCompensationWords[lang].title:w.undoPorts}</button>}{nativeCompensation===false&&undoStale&&<p role="status" data-undo-stale>{w.undoStale}</p>}<InventoryCompensationV2 key={"compensation:"+session.user.id+":"+customer.id} api={api} session={session} project={snapshot} lang={lang} knownRevision={Math.max(snapshot.revision,customer.revision,observedRevision)} blocked={blocked||loading||!!draft||!!recovery||catalogOpen||privateTemplatesOpen||sharedTemplatesOpen||readAuthorityLost} onAvailability={setNativeCompensation} onOpen={open}/><ClientChangeNotice key={"changes:"+session.user.id+":"+customer.id+":"+channelEpoch} api={api} actorId={session.user.id} customerId={customer.id} appliedRevision={snapshot.revision} lang={lang} suspended={pollSuspended} canRefresh={!blocked&&!loading&&!draft&&!recovery&&!selection&&!reconnect&&!privateTemplatesOpen&&!sharedTemplatesOpen&&selectedDevices.size===0} onObservedRevision={revision=>{setObservedRevision(previous=>Math.max(previous,revision));if(undoCandidate&&revision>undoCandidate.revision){setUndoCandidate(null);setUndoStale(true)}}} onAuthorityLost={error=>loseAuthority(error,channelEpoch)} onRefresh={refresh} labels={project.serverEndpoints}/>{error && <div role="alert" className="rc-error">{error.code === 'blocked_port' ? w.blockedPort : error.code === 'device_selection_stale' ? w.missingSelected : error.code === 'device_selection_invalid' ? w.deleteBatchScope : inventoryError(error,w)}</div>}{sharedPending&&<div className="ir-warning" data-shared-global-pending><p>{sharedTemplateWords[lang].pending}</p><button type="button" disabled={p05AnyBlocked||busy||sharedTemplatesOpen||privateTemplatesOpen||!!draft||!!recovery} onClick={()=>setSharedTemplatesOpen(true)}>{sharedTemplateWords[lang].query}</button></div>}{configurationPending&&<div className="ir-warning" data-template-config-global-pending><p>{configurationWords[lang].pending}</p><button type="button" disabled={p05AnyBlocked||busy||privateTemplatesOpen} onClick={()=>setPrivateTemplatesOpen(true)}>{privateTemplateWords[lang].query}</button></div>}{pending.map(record => <div className="ir-warning" key={record.requestId}><strong>{w.pending}</strong><p>{w.pendingHelp}</p><button onClick={() => setRecovery(record)} disabled={p05AnyBlocked||busy}>{w.recover}</button></div>)}{(selection || reconnect) && <div className="ir-connect-hint"><span>{reconnect ? w.keepEndpoint : w.selectSecond} {selection && project.serverEndpoints[selection.pid]}</span><button onClick={() => { setSelection(null); setReconnect(null); }}>{w.clearSelection}</button></div>}
 {!rack ? <section className="rc-client-section" id={'rc-primary-'+customer.id} data-primary-inventory tabIndex={-1}><h2>{w.allRacks}</h2><div className="ir-client-cards">{snapshot.racks.map(r => <article className="ir-client-card" key={r.id} data-rack-id={r.id}><button className="rc-rack-open" onClick={() => setActiveRackId(r.id)}><IRIcon name="rack" size={26}/><h2>{r.name}</h2><p>{roomPath(snapshot,r.roomId).join(' / ') || w.unassigned}</p><span>{r.sizeU} U</span>{r.hardwareProfileKey&&<small data-rack-hardware-identity>{r.properties?.hardwareIdentity?.manufacturer} · {r.properties?.hardwareIdentity?.model}</small>}</button>{(canEdit || canDelete) && <div className="rc-inline-buttons">{canEdit && <><button disabled={blocked} onClick={() => rackEditor(r)}>{w.edit}</button><button disabled={blocked} onClick={() => duplicateRack(r)}>{w.duplicate}</button></>}{canDelete && <button disabled={blocked} onClick={() => removeEntity('rack',r)}>{w.remove}</button>}</div>}</article>)}</div>{!snapshot.sites.length && !snapshot.racks.length && <p>{w.noInventory}</p>}<details className="rc-hierarchy-disclosure" data-hierarchy-details open={hierarchyOpen} onToggle={event=>setHierarchyOpen(event.currentTarget.open)}><summary>{w.manage}</summary><div className="rc-hierarchy">{snapshot.sites.map(site => <section key={site.id} data-site-id={site.id}><h3>{site.name}</h3>{(canEdit || canDelete) && <div className="rc-inline-buttons">{canEdit && <><button disabled={blocked} onClick={() => hierarchy('site',site)}>{w.edit}</button><button disabled={blocked} onClick={() => hierarchy('building',null,site.id)}>{w.create} {w.building}</button></>}{canDelete && <button disabled={blocked} onClick={() => removeEntity('site',site)}>{w.remove}</button>}</div>}{snapshot.buildings.filter(b => b.siteId === site.id).map(building => <section className="ir-location" key={building.id} data-building-id={building.id}><h4>{building.name}</h4>{(canEdit || canDelete) && <div className="rc-inline-buttons">{canEdit && <><button disabled={blocked} onClick={() => hierarchy('building',building)}>{w.edit}</button><button disabled={blocked} onClick={() => hierarchy('room',null,building.id)}>{w.create} {w.room}</button></>}{canDelete && <button disabled={blocked} onClick={() => removeEntity('building',building)}>{w.remove}</button>}</div>}{snapshot.rooms.filter(r => r.buildingId === building.id).map(room => <section className="ir-location" key={room.id} data-room-id={room.id}><h4>{room.name}</h4>{(canEdit || canDelete) && <div className="rc-inline-buttons">{canEdit && <><button disabled={blocked} onClick={() => hierarchy('room',room)}>{w.edit}</button><button disabled={blocked} onClick={() => deviceEditor(null,'dose',room.id)}>{w.create} {w.dose}</button><button disabled={blocked} onClick={() => deviceEditor(null,'endDevice',room.id)}>{w.create} {w.endDevice}</button></>}{canDelete && <button disabled={blocked} onClick={() => removeEntity('room',room)}>{w.remove}</button>}</div>}</section>)}</section>)}</section>)}</div></details><h2>{w.roomObjects}</h2><div className="ir-client-cards">{snapshot.devices.filter(d => d.kind !== 'rackEquipment').map(d => <article key={d.id} className="ir-client-card rc-room-object" data-room-device-id={d.id}><h3>{d.name}</h3>{canDelete&&<label><input type="checkbox" data-select-device={d.id} checked={selectedDevices.has(d.id)} disabled={blocked} onChange={()=>setSelectedDevices(previous=>{const next=new Set(previous);next.has(d.id)?next.delete(d.id):next.add(d.id);return next})}/>{w.selectDevice}</label>}<p>{w[d.kind]} · {roomPath(snapshot,d.roomId).join(' / ')}</p><small>{w.noU}</small>{d.hardwareProfileKey?<HardwareRoomFace device={project.devices.get(d.id)} project={project} lang={lang} selection={selection} onPort={choosePort} onContext={(did,pid)=>portEditor(did,pid)}/>:<div className="rc-room-ports">{project.devices.get(d.id).ports.map(p => <button key={p.id} data-room-port={p.id} aria-pressed={selection?.pid===p.id} title={project.serverEndpoints[p.id]} onClick={()=>choosePort(d.id,p.id)} onContextMenu={e=>{e.preventDefault();portEditor(d.id,p.id)}}><svg viewBox="0 0 40 40"><IRPortShape type={p.type} role={p.rackclickPowerRole}/></svg>{p.groupPrefix}{p.gn}<small>{PT[p.type]?.label}</small></button>)}</div>}{(canEdit || canDelete) && <div className="rc-inline-buttons">{canEdit && <><button disabled={blocked} onClick={()=>deviceEditor(d)}>{w.edit}</button><button disabled={blocked} onClick={()=>moveDevice(d.id)}>{w.move}</button><button disabled={blocked} onClick={()=>portEditor(d.id)}>{w.ports}</button><button data-edit-groups={d.id} disabled={blocked||!!d.hardwareProfileKey} onClick={()=>groupEditor(d.id)}>{w.editGroups}</button></>}{canDelete && <button disabled={blocked} onClick={()=>removeEntity('device',d)}>{w.remove}</button>}</div>}</article>)}</div></section> : <div id={'rc-primary-'+customer.id} data-primary-inventory tabIndex={-1} className="ir-layout" onTouchCancelCapture={()=>{touchDrag.current=null}}><div className="ir-main" onFocusCapture={inspectFocusedPort}><MountedPhysicalRack portInspectorId={portInspectorId} hardwareCanEdit={canEdit} hardwareCanDelete={canDelete} hardwareBlocked={blocked} project={project} rack={rack} allConns={allConns} colors={colors} selection={selection} onPort={choosePort} onContext={(e,did,pid)=>{e.preventDefault();setInspected({did,pid});portEditor(did,pid)}} onLabel={(e,did,pid)=>portEditor(did,pid,'label')} onEdit={d=>deviceEditor(snapshot.devices.find(x=>x.id===d.id))} onDelete={id=>removeEntity('device',snapshot.devices.find(d=>d.id===id))} onDeviceContext={(e,d)=>{e.preventDefault();moveDevice(d.id)}} face={face} onFace={setFace} zoom={100} lang={lang} id="rack-detail-export" onMove={reorder} onSelect={id=>{if(!canDelete||blocked)return;setSelectedDevices(prev=>{const next=new Set(prev);next.has(id)?next.delete(id):next.add(id);return next})}} selectedDevs={selectedDevices} collapsedDevs={collapsed} onCollapse={id=>setCollapsed(prev=>{const next=new Set(prev);next.has(id)?next.delete(id):next.add(id);return next})} onDrop={drop} onDragStart={()=>{}} onDragEnter={()=>{}} onDragEnd={()=>{}} onTouchDragStart={(id)=>{if(canEdit&&!blocked)touchDrag.current={source:id,target:id}}} onTouchDragMove={e=>{const p=e.touches?.[0];if(touchDrag.current&&p){const id=document.elementFromPoint(p.clientX,p.clientY)?.closest('[data-devid]')?.getAttribute('data-devid');if(id)touchDrag.current.target=id}}} onTouchDragEnd={()=>{const drag=touchDrag.current;touchDrag.current=null;if(drag)drop(drag.source,drag.target)}} search={search} flashPorts={new Set()} wireFocus={wire} onWireFocus={setWire} ptColors={{...Object.fromEntries(Object.entries(PT).map(([type,p])=>[type,p.color])),...ptColors}} onFaces={d=>portEditor(d.id,null,'face')}/></div><aside className="ir-right"><section id={portInspectorId}><IntegratedInspector rack={rack} allConns={allConns} inspected={inspected} nextColor={nextColor} onNextColor={setNextColor} onContext={(e,did,pid)=>portEditor(did,pid)} lang={lang}/>
  {inspectedPort && <details key={inspectedPort.id} className="rc-port-description" data-port-description open={inspected.keyboard}>
   <summary>{layoutWords.portDescription}</summary>
   <p>{irPortTooltip(inspectedDevice, inspectedPort, allConns, project, rack, lang)}</p>
  </details>}</section><button disabled={!canEdit||blocked} onClick={()=>deviceEditor()}>{w.addDevice}</button>{rack.devs.map(d=><button key={d.id} data-edit-groups={d.id} disabled={!canEdit||blocked||!!d.hardwareProfileKey} onClick={()=>groupEditor(d.id)}>{w.editGroups} · {d.name}</button>)}</aside></div>}
 <section className="rc-secondary-tools" data-secondary-information id={'rc-secondary-'+customer.id} tabIndex={-1}><div className="rc-secondary-heading"><h2>{layoutWords.tools}</h2><button type="button" data-back-to-racks onClick={()=>focusSection('primary')}>{layoutWords.back}</button></div>
 {rack && <RackInventoryQr key={rack.id} api={api} session={session} project={snapshot} rackId={rack.id} lang={lang} blocked={readAuthorityLost||pollSuspended||blocked||loading||!!draft||!!recovery}/>}
 <CustomerDocumentProfile api={api} session={session} customerId={customer.id} lang={lang}
  knownRevision={Math.max(snapshot.revision,customer.revision,observedRevision)} authorityLost={readAuthorityLost || pollSuspended}
  blocked={blocked||loading||!!draft||!!recovery||catalogOpen||privateTemplatesOpen}
  onConfirmed={revision=>{if(panelInContext() && revision>reads.current.revision){reads.current.confirm(revision);onRevision?.(Math.max(panelContext.current.knownRevision,revision));}}}/>
 <InventoryPrintExport labelToolbar={labelToolbar} activeFace={face} activeRackId={rack?.id||null} key={'print:'+session.user.id+':'+customer.id} api={api} session={session} project={snapshot} lang={lang} blocked={blocked||loading||!!draft||!!recovery} authorityLost={readAuthorityLost} onRefresh={()=>refresh().catch(()=>{})}/>
 <InventoryJsonExport key={'json:'+session.user.id+':'+customer.id} api={api} session={session} project={snapshot} lang={lang} blocked={blocked||loading||!!draft||!!recovery} authorityLost={readAuthorityLost} onRefresh={()=>refresh().catch(()=>{})}/>
 <InventoryToolsBoundary key={'p05:'+session.user.id+':'+session.user.houseId+':'+customer.id+':'+api.csrf} api={api} lang={lang} onFailure={()=>setP05Fault(true)} context={{origin:window.location.origin,houseId:session.user.houseId,actorId:session.user.id,customerId:customer.id}}>
  <InventoryClientImport api={api} session={session} project={snapshot} customerName={customer.name} lang={lang} knownRevision={Math.max(snapshot.revision,customer.revision,observedRevision)} blocked={baseBlocked||p05Blocked.csv||p05Blocked.snapshot||loading||!!draft||!!recovery||catalogOpen||privateTemplatesOpen} authorityLost={readAuthorityLost} onBlockedChange={p05ClientBlockedChange} onRefresh={()=>refresh().catch(()=>{})} restoreFile={p05Restore} onRestoreConsumed={()=>setP05Restore(null)}/>
  <InventoryCsvImport api={api} session={session} project={snapshot} rackId={rack?.id||null} lang={lang} knownRevision={Math.max(snapshot.revision,customer.revision,observedRevision)} blocked={baseBlocked||p05Blocked.client||p05Blocked.snapshot||loading||!!draft||!!recovery||catalogOpen||privateTemplatesOpen} authorityLost={readAuthorityLost} onBlockedChange={p05CsvBlockedChange} onRefresh={()=>refresh().catch(()=>{})}/>
  <InventorySnapshots api={api} session={session} project={snapshot} lang={lang} blocked={baseBlocked||p05Blocked.client||p05Blocked.csv||loading||!!draft||!!recovery||catalogOpen||privateTemplatesOpen} authorityLost={readAuthorityLost} onBlockedChange={p05SnapshotBlockedChange} onRestore={inventoryClientReplaceAllowed(session,customer.id)?file=>setP05Restore(file):undefined}/>
  <InventoryRc9CsvExport api={api} session={session} project={snapshot} lang={lang} blocked={blocked||loading||!!draft||!!recovery} authorityLost={readAuthorityLost} onRefresh={()=>refresh().catch(()=>{})}/>
 </InventoryToolsBoundary>
 <InventoryRackJsonExport key={'rackjson:'+session.user.id+':'+customer.id} rackId={rack?.id||null} api={api} session={session} project={snapshot} lang={lang} blocked={blocked||loading||!!draft||!!recovery} authorityLost={readAuthorityLost} onRefresh={()=>refresh().catch(()=>{})}/>
 {rack&&!readAuthorityLost&&!pollSuspended&&<RackPngExportPanel key={['png',session.user.id,customer.id,rack.id,face,snapshot.revision,lang].join(':')} api={api} session={session} customerId={customer.id} rackId={rack.id} face={face} revision={snapshot.revision} lang={lang} blocked={blocked||loading||!!draft||!!recovery||catalogOpen||privateTemplatesOpen||Math.max(customer.revision,observedRevision)>snapshot.revision}/>}
 <InventoryRackSvgExport activeRackId={rack?.id||null} activeRackFace={face} key={'rack-svg:'+session.user.id+':'+customer.id} api={api} session={session} project={snapshot} lang={lang} blocked={blocked||loading||!!draft||!!recovery} authorityLost={readAuthorityLost} onRefresh={()=>refresh().catch(()=>{})}/>
 <InventoryRc9ExcelExport activeRackId={rack?.id||null} key={'rc9-excel:'+session.user.id+':'+customer.id} api={api} session={session} project={snapshot} lang={lang} blocked={blocked||loading||!!draft||!!recovery} authorityLost={readAuthorityLost} onRefresh={()=>refresh().catch(()=>{})}/>
 <PoeBudgetSummary snapshot={snapshot} rackId={rack?.id} lang={lang}/>
 <InventoryInternalTopology key={'internal:'+session.user.id+':'+customer.id} api={api} session={session} project={snapshot} lang={lang} knownRevision={Math.max(snapshot.revision,customer.revision,observedRevision)} blocked={blocked||loading||!!draft||!!recovery||catalogOpen||privateTemplatesOpen||sharedTemplatesOpen} authorityLost={readAuthorityLost} onOpen={open} onRefresh={()=>refresh().catch(()=>{})}/>
 <InventoryReadViews authorityLost={readAuthorityLost} key={'read:'+session.user.id+':'+customer.id} api={api} session={session} project={snapshot} lang={lang} blocked={blocked||loading||!!draft||!!recovery} onRefresh={()=>refresh().catch(()=>{})} onNavigate={item=>{setActiveRackId(item.rackId||null);if(['site','building','room'].includes(item.kind))setHierarchyOpen(true);if(item.rackId&&item.deviceId)setCollapsed(previous=>{const next=new Set(previous);next.delete(item.deviceId);return next});if(item.kind==='port'&&item.rackId){const p=snapshot.ports.find(p=>p.id===item.id),d=project.devices.get(p?.deviceId),shown=d?.ports.find(v=>v.id===item.id);if(d&&shown)setFace(irPortFace(d,shown));}requestAnimationFrame(()=>{const selector=item.kind==='site'?'[data-site-id="'+item.id+'"]':item.kind==='building'?'[data-building-id="'+item.id+'"]':item.kind==='room'?'[data-room-id="'+item.id+'"]':item.kind==='rack'?'.ir-rack-title':item.kind==='port'?(item.rackId?'[data-vport="'+item.id+'"]':'[data-room-port="'+item.id+'"]'):item.rackId?'[data-devid="'+item.id+'"]':'[data-room-device-id="'+item.id+'"]';const node=document.querySelector(selector);if(node){node.setAttribute('tabindex','-1');node.focus();node.scrollIntoView({block:'center'});}})}}/>
 </section>
 <section className="rc-connections"><h2>{w.connections}</h2>{canEdit&&<button data-open-connection-batch disabled={blocked} onClick={connectionBatch}>{batchWords[lang].title}</button>}{project.connections.map(c=><button key={c.id} className={'ir-connection-card '+(wire===c.id?'active':'')} onClick={()=>setWire(c.id)}>{project.serverEndpoints[c.fp]} → {project.serverEndpoints[c.tp]}{c.note&&<span> · {c.note}</span>}</button>)}{chosenCable&&<div className="ir-inspector"><h3>{w.selectedCable}</h3><p>{project.serverEndpoints[chosenCable.fromPortId]} → {project.serverEndpoints[chosenCable.toPortId]}</p>{canEdit&&<div className="rc-inline-buttons"><button disabled={blocked} onClick={()=>connectionEditor(chosenCable.id)}>{w.edit}</button><button disabled={blocked} onClick={()=>{if(window.confirm(w.disconnectConfirm))instant('connections.disconnect',{connectionId:chosenCable.id},'disconnect')}}>{w.disconnect}</button>{[chosenCable.fromPortId,chosenCable.toPortId].map(id=><button key={id} disabled={blocked} onClick={()=>{setReconnect({id:chosenCable.id,keepPortId:id});setSelection(null)}}>{w.reconnect} · {project.serverEndpoints[id]}</button>)}</div>}</div>}</section>
 {sharedTemplatesOpen&&<InventorySharedTemplates api={api} session={session} project={snapshot} lang={lang} onClose={()=>{setSharedTemplatesOpen(false);refreshSharedPending()}} onCreate={sharedDeviceEditor} onPendingChange={value=>{setSharedPending(value);setSharedJournalReady(true)}}/>}{privateTemplatesOpen&&<InventoryPrivateTemplates api={api} session={session} project={snapshot} lang={lang} onClose={()=>{setPrivateTemplatesOpen(false);refreshConfigurationPending()}} onRefresh={refresh} onConfigurationPending={value=>{setConfigurationPending(value?.customerId===customer.id?value:null);setConfigurationJournalReady(true)}}/>}{catalogOpen&&<InventoryCatalogDialog api={api} session={session} project={snapshot} lang={lang} onClose={()=>setCatalogOpen(false)} onRefresh={refresh}/>}{(draft||recovery)&&<OperationDialog api={api} session={session} project={snapshot} knownRevision={Math.max(snapshot.revision,customer.revision,observedRevision)} writeAllowed={!!dialogCapability && allows(session,dialogCapability,customer.id)} authorityLost={readAuthorityLost} authorityLoss={authorityLoss} onReauthenticate={revalidateDraftAuthority} draft={draft} recovery={recovery} lang={lang} onClose={()=>{setDraft(null);setRecovery(null)}} onCommit={committed} onRefresh={refresh} onPendingChange={refreshPending}/>}</section>;
}
