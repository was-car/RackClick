import { allows } from './api.ts';
import { readInventoryDataFile } from './admin-inventory-data.ts';
import { documentLogoMaxBytes, validDocumentLogo, loadDocumentProfile, prepareDocumentProfile, saveDocumentProfile } from './customer-document-profile.ts';
import { documentProfileWords } from './customer-document-profile-words.ts';

const {useState,useRef,useLayoutEffect} = React;
const textFields = ['technician','projectTitle','notes'];

export function CustomerDocumentProfile({api,session,customerId,authorityLost, ...props}) {
  const {id:actor,houseId} = session.user;
  if (authorityLost || !api.csrf || api.csrf !== session.csrf || api.actorId !== actor || !allows(session,'inventory.read',customerId)) return null;
  const canEdit = allows(session,'customer.manage',customerId);
  return <ProfileSection key={[actor,houseId,customerId,session.csrf,canEdit].join(':')}
    api={api} actor={actor} csrf={session.csrf} customerId={customerId} canEdit={canEdit} {...props}/>;
}

function ProfileSection({api,actor,csrf,customerId,canEdit,knownRevision,blocked,lang,onConfirmed}) {
  const w = documentProfileWords[lang] || documentProfileWords.en;
  const [expanded,setExpanded] = useState(false), [snapshot,setSnapshot] = useState(null), [draft,setDraft] = useState(null);
  const [activity,setActivity] = useState(''), [message,setMessage] = useState(''), [pending,setPending] = useState(null);
  const [conflict,setConflict] = useState(false);
  const live = useRef(false), lock = useRef(false), read = useRef(null), latest = useRef({});
  latest.current = {knownRevision,blocked};
  useLayoutEffect(() => {
    live.current = true;
    return () => { live.current = false; read.current?.abort(); };
  }, []);
  function current() { return live.current && api.actorId === actor && api.csrf === csrf; }
  function start(kind) {
    if (!current() || lock.current) return false;
    lock.current = true; setActivity(kind); setMessage(''); return true;
  }
  function finish() { lock.current = false; setActivity(''); }
  function accept(value) {
    setSnapshot(value); setDraft(value.profile); setPending(null); setConflict(false);
  }
  function hideData() { setSnapshot(null); setDraft(null); setConflict(false); setPending(null); }
  async function reload() {
    if (!start('loading')) return;
    const request = new AbortController();
    read.current = request;
    try {
      const fresh = await loadDocumentProfile(api,customerId,request.signal);
      if (!current() || read.current !== request) return;
      accept(fresh);
      if (fresh.revision > latest.current.knownRevision) onConfirmed(fresh.revision);
    } catch (error) {
      if (!current() || read.current !== request) return;
      if ([401,403,404].includes(error.status)) { hideData(); setMessage('expired'); }
      else setMessage('readFailed');
    } finally { if (current() && read.current === request) { read.current = null; finish(); } }
  }
  function toggle() {
    if (!current() || activity === 'saving' || activity === 'file' || dirty || pending) return;
    if (expanded) {
      read.current?.abort(); read.current = null; finish(); hideData(); setMessage(''); setExpanded(false);
    } else { setExpanded(true); reload(); }
  }
  const stale = snapshot && (conflict || knownRevision > snapshot.revision);
  const dirty = snapshot && draft && (textFields.some(key => snapshot.profile[key] !== draft[key]) || draft.logoPngBase64 !== snapshot.profile.logoPngBase64);
  const locked = !canEdit || blocked || !!activity || !!pending || !!stale;
  function change(field,value) {
    if (!current() || locked || lock.current) return;
    setDraft(old => ({...old,[field]:value})); setMessage('');
  }
  async function chooseLogo(event) {
    const input = event.currentTarget, file = input.files[0]; input.value = '';
    if (!file || locked || !start('file')) return;
    try {
      const {contentBase64} = await readInventoryDataFile(file,documentLogoMaxBytes);
      if (!validDocumentLogo(contentBase64)) throw Error('PNG');
      if (current() && !latest.current.blocked) setDraft(old => ({...old,logoPngBase64:contentBase64}));
    } catch { if (current()) setMessage('invalidLogo'); }
    finally { if (current()) finish(); }
  }
  async function save(event) {
    event.preventDefault();
    if (!snapshot || !canEdit || latest.current.blocked || (!pending && (!dirty || conflict || latest.current.knownRevision > snapshot.revision)) || !start('saving')) return;
    let operation = pending;
    try {
      operation ||= prepareDocumentProfile(actor,customerId,snapshot.revision,draft);
      const confirmed = await saveDocumentProfile(api,operation);
      if (!current()) return;
      accept(confirmed); setMessage('saved'); onConfirmed(confirmed.revision);
    } catch (error) {
      if (!current()) return;
      if ([401,403,404].includes(error.status)) { hideData(); setMessage('expired'); }
      else if (operation && (pending || error.uncertain)) { setPending(operation); setMessage('uncertain'); }
      else if (error.status === 412) { setConflict(true); setMessage('stale'); }
      else if (error.status === 422) setMessage(error.code?.includes('logo') || error.code?.includes('png') ? 'invalidLogo' : 'invalid');
      else setMessage('failed');
    } finally { if (current()) finish(); }
  }
  const showLogo = snapshot && draft?.logoPngBase64 && draft.logoPngBase64 === snapshot.profile.logoPngBase64;
  const alert = message && message !== 'saved';
  return <section className="ir-location" data-document-profile>
    <button type="button" data-profile-toggle aria-expanded={expanded} disabled={activity === 'saving' || activity === 'file' || !!dirty || !!pending} onClick={toggle}>{w.title}</button>
    {expanded && <div>
      {snapshot && draft && <form className="rc-form" data-profile-form onSubmit={save}>
        {snapshot.updatedAt && <dl className="rc-document-dates">
          {['createdAt','updatedAt'].map(field=><React.Fragment key={field}><dt>{w[field]}</dt>
            <dd><time dateTime={snapshot[field]}>{new Date(snapshot[field]).toLocaleString(lang)}</time></dd></React.Fragment>)}
        </dl>}
        {canEdit ? <>
          <label>{w.technician}<input data-profile-technician value={draft.technician} disabled={locked} onChange={e=>change('technician',e.target.value)}/></label>
          <label>{w.projectTitle}<input data-profile-title value={draft.projectTitle} disabled={locked} onChange={e=>change('projectTitle',e.target.value)}/></label>
          <label>{w.notes}<textarea data-profile-notes rows="3" value={draft.notes} disabled={locked} onChange={e=>change('notes',e.target.value)}/></label>
        </> : <dl>{textFields.map(key => <React.Fragment key={key}><dt>{w[key]}</dt><dd style={{whiteSpace:'pre-wrap',overflowWrap:'anywhere'}}>{snapshot.profile[key] || w.empty}</dd></React.Fragment>)}</dl>}
        {showLogo && <img data-profile-logo src={'data:image/png;base64,'+snapshot.profile.logoPngBase64} alt={w.logo} style={{maxWidth:'min(100%, 160px)',maxHeight:96,objectFit:'contain'}}/>}
        {canEdit && <>
          <label>{w.choose}<input data-profile-file type="file" accept=".png,image/png" disabled={locked} onChange={chooseLogo}/><small>{w.limit}</small></label>
          {draft.logoPngBase64 && !showLogo && <span role="status">{w.logoPending}</span>}
          <div className="rc-inline-buttons">
            {draft.logoPngBase64 && <button type="button" data-profile-remove disabled={locked} onClick={()=>change('logoPngBase64',null)}>{w.remove}</button>}
            <button type="submit" data-profile-save disabled={!!activity || blocked || (!pending && (!dirty || stale))}>{pending ? w.retry : w.save}</button>
            {dirty && !pending && <button type="button" data-profile-discard disabled={!!activity} onClick={()=>{setDraft(snapshot.profile);setMessage('');}}>{w.cancel}</button>}
          </div>
        </>}
      </form>}
      {!!stale && message !== 'stale' && <p role="status">{w.stale}</p>}
      {activity && activity !== 'file' && <p role="status">{w[activity]}</p>}
      {message && <p data-profile-message={message} role={alert ? 'alert' : 'status'}>{w[message]}</p>}
      <button type="button" data-profile-reload disabled={!!activity} onClick={reload}>{dirty || pending ? w.discardReload : w.refresh}</button>
    </div>}
  </section>;
}
