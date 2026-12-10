# RackClick

Der Quellstand enthält Dokumentprofile pro Kunde, QR-Codes und Exporte für Racks, mehrsprachige Anzeigeeinstellungen und die HTTPS-Zertifikatsverwaltung für das separate Windows-Labor. [Zertifikatsverwaltung und Verfügbarkeit](docs/HTTPS-CERTIFICATES-STATUS.md) · [Nummerierter Entwicklungsplan](docs/PLAN-PUBLICO-271.html).

**[English](README.md) · [Deutsch](README.de.md) · [Español](README.es.md)**

**Detailliertes HTML-Handbuch nach Profil:** [ZIP herunterladen](https://github.com/was-car/RackClick/raw/refs/heads/main/docs/manual/RackClick-Manual-EN-DE-ES-03.zip) · [so öffnen](docs/manual/README.md). Installation, Administration, Technik, kundenspezifischer Zugriff und MFA: 62 Kapitel, 215 Schritte je Sprache und bebilderte Anleitungen.

RackClick dokumentiert ein Netzwerk so, wie man es vor Ort vorfindet: **Kunden, Räume, Racks, Geräte und ihre tatsächlichen Ports**. Rack öffnen, zwischen Vorder- und Rückseite wechseln und mit **Klick–Klick** zwei kompatible Ports auswählen, um ein Kabel zu dokumentieren. Seine Endpunkte lassen sich durch die Kundeninfrastruktur verfolgen, ohne den physischen Zusammenhang zu verlieren.

Der Server speichert das gemeinsame Inventar in PostgreSQL und prüft Kundenzugriff und Berechtigungen jedes Benutzers. Die Hierarchie lautet **Systemhaus → Kunden → Standorte → Gebäude → Räume → Racks → Geräte → Ports und Verbindungen**. Netzwerkdosen und Endgeräte im Raum gehören ebenfalls dazu.

![RackClick-Rackansicht mit nummerierten Bedienelementen](docs/images/guide51/02-rack-de.png)

## Mit der aktuellen Demo für 50 Kunden beginnen

Die bebilderte Anleitung **[Erste Schritte: herunterladen, starten und erkunden](docs/ERSTE-SCHRITTE.de.md)** zeigt PowerShell, Voraussetzungen, den Build der aktuellen Quellen, den lokal erzeugten Zugang sowie erste Rack-, Geräte- und Sicherungsaktionen.

Die aktuellen Quellen verwenden **Schema 52**. Der neue Starter `tools/start_demo50.py` erzeugt ein getrenntes lokales Labor mit **50 synthetischen Kunden**, 180 Racks, 1563 Geräten, 20665 Ports und 2207 Verbindungen. Die fiktiven Unternehmen haben 17 englische, 17 deutsche und 16 spanische Namen. Es gibt kein gemeinsames Demopasswort und keine importierten Benutzerkonten.

Dies ist eine **Quellcode-Demo für Windows x64**, keine Installation als Windows-Dienst. Sie verwendet HTTP ausschließlich auf Loopback, deaktiviert MFA ausdrücklich, erzeugt bei jedem Start eine neue Datenbank und zufällige Zugangsdaten und beendet nur ihre eigenen Prozesse. Die Anleitung erklärt, wie ein Inventarexport vor dem Beenden erhalten bleibt. Der erste Download und Build kann länger dauern als der anschließende Rundgang.

## Was Sie erkunden können

- Interaktive Vorder-/Rückseiten, Fachböden und darauf montierte Desktopgeräte, Anschlussgruppen, Portzustände, PoE-Dokumentation und physische Verkabelung.
- Durchsuchbarer Hardwarekatalog: **884 Profilrevisionen für 877 unterschiedliche kommerzielle Modelle**, einschließlich der ursprünglichen 506er-Auswahl, deutscher Providerrouter und Repeater. Eine Revision ist kein zusätzliches physisches Modell. Gerätezeichnungen sind technische Darstellungen, keine Live-Überwachung.
- Änderungen im jeweiligen Kundenbereich, Benutzer- und Kundengruppen, Fähigkeiten, Auditprotokoll und vom Server bestätigte Speicherung.
- Geprüftes Rückgängig/Wiederholen mit aktuellen Berechtigungen und Konfliktprüfung; spätere Änderungen anderer Techniker werden nicht überschrieben.
- Inventarimport/-export, JSON/CSV/XLSX/SVG-Berichte, Snapshots und Suche. Kundenweiser und globaler Ersatz verlangen ausdrückliche Vorschau und Rettungskopie; Inventar-JSON ist keine vollständige PostgreSQL-/Serversicherung.
- Englische, deutsche und spanische Oberfläche. Selbst eingegebene Namen bleiben unverändert.

Native MFA und ihre Verwaltung gehören zum Windows-Bereitstellungsweg. Reguläre Benutzer, Techniker und Kundenadministratoren erhalten **45 Tage** vor der MFA-Pflicht; globale Systemhausadministratoren sind ausgenommen. **Die Loopback-Quellcode-Demo prüft weder native MFA noch die Verwahrung ihrer Schlüssel.**

## Windows-Server-Installer: eine andere Version

Die vorhandene **[Windows-Online20-Release](https://github.com/was-car/RackClick/releases/tag/windows-online20-schema48-admin-data)** ist ein historischer Testinstaller mit **Schema 48**. Ihre [Installationsanleitung](docs/INSTALACION20-PASO-A-PASO.md) setzt einen frischen Windows Server 2025 x64 mit Desktopdarstellung, Internet und Windows-Administratorrechten voraus; Domänencontroller sind ausgeschlossen.

**Online20 enthält nicht alle aktuellen Schema-52-Funktionen**, insbesondere nicht den neuen globalen Ersatz eines bereits gefüllten Inventars. Eine Repository-Aktualisierung ersetzt dieses ZIP nicht, aktualisiert keine installierten Server und bestätigt keinen neuen Windows-Installer. Die aktuelle Oberfläche ist über die Quellcode-Demo erreichbar; für Online20 gelten weiterhin dessen eigene Anleitung und Prüfsumme.

## Stand und Verzeichnisse · 2. Dezember 2026

Der aktuelle Entwicklungskandidat ist technisch geprüft. Produktion, Installer und endgültige Benutzerabnahme bleiben im **[nummerierten Plan](docs/PLAN-PENDIENTES-NUMERADO.md)** und der [zentralen Roadmap](docs/HOJA-DE-RUTA-MAESTRA.md) nachverfolgbar. Nachweise benennen die tatsächlich ausgeführten Prüfungen; veröffentlichte Quellen bedeuten keine Produktionsfreigabe. Automatische SNMP-/LLDP-Erkennung und echte Identitätsföderation sind späterer Umfang.

**Technik:** React/JavaScript, C#/ASP.NET Core/.NET 10, PostgreSQL 17, direkter Npgsql-Zugriff und SQL-Migrationen. Die festgeschriebenen Werkzeuge und Abhängigkeitssperren verwenden.

| Verzeichnis | Inhalt |
|---|---|
| `development/frontend/` | Oberfläche, interaktive Profile und Frontendtests |
| `development/server/` | Server, Domäne, SQL-Migrationen und Tests |
| `development/hardware/` | Hardwarekatalog und Modellreferenzen |
| `development/examples/demo50-trilingual03/` | Reines Inventar für 50 Kunden und dessen Betrachter |
| `tools/` | Demo-, Build-, Prüf- und Windows-Betriebswerkzeuge |
| `docs/` | Bebilderte Anleitungen, Verträge, Entscheidungen und Planung |
| `reference/` | Übernommene Offline-Referenz für den Build |

Private Datenbanken, Zugangsdaten, Zertifikate, MFA-Schlüssel und Buildprotokolle sind ausgeschlossen. Die [Drittanbieterhinweise](THIRD-PARTY-NOTICES.md) gelten; die Sichtbarkeit des Repositorys erteilt keine neue Lizenz für RackClick oder Herstellerfotos.
