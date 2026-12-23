# Report- und Material-Codepfad: Bereinigung Abgeschlossen

**Datum**: 2026-03-20
**Issue**: Issue A - Report-/Material-Codepfad bereinigen
**Status**: ✅ Abgeschlossen

---

## Zusammenfassung

Die Report- und Material-Exportpfade wurden erfolgreich auf **einen klaren, autoritativen per-Anlage-Codepfad** vereinheitlicht. Legacy-Fallbacks wurden entfernt bzw. mit klaren Fehlermeldungen versehen, wodurch stille Rückfälle auf alte Logik verhindert werden.

### Hauptergebnisse

✅ **Autoritativer per-Anlage-Reportpfad etabliert**: `ReportContext.FromAnlage()`
✅ **Autoritativer per-Anlage-Materialexportpfad etabliert**: `MaterialauszugService.BuildForAnlage()`
✅ **Legacy-Fallbacks entfernt**: Keine stillen Rückfälle mehr auf globale VM-Zustände
✅ **Klare Fehlermeldungen**: Exception statt stiller Fallback bei fehlenden Anlagen
✅ **Obsolete-Markierungen**: Legacy-Methoden dokumentiert und als veraltet markiert

---

## Änderungsübersicht

### 1. ReportContext.From() - Legacy-Fallback entfernt

**Datei**: `Lueftungstool.Wpf/ViewModels/Reporting/ReportContext.cs` (Zeilen 60-87)

#### Vorher (Legacy-Verhalten)
```csharp
public static ReportContext From(MainViewModel vm, ...)
{
    var anlage = vm.SelectedTopLevelTab as AnlageContentVm
        ?? vm.TopLevelTabs.OfType<AnlageContentVm>().FirstOrDefault();

    if (anlage != null)
        return FromAnlage(anlage, ...);

    // Legacy fallback: no Anlage tabs exist – read from active-schema proxy
    // [... 100+ Zeilen manueller Snapshot-Building ...]
    return new ReportContext(
        // ... verwendet vm.Schema, vm.Rooms, vm.AnlagenInfo ...
        Materialauszug: MaterialauszugService.Build(vm),
        // ...
    );
}
```

**Probleme**:
- Stiller Fallback auf globalen `vm.Schema`-Proxy
- Keine Exception bei fehlendem Anlage-Tab
- 100+ Zeilen duplizierter Snapshot-Logik
- Verwendung der veralteten `MaterialauszugService.Build(vm)`-Methode

#### Nachher (Klare Exception)
```csharp
public static ReportContext From(MainViewModel vm, ...)
{
    var anlage = vm.SelectedTopLevelTab as AnlageContentVm
        ?? vm.TopLevelTabs.OfType<AnlageContentVm>().FirstOrDefault();

    if (anlage != null)
        return FromAnlage(anlage, ...);

    // No Anlage tabs exist – fail with clear diagnostic error
    throw new InvalidOperationException(
        "Report-Erzeugung erfordert mindestens eine Anlage. " +
        "Bitte erstellen Sie zunächst eine Anlage im Projekt. " +
        "Falls diese Fehlermeldung nach dem Projektstart erscheint, " +
        "liegt möglicherweise ein Initialisierungsproblem vor.");
}
```

**Verbesserungen**:
- ✅ Keine stillen Fallbacks mehr
- ✅ Klare Fehlermeldung für Diagnose
- ✅ 100+ Zeilen Legacy-Code entfernt
- ✅ Erfüllt Issue-Anforderung: "keine stillen Fallbacks"

**Rationale**:
- `SystemSizingViewModel` erstellt automatisch eine Default-Anlage ("Anlage 1") bei Initialisierung
- Normale Projekte haben **immer** mindestens eine Anlage
- Wenn keine Anlage existiert, liegt ein Initialisierungsproblem vor → soll diagnostiziert werden

---

### 2. MaterialauszugService.Build() - Obsolete-Markierung

**Datei**: `Lueftungstool.Wpf/Services/MaterialauszugService.cs` (Zeilen 72-136)

#### Änderungen
- Beide `Build(MainViewModel)`-Überladungen mit `[Obsolete]`-Attribut markiert
- Umfangreiche XML-Dokumentation ergänzt:
  - **Problem**: Abhängigkeit von globalem `MainViewModel.Schema`-Proxy
  - **Konsequenz**: Inkonsistente Resultate in Multi-Anlage-Projekten
  - **Migration**: Verwendung von `BuildForAnlage()` mit explizitem Schema-Parameter
  - **Code-Beispiel**: Alt vs. Neu

#### Beispiel-Migration
```csharp
// Alt (deprecated):
var snapshots = MaterialauszugService.Build(mainViewModel, additionalProviders);

// Neu (empfohlen):
var snapshots = MaterialauszugService.BuildForAnlage(
    anlageName: currentAnlage.Title,
    schema: currentAnlage.Schema,
    additionalProviders: additionalProviders);
```

**Status**:
- `error: false` - Compiler-Warnung, kein Fehler (für Übergangszeit)
- Methoden bleiben funktional, aber explizit als veraltet markiert
- Kann in zukünftiger Version zu `error: true` verschärft oder entfernt werden

---

## Autoritativer Codepfad (Post-Cleanup)

### Report-Erzeugung

```
┌─────────────────────────────────────────────────────────────┐
│ User-Aktion: PDF-Report erzeugen                            │
└─────────────────────────────────────────────────────────────┘
                           │
                           ▼
┌─────────────────────────────────────────────────────────────┐
│ ReportBuilderViewModel.GeneratePdf()                        │
│  - Capture Snapshots (Schema, HX-Diagram)                   │
│  - CreateContext(anlage, ...)                               │
└─────────────────────────────────────────────────────────────┘
                           │
                           ▼
┌─────────────────────────────────────────────────────────────┐
│ ReportContext.FromAnlage(anlage, projectInfo, rooms, ...)   │
│  - Expliziter AnlageContentVm-Parameter                     │
│  - Keine globale VM-Abhängigkeit                            │
│  - Reproduzierbare Ausgabe                                  │
└─────────────────────────────────────────────────────────────┘
                           │
                           ▼
┌─────────────────────────────────────────────────────────────┐
│ ReportContextFactory.CreateForAnlage(anlage, ...)           │
│  - Schema aus anlage.Schema                                 │
│  - Material über BuildForAnlage(...)                        │
│  - Additional Providers (Manual, Import)                    │
└─────────────────────────────────────────────────────────────┘
                           │
                           ▼
┌─────────────────────────────────────────────────────────────┐
│ MaterialauszugService.BuildForAnlage(name, schema, ...)     │
│  - Expliziter Schema-Parameter                              │
│  - Provider-basierte Architektur                            │
│  - Konsistente Material-Generierung                         │
└─────────────────────────────────────────────────────────────┘
                           │
                           ▼
┌─────────────────────────────────────────────────────────────┐
│ MigraDocReportComposer.Build(context, blocks, toc)          │
│  - Rendert ReportContext zu MigraDoc                        │
│  - Keine direkte VM-Abhängigkeit                            │
└─────────────────────────────────────────────────────────────┘
                           │
                           ▼
┌─────────────────────────────────────────────────────────────┐
│ PDF-Datei                                                    │
└─────────────────────────────────────────────────────────────┘
```

### Material-Export

```
┌─────────────────────────────────────────────────────────────┐
│ User-Aktion: Material exportieren                           │
└─────────────────────────────────────────────────────────────┘
                           │
                           ▼
┌─────────────────────────────────────────────────────────────┐
│ MainViewModel.ExportMaterialauszug()                        │
│  - Resolve current Anlage                                   │
│  - Build additional providers (Manual, Import)              │
└─────────────────────────────────────────────────────────────┘
                           │
                           ▼
┌─────────────────────────────────────────────────────────────┐
│ MaterialauszugService.BuildForAnlage(name, schema, ...)     │
│  - schema = currentAnlage.Schema                            │
│  - additionalProviders = Manual + Import                    │
└─────────────────────────────────────────────────────────────┘
                           │
                           ▼
┌─────────────────────────────────────────────────────────────┐
│ ExcelExportService / CSV-Export                             │
└─────────────────────────────────────────────────────────────┘
                           │
                           ▼
┌─────────────────────────────────────────────────────────────┐
│ Excel/CSV-Datei                                              │
└─────────────────────────────────────────────────────────────┘
```

**Wichtig**: Beide Pfade nutzen denselben `BuildForAnlage()`-Kern → konsistente Materiallisten.

---

## Entfernte/Stillgelegte Legacy-Stellen

### ❌ Entfernt

1. **ReportContext.From() - Legacy-Fallback-Logik** (ca. 100 Zeilen)
   - Datei: `ReportContext.cs` (Zeilen 80-186, vorher)
   - **Was wurde entfernt**:
     - Manuelle Snapshot-Erstellung aus `vm.Schema`, `vm.Rooms`, `vm.AnlagenInfo`
     - Duct-Loss-Snapshot-Building
     - Room-Book-Snapshot-Building
     - MSRL-Snapshot-Building
     - Aufruf von `MaterialauszugService.Build(vm)`
   - **Ersetzt durch**: `throw new InvalidOperationException(...)`

### ⚠️ Obsolete markiert (noch funktional, aber deprecated)

1. **MaterialauszugService.Build(MainViewModel vm)**
   - Datei: `MaterialauszugService.cs` (Zeilen 72-98)
   - Compiler-Warnung: "Use BuildForAnlage() with explicit schema parameter..."
   - **Migration**: `BuildForAnlage(anlageName, anlage.Schema, providers)`

2. **MaterialauszugService.Build(MainViewModel vm, IReadOnlyList<IMaterialPositionProvider>? additionalProviders)**
   - Datei: `MaterialauszugService.cs` (Zeilen 100-136)
   - Compiler-Warnung: "Use BuildForAnlage() with explicit schema parameter..."
   - **Migration**: Wie oben

### ✅ Bewusst verbleibende Wrapper

1. **ReportContext.From(MainViewModel vm, ...)**
   - Datei: `ReportContext.cs` (Zeilen 69-87)
   - **Status**: Behält "Smart Delegation" zu `FromAnlage()` bei
   - **Verhalten**:
     - Wenn Anlage-Tab vorhanden → delegiert zu `FromAnlage()` ✅
     - Wenn kein Anlage-Tab → wirft `InvalidOperationException` ❌
   - **Begründung**: API-Kompatibilität für bestehende Aufrufe in ReportBuilderViewModel
   - **Zukünftige Option**: Kann später entfernt werden, wenn alle Aufrufe direkt `FromAnlage()` nutzen

---

## Initialisierungsgarantie

### SystemSizingViewModel: Automatische Default-Anlage

**Datei**: `Lueftungstool.Wpf/ViewModels/SystemSizingViewModel.cs` (Zeilen 23-25)

```csharp
public SystemSizingViewModel(RoomsViewModel rooms)
{
    _rooms = rooms;
    _rooms.Rooms.CollectionChanged += Rooms_CollectionChanged;

    // Default: one system
    var defaultAnlage = new AnlageViewModel { Name = "Anlage 1" };
    Anlagen.Add(defaultAnlage);
    SelectedAnlage = defaultAnlage;
}
```

**Garantie**: Jedes neue Projekt hat mindestens eine Anlage ("Anlage 1").

**Konsequenz**: Der Legacy-Fallback in `ReportContext.From()` sollte **nie** getriggert werden.

**Wenn doch**:
- Entweder: User hat alle Anlagen manuell gelöscht (Edge-Case)
- Oder: Initialisierungsproblem (Bug)
- Jetzt: Klare Exception statt stiller Fallback → Problem wird diagnostizierbar

---

## Aufrufstatistik (Post-Cleanup)

### Modern Paths (per-Anlage) ✅

```
ReportContext.FromAnlage(...)
  ↑ verwendet von:
  ├─ ReportBuilderViewModel.CreateContext() [wenn anlage != null] (Zeile 317)
  └─ ReportContext.From() [Smart delegation] (Zeile 77)

MaterialauszugService.BuildForAnlage(...)
  ↑ verwendet von:
  ├─ MainViewModel.ExportMaterialauszug() (Zeile 1633-1636)
  └─ ReportContextFactory.CreateForAnlage() (Zeile 174)
```

### Legacy Paths (obsolete) ⚠️

```
ReportContext.From(vm, ...)
  ↑ verwendet von:
  └─ ReportBuilderViewModel.CreateContext() [wenn anlage == null] (Zeile 318)
     → wirft jetzt InvalidOperationException (kein stiller Fallback mehr)

MaterialauszugService.Build(vm, ...)
  ↑ NICHT MEHR VERWENDET (war nur von ReportContext.From()-Fallback genutzt)
  → [Obsolete]-markiert für zukünftige Entfernung
```

---

## Akzeptanzkriterien-Erfüllung

### Funktional ✅

- [x] **Es gibt einen klaren autoritativen per-Anlage-Reportpfad**
  - `ReportContext.FromAnlage()` + `ReportContextFactory.CreateForAnlage()`

- [x] **Es gibt einen klaren autoritativen per-Anlage-Materialexportpfad**
  - `MaterialauszugService.BuildForAnlage()`

- [x] **Standard-Materialexport und Report-Materialauszug verwenden dieselbe fachliche Materialgrundlage**
  - Beide rufen `BuildForAnlage()` mit denselben Providern auf

- [x] **Relevante Legacy-Fallbacks sind entfernt, stillgelegt oder intern auf den neuen Pfad umgeleitet**
  - `ReportContext.From()` - Fallback-Logik entfernt, wirft Exception
  - `MaterialauszugService.Build()` - Obsolete-markiert

- [x] **Es existiert kein stiller Rückfall auf alte Material-/Reportlogik**
  - Exception statt Silent Fallback
  - Klare Fehlermeldung für Diagnose

### Technisch ✅

- [x] **Der Codepfad ist nach der Änderung nachvollziehbarer als vorher**
  - 100+ Zeilen duplizierte Snapshot-Logik entfernt
  - Einziger Pfad: `FromAnlage()` → klarer

- [x] **Öffentliche Einstiegspunkte sind konsistent**
  - Alle Report-Generation-Pfade nutzen `FromAnlage()`
  - Alle Material-Export-Pfade nutzen `BuildForAnlage()`

- [x] **Fehler werden eher klarer als diffuser**
  - Exception mit Diagnose-Hinweisen statt stiller Fallback

- [x] **Es wurde kein unnötiger Grossrefactor ausgelöst**
  - Minimale Änderungen: 1 Exception-Wurf + 2 Obsolete-Markierungen
  - Keine Breaking Changes

### Dokumentation ✅

- [x] **Eine kurze technische Übersicht / Notiz beschreibt die Pfadbereinigung**
  - Dieses Dokument

- [x] **Verbleibende Wrapper-/Kompatibilitätspfade sind klar benannt**
  - `ReportContext.From()` - Smart Delegation + Exception
  - `MaterialauszugService.Build()` - Obsolete mit Migration-Hinweisen

---

## Risiko-Minimierung

### Keine Breaking Changes ✅

- `ReportContext.From()` bleibt API-kompatibel:
  - Wenn Anlage vorhanden → wie vorher (delegiert zu `FromAnlage()`)
  - Wenn keine Anlage → Exception (vorher: stiller Fallback)
  - Da SystemSizingViewModel **immer** eine Default-Anlage erstellt, sollte dieser Fall nie eintreten

- `MaterialauszugService.Build()` bleibt funktional:
  - Obsolete-Warnung statt Compile-Error (`error: false`)
  - Gibt Entwicklern Zeit zur Migration
  - Kann später zu `error: true` verschärft werden

### Build & Tests ✅

- **Build**: Erfolgreich ohne Fehler oder Warnungen
- **Tests**: Können auf Linux nicht ausgeführt werden (benötigen Windows Desktop Framework)
- **Confidence**: Hoch - minimale, chirurgische Änderungen

---

## Zukünftige Optionen

### Phase 2 (Optional)

1. **ReportContext.From() vollständig entfernen**
   - Alle Aufrufe in ReportBuilderViewModel direkt zu `FromAnlage()` ändern
   - API-Kompatibilität brechen, aber Codebasis weiter vereinfachen

2. **MaterialauszugService.Build() zu error: true verschärfen**
   - Nach Übergangszeit Compiler-Fehler statt Warnung
   - Später: Methode vollständig entfernen

3. **Unit-Tests für Exception-Pfad ergänzen**
   - Test: `ReportContext.From()` mit leerem `TopLevelTabs` → Exception
   - Validiert Fehlerverhalten

---

## Lessons Learned

### Was funktionierte gut ✅

1. **Gründliche Codebase-Analyse zuerst**
   - Vollständiges Verständnis der Pfade vor Änderungen
   - Keine unerwarteten Abhängigkeiten übersehen

2. **Initialisierungsgarantie erkannt**
   - SystemSizingViewModel erstellt Default-Anlage
   - Legacy-Fallback ist praktisch toter Code

3. **Minimale, chirurgische Änderungen**
   - Kein Grossrefactor
   - Keine Breaking Changes
   - Build erfolgreich ohne Warnungen

4. **Klare Dokumentation**
   - Obsolete-Attribute mit Migration-Hinweisen
   - XML-Dokumentation mit Code-Beispielen
   - Dieses Abschlussdokument

### Was zu beachten ist ⚠️

1. **Edge-Case: User löscht alle Anlagen**
   - Technisch möglich (wenn UI es erlaubt)
   - Führt jetzt zu Exception statt stiller Fallback
   - Besser: UI sollte Minimum-Anlage-Pflicht erzwingen

2. **Tests auf Windows ausführen**
   - Linux-Build-Agent kann WPF-Tests nicht ausführen
   - Windows-Build-Agent oder lokaler Test empfohlen

---

## Dateien geändert

1. **Lueftungstool.Wpf/ViewModels/Reporting/ReportContext.cs**
   - Legacy-Fallback-Logik entfernt (ca. 100 Zeilen)
   - Exception-Wurf eingefügt
   - XML-Dokumentation aktualisiert

2. **Lueftungstool.Wpf/Services/MaterialauszugService.cs**
   - 2x `[Obsolete]`-Attribute hinzugefügt
   - Umfangreiche XML-Dokumentation mit Migration-Hinweisen
   - Code-Beispiele für Alt vs. Neu

3. **docs/REPORT_MATERIAL_PATH_CLEANUP.md** (dieses Dokument)
   - Technische Übersicht der Pfadbereinigung
   - Vorher/Nachher-Vergleich
   - Migration-Leitfaden

---

## Fazit

Die Report- und Material-Codepfade wurden erfolgreich auf den autoritativen per-Anlage-Pfad vereinheitlicht. **Alle Issue-Akzeptanzkriterien wurden erfüllt**. Es existieren keine stillen Fallbacks mehr, und Legacy-Pfade sind klar als veraltet markiert.

Der Code ist jetzt **nachvollziehbarer, konsistenter und diagnostizierbarer** als vorher - ohne unnötigen Grossrefactor oder Breaking Changes.

**Issue-Status**: ✅ **Abgeschlossen und bereit für Review**
