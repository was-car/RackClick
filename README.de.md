# RackClick

**[English](README.md) · [Deutsch](README.de.md) · [Español](README.es.md)**

RackClick dokumentiert Netzwerkinfrastruktur mit einer interaktiven Ansicht von Racks, Geräten und physischen Verbindungen. Mit **Click–Click** zwei Ports auswählen, ein Kabel dokumentieren und seine Endpunkte durch die Kundeninfrastruktur verfolgen.

Der Server verbindet die bewährte Offline-Oberfläche mit gemeinsam genutzten Daten und serverseitigen Berechtigungen. Die Hierarchie lautet **Systemhaus → Kunden → Standorte → Gebäude → Räume → Racks → Geräte → Ports und Verbindungen**. Datendosen und Endgeräte im Raum gehören ebenfalls zum Inventar.

## Auf Windows Server installieren

Den **[Windows-Installer Online20](https://github.com/was-car/RackClick/releases/tag/windows-online20-schema48-admin-data)** mit externerSHA256 herunterladen und die **[vollständige Anleitung EN/DE/ES](docs/INSTALACION20-PASO-A-PASO.md)** befolgen. ÖffentlicherDownload ohneGitHubKonto. Neuer Windows Server2025 x64 mit Desktopdarstellung undInternet; keinDomänencontroller. Abhängigkeiten werden direkt bei offiziellenAnbietern bezogen und geprüft; keineKompilierung erforderlich.

Unter **Administration → Daten und Inventarkopien** lassen sich50Beispielkunden in ein leeresInventar laden, eineKopie allerKunden herunterladen oder dieseJSONDatei nachVorschau in eineranderenleerenInstallation wiederherstellen. Konten, Berechtigungen undMFA amZiel bleiben unverändert. DieDatei enthält nurInventar, keineAnmeldung, privaten/geteiltenVorlagen oderWindowskonfiguration. VollständigesRestore48 undautomatischeNetzänderungen48 bleiben gesperrt.

Edition20 enthält den neuenAdministrationsbereich; dernativeNeuinstallationstest steht noch aus. Der [erhalteneTest vonEdition19](docs/PUBLICACION-ONLINE19-12-11-2026.md) prüfteDienst,HTTPS,50Kunden undNeustartpersistenz inB; diefrüheautomatischePrüfung schlugfehl, diemanuellebestand. Dasist keinNachweis einerInstallation20. Testkandidat, keineProduktionsabnahme.

## Enthaltene Funktionen

- Interaktive Vorder- und Rückansichten, physische Montage und Fachböden, Portzustände, Verkabelung sowie Stromversorgung und PoE-Dokumentation.
- Durchsuchbarer Hardwarekatalog mit **884 Profilrevisionen für 877 unterschiedliche kommerzielle Modelle**, einschließlich der ursprünglichen Auswahl von 506 Modellen sowie deutscher Providerrouter und Repeater. Eine Revision ist kein zusätzliches physisches Modell.
- Gemeinsames Inventar, Kundenbereiche, Benutzer- und Kundengruppen, Berechtigungen, Auditprotokoll und bestätigte Schreibvorgänge.
- Native MFA-Registrierung, MFA-Anmeldung und Benutzerverwaltung. Die Richtlinie sieht **45 Tage** bis zur MFA-Pflicht vor; globale Systemhausadministratoren sind ausgenommen.
- Anwendungssprachen **Englisch, Deutsch und Spanisch**. Projektübersicht und Anleitung zur Quelldemo liegen in diesen drei Sprachen vor; historische technische Aufzeichnungen behalten ihre ursprüngliche Sprache.

## Quellen ausprobieren

> Die aktuellen main-Quellen verwenden Schema 49. Die ältere Quelldemo-Anleitung beschreibt den geprüften Ablauf für48; ihr Starter akzeptiert49 noch nicht. Für eine direkt nutzbare Installation Online20 verwenden. Entwicklerprüfungen für49: [Anleitung](docs/I02-04-VERIFICACION-REPRODUCIBLE.md).

Die **[Windows-Anleitung zur Quelldemo](docs/GETTING-STARTED.de.md)** beschreibt Voraussetzungen, Klonen, offiziell bezogene und festgelegte Werkzeuge, Build, Prüfung, Anmeldung und Beenden.

Das Beispiel enthält **10 synthetische Kunden, 68 Racks, 311 Geräte, 5.408 Ports und 623 Verbindungen**. Es enthält ausschließlich Inventar, keine Konten, Sitzungen oder MFA-Faktoren. Jeder Start erzeugt ein separates lokales PostgreSQL-Labor und zufällige Zugangsdaten. Die Demo verwendet HTTP auf Loopback und deaktiviert MFA ausdrücklich. Sie ist weder der Windows-Dienstinstaller noch eine Bereitstellung im Netzwerk.

Die optionale **[dreisprachige Demo50](docs/DEMO50.de.md)** enthält **17 englische, 17 deutsche und 16 spanische fiktive Firmennamen** sowie 180 Racks, 1.563 Geräte, 20.665 Ports und 2.207 Verbindungen. [HTML-Betrachter](development/examples/demo50-trilingual03/DATOS-DEMO50/VER-50-CLIENTES.html) aus dem heruntergeladenen Klon öffnen. Das Quellinventar bleibt Schema43 und deckt 868 historische Profil-/Revisionspaare ab; der aktuelle Katalog enthält 884 Revisionen. Der geprüfte Lader benötigt einen leeren Server mit Schema48 und importiert keine Anmeldedaten. Die Quelldemo mit zehn Kunden bleibt getrennt.

## Entwicklungsstand · 18. November 2026

Die Entwicklungsquellen verwenden jetzt **Schema 49**. Der herunterladbare **Windows-Installer Online20 bleibt bei Schema 48**. Diese Quellaktualisierung ersetzt keine Release-Dateien und aktualisiert keine installierten Server.

Schritt 55 implementiert das Backend für Rückgängig/Wiederholen im vollständigen Vertrag mit **33 Befehlen und8 Varianten**: serverseitige Evidenz, aktuelle Berechtigungen, Vorschau/Bestätigung/Zustimmung, transaktionale Anwendung, Wiederholung bestätigter Anfragen, Abbruch und Wiederaufnahme nach Neuladen. PostgreSQL17.11:966/966 Regressionsfälle; separater Integrationsabgleich155/155; große Portgruppen7/7. Die Suiten überlappen. Echte Datenbanksicherung/Wiederherstellung und unabhängige Prüfung stehen im [Bericht zuSchritt 55](docs/PASO-055-IMPLEMENTACION-REHACER.md).

**Oberfläche und Handbuch aus Schritt 56 sind noch nicht fertig.** Schema 49 ist weder ein neuer Windows-Installer noch für die Produktion abgenommen. Bestehende Installationen und die50 synthetischen Beispielkunden bleiben erhalten. Maßgeblich ist der [nummerierte Plan](docs/PLAN-PENDIENTES-NUMERADO.md):34,87/100 beim Abschluss der Restarbeit, kein Gesamtprozentsatz des Produkts.

Die bisherigen Quelldemo-Starter und der eigenständige Demo50-Lader bleiben auf ihre geprüften Schemata einschließlich48 festgelegt und lehnen49 ab. Diese Schutzprüfung nicht umgehen. Für die direkt nutzbare Inventardemo Online20 verwenden; für ein getrenntes Entwicklungslabor die [Schema 49-Prüfanleitung](docs/I02-04-VERIFICACION-REPRODUCIBLE.md).

Offline-Parität, Wiederherstellung, Leistung und abschließende QA folgen der [zentralen Roadmap](docs/HOJA-DE-RUTA-MAESTRA.md). SNMP/LLDP-Erkennung und echte Identitätsföderation bleiben späterer Umfang. Dies ist ein Entwicklungsstand der Quellen, keine abgenommene Produktionsversion.

## Technik und Repository

**React/JavaScript** im Frontend; **C# / ASP.NET Core / .NET 10** im Server; **PostgreSQL 17** mit direktem Npgsql-Zugriff und SQL-Migrationen.

| Pfad | Zweck |
|---|---|
| `development/frontend/` | Oberfläche, interaktive Geräteprofile und Frontendtests |
| `development/server/` | Domäne, HTTP-Server, SQL-Migrationen und Servertests |
| `development/hardware/` | Katalogeingaben und Modellreferenzen |
| `development/examples/` | Ursprüngliches Inventar der Quelldemo mit zehn Kunden |
| `DEMO-50-CLIENTES-01/` | Optionale50-Kunden-Sammlung, Betrachter und Abdeckungsmatrix |
| `tools/` | Build-, Prüf-, Demo- und Windows-Operatorquellen |
| `docs/` | Anleitungen, Verträge, Entscheidungen und Planung |
| `reference/` | Abgenommene Offline-Referenz als Build-Eingabe |

Das Online-Release liefert die geprüfte Anwendung; Runtime-Archive werden direkt von offiziellen Anbietern bezogen. Private Datenbanken, Zugangsdaten, Zertifikate, MFA-Schlüssel und Buildprotokolle sind ausgeschlossen. Der Repositoryzugang erteilt keine neue Open-Source-Lizenz; [Hinweise zu Drittanbieterkomponenten](THIRD-PARTY-NOTICES.md) gelten weiterhin. Die festgeschriebenen Abhängigkeiten und dokumentierten Werkzeuge verwenden, statt Versionen an ein lokales SDK anzupassen.
