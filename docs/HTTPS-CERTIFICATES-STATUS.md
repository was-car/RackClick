# HTTPS certificates · Certificados HTTPS · HTTPS-Zertifikate

[Windows network maintenance · Cambio de red · Netzwerkwechsel](WINDOWS-NETWORK-MAINTENANCE.md) · [TLS renewal · Renovación · Erneuerung](WINDOWS-TLS-RENEWAL.md)

## English

In the Windows development lab, a global administrator can open **Administration → HTTPS certificates**, select a password-protected **PFX or P12** file, enter its file password and review the issuer, expiry and SHA-256 fingerprint. To apply the change, enter your RackClick account password. RackClick opens a new HTTPS connection to check the certificate actually served and the server's readiness. If the certificate has already expired or the site is unreachable, use local recovery.

The lab accepts files up to 1 MiB containing the server certificate and its private RSA key of at least 3072 bits. The certificate must match the configured host and have a trusted chain. Online20 (schema 48) serves HTTPS. Its dashboard and the source demo have no button to apply a PFX. ML-DSA-65 was tested in a separate TLS lab; integration into the RackClick server is a future task. [Getting started](FIRST-STEPS.en.md)

The dashboard, API and Windows operator sources for PFX/P12 replacement are available here. The operator currently runs the replacement only in the local loopback lab. [Dashboard](../development/frontend/src/HttpsCertificateUpload.jsx) · [Server API](../development/server/src/RackClick.Server/HttpsCertificateImport.cs) · [Windows lab operator](../tools/windows/tls-lab/Invoke-RackClickDashboardCertificate.ps1)

## Español

En el laboratorio de desarrollo de Windows, un administrador global puede abrir **Administración → Certificados HTTPS**, elegir un **PFX o P12** con contraseña y pulsar **Revisar certificado**. El panel muestra el emisor, el vencimiento y la huella SHA-256. Para aplicarlo, introduce tu contraseña de RackClick. El sistema abre otra conexión HTTPS para comprobar qué certificado sirve y si la aplicación responde. Si el certificado ya venció o el sitio dejó de responder, se necesita la recuperación local.

El laboratorio admite archivos de hasta 1 MiB con el certificado de servidor y su clave RSA privada de al menos 3072 bits. El certificado debe corresponder al nombre o IP configurado y su cadena debe ser de confianza. Online20 (esquema 48) ofrece acceso HTTPS. Su panel y la demo de fuentes carecen del botón para aplicar un PFX. ML-DSA-65 se probó en un ensayo TLS separado y su integración en el servidor RackClick queda como proyecto futuro. [Primeros pasos](PRIMEROS-PASOS.es.md)

Las fuentes del panel, la API y el operador Windows para sustituir un PFX/P12 están publicadas aquí. El operador aplica el cambio únicamente en el laboratorio local (loopback). [Panel](../development/frontend/src/HttpsCertificateUpload.jsx) · [API del servidor](../development/server/src/RackClick.Server/HttpsCertificateImport.cs) · [Operador Windows de laboratorio](../tools/windows/tls-lab/Invoke-RackClickDashboardCertificate.ps1)

## Deutsch

Im Windows-Entwicklungslabor können globale Administratoren unter **Verwaltung → HTTPS-Zertifikate** eine kennwortgeschützte **PFX- oder P12-Datei** auswählen. Nach Eingabe des Dateikennworts zeigt **Zertifikat prüfen** den Aussteller, die Gültigkeit und den SHA-256-Fingerabdruck an. Zum Anwenden ist das RackClick-Kontokennwort erforderlich. RackClick baut eine neue HTTPS-Verbindung auf und prüft das ausgelieferte Zertifikat und die Betriebsbereitschaft des Servers. Bei abgelaufenem Zertifikat oder nicht erreichbarem Server ist die lokale Wiederherstellung erforderlich.

Das Labor akzeptiert Dateien bis 1 MiB mit dem Serverzertifikat und dessen privatem RSA-Schlüssel mit mindestens 3072 Bit. Das Zertifikat muss zum konfigurierten Host passen und eine vertrauenswürdige Zertifikatskette besitzen. Online20 (Schema 48) bietet HTTPS-Zugriff. Weder das Dashboard dieser Version noch die Quellcode-Demo bieten eine Schaltfläche zum Anwenden einer PFX-Datei. ML-DSA-65 wurde in einem separaten TLS-Labor erprobt. Die Integration in den RackClick-Server ist als künftiges Projekt vorgesehen. [Erste Schritte](ERSTE-SCHRITTE.de.md)

Der Quellcode für das Dashboard, die API und das Windows-Skript zum Austausch einer PFX/P12-Datei ist hier verfügbar. Das Skript wendet die Änderung derzeit ausschließlich im lokalen Testlabor über die Loopback-Adresse an. [Dashboard](../development/frontend/src/HttpsCertificateUpload.jsx) · [Server-API](../development/server/src/RackClick.Server/HttpsCertificateImport.cs) · [Windows-Laborskript](../tools/windows/tls-lab/Invoke-RackClickDashboardCertificate.ps1)
