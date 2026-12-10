import {applyHttpsCertificate, previewHttpsCertificate, readCertificateOperation, validCertificateOperationId, validateCertificateFile} from './admin-https-certificate.ts';
import {certificateErrorText, certificateUploadWords} from './https-certificate-upload-words.ts';
import {httpsCertificateWords} from './https-certificate-words.ts';

// Only the public receipt reference survives reloading a tab or renegotiating TLS.
function savedTicket(key) {
  try {
    const ref=JSON.parse(sessionStorage.getItem(key));
    if(validCertificateOperationId(ref?.id) && typeof ref.pin==='string' && /^[a-f0-9]{64}$/i.test(ref.pin)) return {id:ref.id,pin:ref.pin};
  } catch {}
  return null;
}
function saveTicket(key,ticket) {
  try {
    if(ticket) sessionStorage.setItem(key,JSON.stringify(ticket));
    else sessionStorage.removeItem(key);
  } catch { /* The in-memory receipt still works when storage is disabled. */ }
}

export function HttpsCertificateUpload({api,actor,lang,onApplied}) {
  const w=certificateUploadWords[lang], labels=httpsCertificateWords[lang];
  const storageKey='rackclick.https-certificate.operation.'+actor;
  const [ticket,setTicket]=React.useState(()=>savedTicket(storageKey));
  const [receipt,setReceipt]=React.useState(null);
  const [poll,setPoll]=React.useState(0);
  const [preview,setPreview]=React.useState(null);
  const [busy,setBusy]=React.useState(null);
  const [error,setError]=React.useState(null);
  const file=React.useRef(null),password=React.useRef(null),account=React.useRef(null);
  const request=React.useRef(null);
  const inputTitle=React.useRef(null);
  React.useEffect(()=>()=>request.current?.abort(),[]);
  React.useEffect(()=>{
    if(!ticket) return;
    const controller=new AbortController();
    let timer, attempt=0;
    async function lookup() {
      try {
        const result=await readCertificateOperation(api,actor,ticket.id,ticket.pin,controller.signal);
        if(controller.signal.aborted) return;
        setReceipt(result);
        if(result.status==='applied') onApplied();
        if(result.status!=='pending') return;
      } catch {
        if(controller.signal.aborted) return;
        setReceipt({status:'unknown'});
      }
      if(++attempt<32) timer=setTimeout(lookup,1500);
      else setReceipt(previous=>previous?.status==='pending'?{status:'unknown'}:previous);
    }
    lookup();
    return ()=>{controller.abort();clearTimeout(timer);};
  },[api,actor,ticket,poll,onApplied]);

  function invalidate() {setPreview(null);setError(null);}
  function reset() {
    if(file.current) file.current.value='';
    if(password.current) password.current.value='';
    if(account.current) account.current.value='';
    invalidate();
  }
  async function inspect(event) {
    event.preventDefault();
    if(request.current || ticket) return;
    setError(null);
    const controller=new AbortController();request.current=controller;setBusy('preview');
    try {
      const data=await previewHttpsCertificate(api,actor,file.current?.files[0],password.current?.value,controller.signal);
      if(!controller.signal.aborted) {setPreview(data); if(data.activeSha256.toLowerCase()===data.candidateSha256.toLowerCase())setError('lab_certificate_already_active');}
    } catch(e) {if(!controller.signal.aborted) setError(e.code || 'request_failed');}
    finally {request.current=null;if(!controller.signal.aborted)setBusy(null);}
  }
  async function apply(event) {
    event.preventDefault();
    if(request.current || ticket || !preview || preview.activeSha256.toLowerCase()===preview.candidateSha256.toLowerCase()) return;
    const ref={id:crypto.randomUUID(),pin:preview.candidateSha256};
    const controller=new AbortController(); request.current=controller; setBusy('apply');setError(null);
    saveTicket(storageKey,ref);
    try {
      await applyHttpsCertificate(api,actor,file.current.files[0],password.current.value,preview,account.current.value,ref.id,controller.signal);
      if(!controller.signal.aborted) {reset();setTicket(ref);setReceipt({status:'pending'});}
    } catch(e) {
      if(controller.signal.aborted) return;
      if(e.uncertain) {reset();setTicket(ref);setReceipt({status:'unknown'});}
      else {
        saveTicket(storageKey,null);
        if(e.code!=='https_certificate_reauthentication_required') setPreview(null);
        setError(e.code||'request_failed');
      }
    } finally {request.current=null;if(!controller.signal.aborted){if(account.current)account.current.value='';setBusy(null);}}
  }
  function dismiss() {
    saveTicket(storageKey,null);setTicket(null);setReceipt(null);reset();
    inputTitle.current?.focus();
  }

  const operation=ticket && (receipt?.status ?? 'pending');
  const date=new Intl.DateTimeFormat(lang,{dateStyle:'medium',timeStyle:'medium',timeZone:'UTC'});
  return <section className="rc-detail rc-https-upload" aria-labelledby="rc-certificate-replace">
    <h2 id="rc-certificate-replace" tabIndex={-1} ref={inputTitle}>{w.title}</h2>
    {ticket ? <div data-cert-operation-state={operation}>
      <p role="status" data-cert-result>{operation==='failed'?certificateErrorText(lang,receipt.code):w[operation]}</p>
      {operation==='applied' && <><p>{w.newPin}<br/><code>{ticket.pin}</code></p><p>{w.reconnect}</p></>}
      {operation==='unknown' && <button type="button" onClick={()=>setPoll(p=>p+1)}>{w.lookup}</button>}
      {operation!=='pending' && <button type="button" onClick={dismiss}>{w.done}</button>}
    </div> : <>
      <form onSubmit={inspect} hidden={!!preview} className="rc-https-fields" autoComplete="off">
        <label>{w.file}<input ref={file} data-cert-file type="file" accept=".pfx,.p12,application/x-pkcs12" required
          disabled={!!busy} aria-describedby="rc-cert-file-hint" onChange={event=>{
            invalidate();password.current.value='';
            if(event.target.files.length) try{validateCertificateFile(event.target.files[0]);}catch(e){setError(e.code);}
          }}/></label>
        <small id="rc-cert-file-hint">{w.fileHint}</small>
        <label>{w.password}<input type="password" ref={password} data-cert-pfx-password autoComplete="off" maxLength={1024} required disabled={!!busy} onChange={invalidate}/></label>
        <button data-cert-preview type="submit" disabled={!!busy}>{busy==='preview'?w.checking:w.preview}</button>
      </form>
      {preview && <form onSubmit={apply} className="rc-https-fields" autoComplete="off" data-cert-candidate>
        <h3>{w.candidate}</h3>
        <dl><dt>{labels.subject}</dt><dd>{preview.subject || labels.emptyName}</dd>
          <dt>{labels.issuer}</dt><dd>{preview.issuer || labels.emptyName}</dd>
          {preview.notBeforeUtc && <><dt>{labels.notBeforeUtc}</dt><dd><time dateTime={preview.notBeforeUtc}>{date.format(new Date(preview.notBeforeUtc))}</time></dd></>}
          <dt>{labels.notAfterUtc}</dt><dd><time dateTime={preview.expiresUtc}>{date.format(new Date(preview.expiresUtc))}</time></dd>
          <dt>{w.currentPin}</dt><dd><code>{preview.activeSha256}</code></dd>
          <dt>{w.newPin}</dt><dd><code data-cert-candidate-pin>{preview.candidateSha256}</code></dd>
        </dl>
        {preview.activeSha256.toLowerCase()!==preview.candidateSha256.toLowerCase() && <>
          <label>{w.account}<input type="password" ref={account} data-cert-account-password required autoComplete="off" disabled={!!busy}/></label>
          <button data-cert-apply type="submit" disabled={!!busy}>{busy==='apply'?w.submitting:w.apply}</button></>}
        <button type="button" disabled={!!busy} onClick={reset}>{w.change}</button>
      </form>}
      {error && <p role="alert" data-cert-result>{certificateErrorText(lang,error)}</p>}
    </>}
  </section>;
}
