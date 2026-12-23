# v-calc

**Lüftungsanlagen auslegen, berechnen und dokumentieren — frei und quelloffen.**

v-calc ist ein Berechnungs- und Auslegungswerkzeug für raumlufttechnische
Anlagen unter Windows. Es begleitet ein Projekt von der Raumaufnahme über die
Anlagenauslegung bis zum fertigen Bericht: Luftmengen, Anlagenschema,
h-x-Diagramm, Druckverlust, Schall, Regelung, Ausschreibung.

Oberfläche und Fachbegriffe sind **deutsch**. Die Software ist kostenlos, läuft
vollständig lokal auf dem eigenen Rechner und braucht weder Konto noch Lizenzschlüssel.

**[⬇ v-calc für Windows herunterladen](../../releases/latest/download/v-calc-setup.exe)** · [Installationsanleitung](#installation)

![v-calc mit dem Anlagenschema des Beispielprojekts](docs/bilder/app-schema.png)

| Funktion & Regelung | PDF-Bericht |
|---|---|
| ![Regelkonzept mit Regelungsart je Apparat und I/O-Punkten](docs/bilder/app-regeltechnik.png) | ![Seiten aus dem PDF-Bericht: Deckblatt, h-x-Diagramm, Druckverlust, I/O-Liste, Funktionsbeschrieb](docs/bilder/pdf-bericht.png) |

> **Haftungshinweis:** v-calc ist ein Hilfsmittel für Fachleute. Alle
> Berechnungsergebnisse sind fachlich zu prüfen. Die Software wird ohne jede
> Gewährleistung bereitgestellt (siehe [LICENSE](LICENSE), Abschnitte 15 und 16).

## Inhalt

- [Was v-calc kann](#was-v-calc-kann)
- [Normen und Normdaten](#normen-und-normdaten)
- [Installation](#installation)
- [Erste Schritte](#erste-schritte)
- [Handbuch](docs/HANDBUCH.md)
- [Eigene Daten hinterlegen](#eigene-daten-hinterlegen)
- [Gut zu wissen beim Rechnen](#gut-zu-wissen-beim-rechnen)
- [Fragen und Fehler melden](#fragen-und-fehler-melden)
- [Für Entwicklerinnen und Entwickler](#für-entwicklerinnen-und-entwickler)
- [Lizenz](#lizenz)

## Was v-calc kann

| Bereich | Inhalt |
|---------|--------|
| **Räume und Raumbuch** | Raumaufnahme, Luftmengen, Personen- und Nutzungslasten |
| **Grundriss** | DXF- oder PDF-Grundriss importieren, Räume mit Linien-Fang einzeichnen |
| **Anlagen** | Mehrere Anlagen je Projekt, Räume den Anlagen zuweisen |
| **Schema** | Gerätekette mit Ventilator, Erhitzer, Kühler, Filter, WRG, Klappen und MSRL-Symbolen |
| **h-x-Diagramm** | Zustandsverlauf der Luft durch die Anlage |
| **Druckverlust und Leitungsnetz** | Kanalnetz zeichnen und berechnen, inklusive 3D-Ansicht |
| **Schall** | Schallleistung entlang des Strangs bis zum Schalldruck im Raum |
| **Funktion und Regelung** | Funktionsbeschrieb, Betriebsstufen, IO-Punkte, Schaltschrank |
| **Ausschreibung** | Materialauszug, Ausschreibungstexte, Vorblätter |
| **Dokumentation** | Prüfbericht, Inbetriebnahme, Wartungsdokument, thermische Behaglichkeit, WRG-Analyse |

Ausgabe als **PDF-Bericht**, **DXF** und **Excel**.

## Normen und Normdaten

Normdaten haben in diesem öffentlichen Repository nichts zu suchen: keine
Normtexte, keine Tabellenwerte, Klassen und Grenzwerte aus Normen, auch keine
Herstellerdaten. Das gilt für das Programm ebenso wie für Beiträge, Issues und
Beispieldateien (siehe [CONTRIBUTING.md](CONTRIBUTING.md)).

v-calc rechnet deshalb mit den Verfahren der Physik und bringt nur einige frei
gewählte Startwerte mit, die sich im Programm anpassen lassen.

Wer nach Normen arbeitet, löst das privat für sich: Die Werte aus den eigenen
Unterlagen trägt man selbst im Programm ein – Klimadaten, Nutzungsdaten und die
eigenen Vorgaben, mit denen v-calc die Ergebnisse vergleicht. Sie liegen nur
auf dem eigenen Rechner und gelangen nicht ins Repository, siehe
[Eigene Daten hinterlegen](#eigene-daten-hinterlegen). Wo kein eigener Wert
hinterlegt ist, rechnet v-calc, bewertet aber nicht.

## Installation

Diese Anleitung ist für alle gedacht, die v-calc einfach benutzen wollen.
Programmierkenntnisse braucht es nicht.

**Voraussetzung:** ein Rechner mit Windows 10 oder Windows 11 (64-bit). Sonst
muss nichts installiert sein.

### 1. Installationsdatei herunterladen

**[v-calc-setup.exe herunterladen](../../releases/latest/download/v-calc-setup.exe)** – ein Klick auf
diesen Link lädt die Installationsdatei der neuesten Version. Sie landet im Ordner «Downloads».

Ältere Versionen und die Prüfsummen stehen auf der Seite [Releases](../../releases).

Manche Browser fragen nach, ob die Datei behalten werden soll, weil sie selten
heruntergeladen wird. In diesem Fall «Beibehalten» wählen.

### 2. Installationsdatei starten und Windows-Hinweis bestätigen

Die heruntergeladene Datei doppelt anklicken. Windows zeigt nun ein blaues
Fenster mit dem Titel **«Der Computer wurde durch Windows geschützt»**:

![Windows-Hinweis beim Start des Installers, schematisch dargestellt](docs/bilder/smartscreen-hinweis.svg)

1. Auf **«Weitere Informationen»** klicken.
2. Auf **«Trotzdem ausführen»** klicken.

<details>
<summary><b>Warum erscheint dieser Hinweis, und ist das sicher?</b></summary>

<br>

Windows zeigt den Hinweis bei jedem Programm, das nicht mit einem gekauften
Zertifikat signiert ist. Ein solches Zertifikat kostet jedes Jahr Geld. v-calc
ist ein freies Projekt ohne Einnahmen und verzichtet deshalb darauf. Der Hinweis
bedeutet also nicht, dass Windows etwas Schädliches gefunden hat, sondern nur,
dass der Herausgeber für Windows unbekannt ist.

Wer sichergehen will, hat zwei Möglichkeiten:

- **Prüfsumme vergleichen.** Bei jedem Release steht die Prüfsumme (SHA-256) der
  Installationsdatei. Unter Windows lässt sie sich in der PowerShell berechnen:

  ```powershell
  Get-FileHash .\v-calc-setup.exe -Algorithm SHA256
  ```

  Stimmt der angezeigte Wert mit dem Wert auf der Release-Seite überein, ist die
  Datei unverändert.
- **Selbst bauen.** Der gesamte Quellcode liegt in diesem Repository. Wie man
  daraus das Programm erzeugt, steht [weiter unten](#bauen-und-starten).

Die Installationsdatei bitte nur von der Release-Seite dieses Projekts beziehen.

</details>

### 3. Installieren

Der Installationsassistent führt durch die restlichen Schritte:

1. Sprache wählen und mit «OK» bestätigen.
2. «Nur für mich installieren» wählen. Das braucht keine Administratorrechte.
3. Die vorgeschlagenen Einstellungen übernehmen und jeweils auf «Weiter» klicken.
4. Bei Bedarf «Desktop-Symbol erstellen» ankreuzen, dann «Installieren».
5. Zum Schluss «v-calc starten» angekreuzt lassen und «Fertigstellen» klicken.

v-calc steht danach im Startmenü. Projektdateien mit der Endung `.vcalc` öffnen
sich per Doppelklick direkt im Programm.

### Aktualisieren und Entfernen

- **Aktualisieren:** die neue Installationsdatei herunterladen und wie oben
  ausführen. Die bestehende Installation wird ersetzt, Projekte und
  Einstellungen bleiben erhalten.
- **Entfernen:** Windows-Einstellungen → Apps → Installierte Apps → v-calc →
  Deinstallieren. Eigene Projekte und Einstellungen bleiben dabei auf dem Rechner.

### Wenn etwas nicht klappt

- **h-x-Diagramm oder 3D-Ansicht bleiben leer:** Es fehlt die «Microsoft Edge
  WebView2 Runtime». Auf Windows 11 und aktuellem Windows 10 ist sie vorhanden;
  sonst lässt sie sich bei Microsoft kostenlos nachinstallieren.
- **Der blaue Windows-Hinweis hat keinen Knopf «Trotzdem ausführen»:** Zuerst
  auf «Weitere Informationen» klicken, erst dann erscheint der Knopf.
- **Auf Firmenrechnern lässt sich nichts installieren:** Die IT-Abteilung kann
  die Ausführung unsignierter Programme gesperrt haben. Dann hilft nur die
  Freigabe durch die IT.

## Erste Schritte

1. v-calc starten. Es öffnet sich das Fenster **«v-calc — Projekt wählen»**.
2. Rechts unter «Beispielprojekte» das Projekt **«Buerogebaeude Muster»**
   öffnen. v-calc legt eine Arbeitskopie an, in der sich gefahrlos alles
   ausprobieren lässt, und zeigt das **Dashboard**.
3. Oben zwischen **Projekt** und den einzelnen **Anlagen** wechseln, links die
   Bereiche wählen (Raumbuch, Schema, h-x-Diagramm, Druckverlust, Schall …).
4. Über «Datei → Ausgabe / Report…» einen PDF-Bericht zusammenstellen.

Für ein eigenes Projekt: im Startfenster «Neues Projekt…» wählen, zuerst
Projektdaten und Raumbuch erfassen, dann die Räume auf Anlagen aufteilen.

Alle Bereiche mit ihren Eingaben, Rechenwegen und Hinweisen beschreibt das
[Handbuch](docs/HANDBUCH.md).

## Eigene Daten hinterlegen

v-calc liefert keine Klimatabellen und keine Tabellenwerte aus Normen mit.
Solche Werte trägt man **einmal selbst ein**. Danach sind sie auf dem Rechner
gespeichert und stehen in jedem Projekt wieder zur Verfügung.

| Daten | Wo | Inhalt |
|-------|----|--------|
| **Klimadaten** | Menü «Daten → Klimadaten…» | eigene Standorte: Höhe, Aussenluft im Sommer und im Winter, Heizgradtage |
| **Nutzungsdaten** | Menü «Daten → Nutzungsdaten…» | Auslegungswerte je Raumnutzung (Luftmengen, Lasten, Schallpegel) |
| **Personendaten** | Menü «Daten → Personendaten…» | Wärme- und Feuchteabgabe von Personen je Tätigkeit |
| **Eigene Vorgaben** | Menü «Daten → Eigene Vorgaben…» | Richtgeschwindigkeiten in Luftleitungen, Luftraten je RLQ-Stufe, Grenzwerte der thermischen Behaglichkeit, Richtwert für die Rückwärmzahl, Rechenwerte für Formstücke und Leitungsnetz, Titel der BKP-Kapitel für die Ausschreibung |
| **Schema-Vorlagen und Symbole** | im Schema, Gruppe «Vorlagen» | eigene Gerätereihen und eigene Symbole aus DXF-Dateien |

Nutzungs- und Personendaten enthalten beim ersten Start einige Startwerte. Sie
sind nur ein Ausgangspunkt und sollen durch die eigenen Werte ersetzt werden.
Die Startwerte der Personendaten rechnet v-calc aus der Wärmebilanz des
Menschen; die Annahmen dazu stehen in der Spalte «Bemerkung».
Die Klimadaten sind am Anfang leer, die eigenen Vorgaben bis auf die
Richtgeschwindigkeiten und die Titel der BKP-Kapitel ebenfalls.

### Klimadaten eintragen

1. «Daten → Klimadaten…» öffnen.
2. Mit «＋ Standort» eine Zeile anlegen und ausfüllen: Land, Standort, Höhe,
   Temperatur und Feuchte der Aussenluft für Sommer und Winter, Heizgradtage.
   Was man nicht kennt, bleibt leer. In der letzten Spalte lässt sich notieren,
   woher die Werte stammen.
3. «Schliessen» speichert die Liste.

Im Projekt den Standort auswählen und «Werte übernehmen» klicken: v-calc setzt
die Aussenluft-Zustände, die Anlagenhöhe und die Heizgradtage. Trägt ein
hinterlegter Standort den Namen des Projektorts, übernimmt v-calc seine Werte
schon beim Eingeben der Postleitzahl. Die Heizgradtage lassen sich auch direkt
im Bereich «Druckverlust», Register «Energetische Bewertung», eintragen.

Übernommene Werte werden mit dem Projekt gespeichert. Wer die Liste später
ändert, ändert damit keine bestehenden Projekte.

### Eigene Vorgaben eintragen

v-calc bewertet nichts nach eingebauten Tabellen. Wonach bemessen und womit
verglichen wird, legt man unter «Daten → Eigene Vorgaben…» selbst fest:

| Vorgabe | Wirkung | Am Anfang |
|---------|---------|-----------|
| **Richtgeschwindigkeit in Luftleitungen**, gestuft nach dem Volumenstrom | Dimensionierungsvorschlag («Auto-Dim.», Leitungsnetz) und Warnung bei zu hoher Geschwindigkeit | frei gewählte Startwerte des Programms |
| **Luftraten je RLQ-Stufe** (je Person und je m² Raumfläche) | Luftmenge der Räume mit der Methode «Nach RLQ-Stufe» | leer |
| **Grenzwerte der thermischen Behaglichkeit** | «eingehalten» oder «überschritten» im Register «Thermische Behaglichkeit» | leer |
| **Richtwert für die Rückwärmzahl** | Vergleich in der energetischen Bewertung und im Bericht | leer |
| **Formstücke und Leitungsnetz** (ζ für Bogen und T-Stück, Druckverlust je Luftauslass, höchstes Druckgefälle) | Rechenwerte des Leitungsnetzes; die ζ-Hilfe der Druckverlusttabelle schlägt dieselben Werte vor | leer, es gelten die frei gewählten Startwerte des Programms |
| **Titel der BKP-Kapitel** | Kapitelüberschrift in der Ausschreibung zur BKP-Nummer der Positionen | Vorschlag des Programms mit eigenen Kurztiteln; frei änderbar, ergänzbar und löschbar |

Ein leeres Feld heisst: keine Vorgabe. Der Wert wird dann berechnet, aber nicht
bewertet; bei den Rechenwerten für Formstücke und Leitungsnetz gilt stattdessen
der daneben angezeigte Startwert des Programms. Räume mit der Methode «Nach
RLQ-Stufe» erhalten ohne hinterlegte Luftraten keine Luftmenge; das Raumbuch
weist darauf hin. Wer die Luftmengen lieber direkt am Raum einträgt, wählt die
Methode «Manuell».

«Speichern» setzt die Vorgaben sofort in Kraft und rechnet das geöffnete Projekt
neu. Die Vorgaben gelten für **alle Projekte auf diesem Rechner** und stehen
nicht in der Projektdatei. Wer ein Projekt weitergibt, gibt deshalb auch die
Datei `vorgaben.json` mit, damit auf dem anderen Rechner gleich gerechnet wird.

### Wo die Daten liegen

Im Benutzerprofil unter `%AppData%\v-calc` (in der Adresszeile des Explorers
eingeben), je Liste eine Datei: `klimadaten.json`, `nutzungsdaten.json`,
`personendaten.json`, `vorgaben.json`, `schema-vorlagen.json`,
`schema-symbole.json`.

- Der Ordner bleibt beim Aktualisieren und beim Deinstallieren erhalten.
- Für einen neuen Rechner oder für Kolleginnen und Kollegen den Ordner
  kopieren. Nutzungsdaten lassen sich zusätzlich im Dialog über «Export…» und
  «Import…» weitergeben.
- Es empfiehlt sich, den Ordner in die eigene Datensicherung aufzunehmen.

## Gut zu wissen beim Rechnen

- **Zahlen eingeben:** Dezimalpunkt und Dezimalkomma gelten beide. Ein Wert wird
  mit der Eingabetaste oder beim Verlassen des Feldes übernommen. Eine
  unmögliche Eingabe (zum Beispiel ein Wirkungsgrad von 0) wird nicht
  übernommen; das Feld zeigt wieder den bisherigen Wert.
- **Luftmenge eines Raums:** der grösste Wert aus hygienischem Bedarf, Wärmelast,
  Feuchtelast und Luftwechsel-Vorgabe (Luftwechsel × Raumvolumen), aufgerundet
  auf 10 m³/h. Der Hinweis an der Zelle nennt, welcher Wert massgebend ist.
  Bei der Methode «Nach RLQ-Stufe» lassen sich im Detailbereich des Raums
  zusätzlich die Lüftungseffektivität und der Aussenluftanteil der Zuluft
  eintragen.
- **Druckverlust:** Die Zeilen einer Luftseite liegen in Reihe. Stränge sind
  parallele Wege: Im Gesamtdruck zählt der ungünstigste Strang, die übrigen
  werden auf ihn abgeglichen.
- **Wetterschutzgitter:** Ohne eigene Eingabe wird mit dem Volumenstrom
  gerechnet, den die Anlage an dieser Stelle führt.
- **Register:** Der Wasserstrom folgt aus Leistung und Spreizung mit den
  Stoffwerten von Wasser bei der mittleren Temperatur. Für ein anderes Medium
  (zum Beispiel ein Wasser-Glykol-Gemisch) trägt man Wärmekapazität und Dichte
  im Apparate-Dialog selbst ein.
- **Wärmerückgewinnung:** gerechnet wird trocken, also ohne Kondensation in der
  Fortluft.
- **WRG-Vergleich:** «Bedarf gedeckt» ist der Anteil der Temperaturdifferenz
  zwischen Aussenluft und Zieltemperatur der Zuluft, den die
  Wärmerückgewinnung überbrückt; «Rest bis Ziel» bleibt für das Register.
  Kondensat und Frostgefahr im Übertrager stehen als Hinweis am Szenario.
- **Materialauszug (Excel/CSV):** Die Spalte «Quelle» nennt, woher eine Zeile
  stammt (Schema, Druckverlusttabelle, Leitungsnetz, manuell, Import). Die
  Oberfläche einer Leitung ist Umfang × Länge. Leitungen, die aus dem
  Leitungsnetz in die Druckverlusttabelle übernommen sind, zählen nur einmal.
  Aus der Projektübersicht heraus enthält die Datei alle Anlagen, je ein
  Blatt. Der PDF-Bericht führt die manuellen und die importierten Positionen.
- **Schall:** Der Grenzwert eines Raums wird mit dem Schalldruckpegel im Raum
  verglichen, nicht mit der Schallleistung am Auslass. Ein Bauteil im Zuluft-
  oder Abluftstrang lässt sich als «Auslass» kennzeichnen (je Strang eines):
  Sein Geräusch entsteht am Auslass selbst und strahlt direkt in den Raum –
  ohne Mündungsreflexion und je Auslass, nicht aufgeteilt. Für den Raum zählt
  dabei die Anzahl Auslässe des Referenzraums. Ohne Kennzeichnung rechnet das
  Programm den ganzen Strang als Schall aus dem Kanal.
- **Funktionsbeschrieb:** Jede Zahl im Text lässt sich eingeben: Zuluft-Sollwert,
  Frostgrenzwert und Stufengrenzen im Register «Sequenzen», die CO₂-Schwellen
  im Register «Konfiguration» bei der Regelfunktion «CO₂-Steuerung». Jedes Feld
  der Sequenz-Editoren (Wärmerückgewinnung, Lufterhitzer, Luftkühler, Befeuchter,
  Sicherheit) steht im Text seines Kapitels und in den Funktionssequenzen.
  Angaben, die an mehreren Stellen stehen, sind dieselbe Angabe: die
  Kaskadenregelung und die Regelart des Apparats, die Brandfallsteuerung und die
  Regelfunktion «Brandfall», der Frost-Grenzwert im Editor des Lufterhitzers, im
  Editor «Sicherheit» und in der Detailkarte. Die Frostgrenze der
  Wärmerückgewinnung ist «FOL min» aus dem Schema – die Zahl, mit der auch die
  Auslegung rechnet (beim Plattenwärmetauscher). Die Startwerte sind frei gewählt und
  für jede Anlage anzupassen. Beschrieben wird nur, was die Anlage hat: ein
  Heizventil zum Beispiel nur mit Lufterhitzer.
- **Projektdatei:** Ein Projekt rechnet nach dem Öffnen so wie beim Speichern.
  Die Werte der Räume stehen in der Datei und werden nicht aus den Listen auf
  dem Rechner überschrieben.
- **Prüfbericht:** Der Bereich «Prüfbericht» sammelt Hinweise zu fehlenden
  und unplausiblen Eingaben des ganzen Projekts.

## Fragen und Fehler melden

Fehler, Wünsche und Fragen bitte als [Issue](../../issues) erfassen. Hilfreich sind:

- die Programmversion («Hilfe → Über v-calc…»),
- was erwartet wurde und was stattdessen passiert ist,
- wenn möglich eine kleine Projektdatei, mit der sich der Fehler zeigen lässt
  (bitte ohne vertrauliche Daten und ohne Normdaten).

## Für Entwicklerinnen und Entwickler

Technik: .NET 8, WPF, C#. Bezeichner und Kommentare im Code sind deutsch.

### Bauen und Starten

Benötigt wird ein aktuelles [.NET SDK](https://dotnet.microsoft.com/download) (9.0.200 oder neuer, wegen der `.slnx`-Solution; die App selbst zielt auf .NET 8)
unter Windows 10/11 (64-bit).

```powershell
# Ganze Solution bauen
dotnet build Lueftungstool.slnx

# App starten
dotnet run --project Lueftungstool/Lueftungstool.Wpf

# Tests (xUnit)
dotnet test Lueftungstool.Tests/Lueftungstool.Tests.csproj

# Einzelnen Test ausführen
dotnet test Lueftungstool.Tests --filter "FullyQualifiedName~ClassName.MethodName"

# Eigenständige EXE erzeugen (self-contained, Single-File)
dotnet publish Lueftungstool/Lueftungstool.Wpf -c Release `
  /p:PublishProfile=Properties\PublishProfiles\Release.pubxml
```

Die Produktversion steht als `<Version>` in `Lueftungstool.Wpf.csproj`. Den
Installer baut `installer/build-installer.ps1`, siehe [`installer/README.md`](installer/README.md).

### Projektaufbau

Solution-Datei: `Lueftungstool.slnx` (XML-basiertes `.slnx`-Format, ab .NET SDK 9.0.200 / VS 17.13).

| Projekt | Ziel-Framework | Zweck |
|---------|----------------|-------|
| `Lueftungstool.Core` | `net8.0` | Reine Rechenbibliothek ohne WPF-Abhängigkeit: Psychrometrie, Druckverlust, Akustik, Hydraulik, Energie, Kanalnetz, Lasten, Domänenmodelle. |
| `Lueftungstool.Wpf` | `net8.0-windows` | WPF-App (MVVM via CommunityToolkit.Mvvm): Oberfläche, ViewModels, Dienste, Persistenz. |
| `Lueftungstool.Tests` | `net8.0-windows` | xUnit-Tests, referenziert das WPF-Projekt direkt. |

**Rechenpipeline.** Eingabe → `SchemaViewModel.RequestRecalc()` → `Recalculate()` →
`Lueftungstool.Core` (Psychrometrics, DeviceEngine, ChainCalculator, SoundMath,
DuctPressureLoss, RegisterHydraulics) → Ergebnis-Bindung an die Oberfläche.

**Persistenz.** `.vcalc`-Projektdateien (JSON via `ProjectDto`/`ProjectSerializer`),
crash-sicher geschrieben (`AtomicFile`), mit Autosave.

Mehr dazu im [Entwicklerleitfaden](docs/ENTWICKLERLEITFADEN.md); Fachkonzepte
liegen in [`docs/`](docs).

### Optionale Netzwerkfunktionen

v-calc arbeitet vollständig lokal. Zwei Funktionen sind vorbereitet, aber ohne
eigene Konfiguration ausgeschaltet:

| Funktion | Aktivieren | Ohne Konfiguration |
|----------|------------|--------------------|
| KI-Funktionen (Funktionsbeschrieb ausformulieren, Fragen zum Projekt, KI-Raumerkennung, AI-Assistent) | Umgebungsvariable `VCALC_AI_PROXY_URL` auf einen eigenen Proxy-Dienst setzen | Bedienelemente sind ausgeblendet |
| Update-Prüfung | `Update:CheckUrl` in `appsettings.json` oder `VCALC_UPDATE_CHECK_URL` | keine Netzwerkanfrage |

### Mitwirken

Beiträge sind willkommen — siehe [CONTRIBUTING.md](CONTRIBUTING.md).

## Lizenz

Copyright (C) 2026 Alexander Flück und Mitwirkende (u. a. Martin Petrusic)

v-calc ist freie Software: Sie können es unter den Bedingungen der
**GNU General Public License**, wie von der Free Software Foundation
veröffentlicht, weitergeben und/oder modifizieren, entweder gemäss Version 3
der Lizenz oder (nach Ihrer Wahl) jeder späteren Version.

v-calc wird in der Hoffnung verbreitet, dass es nützlich ist, aber **ohne
irgendeine Garantie**, sogar ohne die implizite Garantie der Marktreife oder
der Verwendbarkeit für einen bestimmten Zweck. Details stehen in der
[LICENSE](LICENSE).

Der Name «v-calc» und das Logo sind nicht Teil der Lizenz: Abgeleitete Programme
bitte unter eigenem Namen veröffentlichen.

Hinweise zu Drittanbieter-Komponenten:
[`THIRD-PARTY-NOTICES.txt`](Lueftungstool/Lueftungstool.Wpf/THIRD-PARTY-NOTICES.txt).
