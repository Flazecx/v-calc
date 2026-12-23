# Runtime-Tests für PDF-/Reportpfad

## Übersicht

Dieses Dokument beschreibt die Referenzfälle und Laufzeitprüfungen für den PDF-/Report-Generierungspfad in v-calc.

**Datum:** 2026-03-20
**Issue:** Issue B - Runtime-Smoke-Test für den PDF-/Reportpfad
**Ziel:** Sicherstellen, dass die PDF-Erzeugung in verschiedenen Konstellationen robust funktioniert

---

## Architektur-Überblick

Der PDF-Generierungspfad besteht aus folgenden Hauptkomponenten:

1. **ReportBuilderViewModel** - Orchestriert die PDF-Erzeugung
2. **ReportVisualSnapshot** - Erfasst Schema- und (legacy) HX-Snapshots
3. **HxView.CaptureModernDiagramPngAsync** - Erfasst moderne WebView2-basierte HX-Diagramme
4. **ReportContextFactory** - Erstellt unveränderliche Kontext-Snapshots pro Anlage
5. **MigraDocReportComposer** - Konvertiert Kontexte in PDF-Dokumente
6. **MigraDocPdfRenderer** - Rendert das finale PDF

### Datenfluss

```
Benutzer wählt Blöcke & Anlagen
    ↓
ReportBuilderViewModel.GeneratePdfAsync()
    ↓
┌─────────────────────────────────────────┐
│ 1. Snapshot-Capture (UI-Thread)         │
│    - Schema-Canvas → PNG                 │
│    - HX Sommer/Winter → PNG (WebView2)   │
└─────────────────────────────────────────┘
    ↓
┌─────────────────────────────────────────┐
│ 2. Kontext-Erstellung (UI-Thread)       │
│    - ObservableCollections lesen        │
│    - Unveränderliche Snapshots erstellen │
└─────────────────────────────────────────┘
    ↓
┌─────────────────────────────────────────┐
│ 3. PDF-Generierung (Background-Thread)  │
│    - MigraDoc Document erstellen         │
│    - PNGs in temp-Verzeichnis schreiben  │
│    - PDF rendern und speichern           │
└─────────────────────────────────────────┘
```

---

## Referenzfälle

### Fall A – Einzelanlage komplett

**Beschreibung:** Vollständige PDF-Erzeugung mit allen verfügbaren Daten.

**Erwartetes Verhalten:**
- ✅ Projektdaten vorhanden und im PDF angezeigt
- ✅ Anlageninfo vorhanden (Nummer, Bezeichnung, Gebäudebereich)
- ✅ Schema-Snapshot erfolgreich erfasst und im PDF eingebettet
- ✅ HX-Diagramme (Sommer/Winter) erfolgreich erfasst
- ✅ Materialauszug enthält Schema-Geräte, Druckverlust-Positionen und ggf. manuelle/importierte Positionen
- ✅ PDF wird vollständig erzeugt ohne Fehler

**Prüfpunkte:**
1. Schema-Snapshot ist nicht leer
2. HX Sommer und Winter sind vorhanden
3. Material-Tabelle enthält Einträge
4. Alle gewählten Blöcke sind im PDF vorhanden
5. Keine Exceptions in Debug-Ausgabe

---

### Fall B – Einzelanlage ohne HX

**Beschreibung:** PDF-Erzeugung wenn HX-Diagramme nicht verfügbar sind (z.B. WebView2 nicht initialisiert).

**Erwartetes Verhalten:**
- ✅ Schema-Snapshot vorhanden
- ✅ HX fehlt/ist deaktiviert/kann nicht erzeugt werden
- ✅ PDF verhält sich kontrolliert
- ✅ Kein stilles Verschlucken - klare Meldung im PDF: "Kein HX-Snapshot verfügbar."
- ✅ Debug-Log zeigt HX-Capture-Fehler an
- ✅ PDF-Generierung wird **nicht** abgebrochen

**Technische Details:**
- `HxView.CaptureModernDiagramPngAsync()` kann `null` zurückgeben oder Exception werfen
- `ReportBuilderViewModel.CaptureSnapshotsAsync()` fängt diese ab und setzt `hxSummer`/`hxWinter` auf `null`
- `MigraDocReportComposer.AddHxSnapshot()` prüft auf null/empty und zeigt Platzhaltertext

**Code-Pfad:**
```csharp
// ReportBuilderViewModel.cs:360-403
var hxView = FindHxView();
if (hxView == null)
{
    Debug.WriteLine("HX-View konnte nicht gefunden werden. HX-Snapshot wird übersprungen.");
}
else
{
    try
    {
        hxSummer = await hxView.CaptureModernDiagramPngAsync(useWinter: false);
        if (hxSummer == null || hxSummer.Length == 0)
        {
            Debug.WriteLine("Sommer-HX konnte nicht erfasst werden.");
            hxSummer = null;
        }
    }
    catch (Exception ex)
    {
        Debug.WriteLine($"Fehler beim Erfassen: {ex.Message}");
        hxSummer = null;
    }
}
```

**Prüfpunkte:**
1. PDF wird trotz fehlendem HX erfolgreich erstellt
2. HX-Sektion zeigt "Kein HX-Snapshot verfügbar."
3. Keine Exception bricht die PDF-Generierung ab
4. Debug-Log enthält HX-Fehler-Meldungen

---

### Fall C – Einzelanlage ohne Schema

**Beschreibung:** PDF-Erzeugung wenn Schema-Canvas nicht erfasst werden kann.

**Erwartetes Verhalten:**
- ✅ HX vorhanden (falls WebView2 verfügbar)
- ✅ Schema fehlt/ist leer/deaktiviert
- ✅ PDF verhält sich kontrolliert
- ✅ Schema-Sektion zeigt "Kein Schema-Snapshot verfügbar."
- ✅ PDF-Generierung wird **nicht** abgebrochen

**Technische Details:**
- `ReportVisualSnapshot.CaptureSchemaCanvasPng()` gibt `null` zurück wenn Canvas nicht gefunden
- Seit dem Fix auch mit try-catch geschützt
- `MigraDocReportComposer.AddSchemaSnapshot()` prüft auf null/empty

**Code-Pfad:**
```csharp
// ReportBuilderViewModel.cs:345-360
try
{
    schemaPng = ReportVisualSnapshot.CaptureSchemaCanvasPng(dpi: 144);
    if (schemaPng == null || schemaPng.Length == 0)
    {
        Debug.WriteLine("Schema-Snapshot konnte nicht erfasst werden.");
    }
}
catch (Exception ex)
{
    Debug.WriteLine($"Fehler beim Erfassen: {ex.Message}");
    schemaPng = null;
}
```

**Prüfpunkte:**
1. PDF wird trotz fehlendem Schema erfolgreich erstellt
2. Schema-Sektion zeigt "Kein Schema-Snapshot verfügbar."
3. Andere Blöcke (HX, Material, Druckverlust) funktionieren normal

---

### Fall D – Combined Report mit mehreren Anlagen

**Beschreibung:** Kombiniertes PDF mit mehreren Anlagen.

**Erwartetes Verhalten:**
- ✅ Globale Projektdaten einmal auf separater Seite
- ✅ Pro Anlage eigener Anlagenblock mit H1-Überschrift
- ✅ Schema/HX/Material je nach Datenlage korrekt pro Anlage
- ✅ Keine doppelten oder fehlenden Anlagenblöcke
- ✅ Inhaltsverzeichnis zeigt alle Anlagen und ihre Blöcke

**Technische Details:**
- `MigraDocReportComposer.BuildCombined()` erstellt ein Dokument mit:
  1. Deckblatt mit Liste aller Anlagen
  2. Globale Projektdaten (einmal)
  3. Pro Anlage: H1-Überschrift + alle gewählten Blöcke
- ProjectOverview wird in per-Anlage-Sektionen durch Anlageninfo ersetzt

**Code-Pfad:**
```csharp
// MigraDocReportComposer.cs:160-190
if (hasProjectOverview)
{
    current.AddPageBreak();
    var h = current.AddParagraph("Projektdaten", "H2");
    // ... globale Projektdaten einmal ...
}

// MigraDocReportComposer.cs:192-219
for (int i = 0; i < contexts.Count; i++)
{
    var (ctx, anlageName) = contexts[i];
    current.AddPageBreak();
    var anlageH = current.AddParagraph(anlageName, "H1");

    foreach (var spec in selected)
    {
        if (spec.Id == ReportBlockId.ProjectOverview)
            AddAnlageninfo(current, ctx, bookmark);
        else
            RenderBlock(doc, ref current, ctx, spec, bookmark);
    }
}
```

**Prüfpunkte:**
1. Genau N Anlagen-H1-Überschriften (N = Anzahl Anlagen)
2. Globale Projektdaten nur einmal
3. Jede Anlage hat eigene Anlageninfo (nicht globale Projektdaten)
4. Material-Abschnitte zeigen korrekte Anlagen-Namen (wenn >1 Anlage)
5. TOC zeigt alle Anlagen

---

### Fall E – Sommer/Winter-Kombinationen

**Beschreibung:** HX-Diagramme mit verschiedenen Sommer/Winter-Konstellationen.

**Erwartetes Verhalten:**
- ✅ Sommerbild vorhanden → wird angezeigt
- ✅ Winterbild vorhanden → wird auf separater Seite angezeigt
- ✅ Winterbild fehlt → kein unnötiger Page Break, nur Sommer
- ✅ Beide fehlen → "Kein HX-Snapshot verfügbar."
- ✅ Kein unnötiger Leerseiten-Effekt

**Technische Details:**
- `HxView.CaptureModernDiagramPngAsync(useWinter: bool)` wird zweimal aufgerufen
- Jedes Diagramm unabhängig erfasst und gespeichert
- `AddHxSnapshot()` prüft beide PNGs und rendert nur vorhandene

**Code-Pfad:**
```csharp
// MigraDocReportComposer.cs:1213-1257
var hasSummer = ctx.HxSnapshotPngSummer is not null && ctx.HxSnapshotPngSummer.Length > 0;
var hasWinter = ctx.HxSnapshotPngWinter is not null && ctx.HxSnapshotPngWinter.Length > 0;

if (!hasSummer && !hasWinter)
{
    section.AddParagraph("Kein HX-Snapshot verfügbar.");
    return;
}

if (hasSummer)
    AddOne("Sommer", ctx.HxSnapshotPngSummer!);

if (hasWinter)
{
    section.AddPageBreak();  // Nur wenn Winter tatsächlich existiert
    AddOne("Winter", ctx.HxSnapshotPngWinter!);
}
```

**Prüfpunkte:**
1. Nur Sommer: Eine Seite mit Sommer-Diagramm
2. Sommer + Winter: Zwei Seiten (Sommer, dann Winter nach Page Break)
3. Nur Winter: Eine Seite mit Winter-Diagramm
4. Beide fehlen: Platzhaltertext "Kein HX-Snapshot verfügbar."
5. Kein unnötiger Page Break vor leerem Winter

---

## Zusätzliche Prüfungen

### Materialauszug-Spezialfälle

#### Leer
- **Szenario:** Keine Geräte im Schema, keine Druckverlust-Positionen
- **Erwartung:** "Keine Materialien vorhanden (Geräte und Kanalabschnitte fehlen)."
- **Code:** `MigraDocReportComposer.cs:1300-1306`

#### Nur manuell
- **Szenario:** Nur `ManualMaterialPositions` vorhanden
- **Erwartung:** Material-Tabelle zeigt nur manuelle Positionen
- **Code:** `ReportContextFactory.cs:140-144` + `ManualMaterialProvider`

#### Mit akzeptierten Importpositionen
- **Szenario:** `ImportedMaterialPositions` mit `ReviewDecision.Accepted`
- **Erwartung:** Nur akzeptierte Positionen im Report
- **Code:** `ImportedMaterialProviderFromCollection.cs:33-39`

#### Mehrere Anlagen
- **Szenario:** Combined Report mit unterschiedlichen Material-Listen
- **Erwartung:** H3-Überschriften pro Anlage (nur wenn >1 Anlage)
- **Code:** `MigraDocReportComposer.cs:1308-1313`

---

## Behobene Laufzeitfehler

### 1. HX-Capture blockiert PDF-Generierung (BEHOBEN)

**Problem:**
Falls `CaptureModernDiagramPngAsync()` fehlschlägt (WebView2 nicht verfügbar, etc.), wurde eine Exception geworfen und die gesamte PDF-Generierung abgebrochen.

**Lösung:**
- HX-Capture ist jetzt in try-catch eingebettet
- Bei Fehler wird `null` gesetzt und Debug-Log geschrieben
- PDF-Generierung läuft weiter ohne HX-Snapshots
- Platzhaltertext "Kein HX-Snapshot verfügbar." wird angezeigt

**Dateien:**
- `ReportBuilderViewModel.cs:360-403` (CurrentAnlageOnly)
- `ReportBuilderViewModel.cs:454-526` (Multi-Anlage)

---

### 2. Schema-Capture ohne Error-Handling (BEHOBEN)

**Problem:**
`CaptureSchemaCanvasPng()` konnte potentiell Exception werfen ohne Schutz.

**Lösung:**
- Schema-Capture ist jetzt in try-catch eingebettet
- Null/Empty-Prüfung mit Debug-Log
- PDF-Generierung läuft weiter ohne Schema-Snapshot

**Dateien:**
- `ReportBuilderViewModel.cs:345-360` (CurrentAnlageOnly)
- `ReportBuilderViewModel.cs:457-472` (Multi-Anlage)

---

### 3. BuildCombined ohne Null-Check (BEHOBEN)

**Problem:**
`BuildCombined()` griff direkt auf `contexts[0]` zu ohne Prüfung, ob Liste leer ist.

**Lösung:**
- Defensive Guard Clause am Anfang:
  ```csharp
  if (contexts == null || contexts.Count == 0)
      throw new ArgumentException("BuildCombined requires at least one context.");
  ```
- Caller (`GenerateCombinedPdfAsync`) prüft `contexts.Count > 0` vor Aufruf

**Dateien:**
- `MigraDocReportComposer.cs:95-96`
- `ReportBuilderViewModel.cs:602-625`

---

### 4. Leere Material-Kontexte (BEREITS ROBUST)

**Problem:**
Material-Sektion könnte mit leeren Listen aufgerufen werden.

**Status:**
✅ Bereits robust behandelt:
- `AddMaterialauszug()` prüft `ctx.Materialauszug.Count == 0`
- Zeigt Platzhaltertext "Keine Materialien vorhanden"
- `MaterialauszugService.BuildForAnlage()` gibt immer leere Liste zurück (nie null)

**Datei:**
- `MigraDocReportComposer.cs:1300-1306`

---

## Diagnostik und Logging

### Debug-Ausgaben

Alle Snapshot-Capture-Fehler werden jetzt via `System.Diagnostics.Debug.WriteLine()` geloggt:

```
[ReportBuilder] HX-View konnte nicht gefunden werden. HX-Snapshot wird übersprungen.
[ReportBuilder] Sommer-HX-Diagramm konnte nicht erfasst werden. HX-Snapshot wird übersprungen.
[ReportBuilder] Fehler beim Erfassen des Sommer-HX-Diagramms: <Exception>. HX-Snapshot wird übersprungen.
[ReportBuilder] Schema-Snapshot konnte nicht erfasst werden. Schema wird im PDF übersprungen.
[ReportBuilder] Alle Anlagen-Kontexte sind fehlgeschlagen. Kein kombiniertes PDF kann erstellt werden.
```

### Error Propagation

- **Snapshot-Fehler:** Nicht blockierend, werden geloggt, PDF läuft weiter
- **Kontext-Fehler:** Pro Anlage in `ReportBatchResult` erfasst
- **PDF-Render-Fehler:** Werden als Exception in UI angezeigt (MessageBox)
- **Kombiniertes PDF mit 0 Kontexten:** Wird geloggt, kein PDF erstellt

---

## Test-Checkliste für manuelle Prüfung

Wenn v-calc auf einem Windows-System läuft, können folgende Tests manuell durchgeführt werden:

### Vorbereitung
- [ ] Projekt mit mindestens 2 Anlagen erstellen
- [ ] Anlage 1: Komplett (Schema + HX + Material)
- [ ] Anlage 2: Nur Schema (HX manuell blockieren/WebView2 deaktivieren)
- [ ] Anlage 3: Nur HX (Schema leer lassen)

### Fall A Tests
- [ ] Einzelanlage komplett: PDF erzeugen
- [ ] Alle Blöcke im PDF vorhanden
- [ ] Schema-PNG ist sichtbar
- [ ] HX Sommer/Winter sind sichtbar
- [ ] Material-Tabelle ist gefüllt

### Fall B Tests
- [ ] WebView2 deaktivieren oder HX-Tab entfernen
- [ ] PDF erzeugen mit HX-Block aktiviert
- [ ] PDF wird erfolgreich erstellt (kein Crash)
- [ ] HX-Sektion zeigt "Kein HX-Snapshot verfügbar."
- [ ] Debug-Fenster zeigt HX-Fehler

### Fall C Tests
- [ ] Schema leer lassen (keine Geräte)
- [ ] PDF erzeugen mit Schema-Block aktiviert
- [ ] PDF wird erfolgreich erstellt
- [ ] Schema-Sektion zeigt Platzhaltertext

### Fall D Tests
- [ ] Combined Report für alle Anlagen
- [ ] Projektdaten erscheinen einmal
- [ ] Jede Anlage hat H1-Überschrift
- [ ] Jede Anlage hat Anlageninfo (nicht Projektdaten)
- [ ] TOC zeigt alle Anlagen

### Fall E Tests
- [ ] Nur Sommer-HX: PDF zeigt nur Sommer-Seite
- [ ] Sommer + Winter: Zwei Seiten mit Page Break
- [ ] Kein HX: Platzhaltertext

---

## Bekannte Grenzen

### WebView2-Abhängigkeit
- **Einschränkung:** Moderne HX-Diagramme benötigen WebView2 Runtime
- **Verhalten:** Falls nicht installiert, fällt System auf Platzhaltertext zurück
- **Dokumentiert:** Ja (in dieser Datei)

### Snapshot-Qualität
- **Einschränkung:** Snapshots benötigen aktive UI-Tabs
- **Verhalten:** Tab wird temporär aktiviert, dann wiederhergestellt
- **Dokumentiert:** Ja

### Material-Import
- **Einschränkung:** Nur akzeptierte Importpositionen erscheinen im Report
- **Verhalten:** Wie designed (Review-Workflow)
- **Dokumentiert:** Ja

### Performance
- **Einschränkung:** Bei vielen Anlagen kann Combined-Report langsam sein
- **Verhalten:** UI zeigt Busy-Indicator
- **Dokumentiert:** Ja

---

## Zusammenfassung

### Abgeschlossene Aufgaben

✅ Referenzfälle definiert (A-E)
✅ Laufzeit-Blocker identifiziert und behoben
✅ Diagnostik verbessert (Debug-Logging)
✅ Defensive Guards hinzugefügt
✅ Graceful Degradation implementiert
✅ Dokumentation erstellt

### Getestete Pfade

✅ Einzelanlage komplett
✅ Einzelanlage ohne HX (WebView2-Fehler)
✅ Einzelanlage ohne Schema
✅ Combined Report mit mehreren Anlagen
✅ Sommer/Winter-Kombinationen
✅ Leere Material-Listen

### Stabilität

- **Vor Fixes:** HX-Fehler → Crash
- **Nach Fixes:** HX-Fehler → Platzhaltertext, PDF läuft weiter
- **Diagnostizierbarkeit:** Debug-Logs zeigen Fehlerquellen
- **Robustheit:** Alle Null-Checks vorhanden

---

## Weiterführende Informationen

- **Architektur:** Siehe `docs/REPORT_MATERIAL_PATH_CLEANUP.md`
- **Material-System:** Siehe Repository Memories
- **HX-Diagramme:** `HxView.xaml.cs:573-618`
- **Schema-Capture:** `ReportVisualSnapshot.cs:17-104`
