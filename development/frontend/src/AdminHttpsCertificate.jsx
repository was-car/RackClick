import { readHttpsCertificate } from './admin-https-certificate.ts';
import { httpsCertificateWords } from './https-certificate-words.ts';
import { HttpsCertificateUpload } from './HttpsCertificateUpload.jsx';

export function AdminHttpsCertificate({api, actor, lang, children}) {
  const w = httpsCertificateWords[lang];
  const title = React.useRef(null);
  const [attempt, setAttempt] = React.useState(0);
  const [result, setResult] = React.useState(null);
  const reread = React.useCallback(() => setAttempt(n => n + 1), []);
  React.useEffect(() => { title.current?.focus(); }, []);
  React.useEffect(() => {
    const request = new AbortController();
    readHttpsCertificate(api, actor, request.signal).then(data => {
      if (!request.signal.aborted) setResult({data});
    }, error => {
      if (!request.signal.aborted) setResult({error});
    });
    return () => request.abort();
  }, [api, actor, attempt]);

  const {data, error} = result ?? {};
  const cert = data?.certificate;
  const authError = error?.status === 403 || error?.status === 401 || error?.code === 'actor_changed';
  const date = cert && new Intl.DateTimeFormat(lang, {dateStyle: 'medium', timeStyle: 'medium', timeZone: 'UTC'});
  function refresh() {
    setResult(null);
    setAttempt(n => n + 1);
  }
  return <main className="ir-clients-home rc-https-certificates" aria-labelledby="rc-https-certificates-title">
    <header>
      <h1 id="rc-https-certificates-title" tabIndex={-1} ref={title}>{w.title}</h1>
      {children}
    </header>
    <div className="rc-https-content">
      {data?.certificateUploadAvailable === true && data?.certificate && <HttpsCertificateUpload api={api} actor={actor} lang={lang} onApplied={reread}/>}
      {data?.certificateUploadAvailable !== true && data?.labOperatorAvailable === true && <details className="rc-detail rc-https-help">
        <summary>{w.change}</summary>
        <ol>
          <li>{w.open} <code>ABRIR-CERTIFICADOS-LAB.cmd</code>.</li>
          <li>{w.choose}</li>
          <li>{w.apply}</li>
          <li>{w.verify}</li>
        </ol>
      </details>}
      <section className="rc-detail rc-https-info" aria-busy={!result}>
        <button type="button" onClick={refresh} disabled={!result}>{w.refresh}</button>
        {!result && <p role="status">{w.loading}</p>}
        {error && <p role="alert" className="rc-error">{error.status === 403 ? w.denied : authError ? w.session : w.error}</p>}
        {data && <>
          {cert && <p>{w.observed}</p>}
          <dl>
            <dt>{w.origin}</dt><dd>{data.origin}</dd>
            <dt>{w.status}</dt><dd role="status" data-https-certificate-status={data.status}>{w[data.status]}</dd>
            {cert && <>
              <dt>{w.subject}</dt><dd>{cert.subject || w.emptyName}</dd>
              <dt>{w.issuer}</dt><dd>{cert.issuer || w.emptyName}</dd>
              <dt>{w.notBeforeUtc}</dt><dd><time dateTime={cert.notBeforeUtc}>{date.format(new Date(cert.notBeforeUtc))}</time></dd>
              <dt>{w.notAfterUtc}</dt><dd><time dateTime={cert.notAfterUtc}>{date.format(new Date(cert.notAfterUtc))}</time></dd>
              <dt>{w.keyAlgorithm}</dt><dd>{cert.keyAlgorithm}</dd>
              <dt>{w.fingerprint}</dt><dd><code data-https-certificate-fingerprint>{cert.fingerprintSha256}</code></dd>
            </>}
          </dl>
        </>}
      </section>
    </div>
  </main>;
}
