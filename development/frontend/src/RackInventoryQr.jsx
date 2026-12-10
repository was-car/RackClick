import {preparePrintable,printableAllowed,recoverPrintable,sendPrintable} from './inventory-print-reports.ts';
import {rackQrPng} from './inventory-rack-link.ts';

const words={
  es:['Descargar QR del rack','El enlace abre este rack después de iniciar sesión.','Preparando QR…','Descarga preparada.','No se pudo confirmar la descarga.','Reintentar la misma solicitud'],
  en:['Download rack QR','The link opens this rack after sign-in.','Preparing QR…','Download ready.','Could not confirm the download.','Retry the same request'],
  de:['Rack-QR herunterladen','Der Link öffnet dieses Rack nach der Anmeldung.','QR wird vorbereitet…','Download bereit.','Der Download konnte nicht bestätigt werden.','Dieselbe Anfrage wiederholen']
};
export const inaccessibleRack={es:'Este rack no está disponible para tu cuenta.',en:'This rack is unavailable for your account.',de:'Dieses Rack ist für Ihr Konto nicht verfügbar.'};

export function RackInventoryQr({api,session,project,rackId,lang,blocked}) {
  const w=words[lang]??words.en;
  const [message,setMessage]=React.useState(null), [busy,setBusy]=React.useState(false);
  const pending=React.useRef(null),active=React.useRef(null),live=React.useRef('');
  const allowed=!!rackId && printableAllowed(api,session,project.customerId);
  const scope=JSON.stringify([session.user.id,api.csrf,project.customerId,rackId,project.revision,lang,allowed,blocked]);
  live.current=scope;
  React.useEffect(()=>{
    setMessage(null); setBusy(false); pending.current=null;
    return ()=>{active.current?.abort();active.current=null;};
  },[scope]);
  if (!allowed) return null;
  async function download() {
    if (blocked || active.current) return;
    const control=new AbortController(); active.current=control;setBusy(true);setMessage(null);
    const current=()=>!control.signal.aborted && scope===live.current && api.actorId===session.user.id;
    try {
      const request=pending.current??preparePrintable(api,session.user.id,project.customerId,project.revision,
        {reportKind:'rackLabels',language:lang,rackIds:[rackId]});
      pending.current=request;
      const source=await sendPrintable(api,request,control.signal);
      const png=await rackQrPng(window.location.origin,project.customerId,rackId);
      if (!current()) return;
      const receipt=await recoverPrintable(api,request,control.signal);
      if (!receipt || receipt.result.operationId!==source.result.operationId ||
          receipt.result.report.sha256!==source.result.report.sha256) throw new Error('receipt_changed');
      if (!current()) return;
      const url=URL.createObjectURL(png),link=document.createElement('a');
      try {
        link.href=url;link.download='rackclick-rack-'+rackId+'-qr.png';
        document.body.append(link);link.click();pending.current=null;setMessage(3);
      } finally {link.remove();setTimeout(()=>URL.revokeObjectURL(url),30_000);}
    } catch (e) {
      if (current()) {
        if ([401,403,404,409,412,422].includes(e.status)) pending.current=null;
        setMessage(4);
      }
    } finally {if (current()){active.current=null;setBusy(false);}}
  }
  return <section className="ir-location" data-inventory-rack-qr>
    <button type="button" data-download-rack-qr disabled={busy||blocked} onClick={download}>{busy?w[2]:pending.current?w[5]:w[0]}</button>
    <small> {w[1]}</small>
    {message!==null && <p role={message===4?'alert':'status'}>{w[message]}</p>}
  </section>;
}
