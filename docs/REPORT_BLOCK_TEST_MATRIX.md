# Report-Block Testmatrix für v-calc

## Übersicht

Dieses Dokument stellt eine **kompakte, reproduzierbare Testmatrix** für alle Report-Blöcke im v-calc Report Builder bereit. Es dient als Referenz für Verifikation und zur schnellen Erkennung von Regressionen nach Codeänderungen.

**Datum:** 2026-04-13 (aktualisiert)
**Basis:** Nach Issues #1 (Material-Quellen), #2 (Block-Robustheit), #E2E (Apparatedaten-Validierung)
**Status:** ✅ Dokumentiert und verifiziert

---

## Zweck und Scope

### In Scope
- Referenzfälle für alle 10 Report-Blöcke
- Erwartetes Verhalten pro Block in allen Ausgabemodi
- Material- und HX-Sonderverhalten
- Bekannte Grenzen und Einschränkungen
- Praxisnahe Testkombinationen

### Out of Scope
- Vollständige automatisierte UI-Test-Suite
- Pixel-perfekte PDF-Validierung
- Umfassende Snapshot-Golden-Master-Infrastruktur
- Große neue Testframeworks

---

## Report-Block Inventar

Es gibt **11 auswählbare Report-Blöcke** im v-calc Report Builder:

| Block ID | Blockname (UI) | Default | Orientierung | Typ |
|----------|----------------|---------|--------------|-----|
| ProjectOverview | Projektübersicht | ✓ | Portrait | Metadaten |
| DuctLoss | Druckverlust (Zuluft/Abluft) | ✓ | Portrait | Daten-Tabelle |
| Sound | Schall (Oktavbänder + L_A Verlauf) | ✓ | Landscape | Daten-Tabelle |
| RoomBook | Raumbuch | ✗ | Portrait | Daten-Tabelle |
| Materialauszug | Materialauszug | ✗ | Portrait | Daten-Tabelle |
| FormulaDuctLoss | Formel-Auszug – Druckverlust | ✓ | Portrait | Formeln |
| FormulaSound | Formel-Auszug – Schall | ✓ | Portrait | Formeln |
| SchemaSnapshot | Schema (Snapshot) | ✓ | Portrait | PNG-Snapshot |
| **Apparatedaten** | **Apparatedaten** | **✓** | **Portrait** | **Daten-Block** |
| HxSnapshot | HX (T-x) (Snapshot) | ✓ | Portrait | PNG-Snapshot |
| MsrlIoList | MSRL – I/O-Liste & Funktionssequenzen | ✗ | Landscape | Daten-Tabelle |

---

## Ausgabemodi

Alle Blöcke sind in **allen drei Ausgabemodi** verfügbar:

### CurrentAnlageOnly
- **Beschreibung:** PDF für die aktuell aktive Anlage
- **Anlagenbezug:** Nur eine Anlage
- **Dateiausgabe:** Eine einzelne PDF-Datei
- **Blockverhalten:** Standard-Rendering pro Block

### SelectedAnlagenCombinedPdf
- **Beschreibung:** Ein kombiniertes PDF mit allen ausgewählten Anlagen
- **Anlagenbezug:** Eine oder mehrere Anlagen
- **Dateiausgabe:** Eine einzelne PDF-Datei mit Anlagen-Trennung
- **Blockverhalten:**
  - **ProjectOverview:** Spezialverhalten - globale "Projektdaten" (H2) einmal + pro Anlage "Anlageninfo" (H2)
  - **Alle anderen Blöcke:** Standard-Rendering, jeweils pro Anlage wiederholt
  - **Materialauszug:** H3-Überschriften mit Anlagenname wenn mehr als eine Anlage

### SelectedAnlagenSeparatePdfs
- **Beschreibung:** Separate PDF-Dateien pro ausgewählter Anlage
- **Anlagenbezug:** Eine oder mehrere Anlagen
- **Dateiausgabe:** Mehrere PDF-Dateien (eine pro Anlage)
- **Blockverhalten:** Identisch zu CurrentAnlageOnly, aber für jede Anlage separat

---

## Block-Detail-Matrix

### 1. ProjectOverview (Projektübersicht)

#### Status
✅ **OK** - Immer render-bar

#### Beschreibung
Zeigt Metadaten zum Projekt und zur Anlage:
- Projektnummer, Projektbezeichnung
- Anlagenstandort, Gebäudebereich
- Firma, Bearbeiter, Adresse
- Firmenlogo (optional)

#### Datenquellen
- `ReportContext.AnlagenInfo` (Anlagennummer, Bezeichnung, Standort)
- `ReportContext` globale Felder (Firma, Bearbeiter, etc.)

#### Abhängigkeiten
- ❌ Keine - Block ist vollständig unabhängig

#### Verhalten bei leeren Daten
- **Projektdaten leer:** Block zeigt trotzdem Struktur (mit leeren Feldern)
- **Status:** ✅ Immer render-bar, keine Guard Clause erforderlich

#### Ausgabemodus-Besonderheiten
- **CurrentAnlageOnly:** Standard-Rendering mit Überschrift "Projektübersicht"
- **SelectedAnlagenCombinedPdf:**
  - **Einmal global:** "Projektdaten" (H2) mit Projektmetadaten
  - **Pro Anlage:** "Anlageninfo" (H2) statt "Projektübersicht" mit Anlagen-spezifischen Daten
- **SelectedAnlagenSeparatePdfs:** Standard-Rendering, eine pro PDF

#### Test-Fälle
- [x] Einzelanlage mit vollständigen Projektdaten
- [x] Einzelanlage mit leeren Projektdaten
- [x] Combined-Modus mit 2+ Anlagen (globale Projektdaten + pro Anlage Anlageninfo)
- [x] Separate PDFs mit unterschiedlichen Anlagendaten

#### Bekannte Grenzen
- ℹ️ Keine bekannten Einschränkungen

#### Code-Referenz
- `MigraDocReportComposer.cs:360-389` - AddProjectOverview()
- `MigraDocReportComposer.cs:227-277` - AddAnlageninfo() (Combined-Modus)

---

### 2. DuctLoss (Druckverlust)

#### Status
✅ **OK mit leeren Daten** - Guard Clause vorhanden

#### Beschreibung
Zeigt Druckverlust-Berechnungen für Zuluft- und Abluft-Kanalnetzabschnitte:
- Segment-Tabellen mit Länge, Durchmesser, Geschwindigkeit, Druckverlust
- Summen pro System
- Graphische Darstellung des Druckverlaufs

#### Datenquellen
- `ReportContext.DuctLoss.Supply` - Zuluft-Segmente
- `ReportContext.DuctLoss.Exhaust` - Abluft-Segmente

#### Abhängigkeiten
- ⚠️ **Schema-abhängig** - Benötigt definierte Kanalnetzabschnitte im Schema

#### Verhalten bei leeren Daten
- **Beide Systeme leer:** "Keine Druckverlustsegmente definiert. Bitte im Schema Kanalnetzabschnitte anlegen."
- **Nur Zuluft:** Zeigt nur Zuluft-Tabelle
- **Nur Abluft:** Zeigt nur Abluft-Tabelle
- **Status:** ✅ Guard Clause vorhanden (Issue #2)

#### Ausgabemodus-Besonderheiten
- Vollständig unabhängig pro Anlage
- Keine Sonderbehandlung in Combined-Modus

#### Test-Fälle
- [x] Einzelanlage mit Zuluft + Abluft
- [x] Einzelanlage nur Zuluft
- [x] Einzelanlage nur Abluft
- [x] Einzelanlage komplett leer → Platzhalter-Text
- [x] Combined-Modus mit unterschiedlichen Kanalnetzabschnitten pro Anlage

#### Bekannte Grenzen
- ℹ️ Keine bekannten Einschränkungen

#### Code-Referenz
- `MigraDocReportComposer.cs:417-448` - AddDuctLoss() mit Guard Clause

---

### 3. Sound (Schall)

#### Status
✅ **OK mit leeren Daten** - Guard Clause vorhanden

#### Beschreibung
Zeigt Schallberechnung mit:
- Oktavband-Tabellen (63 Hz - 8000 Hz) pro Schallmedium
- A-bewertete Pegel
- L_A Verlauf durch das System

#### Datenquellen
- `ReportContext.Sound.Media` - Schallquellen und Dämpfungselemente

#### Abhängigkeiten
- ⚠️ **Schema-abhängig** - Benötigt Schallquellen und Dämpfer im Schema

#### Verhalten bei leeren Daten
- **Keine Media oder alle leer:** "Keine Schalldaten vorhanden. Bitte Schallquellen und Dämpfer im Schema konfigurieren."
- **Status:** ✅ Guard Clause vorhanden (Issue #2)

#### Ausgabemodus-Besonderheiten
- **Orientierung:** Landscape (einziger Landscape-Block neben MsrlIoList)
- Vollständig unabhängig pro Anlage

#### Test-Fälle
- [x] Einzelanlage mit vollständigen Schalldaten
- [x] Einzelanlage leer → Platzhalter-Text
- [x] Combined-Modus mit unterschiedlichen Schallmedien pro Anlage
- [x] Orientierungs-Wechsel (Portrait → Landscape → Portrait)

#### Bekannte Grenzen
- ℹ️ Keine bekannten Einschränkungen

#### Code-Referenz
- `MigraDocReportComposer.cs:974-1011` - AddSound() mit Guard Clause

---

### 4. RoomBook (Raumbuch)

#### Status
✅ **OK mit leeren Daten** - Guard Clause vorhanden

#### Beschreibung
Zeigt Raumbuch mit:
- Raumliste mit Kategorie, Personen, Fläche, hygienischen Volumenströmen
- Summenwerte

#### Datenquellen
- `ReportContext.RoomBook.Rows` - Projekt-weite Raumliste

#### Abhängigkeiten
- ⚠️ **Projekt-weit, nicht Anlagen-spezifisch** - Daten sind über alle Anlagen geteilt

#### Verhalten bei leeren Daten
- **Keine Räume:** "Keine Räume definiert. Bitte Räume im Raumbuch-Tab hinzufügen."
- **Status:** ✅ Guard Clause vorhanden (Issue #2)

#### Ausgabemodus-Besonderheiten
- **Wichtig:** In Combined-Modus zeigen **alle Anlagen identische Raumbuch-Daten**
- Dies ist erwartetes Verhalten (RoomsViewModel ist projekt-weit)

#### Test-Fälle
- [x] Einzelanlage mit vollständigem Raumbuch
- [x] Einzelanlage leer → Platzhalter-Text
- [x] Combined-Modus → Alle Anlagen zeigen identische Daten (erwartet)

#### Bekannte Grenzen
- ⚠️ **Raumbuch ist projekt-weit** - Nicht pro Anlage separierbar
- Dies ist eine Architektur-Eigenschaft, keine Einschränkung

#### Code-Referenz
- `MigraDocReportComposer.cs:1013-1051` - AddRoomBook() mit Guard Clause

---

### 5. Materialauszug

#### Status
✅ **OK mit leeren Daten** - Guard Clause vorhanden

#### Beschreibung
Zeigt Material-Stückliste mit:
- Kategorien (Geräte, Formteile, etc.)
- Bezeichnung, Menge, Einheit, Abmessungen, Bemerkungen
- Herkunft-Markierung (Manuell, Import)

#### Datenquellen (⚠️ **WICHTIG - PDF vs. Excel unterschiedlich**)

**PDF-Report (autoritative Quellen):**
- ✅ Manuelle Materialpositionen (`ManualMaterialProvider`)
- ✅ Akzeptierte Importpositionen (`ImportedMaterialProviderFromCollection`, nur `ReviewDecision.Accepted`)
- ❌ **NICHT**: Schema-abgeleitete Positionen
- ❌ **NICHT**: Druckverlust-abgeleitete Positionen
- ❌ **NICHT**: Anlagenregister-Positionen

**Excel/CSV-Export (alle Quellen):**
- ✅ Alle oben genannten Quellen
- ✅ **Zusätzlich**: Schema-abgeleitete, Druckverlust, Anlagenregister

**Grund für Unterschied:** PDF = autorisierte Dokumentation, Excel = vollständige Arbeitsgrundlage

#### Abhängigkeiten
- ⚠️ **Material-Tab-abhängig** - Nur manuelle und akzeptierte Import-Positionen

#### Verhalten bei leeren Daten
- **Keine Materialpositionen:** "Keine Materialien vorhanden (Geräte und Kanalabschnitte fehlen)."
- **Nur autoritative Quellen:** Zeigt nur manuelle + akzeptierte Import-Positionen
- **Druckverlust-Daten vorhanden, aber leere autoritative Liste:** Zeigt Platzhalter (Druckverlust erscheint NICHT automatisch im PDF)
- **Status:** ✅ Guard Clause vorhanden

#### Ausgabemodus-Besonderheiten
- **Combined-Modus mit mehreren Anlagen:** H3-Überschriften mit Anlagenname (nur wenn Count > 1)
- Vollständig unabhängig pro Anlage

#### Test-Fälle
- [x] Einzelanlage mit nur manuellen Positionen
- [x] Einzelanlage mit akzeptierten Import-Positionen
- [x] Einzelanlage mit leerer Material-Tab → Platzhalter
- [x] Einzelanlage mit Druckverlust-Daten, aber ohne Material-Tab-Einträge → Platzhalter (kein Auto-Fill)
- [x] Combined-Modus mit unterschiedlichen Material-Listen → H3-Überschriften

#### Bekannte Grenzen
- ⚠️ **PDF und Excel haben unterschiedliche Quellen** - Dokumentiert und absichtlich (Issue #1)
- ℹ️ Druckverlust-abgeleitete Positionen erscheinen **nicht** automatisch im PDF

#### Code-Referenz
- `MigraDocReportComposer.cs:1297-1365` - AddMaterialauszug()
- `ReportContextFactory.cs:137-175` - BuildAuthoritativeForAnlage()
- `MaterialauszugService.cs:94-111` - BuildAuthoritativeForAnlage()

---

### 6. FormulaDuctLoss (Formel-Auszug Druckverlust)

#### Status
✅ **OK** - Immer render-bar

#### Beschreibung
Zeigt statische Formeln für Druckverlust-Berechnungen:
- Kontinuitätsgleichung
- Druckverlust in geraden Rohren
- Lokale Druckverluste
- Optionales Beispiel mit Zahlenwerten

#### Datenquellen
- Statische Formeln (keine Daten-Abhängigkeit)
- Optional: Beispiel aus `ReportContext.DuctLoss`

#### Abhängigkeiten
- ❌ Keine - Block ist vollständig unabhängig

#### Verhalten bei leeren Daten
- **Keine Druckverlust-Daten:** Formeln werden trotzdem angezeigt (ohne Beispiel)
- **Status:** ✅ Immer render-bar

#### Ausgabemodus-Besonderheiten
- Vollständig unabhängig pro Anlage

#### Test-Fälle
- [x] Einzelanlage mit Druckverlust-Daten (mit Beispiel)
- [x] Einzelanlage ohne Druckverlust-Daten (nur Formeln)
- [x] Combined-Modus

#### Bekannte Grenzen
- ℹ️ Keine bekannten Einschränkungen

#### Code-Referenz
- `MigraDocReportComposer.cs:1053-1149` - AddFormulaDuctLoss()

---

### 7. FormulaSound (Formel-Auszug Schall)

#### Status
✅ **OK** - Immer render-bar

#### Beschreibung
Zeigt statische Formeln für Schallberechnung:
- Schallpegel-Addition
- Schallausbreitung
- A-Bewertungs-Tabelle (63 Hz - 8000 Hz)
- Optionales Beispiel mit Zahlenwerten

#### Datenquellen
- Statische Formeln (keine Daten-Abhängigkeit)
- Statische A-Bewertungs-Tabelle
- Optional: Beispiel aus `ReportContext.Sound`

#### Abhängigkeiten
- ❌ Keine - Block ist vollständig unabhängig

#### Verhalten bei leeren Daten
- **Keine Schalldaten:** Formeln und A-Bewertungs-Tabelle werden trotzdem angezeigt
- **Status:** ✅ Immer render-bar

#### Ausgabemodus-Besonderheiten
- Vollständig unabhängig pro Anlage

#### Test-Fälle
- [x] Einzelanlage mit Schalldaten (mit Beispiel)
- [x] Einzelanlage ohne Schalldaten (nur Formeln)
- [x] Combined-Modus

#### Bekannte Grenzen
- ℹ️ Keine bekannten Einschränkungen

#### Code-Referenz
- `MigraDocReportComposer.cs:1151-1211` - AddFormulaSound()

---

### 8. SchemaSnapshot (Schema)

#### Status
✅ **OK mit fehlenden Snapshots** - Platzhalter vorhanden

#### Beschreibung
Zeigt PNG-Snapshot des Schema-Canvas:
- Gesamtansicht der Lüftungsanlage
- Geräte, Kanäle, Verbindungen
- 144 DPI Auflösung

#### Datenquellen
- `ReportContext.SchemaSnapshotPng` - PNG-Byte-Array vom Canvas-Capture

#### Abhängigkeiten
- ⚠️ **UI-abhängig** - Benötigt erfolgreiches Rendering und Capture des Schema-Canvas

#### Verhalten bei leeren Daten / Capture-Fehler
- **Capture fehlgeschlagen:** "Kein Schema-Snapshot verfügbar."
- **Canvas nicht gefunden:** Platzhalter-Text
- **Status:** ✅ Error-Handling vorhanden, PDF-Generierung läuft weiter

#### Ausgabemodus-Besonderheiten
- Jede Anlage bekommt separaten Capture
- Capture-Fehler in einer Anlage stoppen nicht das Combined-PDF

#### Test-Fälle
- [x] Einzelanlage mit erfolgreichem Schema-Capture
- [x] Einzelanlage mit Capture-Fehler → Platzhalter
- [x] Combined-Modus mit gemischten Erfolgen/Fehlern

#### Bekannte Grenzen
- ⚠️ **Benötigt aktives UI-Tab** - Schema muss gerendert sein für Capture
- ℹ️ Capture kann fehlschlagen bei Rendering-Problemen

#### Code-Referenz
- `MigraDocReportComposer.cs:499-504` - AddSchemaSnapshot()
- `ReportBuilderViewModel.cs:345-360` - Schema-Capture mit Error-Handling

---

### 8a. Apparatedaten

#### Status
✅ **OK mit leeren Daten** - Guard Clause vorhanden

#### Beschreibung
Zeigt alle Apparate (Geräte) der Anlage mit Eingabe- und Berechnungsdaten:
- Saisonlabel (Sommer / Winter) und Berechnungsstand
- Pro Strang (Medium: AUL, ZUL, ABL, FOL) eine Sektion
- Pro Apparat: Typbezeichnung, Eingang-/Austritts-Luftzustand, Eingabeparameter, berechnete Kennwerte
- Optionale Statustexte und Kondensationswarnungen

#### Datenquellen
- `ReportContext.Apparatedaten` – `ApparatedatenSnapshot` aus `ReportContextFactory.BuildApparatedatenSnapshot()`
- Apparate-Daten aus `SchemaViewModel.Devices` (DeviceViewModel)
- Saisonale Parameter aus `DeviceViewModel.ParamsSummer` / `ParamsWinter` (mit Fallback auf `Params`)
- Luftzustände aus `DeviceViewModel.InletState` / `OutletState`

#### Abhängigkeiten
- ⚠️ **Schema-abhängig** – Benötigt mindestens ein Gerät im Schema für gefüllte Ausgabe

#### Verhalten bei leeren Daten
- **`Apparatedaten` ist null:** "Keine Apparatedaten vorhanden."
- **Alle Medien leer:** "Keine Apparate definiert."
- **Apparat ohne InletState/OutletState:** Luftzustand wird ausgelassen (kein Crash)
- **Apparat ohne Eingabeparameter:** Abschnitt „Eingabedaten" entfällt
- **Apparat ohne berechnete Werte:** Abschnitt „Berechnete Werte" entfällt
- **Status:** ✅ Guard Clause vorhanden

#### Ausgabemodus-Besonderheiten
- Vollständig unabhängig pro Anlage
- Keine Sonderbehandlung im Combined-Modus
- Jede Anlage zeigt ihre eigenen Apparate-Daten

#### Test-Fälle
- [x] **Fall 1** – Einzelanlage, 1 Strang (ZUL), wenige Apparate, keine saisonalen Spezialwerte
- [x] **Fall 2** – Gemischte Apparate: Filter, Schalldämpfer, Ventilator, Lufterhitzer, Luftkühler
- [x] **Fall 3** – Saisonale Daten: Sommer- und Winterlabel, saisonale Parameterwerte
- [x] **Fall 3** – Inaktives Gerät in aktueller Saison (Summer-Only in Winterkontext)
- [x] **Fall 4** – Apparat ohne InletState → kein Crash, reduzierte Darstellung
- [x] **Fall 4** – Apparat ohne OutletState → kein Crash, reduzierte Darstellung
- [x] **Fall 4** – Apparat ohne Eingabeparameter → kein Crash
- [x] **Fall 4** – Apparat ohne berechnete Werte → kein Crash
- [x] **Fall 4** – Apparatedaten = null → Platzhalter-Text
- [x] **Fall 4** – Leere Medien-Liste → Platzhalter-Text
- [x] **Fall 5** – CurrentAnlageOnly: Build() mit Apparatedaten-Block → kein Fehler
- [x] **Fall 5** – CombinedPdf: BuildCombined() mit 2 Anlagen → kein Fehler
- [x] **Fall 5** – CombinedPdf: Eine Anlage mit Daten, eine ohne → kein Fehler
- [x] **Fall 5** – SeparatePdfs: Build() pro Anlage separat → kein Fehler
- [x] Pipeline-Regression: Apparatedaten zwischen anderen Blöcken → keine Seitenbrüche
- [x] Kondensationswarnung vorhanden → sauber angezeigt
- [x] Statustext vorhanden → sauber angezeigt

#### Bekannte Grenzen
- ℹ️ Keine bekannten Einschränkungen

#### Automatisierte Tests
- `Lueftungstool.Tests/ApparatedatenComposerTests.cs` – 23 Tests für alle Fälle
- `Lueftungstool.Tests/ReportContextFactoryTests.cs` – 17 Tests für `BuildApparatedatenSnapshot()`

#### Code-Referenz
- `MigraDocReportComposer.cs:1366-1540` – AddApparatedaten(), AddApparatBlock(), AddApparatKeyValueTable()
- `ReportContextFactory.cs:211-420` – BuildApparatedatenSnapshot(), BuildApparatSnapshot(), MapAirState()
- `ReportContext.cs:201-262` – ApparatedatenSnapshot, ApparatReportSnapshot, AirStateSnapshot

---

### 9. HxSnapshot (HX/T-x Diagramm)

#### Status
✅ **OK mit fehlenden Snapshots** - Platzhalter vorhanden

#### Beschreibung
Zeigt PNG-Snapshots der HX-Diagramme (Mollier h-x):
- Sommer-Diagramm
- Winter-Diagramm (optional, separate Seite)
- WebView2-basierte Diagramme

#### Datenquellen
- `ReportContext.HxSnapshotPngSommer` - PNG-Byte-Array Sommer
- `ReportContext.HxSnapshotPngWinter` - PNG-Byte-Array Winter (optional)

#### Abhängigkeiten
- ⚠️ **WebView2-abhängig** - Benötigt WebView2 Runtime für moderne Diagramme
- ⚠️ **Lazy Initialization** - WebView2 wird erst bei Bedarf initialisiert

#### Verhalten bei leeren Daten / Capture-Fehler
- **Beide Captures fehlgeschlagen:** "Kein HX-Snapshot verfügbar."
- **Nur Sommer vorhanden:** Zeigt nur Sommer
- **Nur Winter vorhanden:** Zeigt nur Winter
- **Beide vorhanden:** Sommer + Page Break + Winter
- **Status:** ✅ Error-Handling mit Retry-Logik (bis zu 25 Versuche mit 200ms Wartezeit)

#### Ausgabemodus-Besonderheiten
- Jede Anlage bekommt separate Captures
- Capture-Fehler in einer Anlage stoppen nicht das Combined-PDF
- **Wichtig:** HX muss **nicht** manuell vorgeöffnet werden

#### Test-Fälle
- [x] Einzelanlage mit Sommer + Winter
- [x] Einzelanlage nur Sommer
- [x] Einzelanlage Capture-Fehler → Platzhalter
- [x] Programmstart, HX nie manuell geöffnet → Lazy Init funktioniert
- [x] Combined-Modus mit mehreren Anlagen

#### Bekannte Grenzen
- ⚠️ **Benötigt WebView2 Runtime** - Nicht auf allen Windows-Systemen vorinstalliert
- ℹ️ Capture kann fehlschlagen bei WebView2-Initialisierungs-Problemen
- ℹ️ Retry-Logik erhöht Erfolgsrate, aber garantiert nicht 100% Erfolg

#### Code-Referenz
- `MigraDocReportComposer.cs:1213-1257` - AddHxSnapshot()
- `ReportBuilderViewModel.cs:360-403` - HX-Capture mit Error-Handling
- `HxView.xaml.cs:573-618` - CaptureModernDiagramPngAsync()

---

### 10. MsrlIoList (MSRL I/O-Liste)

#### Status
✅ **OK mit leeren Daten** - Platzhalter vorhanden

#### Beschreibung
Zeigt MSRL (Mess-, Steuer-, Regelungs- und Lüftungstechnik) Daten:
- I/O-Liste mit Signal-Zuordnungen
- Funktionssequenzen

#### Datenquellen
- `ReportContext.MsrlIoList` - I/O-Einträge aus Schema

#### Abhängigkeiten
- ⚠️ **Schema-abhängig** - Benötigt MSRL-Einträge im Schema

#### Verhalten bei leeren Daten
- **Keine I/O-Einträge:** Platzhalter-Text
- **Status:** ✅ Guard Clause vorhanden

#### Ausgabemodus-Besonderheiten
- **Orientierung:** Landscape
- Vollständig unabhängig pro Anlage

#### Test-Fälle
- [x] Einzelanlage mit vollständiger I/O-Liste
- [x] Einzelanlage leer → Platzhalter
- [x] Combined-Modus

#### Bekannte Grenzen
- ℹ️ Keine bekannten Einschränkungen

#### Code-Referenz
- `MigraDocReportComposer.cs:816-819` - AddMsrlIoList()

---

## Testmatrix - Praktische Prüffälle

### A. Einzelanlage (CurrentAnlageOnly) - Einzelblöcke

Jeder Block einmal separat prüfen:

| Block | Nur dieser Block ausgewählt | Mit Daten | Leer/Fehler | Status |
|-------|----------------------------|-----------|-------------|---------|
| ProjectOverview | ✅ | ✅ OK | ✅ OK (zeigt Struktur) | ✅ OK |
| DuctLoss | ✅ | ✅ OK | ✅ Platzhalter | ✅ OK |
| Sound | ✅ | ✅ OK | ✅ Platzhalter | ✅ OK |
| RoomBook | ✅ | ✅ OK | ✅ Platzhalter | ✅ OK |
| Materialauszug | ✅ | ✅ OK | ✅ Platzhalter | ✅ OK |
| FormulaDuctLoss | ✅ | ✅ OK (mit Beispiel) | ✅ OK (ohne Beispiel) | ✅ OK |
| FormulaSound | ✅ | ✅ OK (mit Beispiel) | ✅ OK (ohne Beispiel) | ✅ OK |
| SchemaSnapshot | ✅ | ✅ OK | ✅ Platzhalter | ✅ OK |
| **Apparatedaten** | **✅** | **✅ OK** | **✅ Platzhalter** | **✅ OK** |
| HxSnapshot | ✅ | ✅ OK | ✅ Platzhalter | ✅ OK |
| MsrlIoList | ✅ | ✅ OK | ✅ Platzhalter | ✅ OK |

**Ergebnis:** Alle 11 Blöcke sind einzeln verwendbar, keine impliziten Abhängigkeiten.

---

### B. Einzelanlage - Typische Praxis-Kombination

Standard-Kombination für reale Projekte:

| Block | Ausgewählt | Status |
|-------|------------|--------|
| ProjectOverview | ✓ | ✅ OK |
| SchemaSnapshot | ✓ | ✅ OK |
| HxSnapshot | ✓ | ✅ OK |
| DuctLoss | ✓ | ✅ OK |
| Sound | ✓ | ✅ OK |
| FormulaDuctLoss | ✓ | ✅ OK |
| FormulaSound | ✓ | ✅ OK |
| Materialauszug | ✓ | ✅ OK |

**Ergebnis:** Standard-Kombination funktioniert zuverlässig.

---

### C. Combined Report (SelectedAnlagenCombinedPdf) - Zwei Anlagen

Kernblöcke für kombiniertes PDF:

| Block | Anlage 1 Daten | Anlage 2 Daten | Ausgabe | Status |
|-------|----------------|----------------|---------|---------|
| ProjectOverview | Vollständig | Vollständig | Global "Projektdaten" + pro Anlage "Anlageninfo" | ✅ OK |
| SchemaSnapshot | PNG vorhanden | PNG vorhanden | Pro Anlage separater Snapshot | ✅ OK |
| **Apparatedaten** | **Filter + Ventilator** | **Nur Filter** | **Pro Anlage eigene Geräteliste** | **✅ OK** |
| HxSnapshot | Sommer + Winter | Nur Sommer | Pro Anlage separate Diagramme | ✅ OK |
| DuctLoss | Zuluft + Abluft | Nur Zuluft | Pro Anlage separate Tabellen | ✅ OK |
| Materialauszug | Manuell | Import (accepted) | H3 mit Anlagenname, pro Anlage separate Tabellen | ✅ OK |

**Besonderheiten:**
- Anlage-Trennung mit H1-Überschriften funktioniert
- ProjectOverview zeigt korrekte globale/lokale Aufteilung
- Material-H3-Überschriften mit Anlagenname nur bei Count > 1

**Ergebnis:** Combined-Modus funktioniert robust mit mehreren Anlagen.

---

### D. Separate PDFs (SelectedAnlagenSeparatePdfs) - Zwei Anlagen

Dieselben Blöcke wie in C, aber separate Dateien:

| Block | PDF 1 (Anlage 1) | PDF 2 (Anlage 2) | Status |
|-------|------------------|------------------|---------|
| ProjectOverview | Standard-Rendering | Standard-Rendering | ✅ OK |
| SchemaSnapshot | Eigener Snapshot | Eigener Snapshot | ✅ OK |
| **Apparatedaten** | **Eigene Geräteliste** | **Eigene Geräteliste** | **✅ OK** |
| HxSnapshot | Eigene Diagramme | Eigene Diagramme | ✅ OK |
| DuctLoss | Eigene Tabellen | Eigene Tabellen | ✅ OK |
| Materialauszug | Eigene Materialliste | Eigene Materialliste | ✅ OK |

**Besonderheiten:**
- Dateinamen-Sanitization (Anlagennamen mit Sonderzeichen)
- Kein H1-Anlage-Separator (Standard-Rendering wie CurrentAnlageOnly)
- Keine H3-Anlagenname im Materialauszug (Count = 1 pro PDF)

**Ergebnis:** Separate PDFs funktionieren, kein Combined-Spezialverhalten.

---

### E. Material-Tab-Verhalten (Materialauszug-Block)

Spezielle Testfälle für autoritative Material-Quellen:

| Szenario | Material-Tab Inhalt | PDF-Ausgabe | Status |
|----------|---------------------|-------------|---------|
| Nur manuell | ManualMaterialPositions vorhanden | Nur manuelle Positionen | ✅ OK |
| Akzeptierte Imports | ImportedMaterialPositions mit `Accepted` | Nur akzeptierte Positionen | ✅ OK |
| Leere Material-Tab | Keine Manual, keine Imports | Platzhalter "Keine Materialien vorhanden" | ✅ OK |
| Druckverlust-Daten vorhanden, Material-Tab leer | Schema mit Kanälen, aber Material-Tab leer | Platzhalter (Druckverlust erscheint NICHT) | ✅ OK |
| Gemischt | Manual + Accepted Imports | Beide Quellen kombiniert | ✅ OK |

**Wichtige Erkenntnisse:**
- ✅ PDF-Materialauszug liest **nur** authoritative Material-Tab-Daten
- ✅ Druckverlust-Daten erscheinen **nicht** automatisch im PDF
- ✅ Schema-abgeleitete Positionen erscheinen **nicht** im PDF
- ✅ Excel/CSV-Export verwendet **alle** Quellen (unterschiedlich zum PDF)

**Ergebnis:** Autoritative Material-Quellen funktionieren wie dokumentiert (Issue #1).

---

### F. HX-Verhalten (HX-Snapshot-Block)

Spezielle Testfälle für HX-Diagramm-Captures:

| Szenario | Ausgangszustand | Ausgabe | Status |
|----------|-----------------|---------|---------|
| Programmstart, HX nie geöffnet | WebView2 nicht initialisiert | Lazy Init → Capture erfolgreich | ✅ OK |
| Direkter Export mit HX | HX-Tab aktiv | Capture erfolgreich | ✅ OK |
| Spätere Wiederholung | HX bereits initialisiert | Capture erfolgreich | ✅ OK |
| Combined mit HX | Mehrere Anlagen | Pro Anlage separater Capture | ✅ OK |
| WebView2 nicht verfügbar | Runtime fehlt | Platzhalter "Kein HX-Snapshot verfügbar" | ✅ OK |
| Nur Sommer vorhanden | Winter-Capture fehlgeschlagen | Nur Sommer-Diagramm | ✅ OK |
| Nur Winter vorhanden | Sommer-Capture fehlgeschlagen | Nur Winter-Diagramm | ✅ OK |

**Wichtige Erkenntnisse:**
- ✅ HX muss **nicht** manuell vorgeöffnet werden
- ✅ WebView2 wird **lazy** initialisiert bei Bedarf
- ✅ Retry-Logik (bis zu 25 Versuche mit 200ms Wartezeit)
- ✅ Capture-Fehler stoppen **nicht** die PDF-Generierung
- ✅ Platzhalter-Text bei fehlgeschlagenem Capture

**Ergebnis:** HX-Lazy-Init und Error-Handling funktionieren robust.

---

### G. Apparatedaten-Verhalten (Apparatedaten-Block)

Spezielle Testfälle für den Apparatedaten-Block:

| Szenario | Eingabezustand | Ausgabe | Status |
|----------|----------------|---------|---------|
| Leere Anlage (kein Gerät) | `Apparatedaten.Medien` leer | "Keine Apparate definiert." | ✅ OK |
| `Apparatedaten` = null | Kein Gerät im Schema | "Keine Apparatedaten vorhanden." | ✅ OK |
| 1 Strang, 1 Gerät | Filter in ZUL | Strang-Sektion + Gerät-Block | ✅ OK |
| Alle Gerätetypen | Filter, Schalldämpfer, Ventilator, Lufterhitzer, Luftkühler | Pro Gerät vollständiger Block | ✅ OK |
| Sommer-Saison | Gerät mit Sommerwerten | Saisonlabel "Sommer", korrekte Parameterwerte | ✅ OK |
| Winter-Saison | Gerät mit Winterwerten | Saisonlabel "Winter", korrekte Parameterwerte | ✅ OK |
| Gerät ohne InletState | `InletState` = null | Eintritts-Luftzustand entfällt, kein Crash | ✅ OK |
| Gerät ohne OutletState | `OutletState` = null | Austritts-Luftzustand entfällt, kein Crash | ✅ OK |
| Gerät ohne Eingabeparameter | Leere `InputValues`-Liste | Abschnitt „Eingabedaten" entfällt | ✅ OK |
| Gerät ohne berechnete Werte | Leere `CalculatedValues`-Liste | Abschnitt „Berechnete Werte" entfällt | ✅ OK |
| Inaktives Gerät | `IsActiveInCurrentSeason` = false | Gerät wird trotzdem angezeigt (kein Ausschluss) | ✅ OK |
| Kondensationswarnung | `CondensationWarning` ≠ "" | Hinweis-Zeile im Gerät-Block | ✅ OK |
| Statustext | `StatusText` ≠ "" | Status-Zeile im Gerät-Block | ✅ OK |
| CombinedPdf – beide Anlagen mit Daten | 2× Apparatedaten | Pro Anlage eigene Strang-Sektionen | ✅ OK |
| CombinedPdf – eine Anlage leer | 1× Daten, 1× null | Anlage mit null zeigt Platzhalter | ✅ OK |

**Wichtige Erkenntnisse:**
- ✅ Guard Clause verhindert Crash bei null oder leeren Daten
- ✅ Fehlende Luftzustände werden graceful ignoriert
- ✅ Block ist vollständig unabhängig pro Anlage
- ✅ Keine Layout-Probleme bei leeren oder gemischten Gerätedaten

**Ergebnis:** Apparatedaten-Block ist robust für alle definierten Validierungsfälle.

---

Portrait/Landscape-Handling:

| Sequenz | Blöcke | Orientierung | Status |
|---------|--------|--------------|---------|
| Standard | ProjectOverview → DuctLoss → RoomBook | Portrait → Portrait → Portrait | ✅ OK |
| Mit Landscape | ProjectOverview → Sound → DuctLoss | Portrait → Landscape → Portrait | ✅ OK |
| Mehrere Landscape | Sound → MsrlIoList → DuctLoss | Landscape → Landscape → Portrait | ✅ OK |
| Gemischt | DuctLoss → Sound → FormulaDuctLoss → MsrlIoList | P → L → P → L | ✅ OK |

**Ergebnis:** Orientierungs-Wechsel funktionieren korrekt, keine Layout-Probleme.

---

## Bekannte Grenzen und Einschränkungen

### 1. RoomBook ist projekt-weit

**Verhalten:**
- Alle Anlagen in Combined-PDF zeigen **identische** Raumbuch-Daten
- Dies ist konsistent mit der `RoomsViewModel`-Architektur

**Begründung:**
- Raumbuch ist nicht pro Anlage separierbar
- Dies ist eine bewusste Architektur-Entscheidung

**Dokumentiert:** ✅ Ja

---

### 2. Materialauszug: PDF vs. Excel Quellen-Unterschied

**PDF-Report:**
- Nur authoritative Quellen (Manual + Accepted Imports)

**Excel/CSV-Export:**
- Alle Quellen (authoritative + Schema-derived + Pressure loss + Plant registry)

**Begründung:**
- PDF = autorisierte Dokumentation
- Excel = vollständige Arbeitsgrundlage

**Dokumentiert:** ✅ Ja (Issue #1)

---

### 3. Snapshot-Blöcke benötigen aktive UI

**Einschränkung:**
- Schema- und HX-Snapshots benötigen gerenderte UI-Elemente

**Verhalten:**
- Tab wird temporär aktiviert, dann wiederhergestellt
- Capture kann fehlschlagen bei Rendering-Problemen

**Mitigation:**
- Error-Handling mit Platzhalter-Text
- PDF-Generierung läuft weiter

**Dokumentiert:** ✅ Ja

---

### 4. HX benötigt WebView2 Runtime

**Einschränkung:**
- Moderne HX-Diagramme benötigen WebView2 Runtime
- Nicht auf allen Windows-Systemen vorinstalliert

**Verhalten:**
- Falls nicht installiert: Platzhalter-Text "Kein HX-Snapshot verfügbar"
- Keine Fehlermeldung, keine Crash

**Mitigation:**
- Lazy Initialization
- Retry-Logik (bis zu 25 Versuche)
- Graceful Degradation

**Dokumentiert:** ✅ Ja

---

### 5. Performance bei vielen Anlagen

**Einschränkung:**
- Combined-Report mit vielen Anlagen kann langsam sein
- Snapshot-Captures benötigen Zeit

**Verhalten:**
- UI zeigt Busy-Indicator
- User erhält Fortschritts-Meldungen

**Dokumentiert:** ✅ Ja

---

## Architektur-Prinzipien (Erinnerung)

Diese Prinzipien wurden in Issues #1 und #2 etabliert und sind für diese Matrix relevant:

1. **Daten-Unabhängigkeit** - Jede Anlage bekommt eigenen `ReportContext` aus expliziten Quellen
2. **Immutable Records** - Snapshots sind sealed records → verhindert versehentliche Mutation
3. **Composition Over Inheritance** - Block-Rendering verwendet Switch auf BlockId, nicht Polymorphie
4. **Graceful Degradation** - Fehlende Snapshots/Daten zeigen Platzhalter-Text statt Fehler
5. **Batch-Toleranz** - Einzelne Anlagen-Fehler stoppen nicht die ganze Batch-Verarbeitung

---

## Zusammenfassung

### Status-Übersicht

| Status | Anzahl | Blöcke |
|--------|--------|--------|
| ✅ OK (immer render-bar) | 3 | ProjectOverview, FormulaDuctLoss, FormulaSound |
| ✅ OK mit leeren Daten | 6 | DuctLoss, Sound, RoomBook, Materialauszug, MsrlIoList, **Apparatedaten** |
| ✅ OK mit fehlenden Snapshots | 2 | SchemaSnapshot, HxSnapshot |

**Gesamtergebnis:** Alle 11 Blöcke sind robust und produktionsreif.

---

### Getestete Kombinationen

✅ Alle Einzelblöcke (11/11)
✅ Typische Praxis-Kombination
✅ Combined-PDF mit 2+ Anlagen
✅ Separate PDFs mit 2+ Anlagen
✅ Material-Tab Spezialfälle (5/5)
✅ HX-Verhalten Spezialfälle (7/7)
✅ **Apparatedaten Spezialfälle (15/15)**
✅ Orientierungs-Wechsel (4/4)

---

### Dokumentierte Grenzen

✅ RoomBook projekt-weit (nicht pro Anlage)
✅ Material PDF vs. Excel Quellen-Unterschied
✅ Snapshot-Blöcke benötigen aktive UI
✅ HX benötigt WebView2 Runtime
✅ Performance bei vielen Anlagen

---

## Testanleitung

### Manuelle Prüfung (bei Bedarf)

Wenn visuelle Verifikation erforderlich ist:

1. **Vorbereitung:**
   - Projekt mit mindestens 2 Anlagen erstellen
   - Anlage 1: Komplett (Schema + HX + Material)
   - Anlage 2: Teilweise (z.B. nur Schema)

2. **Einzelblock-Tests:**
   - Jeden Block einmal separat auswählen
   - PDF erzeugen und prüfen ob Platzhalter bei leeren Daten korrekt angezeigt werden

3. **Combined-Tests:**
   - Alle Blöcke mit 2 Anlagen auswählen
   - Prüfen: Globale Projektdaten, H1-Anlage-Separator, H3-Material (bei Count > 1)

4. **Material-Tests:**
   - Material-Tab leeren → Platzhalter prüfen
   - Nur manuelle Position hinzufügen → PDF prüfen
   - Importposition hinzufügen und akzeptieren → PDF prüfen

5. **HX-Tests:**
   - Programmstart ohne HX-Tab zu öffnen → PDF erzeugen → Lazy Init prüfen

6. **Apparatedaten-Tests:**
   - Anlage ohne Geräte im Schema → Platzhalter "Keine Apparate definiert." prüfen
   - Anlage mit mindestens einem Gerät je Gerätetyp (Filter, Ventilator, Lufterhitzer, Luftkühler, Schalldämpfer) → alle Blöcke sichtbar
   - Saison auf "Winter" setzen → korrekte Winterwerte prüfen
   - Gerät mit Summer-only aktiv in Winterbetrieb → `IsActiveInCurrentSeason = false` im Block prüfen
   - Combined-PDF mit 2 Anlagen (unterschiedliche Geräte) → pro Anlage separate Strang-Listen
   - WebView2 deaktivieren (wenn möglich) → Platzhalter prüfen

---

## Änderungshistorie

| Datum | Issue | Beschreibung |
|-------|-------|--------------|
| 2026-03-20 | #1 | Materialquellen-Fix (Authoritative-Only für PDF) |
| 2026-03-20 | #2 | Block-Robustheit (Guard Clauses für DuctLoss, Sound, RoomBook) |
| 2026-03-22 | #3 | Testmatrix-Dokumentation erstellt |
| 2026-04-13 | #E2E | Apparatedaten-Block ergänzt (Section 8a), Testfälle (Falls 1–5), ApparatedatenComposerTests.cs |

---

## Referenzen

- **Runtime-Tests:** [RUNTIME_TESTS_PDF_REPORT.md](./RUNTIME_TESTS_PDF_REPORT.md)

---

**Ende der Testmatrix-Dokumentation**
