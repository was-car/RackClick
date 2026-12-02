"""Build the offline EN/DE/ES role manual from reviewed content; no application actions."""
from __future__ import annotations
import argparse,base64,csv,hashlib,html,json,re,struct
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];DOC=ROOT/'docs/manual';LANGS=('es','en','de')
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
def esc(v):return html.escape(str(v),quote=True)
def rich(v):
 s=esc(v);s=re.sub(r'`([^`]+)`',r'<code>\1</code>',s);s=re.sub(r'\*\*([^*]+)\*\*',r'<strong>\1</strong>',s);return s
def text(v,lang):return v.get(lang,'') if isinstance(v,dict) else str(v or '')
def tr(es,en,de):return dict(zip(LANGS,(es,en,de)))
WORDS={
 'title':tr('Manual de instalación y uso por perfiles','Installation and role-based user manual','Installations- und Benutzerhandbuch nach Profil'),
 'lead':tr('Desde la descarga hasta el trabajo diario: qué pulsar, qué comprobar y cuándo detenerse. Una guía para el administrador de Windows, la administración de RackClick, técnicos y usuarios con acceso a un cliente.','From download to daily work: what to click, what to verify and when to stop. A guide for the Windows operator, RackClick administrators, technicians and customer-scoped users.','Vom Download bis zur täglichen Arbeit: klicken, prüfen und bei Unklarheit stoppen. Für Windows-Betreiber, RackClick-Administration, Techniker und kundenspezifische Benutzer.'),
 'index':tr('Índice del manual','Manual contents','Inhaltsverzeichnis'),
 'search':tr('Buscar en los procedimientos','Search procedures','In Anleitungen suchen'),
 'searchHelp':tr('Por ejemplo: MFA, contraseña, bandeja, copia, puerto…','For example: MFA, password, shelf, backup, port…','Zum Beispiel: MFA, Passwort, Fachboden, Sicherung, Port…'),
 'profile':tr('Ver el recorrido de','Show the path for','Anleitungen anzeigen für'),
 'all':tr('Todos los perfiles','All profiles','Alle Profile'),
 'admin':tr('Administrador de RackClick','RackClick administrator','RackClick-Administrator'),
 'tech':tr('Técnico','Technician','Techniker'),
 'client':tr('Usuario de un cliente','Customer-scoped user','Kundenspezifischer Benutzer'),
 'operator':tr('Operador de Windows','Windows operator','Windows-Betreiber'),
 'before':tr('Antes de empezar','Before you start','Vor dem Start'),
 'where':tr('Dónde está','Where to go','Wo zu finden'),
 'steps':tr('Pasos y resultado esperado','Steps and expected results','Schritte und erwartete Ergebnisse'),
 'expect':tr('Debes comprobar:','Check:','Prüfen:'),
 'result':tr('Al terminar','When finished','Am Ende'),
 'limits':tr('Límites y errores que debes reconocer','Limits and errors to recognise','Grenzen und Fehler erkennen'),
 'sources':tr('Referencia técnica de este procedimiento','Technical reference for this procedure','Technische Referenz dieses Ablaufs'),
 'print':tr('Imprimir esta vista / PDF','Print this view / PDF','Diese Ansicht drucken / PDF'),
 'clear':tr('Limpiar filtros','Clear filters','Filter zurücksetzen'),
 'expand':tr('Desplegar capítulos visibles','Expand visible chapters','Sichtbare Kapitel öffnen'),
 'collapse':tr('Plegar capítulos','Collapse chapters','Kapitel schließen'),
 'zoom':tr('Ampliar imagen','Enlarge image','Bild vergrößern'),
 'close':tr('Cerrar imagen','Close image','Bild schließen'),
 'nav':tr('Mostrar / ocultar índice','Show / hide contents','Inhalt ein-/ausblenden'),
 'languages':tr('Idioma del manual','Manual language','Sprache des Handbuchs'),
 'skip':tr('Ir al contenido','Skip to content','Zum Inhalt springen'),
 'both':tr('Interfaz compartida; comprobar versión y permisos','Shared interface; check version and permissions','Gemeinsame Oberfläche; Version und Rechte prüfen'),
 'source51':tr('Fuentes 51 / funciones actuales','Source51 / current features','Quellstand51 / aktuelle Funktionen'),
 'native48':tr('Windows Online20 · esquema 48','Windows Online20 · schema 48','Windows Online20 · Schema48'),
 'native':tr('Windows / proveedor MFA nativo requerido','Windows / native MFA provider required','Windows / nativer MFA-Anbieter erforderlich'),
 'planned':tr('Pendiente o procedimiento restringido','Pending or restricted procedure','Ausstehendes oder eingeschränktes Verfahren'),
 'rolesNote':tr('Los perfiles de este índice son recorridos de lectura, no roles que concedan permisos. RackClick autoriza por capacidades y ámbitos. Crear una cuenta no le asigna clientes; un administrador de Windows no obtiene automáticamente acceso a RackClick. No existe aquí un portal de cliente separado.','The profiles in this index are reading paths, not permission-granting roles. RackClick authorises capabilities and scopes. Creating an account does not assign customers; a Windows administrator does not automatically gain RackClick access. There is no separate customer portal here.','Die Profile sind Lesepfade, keine Rechte-Rollen. RackClick prüft Fähigkeiten und Geltungsbereiche. Ein neues Konto erhält keine Kunden; Windows-Administratoren erhalten nicht automatisch RackClick-Zugriff. Ein separates Kundenportal ist nicht Bestandteil.'),
 'versionsNote':tr('Dos recorridos distintos: el instalador Windows Online20 publicado conserva esquema 48; las fuentes actuales usan 51. La demo de fuentes carga 50 clientes nuevos por ejecución y desactiva MFA. Las funciones exclusivas del 51 no aparecen por descargar el ZIP 20. Las imágenes indican su origen; no prueban una instalación nueva.','Two distinct paths: the published Windows Online20 installer remains schema 48; current sources use 51. The source demo creates 50 customers per run and disables MFA. Source51-only features are not added by downloading ZIP 20. Image provenance is stated; it does not certify a new installation.','Zwei getrennte Wege: Windows Online20 bleibt Schema48, die aktuellen Quellen verwenden 51. Die Quelldemo erstellt je Start 50 Kunden und deaktiviert MFA. Funktionen nur für51 sind nicht automatisch im ZIP 20. Die Bildherkunft ist angegeben; Bilder belegen keine neue Installation.'),
 'safety':tr('Nunca publiques el archivo de acceso privado, contraseñas, QR, secreto TOTP, códigos de recuperación, cookies, claves o copias con datos reales. Las capturas MFA se toman antes de mostrar material secreto. Los comandos de esta página se muestran para copiar: el manual nunca los ejecuta.','Never publish private access files, passwords, QR codes, TOTP seeds, recovery codes, cookies, keys or real customer backups. MFA screenshots are taken before secret material appears. Commands are shown for copying: this manual never executes them.','Private Zugangsdaten, Passwörter, QR-Codes, TOTP-Geheimnisse, Wiederherstellungscodes, Cookies, Schlüssel und echte Kundenbackups niemals veröffentlichen. MFA-Bilder zeigen keine Geheimnisse. Befehle werden nur angezeigt; das Handbuch führt sie niemals aus.'),
 'annex':tr('Anexo: 302 referencias funcionales RC10','Appendix:302 RC10 functional references','Anhang:302 funktionale RC10-Referenzen'),
 'annexNote':tr('Catálogo comparativo histórico, con nombres originales en español. Es un índice de referencias, no una declaración de que todas estén instaladas o ensayadas en tu servidor. La disponibilidad vigente se explica en cada capítulo y en el plan numerado. No añade puntos de cierre.','Historical comparison catalogue, with original Spanish names. This is a reference index, not a claim that every action is installed or tested on your server. Current availability is described in the chapters and numbered plan. It adds no closure points.','Historischer Vergleichskatalog mit spanischen Originalnamen. Referenzindex, kein Nachweis, dass jede Aktion installiert oder geprüft ist. Den aktuellen Umfang beschreiben die Kapitel und der nummerierte Plan. Keine zusätzlichen Abschlusspunkte.'),
 'imageGuide':tr('Aplicación real · demo de fuentes51 ·02.12.2026 · MFA desactivado; datos sintéticos. Las flechas numeradas ya forman parte de la captura documental.','Real application · source-demo51 ·2 December 2026 · MFA disabled; synthetic data. Numbered arrows are documentation annotations.','Echte Anwendung · Quelldemo51 ·02.12.2026 · MFA deaktiviert; synthetische Daten. Nummerierte Pfeile sind Dokumentationshinweise.'),
 'imageMfa':tr('Interfaz real del ensayo F11 ·16.11.2026 · Edge/Kestrel/PostgreSQL17.11, proveedor MFA sintético de prueba. No es el servicio Windows ni una activación de MFA en Demo51. PNG original conservado; indicaciones SVG superpuestas en este manual.','Real F11 test interface ·16 November 2026 · Edge/Kestrel/PostgreSQL17.11, synthetic test MFA provider. Not the Windows service or MFA activation in Demo51. Original PNG retained; SVG annotations added by this manual.','Echte F11-Testoberfläche ·16.11.2026 · Edge/Kestrel/PostgreSQL17.11 mit synthetischem MFA-Testanbieter. Kein Windows-Dienst oder MFA-Aktivierung der Quelldemo51. Original-PNG unverändert, Hinweise als SVG darüber.'),
 'imageRoles':tr('Aplicación real · fuentes51 ·02.12.2026 · usuarios/grupos fabricados mediante SQL sólo en un laboratorio nuevo con50clientes. MFA desactivado; no se envió el formulario de alta ni un comando de inventario. No acredita instalación Windows ni alta de cuentas mediante GUI.','Real application · source51 ·2 December 2026 · users/groups prepared by SQL only in a newlaboratory with 50 customers. MFA disabled; no account-creation form or inventory command was submitted. Not a Windows installation or GUI account-creation test.','Echte Anwendung · Quellen51 ·02.12.2026 · Benutzer/Gruppen nur per SQL in einem neuenLabor mit 50 Kunden vorbereitet. MFA deaktiviert; weder Kontoformular noch Inventarbefehl abgesendet. Kein Windows-Installations- oder GUI-Kontoanlagetest.'),
 'mfaContext':tr('Esta verificación aparece anidada durante una reautenticación con un borrador pendiente. El primer acceso puede mostrar el mismo componente sin ese fondo.','This verification is nested during reauthentication with an existing draft. Initial login can show the same component without that background.','Diese Prüfung erscheint bei erneuter Anmeldung über einem offenen Entwurf. Die Erstanmeldung kann dieselbe Komponente ohne diesen Hintergrund zeigen.'),
 'footer':tr('Manual técnico de una candidata en desarrollo. No concede permisos ni sustituye un backup, una prueba de recuperación o la aceptación final. Cierre restante 55,07/100 sin crédito nuevo por documentación.','Technical manual for a development candidate. It does not grant permissions or replace a backup, recovery test or final acceptance. Remaining-work closure 55.07/100, with no credit for documentation.','Technisches Handbuch eines Entwicklungskandidaten. Keine Rechtevergabe, kein Ersatz für Backup, Wiederherstellungstest oder Endabnahme. Abschlussindex 55,07/100, ohne neue Punkte für Dokumentation.'),
}
GROUPS={'install-operations':tr('Instalación y operación','Installation and operation','Installation und Betrieb'),'admin-security':tr('Administración y MFA','Administration and MFA','Administration und MFA'),'inventory-roles':tr('Técnico, cliente e inventario','Technician, customer and inventory','Techniker, Kunde und Inventar')}
def language_spans(values,tag='span',cls=''):
 return ''.join(f'<{tag} data-lang="{l}" lang="{l}"'+(' hidden' if l!='es' else '')+(f' class="{cls}"' if cls else '')+'>'+rich(text(values,l))+f'</{tag}>' for l in LANGS)
def label_options():
 return ''.join('<option value="'+role+'" '+ ' '.join('data-label-'+l+'="'+esc(WORDS[key][l])+'"' for l in LANGS)+'>'+esc(WORDS[key]['es'])+'</option>' for role,key in [('', 'all'),('operator','operator'),('admin','admin'),('tech','tech'),('client','client')])
def safe_path(v):
 if not isinstance(v,str) or not v or '\\' in v or v.startswith(('/', 'http:','https:','file:','data:')):raise ValueError('relative_path_required')
 p=(DOC/v).resolve();assert p.is_relative_to(ROOT) and p.is_file(),v;return p
def source_link(v):
 path=v['path'];assert isinstance(path,str) and not path.startswith(('/', '.local')) and '\\' not in path
 assert (ROOT/path.split('#')[0]).is_file(),path
 return 'https://github.com/was-car/RackClick/blob/main/'+path
def list_html(values):return '<ul>'+''.join('<li>'+rich(v)+'</li>' for v in values)+'</ul>'
def overlays(kind,uid):
 pts={'login':[(640,421,475,370),(640,510,900,450),(640,570,480,665)],'enroll':[(640,458,915,375),(640,520,920,590),(620,580,355,690)],'verify':[(640,382,900,300),(640,516,355,470),(640,570,920,635)]}[kind]
 parts=[f'<svg class="annotation" viewBox="0 0 1280 900" aria-hidden="true"><defs><marker id="arrow-{uid}" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M0 0L10 5L0 10Z" fill="#d71920"/></marker></defs>']
 for i,(x,y,cx,cy) in enumerate(pts,1):parts.extend([f'<path d="M{cx} {cy} L{x} {y}" stroke="white" stroke-width="8" fill="none"/>',f'<path d="M{cx} {cy} L{x} {y}" stroke="#d71920" stroke-width="4" fill="none" marker-end="url(#arrow-{uid})"/>',f'<circle cx="{cx}" cy="{cy}" r="22" fill="white" stroke="#d71920" stroke-width="4"/><text x="{cx}" y="{cy+8}" text-anchor="middle" fill="#b50d16" font-size="27" font-weight="bold" font-family="system-ui">{i}</text>'])
 return ''.join(parts)+'</svg>'
def image_html(item,lang,uid):
 path=text(item.get('paths',item.get('path')),lang);p=safe_path(path)
 alt=text(item.get('alt',item.get('caption',tr('Captura de la interfaz','Interface screenshot','Bildschirmaufnahme'))),lang)
 caption=text(item.get('caption',alt),lang);kind=item.get('kind');overlay=overlays(kind,uid) if kind in ('login','enroll','verify') else ''
 provenance=WORDS['imageMfa' if kind else 'imageGuide'][lang] if 'guide51/' in path or kind else text(item.get('provenance',tr('Captura histórica de laboratorio con datos sintéticos; comprobar versión y permisos.','Historical synthetic laboratory screenshot; check version and permissions.','Historische Laboraufnahme mit synthetischen Daten; Version und Rechte prüfen.')),lang)
 if path.startswith(('images/01-admin-create-','images/02-technician-rack-','images/03-client-rack-')):provenance=WORDS['imageRoles'][lang]
 legends={'login':tr(['Usuario de RackClick.','Contraseña de esa cuenta, nunca la de Windows por asumir que son iguales.','Iniciar sesión; el factor activo puede pedir una verificación posterior.'],['RackClick username.','Account password; do not assume it is the Windows password.','Sign in; an active factor can require the next verification.'],['RackClick-Benutzername.','Kontopasswort; nicht automatisch das Windows-Passwort.','Anmelden; ein aktiver Faktor kann einen weiteren Schritt erfordern.']), 'enroll':tr(['Configurar el autenticador; el siguiente paso muestra material privado sólo en tu equipo.','Volver al inicio limpia este formulario, no habilita una sesión sin MFA.','El desafío caduca; una nueva contraseña aceptada crea otro.'],['Set up the authenticator; the next step shows private material only on your computer.','Returning to login clears this form; it does not bypass MFA.','The challenge expires; accepting a password again creates a new one.'],['Authenticator einrichten; private Daten erscheinen erst im nächsten Schritt.','Zurück zur Anmeldung leert das Formular und umgeht MFA nicht.','Die Challenge läuft ab; eine neue Anmeldung erzeugt eine neue.']), 'verify':tr(['Seis cifras actuales del autenticador.','Verificar para completar este acceso.','Perdí mi autenticador abre la recuperación, con sus controles.'],['Current six-digit authenticator code.','Verify to complete this access.','Lost authenticator opens the controlled recovery flow.'],['Aktueller sechsstelliger Authenticator-Code.','Prüfen, um den Zugriff abzuschließen.','Verlorener Authenticator öffnet die kontrollierte Wiederherstellung.'])}
 legend='<ol class="legend">'+''.join('<li>'+rich(v)+'</li>' for v in legends[kind][lang])+'</ol>' if kind in legends else ''
 if kind=='verify':provenance+=' '+WORDS['mfaContext'][lang]
 data=p.read_bytes();assert data.startswith(b'\x89PNG\r\n\x1a\n'),path;width,height=struct.unpack('>II',data[16:24])
 return '<figure class="figure"><button type="button" class="zoom" aria-label="'+esc(WORDS['zoom'][lang])+'"><img src="'+esc(path)+'" alt="'+esc(alt)+'" width="'+str(width)+'" height="'+str(height)+'" loading="lazy" decoding="async">'+overlay+'</button><figcaption><strong>'+rich(caption)+'</strong>'+legend+'<span class="provenance">'+rich(provenance)+'</span></figcaption></figure>'
def auto_images(chapter):
 # Images are evidence of the displayed interface, not proof of every procedure.
 ident=chapter['id'];title=chapter['title']['es'].casefold();items=[]
 if ident=='adm-access':items=[dict(paths={l:f'images/mfa-login-{l}.png' for l in LANGS},kind='login',caption=tr('Acceso a RackClick con una cuenta propia','Sign in to RackClick with your own account','Mit eigenem Konto bei RackClick anmelden'))]
 if ident in ('adm-users-create','adm-groups-create','adm-user-memberships','adm-grants','adm-effective'):
  items=[dict(paths={l:f'images/01-admin-create-{l}.png' for l in LANGS},caption=tr('Vista de administrador: 1 navegación Crear cuenta; 2 campos nuevos vacíos; 3 botón Crear usuario sin ejecutarlo. La imagen orienta sobre la navegación común; no muestra las otras operaciones de este capítulo.','Administrator view:1 Create account navigation;2 empty new-account fields;3 Create user button without submitting. This image locates shared navigation; it does not show the other operations in this chapter.','Adminansicht:1 Konto anlegen in der Navigation;2 leere neue Kontofelder;3 Benutzer anlegen ohne Ausführung. Das Bild zeigt die gemeinsame Navigation, nicht die weiteren Vorgänge dieses Kapitels.'))]
 if ident.startswith('client-'):
  items=[dict(paths={l:f'images/03-client-rack-{l}.png' for l in LANGS},caption=tr('Ejemplo real de lector acotado: 1 rack del único cliente visible; 2 sus caras; 3 edición deshabilitada. Este grupo de laboratorio sólo concede lectura/exportación a ese cliente.','Real scoped-reader example:1 rack for the only visible customer;2 rack faces;3 editing disabled. This laboratory group grants only read/export for that customer.','Echtes Beispiel eines eingeschränkten Lesers:1 Rack des einzigen sichtbaren Kunden;2 Seiten;3 Bearbeiten deaktiviert. Diese Laborgruppe gewährt nur Lesen/Export für diesen Kunden.'))]
 if ident.startswith('tech-'):
  items=[dict(paths={l:f'images/02-technician-rack-{l}.png' for l in LANGS},caption=tr('Ejemplo real de técnico acotado: 1 rack de su cliente; 2 sus caras; 3 edición habilitada por sus capacidades. No tiene navegación administrativa ni acceso a los otros 49 clientes.','Real scoped-technician example:1 customer rack;2 rack faces;3 editing enabled by granted capabilities. There is no administrative navigation or access to the other 49 customers.','Echtes Beispiel eines eingeschränkten Technikers:1 Kundenrack;2 Seiten;3 Bearbeiten durch gewährte Rechte. Keine Adminnavigation und kein Zugriff auf die übrigen 49 Kunden.'))]
 if ident.startswith('mfa-'):
  kind='enroll' if any(s in title for s in ['enrol','configur','activar','habilitar']) else 'verify' if any(s in title for s in ['verifica','inici','recupera','autenticador']) else None
  if kind:items=[dict(paths={l:f'images/mfa-{kind}-{l}.png' for l in LANGS},kind=kind,caption=tr('Referencia de la interfaz MFA, sin material secreto','MFA interface reference without secret material','MFA-Oberfläche ohne geheime Daten'))]
 if not items and ident.startswith(('inv-','tech-','client-')):
  flow='06-global-preview' if 'global' in title else '05-inventory-backups' if any(s in title for s in ['copia','backup','exporta','restaura']) else '03-catalogue' if any(s in title for s in ['catálog','plantilla','modelo']) else '04-ports' if any(s in title for s in ['cable','puerto','poe','conector','reconex']) else '02-rack' if any(s in title for s in ['rack','montaj','bandej','cara']) else '01-clients' if any(s in title for s in ['cliente','naveg','jerarqu']) else None
  if flow:items=[dict(paths={l:f'../images/guide51/{flow}-{l}.png' for l in LANGS},caption=tr('Ejemplo de referencia; sigue los pasos y permisos del capítulo','Reference example; follow this chapter’s steps and permissions','Referenzbeispiel; Schritte und Rechte dieses Kapitels beachten'))]
 return items
def chapter_html(c,position,by_id):
 body=[];images=chapter_images(c)
 for l in LANGS:
  parts=[f'<div class="chapter-content" data-lang="{l}" lang="{l}"'+(' hidden' if l!='es' else '')+'>',f'<p class="lead">{rich(c["summary"][l])}</p>',f'<div class="meta"><span class="badge'+(' amber' if c['edition']=='planned' else '')+'">'+esc(WORDS[c['edition']][l])+'</span>'+''.join('<span class="badge green">'+esc(WORDS[r][l])+'</span>' for r in c['roles'])+'</div>',f'<p class="where"><strong>{esc(WORDS["where"][l])}:</strong> {rich(c["where"][l])}</p>']
  if c['prerequisites'][l]:parts += ['<h3>'+esc(WORDS['before'][l])+'</h3>',list_html(c['prerequisites'][l])]
  parts += ['<h3>'+esc(WORDS['steps'][l])+'</h3><ol class="step-list">']
  for step in c['steps'][l]:parts += ['<li><strong>'+rich(step['action'])+'</strong><p class="expect"><strong>'+esc(WORDS['expect'][l])+'</strong> '+rich(step['expect'])+'</p></li>']
  parts += ['</ol>']
  for j,command in enumerate(c.get('commands',[])):
   code_id=f'code-{c["id"]}-{l}-{j}';parts += ['<div class="command-head"><h3>'+rich(text(command['label'],l))+'</h3><button type="button" class="copy" data-code="'+code_id+'">Copiar</button></div><pre><code id="'+code_id+'">'+esc(command['text'])+'</code></pre>']
  for j,item in enumerate(images):parts.append(image_html(item,l,c['id']+'-'+l+'-'+str(j)))
  if c['results'][l]:parts += ['<h3>'+esc(WORDS['result'][l])+'</h3>',list_html(c['results'][l])]
  if c['limits'][l]:parts += ['<div class="note warn"><h3>'+esc(WORDS['limits'][l])+'</h3>'+list_html(c['limits'][l])+'</div>']
  if c.get('related'):
   parts += ['<p>'+esc(tr('Continúa con:','Continue with:','Weiter mit:')[l])+' '+ ' · '.join('<a href="#'+esc(r)+'" data-chapter-link="'+esc(r)+'">'+rich(by_id[r]['title'][l])+'</a>' for r in c['related'])+'</p>']
  parts += ['<details><summary>'+esc(WORDS['sources'][l])+'</summary><ul class="source-list">']
  for source in c['sources']:parts += ['<li><a href="'+esc(source_link(source))+'">'+esc(source['path'])+'</a> · '+rich(text(source.get('note',''),l))+'</li>']
  parts += ['</ul></details></div>'];body.extend(parts)
 return f'<article class="chapter" id="{esc(c["id"])}" data-roles="{esc(" ".join(c["roles"]))}"><details'+(' open' if position==0 else '')+'><summary>'+language_spans({l:f'{position+1:02d}. '+c['title'][l] for l in LANGS},'h2')+'</summary><div class="body">'+''.join(body)+'</div></details></article>'
def chapter_images(c):
 images=c.get('images') or auto_images(c)
 if c.get('images') and c['id'].startswith(('client-','tech-')):
  images=images+auto_images(c)
 return images
def validate_chapters():
 chapters=[];groups=[]
 for filename in ['install-operations.json','admin-security.json','inventory-roles.json']:
  p=DOC/'content'/filename;v=json.loads(p.read_text('utf-8-sig'));assert isinstance(v,dict) and isinstance(v['chapters'],list),filename
  group=filename.removesuffix('.json')
  for c in v['chapters']:
   assert re.fullmatch(r'[a-z][a-z0-9-]+',c['id']),c['id'];assert c['roles'] and set(c['roles'])<=set(['admin','tech','client','operator']);assert c['edition'] in ['both','source51','native48','native','planned']
   for f in ['title','summary','where','prerequisites','steps','results','limits']:
    assert set(LANGS)<=set(c[f]),(c['id'],f)
   for l in LANGS:
    assert len(c['steps'][l])>=3,(c['id'],l)
    for step in c['steps'][l]:assert step['action'].strip() and step['expect'].strip()
    for f in ['prerequisites','results','limits']:assert isinstance(c[f][l],list)
   assert c['sources'],c['id']
   for s in c['sources']:source_link(s)
   chapters.append(c)
  groups.append((group,v['chapters']))
 assert len({c['id'] for c in chapters})==len(chapters)
 ids={c['id'] for c in chapters}
 for c in chapters:
  assert set(c.get('related',[]))<=ids,(c['id'],set(c.get('related',[]))-ids)
 return chapters,groups
def build():
 chapters,groups=validate_chapters();css=(Path(__file__).with_name('role_manual.css')).read_text('utf-8');js=(Path(__file__).with_name('role_manual.js')).read_text('utf-8')
 h=lambda s:base64.b64encode(hashlib.sha256(s.encode()).digest()).decode()
 head='<meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><meta name="color-scheme" content="light"><meta name="referrer" content="no-referrer"><meta http-equiv="Content-Security-Policy" content="default-src &apos;none&apos;; img-src &apos;self&apos; data:; style-src &apos;sha256-'+h(css)+'&apos;; script-src &apos;sha256-'+h(js)+'&apos;; connect-src &apos;none&apos;; base-uri &apos;none&apos;; form-action &apos;none&apos;"><title>RackClick · Manual completo EN / DE / ES</title><style>'+css+'</style>'
 nav=''.join('<div data-nav-group><span class="nav-group">'+language_spans(GROUPS[key])+'</span>'+''.join('<a href="#'+esc(c['id'])+'" data-chapter-link="'+esc(c['id'])+'">'+language_spans(c['title'])+'</a>' for c in cs)+'</div>' for key,cs in groups)
 intro='<p class="eyebrow">RackClick · EN / DE / ES · 02.12.2026</p>'+language_spans(WORDS['title'],'h1')+language_spans(WORDS['lead'],'p','lead')+'<div class="meta"><span class="badge green">'+str(len(chapters))+' capítulos / chapters / Kapitel</span><span class="badge">Windows Online20 /48</span><span class="badge">Source /51</span><span class="badge">50 demo clients</span></div><div class="note">'+language_spans(WORDS['rolesNote'])+'</div><div class="note warn">'+language_spans(WORDS['versionsNote'])+'</div><div class="intro-grid">'
 for key,description in [('operator',tr('Preparar Windows, descargar, verificar e instalar; cuenta del servicio, CA, reinicio y copias.','Prepare Windows, download, verify and install; service account, CA, reboot and backups.','Windows vorbereiten, herunterladen, prüfen und installieren; Dienstkonto, CA, Neustart und Backups.')),('admin',tr('Crear accesos, organizar grupos y permisos, MFA, auditoría y restauración según versión.','Create access, organise groups and permissions, MFA, audit and version-specific restore.','Zugänge, Gruppen und Rechte organisieren, MFA, Audit und versionsabhängige Wiederherstellung.')),('tech',tr('Documentar infraestructura y cables; el cliente consulta o edita sólo lo expresamente permitido.','Document infrastructure and cables; customer users only read or edit what is explicitly granted.','Infrastruktur und Kabel dokumentieren; Kunden lesen oder bearbeiten nur ausdrücklich Erlaubtes.'))]:intro+='<div class="intro-card"><strong>'+language_spans(WORDS[key])+'</strong>'+language_spans(description,'p')+'</div>'
 intro+='</div><div class="note warn safety">'+language_spans(WORDS['safety'])+'</div>'
 if (DOC/'reference/index.html').is_file():
  intro+='<div class="note"><p>'+language_spans(tr('Referencia detallada de controles, campos, estados y opciones:','Detailed reference for controls, fields, states and options:','Detaillierte Referenz für Bedienelemente, Felder, Zustände und Optionen:'))+'</p><p><a href="reference/index.html?lang=es">Español</a> · <a href="reference/index.html?lang=en">English</a> · <a href="reference/index.html?lang=de">Deutsch</a></p><p>'+language_spans(tr('La matriz de referencia declara sus pendientes; no equivale a probar cada función ni modifica la instalación.','The reference matrix declares open items; it does not mean every feature was executed and does not change the installation.','Die Referenzmatrix nennt offene Punkte; sie belegt keine Ausführung jeder Funktion und verändert die Installation nicht.'))+'</p></div>'
 controls='<div class="filters"><div><label for="search">'+language_spans(WORDS['search'])+'</label><input id="search" type="search" name="manual-search" autocomplete="off" spellcheck="false" aria-describedby="search-help"><p id="search-help" class="counts">'+language_spans(WORDS['searchHelp'])+'</p></div><div><label for="role">'+language_spans(WORDS['profile'])+'</label><select id="role" name="manual-profile">'+label_options()+'</select></div></div><div class="top-controls"><button id="clear" type="button">'+language_spans(WORDS['clear'])+'</button><button id="expand" type="button">'+language_spans(WORDS['expand'])+'</button><button id="collapse" type="button">'+language_spans(WORDS['collapse'])+'</button></div><p id="count" class="counts" role="status" aria-live="polite"></p><p id="notice" class="counts" role="status" aria-live="polite"></p><p id="empty" class="empty" hidden></p>'
 actions=list(csv.DictReader((ROOT/'docs/TRAZABILIDAD-RC10-MAESTRA.csv').read_text('utf-8-sig').splitlines(),delimiter=';'));assert len(actions)==302
 appendix='<section class="annex"><details><summary>'+language_spans(WORDS['annex'])+'</summary>'+language_spans(WORDS['annexNote'],'p')+'<div class="table-wrap"><table><caption>RC10 ·302 · referencias / references / Referenzen</caption><thead><tr><th scope="col">ID</th><th scope="col">Acción / Action / Aktion</th><th scope="col">Área / Area / Bereich</th><th scope="col">Resultado / Result / Ergebnis</th><th scope="col">Estado comparativo histórico / Historical comparison</th></tr></thead><tbody>'+''.join('<tr>'+''.join('<td>'+esc(row[key])+'</td>' for key in ['ID RC10','Acción','Área','Resultado responsable','Estado comparativo'])+'</tr>' for row in actions)+'</tbody></table></div></details></section>'
 footer='<footer>'+language_spans(WORDS['footer'],'p')+'<p><a href="https://github.com/was-car/RackClick">GitHub · RackClick</a> · <a href="https://github.com/was-car/RackClick/blob/main/docs/PLAN-PENDIENTES-NUMERADO.md">Plan numerado / Numbered plan / Nummerierter Plan</a> · <a href="COVERAGE.json">Cobertura documental / Documentation coverage</a></p></footer>'
 by_id={c['id']:c for c in chapters}
 page='<!doctype html><html lang="es"><head>'+head+'</head><body><a class="skip" href="#main">'+language_spans(WORDS['skip'])+'</a><header class="top"><a class="brand" href="#main">Rack<span>Click</span> · Manual</a><div class="top-controls"><button id="toggle-nav" type="button" class="mobile-nav" aria-controls="manual-nav" aria-expanded="true">'+language_spans(WORDS['nav'])+'</button><label for="language">'+language_spans(WORDS['languages'])+'</label><select id="language" name="manual-language"><option value="es">Español</option><option value="en">English</option><option value="de">Deutsch</option></select><button id="print" type="button">'+language_spans(WORDS['print'])+'</button></div></header><div class="layout"><aside class="sidebar" id="manual-nav"><nav aria-label="Manual"><h2>'+language_spans(WORDS['index'])+'</h2>'+nav+'</nav></aside><main id="main">'+intro+controls+''.join(chapter_html(c,i,by_id) for i,c in enumerate(chapters))+appendix+footer+'</main></div><dialog id="image-dialog" aria-labelledby="zoom-title"><div class="dialog-top"><p id="zoom-title"></p><button id="close-zoom" type="button">Cerrar</button></div><div class="zoom-stage" id="zoom-stage"><img id="zoom-image" alt=""></div></dialog><script>'+js+'</script></body></html>\n'
 image_paths=set()
 for c in chapters:
  for image in chapter_images(c):
   for l in LANGS:image_paths.add(text(image.get('paths',image.get('path')),l))
 coverage=dict(date='2026-12-02',languages=list(LANGS),chapterCount=len(chapters),stepsByLanguage={l:sum(len(c['steps'][l]) for c in chapters) for l in LANGS},chapters=[dict(id=c['id'],roles=c['roles'],edition=c['edition'],titles=c['title'],sourceCount=len(c['sources']),steps={l:len(c['steps'][l]) for l in LANGS}) for c in chapters],images=[dict(path=p,sha256=sha(safe_path(p))) for p in sorted(image_paths)],historicalRc10ReferenceActions=302,applicationOrVmChanged=False,qaPersonalAcceptanceClaimed=False,native51InstallerClaimed=False,mfaAvailableInSourceDemo=False,scope='Detailed documented workflows by capability and edition; historical302-action appendix is not a claim of all actions installed or newly tested.')
 return {'index.html':page.encode(),'COVERAGE.json':(json.dumps(coverage,ensure_ascii=False,indent=2)+'\n').encode()}
def main():
 parser=argparse.ArgumentParser(description=__doc__);mode=parser.add_mutually_exclusive_group(required=True);mode.add_argument('--write',action='store_true');mode.add_argument('--check',action='store_true');args=parser.parse_args();outputs=build();different=[]
 for name,data in outputs.items():
  p=DOC/name
  if args.write:p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(data)
  elif not p.is_file() or p.read_bytes()!=data:different.append(name)
 coverage=json.loads(outputs['COVERAGE.json']);print(json.dumps(dict(valid=not different,chapters=coverage['chapterCount'],steps=coverage['stepsByLanguage'],images=len(coverage['images']),different=different)));return int(bool(different))
if __name__=='__main__':raise SystemExit(main())
