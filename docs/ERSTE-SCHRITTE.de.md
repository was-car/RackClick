# Erste Schritte mit RackClick · Quellen 52

Falls Windows PowerShell 5.1 beim Entpacken der RC9-Referenz an einem langen Pfad scheitert, verwende einen kurzen Pfad für den Klon, etwa `C:\src\RackClick`.

**[English](FIRST-STEPS.en.md) · [Deutsch](ERSTE-SCHRITTE.de.md) · [Español](PRIMEROS-PASOS.es.md)**

2. Dezember 2026. Die aktuelle Oberfläche mit **50 fiktiven Unternehmen** erkunden. Dafür sind weder ein GitHub-Konto noch eine vorhandene PostgreSQL-Datenbank oder Zugangsdaten eines anderen Servers nötig. Die Nummern in den Bildern zeigen echte Bedienelemente des Rundgangs; sie führen keine Aktionen automatisch aus.

## 1. Den passenden Einstieg wählen

| Sie möchten | Verwenden Sie |
|---|---|
| Die aktuellen Schema-52-Änderungen und 50 Kunden erkunden | Diese Windows-x64-Quellcode-Demo aus einer normalen Benutzersitzung. |
| Den historischen Windows-Server-Installer Online20 testen | Seine [eigene Anleitung](INSTALACION20-PASO-A-PASO.md), Schema 48. Nicht alle neuen Schema-52-Funktionen sind dort enthalten. |
| Einen Server mit Daten aktualisieren oder produktiv bereitstellen | Ein für diese Installation geprüftes Paket und Vorgehen. Diese Demo aktualisiert keine Server. |

Die Demo stellt HTTP nur auf `127.0.0.1` bereit, deaktiviert MFA ausdrücklich, installiert keine Dienste und öffnet keinen Firewallzugriff. Die Adresse nur auf demselben Rechner verwenden. Native MFA benötigt die Windows-Bereitstellung, HTTPS und ihren Schlüsselspeicher; das wird hier nicht geprüft.

## 2. Windows vorbereiten und PowerShell öffnen

Benötigt werden Windows x64, Internet, [Git für Windows](https://git-scm.com/downloads/win) und [Python 3.12 oder neuer](https://www.python.org/downloads/windows/) mit dem Starter `py`. PostgreSQL-Binärdateien für Windows benötigen Microsofts offizielles [Visual C++ x64 Redistributable](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist?view=msvc-170). Die Installation dieser Voraussetzung kann Administratorrechte und einen Neustart verlangen; die Demo anschließend aus einer **normalen, nicht erhöhten Sitzung** öffnen.

1. **Start** öffnen, **Windows PowerShell** eingeben und normal anklicken. Nicht „Als Administrator ausführen“ wählen.
2. Voraussetzungen prüfen:

```powershell
git --version
py -3 --version
```

3. Einen neuen Ordner verwenden. Das Beispiel lässt vorhandene Ordner unverändert:

```powershell
$ErrorActionPreference = 'Stop'
$rackClickOrdner = Join-Path $env:USERPROFILE 'RackClick_Test52'
if (Test-Path -LiteralPath $rackClickOrdner) {
    throw 'Der Ordner existiert bereits. Behalten Sie ihn und verwenden Sie einen neuen Namen.'
}
git -c core.longpaths=true clone https://github.com/was-car/RackClick.git $rackClickOrdner
if ($LASTEXITCODE -ne 0) { throw 'Der Download wurde nicht erfolgreich abgeschlossen.' }
Set-Location -LiteralPath $rackClickOrdner
```

Keine Tokens oder Passwörter in die Git-URL schreiben. Der Repository-Download ist derzeit öffentlich.

## 3. Festgeschriebene Werkzeuge vorbereiten und bauen

In derselben Konsole aus dem Hauptverzeichnis des Klons:

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
& .\tools\windows\Initialize-Toolchain.ps1 -Component @('dotnet','postgresql','node')
py -3 -B .\tools\start_demo50.py --build-only
if ($LASTEXITCODE -ne 0) { throw 'Build fehlgeschlagen; privates Diagnoseergebnis aufbewahren.' }
```

Die Ausführungsrichtlinie gilt nur für diese Konsole. Das Werkzeug lädt offizielle Komponenten und prüft die festgeschriebenen Hashes. Der Build verwendet gesperrte Abhängigkeiten und erzeugt neue private Ausgaben unter `.local`; `global.json`, Versionen oder Integritätsprüfungen nicht ändern, um einen Fehler zu umgehen. Ein anderer global installierter SDK oder Node ist nicht erforderlich.

**Erwartet:** Rückgabecode 0 und ein bereiter Demo-Build. Erster Download und Build können dauern; es gibt keine feste Zeitgarantie. Logs und Binlogs sind privat und gehören nicht auf GitHub.

## 4. Die 50 Kunden prüfen und öffnen

Zuerst die kurze automatische Prüfung ausführen:

```powershell
py -3 -B .\tools\start_demo50.py --smoke
if ($LASTEXITCODE -ne 0) { throw 'Pruefung fehlgeschlagen. Anhalten; keine manuellen Ladevorgaenge wiederholen.' }
```

**Erwartet:** Die Prüfung bestätigt 50 Kunden, ausgelieferte Daten und deaktivierte MFA und beendet danach ihre Prozesse. Eine vorhandene Installation wird nicht benutzt.

Den interaktiven Rundgang starten:

```powershell
py -3 -B .\tools\start_demo50.py
```

Die Konsole zeigt eine Adresse wie `http://127.0.0.1:Port` und den Speicherort von **ACCESO-PRIVADO.json**. Diese lokale Datei im Editor öffnen: Sie enthält den für diesen Start erzeugten Zugang. Es gibt kein gemeinsames Passwort. Die Datei weder veröffentlichen noch ihren Inhalt als Screenshot aufnehmen.

Die Adresse **dieses Starts** in Edge oder Chrome auf demselben Rechner öffnen. Im Anmeldeformular Deutsch wählen und die lokale Zugangsdatei verwenden. PowerShell geöffnet lassen.

![Kundenliste mit nummerierten Zeigern](images/guide51/01-clients-de.png)

1. **Alle Kunden** führt zur Liste der Kunden in Ihrem Berechtigungsbereich.
2. Eine Kundenkarte öffnet dessen Infrastruktur.
3. Die Sprachauswahl ändert die Oberfläche; Unternehmensnamen werden nicht übersetzt.

Die Demo hat die Beispiele bereits geladen. **50 Kunden laden** nicht erneut ausführen: Die Aktion setzt leeres Inventar voraus. Die fiktiven Unternehmen haben 17 englische, 17 deutsche und 16 spanische Namen. Der Datensatz enthält 180 Racks, 1563 Geräte, 20665 Ports und 2207 Verbindungen.

## 5. Rack öffnen und Seiten erkennen

Einen Kunden öffnen, gegebenenfalls **Infrastruktur verwalten** wählen und ein Rack in dessen Raum öffnen. Standortdetails lassen sich aufklappen, ohne die zentrale Rackansicht zu ersetzen.

![Rack und Seitenauswahl](images/guide51/02-rack-de.png)

1. Das ausgewählte Rack gehört zum aktuellen Kunden und Standort.
2. **Vorderseite / Rückseite** zeigt die gespeicherten Anschlüsse je Seite; dieselbe Nummer auf einer anderen Seite ist nicht derselbe Port.
3. Inventarwerkzeuge ermöglichen Abfragen, Änderungen und Exporte des gewählten Bereichs.

Die Zeichnungen stellen Geräte, Fachböden, Ports und Montagebeziehungen dar. Anzeigen sind keine Telemetrie und prüfen nicht, ob ein physisches Gerät eingeschaltet ist.

## 6. Hardware ohne dauerhaft lange Liste finden

Im Rack **Referenzhardware hinzufügen** wählen. In **Referenzprofil** Hersteller oder Modell eingeben, etwa `Fortinet`, `Aruba`, `Synology`, `FRITZ` oder `DrayTek`. Ein Ergebnis auswählen und die Angaben prüfen.

![Katalogsuche und gefilterte Ergebnisse](images/guide51/03-catalogue-de.png)

1. Das Suchfeld enthält `FRITZ` und öffnet gefilterte Ergebnisse in einer Auswahlliste statt einer dauerhaften Liste aller Modelle.
2. Der erste Treffer zeigt den Modellnamen; diesen vor der Auswahl prüfen.
3. Die kleinere Zeile nennt SKU oder Schlüssel und Revision des Treffers. Der Katalog umfasst aktuell 884 Revisionen für 877 unterschiedliche Modelle, einschließlich der ursprünglichen 506er-Auswahl.

Nach der Modellauswahl Ziel, Abmessungen und Montage prüfen. Ein Desktopgerät kann einen passenden Fachboden mit freiem Platz benötigen.

Für den ersten Rundgang anschließend **Abbrechen** wählen: Die Auswahl einer Vorlage speichert noch kein Gerät. Zum Anlegen gültigen Namen und Ziel angeben und die Serverbestätigung abwarten. Die Modellauswahl allein umgeht keine Platz- oder Montageanforderung.

## 7. Ein Kabel mit Klick–Klick dokumentieren

Nur die synthetischen Daten verwenden. Zwei **freie, kompatible Ports** möglichst unterschiedlicher Geräte suchen. Der erste Klick wählt den Ursprung, der zweite fordert die Speicherung der Verbindung an. Ein belegter, deaktivierter oder defekter Port ist kein freier Port; reservierte Ports benötigen Bestätigung.

![Endpunkte und hervorgehobener Verlauf eines bestehenden inspizierten Kabels](images/guide51/04-ports-de.png)

1. Ursprungsport des dargestellten Kabels.
2. Zielport desselben Kabels.
3. Hervorgehobener Verlauf des bestehenden Kabels, das gerade inspiziert wird. Das Bild zeigt nicht das Anlegen einer weiteren Verbindung.

Für ein neues Kabel die oben beschriebenen zwei freien, kompatiblen Ports verwenden und vor dem Neuladen **Vom Server gespeichert** abwarten. Bei Konflikt oder unklarem Ergebnis den Vorgang erhalten und abfragen; nicht als Umgehung ein zweites Kabel anlegen.

Eine normale Änderung betrifft den ausgewählten, autorisierten Kunden und nicht alle Kunden. **Rückgängig/Wiederholen** steht nur für unterstützte und nach Serverprüfung weiterhin zulässige Vorgänge bereit; ein früherer Zustand wird nicht blind über Änderungen anderer Benutzer geschrieben.

## 8. Vor dem Beenden eine Inventarkopie herunterladen

**Benutzer → Daten und Inventarkopien** öffnen. **Inventarkopie erstellen** wählen, den Beleg abwarten und anschließend **Geprüfte Inventarkopie herunterladen**. Die heruntergeladene Datei auffinden und außerhalb des Demoordners aufbewahren.

![Bereich für Inventarkopien](images/guide51/05-inventory-backups-de.png)

1. Der Bereich trennt Inventardaten von der Kontenverwaltung.
2. Die Kopie erfasst bestätigtes Inventar aller Kunden, für die diese globale Operation berechtigt ist.
3. Beleg und Integritätsprüfung kommen vor dem Download. Das JSON enthält Inventar, keine Konten, Sitzungen, MFA, privaten Vorlagen oder Windows-Konfiguration.

Für nur einen Kunden **Inventar-JSON** öffnen, den Inhalt bestätigen, **Aktuelles JSON vorbereiten** und anschließend **Bestätigtes JSON herunterladen** wählen. CSV-/XLSX-/SVG-Ausgaben sind Berichte oder Austausche mit eigenem Umfang, keine vollständigen Serversicherungen.

## 9. Kundenweise und globale Wiederherstellung unterscheiden

- **Ein Kunde:** In **JSON in diesen Kunden importieren** Ziel-UUID, Identitätsstrategie, Auswirkungen und Rettungskopie prüfen. Ersatz erhält andere Kunden und setzt die jeweiligen Berechtigungen voraus; eine Technikerrolle erteilt nicht automatisch alle davon.
- **Alle Kunden:** In der Verwaltung **Globales Inventar aus nativer Sicherung ersetzen** aufklappen. Eine native Inventardatei auswählen und **Globale Vorschau erstellen** wählen. Eine Vorschau hat noch nichts wiederhergestellt.

![Globale Vorschau ohne Anwendung](images/guide51/06-global-preview-de.png)

1. **Auswirkungen für jeden Kunden** unterscheidet gleiche, neue und fehlende Kunden. Fehlt ein aktueller Kunde in der Sicherung, bleiben Datensatz/Name/Sicherheit bestehen; sein Inventar würde bei Bestätigung geleert.
2. Die geprüfte globale Rettungskopie herunterladen und auffinden, bevor ein Ersatz erwogen wird.
3. Anwenden erfordert Bestätigung und exakt `REPLACE GLOBAL INVENTORY`. **Zum Kennenlernen der Oberfläche ist das nicht nötig**: Mit **Diese bestätigte Vorschau lokal schließen** beenden.

Nicht global wiederherstellen, um nur einen Kunden zu korrigieren. Das [Handbuch zur globalen und kundenweisen Wiederherstellung](P05-RESTAURACION-GLOBAL-Y-POR-CLIENTE.md) erläutert Berechtigungen, Konflikte, Belege und Stornierung. Das [Inventarwerkzeug-Handbuch](P05-HERRAMIENTAS-RC9-126-131.md) behandelt Snapshots und Wiederherstellung. Diese technischen Aufzeichnungen bleiben in ihrer ursprünglichen spanischen Sprache.

## 10. Beenden und an einem anderen Tag zurückkehren

In PowerShell einmal **Strg+C** drücken und die Beendigung abwarten. Nur Prozesse dieses Starts werden beendet. Die Labordateien bleiben auf dem Datenträger; **beim nächsten Start entsteht eine neue Demo**, statt die vorherigen Änderungen automatisch wieder zu öffnen. Vorher eine Inventarkopie herunterladen, wenn Änderungen für eine spätere geprüfte Wiederherstellung erhalten bleiben sollen.

| Was ist passiert? | Was tun? |
|---|---|
| `git` oder `py` fehlt | Offizielles Werkzeug installieren und eine neue normale PowerShell öffnen. |
| Erhöhte Konsole wird abgewiesen | Schließen und Windows PowerShell ohne Administratorrechte verwenden. |
| PostgreSQL startet nicht | Visual C++ und einen gegebenenfalls angeforderten Neustart prüfen; private Diagnose erhalten. Die Demo nicht auf eine andere Datenbank richten. |
| Hashfehler oder hinzugefügte/geänderte Builddateien | Anhalten, Ergebnis erhalten und mit richtigen Quellen/Locks neu bauen; Prüfung nicht deaktivieren. |
| Adresse antwortet nicht mehr | Prüfen, ob die Konsole dieses Starts geöffnet ist; ein weiterer Start verwendet ein anderes Labor und möglicherweise einen anderen Port. |
| Änderung ist unbestätigt | Ursprünglichen Vorgang abfragen. „Kein Beleg“ bedeutet weder Stornierung noch Rollback. |

Dauerhafte Installation, Zugriff von anderen Rechnern, HTTPS, native MFA und vollständige PostgreSQL-Wiederherstellung haben getrennte Verfahren. Die Demo ist weder ein Upgrade noch eine Produktionsfreigabe.
