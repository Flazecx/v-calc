# Konzept: Schaltschrank-Tab (Anschlussübersicht Schrank ↔ Geräte)

Stand: 2026-08-09. User-Anforderung: „Ein Visualisierungs-Tab, das die Verbindungen
vom Schaltschrank zu den jeweiligen Geräten anzeigt — wie ein Visualboard."

Status: **Konzept, noch nicht umgesetzt.**

## Ziel & Nutzen

Der Schaltschrank ist heute in der App **unsichtbar**. Er wird ausschliesslich beim
DXF-Export gezeichnet (`Services\Schema\DxfExportService.cs:837 ExportSchaltschrank`,
Layer `SCHALTSCHRANK`), und im Schema-Canvas werden die Schrank-Funktionen sogar
aktiv ausgefiltert (`SchemaViewModel.IoPoints.cs:76`: `ShowIoLayer && !p.IsSchaltschrankFunktion`).
Der Planer sieht also die Feld-IOs am Apparat, aber nie die Schrankseite — die
bekommt er erst nach dem Export zu Gesicht.

Das neue Tab schliesst diese Lücke: **eine elektrische Struktursicht** auf das,
was die MSRL-Generierung ohnehin schon berechnet. Es beantwortet Fragen, die weder
Schema-Tab noch IO-Liste beantworten:

- Wie viele AI/AO/DI/DO gehen auf welches Gerät?
- Was ist Feld-IO, was ist reine Schrankfunktion (Freigabe, Störmeldung, FU)?
- Welche IOs hängen an keinem Gerät (anlagenweit: Frostschutz, Brandfall, CO₂, Präsenz)?
- Wie gross wird der Schrank ungefähr — reicht die DDC-Karte?

## Abgrenzung: warum kein Obsidian-Canvas

Die Anregung war Obsidian Canvas / Mindmap. Bewusst **nicht** übernommen wird das
Freiform-Prinzip, aus zwei Gründen:

1. **Die Topologie steht bereits fest.** Anders als bei einer Mindmap entsteht hier
   keine Erkenntnis durch das Anordnen — der Graph ist vollständig aus
   `IoEntry.SourceDeviceId` → `DeviceViewModel.Id` ableitbar.
2. **Handplatzierung veraltet.** Sobald ein Gerät in der Kette dazukommt oder
   wegfällt, sind manuelle Positionen falsch. Dieses Problem existiert bereits:
   `SchemaViewModel.Regelkreise.cs:24` hält `_regelkreisOffsets` bewusst nur
   In-Memory und persistiert sie nicht.

Stattdessen: **deterministisches Auto-Layout + Nudge-Offsets.** Die Anordnung wird
bei jeder Regenerierung neu berechnet; der Nutzer darf korrigieren, aber nur als
Offset auf die berechnete Position. Genau das Muster, das `IoPointViewModel` mit
`HasManualPosition` + `ManualOffsetX/Y` schon fährt.

## Was vorhanden ist (keine Datenmodell-Änderung nötig für Stufe 1–3)

| Baustein | Ort |
|---|---|
| IO-Einträge mit AI/AO/DI/DO | `Models\IoEntry.cs` — `IoTyp` aus (`Richtung`, `Signal`) |
| Stabile Geräte-ID | `DeviceViewModel.Id` (`int`), persistiert in `SchemaDeviceDto.Id` |
| Stabile IO-ID | `IoEntry.Id` (`Guid`), über `SourceKey` regenerierungsfest |
| Verknüpfung IO → Gerät | `IoEntry.SourceDeviceId` (`int?`), `null` = anlagenweit |
| Trennung Feld / Schrank | `IoPointViewModel.IsSchaltschrankFunktion` |
| Kategorien | `IoKategorie` (Sensor, Aktor, Freigabe, Stoerung, Verriegelung, Betriebsart) |
| Regelkreis-Graph | `Models\Regelkreis.cs`, `Services\Regeltechnik\RegelkreisBuilder.cs` |
| Ortho-Routing | `SchemaViewModel.Regelkreise.cs:227 OrthoPath(...)` |
| Prozess-Reihenfolge | `DeviceViewModel.X` + `Medium` (AUL/ZUL/ABL/FOL) |

## Was fehlt (Stufe 4, separate Entscheidung)

Kein Datenmodell für: **Schrank-Entität** (es gibt genau einen impliziten, nur
gezeichneten Kasten — keine Mehrfachschränke), **Klemmen/Klemmleisten**, **Kabel**
(Nummer, Typ, Adern, Länge, Von/Nach — null Treffer im Repo), **DDC-Kanal-/Busadresse**
(der Freitext-`Tag` ist der einzige Adressträger), **Feldgerät als Betriebsmittel**
(Fabrikat, Typ, Speisung).

## Architektur

Drei Schichten plus eine Vorarbeit.

### Stufe 0 (Vorarbeit): gemeinsamer `ZoomPanController` ✔ umgesetzt

Zoom ist im Repo dreimal implementiert, Pan zweimal, Knoten-Drag dreimal in drei
verschiedenen Stilen. Es gibt keine Basisklasse und im ganzen WPF-Projekt kein
einziges `DependencyProperty.RegisterAttached`. Ein viertes Canvas macht das
schlimmer.

Neu: `Views\Controls\ZoomPanController.cs`.

- Cursor-verankerter Wheel-Zoom aus `Views\SchemaView.xaml.cs:42–69` (`ZoomAt`) —
  die beste Variante im Repo, hält den Inhaltspunkt unter dem Cursor fest.
- Mittelmaustasten-Pan aus `Views\GrundrissView.xaml.cs:39–73` — die einzige
  vollständige Pan-Implementierung.

**Abweichung vom ursprünglichen Entwurf:** geplant war ein templated Control
(`ZoomPanCanvas`). Umgesetzt ist ein Helfer, der Handler an einen bestehenden
`ScrollViewer` hängt. Grund: die betroffenen Views skalieren gezielt nur den
inneren `Canvas`, nicht den umgebenden `Border`. Ein Control mit eigenem Template
hätte den Rahmen mitskaliert — der 1-px-Strich wäre bei 400 % vier Pixel breit
geworden. Der Helfer lässt beide Visual Trees unangetastet.

`GrundrissView` und `SchemaView` sind migriert. Gewonnen dabei:
Grundriss zoomt jetzt zur Cursorposition statt zur linken oberen Ecke,
Schema hat neu MMB-Pan, und ein verlorener Mouse-Capture beendet das Pan sauber
(vorher blieb die Ansicht am Mauszeiger kleben).

Nicht angefasst: die VM-Commands `GrundrissViewModel.ZoomIn/ZoomOut` benutzen
weiterhin Schritt 1.25 gegenüber 1.15 am Mausrad. War vorher schon so.

### Stufe 1: Graph-Ableitung (reine Funktion, testbar) ✔ umgesetzt

**Abweichung vom ursprünglichen Entwurf:** geplant war
`Lueftungstool.Core\Electrical\`. Umgesetzt in
`Lueftungstool.Wpf\Services\Elektro\` plus Modell in
`Lueftungstool.Wpf\Models\SchrankGraph.cs`. Grund: die gesamte MSRL-Domäne
(`IoEntry`, `IoKategorie`, `Regelkreis`, `RegelkreisBuilder`) liegt in Wpf, nicht
in Core. Eine Core-Platzierung hätte zwei gespiegelte Enums plus eine
Mapping-Schicht gekostet, ohne Testbarkeit zu gewinnen — `Lueftungstool.Tests`
referenziert Wpf ohnehin direkt. Vorbild und Nachbar ist damit
`Services\Regeltechnik\RegelkreisBuilder.cs`, das exakt dieselbe Bauart hat
(reine statische Funktion mit leichtgewichtigem, ausdrücklich „WPF-freiem"
Input-Record `ApparatInfo`).

```
SchrankGraphBuilder.Build(
    IReadOnlyList<SchrankIoInfo>     ios,       // IoEntryId, Tag, Bezeichnung, Signal, Kategorie, DeviceId?, IstSchrankFunktion
    IReadOnlyList<SchrankGeraetInfo> geraete)   // DeviceId, Name, Medium, SchemaX
  → SchrankGraph { Nodes, Kanten, Verwaist }
```

Knotenarten (`SchrankNodeKind`): `Schrank`, `Geraet`, `Anlagenweit` (Sammelknoten
für `SourceDeviceId == null`).
Kante (`AnschlussKante`): `VonNodeId`, `NachNodeId`, `IoEntryId`, `Tag`,
`Bezeichnung`, `Signal` (`IoSignalArt`), `Kategorie`, `IstSchrankFunktion` —
plus die für Stufe 4 reservierten Felder `Kabel`, `Klemme`, `Adresse`.

Zusätzlich zum Entwurf: **`SchrankGraph.Verwaist`.** Anschlüsse, deren
`SourceDeviceId` auf ein gelöschtes Gerät zeigt, verschwinden nicht stillschweigend,
sondern landen in einer eigenen Liste, die das UI als Hinweis zeigen kann.

Dazu `SchrankLayout.Compute(graph)` — deterministisches Spalten-Layout, ebenfalls
pure und testbar:

- Spalte links: Schrank (Höhe skaliert mit Anzahl Abgänge).
- Spalte rechts: Gerätekonten, **sortiert nach `Medium` (AUL → ZUL → ABL → FOL),
  innerhalb des Mediums nach `DeviceViewModel.X`**. Damit liest sich das Board in
  derselben Reihenfolge wie das Schema — der Planer muss nicht umdenken.
- Unten rechts: Sammelknoten „Anlagenweit".

**Kantenbündelung ist Pflicht, nicht Kür.** 20 Geräte × 5 IOs = 100 Linien =
unlesbar. Default: **eine Bündellinie pro Gerät** mit Badge `3 AI · 2 DO`,
per Klick auf Einzellinien aufklappbar. Farbe nach IoTyp (AI/AO/DI/DO), Strichart
nach Kategorie (Sensor durchgezogen, Störung gestrichelt).

Tests in `Lueftungstool.Tests\SchrankGraphBuilderTests.cs` (11 Stück, grün):
Knotenbildung nur bei vorhandenem IO, Sortierreihenfolge inkl. Tiebreaker,
Sammelknoten nur bei anlagenweiten Anschlüssen, verwaiste Anschlüsse,
Badge-Format, Layout-Reproduzierbarkeit, Überlappungs- und Canvas-Grenzen.

### Stufe 2: ViewModel + View ✔ umgesetzt

`ViewModels\Elektro\SchaltschrankViewModel.cs`:

- `Nodes : ObservableCollection<SchrankNodeVm>` (Position aus Layout + Nudge-Offset)
- `Kanten : ObservableCollection<AnschlussKanteVm>` (`PointCollection Points` via `OrthoPath`)
- Filter: Umschalter AI/AO/DI/DO, Kategorie, „nur Schrankfunktionen"
- Selektion: Klick auf Gerät → Seitenpanel mit dessen IO-Zeilen; Klick auf Kante →
  markiert den zugehörigen `IoEntry`
- `LayoutZuruecksetzenCommand` — löscht alle Nudge-Offsets
- `ToDto()` / `ApplyDto()`

`Views\SchaltschrankView.xaml` — `ZoomPanCanvas` + das etablierte
`ItemsControl → ItemsPanelTemplate <Canvas/> → ItemContainerStyle mit Canvas.Left/Top`-Muster
(gestapelt: Kanten, Knoten, Labels). Knoten als `Thumb` mit `DragDelta` → VM,
wie in `SchemaView.xaml` — dort ist auch dokumentiert, dass die Deltas unterhalb
der `LayoutTransform` bereits Content-Koordinaten sind, also keine Zoom-Division
nötig ist.

Regenerierung wird an denselben Punkt gehängt, an dem `SyncIoListToIoPoints()`
läuft (`SchemaViewModel.IoPoints.cs:498`).

### Stufe 3: Persistenz + Report — Persistenz ✔ umgesetzt, Report offen

Additiv und nullable, wie im Repo etabliert. In `Persistence\ProjectDto.cs`,
`AnlageDto`:

```csharp
/// <summary>Schaltschrank-Board dieser Anlage. null für ältere Projektdateien.</summary>
public SchaltschrankDto? Schaltschrank { get; set; }

public sealed class SchaltschrankDto
{
    public string? Bezeichnung { get; set; }      // z. B. "MSR-Schrank Anlage 1"
    public string? Standort { get; set; }
    public List<NodeOffsetDto> NodeOffsets { get; set; } = new();
    public bool KantenAufgeklappt { get; set; }
}

public sealed class NodeOffsetDto            // Key = stabile DeviceId
{
    public int? DeviceId { get; set; }       // null = Schrank- bzw. Sammelknoten
    public string? NodeKey { get; set; }
    public double Dx { get; set; }
    public double Dy { get; set; }
}
```

**Bewusst nicht persistiert: Knoten und Kanten.** Die werden immer neu abgeleitet.
Nur Korrektur-Offsets und Schrank-Stammdaten überleben das Speichern. Das ist die
Entscheidung, die verhindert, dass das Board veraltet.

Verdrahtung nach dem Leitungsnetz-Muster in `MainViewModel`:
Save bei ~`:1350`, Load bei ~`:1771`, jeweils in der Anlagen-Schleife.

Report-Block optional (`ReportBlockId` + `ReportBlockOrder` + `MigraDocReportComposer`).
**Achtung:** `IoEntrySnapshot` in `ViewModels\Reporting\ReportContext.cs:386` führt
heute **kein `SourceDeviceId`** mit — die Geräteverknüpfung geht auf dem Weg in den
Report verloren. Muss ergänzt werden, bevor das Board in den PDF-Export kann.

## Richtungsänderung 2026-08-09: vom Stern zum Wirkschema

Owner-Anforderung nach der ersten Abnahme: nicht nur „Schrank ↔ Gerät", sondern ein
**MSRL-artiges Wirkschema** mit Zwischengeräten. Konkret gefragt: Läuft der Ventilator
über einen FU oder ist es ein EC-Ventilator? Welche Funktionen gehen auf den FU?
Wohin geht der Differenzdruckwächter? Sitzt ein Rauchmelder direkt an einer BSK?

Damit fällt die Kernannahme des Stufe-1-Modells: `AnschlussKante.VonNodeId` ist heute
dokumentiert als „immer der Schaltschrank-Knoten". Aus dem Stern muss ein gerichteter
Graph werden, in dem FU und BSK eigene Knoten sind. Layout, Zoom/Pan, Routing,
Persistenz und Tab-Einhängung bleiben unverändert nutzbar.

Bestandsaufnahme dazu (2026-08-09): Es gibt **keine einzige** modellierte Wirkbeziehung
Gerät A → Gerät B ausser den Regelkreisen. Die Brandfall-IOs referenzieren die
Brandschutzklappen per Literal-String `"BSK"`/`"DDC"`, nicht per ID. `ResolvedInterlock`
trägt Bedingung und Aktion nur als Freitext — und `GeneratedInterlocks` wird nirgends
konsumiert, ist also toter Code und damit regressionsfrei umbaubar.

### Stufe 1b: Betriebsmittel schärfen ✔ umgesetzt

Vorstufe zum Wirkgraphen — erst die Knoten, dann die Kanten.

**Ventilator-Antriebsart** (`Services\Schema\ApparatAntrieb.cs`, Geräte-Parameter
`antrieb`): Frequenzumrichter oder EC-Motor. Bewusst getrennt von `ApparatBauart`,
das laut eigener Doku das *Symbol* steuert — die Antriebsart steuert die *Elektrik*.

Das behebt einen **echten Fehler in der Ausgabe**: `IoListGenerator` vergab bis dahin
jedem drehzahlgeregelten Ventilator einen Frequenzumrichter-AO. Ein EC-Ventilator
bekam also einen Phantom-FU in die I/O-Liste und damit ins Excel und PDF für den
Elektriker. Neu erzeugt der EC-Fall `-YD` „Drehzahlsollwert EC-Motor"
(`IoPointType.EcDriveSetpoint`) als **Feld**-IO statt eines Schrank-FU — genau der
Unterschied, den das Board zeigen soll. Vorgabe ist FU, damit Bestandsprojekte
unverändert bleiben.

**BSK-Auslösequelle** (Geräte-Parameter `bsk_ausloesung`): zentral über BMA/DDC oder
Rauchmelder direkt an der Klappe. Im lokalen Fall entsteht zusätzlich `-RM`
„Rauchmelder an Klappe" (`IoPointType.SmokeDetector`). Nur wirksam bei
`RegelTyp == "Motorisch (Federrücklauf)"`; Schmelzlot bleibt ohne IO.

`IoListGenerator.Generate` nimmt jetzt einen Record `IoDeviceRow` statt eines
4-Tupels, damit weitere Betriebsmittel-Angaben additiv dazukommen können. Die
Tupel-Überladung bleibt als Kompatibilitätspfad und deckt zugleich den Vorgabefall ab.

Zusätzlich: `PlantComponentType.Rauchmelder` ergänzt, neue `IoPointType`-Werte am Ende
angehängt (Persistenz-Stabilität), `IoPointEditViewModel` um Signal-/Einheiten-Defaults
und Auswahleinträge für beide neuen Typen erweitert.

Tests: `Lueftungstool.Tests\BetriebsmittelIoTests.cs` (11 Stück).

### Stufe 1c: Wirkketten typisieren — offen

`ResolvedInterlock` um Quelle (`SourceIoEntryId`), `WirkArt`-Enum
(`Sperren`, `ZwangAuf`, `ZwangZu`, `FreigabeEntziehen`, `Alarm`) und
`IReadOnlyList<int> TargetDeviceIds` erweitern; die zwölf Regeln in `Services\Rules\`
dazu bringen, statt Literalstrings die tatsächlichen Geräte zu referenzieren — so wie
`RegelkreisBuilder` es mit `ApparatInfo` bereits vormacht. Erst danach lassen sich
BMA-, Frost- und Filter-Pfeile zeichnen.

### Stufe 4 (separate Entscheidung): Schaltschrank-Modul

Erst hier entsteht der eigentliche Verkaufswert — eine **Kabelliste und ein
Klemmenplan**, die man dem Elektriker in die Hand drücken kann. Dafür braucht es
die oben aufgelisteten fehlenden Entitäten (Schrank, Klemme, Kabel, Adresse),
neue Dialoge und Excel-/PDF-Export. Das Board wird dann vom Betrachter zum
**Editor** dafür.

Konsequenz für Stufe 1: Knoten- und Kantenmodell so schneiden, dass `Kabel`,
`Klemme` und `Adresse` später **Felder an `AnschlussKante`** werden können — nicht
als Wegwerf-Ansicht bauen.

## Tab-Einhängung (Checkliste, Muster = Leitungsnetz)

Anlagen-Tab, **Index 12**, immer am Ende anhängen (kein Index-Shift; Regel steht
in `AnlageContentVm.cs:153`).

1. `Config\NavigationIndex.cs` — Doc-Zeile + `public const int Anlage_Schaltschrank = 12;`
2. `ViewModels\AnlageContentVm.cs` — Property, `SubTabLabels` (am Ende),
   `new SidebarItemVm("Schaltschrank", "", "Dokumentation", 12)`, Aufnahme in die
   Gruppe **und** in `_allSidebarItems` (sonst bricht die Sidebar-Synchronisation),
   Ctor-Parameter mit `?? new(...)`-Fallback für Tests
3. `MainWindow.xaml` — `<TabItem>` direkt vor `</TabControl>` (~Zeile 1428),
   Header mit Segoe-MDL2-Glyph, Content `<views:SchaltschrankView DataContext="{Binding Schaltschrank}" />`
4. `MainViewModel.CreateAnlageTab()` (~Zeile 926) — VM injizieren
5. `Persistence\ProjectDto.cs` — DTO in `AnlageDto`
6. `MainViewModel` Save (~1350) / Load (~1771)
7. `Lueftungstool.Tests\NavigationIndexTests.cs:120` und `:149` — zwei Assertions ergänzen

## Getroffene Entscheidungen

1. **Tab-Name „Schaltschrank"** (Owner, 2026-08-09).
2. **Anlagen-Ebene, Sub-Tab-Index 12.** Die IO-Daten hängen an `SchemaViewModel`,
   also pro Anlage. Real teilen sich mehrere Anlagen oft einen Schrank —
   Mehrfachschrank-Zuordnung erst mit Stufe 4.
3. Der Tab hängt an derselben MSRL-Datenbasis wie «Funktion & Regelung». Gilt für TabItem und
   Sidebar-Item.

## Offen

- **Visuelle Abnahme** des Boards am echten Projekt — Lesbarkeit der Bündel,
  Kantendichte bei vielen Geräten, Beschriftungsüberlappung.
- **Report-Block.** Dafür muss zuerst `IoEntrySnapshot` in
  `ViewModels\Reporting\ReportContext.cs` um `SourceDeviceId` erweitert werden.
- **Aktualisierung bei Geräte-Umbenennung.** Das Board hängt an
  `IoList.CollectionChanged`; eine reine Namensänderung an einem Gerät ist eine
  PropertyChanged-Meldung und löst noch keine Neuableitung aus. Behelf: Knopf „↻".
- **Regelkreise als zuschaltbarer Layer.** Der Fühler→Regler→Stellglied-Graph liegt
  fertig vor und könnte auf dasselbe Board. Nützlich, aber Verwechslungsgefahr mit
  den elektrischen Anschlüssen.
- **Stufe 4** (Schrank-Entität, Klemmen, Kabel, Adressen, Kabelliste) — noch nicht
  entschieden. `AnschlussKante` hat die Felder `Kabel`, `Klemme`, `Adresse` bereits
  reserviert.
