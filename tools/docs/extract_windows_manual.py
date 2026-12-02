"""Pure documentation extraction/check; never imports or runs product operators.

Reuses the existing Windows20 manual and pinned current source. Source identity
does not attest that current scripts are byte-identical to the released ZIP20.
Only writes docs/manual/reference/windows-surface.json when --write is explicit.
"""
from pathlib import Path
import argparse
import hashlib
import json
import re

ROOT=Path(__file__).resolve().parents[2]
TARGET='docs/manual/reference/windows-surface.json'
UI='tools/windows/server-install/Show-RackClickInstaller.ps1'
SETUP='tools/windows/server-install/RackClick.Setup.ps1'
PANEL='tools/windows/server-install/Show-RackClickInstalledServer.ps1'
ONLINE='tools/windows/online-install20/Install-RackClickOnline.ps1'
CLEAN='tools/windows/server-reset/Start-RackClickCleanInstall.ps1'
PROG='development/server/src/RackClick.Server/Program.cs'
DOC='docs/INSTALACION20-PASO-A-PASO.md'
SERVER='development/server/src/RackClick.Server/'
DBVIEW='tools/windows/server-install/Show-RackClickDatabaseAccess.ps1'
RC9VIEW='tools/windows/server-install/Show-RackClickRc9RestoredAccess.ps1'
HERE='tools/windows/server-install/Start-RackClickHere.ps1'

def t(es,en,de):
    return {'es':es,'en':en,'de':de}

def availability(scope='currentSource',edition='current Windows source; Online20 bytes not compared'):
    return {'scope':scope,'edition':edition,'native20ByteMatch':False,'note':t(
        'Descripción de la fuente fijada; no demuestra que sus bytes estén en el ZIP20. Usar el procedimiento de la edición instalada.',
        'Description of pinned source; not proof its bytes are in ZIP20. Use the installed edition procedure.',
        'Beschreibung der festgelegten Quelle; kein Beleg für ihre Bytes in ZIP20. Verfahren der installierten Edition verwenden.')}

STOP=t('Conservar resultado y archivos. No repetir automáticamente, borrar parciales o ampliar permisos.',
       'Preserve output and files. Do not retry automatically, delete partials or broaden permissions.',
       'Ausgabe und Dateien erhalten. Nicht automatisch wiederholen, Teildaten löschen oder Rechte erweitern.')

def build(root=ROOT,source_overrides=None):
    sources={}
    def read(path):
        if path not in sources:
            location=root/path
            if not location.is_file():raise ValueError('Missing source: '+path)
            text=(source_overrides or {}).get(path)
            sources[path]=(location.read_text('utf-8-sig') if text is None else text).splitlines()
        return sources[path]
    def line(path,marker):
        found=[n+1 for n,text in enumerate(read(path)) if marker in text]
        if not found:raise ValueError('Missing documentary anchor: '+path+' / '+marker)
        return found[0]
    fields=[];actions=[];states=[];interfaces=[]
    def field(id,marker,label,meaning,validation,invalid,source=UI,scope='currentSource',generated=False):
        fields.append({'id':id,'source':source,'line':line(source,marker),'label':label,
            'meaning':meaning,'validation':validation,'invalid':invalid,'generated':generated,
            'availability':availability(scope)})
    def action(id,source,marker,label,what,result,first=None,scope='currentSource',**extra):
        first=first or t('Contrastar edición, contexto y permisos antes de usar este control.',
                        'Check edition, context and permissions before using this control.',
                        'Edition, Kontext und Berechtigungen vor Nutzung dieses Steuerelements prüfen.')
        actions.append({'id':id,'source':source,'line':line(source,marker),'label':label,'what':what,
            'steps':t([first['es'],'Realizar sólo la acción elegida y esperar su resultado.','Conservar el código/recibo; si es incierto, consultar antes de repetir.'],
                      [first['en'],'Perform only the chosen action and wait for its result.','Keep the code/receipt; query an uncertain outcome before repeating.'],
                      [first['de'],'Nur die gewählte Aktion ausführen und Ergebnis abwarten.','Code/Beleg erhalten; unklaren Ausgang vor Wiederholung abfragen.']),
            'result':result,'failure':STOP,'availability':availability(scope),**extra})
    def state(id,source,marker,label,meaning,nextstep,scope='currentSource'):
        states.append({'id':id,'source':source,'line':line(source,marker),'label':label,
            'meaning':meaning,'next':nextstep,'availability':availability(scope)})

    field('schemaVersion','$plan=[ordered]@{schemaVersion=1',
        t('Versión del plan (automática)','Plan version (automatic)','Planversion (automatisch)'),
        t('Formato JSON del plan, no versión de la base ni de RackClick. La GUI escribe 1.',
          'JSON plan format, not database or application version. The UI writes 1.',
          'JSON-Planformat, nicht Datenbank- oder Anwendungsversion. Die GUI schreibt 1.'),
        t('El broker exige exactamente las 15 claves previstas y schemaVersion=1.',
          'Broker requires exactly the expected15 keys and schemaVersion=1.',
          'Broker verlangt genau die erwarteten15 Schlüssel und schemaVersion=1.'),
        t('setup_plan_invalid: conservar el plan, no añadir claves a mano.',
          'setup_plan_invalid: keep the plan; do not add keys manually.',
          'setup_plan_invalid: Plan erhalten; keine Schlüssel manuell ergänzen.'),generated=True)
    field('id','$plan=[ordered]@{schemaVersion=1',
        t('Identificador de instalación (automático)','Installation identifier (automatic)','Installationskennung (automatisch)'),
        t('UUID nuevo que liga plan, rutas y recibos del intento; no copiarlo de otro servidor.',
          'Fresh UUID links plan, paths and receipts; do not copy it from another server.',
          'Neue UUID verbindet Plan, Pfade und Belege; nicht von anderem Server kopieren.'),
        t('GUID D canónico generado por la GUI y comprobado de nuevo por el broker.',
          'Canonical D-format GUID generated by UI and rechecked by broker.',
          'Kanonische GUID im D-Format, von GUI erzeugt und Broker erneut geprüft.'),
        t('setup_plan_id_invalid; no sustituir UUID de un intento ya empezado.',
          'setup_plan_id_invalid; do not replace an already started attempt UUID.',
          'setup_plan_id_invalid; UUID eines begonnenen Versuchs nicht ersetzen.'),generated=True)
    field('bindAddress','bindAddress=@(',
        t('IP de escucha del servidor','Server listening IP','Listener-IP des Servers'),
        t('IPv4 local a la que se enlaza RackClick. No asigna IP ni cambia la tarjeta Windows.',
          'Local IPv4 for RackClick binding. Does not assign IP or change the Windows adapter.',
          'Lokale IPv4 für RackClick. Weist keine IP zu und ändert keinen Windows-Adapter.'),
        t('IPv4 canónica no loopback, no0.* ni169.254.*; preflight comprueba asignación y disponibilidad.',
          'Canonical IPv4 excluding loopback,0.* and169.254.*; preflight checks assignment and availability.',
          'Kanonische IPv4 ohne Loopback,0.* und169.254.*; Vorprüfung prüft Zuweisung und Verfügbarkeit.'),
        t('invalid_bind_address / setup_bind_invalid. Consultar Get-NetIPAddress sin modificar la red.',
          'invalid_bind_address / setup_bind_invalid. Inspect Get-NetIPAddress without changing networking.',
          'invalid_bind_address / setup_bind_invalid. Get-NetIPAddress ohne Netzänderung prüfen.'))
    field('publicHost','publicHost=@(',
        t('Nombre DNS o IP para el navegador','DNS name or IP for browser','DNS-Name oder IP für Browser'),
        t('Nombre del origen HTTPS y certificado; debe resolver al servidor desde los clientes.',
          'Name in HTTPS origin and certificate; clients must resolve it to the server.',
          'Name im HTTPS-Ursprung und Zertifikat; Clients müssen ihn zum Server auflösen.'),
        t('DNS o IPv4, máximo253 caracteres, sin protocolo, puerto, ruta o espacios; UI y broker validan.',
          'DNS or IPv4, maximum253 characters, no scheme, port, path or spaces; UI and broker validate.',
          'DNS oder IPv4, höchstens253 Zeichen, ohne Protokoll, Port, Pfad oder Leerzeichen; GUI und Broker prüfen.'),
        t('invalid_public_host / setup_public_host_invalid. No usar URL completa ni ignorar TLS.',
          'invalid_public_host / setup_public_host_invalid. No complete URL; never ignore TLS errors.',
          'invalid_public_host / setup_public_host_invalid. Keine vollständige URL; TLS-Fehler nicht ignorieren.'))
    for id,label,meaning in [
        ('httpsPort',t('Puerto HTTPS','HTTPS port','HTTPS-Port'),
         t('Puerto web de usuarios; propuesta5443.','User web port; proposed5443.','Webport für Benutzer; Vorschlag5443.')),
        ('postgresPort',t('Puerto PostgreSQL local','Local PostgreSQL port','Lokaler PostgreSQL-Port'),
         t('Puerto privado de datos; propuesta55441. No es acceso web ni exige exponer PostgreSQL a LAN.',
           'Private database port; proposed55441. Not web access; no requirement to expose PostgreSQL to LAN.',
           'Privater Datenbankport; Vorschlag55441. Kein Webzugang; PostgreSQL muss nicht ins LAN freigegeben werden.'))]:
        field(id,id+'=@(',label,meaning,
            t('Entero1024–65535, libre y distinto del otro puerto. El preflight comprueba ocupación.',
              'Integer1024–65535, free and distinct from other port. Preflight checks availability.',
              'Ganzzahl1024–65535, frei und vom anderen Port verschieden. Vorprüfung prüft Belegung.'),
            t('invalid_https_port / invalid_postgres_port / setup_port_invalid / setup_ports_overlap; no detener procesos ajenos.',
              'invalid_https_port / invalid_postgres_port / setup_port_invalid / setup_ports_overlap; never stop unrelated processes.',
              'invalid_https_port / invalid_postgres_port / setup_port_invalid / setup_ports_overlap; keine fremden Prozesse stoppen.'))
    field('allowedSubnet','allowedSubnet=@(',
        t('Red autorizada (propuesta editable)','Allowed network (editable proposal)','Erlaubtes Netz (änderbarer Vorschlag)'),
        t('Rango desde el que se permite HTTPS. La propuesta/24 no detecta automáticamente tu política.',
          'Range allowed to access HTTPS. The/24 proposal does not detect your policy automatically.',
          'Für HTTPS erlaubter Bereich. Der/24-Vorschlag erkennt keine Richtlinie automatisch.'),
        t('Red IPv4 CIDR canónica /8–/32 que contenga bindAddress. Ejemplo documental:192.168.10.0/24 para escucha192.168.10.20.',
          'Canonical IPv4 CIDR network /8–/32 containing bindAddress. Documentary example:192.168.10.0/24 for listener192.168.10.20.',
          'Kanonisches IPv4-CIDR-Netz /8–/32 mit bindAddress. Dokumentationsbeispiel:192.168.10.0/24 für Listener192.168.10.20.'),
        t('La GUI sólo revisa forma inicial; el broker puede dar setup_subnet_not_canonical_or_not_local. No ampliar a Any.',
          'UI only checks initial form; broker may return setup_subnet_not_canonical_or_not_local. Do not broaden to Any.',
          'GUI prüft zunächst nur Form; Broker kann setup_subnet_not_canonical_or_not_local melden. Nicht auf Any erweitern.'))
    for id,label,meaning in [
        ('systemhaus',t('Nombre de Systemhaus','Systemhaus name','Systemhaus-Name'),
         t('Organización que administra clientes. Nombre de datos conservado sin traducir.',
           'Organisation managing customers. Data name is preserved without translation.',
           'Organisation zur Kundenverwaltung. Datenname bleibt unübersetzt.')),
        ('bootstrapUser',t('Administrador de RackClick','RackClick administrator','RackClick-Administrator'),
         t('Primer administrador web; distinto del operador Windows, cuenta de servicio y usuario SQL. No es campo de contraseña.',
           'First web administrator, distinct from Windows operator, service account and SQL user. Not a password field.',
           'Erster Webadministrator, getrennt von Windows-Bediener, Dienstkonto und SQL-Benutzer. Kein Passwortfeld.'))]:
        field(id,id+'=@(',label,meaning,
            t('Texto no vacío, hasta100 caracteres, sin controles ni comillas dobles.',
              'Nonempty text, at most100 characters, no controls or double quotes.',
              'Nicht leerer Text mit höchstens100 Zeichen, ohne Steuerzeichen oder doppelte Anführungszeichen.'),
            t('required_field_missing / setup_name_invalid. En recuperación, usuario ya existente se conserva y exige otro nombre.',
              'required_field_missing / setup_name_invalid. Recovery preserves an existing user and requires another name.',
              'required_field_missing / setup_name_invalid. Bei Wiederherstellung bleibt vorhandener Benutzer erhalten; anderen Namen wählen.'))
    field('serviceName','serviceName=@(',
        t('Nombre del servicio Windows','Windows service name','Windows-Dienstname'),
        t('Identifica el servicio de esta instancia, no el usuario del navegador.',
          'Identifies this instance service, not the browser user.',
          'Kennzeichnet Dienst dieser Instanz, nicht Browser-Benutzer.'),
        t('RackClick o RackClick-Recovery- seguido de8–32 hexadecimales minúsculos. Existente abre panel, no reinstala encima.',
          'RackClick or RackClick-Recovery- followed by8–32 lowercase hex characters. Existing service opens panel; never overwrite.',
          'RackClick oder RackClick-Recovery- mit8–32 kleinen Hex-Zeichen. Vorhandener Dienst öffnet Panel; nie überschreiben.'),
        t('setup_account_or_service_invalid; no usar nombre arbitrario ni parar otro servicio para liberar nombre.',
          'setup_account_or_service_invalid; no arbitrary name or stopping another service to free it.',
          'setup_account_or_service_invalid; kein beliebiger Name und kein fremder Dienst zum Freigeben stoppen.'))
    field('accountName','accountName=@(',
        t('Cuenta Windows estándar del servicio','Standard Windows service account','Windows-Standardkonto des Dienstes'),
        t('Cuenta local estándar con contraseña local generada; no hacerla administradora ni usarla como cuenta web.',
          'Standard local account with generated local password; never make it administrator or use for web login.',
          'Lokales Standardkonto mit erzeugtem Passwort; nicht zum Administrator machen oder für Webanmeldung nutzen.'),
        t('RackClickSvc con sufijo opcional de1–8 letras ASCII o dígitos; comprobar conflictos.',
          'RackClickSvc with optional1–8 ASCII-letter/digit suffix; check conflicts.',
          'RackClickSvc mit optionalem Suffix aus1–8 ASCII-Buchstaben/Ziffern; Konflikte prüfen.'),
        t('setup_account_or_service_invalid o conflicto. Conservar cuentas anteriores y no reutilizar credenciales.',
          'setup_account_or_service_invalid or conflict. Preserve older accounts; never reuse credentials.',
          'setup_account_or_service_invalid oder Konflikt. Frühere Konten erhalten; keine Zugangsdaten wiederverwenden.'))
    field('mode',"$modeLabel.Text='Modo'",
        t('Modo: New / Restore','Mode: New / Restore','Modus: New / Restore'),
        t('New crea instalación/base nuevas. Restore es recuperación PostgreSQL completa, distinta de JSON de inventario.',
          'New creates a fresh installation/database. Restore is full PostgreSQL recovery, distinct from inventory JSON.',
          'New erstellt neue Installation/Datenbank. Restore ist vollständige PostgreSQL-Wiederherstellung, getrennt von Inventar-JSON.'),
        t('Valor exacto New o Restore. En New, ambos campos backup vacíos. Online20/48 se documenta para New; Restore48 completo bloqueado.',
          'Exact New or Restore. New leaves both backup fields empty. Online20/48 is documented for New; full Restore48 blocked.',
          'Exakt New oder Restore. Bei New beide Sicherungsfelder leer. Online20/48 für New dokumentiert; vollständiges Restore48 gesperrt.'),
        t('setup_mode_or_trust_invalid / setup_new_backup_not_allowed. Opción visible no acredita compatibilidad.',
          'setup_mode_or_trust_invalid / setup_new_backup_not_allowed. Visible option does not establish compatibility.',
          'setup_mode_or_trust_invalid / setup_new_backup_not_allowed. Sichtbare Option belegt keine Kompatibilität.'),scope='currentSource')
    field('backupPath',"$backupLabel.Text='Carpeta del backup (Restore)'",
        t('Carpeta del backup (Restore)','Backup folder (Restore)','Sicherungsordner (Restore)'),
        t('Carpeta con manifest.json y data.dump PostgreSQL; no JSON de inventario ni ZIP instalador.',
          'Folder with PostgreSQL manifest.json and data.dump, not inventory JSON or installer ZIP.',
          'Ordner mit PostgreSQL-manifest.json und data.dump, nicht Inventar-JSON oder Installer-ZIP.'),
        t('Vacío en New. En Restore, directorio local existente sin redirecciones, compatible y con hash externo. Restore48 bloqueado.',
          'Empty for New. Restore needs an existing local directory without redirection, compatibility and external hash. Restore48 blocked.',
          'Bei New leer. Restore braucht vorhandenen lokalen Ordner ohne Umleitung, Kompatibilität und externen Hash. Restore48 gesperrt.'),
        t('restore_reference_required / setup_local_path_required / setup_reparse_not_allowed; conservar archivos.',
          'restore_reference_required / setup_local_path_required / setup_reparse_not_allowed; keep files.',
          'restore_reference_required / setup_local_path_required / setup_reparse_not_allowed; Dateien erhalten.'),scope='blocked48')
    field('backupManifestSha256',"$hashLabel.Text='SHA256 del manifiesto del backup'",
        t('SHA256 del manifiesto del backup','Backup manifest SHA256','SHA256 des Sicherungsmanifests'),
        t('Referencia independiente de manifest.json; no hash del dump o del ZIP instalador.',
          'Independent manifest.json reference; not the dump or installer ZIP hash.',
          'Unabhängige manifest.json-Referenz; nicht Dump- oder Installer-ZIP-Hash.'),
        t('64 dígitos hexadecimales; GUI normaliza minúsculas. Vacío en New. Dump se comprueba por separado.',
          '64 hexadecimal digits; UI lowercases. Empty for New. Dump verified separately.',
          '64 Hex-Ziffern; GUI normalisiert klein. Bei New leer. Dump getrennt geprüft.'),
        t('setup_backup_reference_required o hash distinto: parar. Hash recalculado del archivo recibido no autentica procedencia.',
          'setup_backup_reference_required or mismatch: stop. Rehashing a received file does not authenticate provenance.',
          'setup_backup_reference_required oder Abweichung: anhalten. Erneutes Hashen empfangener Datei authentifiziert Herkunft nicht.'),scope='blocked48')
    field('trustOnServer',"$trust.Text='Autorizar confianza",
        t('Autorizar CA en ESTE servidor','Trust CA on THIS server','CA auf DIESEM Server vertrauen'),
        t('Confianza en CA pública local para HTTPS. No distribuye confianza a otros PC ni permite compartir clave privada.',
          'Local public-CA trust for HTTPS. Does not distribute trust to other PCs or allow sharing private key.',
          'Vertrauen in lokale öffentliche CA für HTTPS. Verteilt kein Vertrauen an andere PCs und erlaubt keine private Schlüsselweitergabe.'),
        t('Boolean true requerido. Clientes remotos importan sólo CA pública tras verificar huella; no ignorar TLS.',
          'Boolean true required. Remote clients import only public CA after fingerprint checks; never ignore TLS.',
          'Boolean true erforderlich. Entfernte Clients importieren nur öffentliche CA nach Fingerabdruckprüfung; TLS nicht ignorieren.'),
        t('Sin marcar, GUI no continúa; setup_mode_or_trust_invalid en broker. Confianza TLS no es autorización de usuario.',
          'Unchecked, UI stops; broker returns setup_mode_or_trust_invalid. TLS trust is not user authorisation.',
          'Ohne Haken stoppt GUI; Broker meldet setup_mode_or_trust_invalid. TLS-Vertrauen ist keine Benutzerberechtigung.'))
    # More surfaces and closed CLI contracts are appended below.
    return assemble(root,read,line,field,action,state,fields,actions,states,interfaces,sources)

def assemble(root,read,line,field,action,state,fields,actions,states,interfaces,sources):
    field('clean.summary','$text=New-Object Windows.Forms.TextBox',
        t('Resumen de conservación (sólo lectura)','Preservation summary (read-only)','Erhaltungsübersicht (nur lesbar)'),
        t('Muestra carpetas anteriores, destinos de conservación y bloqueantes. No es un editor para cambiar rutas.',
          'Shows earlier folders, preservation destinations and blockers. Not an editor for changing paths.',
          'Zeigt frühere Ordner, Erhaltungsziele und Blocker. Kein Editor zum Ändern von Pfaden.'),
        t('Se genera desde el plan de namespace; revisar antes de Conservar anteriores e instalar.',
          'Generated from the namespace plan; review before Preserve previous installations and install.',
          'Aus Namespace-Plan erzeugt; vor Frühere Installationen erhalten und installieren prüfen.'),
        t('Si hay bloqueantes, no permite aplicar. Cancelar conserva; no modificar archivos para ocultar el bloqueante.',
          'Blockers prevent apply. Cancel preserves; do not edit files to hide a blocker.',
          'Blocker verhindern Anwendung. Abbruch erhält Zustand; keine Dateien zum Verbergen eines Blockers ändern.'),source=CLEAN)
    field('online.acceptDownloads',"Read-Host 'Confirmacion'",
        t('Confirmación ADQUIRIR','ADQUIRIR confirmation','Bestätigung ADQUIRIR'),
        t('Consentimiento explícito para adquirir dependencias oficiales con sus condiciones; no adopta producto ni permite borrar instalaciones.',
          'Explicit consent to acquire official dependencies under their terms; not product adoption or permission to delete installations.',
          'Ausdrückliche Zustimmung zum Bezug offizieller Abhängigkeiten; keine Produktabnahme oder Löschgenehmigung.'),
        t('Texto exacto ADQUIRIR al solicitarlo; la ruta no interactiva exige consentimiento explícito mediante su parámetro existente.',
          'Exact ADQUIRIR when prompted; noninteractive path needs explicit consent through its existing parameter.',
          'Bei Abfrage exakt ADQUIRIR; nichtinteraktiver Ablauf braucht ausdrückliche Zustimmung über vorhandenen Parameter.'),
        t('downloads_not_accepted; el manual no acepta por el usuario.',
          'downloads_not_accepted; documentation does not consent for the user.',
          'downloads_not_accepted; das Handbuch stimmt nicht für den Benutzer zu.'),source=ONLINE,scope='native20Documented')
    field('installed.managementSelection','$panelChoose=New-Object Windows.Forms.ComboBox',
        t('Instalación confirmada','Confirmed installation','Bestätigte Installation'),
        t('Selector de recibos: vincula servicio, cuenta, código protegido y manifiesto antes de habilitar botones.',
          'Receipt selector binds service, account, protected code and manifest before enabling buttons.',
          'Belegauswahl bindet Dienst, Konto, geschützten Code und Manifest vor Knopffreigabe.'),
        t('Sólo entradas validadas; contrastar URL, servicio e identidad, no parecido del nombre de carpeta.',
          'Validated entries only; check URL, service and identity, not similar folder names.',
          'Nur geprüfte Einträge; URL, Dienst und Identität prüfen, nicht ähnliche Ordnernamen.'),
        t('Sin recibo válido, botones deshabilitados y archivos conservados; no reinstalar encima.',
          'No valid receipt: buttons disabled and files retained; never reinstall over it.',
          'Ohne gültigen Beleg bleiben Knöpfe gesperrt und Dateien erhalten; nicht darüber installieren.'),source=PANEL)
    export='tools/windows/server-install/Export-RackClickServerBackup.ps1'
    field('export.destination','$exportDialog.Description=',
        t('Carpeta destino del backup exportado','Exported backup destination folder','Zielordner der exportierten Sicherung'),
        t('Carpeta local que recibirá un subdirectorio nuevo RackClick-Backups y el conjunto verificado.',
          'Local folder receiving a fresh RackClick-Backups subdirectory and verified set.',
          'Lokaler Ordner für neues RackClick-Backups-Unterverzeichnis und geprüftes Dateiset.'),
        t('NTFS local permitido, sin redirecciones ni sobrescritura; backup original permanece en su sitio.',
          'Allowed local NTFS, without redirection or overwrite; original backup stays in place.',
          'Erlaubtes lokales NTFS ohne Umleitung oder Überschreiben; ursprüngliche Sicherung bleibt erhalten.'),
        t('Cancelar devuelve export_cancelled. Un rechazo no autoriza borrar el destino o el backup original.',
          'Cancellation returns export_cancelled. Rejection never permits deleting destination or original backup.',
          'Abbruch liefert export_cancelled. Ablehnung erlaubt kein Löschen von Ziel oder ursprünglicher Sicherung.'),source=export)
    delegated=t('online_delegated sólo confirma lanzamiento de proceso nativo, installed=false; aún falta resultado de instalación y reinicio.',
                'online_delegated only confirms native process launch, installed=false; installation and reboot result still required.',
                'online_delegated bestätigt nur nativen Prozessstart, installed=false; Installation und Neustartergebnis fehlen noch.')
    action('online.launch',ONLINE,'function Invoke-OnlineInstall',
        t('INICIAR-RACKCLICK.cmd','INICIAR-RACKCLICK.cmd','INICIAR-RACKCLICK.cmd'),
        t('Comprueba host limpio, pins, privilegios y consentimiento; adquiere dependencias y delega en el asistente.',
          'Checks clean host, pins, privileges and consent; acquires dependencies and delegates to wizard.',
          'Prüft sauberen Host, Pins, Rechte und Zustimmung; bezieht Abhängigkeiten und übergibt an Assistenten.'),
        delegated,t('Verificar ZIP público y SHA256 externos; extraer en carpeta nueva y abrir como administrador.',
                    'Verify public ZIP and independent SHA256; extract to new folder and open as administrator.',
                    'Öffentliches ZIP und unabhängigen SHA256 prüfen; in neuen Ordner entpacken und als Administrator öffnen.'),scope='native20Documented')
    for mode,marker,code in [
        ('Check',"$RequestedMode -eq 'Check'",'online_checked'),
        ('Prepare',"code='online_prepared'",'online_prepared'),
        ('Install',"$RequestedMode -eq 'Install'",'online_delegated')]:
        action('online.mode.'+mode,ONLINE,marker,t('Modo Online20 '+mode,'Online20 mode '+mode,'Online20-Modus '+mode),
            t('Check valida; Prepare adquiere y prepara; Install además delega. No ejecutar el template con marcadores sin sustituir.',
              'Check validates; Prepare acquires and prepares; Install additionally delegates. Do not execute template with unreplaced markers.',
              'Check prüft; Prepare bezieht und bereitet vor; Install übergibt zusätzlich. Template mit nicht ersetzten Markern nicht ausführen.'),
            t(code+'; installed=false. No equivale a postboot_verified.',code+'; installed=false. Not postboot_verified.',code+'; installed=false. Nicht postboot_verified.'))
    action('online.acquire',ONLINE,'function Confirm-OnlineDownloads',
        t('Confirmar adquisición','Confirm acquisition','Bezug bestätigen'),
        t('Requiere ADQUIRIR; obtiene Python temporal y dependencias desde proveedores fijados, sin instalar SDK/Node/Python globales.',
          'Requires ADQUIRIR; obtains temporary Python and dependencies from pinned providers, without global SDK/Node/Python installation.',
          'Verlangt ADQUIRIR; bezieht temporäres Python und Abhängigkeiten von festgelegten Anbietern ohne globale SDK-/Node-/Python-Installation.'),
        t('Descarga y hashes válidos permiten preparar; rechazo preserva el estado.',
          'Valid download/hashes allow preparation; rejection preserves state.',
          'Gültige Downloads/Hashes erlauben Vorbereitung; Ablehnung erhält Zustand.'),scope='native20Documented')
    for id,marker,label,what,result in [
        ('clean.preserve',"$go.Text='Conservar anteriores e instalar'",
         t('Conservar anteriores e instalar','Preserve previous installations and install','Frühere Installationen erhalten und installieren'),
         t('Revisar el plan de conservación de carpetas. No borra bases ni reutiliza cuentas; bloqueantes impiden aplicar.',
           'Review folder preservation plan. No database deletion or account reuse; blockers prevent apply.',
           'Ordner-Erhaltungsplan prüfen. Keine Datenbanklöschung oder Kontowiederverwendung; Blocker verhindern Anwendung.'),
         t('Si se aplica conduce al formulario; no acredita instalación.',
           'Applying proceeds to the form; not proof of installation.',
           'Anwendung führt zum Formular; kein Installationsbeleg.')),
        ('clean.cancel',"$cancel.Text='Cerrar sin cambios'",
         t('Cerrar sin cambios','Close without changes','Ohne Änderungen schließen'),
         t('Cancelar esta decisión antes de empezar. No revierte intentos anteriores.',
           'Cancel this decision before starting. Does not roll back earlier attempts.',
           'Diese Entscheidung vor Beginn abbrechen. Setzt frühere Versuche nicht zurück.'),
         t('setup_reset_cancelled; con bloqueantes, setup_reset_blocked_preserved.',
           'setup_reset_cancelled; with blockers, setup_reset_blocked_preserved.',
           'setup_reset_cancelled; bei Blockern setup_reset_blocked_preserved.'))]:
        action(id,CLEAN,marker,label,what,result)
    ui=[
        ('install',"$install.Text='Revisar e instalar'",t('Revisar e instalar','Review and install','Prüfen und installieren'),
         t('Valida campos, presenta resumen y sólo tras confirmar crea plan privado y lanza broker.',
           'Validates fields, presents summary and only after confirmation creates private plan and launches broker.',
           'Prüft Felder, zeigt Überblick und erstellt erst nach Bestätigung privaten Plan und startet Broker.')),
        ('confirm',"'Revisar instalacion','YesNo'",t('Confirmar: Sí / No','Confirm: Yes / No','Bestätigen: Ja / Nein'),
         t('Sí inicia intento identificado; No vuelve sin crear ese plan. Revisar URL, red, servicio, cuenta y rutas.',
           'Yes begins identified attempt; No returns without creating that plan. Check URL, network, service, account and paths.',
           'Ja beginnt bestimmten Versuch; Nein kehrt ohne dessen Plananlage zurück. URL, Netz, Dienst, Konto und Pfade prüfen.')),
        ('open',"$open.Text='Abrir RackClick'",t('Abrir RackClick','Open RackClick','RackClick öffnen'),
         t('Abre URL HTTPS del intento confirmado; no crea usuarios ni confirma reinicio.',
           'Opens confirmed attempt HTTPS URL; no user creation or reboot confirmation.',
           'Öffnet HTTPS-URL des bestätigten Versuchs; keine Benutzeranlage oder Neustartbestätigung.')),
        ('access',"$access.Text='Acceso privado'",t('Acceso privado','Private access','Privater Zugang'),
         t('Abre panel de la misma instalación para acceso local privado; no genera nueva contraseña.',
           'Opens matching installation panel for private local access; does not generate a new password.',
           'Öffnet zugehöriges Installationspanel für privaten lokalen Zugang; erzeugt kein neues Passwort.')),
        ('verify',"$verify.Text='Verificar instalacion'",t('Verificar instalación','Verify installation','Installation prüfen'),
         t('Abre comprobación de la misma instancia; no simula un arranque nuevo.',
           'Opens checks for the same instance; does not simulate a new boot.',
           'Öffnet Prüfung derselben Instanz; simuliert keinen neuen Start.')),
        ('existing',"$existing.Text='Abrir servidor ya instalado'",t('Abrir servidor ya instalado','Open installed server','Installierten Server öffnen'),
         t('Abre selector de recibos existentes sin reinstalar ni cambiar contraseñas.',
           'Opens existing-receipt selector without reinstalling or changing passwords.',
           'Öffnet Auswahl vorhandener Belege ohne Neuinstallation oder Passwortänderung.'))]
    for key,marker,label,what in ui:
        action('setup.'+key,UI,marker,label,what,
            t('Resultado del mismo intento.95% o ventana abierta no significan aceptación del producto.',
              'Result belongs to the same attempt.95% or an open window is not product acceptance.',
              'Ergebnis gehört zu demselben Versuch.95% oder offenes Fenster sind keine Produktabnahme.'))
    panel=[
        ('Open','Abrir RackClick',t('Abrir RackClick','Open RackClick','RackClick öffnen'),
         t('Revalida recibo y abre publicOrigin; comprobar nombre y confianza HTTPS.',
           'Revalidates receipt and opens publicOrigin; check hostname and HTTPS trust.',
           'Prüft Beleg erneut und öffnet publicOrigin; Hostname und HTTPS-Vertrauen prüfen.')),
        ('Access','Acceso privado',t('Acceso privado','Private access','Privater Zugang'),
         t('Valida ACL y abre admin-login.json en Bloc de notas local. No fotografiar ni enviar contenido.',
           'Validates ACL and opens admin-login.json in local Notepad. Never photograph or send contents.',
           'Prüft ACL und öffnet admin-login.json lokal im Editor. Inhalt nicht aufnehmen oder senden.')),
        ('Verify','Verificar instalacion',t('Verificar instalación','Verify installation','Installation prüfen'),
         t('Test-RackClickServerAfterReboot comprueba nuevo boot, servicio automático, HTTPS y backup.',
           'Test-RackClickServerAfterReboot checks new boot, automatic service, HTTPS and backup.',
           'Test-RackClickServerAfterReboot prüft neuen Boot, automatischen Dienst, HTTPS und Backup.')),
        ('Export','Exportar backup',t('Exportar backup','Export backup','Sicherung exportieren'),
         t('Abre exportador del código protegido de esa instalación; no es JSON de inventario del navegador.',
           'Opens that installation protected-code exporter; distinct from browser inventory JSON.',
           'Öffnet Export aus geschütztem Code dieser Installation; getrennt vom Browser-Inventar-JSON.'))]
    panel_results={
        'Open':t('Abre el navegador en la URL de esa instalación. Que aparezca una ventana no verifica servicio, sesión ni copia.',
                 'Opens this installation URL in the browser. A window opening does not verify service, session or backup.',
                 'Öffnet Installations-URL im Browser. Ein Fenster bestätigt weder Dienst noch Sitzung oder Backup.'),
        'Access':t('Abre localmente el archivo privado validado. No genera ni cambia credenciales y no acredita salud del servicio.',
                   'Locally opens the validated private file. Does not generate/change credentials or verify service health.',
                   'Öffnet geprüfte private Datei lokal. Erzeugt/ändert keine Zugangsdaten und prüft keinen Dienstzustand.'),
        'Verify':t('La verificación del mismo intento exige exit0 y postboot_verified, con contrato y arranque correspondientes. No es adopción.',
                   'Verification of the same attempt requires exit0 and postboot_verified with matching contract and boot. Not adoption.',
                   'Prüfung desselben Versuchs erfordert Exit0 und postboot_verified mit passendem Vertrag und Boot. Keine Abnahme.'),
        'Export':t('Sólo lanza el exportador hijo. Puede devolver export_failed u otro fallo concreto, o export_cancelled (salida0, success=false, sin copia ni recibo administrativo). Una copia export_complete exige contrastar archivos, huella y recibo guardado; no es verificación tras reinicio. Un aviso tardío contradictorio conserva la incertidumbre.',
                   'Only starts the child exporter. It may return export_failed or a specific failure, or export_cancelled (exit0, success=false, no copy and no administrative receipt). An export_complete copy requires files, digest and saved receipt verification; not a post-reboot check. A contradictory late warning leaves uncertainty.',
                   'Startet nur Export-Kindprozess. Möglich sind export_failed/konkreter Fehler oder export_cancelled (Exit0, success=false, keine Kopie/kein Verwaltungsbeleg). Bei export_complete Dateien, Prüfsumme und gespeicherten Beleg prüfen; keine Neustartprüfung. Widersprüchliche späte Warnung lässt Ungewissheit bestehen.')}
    for key,literal,label,what in panel:
        action('installed.'+key.lower(),PANEL,"$panel"+key+".Text='"+literal+"'",label,what,
            panel_results[key],
            t('Seleccionar recibo válido y contrastar URL, servicio e identidad antes de pulsar.',
              'Select a valid receipt and check URL, service and identity before clicking.',
              'Gültigen Beleg wählen und vor Klick URL, Dienst und Identität prüfen.'))
    export='tools/windows/server-install/Export-RackClickServerBackup.ps1'
    action('backup.export-folder',export,'$exportDialog.Description=',
        t('Elegir carpeta / cancelar','Choose folder / cancel','Ordner wählen / abbrechen'),
        t('Elegir NTFS local permitido; crea destino nuevo bajo RackClick-Backups con manifest.json y data.dump, más SHA256 externo del manifiesto.',
          'Choose allowed local NTFS; creates new RackClick-Backups destination with manifest.json and data.dump plus external manifest SHA256.',
          'Erlaubtes lokales NTFS wählen; erstellt neues RackClick-Backups-Ziel mit manifest.json und data.dump sowie externem Manifest-SHA256.'),
        t('export_cancelled sale0 con success=false: no es una copia. export_complete se fija antes de escribir el recibo administrativo; según la fuente, un fallo tardío puede dejar salida0 y un aviso contradictorio. Un exit0 aislado no basta: comprobar copia, SHA256 y recibo guardado. Inferencia estática, no fallo reproducido. Original conservado; no prueba recuperación completa ni custodia MFA.',
          'export_cancelled exits0 with success=false: not a backup. export_complete is set before writing the administrative receipt; source indicates a late failure could leave exit0 with a contradictory warning. Exit0 alone is insufficient: verify copy, SHA256 and saved receipt. Static inference, not a reproduced failure. Original retained; no proof of full recovery or MFA custody.',
          'export_cancelled beendet mit0 und success=false: kein Backup. export_complete wird vor administrativem Beleg gesetzt; laut Quelle kann später Fehler Exit0 mit widersprüchlicher Warnung hinterlassen. Exit0 allein genügt nicht: Kopie, SHA256 und gespeicherten Beleg prüfen. Statische Ableitung, kein reproduzierter Fehler. Original bleibt; kein Beleg vollständiger Wiederherstellung/MFA-Verwahrung.'))
    # Exact current CLI modes; expanded contracts in interfaces, never filled input examples.
    append_cli(read,line,action,interfaces)
    append_operators(action)
    append_database_viewer(read,line,field,action,state)
    append_historical_windows(field,action,state)
    action('runtime.normal-host',PROG,'builder.Services.AddNativeShutdown',
        t('Servidor normal sin modo CLI de mantenimiento','Normal server without maintenance CLI mode','Normaler Server ohne Wartungs-CLI-Modus'),
        t('Construye el host con configuración explícita, conexión de ejecución restringida y proveedor MFA sólo si está habilitado/validado. No lanzar sobre una instalación existente desde este catálogo.',
          'Builds host with explicit configuration, restricted runtime connection and MFA provider only when enabled/validated. Do not start against an existing installation from this catalog.',
          'Baut Host mit expliziter Konfiguration, eingeschränkter Laufzeitverbindung und nur aktivem/geprüftem MFA-Provider. Nicht aus diesem Katalog gegen vorhandene Installation starten.'),
        t('HTTPS explícito en uso nativo; excepción HTTP sólo Development + loopback + opt-in. MFA inválido termina sin listener.',
          'Explicit HTTPS for native use; HTTP exception only Development + loopback + opt-in. Invalid MFA stops before listener.',
          'Explizites HTTPS im nativen Betrieb; HTTP-Ausnahme nur Development + Loopback + Opt-in. Ungültiges MFA stoppt vor Listener.'),
        scope='internalProtocol',
        configurationKeys=['PublicOrigin','DevelopmentLoopbackHttp','ConnectionStrings:RackClick','RackClick:FrontendPath',
                           'MfaKeyStore:Enabled','MfaKeyStore:InstancesRoot','MfaKeyStore:InstallationId'])
    append_states(state)
    # Validate that all15 setup keys,9 CLI modes and every form/panel pushbutton have an entry.
    text='\n'.join(read(SETUP))
    expected=re.search(r"\$expected=@\((.*?)\)",text).group(1)
    plan_keys=re.findall(r"'([^']+)'",expected)
    assert len(plan_keys)==15 and set(plan_keys)<={x['id'] for x in fields}
    flags=set(re.findall(r'args\.Contains\("(--[a-z-]+)"','\n'.join(read(PROG))))
    assert flags=={x['flag'] for x in interfaces} and len(flags)==9
    expected_buttons={}
    control_universe={
        UI:{'Button':{'install','open','access','verify','existing'},'TextBox':{'box','backup','backupHash'},'ComboBox':{'mode'},'CheckBox':{'trust'}},
        PANEL:{'Button':{'panelOpen','panelAccess','panelVerify','panelExport'},'TextBox':set(),'ComboBox':{'panelChoose'},'CheckBox':set()},
        CLEAN:{'Button':{'go','cancel'},'TextBox':{'text'},'ComboBox':set(),'CheckBox':set()},
        DBVIEW:{'Button':{'save','close'},'TextBox':{'box'},'ComboBox':{'selector'},'CheckBox':{'reveal'}},
        RC9VIEW:{'Button':{'open','close'},'TextBox':{'username','password'},'ComboBox':set(),'CheckBox':{'reveal'}},
        HERE:{'Button':{'connect'},'TextBox':set(),'ComboBox':{'instances','addresses'},'CheckBox':set()}}
    for source,kinds in control_universe.items():
        content='\n'.join(read(source))
        for kind,documented in kinds.items():
            observed=set(re.findall(r'\$(\w+)\s*=\s*New-Object\s+(?:System\.)?Windows\.Forms\.'+kind+r'\b',content))
            if observed!=documented:
                raise ValueError('Windows controls lack exact coverage: '+source+'/'+kind+' / '+repr(sorted(observed^documented)))
    ui_fields=re.search(r'\$fields=\[ordered\]@\{(.*?)\n\}', '\n'.join(read(UI)),re.S)
    if not ui_fields:raise ValueError('Installer editable-field dictionary missing')
    editable=re.findall(r'^\s*(\w+)\s*=\s*@\(',ui_fields.group(1),re.M)
    if len(editable)!=len(set(editable)) or not set(editable)<={f['id'] for f in fields if f['source']==UI and not f['generated']}:
        raise ValueError('Installer editable fields lack exact coverage')
    control_actions={
        UI:{'install':'setup.install','open':'setup.open','access':'setup.access','verify':'setup.verify','existing':'setup.existing'},
        PANEL:{'panelOpen':'installed.open','panelAccess':'installed.access','panelVerify':'installed.verify','panelExport':'installed.export'},
        CLEAN:{'go':'clean.preserve','cancel':'clean.cancel'},
        DBVIEW:{'save':'database.save','close':'database.close'},
        RC9VIEW:{'open':'rc9-access.open','close':'rc9-access.close'},
        HERE:{'connect':'here.connect'}}
    for source,mapping in control_actions.items():
        buttons=powershell_controls('\n'.join(read(source)),'Button')
        # Enumerate first, then require a documented contract for EVERY control.
        # Unknown controls are a failed coverage gate, never filtered away.
        if set(buttons)!=set(mapping):
            raise ValueError('Undocumented or removed Windows buttons: '+source+' / '+repr(sorted(set(buttons)^set(mapping))))
        for control,literal in buttons.items():
            if not any(x['source']==source and x['id']==mapping[control] for x in actions):
                raise ValueError('Missing Windows button contract: '+source+' / '+control)
        expected_buttons[source]=list(buttons.values())
    for entry in fields:
        if entry['id'] in plan_keys:
            entry['validationSource']={'source':SETUP,'line':line(SETUP,"function Read-SetupPlan")}
        if entry['id']=='mode':
            entry['availability']['variants']={
                'New':{'scope':'native20Documented','edition':'Online20/schema48','native20ByteMatch':False},
                'Restore':{'scope':'blocked48','edition':'Online20/schema48','native20ByteMatch':False}}
    # A documentary parameter-name inventory, never populated arguments or secrets.
    for entry in actions:
        if entry['id'].startswith('operator.'):
            source='\n'.join(read(entry['source']))
            start=source.index('param(')+len('param(')
            depth=1;quote=None;i=start
            while depth and i<len(source):
                c=source[i]
                if quote:
                    if c==quote:
                        if i+1<len(source) and source[i+1]==quote:i+=1
                        else:quote=None
                elif c in "\"'":quote=c
                elif c=='(':depth+=1
                elif c==')':depth-=1
                i+=1
            assert depth==0
            entry['parameterNames']=re.findall(r'\]\s*\$(\w+)',source[start:i-1])
            entry['parameterContracts']=powershell_parameters(source[start:i-1],entry['source'],line)
    errors=online_errors(read,line,state)
    gui_pattern=re.compile(r'New-Object\s+(?:System\.)?Windows\.Forms\.(?:Form|FolderBrowserDialog|OpenFileDialog|SaveFileDialog)\b')
    gui_sources={p.relative_to(root).as_posix() for p in (root/'tools/windows').rglob('*.ps1')
                 if gui_pattern.search(p.read_text('utf-8-sig'))}
    documented_gui=set(control_universe)|{'tools/windows/server-install/Export-RackClickServerBackup.ps1'}
    if gui_sources!=documented_gui:
        raise ValueError('Windows GUI files lack exact coverage: '+repr(sorted(gui_sources^documented_gui)))
    pins=[{'path':p,'sha256':hashlib.sha256((root/p).read_bytes()).hexdigest(),'lineCount':len(read(p)),
           'edition':'current repository source 2026-12-02','native20ByteMatch':False} for p in sorted(sources)]
    return {'schemaVersion':1,'sourcePins':pins,'fields':fields,'actions':actions,'states':states,'cliInterfaces':interfaces,
        'errors':errors,
        'coverage':{'setupPlanKeys':plan_keys,'formButtons':expected_buttons[UI],'installedPanelButtons':expected_buttons[PANEL],
                    'buttonControlsBySource':expected_buttons,'cliFlags':sorted(flags),
                    'editableSetupTextFields':editable,
                    'controlsBySource':{source:{kind:sorted(names) for kind,names in kinds.items()} for source,kinds in control_universe.items()},
                    'windowsGuiSources':sorted(gui_sources),
                    'onlineStopCodes':sorted(c for e in errors for c in e['codes'] if c!='unexpected_error'),
                    'method':'Static source inventory and exact-set coverage; unknown controls/parser keys/codes reject generation; no product execution'},
        'scope':t('Referencia documental de fuentes Windows actuales; no ejecución, aceptación ni coincidencia binaria con ZIP20.',
                  'Documentary reference for current Windows sources; no execution, acceptance or binary match to ZIP20.',
                  'Dokumentationsreferenz aktueller Windows-Quellen; keine Ausführung, Abnahme oder binäre Übereinstimmung mit ZIP20.'),
        'releaseReference':{'edition':'Online20/schema48','source':DOC,
          'url':'https://github.com/was-car/RackClick/releases/download/windows-online20-schema48-admin-data/RackClick-Windows-Online-20.zip',
          'sha256':'2644dc115ed03086a5a1d60b5e6418989350ebaf08942e8c07d81a5bdda813fb','binaryDownloadedOrCompared':False}}

def powershell_controls(text,kind):
    variables=re.findall(r'\$(\w+)\s*=\s*New-Object\s+(?:System\.)?Windows\.Forms\.'+kind+r'\b',text)
    if len(variables)!=len(set(variables)):raise ValueError('Repeated control creation needs explicit extraction')
    controls={}
    for variable in variables:
        found=re.findall(r'\$'+re.escape(variable)+r"\.Text\s*=\s*'((?:''|[^'])*)'",text)
        if len(found)!=1:raise ValueError('Nonliteral/missing control label needs a contract: '+variable)
        controls[variable]=found[0].replace("''","'")
    return controls

def closed_cli_fields(flag,text):
    quoted=lambda s:re.findall(r'"([^"]+)"',s)
    def array(name):
        found=re.search(r'\b'+re.escape(name)+r'\s*=\s*\[(.*?)\]\s*;',text,re.S)
        if not found:raise ValueError('Closed parser array missing: '+name)
        return quoted(found.group(1))
    if flag=='--mfa-backup-inventory':
        return {'snapshot':(array('SnapshotFields'),array('FinalFields')),'verify':(array('VerifyFields'),[])}
    if flag in ('--mfa-key-maintenance','--mfa-emergency-recovery'):
        common=array('common')
        switch=re.search(r'string\[\]\s+extra\s*=\s*action\s+switch\s*\{(.*?)\};',text,re.S)
        if not switch:raise ValueError('Action-specific parser contract missing')
        actual={}
        for labels,keys in re.findall(r'((?:"[^"]+"\s*(?:or\s*)?)+)=>\s*\[(.*?)\]',switch.group(1),re.S):
            for operation in quoted(labels):actual[operation]=(common+quoted(keys),[])
        if not actual:raise ValueError('No closed action parser found')
        return actual
    if flag=='--compensation-schema':
        actual={}
        for operation,body in re.findall(r'case\s+"([^"]+)"\s*:(.*?)(?=case\s+"|default:)',text,re.S):
            exact=re.search(r'Exact\(fields,(.*?)\);',body,re.S)
            if not exact:raise ValueError('Exact compensation contract missing')
            actual[operation]=(quoted(exact.group(1)),[])
        return actual
    return None

def protocol_field(name,operation,source,line):
    """Closed documentary definitions; a new field cannot inherit a vague default."""
    digest_names={'inventorySha256','manifestSha256','dumpSha256','envelopeSha256','expectedCatalogSha256','expectedEnvelopeSha256'}
    id_names={'installationId','operationId','backupId'}
    base64={'catalogBase64':1048576,'envelopeBase64':1048576,'inventoryBase64':65536}
    definitions={
      'operation':('string',t('Selector exacto de operación admitida; otros valores se rechazan.','Exact supported operation selector; other values reject.','Exakter erlaubter Operationsselektor; andere Werte werden abgelehnt.')),
      'action':('string',t('Selector exacto de acción del conjunto cerrado del parser.','Exact action selector from the parser closed set.','Exakter Aktionsselektor aus geschlossener Parsermenge.')),
      'ownerConnection':('sensitive string',t('Conexión explícita del propietario de esta DB para mantenimiento; no identidad runtime ni autoridad web. Se verifica instalación, exclusión y servicio.','Explicit owner connection for maintenance of this DB; neither runtime identity nor web authority. Installation, exclusion and service are verified.','Explizite Eigentümerverbindung zur Wartung dieser DB; weder Laufzeitidentität noch Webautorität. Installation, Ausschluss und Dienst werden geprüft.')),
      'connectionString':('sensitive string',t('Conexión explícita validada por el handler: snapshot exige loopback y rol de backup ligado a la instalación; prepare-runtime exige propietario y rol runtime ligados. No copiar una conexión existente al manual.','Handler-validated explicit connection: snapshot requires loopback and installation-bound backup role; prepare-runtime requires bound owner/runtime role. Never copy an existing connection into the manual.','Explizite vom Handler geprüfte Verbindung: snapshot verlangt Loopback und gebundene Sicherungsrolle; prepare-runtime gebundenen Eigentümer/Laufzeitrolle. Keine vorhandene Verbindung ins Handbuch kopieren.')),
      'instancesRoot':('string path',t('Ruta absoluta explícita ligada a instalación y sin redirecciones. En mantenimiento/loss el parser exige el contenedor security vinculado; en init se aplica el contrato de raíz del escritor. No intercambiar esos significados.','Explicit absolute path bound to installation without redirection. Maintenance/loss parser requires bound security container; init applies writer-root contract. Do not interchange meanings.','Expliziter absoluter Pfad mit Installationsbindung ohne Umleitung. Wartung/loss verlangt gebundenen security-Container; init verwendet Schreiber-Wurzelvertrag. Bedeutungen nicht vertauschen.')),
      'readerSid':('string SID',t('Identidad del lector/servicio validada contra instalación y confianza fija; no valor de ejemplo ni permiso para añadir usuarios de confianza.','Reader/service identity checked against installation and fixed trust; not an example value or permission to add trusted users.','Lese-/Dienstidentität gegen Installation und festes Vertrauen geprüft; kein Beispielwert oder Recht zum Hinzufügen vertrauenswürdiger Benutzer.')),
      'serviceName':('string',t('Servicio local de esta instalación, ligado al SID lector y detenido para mantenimiento/pérdida. En loss, 1–128 caracteres ASCII alfanuméricos, punto, guion o subrayado.','This installation local service, bound to reader SID and stopped for maintenance/loss. Loss allows1–128 ASCII alphanumeric, dot, hyphen or underscore characters.','Lokaler Dienst dieser Installation, an Leser-SID gebunden und für Wartung/Verlust gestoppt. Loss erlaubt1–128 ASCII-Buchstaben/Ziffern, Punkt, Bindestrich oder Unterstrich.')),
      'candidate':('integer',t('Sólo retire: entero1–1000000 y confirmación ligada a instalación y versión. No seleccionar activa o dependencias por conjetura.','Retire only: integer1–1000000 plus confirmation bound to installation/version. Never guess active/dependent version retirement.','Nur retire: Ganzzahl1–1000000 mit Bestätigung für Installation/Version. Aktive/abhängige Versionen nicht nach Vermutung stilllegen.')),
      'lostVersions':('integer[]',t('Sólo prepare: array de1–64 versiones enteras1–1000000, sin duplicados. Deben corresponder a pérdida identificada.','Prepare only: array of1–64 integer versions1–1000000, no duplicates, tied to identified loss.','Nur prepare: Array mit1–64 Ganzzahlversionen1–1000000 ohne Duplikate, zu bestimmtem Verlust.')),
      'envelopeReaderSid':('string SID',t('Cuenta del custodio validada; distinta del readerSid del servicio en export/apply. Nunca publicar SID real.','Validated custodian account, distinct from service readerSid in export/apply. Never publish a real SID.','Geprüftes Verwahrerkonto, bei export/apply verschieden vom Dienst-readerSid. Echte SID nie veröffentlichen.')),
      'password':('sensitive string',t('Export/apply: mínimo12 caracteres; parser loss limita a512 y el codec de sobre aplica además su perfil12–256. Entrada privada por stdin, nunca argv, captura o recibo.','Export/apply: minimum12 characters; loss parser caps512 and envelope codec additionally applies its12–256 profile. Private stdin, never argv, screenshot or receipt.','Export/apply: mindestens12 Zeichen; loss-Parser begrenzt auf512 und Hüllen-Codec zusätzlich auf12–256. Private stdin, nie argv, Aufnahme oder Beleg.')),
      'envelopePassword':('sensitive string',t('Contraseña privada del sobre; el codec valida su perfil12–256 y UTF-8 estricto. No se guarda en backup/recibo ni se pasa por argv.','Private envelope password; codec validates12–256 profile and strict UTF-8. Never saved in backup/receipt or sent in argv.','Privates Hüllenpasswort; Codec prüft12–256-Profil und striktes UTF-8. Nicht in Sicherung/Beleg speichern oder per argv senden.')),
      'envelopeFolder':('string path',t('Export: carpeta absoluta del custodio, fuera del servidor/backups según procedimiento. No sobrescribir destinos existentes.','Export: absolute custodian folder outside server/backups under procedure. Never overwrite existing destinations.','Export: absoluter Verwahrerordner außerhalb von Server/Sicherungen gemäß Verfahren. Vorhandene Ziele nicht überschreiben.')),
      'envelopePath':('string path',t('Apply: archivo de sobre existente explícito, con custodio, contraseña y hash externo coincidentes; no adivinado por búsqueda.','Apply: explicit existing envelope file with matching custodian, password and external hash; not discovered by guessing.','Apply: explizite vorhandene Hüllendatei mit passendem Verwahrer, Passwort und externem Hash; nicht geraten.')),
      'envelopeName':('string filename',t('Export: nombre ASCII que cumple [A-Za-z0-9][A-Za-z0-9._-]{0,119} seguido de .rckey; sin ruta ni separadores. Parser limita126 caracteres.','Export: ASCII name matching [A-Za-z0-9][A-Za-z0-9._-]{0,119} followed by .rckey; no path/separators. Parser caps126 characters.','Export: ASCII-Name gemäß [A-Za-z0-9][A-Za-z0-9._-]{0,119} gefolgt von .rckey; keine Pfade/Trenner. Parser begrenzt126 Zeichen.')),
      'archiveList':('string[]',t('Lista TOC autenticada por el llamador: máximo100000 líneas,8192 caracteres/línea y4MiB. Resultado sólo índices excluidos, no texto arbitrario reflejado.','Caller-authenticated TOC: maximum100000 lines,8192 characters/line and4MiB. Result returns excluded indexes, not reflected arbitrary text.','Vom Aufrufer authentifizierte TOC: höchstens100000 Zeilen,8192 Zeichen/Zeile und4MiB. Ergebnis enthält ausgeschlossene Indizes, keinen beliebigen Text.')),
      'runtimeRole':('string SQL identifier',t('Rol runtime explícito ligado al sufijo de DB/propietario esperado; no propietario, superusuario ni DDL. Nombre se valida antes de SQL.','Explicit runtime role bound to expected DB/owner suffix; not owner, superuser or DDL. Name validated before SQL.','Explizite Laufzeitrolle mit erwartetem DB-/Eigentümersuffix; kein Eigentümer, Superuser oder DDL. Name vor SQL geprüft.')),
      'confirmation':('string',t('Literal exacto ligado a operación/instalación; no autorización web ni aceptación genérica. Se compara antes de la acción correspondiente.','Exact operation/installation-bound literal; neither web authority nor generic consent. Compared before corresponding action.','Exaktes an Vorgang/Installation gebundenes Literal; weder Webautorität noch allgemeine Zustimmung. Vor zugehöriger Aktion verglichen.'))}
    if name in digest_names:
        kind='string SHA256'
        validation=t('Exactamente64 dígitos hexadecimales minúsculos, referencia externa vinculada al objeto/recibo correspondiente.','Exactly64 lowercase hexadecimal digits, external reference bound to corresponding object/receipt.','Genau64 kleine Hex-Ziffern, externe an zugehöriges Objekt/Beleg gebundene Referenz.')
    elif name in id_names:
        kind='string UUID'
        validation=t('GUID D no vacío y ligado a instalación/operación. Mantenimiento y pérdida exigen además representación canónica. No generar otro UUID para repetir resultado incierto.','Nonempty D-format GUID bound to installation/operation. Maintenance/loss additionally require canonical representation. Never generate another UUID to repeat an uncertain outcome.','Nicht leere GUID im D-Format mit Installations-/Vorgangsbindung. Wartung/Verlust verlangen zusätzlich kanonische Darstellung. Bei unklarem Ausgang keine neue UUID erzeugen.')
    elif name in base64:
        kind='string base64'
        validation=t('Base64 aceptado por Convert.FromBase64String y límites de longitud antes de uso; máximo decodificado según parser: '+str(base64[name])+' bytes. No incluir material real en documentación.','Base64 accepted by Convert.FromBase64String with length limits before use; parser decoded maximum: '+str(base64[name])+' bytes. No real material in documentation.','Von Convert.FromBase64String akzeptiertes Base64 mit Begrenzung vor Nutzung; dekodiertes Parsermaximum: '+str(base64[name])+' Bytes. Kein echtes Material in Dokumentation.')
    elif name in definitions:kind,validation=definitions[name]
    else:raise ValueError('CLI field lacks documentary contract: '+name)
    item={'name':name,'type':kind,'required':True,'validation':validation,'source':source,
          'line':line(source,'"'+name+'"'),'invalid':t('Entrada inválida se rechaza; fallo o incertidumbre exige conservar estado y consultar el procedimiento, nunca repetir automáticamente.','Invalid input rejects; failure/uncertainty requires preserving state and consulting the procedure, never automatic retry.','Ungültige Eingabe wird abgelehnt; Fehler/Unklarheit verlangt Zustandserhalt und Verfahren, nie automatische Wiederholung.')}
    if name in ('operation','action'):item['allowedValue']=operation
    if name in digest_names:item['constraints']={'length':64,'pattern':'^[a-f0-9]{64}$'}
    elif name in id_names:item['constraints']={'format':'GUID D','nonempty':True,'canonicalRequired':source.endswith(('MfaMaintenanceCommand.cs','MfaLossRecoveryCommand.cs'))}
    elif name=='candidate':item['constraints']={'integer':True,'minimum':1,'maximum':1000000,'onlyFor':'retire'}
    elif name=='lostVersions':item['constraints']={'minItems':1,'maxItems':64,'uniqueItems':True,'itemMinimum':1,'itemMaximum':1000000}
    elif name=='envelopeName':item['constraints']={'maxLength':126,'pattern':'^[A-Za-z0-9][A-Za-z0-9._-]{0,119}\\.rckey$'}
    elif name=='password':item['constraints']={'parserMinLength':12,'parserMaxUtf16Length':512,'envelopeCodecMinCharacters':12,'envelopeCodecMaxCharacters':256}
    elif name=='envelopePassword':item['constraints']={'envelopeCodecMinCharacters':12,'envelopeCodecMaxCharacters':256,'strictUtf8':True}
    elif name=='catalogBase64':item['constraints']={'encodedMaxLength':1400000,'decodedMaxBytes':1048576}
    elif name=='envelopeBase64':item['constraints']={'decodedMinBytes':1,'decodedMaxBytes':1048576,'encodedMaxLength':1398104}
    elif name=='inventoryBase64':item['constraints']={'decodedMinBytes':1,'decodedMaxBytes':65536,'encodedMaxLength':87384}
    elif name=='archiveList':item['constraints']={'minItems':1,'maxItems':100000,'maxLineCharacters':8192,'maxTotalUtf8BytesIncludingLineFeed':4194304,'controlCharactersAllowed':['tab']}
    if name=='confirmation':
        forms={'catalog-initialize':'CONFIRMO CATALOGO {installationId}','catalog-refresh':'CONFIRMO CATALOGO {installationId}',
               'retire':'CONFIRMO RETIRADA {installationId} v{candidate}','resume':'CONFIRMO REANUDAR {installationId} {operationId}'}
        item['literalPattern']=forms.get(operation,'CONFIRMO PERDIDA {installationId} {operationId} {action}')
    return item

def append_cli(read,line,action,interfaces):
    base=['action','ownerConnection','instancesRoot','installationId','readerSid','serviceName']
    loss=base+['expectedCatalogSha256','operationId','confirmation']
    contracts=[
      ('--bootstrap','PostgresStore.cs',t('Inicializar base vacía','Initialise empty database','Leere Datenbank initialisieren'),
       ['ConnectionStrings:RackClick','Bootstrap:House','Bootstrap:User'],['password via stdin / masked terminal'],[],
       t('Migra e inicializa Systemhaus, primer usuario y permisos sólo en base vacía. No sobrescribe una existente.',
         'Migrates and initialises Systemhaus, first user and grants only in an empty database. Never overwrites an existing one.',
         'Migriert und initialisiert Systemhaus, ersten Benutzer und Rechte nur in leerer Datenbank. Überschreibt keine vorhandene.')),
      ('--migrate','SchemaMigrations.cs',t('Verificar/aplicar migraciones','Verify/apply migrations','Migrationen prüfen/anwenden'),
       ['ConnectionStrings:RackClick'],[],[],
       t('Identidad separada de mantenimiento; verifica digests y secuencia SQL compatible. No es actualización nativa completa.',
         'Separate maintenance identity; verifies digests and compatible SQL sequence. Not a complete native upgrade.',
         'Getrennte Wartungsidentität; prüft Digests und kompatible SQL-Folge. Kein vollständiges natives Upgrade.')),
      ('--recover-admin','RecoveryAdministrator.cs',t('Administrador nuevo tras recuperación','New administrator after recovery','Neuer Administrator nach Wiederherstellung'),
       ['ConnectionStrings:RackClick','Recovery:User','Recovery:ExpectedDatabase','Recovery:BackupSha256'],['password via bounded stdin'],[],
       t('Exige DB/propietario ligados a instalación, marcador pendiente y esquema completo. Crea usuario nuevo y revoca sesiones/desafíos en transacción auditada.',
         'Requires installation-bound DB/owner, pending marker and complete schema. Creates new user and revokes sessions/challenges in audited transaction.',
         'Verlangt gebundene Datenbank/Eigentümer, offenen Marker und vollständiges Schema. Erstellt neuen Benutzer und widerruft Sitzungen/Challenges in protokollierter Transaktion.')),
      ('--mfa-keys-init','MfaKeyStoreInitCommand.cs',t('Crear almacén MFA nuevo','Create fresh MFA store','Neuen MFA-Speicher anlegen'),
       [],['instancesRoot','installationId','readerSid'],[],
       t('Sólo Windows/elevado, JSON máximo4096 caracteres y confianza fija. Destino nuevo; no activa proveedor, usa DB ni regenera claves.',
         'Windows/elevated only, JSON at most4096 characters and fixed trust. New destination; does not activate provider, use DB or regenerate keys.',
         'Nur Windows/erhöht, JSON höchstens4096 Zeichen und festes Vertrauen. Neues Ziel; aktiviert keinen Provider, nutzt keine DB und erzeugt keine vorhandenen Schlüssel neu.')),
      ('--mfa-require-all','MfaPolicyRequireAllCommand.cs',t('Provisión MFA de usuarios existentes','MFA provisioning for existing users','MFA-Provisionierung bestehender Benutzer'),
       ['ConnectionStrings:RackClick','MfaPolicy:DatabaseInstanceId','MfaPolicy:ActorId','MfaPolicy:ReaderSid','MfaKeyStore:Enabled','MfaKeyStore:InstallationId','MfaKeyStore:InstancesRoot'],
       ['exact bounded stdin confirmation'],[],
       t('Protocolo específico existing_users; futureUserProvisioningCovered=false. No sustituye gracia45/exención global vigente ni es la receta del panel general.',
         'Specific existing_users protocol; futureUserProvisioningCovered=false. Does not replace current grace45/global exemption or provide a general-panel recipe.',
         'Spezielles existing_users-Protokoll; futureUserProvisioningCovered=false. Ersetzt weder geltende45-Tage-/Globalausnahme noch allgemeines Panelverfahren.')),
      ('--mfa-backup-inventory','MfaBackupInventoryCommand.cs',t('Inventario MFA ligado a backup','Backup-bound MFA inventory','An Sicherung gebundenes MFA-Inventar'),
       [],[],[
         ('snapshot',['operation','installationId','connectionString','envelopeBase64','envelopePassword'],['backupId','manifestSha256','dumpSha256']),
         ('verify',['operation','installationId','inventoryBase64','inventorySha256','manifestSha256','dumpSha256','envelopeSha256'],[])],
       t('snapshot mantiene snapshot SQL de sólo lectura ligado al censo y espera hashes finales; verify valida metadatos sin DB. No autoriza retirada.',
         'snapshot keeps read-only SQL snapshot bound to census and waits for final hashes; verify validates metadata without DB. No retirement authority.',
         'snapshot hält lesenden SQL-Snapshot mit Bestand und wartet auf finale Hashes; verify prüft Metadaten ohne DB. Keine Stilllegungsautorität.')),
      ('--mfa-key-maintenance','MfaMaintenanceCommand.cs',t('Coordinador mantenimiento MFA','MFA maintenance coordinator','MFA-Wartungskoordinator'),
       [],[],[
         ('catalog-initialize',base+['catalogBase64','confirmation'],[]),
         ('catalog-refresh',base+['catalogBase64','confirmation','expectedCatalogSha256'],[]),
         ('check',base+['expectedCatalogSha256'],[]),
         ('retire',base+['expectedCatalogSha256','candidate','operationId','confirmation'],[]),
         ('resume',base+['expectedCatalogSha256','operationId','confirmation'],[])],
       t('Coordina catálogo autoritativo, exclusión, dependencias, servicio detenido y publicación/recuperación del anillo; nunca retirar borrando archivos.',
         'Coordinates authoritative catalog, exclusion, dependencies, stopped service and ring publication/recovery; never retire by deleting files.',
         'Koordiniert maßgeblichen Katalog, Ausschluss, Abhängigkeiten, gestoppten Dienst und Ringveröffentlichung/-wiederherstellung; nie durch Dateilöschen stilllegen.')),
      ('--mfa-emergency-recovery','MfaLossRecoveryCommand.cs',t('Recuperación local por pérdida','Local recovery after key loss','Lokale Wiederherstellung bei Schlüsselverlust'),
       [],[],[
         ('prepare',loss+['lostVersions'],[]),
         ('export',loss+['envelopeFolder','envelopeName','envelopeReaderSid','password'],[]),
         ('apply',loss+['envelopePath','envelopeReaderSid','password','expectedEnvelopeSha256'],[]),
         ('publish',loss,[]),('complete',loss,[])],
       t('Procedimiento elevado de pérdida por fases y recibos. sessionGranted=false y serviceVerified=false; nunca acceso con contraseña sola.',
         'Elevated loss procedure with phases and receipts. sessionGranted=false and serviceVerified=false; never password-only access.',
         'Erhöhtes Verlustverfahren mit Phasen und Belegen. sessionGranted=false und serviceVerified=false; nie Zugang nur mit Passwort.')),
      ('--compensation-schema','CompensationSchemaCommand.cs',t('Puente de esquema de compensación','Compensation schema bridge','Kompensationsschema-Brücke'),
       [],[],[('policy',['operation'],[]),('filterRestoreList',['operation','archiveList'],[]),
              ('prepare-runtime',['operation','connectionString','runtimeRole'],[])],
       t('Protocolo cerrado: política, filtro de TOC por índices y preparación de rol de ejecución restringido. No restaura ni recibe autoridad web.',
         'Closed protocol: policy, TOC index filter and restricted runtime-role preparation. Does not restore or derive authority from web login.',
         'Geschlossenes Protokoll: Richtlinie, TOC-Indexfilter und eingeschränkte Laufzeitrolle. Stellt nicht wieder her und erhält keine Webautorität.'))]
    operation_labels={
      'snapshot':t('Snapshot y censo coherentes','Consistent snapshot and census','Konsistenter Snapshot und Bestand'),
      'verify':t('Verificar inventario lateral','Verify sidecar inventory','Begleitinventar prüfen'),
      'catalog-initialize':t('Inicializar catálogo autoritativo','Initialise authoritative catalog','Maßgeblichen Katalog initialisieren'),
      'catalog-refresh':t('Actualizar catálogo con referencia previa','Refresh catalog against prior reference','Katalog gegen vorherige Referenz aktualisieren'),
      'check':t('Comprobar catálogo y material','Check catalog and material','Katalog und Material prüfen'),
      'retire':t('Retirada lógica coordinada','Coordinated logical retirement','Koordinierte logische Stilllegung'),
      'resume':t('Reanudar operación identificada','Resume identified operation','Bestimmten Vorgang fortsetzen'),
      'prepare':t('Preparar pérdida identificada','Prepare identified loss','Bestimmten Verlust vorbereiten'),
      'export':t('Exportar sobre externo privado','Export private external envelope','Private externe Hülle exportieren'),
      'apply':t('Aplicar sobre explícito','Apply explicit envelope','Explizite Hülle anwenden'),
      'publish':t('Publicar fase preparada','Publish prepared phase','Vorbereitete Phase veröffentlichen'),
      'complete':t('Completar protocolo de pérdida','Complete loss protocol','Verlustprotokoll abschließen'),
      'policy':t('Consultar política de esquema','Read schema policy','Schemarichtlinie lesen'),
      'filterRestoreList':t('Filtrar lista de restauración','Filter restore list','Wiederherstellungsliste filtern'),
      'prepare-runtime':t('Preparar permisos de ejecución','Prepare runtime grants','Laufzeitrechte vorbereiten')}
    for flag,handler,label,config,stdin,operations,what in contracts:
        source=SERVER+handler;content='\n'.join(read(source))
        extracted=closed_cli_fields(flag,content)
        if extracted is not None:
            declared={operation:(keys,second) for operation,keys,second in operations}
            if extracted!=declared:
                raise ValueError('CLI parser fields/operations lack matching documentation: '+flag)
        if flag=='--mfa-keys-init':
            allowed=re.search(r'name is not \((.*?)\)',content,re.S)
            actual=re.findall(r'"([^"]+)"',allowed.group(1)) if allowed else []
            if set(actual)!=set(stdin) or len(actual)!=len(stdin):
                raise ValueError('MFA init fields lack matching documentation')
        if flag in ('--mfa-backup-inventory','--mfa-emergency-recovery'):
            read(SERVER+'MfaKeyRecoveryEnvelope.cs')
        expanded=[]
        for operation,keys,second in operations:
            for key in keys+second:assert '"'+key+'"' in content,(source,key)
            expanded.append({'operation':operation,'source':source,'line':line(source,'"'+operation+'"'),
                'label':operation_labels[operation],'fields':keys,'secondMessageFields':second,
                'fieldContracts':[protocol_field(key,operation,source,line) for key in keys],
                'secondMessageContracts':[protocol_field(key,operation,source,line) for key in second],
                'resultContract':cli_result(flag,operation),
                'failureContract':t('Entrada/referencias inválidas dan rechazo del handler; estado incierto o fallo posterior requiere inspección del mismo operationId y recibos, nunca repetición automática.',
                    'Invalid input/references return handler rejection; uncertain state or later failure requires inspecting the same operationId/receipts, never automatic retry.',
                    'Ungültige Eingaben/Referenzen führen zur Handlerablehnung; unklarer Zustand/später Fehler verlangt Prüfung derselben operationId/Belege, nie automatische Wiederholung.'),
                'inputTransport':'redirected stdin; closed exact-key JSON, never argv values',
                'availability':availability('internalProtocol')})
        record={'id':'cli.'+flag[2:],'flag':flag,'source':PROG,'line':line(PROG,'args.Contains("'+flag+'"'),
            'handler':source,'handlerLine':1,'configurationKeys':config,'stdinFields':stdin,'operations':expanded,
            'stdinContracts':[protocol_field(key,'init',source,line) for key in stdin] if flag=='--mfa-keys-init' else [],
            'exactSingleArgument':flag in ('--mfa-backup-inventory','--mfa-key-maintenance','--mfa-emergency-recovery','--compensation-schema'),
            'availability':availability('internalProtocol'),
            'secretHandling':t('Sólo nombres de campos: no valores de contraseñas, conexiones, sobres, base64 ni SID reales.',
                               'Field names only: no real password, connection, envelope, base64 or SID values.',
                               'Nur Feldnamen: keine echten Passwort-, Verbindungs-, Hüllen-, Base64- oder SID-Werte.')}
        interfaces.append(record)
        action(record['id'],PROG,'args.Contains("'+flag+'"',label,what,
            t('Salida específica del handler; ningún modo de mantenimiento inicia listener. Ver cliInterfaces para campos exactos.',
              'Handler-specific output; no maintenance mode starts a listener. See cliInterfaces for exact fields.',
              'Handlerspezifische Ausgabe; kein Wartungsmodus startet Listener. Genaue Felder unter cliInterfaces.'),
            t('Catálogo interno, no receta aprobada: usar sólo procedimiento revisado con autoridad local y referencias propias.',
              'Internal catalog, not an approved recipe: use only a reviewed procedure with local authority and its own references.',
              'Interner Katalog, keine freigegebene Anleitung: nur geprüftes Verfahren mit lokaler Autorität und eigenen Referenzen nutzen.'),
            scope='internalProtocol')

def append_operators(action):
    definitions=[
      ('backup-new','tools/windows/New-RackClickMfaDatabaseBackup.ps1',
       t('Crear backup PostgreSQL con inventario MFA','Create PostgreSQL backup with MFA inventory','PostgreSQL-Sicherung mit MFA-Inventar erstellen'),
       t('Nuevo destino y recibo externo ligan inventario, manifiesto, dump y sobre. Sobre y contraseña quedan fuera del backup.',
         'Fresh destination and external receipt bind inventory, manifest, dump and envelope. Envelope/password remain outside backup.',
         'Neues Ziel und externer Beleg binden Inventar, Manifest, Dump und Hülle. Hülle/Passwort bleiben außerhalb der Sicherung.')),
      ('backup-verify','tools/windows/Test-RackClickMfaDatabaseBackup.ps1',
       t('Verificar backup con inventario MFA','Verify backup with MFA inventory','Sicherung mit MFA-Inventar prüfen'),
       t('Verifica recibo externo y archivos; no conecta DB, inicia servicio o autoriza retirada.',
         'Verifies external receipt/files; no DB connection, service start or retirement authority.',
         'Prüft externen Beleg/Dateien; keine DB-Verbindung, Dienststart oder Stilllegungsautorität.')),
      ('maintenance','tools/windows/Invoke-RackClickMfaKeyMaintenance.ps1',
       t('Operador coordinado de mantenimiento','Coordinated maintenance operator','Koordinierter Wartungsoperator'),
       t('Sólo catalog-initialize, catalog-refresh, check, retire y resume; exige servicio detenido, pins y contraseña SQL protegida.',
         'Only catalog-initialize, catalog-refresh, check, retire and resume; requires stopped service, pins and protected SQL password.',
         'Nur catalog-initialize, catalog-refresh, check, retire und resume; braucht gestoppten Dienst, Pins und geschütztes SQL-Passwort.')),
      ('report','tools/windows/server-install/Collect-RackClickInstallReport.ps1',
       t('Recopilar informe de instalación','Collect installation report','Installationsbericht sammeln'),
       t('Evidencia sanitizada por intento/sesión; nunca subir .local, claves o backups completos.',
         'Sanitised evidence per attempt/session; never upload .local, keys or complete backups.',
         'Bereinigte Belege je Versuch/Sitzung; nie .local, Schlüssel oder vollständige Sicherungen hochladen.')),
      ('network-state','tools/windows/server-install/Get-RackClickNetworkRecoveryState.ps1',
       t('Leer estado de red','Read network state','Netzzustand lesen'),
       t('Diagnóstico ligado al script fijado; no repara ni cambia red Windows.',
         'Diagnostic bound to pinned script; neither repairs nor changes Windows network.',
         'Diagnose gebunden an festgelegtes Skript; repariert und ändert kein Windows-Netz.')),
      ('network-repair','tools/windows/server-install/Repair-RackClickNetworkTransaction.ps1',
       t('Reparación histórica de red','Historical network repair','Historische Netzreparatur'),
       t('Repara intento pendiente identificado y fijado por hash; no receta para red48 u otra instalación.',
         'Repairs identified hash-pinned pending attempt; not a recipe for network48 or another installation.',
         'Repariert bestimmten hashgebundenen offenen Versuch; keine Anleitung für Netz48 oder andere Installation.')),
      ('network-change','tools/windows/server-install/Set-RackClickInstanceNetwork.ps1',
       t('Cambio coordinado de red','Coordinated network change','Koordinierte Netzänderung'),
       t('Coordina origen, TLS, firewall, servicio, backup y rollback de perfiles admitidos. No asigna IP Windows. Red48 bloqueada.',
         'Coordinates origin, TLS, firewall, service, backup and rollback for supported profiles. No Windows IP assignment. Network48 blocked.',
         'Koordiniert Ursprung, TLS, Firewall, Dienst, Backup und Rollback unterstützter Profile. Keine Windows-IP-Zuweisung. Netz48 gesperrt.')),
      ('scheduled-backup','tools/windows/server-install/Invoke-RackClickScheduledBackup.ps1',
       t('Backup programado de la instancia','Instance scheduled backup','Geplante Instanzsicherung'),
       t('Ligado a ManifestPath y ExpectedManifestSha256; no copiar tarea o cuenta de otra instancia.',
         'Bound to ManifestPath and ExpectedManifestSha256; never copy another instance task/account.',
         'An ManifestPath und ExpectedManifestSha256 gebunden; keine Aufgabe/Konto anderer Instanz kopieren.'))]
    for key,source,label,what in definitions:
        action('operator.'+key,source,'param(',label,what,
            t('Código/recibo propio de la herramienta. Presencia en fuentes no demuestra integración en Online20.',
              'Tool-specific code/receipt. Presence in source does not establish Online20 integration.',
              'Werkzeugspezifischer Code/Beleg. Vorhandensein in Quellen belegt keine Online20-Integration.'),
            t('Consultar parámetros y procedimiento propio; verificar identidad, hashes y estado antes de actuar.',
              'Consult exact parameters and procedure; verify identity, hashes and state before acting.',
              'Genaue Parameter und Verfahren lesen; vor Aktion Identität, Hashes und Zustand prüfen.'),
            scope='operatorProcedure')

def append_states(state):
    states=[
      ('prepared',UI,'Preparado para revisar. No se ha instalado nada.',
       t('Preparado para revisar','Ready to review','Bereit zur Prüfung'),
       t('Sólo formulario abierto; nada instalado por este estado.',
         'Only the form is open; this state means nothing is installed.',
         'Nur Formular offen; dieser Zustand bedeutet keine Installation.'),
       t('Rellenar/revisar datos o cerrar sin instalar.',
         'Fill/review fields or close without installing.',
         'Felder ausfüllen/prüfen oder ohne Installation schließen.')),
      ('awaiting-reboot',UI,"$outcome-ceq'awaiting_reboot'",
       t('Preparada: falta reiniciar (95 %)','Prepared: restart required (95%)','Vorbereitet: Neustart fehlt (95 %)'),
       t('Resultado válido de exit3 e installedReady=true en awaiting_reboot: HTTPS y backup comprobados; reinicio aún no acreditado.',
         'Valid exit3 with installedReady=true at awaiting_reboot: HTTPS/backup checked; reboot not yet established.',
         'Gültiger Exit3 mit installedReady=true in awaiting_reboot: HTTPS/Backup geprüft; Neustart noch unbelegt.'),
       t('Reiniciar Windows realmente y usar verificador de esa instancia; no volver a New.',
         'Actually restart Windows and use that instance verifier; do not rerun New.',
         'Windows tatsächlich neu starten und Instanzprüfer verwenden; New nicht erneut starten.')),
      ('postboot-verified','tools/windows/server-install/Test-RackClickServerAfterReboot.ps1',"$postbootResult.code='postboot_verified'",
       t('Reinicio verificado','Reboot verified','Neustart verifiziert'),
       t('Comprobación actual de boot nuevo, servicio automático, HTTPS y backup; no QA/adopción final del producto.',
         'Current check of new boot, automatic service, HTTPS and backup; not final product QA/adoption.',
         'Aktuelle Prüfung von neuem Boot, automatischem Dienst, HTTPS und Backup; keine endgültige Produkt-QA/-Abnahme.'),
       t('Abrir navegador y probar datos/permisos; conservar recibo y fecha.',
         'Open browser and check data/permissions; retain receipt and time.',
         'Browser öffnen und Daten/Rechte prüfen; Beleg und Zeitpunkt erhalten.')),
      ('restart-not-observed',PANEL,"$code-ceq'postboot_restart_not_observed'",
       t('No se observó arranque nuevo','No new boot observed','Kein neuer Start beobachtet'),
       t('Reiniciar servicio o reabrir el panel no es reiniciar Windows.',
         'Restarting service or reopening panel is not restarting Windows.',
         'Dienstneustart oder erneutes Öffnen des Panels ist kein Windows-Neustart.'),
       t('Reiniciar Windows cuando proceda y volver mediante acceso del Escritorio para verificar.',
         'Restart Windows when appropriate and return through desktop verification shortcut.',
         'Windows gegebenenfalls neu starten und über Desktop-Prüfzugang zurückkehren.')),
      ('recorded-versus-current',PANEL,"$registered.status-ceq'recorded'",
       t('Verificación registrada / salud actual','Recorded verification / current health','Gespeicherte Prüfung / aktueller Zustand'),
       t('Un resultado guardado puede ser de este arranque o uno anterior (stale). El100 % exige comprobación actual.',
         'Stored result can belong to this boot or an older one (stale).100% requires a current check.',
         'Gespeichertes Ergebnis kann zu diesem oder früherem Start gehören (stale).100% verlangt aktuelle Prüfung.'),
       t('Pulsar Verificar instalación; conservar resultado anterior sin presentarlo como actual.',
         'Click Verify installation; retain older result without presenting it as current.',
         'Installation prüfen wählen; älteres Ergebnis nicht als aktuelles darstellen.')),
      ('failure-preserved',UI,'function Format-SetupUiFailure',
       t('Fallo preservado','Preserved failure','Erhaltener Fehler'),
       t('Se muestran código, etapa y ruta privada de informe. Puede quedar proceso o dato parcial; no inferir limpieza completa.',
         'Code, stage and private report path are shown. A process or partial data may remain; never infer complete cleanup.',
         'Code, Phase und privater Berichtspfad werden gezeigt. Prozess oder Teildaten können bleiben; keine vollständige Bereinigung annehmen.'),STOP),
      ('report-exported',UI,"$receipt.code-cne'report_exported'",
       t('Informe exportado','Report exported','Bericht exportiert'),
       t('Colector confirma ZIP sanitizado en Escritorio y vínculo al intento. No permite publicar privados adicionales.',
         'Collector confirms sanitised desktop ZIP bound to attempt. No permission to publish additional private files.',
         'Sammler bestätigt bereinigtes Desktop-ZIP zum Versuch. Keine Erlaubnis zur Veröffentlichung weiterer privater Dateien.'),
       t('Entregar sólo informe revisado y hash por canal acordado.',
         'Hand over only reviewed report and hash through agreed channel.',
         'Nur geprüften Bericht und Hash über vereinbarten Kanal übergeben.')),
      ('report-timeout',UI,'El informe no finalizo en 60 segundos',
       t('Informe no finalizó en60 segundos','Report not finished in60 seconds','Bericht nach60 Sekunden nicht fertig'),
       t('Podría seguir activo. El fallo del informe no sustituye resultado original de instalación.',
         'May still run. Report failure does not replace original installation outcome.',
         'Kann weiterlaufen. Berichtsfehler ersetzt ursprüngliches Installationsergebnis nicht.'),
       t('No repetir instalación; conservar salida. Cuando proceda usar RECOPILAR-INFORME.cmd de esa entrega.',
         'Do not reinstall; retain output. Where applicable use that delivery RECOPILAR-INFORME.cmd.',
         'Nicht neu installieren; Ausgabe erhalten. Gegebenenfalls RECOPILAR-INFORME.cmd dieser Lieferung nutzen.')),
      ('close-active',UI,'$form.Add_FormClosing',
       t('Cierre bloqueado durante operación','Closing blocked during operation','Schließen während Vorgang gesperrt'),
       t('La ventana espera instalación/informe activos. Matar ventana no prueba cancelación del hijo.',
         'Window waits for active install/report. Killing window does not prove child cancellation.',
         'Fenster wartet auf aktive Installation/Bericht. Fensterbeenden belegt keine Stornierung des Kindes.'),
       t('Esperar resultado. Si se perdió la ventana, recoger estado antes de repetir.',
         'Wait for result. If window was lost, collect state before repeating.',
         'Ergebnis abwarten. Bei verlorenem Fenster vor Wiederholung Zustand erfassen.')),
      ('domain-controller-blocked',UI,'setup_domain_controller_not_supported',
       t('Controlador de dominio no admitido','Domain controller unsupported','Domänencontroller nicht unterstützt'),
       t('Preflight rechaza rol DC o rol no verificable antes de crear cuentas.',
         'Preflight rejects DC or unverifiable role before creating accounts.',
         'Vorprüfung lehnt DC oder nicht prüfbare Rolle vor Kontoanlage ab.'),
       t('Usar otro Windows Server sin rol DC; no debilitar control.',
         'Use another Windows Server without DC role; do not weaken check.',
         'Anderen Windows Server ohne DC-Rolle verwenden; Prüfung nicht abschwächen.')),
      ('full-restore48-blocked',DOC,'Restore48 completo',
       t('Restore48 completo bloqueado','Full Restore48 blocked','Vollständiges Restore48 gesperrt'),
       t('Opción Restore visible no habilita recuperación PostgreSQL completa del perfil48; distinta de JSON en inventario vacío.',
         'Visible Restore option does not enable full PostgreSQL recovery for profile48; distinct from JSON into empty inventory.',
         'Sichtbare Restore-Option aktiviert keine vollständige PostgreSQL-Wiederherstellung für Profil48; getrennt von JSON in leeres Inventar.'),
       t('Mantener bloqueado y usar sólo procedimiento compatible revisado; no copiar scripts51 encima.',
         'Keep blocked; use only reviewed compatible procedure, never copy schema51 scripts over it.',
         'Gesperrt lassen; nur geprüftes kompatibles Verfahren verwenden, keine Schema51-Skripte darüberkopieren.')),
      ('network48-blocked',DOC,'cambio automático de red48',
       t('Cambio automático de red48 bloqueado','Automatic network48 change blocked','Automatische Netzänderung48 gesperrt'),
       t('El operador histórico no se generaliza a48. RackClick tampoco asigna IP/DNS de Windows automáticamente.',
         'Historical operator is not generalised to48. RackClick does not automatically assign Windows IP/DNS either.',
         'Historischer Operator gilt nicht allgemein für48. RackClick weist auch Windows-IP/DNS nicht automatisch zu.'),
       t('Conservar configuración y planificar con edición compatible.',
         'Preserve configuration and plan with compatible edition.',
         'Konfiguration erhalten und mit kompatibler Edition planen.')),
      ('maintenance-inspect-before-retry',SERVER+'MfaMaintenanceCommand.cs','maintenanceState="inspect_before_retry"',
       t('Inspeccionar antes de reintentar','Inspect before retry','Vor Wiederholung prüfen'),
       t('Rechazo de mantenimiento no certifica que un intento anterior no tuvo efectos; conciliar operationId, catálogo y fence.',
         'Maintenance rejection does not certify earlier attempt had no effects; reconcile operationId, catalog and fence.',
         'Wartungsablehnung beweist keine Wirkungslosigkeit eines früheren Versuchs; operationId, Katalog und Fence abgleichen.'),STOP)]
    for id,source,marker,label,meaning,nextstep in states:
        state(id,source,marker,label,meaning,nextstep,scope='blocked48' if id.endswith('48-blocked') else 'currentSource')
    broker='tools/windows/server-install/Install-RackClickServer.ps1'
    stage_labels={
      'verify':t('Plan y archivos','Plan and files','Plan und Dateien'),
      'host':t('Rol del servidor','Server role','Serverrolle'),
      'prerequisite':t('Visual C++','Visual C++','Visual C++'),
      'account':t('Cuenta de servicio nueva','Fresh service account','Neues Dienstkonto'),
      'copy':t('Programa verificado','Verified program','Geprüftes Programm'),
      'prepare':t('PostgreSQL nuevo','Fresh PostgreSQL','Neues PostgreSQL'),
      'permissions':t('Separación de permisos','Permission separation','Berechtigungstrennung'),
      'mfa_keys':t('Custodia MFA y gracia45','MFA custody and grace45','MFA-Verwahrung und45-Tage-Frist'),
      'service':t('Servicio y acceso HTTPS','Service and HTTPS access','Dienst und HTTPS-Zugang'),
      'readiness':t('Readiness HTTPS','HTTPS readiness','HTTPS-Bereitschaft'),
      'backup':t('Primera copia PostgreSQL','Initial PostgreSQL backup','Erste PostgreSQL-Sicherung'),
      'scheduled_backup':t('Tareas de backup y verificación','Backup/verification tasks','Sicherungs-/Prüfaufgaben')}
    for stage,label in stage_labels.items():
        state('stage.'+stage,broker,"Set-SetupProgress '"+stage+"'",label,
            t('Etapa técnica intermedia de instalación, no éxito final. El porcentaje es de este intento, no del proyecto global.',
              'Intermediate technical installation stage, not final success. Percentage belongs to this attempt, not global project.',
              'Technische Zwischenphase der Installation, kein Enderfolg. Prozentwert gilt diesem Versuch, nicht Gesamtprojekt.'),
            t('Esperar avance o resultado. Si falla, conservar código/etapa y evitar reintentos sin diagnóstico.',
              'Wait for progress or outcome. On failure retain code/stage and avoid retries without diagnosis.',
              'Fortschritt oder Ergebnis abwarten. Bei Fehler Code/Phase erhalten und nicht ohne Diagnose wiederholen.'))

def cli_result(flag,operation):
    if flag=='--mfa-backup-inventory' and operation=='snapshot':
        return {'sequence':['initial exact-key request','snapshot_ready','final exact-key message','read-only transaction commit','inventory_ready'],
            'confirmedOnlyAt':'inventory_ready + normal process exit0; snapshot_ready is not a completed backup',
            'description':t('Dos mensajes ordenados: snapshot_ready mantiene abierta transacción read-only para pg_dump; enviar backupId/manifiesto/dump finales por el mismo stdin. Sólo después de commit devuelve inventory_ready con inventario y hash. Timeout/fallo conserva parciales.',
                'Two ordered messages: snapshot_ready holds the read-only transaction for pg_dump; send final backupId/manifest/dump through the same stdin. Only after commit returns inventory_ready with inventory/hash. Timeout/failure preserves partials.',
                'Zwei geordnete Nachrichten: snapshot_ready hält lesende Transaktion für pg_dump; finale backupId/Manifest/Dump über dieselbe stdin senden. Erst nach Commit folgt inventory_ready mit Inventar/Hash. Timeout/Fehler erhält Teildaten.')}
    if flag=='--mfa-backup-inventory':
        return {'confirmedOnlyAt':'inventory_verified + exit0','description':t('Valida inventario lateral y hashes sin DB ni contraseña del sobre; devuelve versiones requeridas, no permiso de retirada.','Validates sidecar inventory/hashes without DB or envelope password; returns required versions, not retirement authority.','Prüft Begleitinventar/Hashes ohne DB oder Hüllenpasswort; liefert benötigte Versionen, keine Stilllegungsautorität.')}
    if flag=='--compensation-schema':
        codes={'policy':'compensation_schema_policy','filterRestoreList':'compensation_restore_list_filtered','prepare-runtime':'compensation_runtime_prepared'}
        return {'confirmedOnlyAt':codes[operation]+' + exit0','description':t('policy devuelve política; filtro devuelve índices excluidos; prepare-runtime confirma transacción de permisos. Un fallo tras commit puede dar compensation_schema_commit_uncertain: inspeccionar antes de repetir.','Policy returns policy; filter returns excluded indexes; prepare-runtime confirms grants transaction. Failure after commit may return compensation_schema_commit_uncertain: inspect before retry.','Policy liefert Richtlinie; Filter ausgeschlossene Indizes; prepare-runtime bestätigt Rechtetransaktion. Fehler nach Commit kann compensation_schema_commit_uncertain liefern: vor Wiederholung prüfen.')}
    if flag=='--mfa-key-maintenance':
        return {'confirmedOnlyAt':'status=verified + operation-specific code + exit0',
            'description':t('Catálogo/retiro se ejecutan bajo exclusión, servicio detenido y referencias verificadas. check no retira; retire/resume conservan material cifrado y registran operación. inspect_before_retry exige conciliación, no borrar archivos.',
                'Catalog/retirement run under exclusion, stopped service and checked references. Check does not retire; retire/resume preserve encrypted material and record operation. inspect_before_retry requires reconciliation, not file deletion.',
                'Katalog/Stilllegung unter Ausschluss, gestopptem Dienst und geprüften Referenzen. Check legt nicht still; retire/resume erhalten verschlüsseltes Material und Vorgang. inspect_before_retry verlangt Abgleich, kein Dateilöschen.')}
    return {'confirmedOnlyAt':'status=verified + mfa_loss_* phase code + exit0',
        'description':t('Fases prepare/export/apply/publish/complete deben conservar mismo operationId y referencias. La respuesta nunca concede sesión ni verifica arranque del servicio: sessionGranted=false, serviceVerified=false.',
            'Prepare/export/apply/publish/complete phases retain the same operationId/references. Response never grants a session or verifies service startup: sessionGranted=false, serviceVerified=false.',
            'Phasen prepare/export/apply/publish/complete behalten dieselbe operationId/Referenzen. Antwort erteilt keine Sitzung oder Dienststartprüfung: sessionGranted=false, serviceVerified=false.')}

def powershell_parameters(header,source,line):
    parts=[];start=0;depth=0;quote=None
    for i,c in enumerate(header):
        if quote:
            if c==quote:quote=None
        elif c in "\"'":quote=c
        elif c in '([':depth+=1
        elif c in ')]':depth-=1
        elif c==',' and depth==0:parts.append(header[start:i].strip());start=i+1
    parts.append(header[start:].strip())
    descriptions={
      'Action':t('Acción cerrada del coordinador; retire/resume exigen operationId y confirmación; catálogo requiere contenido y hash previo cuando corresponde.',
                 'Closed coordinator action; retire/resume require operationId and confirmation; catalog requires content and prior hash where applicable.',
                 'Geschlossene Koordinatoraktion; retire/resume brauchen operationId und Bestätigung; Katalog Inhalt und gegebenenfalls vorherigen Hash.'),
      'Candidate':t('En el wrapper0 significa no suministrado; retire exige1–1000000 y confirmación ligada a esa versión.',
                    'Wrapper0 means not supplied; retire requires1–1000000 and confirmation bound to that version.',
                    'Im Wrapper bedeutet0 nicht angegeben; retire verlangt1–1000000 und Bestätigung dieser Version.'),
      'PostgresPort':t('Puerto SQL loopback de la instancia identificada, no puerto web; distinto del HTTPS.',
                       'Identified instance loopback SQL port, not web port; distinct from HTTPS.',
                       'SQL-Loopbackport der bestimmten Instanz, kein Webport; verschieden von HTTPS.'),
      'OwnerPassword':t('SecureString del propietario de mantenimiento; si falta se solicita protegido. No contraseña runtime/web, argv ni recibo.',
                        'Maintenance-owner SecureString; protected prompt when missing. Not runtime/web password, argv or receipt.',
                        'SecureString des Wartungseigentümers; geschützte Abfrage bei Fehlen. Kein Laufzeit-/Webpasswort, argv oder Beleg.'),
      'EnvelopePassword':t('SecureString privado del custodio; si falta se solicita protegido, pasa al hijo por stdin y no se guarda en backup.',
                           'Private custodian SecureString; protected prompt when missing, child stdin only, never stored in backup.',
                           'Privater Verwahrer-SecureString; geschützte Abfrage bei Fehlen, nur Kind-stdin, nicht im Backup gespeichert.'),
      'FunctionsOnly':t('Importar definiciones para el auxiliar/ensayo; no es una orden de reparación o instalación.',
                        'Import helper/test definitions; not an installation or repair command.',
                        'Hilfs-/Testdefinitionen importieren; kein Installations- oder Reparaturauftrag.'),
      'CheckOnly':t('Sólo la comprobación específica del operador; no inferir activación ni compromiso de un cambio de red.',
                    'The operator-specific check only; not activation or committed network change.',
                    'Nur operatorspezifische Prüfung; keine Aktivierung oder bestätigte Netzänderung.'),
      'EnsureRunning':t('Solicita estado en marcha sólo para la instancia validada dentro del protocolo; no afecta servicios ajenos.',
                        'Requests running state only for the validated instance within protocol; never unrelated services.',
                        'Fordert Laufzustand nur der geprüften Instanz im Protokoll; keine fremden Dienste.'),
      'Quiet':t('Recogida sin interacción del informe; no omite validación ni autoriza publicar privados.',
                'Noninteractive report collection; does not skip validation or permit publishing private files.',
                'Nichtinteraktive Berichtssammlung; überspringt keine Prüfung und erlaubt keine privaten Veröffentlichungen.')}
    path_names={'PostgresBinPath','ProfilePath','DotnetPath','ToolDirectory','DestinationPath','RegistryDirectory',
                'EnvelopePath','BackupDirectory','ReceiptPath','InstancesRoot','CatalogPath','NetworkScriptPath','ManifestPath','RecoverySessionDirectory'}
    digests={'ExpectedToolSumsSha256','ExpectedEnvelopeSha256','ExpectedReceiptSha256','ExpectedCatalogSha256','NetworkScriptSha256','ExpectedManifestSha256'}
    ids={'InstallationId','OperationId','AttemptId'}
    result=[]
    for part in parts:
        found=re.search(r'\$(\w+)\s*(?:=\s*(.*))?$',part,re.S)
        if not found:raise ValueError('Unparsed PowerShell parameter: '+source)
        name,default=found.groups();attributes=part[:found.start()]
        types=[x for x in re.findall(r'\[([^\[\]]+)\]',attributes) if not x.startswith(('Validate','Alias','Parameter'))]
        if len(types)!=1:raise ValueError('Parameter type contract missing: '+source+'/'+name)
        kind=types[0]
        if name in ('OwnerPassword','EnvelopePassword') and kind!='Security.SecureString':
            raise ValueError('Sensitive operator input type changed: '+source+'/'+name)
        if name in descriptions:meaning=descriptions[name]
        elif name in path_names:
            meaning=t('Ruta local explícita validada por este operador; vínculos, ACL, existencia y destino nuevo/separado se comprueban según su función. No buscar otra instalación automáticamente.',
                      'Explicit local path validated by this operator; binding, ACL, existence and fresh/separate destination are checked for its purpose. No automatic discovery of another installation.',
                      'Expliziter lokaler Pfad dieses Operators; Bindung, ACL, Existenz und neues/getrenntes Ziel werden zweckbezogen geprüft. Keine automatische Suche anderer Installation.')
        elif name in digests:
            meaning=t('SHA256 externo esperado,64 hexadecimales minúsculos del objeto/recibo indicado; no sustituir por hash recalculado sin referencia.',
                      'Expected external SHA256,64 lowercase hex characters for named object/receipt; never substitute an unreferenced recalculated hash.',
                      'Erwarteter externer SHA256 mit64 kleinen Hex-Zeichen des Objekts/Belegs; nicht durch Hash ohne Referenz ersetzen.')
        elif name in ids:
            meaning=t('UUID D canónico no vacío ligado al mismo intento/instalación; OperationId sólo es obligatorio donde el protocolo lo exige.',
                      'Canonical nonempty D-format UUID bound to same attempt/installation; OperationId required where protocol demands it.',
                      'Kanonische nicht leere UUID im D-Format desselben Versuchs/Installation; OperationId dort nötig, wo Protokoll es verlangt.')
        elif name=='ServiceName':
            meaning=t('Servicio local de la instancia, ligado a cuenta y recibo. Mantenimiento exige detenido; no usar sólo semejanza de nombre.',
                      'Instance local service bound to account/receipt. Maintenance requires stopped state; never rely only on a similar name.',
                      'Lokaler Instanzdienst mit Konto-/Belegbindung. Wartung verlangt Stillstand; nicht nur ähnlichen Namen verwenden.')
        elif name in ('BindAddress','AllowedSubnet','PublicHost','HttpsPort'):
            meaning=t('Parámetro de red del perfil compatible: IPv4 local, CIDR canónica incluida, nombre público y puertos coherentes; red48 sigue bloqueada.',
                      'Compatible-profile network parameter: local IPv4, containing canonical CIDR, public name and coherent ports; network48 stays blocked.',
                      'Netzparameter kompatiblen Profils: lokale IPv4, enthaltendes kanonisches CIDR, öffentlicher Name und passende Ports; Netz48 bleibt gesperrt.')
        else:raise ValueError('PowerShell parameter lacks meaning/contract: '+source+'/'+name)
        item={'name':name,'powershellType':kind,'source':source,'line':line(source,'$'+name),
              'meaning':meaning,'validation':t('Tipo, default y atributos declarados se indican aquí. La validación contextual del operador añade vínculos y precondiciones antes de aplicar.',
                  'Declared type, default and attributes are recorded here. Operator context validation adds bindings and preconditions before apply.',
                  'Deklarierter Typ, Standardwert und Attribute stehen hier. Kontextprüfung ergänzt Bindungen und Voraussetzungen vor Anwendung.'),
              'invalid':t('Rechazo con código del operador; conservar parciales y consultar estado antes de repetir.',
                  'Rejection with operator code; retain partials and inspect state before retry.',
                  'Ablehnung mit Operatorcode; Teildaten erhalten und vor Wiederholung Zustand prüfen.'),
              'result':t('Sólo recibo válido y exit esperado confirman la operación; parámetro aceptado no significa backup/restauración completa.',
                  'Only a valid receipt and expected exit confirm the operation; accepted parameter is not a complete backup/restore.',
                  'Nur gültiger Beleg und erwarteter Exit bestätigen Vorgang; akzeptierter Parameter ist keine vollständige Sicherung/Wiederherstellung.')}
        if default is not None:item['defaultLiteral']=default.strip()
        enum=re.search(r"ValidateSet\((.*?)\)",attributes)
        if enum:item['allowedValues']=re.findall(r"'([^']+)'",enum.group(1))
        bounds=re.search(r'ValidateRange\((\d+),\s*(\d+)\)',attributes)
        if bounds:item['minimum'],item['maximum']=map(int,bounds.groups())
        result.append(item)
    if len(result)!=len({p['name'] for p in result}):raise ValueError('Duplicate parameter declaration')
    return result

def append_database_viewer(read,line,field,action,state):
    source='\n'.join(read(DBVIEW))
    labelset=re.search(r'\$fields=@\{\};\$row=2;foreach\(\$pair in @\((.*?)\)\)\{\$label=',source,re.S)
    if not labelset:raise ValueError('Database access display-field loop missing')
    pairs=re.findall(r"@\('([^']+)','([^']+)'\)",labelset.group(1))
    descriptions={
      'publicOrigin':(t('URL web','Web URL','Web-URL'),t('Origen HTTPS validado de la instalación; no URL local SQL ni dirección inventada.','Validated installation HTTPS origin; not local SQL URL or guessed address.','Geprüfter HTTPS-Ursprung der Installation; keine lokale SQL-URL oder geratene Adresse.')),
      'webUsername':(t('Usuario web','Web username','Webbenutzer'),t('Usuario administrativo guardado al instalar; separado de SQL y Windows.','Administrative username saved at installation; separate from SQL and Windows.','Bei Installation gespeicherter Administratorname; getrennt von SQL und Windows.')),
      'webPassword':(t('Contraseña web','Web password','Webpasswort'),t('Contraseña inicial guardada, enmascarada; puede no coincidir si luego se cambió en la aplicación. Nunca exportarla o capturarla.','Saved initial password, masked; may be stale after an application password change. Never export or capture it.','Gespeichertes anfängliches Passwort, maskiert; kann nach Änderung in Anwendung veraltet sein. Nie exportieren oder aufnehmen.')),
      'host':(t('Host PostgreSQL','PostgreSQL host','PostgreSQL-Host'),t('Acceso SQL exclusivamente loopback127.0.0.1 en esa VM; no abrir PostgreSQL a la LAN para usar este visor.','SQL access only on loopback127.0.0.1 in this VM; never expose PostgreSQL to LAN for this viewer.','SQL-Zugriff nur über Loopback127.0.0.1 in dieser VM; PostgreSQL für diesen Betrachter nicht ins LAN freigeben.')),
      'port':(t('Puerto PostgreSQL','PostgreSQL port','PostgreSQL-Port'),t('Puerto SQL ligado al perfil histórico permitido; distinto del HTTPS. No deducirlo de otra instalación.','SQL port bound to an allowed historical profile; distinct from HTTPS. Never infer from another installation.','An erlaubtes historisches Profil gebundener SQL-Port; verschieden von HTTPS. Nicht aus anderer Installation ableiten.')),
      'database':(t('Base de datos','Database','Datenbank'),t('Base privada de esa instancia, verificada con manifiestos; no cambiar el campo para conectar a otra DB.','That instance private database, checked against manifests; do not change field to connect elsewhere.','Private Datenbank dieser Instanz, gegen Manifeste geprüft; Feld nicht für Verbindung zu anderer DB ändern.')),
      'username':(t('Usuario SQL de aplicación','Application SQL user','SQL-Anwendungsbenutzer'),t('Rol runtime con lectura/escritura de inventario SQL. SQL directo NO aplica ámbitos web por cliente y no es una cuenta para técnicos/clientes.','Runtime role with SQL inventory read/write. Direct SQL does NOT enforce web client scopes; not an account for technicians/customers.','Laufzeitrolle mit lesendem/schreibendem SQL-Inventarzugriff. Direktes SQL erzwingt KEINE Web-Kundenbereiche; kein Konto für Techniker/Kunden.')),
      'password':(t('Contraseña PostgreSQL','PostgreSQL password','PostgreSQL-Passwort'),t('Secreto SQL runtime recuperado bajo comprobaciones privadas; enmascarado y distinto de contraseña web. No mostrar valores en manual, chat o captura.','Runtime SQL secret read under private checks; masked and distinct from web password. No values in manual, chat or screenshot.','SQL-Laufzeitgeheimnis unter privaten Prüfungen gelesen; maskiert und vom Webpasswort getrennt. Keine Werte in Handbuch, Chat oder Aufnahme.'))}
    if set(k for k,_ in pairs)!=set(descriptions) or len(pairs)!=8:
        raise ValueError('Database viewer fields lack exact documentary coverage')
    for key,literal in pairs:
        label,meaning=descriptions[key]
        field('database.'+key,"@('"+key+"','"+literal+"')",label,meaning,
            t('Sólo lectura y poblado después de validar servicio, identidad, recibos, manifiestos, hashes y ACL. Visor especializado: PowerShell5.1 Desktop x64, STA y administrador Windows.',
              'Read-only, populated only after validating service, identity, receipts, manifests, hashes and ACL. Specialised viewer: PowerShell5.1 Desktop x64, STA and Windows administrator.',
              'Nur lesbar, erst nach Dienst-, Identitäts-, Beleg-, Manifest-, Hash- und ACL-Prüfung gefüllt. Spezialisierter Betrachter: PowerShell5.1 Desktop x64, STA und Windows-Administrator.'),
            t('Error database_access_* vacía campos y no cambia instalación. No ampliar ACL para forzar lectura. La ventana no es la acción actual Acceso privado que abre Notepad.',
              'database_access_* failure clears fields without changing installation. Never widen ACL to force reading. Not the current Private access action opening Notepad.',
              'database_access_*-Fehler leert Felder ohne Installationsänderung. ACL nicht zum Erzwingen erweitern. Nicht die aktuelle Aktion Privater Zugang mit Notepad.'),
            source=DBVIEW,scope='specializedHistorical')
    field('database.installationSelector',"$selector=New-Object Windows.Forms.ComboBox",
        t('Selector de instalación del visor SQL','SQL-viewer installation selector','Installationsauswahl des SQL-Betrachters'),
        t('Opciones históricas Original (RackClick) y Restaurada (RC9); no descubrimiento general de todas las instalaciones.',
          'Historical Original (RackClick) and Restaurada (RC9) options; not general discovery of every installation.',
          'Historische Optionen Original (RackClick) und Restaurada (RC9); keine allgemeine Erkennung aller Installationen.'),
        t('Lista cerrada del código. Cada cambio borra campos/secretos previos, apaga revelado y revalida el vínculo; no incluir nombres/UUID privados adicionales.',
          'Closed source list. Each change clears earlier fields/secrets, hides passwords and revalidates binding; no additional private names/UUIDs.',
          'Geschlossene Quellliste. Wechsel leert vorige Felder/Geheimnisse, maskiert Passwörter und prüft Bindung neu; keine zusätzlichen privaten Namen/UUIDs.'),
        t('Servicio/identidad no admitidos se rechazan con database_access_*; no adaptar el auxiliar a otra instancia desde el manual.',
          'Unsupported service/identity rejects with database_access_*; never adapt helper to another instance from this manual.',
          'Nicht erlaubter Dienst/Identität wird mit database_access_* abgelehnt; Helfer nicht aus Handbuch auf andere Instanz anpassen.'),
        source=DBVIEW,scope='specializedHistorical')
    field('database.reveal',"$reveal.Text='Mostrar contrasenas'",
        t('Mostrar contraseñas','Show passwords','Passwörter anzeigen'),
        t('Conmutador local de máscara y atajos de ambos campos sensibles; no restablece ni exporta claves.',
          'Local mask/shortcut toggle for both sensitive fields; does not reset or export secrets.',
          'Lokaler Maskierungs-/Tastenkürzelschalter beider Geheimfelder; setzt keine Geheimnisse zurück oder exportiert sie.'),
        t('Desmarcado al seleccionar instalación. Mostrar sólo si no hay grabación, captura, pantalla compartida o terceros.',
          'Unchecked when selecting installation. Reveal only without recording, screenshot, screen sharing or bystanders.',
          'Bei Installationsauswahl aus. Nur ohne Aufnahme, Screenshot, Bildschirmfreigabe oder Dritte anzeigen.'),
        t('No se incluyen valores ni imágenes de secretos en esta referencia. Si falla lectura, no quedan campos válidos para revelar.',
          'No secret values/images are included in this reference. Failed reading leaves no valid fields to reveal.',
          'Diese Referenz enthält keine Geheimwerte/-bilder. Nach Lesefehler bleiben keine gültigen Felder zum Anzeigen.'),
        source=DBVIEW,scope='specializedHistorical')
    for key,marker,label,what,result in [
      ('select',"$selector.Add_SelectedIndexChanged",t('Seleccionar instalación del visor','Select viewer installation','Betrachterinstallation wählen'),
       t('Borra campos anteriores y valida la opción histórica antes de mostrarlos. No hace login SQL ni cambia contraseña.',
         'Clears earlier fields and validates historical option before showing values. Does not log in to SQL or change a password.',
         'Leert vorige Felder und prüft historische Option vor Anzeige. Keine SQL-Anmeldung oder Passwortänderung.'),
       t('Datos privados validados o rechazo; no prueba que una contraseña web guardada siga vigente.',
         'Validated private data or rejection; does not prove stored web password is still current.',
         'Geprüfte private Daten oder Ablehnung; belegt nicht fortdauernde Gültigkeit gespeicherten Webpassworts.')),
      ('reveal',"$reveal.Text='Mostrar contrasenas'",t('Mostrar/ocultar contraseñas','Reveal/hide passwords','Passwörter zeigen/verbergen'),
       t('Cambia máscara y atajos locales de campos sensibles. Nunca hacerlo para una captura documental.',
         'Changes local masking/shortcuts of sensitive fields. Never do this for a documentary screenshot.',
         'Ändert lokale Maskierung/Tastenkürzel der Geheimfelder. Nie für Dokumentationsaufnahme nutzen.'),
       t('Sólo cambio de vista local; no concesión de permisos o recuperación.',
         'Local view change only; not permission grant or recovery.',
         'Nur lokale Ansichtsänderung; keine Rechtevergabe oder Wiederherstellung.')),
      ('save',"$save.Text='Guardar ficha sin contrasenas'",t('Guardar ficha sin contraseñas','Save connection card without passwords','Verbindungskarte ohne Passwörter speichern'),
       t('Exporta metadatos de conexión a ficha privada; Format-RcDatabaseAccessMetadata no lee ni persiste los dos passwords. La ficha no es backup.',
         'Exports connection metadata into a private card; Format-RcDatabaseAccessMetadata neither reads nor persists either password. Card is not backup.',
         'Exportiert Verbindungsmetadaten in private Karte; Format-RcDatabaseAccessMetadata liest/speichert beide Passwörter nicht. Karte ist kein Backup.'),
       t('Ficha sin contraseñas guardada o código de rechazo; seguir tratando metadatos como privados.',
         'Password-free card saved or rejection code; still treat metadata as private.',
         'Passwortfreie Karte gespeichert oder Ablehnungscode; Metadaten weiter privat behandeln.')),
      ('close',"$close.Text='Cerrar'",t('Cerrar visor privado','Close private viewer','Privaten Betrachter schließen'),
       t('Cierra ventana y limpia campos/referencias de secretos al salir. No promete borrado físico universal de memoria administrada.',
         'Closes window and clears secret fields/references on exit. No universal physical erasure of managed memory is promised.',
         'Schließt Fenster und leert Geheimfelder/-referenzen beim Ende. Kein universelles physisches Löschen verwalteten Speichers zugesagt.'),
       t('database_access_window_closed sólo confirma cierre del auxiliar, no salud del servidor.',
         'database_access_window_closed confirms helper closure only, not server health.',
         'database_access_window_closed bestätigt nur Helferende, nicht Serverzustand.'))]:
        action('database.'+key,DBVIEW,marker,label,what,result,
            t('Auxiliar histórico especializado, no acceso general para cliente/técnico: confirmar edición, permisos y ausencia de grabación.',
              'Specialised historical helper, not general customer/technician access: check edition, privileges and no recording.',
              'Spezialisierter historischer Helfer, kein allgemeiner Kunden-/Technikerzugang: Edition, Rechte und Aufnahmefreiheit prüfen.'),
            scope='specializedHistorical')
    state('database-sql-bypasses-web-scope',DBVIEW,'SQL permite LECTURA/ESCRITURA sin ambitos web.',
        t('SQL directo no tiene ámbitos web','Direct SQL has no web scopes','Direktes SQL hat keine Webbereiche'),
        t('La cuenta runtime SQL puede leer/escribir datos sin el filtro de clientes del backend. No entregarla a lectores o técnicos como alternativa al login web.',
          'Runtime SQL can read/write data without backend customer filtering. Never give it to readers/technicians as a web-login alternative.',
          'SQL-Laufzeitkonto kann Daten ohne Backend-Kundenfilter lesen/schreiben. Nicht als Alternative zur Webanmeldung an Leser/Techniker geben.'),
        t('Mantener este auxiliar restringido al operador administrador y su procedimiento específico.',
          'Keep this helper restricted to administrator operator and its specific procedure.',
          'Helfer auf Administrator-Bediener und spezifisches Verfahren begrenzen.'),scope='specializedHistorical')

def append_historical_windows(field,action,state):
    history=t('Auxiliar ligado a una restauración RC9 histórica específica. No es instalador actual, descubrimiento general ni acceso aprobado para cualquier instancia.',
              'Helper bound to one specific historical RC9 restore. Not the current installer, general discovery or approval for arbitrary instances.',
              'An bestimmte historische RC9-Wiederherstellung gebundener Helfer. Kein aktueller Installer, allgemeine Erkennung oder Freigabe beliebiger Instanzen.')
    validation=t('Windows PowerShell5.1 Desktop x64, STA y administrador; vínculo de servicio/recibo/cuenta/ACL validado por este auxiliar. No adaptar constantes desde el manual.',
                 'Windows PowerShell5.1 Desktop x64, STA and administrator; this helper checks service/receipt/account/ACL binding. Never adapt constants from this manual.',
                 'Windows PowerShell5.1 Desktop x64, STA und Administrator; Helfer prüft Dienst-/Beleg-/Konto-/ACL-Bindung. Konstanten nicht aus Handbuch anpassen.')
    for key,marker,label,meaning in [
      ('url','$url=New-Object Windows.Forms.Label;',
       t('URL histórica del acceso RC9','Historical RC9 access URL','Historische RC9-Zugangs-URL'),
       t('Etiqueta con origen HTTPS fijo de esa restauración. Se documenta el significado, no una dirección vigente para el lector.',
         'Label with that restore fixed HTTPS origin. Meaning is documented, not a current address for the reader.',
         'Beschriftung mit festem HTTPS-Ursprung dieser Wiederherstellung. Dokumentiert Bedeutung, keine aktuelle Leseradresse.')),
      ('username','$username=New-Object Windows.Forms.TextBox;',
       t('Usuario de acceso RC9 (sólo lectura)','RC9 login user (read-only)','RC9-Anmeldebenutzer (nur lesbar)'),
       t('Usuario guardado de esa restauración; no lo crea ni cambia. Atajos deshabilitados.',
         'Saved user of that restore; neither created nor changed. Shortcuts disabled.',
         'Gespeicherter Benutzer dieser Wiederherstellung; nicht angelegt/geändert. Tastenkürzel deaktiviert.')),
      ('password','$password=New-Object Windows.Forms.TextBox;',
       t('Contraseña RC9 enmascarada','Masked RC9 password','Maskiertes RC9-Passwort'),
       t('Secreto guardado de la restauración, sólo lectura y máscara inicial. Puede quedar desactualizado si se cambió luego; nunca fotografiarlo.',
         'Saved restore secret, read-only and initially masked. May be stale after later change; never photograph it.',
         'Gespeichertes Wiederherstellungsgeheimnis, nur lesbar und zunächst maskiert. Nach Änderung eventuell veraltet; nie aufnehmen.')),
      ('reveal',"$reveal.Text='Mostrar contrasena'",
       t('Mostrar contraseña RC9','Show RC9 password','RC9-Passwort anzeigen'),
       t('Sólo alterna máscara local. No recupera factor MFA ni restablece contraseña.',
         'Only toggles local mask. Does not recover MFA or reset password.',
         'Schaltet nur lokale Maskierung um. Keine MFA-Wiederherstellung oder Passwortänderung.'))]:
        field('rc9-access.'+key,marker,label,meaning,validation,STOP,source=RC9VIEW,scope='specializedHistorical')
    for key,marker,label,what,result in [
      ('open',"$open.Text='Abrir RackClick'",t('Abrir RackClick histórico','Open historical RackClick','Historisches RackClick öffnen'),
       t('Abre exclusivamente el origen histórico fijado. No confirma que siga válido ni actualiza la red.',
         'Opens only the fixed historical origin. Does not establish continued validity or update networking.',
         'Öffnet nur festgelegten historischen Ursprung. Bestätigt keine fortdauernde Gültigkeit und aktualisiert kein Netz.'),
       t('Navegador abierto o aviso de fallo; no equivale a login confirmado.',
         'Browser opened or failure notice; not confirmed login.',
         'Browser geöffnet oder Fehlerhinweis; keine bestätigte Anmeldung.')),
      ('close',"$close.Text='Cerrar'",t('Cerrar acceso RC9','Close RC9 access','RC9-Zugang schließen'),
       t('Cierra visor, limpia campos y referencias de login; no promete borrado físico universal de memoria.',
         'Closes viewer and clears fields/login references; no universal physical memory erasure promised.',
         'Schließt Betrachter und leert Felder/Anmeldereferenzen; kein universelles physisches Speicherlöschen zugesagt.'),
       t('rc9_access_window_closed sólo describe cierre, no salud del servidor.',
         'rc9_access_window_closed only describes closure, not server health.',
         'rc9_access_window_closed beschreibt nur Ende, nicht Serverzustand.')),
      ('reveal',"$reveal.Text='Mostrar contrasena'",t('Mostrar/ocultar secreto RC9','Reveal/hide RC9 secret','RC9-Geheimnis zeigen/verbergen'),
       t('Conmutación visual del campo sensible; no usar durante capturas, grabación o pantalla compartida.',
         'Visual toggle of sensitive field; never use during screenshots, recording or screen sharing.',
         'Visuelles Umschalten des Geheimfelds; nie bei Aufnahme oder Bildschirmfreigabe.'),
       t('Sólo cambia vista local, no datos ni permisos.',
         'Changes local view only, not data or permissions.',
         'Ändert nur lokale Ansicht, keine Daten oder Rechte.'))]:
        action('rc9-access.'+key,RC9VIEW,marker,label,what,result,history,scope='specializedHistorical')
    for key,marker,label,meaning in [
      ('installation','$instances=New-Object Windows.Forms.ComboBox;',
       t('Instalación para Conectar aquí','Connect-here installation','Installation für Hier verbinden'),
       t('Lista candidatos históricos con recibo, servicio y puertos admitidos; prefiere restaurada cuando existe. No aplica a cualquier versión.',
         'Lists historical candidates with allowed receipt/service/ports; prefers restored when present. Not valid for every version.',
         'Listet historische Kandidaten mit erlaubtem Beleg/Dienst/Ports; bevorzugt vorhandene Wiederherstellung. Nicht für jede Version gültig.')),
      ('network','$addresses=New-Object Windows.Forms.ComboBox;',
       t('Red actual para Conectar aquí','Connect-here current network','Aktuelles Netz für Hier verbinden'),
       t('Selecciona sólo IPv4 Preferred de las dos redes históricas de casa/trabajo fijadas en código, con adaptador Up y métrica. No asigna IP a Windows ni representa cualquier LAN.',
         'Selects Preferred IPv4 only from two source-fixed historical home/work networks with Up adapter and metric. Does not assign Windows IP or represent arbitrary LANs.',
         'Wählt Preferred-IPv4 nur aus zwei quellfesten historischen Heim-/Arbeitsnetzen mit aktivem Adapter und Metrik. Weist keine Windows-IP zu und gilt nicht für beliebige LANs.'))]:
        field('here.'+key,marker,label,meaning,
            t('Candidatos y red se validan antes de delegar al motor fijado por hash. Herramienta histórica; cambio automático de red48 sigue bloqueado.',
              'Candidates/network checked before delegation to hash-pinned engine. Historical tool; automatic network48 remains blocked.',
              'Kandidaten/Netz vor Übergabe an hashgebundene Engine geprüft. Historisches Werkzeug; automatische Netzänderung48 bleibt gesperrt.'),
            t('here_no_installations / here_no_authorized_network: conservar estado y consultar procedimiento compatible, no ampliar rangos desde esta guía.',
              'here_no_installations / here_no_authorized_network: preserve state and consult compatible procedure; never widen ranges from this guide.',
              'here_no_installations / here_no_authorized_network: Zustand erhalten und kompatibles Verfahren lesen; Bereiche nicht aus Anleitung erweitern.'),
            source=HERE,scope='specializedHistorical')
    action('here.connect',HERE,"$connect.Text='Conectar y abrir RackClick'",
        t('Conectar y abrir RackClick (histórico)','Connect and open RackClick (historical)','Verbinden und RackClick öffnen (historisch)'),
        t('Delega un cambio de red/inicio al motor verificado sólo para perfiles admitidos. Puede escribir configuración/TLS/firewall/recibos; no es un botón inocuo de abrir URL.',
          'Delegates network change/start to verified engine only for supported profiles. May write configuration/TLS/firewall/receipts; not a harmless open-URL button.',
          'Übergibt Netzänderung/Start nur für unterstützte Profile an geprüfte Engine. Kann Konfiguration/TLS/Firewall/Belege schreiben; kein harmloser URL-Knopf.'),
        t('Sólo network_change_verified o network_existing_verified con ready e identidades/puertos coincidentes permite abrir URL. Un timeout deja intento pendiente, no cancelar/repetir.',
          'Only network_change_verified or network_existing_verified with ready and matching identities/ports permits URL open. Timeout leaves pending attempt; never cancel/repeat blindly.',
          'Nur network_change_verified oder network_existing_verified mit ready und passenden Identitäten/Ports erlaubt URL. Timeout hinterlässt offenen Versuch; nicht blind abbrechen/wiederholen.'),
        t('No ejecutar para Online20/48. Para perfil histórico autorizado, contrastar instancia, red y hash del motor antes de actuar.',
          'Do not run for Online20/48. For an authorised historical profile check instance, network and engine hash before acting.',
          'Nicht für Online20/48 ausführen. Für freigegebenes historisches Profil vorher Instanz, Netz und Engine-Hash prüfen.'),
        scope='specializedHistorical')
    state('here-pending',HERE,'here_operation_pending_do_not_repeat',
        t('Conectar aquí: operación pendiente','Connect here: operation pending','Hier verbinden: Vorgang offen'),
        t('El límite de espera no certifica que el motor se detuvo. Se conservan informe e intento; no detener servicios manualmente.',
          'Wait limit does not establish engine termination. Report/attempt retained; never stop services manually.',
          'Wartegrenze belegt kein Engine-Ende. Bericht/Versuch bleiben; Dienste nicht manuell stoppen.'),STOP,scope='specializedHistorical')

def online_errors(read,line,state):
    source='\n'.join(read(ONLINE))
    actual={m[1] for m in re.findall(r"""Stop-Online\s+(['"])([a-z0-9_]+)\1""",source)}
    groups=[
      ('host',['host_not_supported','admin_required'],
       t('Host o privilegios no admitidos','Unsupported host or privileges','Nicht unterstützter Host oder Rechte'),
       t('Se rechaza sistema/rol/arquitectura no admitidos o falta elevación de Windows.',
         'Unsupported system/role/architecture or missing Windows elevation is rejected.',
         'Nicht unterstütztes System/Rolle/Architektur oder fehlende Windows-Erhöhung wird abgelehnt.'),
       t('Comprobar requisitos del servidor y abrir como administrador sólo en el host previsto. Un DC requiere otra VM; no debilitar validación.',
         'Check server requirements and open as administrator only on intended host. A DC needs another VM; never weaken validation.',
         'Servervoraussetzungen prüfen und nur auf vorgesehenem Host erhöht öffnen. DC benötigt andere VM; Prüfung nicht abschwächen.')),
      ('existing',['existing_account','existing_installation','existing_service'],
       t('Estado anterior detectado','Previous state detected','Vorheriger Zustand erkannt'),
       t('El flujo Online20 exige host limpio y detecta cuenta, servicio o instalación anteriores.',
         'Online20 requires a clean host and detected an existing account, service or installation.',
         'Online20 verlangt sauberen Host und erkennt vorhandenes Konto, Dienst oder Installation.'),
       t('Conservar lo existente y usar su panel/recibo o preparar otra máquina limpia. No borrar cuentas o bases para forzar este lanzador.',
         'Preserve existing state and use its panel/receipt or prepare another clean machine. Never delete accounts/databases to force this launcher.',
         'Vorhandenes erhalten und dessen Panel/Beleg nutzen oder anderen sauberen Rechner vorbereiten. Keine Konten/DB zum Erzwingen löschen.')),
      ('consent',['downloads_not_accepted'],
       t('Adquisición no aceptada','Acquisition not accepted','Bezug nicht bestätigt'),
       t('No se recibió el consentimiento exacto ADQUIRIR o faltó aceptación explícita no interactiva.',
         'Exact ADQUIRIR consent or explicit noninteractive acceptance was missing.',
         'Exakte ADQUIRIR-Zustimmung oder ausdrückliche nichtinteraktive Zustimmung fehlt.'),
       t('Leer condiciones y decidir; cancelar es válido. Sólo reabrir el flujo voluntariamente, sin aceptar en nombre del usuario.',
         'Read terms and decide; cancelling is valid. Reopen voluntarily only; never consent for the user.',
         'Bedingungen lesen und entscheiden; Abbruch ist gültig. Nur freiwillig neu öffnen; nicht für Benutzer zustimmen.')),
      ('integrity',['package_pin_invalid','package_python_pin_invalid','core_hash_mismatch','download_hash_mismatch','download_size_mismatch','provider_recipe_pin_invalid','python_signature_invalid','native_hash_mismatch','native_tree_mismatch'],
       t('Integridad o identidad sin confirmar','Integrity or identity unconfirmed','Integrität oder Identität unbestätigt'),
       t('Pins, tamaño, SHA, firma del proveedor o árbol nativo no coinciden con la referencia fijada.',
         'Pins, length, SHA, vendor signature or native tree differ from the pinned reference.',
         'Pins, Größe, SHA, Anbieterunterschrift oder nativer Baum weichen von festgelegter Referenz ab.'),
       t('Detener ejecución y conservar muestra/informe. Obtener la misma edición desde publicación confiable con hash externo en carpeta nueva sólo tras comprobar que no sigue un hijo activo. No cambiar pins o firma para pasar.',
         'Stop execution and preserve sample/report. Obtain same edition from trusted publication with external hash into new folder only after checking no child remains active. Never change pins/signature to pass.',
         'Ausführung stoppen und Muster/Bericht erhalten. Dieselbe Edition aus vertrauenswürdiger Veröffentlichung mit externem Hash erst nach Prüfung auf aktive Kindprozesse neu beziehen. Pins/Signatur nicht ändern.')),
      ('download-policy',['download_origin_invalid','download_redirect_limit','provider_profile_invalid'],
       t('Origen o perfil de descarga rechazado','Download origin/profile rejected','Download-Ursprung/-Profil abgelehnt'),
       t('URL, redirección o receta del proveedor incumple la lista/política cerrada.',
         'URL, redirects or provider recipe violate the closed policy/list.',
         'URL, Weiterleitungen oder Anbieterrezept verletzen geschlossene Richtlinie/Liste.'),
       t('No usar espejos arbitrarios, quitar HTTPS o ampliar allowlist. Revisar proxy/URL y publicación con el mantenedor; conservar informe.',
         'No arbitrary mirrors, disabling HTTPS or broader allowlist. Review proxy/URL/publication with maintainer; retain report.',
         'Keine beliebigen Spiegel, HTTPS-Abschaltung oder breitere Allowlist. Proxy/URL/Veröffentlichung mit Betreuer prüfen; Bericht erhalten.')),
      ('transport',['download_http_failed','download_unavailable'],
       t('Descarga no disponible','Download unavailable','Download nicht verfügbar'),
       t('Fallo HTTP, socket, lectura o límite temporal durante transferencia; archivo parcial no está autorizado.',
         'HTTP, socket, read or time-limit failure during transfer; partial file is not approved.',
         'HTTP-, Socket-, Lese- oder Zeitlimitfehler bei Übertragung; Teildatei ist nicht freigegeben.'),
       t('Comprobar Internet, proxy y hora local sin desactivar TLS. Conservar intento; volver a descargar sólo mediante flujo revisado y destino nuevo, nunca ejecutar el parcial o repetir instalación delegada.',
         'Check Internet, proxy and local time without disabling TLS. Preserve attempt; redownload only via reviewed flow/new destination, never execute partials or repeat a delegated installation.',
         'Internet, Proxy und Uhrzeit ohne TLS-Abschaltung prüfen. Versuch erhalten; nur über geprüftes Verfahren/neues Ziel erneut laden, keine Teildateien ausführen oder übergebene Installation wiederholen.')),
      ('destinations',['stage_exists','provider_cache_exists','archive_destination_exists'],
       t('Destino ya existente','Destination already exists','Ziel bereits vorhanden'),
       t('El directorio exclusivo de staging/caché/extracción ya existe; no se adopta ni sobrescribe.',
         'Exclusive staging/cache/extraction directory already exists; it is not adopted or overwritten.',
         'Exklusives Staging-/Cache-/Entpackverzeichnis besteht bereits; wird nicht übernommen oder überschrieben.'),
       t('Conservar carpeta e informe y verificar si pertenece a un intento activo. Elegir otra ejecución/destino nuevo sólo con el procedimiento correspondiente; no borrar por nombre.',
         'Preserve folder/report and check whether it belongs to an active attempt. Choose a fresh run/destination only under matching procedure; never delete by name.',
         'Ordner/Bericht erhalten und Zugehörigkeit zu aktivem Versuch prüfen. Neuen Lauf/Ziel nur nach passendem Verfahren wählen; nicht nach Namen löschen.')),
      ('filesystem',['stage_create_failed','stage_acl_invalid','path_reparse','argument_invalid','provider_cache_incomplete'],
       t('Ruta, permisos o preparación local inválidos','Invalid local path, permissions or preparation','Ungültiger lokaler Pfad, Rechte oder Vorbereitung'),
       t('Creación exclusiva, DACL, ruta sin reparse, argumentos o conjunto de caché no cumplen el contrato.',
         'Exclusive creation, DACL, non-reparse path, arguments or cache set violate the contract.',
         'Exklusive Anlage, DACL, Pfad ohne Umleitung, Argumente oder Cache-Set verletzen Vertrag.'),
       t('Detener y revisar ruta/ACL con el operador, sin ampliar permisos ni sustituir archivos. Conservar contenido ajeno o parcial y recoger diagnóstico.',
         'Stop and review path/ACL with operator; never broaden permissions or replace files. Preserve foreign/partial contents and collect diagnostics.',
         'Anhalten und Pfad/ACL mit Bediener prüfen, ohne Rechteerweiterung oder Dateiersatz. Fremde/partielle Inhalte erhalten und Diagnose sammeln.')),
      ('archive',['archive_layout_invalid','archive_path_invalid','archive_reparse','archive_size_invalid'],
       t('Archivo comprimido fuera de perfil','Archive outside accepted profile','Archiv außerhalb erlaubten Profils'),
       t('Estructura ZIP, nombres, enlaces o tamaños incumplen el perfil seguro de extracción.',
         'ZIP structure, names, links or sizes violate the safe extraction profile.',
         'ZIP-Struktur, Namen, Verknüpfungen oder Größen verletzen sicheres Entpackprofil.'),
       t('No extraer manualmente para saltar el rechazo. Conservar ZIP y hash; contrastar publicación con mantenedor y adquirir copia válida si procede.',
         'Never extract manually to bypass rejection. Preserve ZIP/hash; check publication with maintainer and obtain valid copy where appropriate.',
         'Nicht manuell zum Umgehen entpacken. ZIP/Hash erhalten; Veröffentlichung mit Betreuer prüfen und gegebenenfalls gültige Kopie beziehen.')),
      ('assembly',['assembler_failed','assembler_output_or_timeout_limit','assembler_receipt_invalid','native_launcher_missing','native_launch_failed'],
       t('Ensamblado o delegación sin confirmar','Assembly or delegation unconfirmed','Zusammenbau oder Übergabe unbestätigt'),
       t('El ensamblador falló, excedió límites, produjo recibo inválido o el lanzador nativo no se encontró/confirmó.',
         'Assembler failed, exceeded limits, returned invalid receipt or native launcher was missing/unconfirmed.',
         'Zusammenbau fehlgeschlagen, Grenzen überschritten, Beleg ungültig oder nativer Starter fehlt/unbestätigt.'),
       t('Conservar staging/resultado y comprobar proceso e intento antes de repetir. No declarar instalado por ventana abierta ni borrar parciales; entregar diagnóstico sanitizado.',
         'Preserve staging/result and inspect process/attempt before retry. Never declare installed from open window or delete partials; provide sanitised diagnostics.',
         'Staging/Ergebnis erhalten und Prozess/Versuch vor Wiederholung prüfen. Offenes Fenster belegt keine Installation; Teildaten nicht löschen, bereinigte Diagnose liefern.')),
      ('unexpected',['unexpected_error'],
       t('Error no clasificado','Unclassified error','Nicht klassifizierter Fehler'),
       t('El límite exterior no reconoció un código online20 válido; no hay causa operativa identificada sólo por ese nombre.',
         'Outer boundary did not recognise a valid online20 code; the name alone does not identify an operational cause.',
         'Äußere Grenze erkennt keinen gültigen online20-Code; Name allein bestimmt keine operative Ursache.'),
       t('Conservar resultado y etapa, no publicar stderr o privados completos y solicitar diagnóstico dirigido sin reintentar a ciegas.',
         'Preserve result/stage, never publish complete stderr/private files, and request directed diagnostics without blind retry.',
         'Ergebnis/Phase erhalten, keine vollständigen stderr/Privatdateien veröffentlichen und gezielte Diagnose ohne blindes Wiederholen anfordern.'))]
    covered={code for _,codes,*_ in groups for code in codes if code!='unexpected_error'}
    if covered!=actual:raise ValueError('Online error codes lack exact coverage: '+repr(sorted(covered^actual)))
    result=[]
    for key,codes,label,meaning,resolution in groups:
        refs=[{'code':c,'source':ONLINE,'line':line(ONLINE,"return 'unexpected_error'" if c=='unexpected_error' else "Stop-Online '"+c+"'")} for c in codes]
        result.append({'id':'online.error.'+key,'source':ONLINE,'line':refs[0]['line'],'label':label,
            'codes':codes,'aliases':{'jsonCode':codes,'exceptionPrefix':'online20:<code>'},
            'meaning':meaning,'resolution':resolution,'safeRetry':t('No reintento automático. Antes de nueva ejecución, verificar que no hay intento delegado activo y usar destino nuevo compatible.',
                'No automatic retry. Before another run, verify no delegated attempt remains active and use a compatible new destination.',
                'Keine automatische Wiederholung. Vor neuem Lauf prüfen, dass kein übergebener Versuch aktiv ist, und kompatibles neues Ziel nutzen.'),
            'codeReferences':refs,'availability':availability('native20Documented')})
    return result

def selftest(root=ROOT):
    """Negative documentary gates with in-memory strings; no source mutation."""
    baseline=build(root)
    ui=(root/UI).read_text('utf-8-sig')
    backup=SERVER+'MfaBackupInventoryCommand.cs'
    backup_text=(root/backup).read_text('utf-8-sig')
    database=(root/DBVIEW).read_text('utf-8-sig')
    online=(root/ONLINE).read_text('utf-8-sig')
    maintenance='tools/windows/Invoke-RackClickMfaKeyMaintenance.ps1'
    maintenance_text=(root/maintenance).read_text('utf-8-sig')
    probes=[
      ('new_form_button',UI,ui+"\n$reviewExtra=New-Object Windows.Forms.Button;$reviewExtra.Text='Review extra'\n",'Windows controls'),
      ('new_form_checkbox',UI,ui+"\n$reviewExtra=New-Object Windows.Forms.CheckBox;$reviewExtra.Text='Review extra'\n",'Windows controls'),
      ('new_form_editable_field',UI,ui.replace(' bindAddress=@(', " reviewExtra=@('Review extra','')\n bindAddress=@(",1),'Installer editable fields'),
      ('new_snapshot_field',backup,backup_text.replace('SnapshotFields = ["operation",','SnapshotFields = ["reviewExtraRequired", "operation",',1),'CLI parser fields'),
      ('new_database_field',DBVIEW,database.replace("@('publicOrigin','URL web')","@('reviewExtra','Review extra'),@('publicOrigin','URL web')",1),'Database viewer fields'),
      ('new_database_button',DBVIEW,database+"\n$reviewExtra=New-Object Windows.Forms.Button;$reviewExtra.Text='Review extra'\n",'Windows controls'),
      ('new_online_error',ONLINE,online+'\nStop-Online "review_extra_error"\n','Online error codes'),
      ('sensitive_parameter_type',maintenance,maintenance_text.replace('[Security.SecureString]$OwnerPassword','[string]$OwnerPassword',1),'Sensitive operator input type')]
    outcomes=[]
    for name,path,modified,expected in probes:
        original=(root/path).read_bytes()
        if modified==(root/path).read_text('utf-8-sig'):raise ValueError('Documentary mutation did not apply: '+name)
        try:build(root,{path:modified})
        except ValueError as error:
            if expected not in str(error):raise ValueError('Negative rejected for wrong reason: '+name+' / '+str(error))
            outcomes.append({'case':name,'uncoveredSurfaceRejected':True,'sourceModifiedOnDisk':False})
        else:raise ValueError('Undocumented source extension accepted: '+name)
        if (root/path).read_bytes()!=original:raise ValueError('Source unexpectedly changed: '+name)
    mode=next(f for f in baseline['fields'] if f['id']=='mode')
    assert mode['availability']['scope']!='blocked48'
    assert mode['availability']['variants']['New']['scope']=='native20Documented'
    assert mode['availability']['variants']['Restore']['scope']=='blocked48'
    assert len([f for f in baseline['fields'] if f['id'].startswith('database.')])==10
    assert any(p['path']==DBVIEW for p in baseline['sourcePins'])
    assert len(baseline['coverage']['onlineStopCodes'])==37
    print(json.dumps({'result':'PASS','mode':'selftest','negativeGates':outcomes,
        'newVersusRestoreSeparated':True,'databaseViewerCovered':True,'onlineStopCodes':37,
        'operatorExecution':False,'sourceMutations':'memory only'}))

def main(argv=None):
    parser=argparse.ArgumentParser(description=__doc__)
    mode=parser.add_mutually_exclusive_group(required=True)
    mode.add_argument('--write',action='store_true')
    mode.add_argument('--check',action='store_true')
    mode.add_argument('--selftest',action='store_true')
    args=parser.parse_args(argv)
    if args.selftest:return selftest()
    data=build()
    text=json.dumps(data,ensure_ascii=False,indent=2)+'\n'
    target=ROOT/TARGET
    if args.write:
        target.parent.mkdir(parents=True,exist_ok=True)
        target.write_text(text,'utf-8')
    else:
        if not target.is_file() or target.read_text('utf-8')!=text:
            raise SystemExit('Windows manual reference differs from pinned source; regenerate deliberately.')
    print(json.dumps({'result':'PASS','mode':'write' if args.write else 'check',
        'fields':len(data['fields']),'actions':len(data['actions']),'states':len(data['states']),
        'cliInterfaces':len(data['cliInterfaces']),'cliSuboperations':sum(len(x['operations']) for x in data['cliInterfaces']),
        'sourcePins':len(data['sourcePins']),'onlineStopCodes':len(data['coverage']['onlineStopCodes']),
        'sourceOnly':True,'operatorExecution':False}))

if __name__=='__main__':main()
