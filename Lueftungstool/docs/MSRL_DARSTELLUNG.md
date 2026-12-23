# MSRL-Darstellungstaktik (Schema-Tab)

> **Zweck dieser Doku:** Nachschlagewerk für die **komplette** Darstellung der MSRL
> (Mess-, Steuer-, Regel- und Leittechnik) im Schema — sowohl auf dem **WPF-Canvas**
> (Bildschirm) als auch im **DXF-Export**. Sie erklärt das *Warum* hinter jeder Regel und
> verweist auf die genaue Codestelle. Wer das Verhalten ändern will, findet hier den Einstieg.

Stand: Juni 2026. Primärsprache des Codes/UI: Deutsch.

---

## 0. Begriffe & Leitidee

| Begriff | Bedeutung |
|---|---|
| **MSRL** | Mess-, Steuer-, Regel-, Leittechnik — Fühler, Wächter, Antriebe, Regler, Schaltschrank-Funktionen |
| **IO-Punkt** (`IoPointViewModel`) | Ein einzelnes Symbol auf dem Schema (Fühler `T`, Antrieb `K`, Δp-Wächter `Δp`, …) |
| **Apparat / Gerät** (`DeviceViewModel`) | Ventilator, Filter, Erhitzer, Kühler, … in der Apparatekette |
| **Spur / Kanallinie** | Die waagrechte Medienlinie (AUL/FOL links, ZUL/ABL rechts), auf der Fühler sitzen |
| **Gehäuse / Housing** (`Geraet*`) | Das graue Luftaufbereitungsgerät-Rechteck, das „innen" von „aussen" trennt |
| **Regelkreis** | Sensor → Regler-Knoten → Stellglied(er), als Overlay mit orthogonalen Signallinien |
| **Schaltschrank / DDC** | Allgemeine Funktionen (Freigabe, Störung, …), die NICHT ans Gerät, sondern in den Schrank gehören |

**Leitidee der Darstellung:** Das Schema folgt der Konvention eines Anlagen-/Regelschemas
(waagrechte Grundlinie, senkrechte Anschlüsse). Drei Dinge bestimmen alles:

1. **Wo** sitzt ein MSRL-Element? → abhängig von seiner **Kategorie** (Feld-Fühler / Geräte-Wächter /
   Aktor / Schaltschrank-Funktion), nicht vom Zufall.
2. **Woran** dockt eine Linie an? → immer am **Kopf** des Symbols (Fühlerkreis, Motor-Viereck,
   Wächter-Kasten), an der **Aussenkante**, mit kurzem Versatz — nie am unteren Stiel.
3. **Wie** läuft eine Linie? → **orthogonal** (Manhattan) und **um Apparate herum**, nie quer durch sie.

Bildschirm und DXF teilen sich dieselbe Logik (gleiche Anker, gleiche Geometrie-Quelle), damit
die gedruckte Zeichnung exakt dem Bildschirm entspricht.

---

## 1. Die drei Ebenen (Layer)

Gesteuert über `SchemaDisplayMode` (`SchemaViewModel.IoPoints.cs`):

| Modus | Schema-Layer | IO-Layer | Regelkreis-Overlay |
|---|---|---|---|
| `SchemaOnly` | ✔ | – | – |
| `IoOnly` | – | ✔ | (optional) |
| `SchemaAndIo` | ✔ | ✔ | über `ShowRegelkreise` |

- **Schema-Layer** = Apparatekette, WRG-Block, Gehäuse-Rechteck, Spuren.
- **IO-Layer** = die IO-Punkte (`IoPointsCanvasView`). **Filter:** allgemeine Schaltschrank-Funktionen
  werden hier **ausgeblendet** (`!p.IsSchaltschrankFunktion`) — sie erscheinen nur in der IO-Liste und
  im DXF-Schaltschrankkasten.
- **Regelkreis-Overlay** (`ShowRegelkreise`) = Regler-Knoten + Signallinien Sensor→Regler→Aktor.

---

## 2. Koordinatensystem

- **1 px = 1 mm**, einheitenlos (freie Zeichnungseinheit).
- Das logische Schema lebt im Band **`[0 … SchemaBandHeight]`** (Höhe **200**), Breite **`SchemaBandWidth` = 1300**.
- Spuren liegen bei `y ≈ 50 / 100 / 150` (Medien-`YLine`).
- **Polster für Regler/Bügel** (`SchemaViewModel.Regelkreise.cs`):
  - `SchemaTopPad = 130` — Freiraum **oben** (für gespreizte Δp-Bügel + Regler).
  - `SchemaBottomPad = 70` — Freiraum **unten** (für Regler, Schaltschrank).
  - Die View schiebt den gesamten Schema-Inhalt um `SchemaContentTop = SchemaTopPad` nach unten;
    **logische Koordinaten bleiben unverändert** (gespeicherte Gerätepositionen kippen nicht).
    Nur Regler/Bügel dürfen ins Polster (negatives `y` bzw. `> Band`).
  - `SchemaContentHeight = SchemaTopPad + SchemaBandHeight + SchemaBottomPad` (= 400) → Canvas-Höhe.
- **Y-Spiegelung im DXF:** CAD rechnet Y nach oben, der Canvas nach unten. Der DXF-Export spiegelt
  jede Y-Koordinate über `FlipY(y)` (`DxfExportService`). Auf dem Bildschirm zeichnet WPF direkt
  in Canvas-Koordinaten (Y nach unten).

---

## 3. Symbol-Datenmodell (`HvacSymbolData`)

Jedes Symbol (Apparat **und** IO-Glyph) ist eine `HvacSymbolData` mit normierter Geometrie in einer
**ViewBox** (`ViewBoxWidth × ViewBoxHeight`). Die wichtigsten Felder
(`Services/Schema/HvacSymbolData.cs`):

| Feld | Rolle |
|---|---|
| `Lines / Arcs / Polylines / Texts` | Die Geometrie in ViewBox-Koordinaten (`Texts` aus DXF-MTEXT) |
| `StretchMode` | `UniformOnly` (massstabsgetreu) vs. `AllowNonUniform` (X/Y getrennt skaliert) |
| `FitMode` | `Uniform / SquareCentered / TallCentered / WideCentered` |
| `FillFactor` | Wie viel der Zielbox gefüllt wird (z. B. 0.92) |
| `Padding*` | Innenabstände relativ zur Zielbox |
| `InletAnchor / OutletAnchor` | Luft-Anschlüsse (links/rechts) für die Apparatekette |
| **`MarkerAnchor`** | **Kopf-Punkt** für MSRL-Linien in ViewBox-Koordinaten (Fühlerbubble, Motorkreis, Wächterkasten). `null` → Auto |
| **`MarkerHalfWidth`** | **Halbe Kopfbreite** für das Andocken an die **Aussenkante** statt ins Zentrum |
| `RequiresBackgroundFill` / `BackgroundFillShape` | Weisse Hinterlegung (z. B. damit Linien hinter dem Symbol nicht durchscheinen) |

### `MarkerAnchor` / `MarkerHalfWidth` — der Kern der „Kopf-Andockung"

Damit eine Signallinie vom **Kopf** und nicht vom unteren Stiel ausgeht, liefert
`HvacSymbolRenderer.TransformMarkerAnchor` den Kopfpunkt in Zielraum-Koordinaten. Reihenfolge:

1. **Expliziter `MarkerAnchor`** (für kreislose Kästen, z. B. Differenzdruckwächter → Mitte oberes Kästchen).
2. Sonst der **erste 360°-Bogen** (Fühler/Motor haben einen Kreis → dessen Mittelpunkt).
3. Sonst die **Mitte der Zielbox** (Fallback).

`TransformMarkerHead` liefert zusätzlich den **horizontalen Kopfradius** (Bogenradius, sonst
`MarkerHalfWidth * scaleX`, sonst Fallback `6.0`) — damit die Linie an der **Aussenkante** des Kreises/
Kastens andockt, nicht im Zentrum.

---

## 4. Render-Pipeline (`HvacSymbolRenderer`)

`GetTransform(symbol, targetRect, …)` rechnet ViewBox → Ziel-Rechteck:

1. Padding abziehen → `content*`.
2. `FitMode` bestimmt `fitWidth/fitHeight` (z. B. `SquareCentered` = kleinste Seite × `FillFactor`).
3. `StretchMode`:
   - `UniformOnly` → `scale = min(sx, sy)` (X = Y, keine Verzerrung).
   - `AllowNonUniform` → `scaleX`/`scaleY` getrennt.
4. Zentrieren → `offsetX/offsetY`.

Alle Transform-Methoden (`TransformLines/Arcs/Texts/MarkerAnchor/MarkerHead`) benutzen dieselbe
`GetTransform` → Geometrie, Texte und Anker bleiben **deckungsgleich**.

> **Lektion (wichtig!):** Wird ein Symbol mit `AllowNonUniform` in eine Box gepresst, deren
> Seitenverhältnis nicht zur ViewBox passt, **verzerren auch Texte und runde Köpfe**. Beim gespreizten
> Δp-Wächter wurde genau das vermieden, indem die ViewBox = Footprint gesetzt wird (siehe §7).

---

## 5. Symbol-Quelle

Die Apparate-/MSRL-Symbole sind in **`Services/Schema/HvacSchemaSymbols.cs`** von Hand
konstruktiv aufgebaut: Jedes Symbol entsteht aus wenigen Grundformen (Rahmen, Linie, Kreis,
Halbkreis, Schraffur, Pfeilspitze, Beschriftung) auf einem Modulraster (Modul = Kanalhöhe).
Sie folgen den üblichen Sinnbildern der Lüftungs- und MSRL-Technik; es werden keine
Symboldaten aus fremden Bibliotheken übernommen.

- Koordinaten: x nach rechts, y nach unten, Einheit frei (ViewBox).
- Grundtypen: `SymbolLine`, `SymbolArc` (Vollkreis), `SymbolPolyline`, `SymbolText`.
- Neues Symbol: Methode in `HvacSchemaSymbols` ergänzen und in `HvacSymbolGeometry` zuordnen.

Das Mapping „IO-Typ → Symbol" liefert `HvacSymbolGeometry.GetIoSymbol(type, signalType)`. Hat ein Typ
**kein** eigenes Symbol (reine Digital-Funktionen wie Freigabe/Störung/Endschalter), fällt die Darstellung
auf **Box + Kürzel** zurück (`HasSchemaSymbol == false`).

---

## 6. IO-Taxonomie: Feld vs. Schaltschrank, Fühler vs. Wächter vs. Aktor

Die Platzierung hängt **vollständig** an der Klassifizierung des `IoPointType`
(`IoPointViewModel.cs`). Drei orthogonale Achsen:

### a) Schaltschrank-Funktion? (`IsSchaltschrankFunktion`)
`FanEnable, FanFault, OperatingIndicator, FrequencyConverter, TimeSwitch`
→ allgemeine DDC-Funktionen. **Nicht** als Feld-IO am Apparat. Vom Canvas ausgeblendet; nur IO-Liste +
DXF-Schaltschrankkasten.

### b) Luftzustands-Fühler? (`IsDuctSensor`)
`Temperature, Humidity, Airflow, OutdoorTemperature, RoomTemperature, AirQuality,
FrostProtectionThermostat, Thermostat, RoomThermostat, Hygrostat`
→ sitzen **auf der Spur, ausserhalb** des Gehäuses; **folgen dem Apparat NICHT** (der „Prozessabgriff"
ist die Spurlinie selbst).

### c) Sonst: Geräte-Wächter / Aktor / glyphlose Funktion
- **Geräte-Wächter** (`DifferentialPressureSwitch, RotationSpeedSwitch, FlowSwitch`, Druck/Drehzahl) →
  bleiben **am Apparat** und folgen ihm.
- **Aktoren** (`ValveActuator, DamperActuator`) → über/unter dem Apparat gestapelt.
- **glyphlose Digital-Funktion** → Box+Kürzel am Apparat.

`IsSensor` (für „sitzt auf der Linie") ist die Obermenge aus Fühlern **und** Wächtern; `IsDuctSensor` ist
die Teilmenge, die geräteunabhängig ist. Diese Unterscheidung ist der Grund, warum ein Δp-**Wächter** am
Filter mitwandert, ein Temperatur**fühler** dagegen frei auf der Spur liegt.

### Render-Footprint
`RenderWidth/RenderHeight` (`IoPointViewModel.cs`): Symbol-Glyphen sind grösser als die Kürzel-Box;
Fühler brauchen Platz für Bubble + Mess-Stiel (`44` hoch). Gespreizte Δp-Wächter nutzen `SpanWidth/SpanHeight`.

---

## 7. Platzierungsregeln (`SchemaViewModel.IoPoints.cs`)

Zentraler Verteiler `RebuildIoPointPositionsForDevice` + `RebuildSensorPositions`.

### 7.1 Luftzustands-Fühler → `RebuildSensorPositions` + `PlaceOnDuct`
- Gruppiert nach (Seite, Spur): **Einlass-Medien (AUL/FOL) links** vom Gehäuse, **ZUL/ABL rechts**.
- Je Spur gestapelt mit `SensorDuctMargin = 20`, `SensorDuctSpacing = Ø + 10`.
- `PlaceOnDuct(centerX, trackY)`: Fühler sitzt **oberhalb** der Spur, die **Mess-Spitze
  (Footprint-Unterkante) endet AUF der Linie** (`top = trackY − h`) — kein durchhängender Stiel.
- **Kein** sichtbarer Connector (Länge 0): der Stiel reicht selbst bis auf die Spur.
- Bei Gehäuse-Verschiebung/-Skalierung (`OnGeraetXChanged/OnGeraetWidthChanged`) werden die Fühler
  neu positioniert, damit sie aussen bleiben.

### 7.2 Aktoren / glyphlose Funktionen → `UpdatePosition` (gestapelt)
`ComputePosition` stapelt je `Placement` (Above/Below/Before/After/OnDevice) mit `Gap = 3`.
`ResolveIoOverlaps` entzerrt danach pro „Lane" (gerundete `CanvasTop`-Höhe) nach rechts.
Manuell gezogene Punkte (`HasManualPosition`) bleiben unangetastet.

### 7.3 Gespreizter Δp-Wächter (∏) → `PlaceSpanningPressureSwitch`
Ein **Differenzdruckwächter an Ventilator oder Filter** (`IsSpanningPressureSwitch`) wird **fix über**
dem Apparat platziert und greift mit zwei Schenkeln **um ihn herum** bis auf die Spur:

- **Footprint:** `w = device.Width + 2·SpanOverhang` (Überstand **9** je Seite),
  `h = device.Height/2 + SpanHeightAboveTrack(34) + extra`.
- **Höhenstaffelung:** benachbarte Bügel auf **derselben Spur** werden abwechselnd um
  `SpanStagger = 18` höher gesetzt (`idx % 2 == 1`), damit sich Kästen/Schenkel nebeneinanderliegender
  Apparate nicht überlagern.
- **Kein Stapel-Index**, **kein Connector** (`ClearConnector`) — die Schenkel **sind** der Abgriff.
- Nicht interaktiv (im XAML `IsHitTestVisible = False` per DataTrigger auf `IsSpanning`).

> Andere Δp-Wächter (z. B. am Rotor) spreizen **nicht** — sie bleiben normale Geräte-Wächter am Apparat.

---

## 8. Gespreizte Δp-Geometrie (`HvacSchemaSymbols.DifferenzdruckwaechterSpannend`)

Die ∏-Geometrie wird **dynamisch** auf die Ziel-Footprint `w×h` gebaut (nicht non-uniform gestreckt!):

- **ViewBox = Footprint** (`ViewBoxWidth=w, ViewBoxHeight=h`), `StretchMode=UniformOnly`,
  `FillFactor=1`, Padding 0 → **Massstab 1:1, keine Verzerrung**.
- **Quadratischer Kasten** mittig oben: `box = clamp(0.32·h, 14, 22)`. Damit bleibt — egal wie breit
  der Apparat ist — das Kästchen mit **Membran-Dreieck + „p"** quadratisch und die Schrift unverzerrt.
- Membran-Dreieck + „p"-Text werden relativ zur Original-9er-Box skaliert (`Bx/By`-Hilfsfunktionen).
- **Arme** treten auf Kastenmitte (`armY = box/2`) aus und laufen bis an die Footprint-Kanten;
  **Schenkel** dann senkrecht runter auf die Spur (`h`).
- `MarkerAnchor = (cx, armY)`, `MarkerHalfWidth = box/2`.

> **Warum so umständlich?** Eine frühere Version streckte ein festes Symbol non-uniform → Kasten und „p"
> wurden zu Rechtecken verzerrt. Die Regel lautet: **Kasten quadratisch, nur die Schenkel spannen.**

---

## 9. Linien-Andockung am Kopf (`IoPointViewModel`)

Drei zusammenarbeitende Methoden:

| Methode | Liefert | Verwendung |
|---|---|---|
| `ConnectionAnchor()` | Kopfmitte `(X,Y)` in Canvas-Koords | Start/Ende von Regelkreis- & Schaltschranklinien |
| `HeadRadiusX()` | horizontaler Kopfradius | Andocken an die Aussenkante |
| `ConnectionLeadOut(towardX)` | `(Edge, Lead)` | Kurzer waagrechter **Stub** am Kopf, bevor die Linie weiterläuft |

`ConnectionLeadOut`: Edge = Kopfmitte ± Radius (Aussenkante), Lead = Edge + `jog (7)` weiter nach aussen.
Vorzeichen zeigt zu `towardX`. **Effekt:** der senkrechte Teil der Leitung liegt **neben** dem Fühlerstiel
und verdeckt ihn nicht. Fällt der IO-Typ ohne eigenes Symbol aus, ankert alles auf der Footprint-Mitte.

---

## 10. Regelkreis-Overlay (`SchemaViewModel.Regelkreise.cs`)

Aus dem abgeleiteten Regelkonzept (`RegelkreisBuilder.Build`) entstehen `Regelkreis`-Modelle
(Messgrösse + Stellglieder). `UpdateRegelkreisGeometry` baut daraus das Overlay:

- **Regler-Knoten** = längliches Rechteck (`ReglerWidth=48 × ReglerHeight=18`) mit Dreieck-Eingang
  (links) und flachem Ausgang (rechts). Position: X = Mittel der Stellglied-Anker, Y in einer Reihe
  oben (`top = 6 + i·26`), manuell verschiebbar (`_regelkreisOffsets`). Darf ins obere/untere Polster.
- **Knoten werden in-place aktualisiert** (per `Key` abgeglichen), nicht gelöscht+neu erzeugt — sonst
  verliert der gerade gezogene Thumb seine Maus-Capture mitten im Drag.
- **Signallinien** (`RegelkreisLink.Points`) über `OrthoPath`:
  vom Regler waagrecht auf Reglerhöhe bis über/unter den Anker, dann **senkrecht** auf die **Aussenkante**
  des Kopfes (`edgeX = deviceX ± headRadius`) → liegt neben dem Fühlerstiel.
- **Anker** (`ResolveSensorAnchor` / `ResolveActuatorAnchor`) bevorzugen den **IO-Punkt** (über
  `ConnectionAnchor` + `HeadRadiusX`, also Kopf statt Stiel), Fallback Gerät bzw. WRG-Block. Dadurch
  laufen die Linien live mit, wenn man Sensor/Aktor separat verschiebt.
- **Begrenzer** (`IstBegrenzer`) werden rot gezeichnet, normale Kreise cyan.
- Aus denselben Modellen entsteht der **Funktionsbeschrieb-Block „Regelkreise"**
  (`BuildRegelkreisFunctionBlock`) und der **Tooltip** je Knoten.

---

## 11. Gehäuse-Rechteck (`SchemaViewModel.Geraet.cs`)

Das dunkelgraue Luftaufbereitungsgerät-Rechteck trennt „im Gerät" von „im Kanal".

- **Auto-Fit** (`InitGeraetRahmenDefault`): legt den Rahmen um die Apparatekette (+ WRG) mit
  `GeraetFitPadding = 24`. **Wichtig:** Für Ventilator/Filter wird die **Oberkante des gespreizten
  Δp-Bügels** (`d.Y − (SpanHeightAboveTrack + SpanStagger)`) mit einbezogen, damit das Gehäuse die Bügel
  umschliesst. Die Oberkante darf ins obere Polster (`y = max(−SchemaTopPad, …)`).
- **Drag/Resize** (`ApplyGeraetDrag`): Move + 8 Ziehpunkte. `minTop = −SchemaTopPad` → der Rahmen darf
  **nach oben ins Polster** gezogen werden, damit die über den Apparaten sitzenden Δp-Wächter mit
  umschlossen werden (sonst ragen sie oben raus). Mindestgrösse `60×40`.
- Bei horizontaler Änderung werden die Fühler neu auf die Spur ausserhalb gelegt.

---

## 12. DXF-Export-Spiegel (`Services/Schema/DxfExportService.cs`)

Der DXF-Export reproduziert die Bildschirm-Logik 1:1 — **gleiche Geometrie-Quelle, gleiche Anker**.

- **`RenderSymbolEntities(file, symbol, rect, layer)`** zeichnet eine `HvacSymbolData` über dieselbe
  `HvacSymbolRenderer`-Pipeline in DXF-Entities (Linien/Bögen/Texte), Y-gespiegelt via `FlipY`.
- **`ExportIoPoints`**: Schaltschrank-Funktionen werden übersprungen (`if (io.IsSchaltschrankFunktion)
  continue;`); sonst `io.GetRenderSymbol()` — das liefert auch die gespreizte ∏-Variante.
- **`ExportSchaltschrank`**: zeichnet den DDC-Kasten unten (`boxTop = 235`), listet die allgemeinen
  Funktionen als Klemmenzeilen **im** Kasten, und führt die **Feld-IO-Abgänge per Korridor-Routing**
  (nicht gebündelt — jeder Fühler in seinen nächstgelegenen freien Korridor):
  1. **Belegte X-Intervalle** = Bounding-X aller Apparate + WRG-Block, benachbarte mit
     `KorridorMergeToleranz (2)` zusammengefasst (`BuildOccupiedIntervals`).
  2. **Freie Korridore** = Komplement davon innerhalb der Routing-Domäne
     (`[min(minX, GeraetX) … max(maxX, GeraetX+GeraetWidth)]`, inkl. offenem Bereich links des ersten /
     rechts des letzten Apparats). Spalten schmaler als `MinKorridorBreite (16)` werden verworfen,
     damit keine Linie an Apparatkanten streift (`BuildFreeCorridors`).
  3. **Drop-X** = Mitte des Korridors mit der geringsten Distanz zur Fühler-Anker-X
     (`ConnectionAnchor().X`); liegt der Anker bereits in einem Korridor, diesen. Gleichstand →
     Seite Richtung Kastenmitte (`ChooseCorridor`).
  4. **Pfad** (orthogonal): Kopf-Aussenkante → `ConnectionLeadOut`-Stub (Jog 7) → **waagrecht auf
     Kopfhöhe** zur Drop-X → **senkrecht im Korridor** runter auf `boxTop`. Die Querführung liegt
     immer apparatefrei, weil MSRL-Köpfe im Spurband stets in einer freien Höhe sitzen (über dem
     Band bei Δp/Aktoren, im Spuren-Zwischenraum bzw. ausserhalb des Gehäuses bei Kanal-Fühlern);
     der senkrechte Drop ist per Korridor garantiert ausserhalb aller Apparate-X-Intervalle.
  5. Mehrere Drops im selben Korridor werden um `SchaltschrankDropStagger (5)` gegeneinander versetzt
     (innerhalb der Korridorgrenzen, Rand `KorridorInnenrand (3)`), damit sich parallele senkrechte
     Linien nicht exakt überdecken.

  > Das frühere „±8 um den Apparat ausweichen" ist ersetzt: es landete in der dichten Kette IN den
  > Apparaten oder in Mini-Spalten und liess breite freie Spalten (z. B. ~515 px zwischen erstem
  > Apparat und WRG) ungenutzt. Ein anfangs erwogenes Hochziehen über das Band (Routing-Rand) entfiel,
  > weil die Kopfhöhe selbst bereits apparatefrei ist — das Hochziehen hätte Apparate gekreuzt.
- **`ExportRegelkreise`**: zeichnet `RegelkreisLinks` als Liniensegmente (rot=Begrenzer, cyan=normal) +
  Regler-Knoten-Symbole mit Kürzel.
- **Farben/Layer**: eigene DXF-Layer (`DEVICES, WRG, TRACKS, RAHMEN, REGELUNG, SCHALTSCHRANK,
  SCHRIFTFELD, …`) mit ACI-Farbe; WRG-Symbol neutral schwarz (nur die KVS-Sole bleibt blau/rot).
- **Schriftfeld** (`ExportSchriftfeld`) unten rechts, **Zeichnungsrahmen** (`ExportZeichnungsrahmen`)
  umschliesst alle Entities.

---

## 13. Verifikation

Die Darstellung wird durch Tests abgesichert (`HvacSymbolRegressionTests`, `DxfTrackExportTests`,
`IoConnectionAnchorTests`). Für die visuelle Abnahme die App starten
(`dotnet run --project Lueftungstool/Lueftungstool.Wpf`), eine Anlage über die Vorlage anlegen und
Schema sowie DXF-Export prüfen.

---

## 14. Konstanten-Referenz

| Konstante | Wert | Ort | Bedeutung |
|---|---|---|---|
| `SchemaBandWidth` | 1300 | `*.Regelkreise.cs` | Schema-/Canvas-Breite |
| `SchemaBandHeight` | 200 | `*.Regelkreise.cs` | Logische Schema-Höhe |
| `SchemaTopPad` | 130 | `*.Regelkreise.cs` | Oberes Polster (Bügel/Regler) |
| `SchemaBottomPad` | 70 | `*.Regelkreise.cs` | Unteres Polster |
| `SpanOverhang` | 9 | `*.IoPoints.cs` | Δp-Schenkel-Überstand je Apparatseite |
| `SpanHeightAboveTrack` | 34 | `*.IoPoints.cs` | Höhe Kasten → Spur (über halber Apparathöhe) |
| `SpanStagger` | 18 | `*.IoPoints.cs` | Höhenversatz benachbarter Bügel |
| `SensorDuctMargin` | 20 | `*.IoPoints.cs` | Abstand Gehäusekante → erster Fühler |
| `SensorDuctSpacing` | Ø+10 | `*.IoPoints.cs` | Stapelabstand der Fühler |
| `IoOverlapGap` | 4 | `*.IoPoints.cs` | Mindestabstand beim Entzerren |
| `ReglerWidth/Height` | 48 / 18 | `*.Regelkreise.cs` | Regler-Knoten-Maße |
| `jog` (LeadOut) | 7 | `IoPointViewModel.cs` | Waagrechter Versatz des Linien-Stubs |
| `GeraetFitPadding` | 24 | `*.Geraet.cs` | Rand des Auto-Fit-Gehäuses |
| `boxTop` (Schaltschrank) | 235 | `DxfExportService.cs` | DDC-Kasten-Oberkante (DXF) |
| `MinKorridorBreite` | 16 | `DxfExportService.cs` | Schmalere freie Spalten beim Routing verwerfen |
| `KorridorMergeToleranz` | 2 | `DxfExportService.cs` | Benachbarte Apparate-X-Intervalle zusammenfassen |
| `KorridorInnenrand` | 3 | `DxfExportService.cs` | Drops nicht direkt an die Korridorkante legen |
| `SchaltschrankDropStagger` | 5 | `DxfExportService.cs` | Parallele Drops im selben Korridor versetzen |

---

## 15. Kochbuch — „Wie ändere ich …?"

- **Linie soll woanders andocken** → `MarkerAnchor`/`MarkerHalfWidth` des Symbols in `HvacSchemaSymbols.cs`
  anpassen (nicht die Linien-Routinen).
- **Fühler weiter weg vom Gehäuse** → `SensorDuctMargin` / `SensorDuctSpacing`.
- **Δp-Bügel höher/breiter** → `SpanHeightAboveTrack` / `SpanOverhang`; gegen Überlappung `SpanStagger`.
  Das Auto-Fit-Gehäuse zieht automatisch mit (rechnet die Bügeloberkante ein).
- **Δp-Kasten größer/kleiner** → Faktor in `clamp(0.32·h, 14, 22)` in `DifferenzdruckwaechterSpannend`.
- **Neuer IO-Typ** → `IoPointType` ergänzen, `GetSymbol`/`GetTypeLabel`, ggf. `IsSensorType` /
  `IsDuctSensorType` / `IsSchaltschrankFunktionType` einsortieren, Glyph in `HvacSchemaSymbols` +
  `GetIoSymbol`-Mapping.
- **Funktion soll in den Schrank statt ans Gerät** → in `IsSchaltschrankFunktionType` aufnehmen.
- **Mehr Platz oben/unten** → `SchemaTopPad` / `SchemaBottomPad`.

---

## 16. Fallstricke (gelernt)

1. **Non-uniform = verzerrte Köpfe/Texte.** ViewBox-Seitenverhältnis muss zur Zielbox passen, sonst
   werden runde Köpfe oval und Schrift verzerrt. Δp-Spreizung löst das über ViewBox = Footprint.
2. **Regler-Knoten beim Drag nicht neu erzeugen** — sonst reisst die Maus-Capture ab (in-place updaten).
3. **Linien immer um Apparate herum** (orthogonal), nie senkrecht durch — gilt Bildschirm **und** DXF.
4. **Fühler folgen dem Apparat nicht**, Geräte-Wächter schon — die Trennung ist `IsDuctSensor`.
5. **Gehäuse-Auto-Fit muss die Δp-Bügel einrechnen**, sonst ragen sie oben raus.
6. **Build im laufenden App-Betrieb nur in Release** (`-p:UseAppHost=false`), Debug-EXE ist gesperrt.

---

## Zentrale Dateien (Einstieg)

| Datei | Inhalt |
|---|---|
| `Services/Schema/HvacSymbolData.cs` | Symbol-Datenmodell (ViewBox, MarkerAnchor, …) |
| `Services/Schema/HvacSymbolRenderer.cs` | ViewBox → Zielbox-Transform + Anker |
| `Services/Schema/HvacSchemaSymbols.cs` | Konstruktiv aufgebaute Symbolgeometrie (+ Δp-Spreizung) |
| `Services/Schema/HvacSymbolGeometry.cs` | Mapping IO-Typ → Symbol (`GetIoSymbol`) |
| `ViewModels/IoPointViewModel.cs` | Ein IO-Punkt: Klassifizierung, Footprint, Anker, Platzierung |
| `ViewModels/SchemaViewModel.IoPoints.cs` | Platzierungs-Orchestrierung (Fühler/Aktor/Δp-Spreizung) |
| `ViewModels/SchemaViewModel.Regelkreise.cs` | Regelkreis-Overlay (Knoten + OrthoPath) |
| `ViewModels/SchemaViewModel.Geraet.cs` | Gehäuse-Rechteck (Auto-Fit, Drag) |
| `Services/Schema/DxfExportService.cs` | DXF-Spiegel (IO, Schaltschrank-Routing, Regelkreise) |

Siehe auch: `SCHALTUNGSDIAGRAMME.md`, `SCHALTUNGEN_REFERENZKARTE.md`, `SYMBOL_VERIFICATION_CHECKLIST.md`
sowie `docs/ENTWICKLERLEITFADEN.md` → Abschnitt «Schema-Symbole».
