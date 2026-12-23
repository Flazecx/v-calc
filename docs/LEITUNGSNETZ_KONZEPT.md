# Konzept: Leitungsnetz-Tab (Auslässe im Grundriss verbinden)

Stand: 2026-07-03. User-Anforderung: „Ein neues Tab, das in den Grundrissen die
manuell gesetzten Auslässe miteinander verbindet — über eine API."
Fachliche Grundlage: der in der Lüftungsplanung übliche Berechnungsgang für Baumnetze
(siehe Abschnitt „Berechnungsgang").

## Ziel & Nutzen

Der Planer platziert Luftauslässe auf dem importierten Grundriss (Raumbuch liefert
die Volumenströme), verbindet sie als **1-Strich-Leitungsnetz** mit dem Schacht/
Gerätestandort — und bekommt daraus **echte Längen, Teilstrecken, Teilströme,
Dimensionsvorschläge und den massgebenden Strang**. Das schliesst die Lücke
zwischen Raumbuch (WAS wird belüftet) und Druckverlust-Tab (WIE VIEL Widerstand):
bisher existiert das Netz nur im Kopf des Planers.

**Abgrenzung zur abgelehnten Schema-Kopplung:** Hier wird nichts aus der
Schema-Topologie „erfunden" — der Nutzer zeichnet die Trasse selbst auf realer
Plan-Geometrie (Längen aus dem Massstab), die Software rechnet nach. Kontrolle
bleibt beim Planer.

## Berechnungsgang (übliches Vorgehen in der Planung)

So wird ein Luftleitungsnetz in der Planung üblicherweise aufgebaut und gerechnet:

1. **1-Strich-Konstruktion**: Das Netz wird als Mittellinien-Skizze gezeichnet,
   nicht als 3D-Kanal. Berechenbar, schnell, koordinationstauglich.
2. **Teilstrecken-Modell**: Teilstrecken werden von T-Stücken (Abzweigen) oder
   Dimensionswechseln begrenzt. Start = Ventilator/Schachtpunkt, Enden = Auslässe.
3. **Berechnungsgang**: kleinste Dimension als Start → Volumenströme von den
   Auslässen rückwärts kumulieren → bei Überschreiten von R-Wert- oder
   v-Grenzwerten Teilstrecke hochdimensionieren.
4. **Massgebender Strang**: ungünstigster Strömungsweg wird ermittelt und
   farblich markiert; alle anderen Wege werden per Drosselung auf sein
   Druckniveau abgeglichen (Abgleich-Δp je Strang ausweisen).
5. **Raumdialog**: Raum-V̇ aus dem Raumbuch wird auf n Auslässe je Raum verteilt.
6. **Ergebnis-Visualisierung im Plan** + automatische Beschriftung (V̇/Dimension
   je Teilstrecke) + Listen (Längen/Material).

**Was wir bewusst NICHT übernehmen:** 3D/BIM/IFC, Kollisionsprüfung,
Hersteller-Bauteilkataloge (Datenschutz-/Lizenz-Linie: keine Herstellerdaten),
eingebettete Norm-Datensätze (weder Rechenwerte noch Normnamen — Werte bleiben
Nutzereingabe oder eigene Richtwerte).

## UI

Neues **Projekt-Tab „Leitungsnetz"** (nach Grundriss), gleiche Plan-Anzeige wie
der Grundriss-Tab (gemeinsame Render-Basis wiederverwenden):

- **Werkzeugleiste**: Auslass ZUL / Auslass ABL / Schacht-Startpunkt setzen ·
  Leitung zeichnen (Ortho-Snap, Snap auf Auslässe/Knoten) · Löschen · Berechnen.
- **Auslass setzen**: Klick in einen erkannten Raum → Dialog/Panel: Raum (auto
  erkannt via Punkt-in-Polygon), Anzahl Auslässe im Raum, V̇ je Auslass
  (Default = Raum-V̇ / Anzahl, editierbar), Typ-Label (frei, z. B. „Drallauslass").
- **Leitung zeichnen**: Polylinien-Klickfolge mit 90°-Snap; Knoten auf bestehender
  Leitung = T-Stück (automatische Teilstreckengrenze).
- **Ergebnis-Overlay**: Teilstrecken farbig nach Status (ok / v-Warnung /
  massgebender Strang hervorgehoben), Beschriftung V̇ + Dimensionsvorschlag.
- **Seitenpanel**: Teilstrecken-Tabelle (Nr, Länge [aus Massstab!], V̇ kumuliert,
  Dimensionsvorschlag, v, R, Δp, Abgleich-Δp je Strang).

## Berechnung (Core, alles vorhanden!)

Wiederverwendung ohne neue Physik:

- `DuctPressureLoss` (Fläche, Dh, Re, λ, R-Wert, Δp) — jetzt getestet.
- `DuctSizing` (handelsübliche Kanal- und Rohrreihen) für Dimensionsvorschläge.
- `DuctPressureLoss.VelocityMaxMps` für v-Grenzen (wie neue Druck-Tab-Warnung).
- Neu (Core, WPF-frei, testbar): `DuctRouteGraph` — Knoten/Kanten aus der
  1-Strich-Skizze, Teilstrecken-Segmentierung, V̇-Kumulation von den Blättern,
  Pfadsummen, massgebender Strang, Abgleich-Δp = Δp_max − Δp_strang.

## „Über eine API" — der KI-Teil (Phase 3, optional zuschaltbar)

Hybrid wie bei der Raumerkennung (deterministisch zuerst, KI als Veredelung):

- Button **„KI-Trassenvorschlag"**: Planbild (FloorPlanImageRenderer, existiert)
  + Auslass-/Schacht-Koordinaten an den KI-Proxy (gleicher Proxy wie Vision). Antwort: Polylinien-
  Vorschlag in Pixelkoordinaten → `PlanImageTransform` zurückrechnen → als
  editierbare Leitungen einfügen. Nutzer korrigiert wie beim Polygon-Editing.
- Kostenhinweis + Quota wie bei der KI-Raumerkennung.
- Idee für später: konfigurierbarer LLM-Endpoint (lokales
  Modell für Datenschutz) — passt zur Datenschutz-Prio-1-Linie.

## Persistenz & Ausgaben

- **Persistenz**: `LeitungsnetzDto` (additiv, nullable) am ProjectDto — je Anlage
  oder projektweit mit Anlagen-Zuordnung je Strang (zu klären, s. u.). Auslässe
  referenzieren RoomId (Cleanup beim Raum-Löschen wie RoomLinks!).
- **PDF-Block „Leitungsnetz"**: Plan-Snapshot mit Overlay + Teilstrecken-Tabelle
  (gleiches Snapshot-Muster wie Schema-PNG).
- **DXF-Export** der Skizze (Layer: Leitungen ZUL/ABL, Auslässe, Beschriftung).
- **Material-Anbindung**: Kanal-Längen je Dimension in den Materialauszug
  (Aufmass-Charakter — ohne Preise).
- **Explizit KEINE Auto-Übernahme in die Druckverlust-Tabelle** (abgelehnte
  Kopplung); die Teilstrecken-Tabelle im Tab ist eigenständig ablesbar.

## Werte & Grenzwerte

Die **Kanalnetzberechnung ist reine Strömungsmechanik**: Druckverlust-Physik,
ζ-Werte sowie R-Wert- und v-Grenzen als **einstellbare Rechenwerte** (eigene
Startwerte – keine Daten aus Regelwerken und keine Herstellerdaten).

Konsequenz für v-calc (Normen-Linie bleibt: Verfahren ja, Norm-DATEN nein):
- **Druckverlust/Dimensionierung**: komplett aus eigener Physik (vorhanden,
  getestet) — kein Lizenzthema.
- **ζ-Werte** für Bogen und T-Stück (Abzweig und Durchgang getrennt), Druckverlust
  je Auslass: eigene Startwerte aus der Strömungslehre (`ZetaStartwerte`), vom
  Anwender unter «Daten → Eigene Vorgaben» überschreibbar. Dieselben Werte schlägt
  die ζ-Hilfe der Druckverlusttabelle vor.
- **R-Wert-Grenze** (Startwert 1.0 Pa/m) und **Richtgeschwindigkeiten**:
  ebenfalls eigene Vorgaben des Anwenders mit Startwerten des Programms.
- **Standort- und Bürodaten** (Klimadaten und Ähnliches): trägt der Anwender
  selbst ein, sie bleiben in seinem Benutzerprofil gespeichert — nichts einbetten.

## Ausbaustufe: visuelles 3D-Modell

Das 3D-Modell entsteht automatisch aus der 1-Strich-Zeichnung —
als reine **Visualisierung** (kein Fertigungs-/BIM-Modell):

- **Datenmodell von Anfang an 3D**: Knoten tragen (x, y, **z**) — z default aus
  Geschoss-/Montagehöhe (z. B. UK Decke), editierbar je Knoten (Versprünge).
  Die 2D-Ansicht ignoriert z einfach → 3D wird später ein zweiter Renderer über
  demselben `DuctRouteGraph`, keine Datenmigration.
- **3D-Erzeugung**: je Teilstrecke Profil (rechteckig b×h oder rund Ø aus dem
  Dimensionsvorschlag) entlang der Polylinie extrudieren; Knicke = Bogen-Segment,
  Abzweigknoten = T-Stück-Block, Auslässe als einfache Symbole. ZUL/ABL farblich.
- **Renderer-Optionen**: (a) WPF `Viewport3D` — keine neue Dependency, für
  extrudierte Kanäle ausreichend; (b) HelixToolkit.Wpf (MIT) — bessere Kamera/
  Orbit-Controls; (c) **WebView2 + three.js (Empfehlung)** — WebView2-Infra
  existiert bereits (Hx-Diagramm), Orbit/Zoom/Pan gratis, moderne Optik,
  Szene als JSON aus dem Graph. Entscheid in Phase 5.
- Grundriss als Bodentextur/Linien auf z=0 → räumlicher Kontext gratis.

## Phasen

| Phase | Inhalt | Aufwand |
|---|---|---|
| 1 | Core: `DuctRouteGraph` (3D-Knoten!, Teilstrecken, Kumulation) + Persistenz-DTO | M |
| 2 | Tab: Auslässe setzen (Raum-V̇-Verteilung) + 1-Strich zeichnen (2D-Overlay) | M |
| 3 | Berechnung/Overlay/Teilstrecken-Tabelle + massgebender Strang + ζ-Katalog | M |
| 4 | KI-Trassenvorschlag über den KI-Proxy | S–M |
| 5 | 3D-Viewer (WebView2 + three.js) über demselben Graph | M |
| 6 | PDF-Block + DXF-Export + Materialauszug-Anbindung (Kanal-Aufmass) | S–M |

## Entscheide (User, 2026-07-03)

1. **Netz pro Anlage** ✓ (konsistent mit Schema/Druckverlust).
2. **Steigzonen UND Geräteanschlüsse als Festpunkte** ✓ (`DuctNodeKind.Festpunkt`,
   Label unterscheidet; genau ein Festpunkt je zusammenhängendem Netzteil).
3. **ZUL + ABL getrennt von Anfang an** ✓ — dieselben Farben
   wie im Schema-Tab übernehmen.

## Stand

- **Phase 1 FERTIG (2026-07-03)**: `Lueftungstool.Core/DuctNetwork/` —
  `DuctNetworkModel` (Knoten 3D in Metern, Kanten mit optional fester Dimension)
  + `DuctRouteGraph.Analyze` (Komponenten, Baum-Validierung mit Issue-Codes,
  V̇-Kumulation, Teilstrecken-Segmentierung inkl.
  Dimensionswechsel-Grenzen, echte 3D-Längen). 13 Tests.
- **Phase 2 FERTIG (2026-07-03)**: Anlage-Sub-Tab „Leitungsnetz" (Index 11, am
  Ende angehängt — kein Index-Shift; Sidebar-Gruppe „Berechnung" mit Icon).
  `LeitungsnetzViewModel` (per Anlage, injiziert mit Grundriss+Raumbuch):
  Werkzeuge Auswahl/Auslass/Festpunkt/Zeichnen/Löschen, Ortho-Snap beim
  Zeichnen, Knoten-Hit/Edge-Hit, Auslass-Klick trifft Raum per
  Point-in-Polygon (RawPolygon) und schlägt Rest-V̇ des Raums vor
  (ZUL: SupplyAirflow, ABL: ExtractAirflowToSystem), Knoten-Editor
  (V̇/Label/Z), Analyse nach jeder Änderung (Teilstrecken-Tabelle, Issues,
  Summary ZUL/ABL m³/h + Leitungslänge). Persistenz `AnlageDto.Leitungsnetz`
  (additiv), Raum-Lösch-Cleanup via Rooms.CollectionChanged-Abo.
  View: Grundriss-Linien als geteilter Hintergrund (GrundrissViewModel.Lines +
  CanvasTransform neu public), Farben BrushZUL/BrushABL wie Schema.
  Koordinaten: Modell in Roh-Plan-Metern; ohne Grundriss Identitäts-Transform
  (so testen die VM-Tests die Klicklogik direkt in Metern).
- **Phase 3 FERTIG (2026-07-03)**: `Core/DuctNetwork/DuctNetworkCalculator` —
  je Teilstrecke Dimensionsvorschlag (Reihe der Wickelfalzrohre via `DuctSizing.SuggestCircular`
  nach `VelocityMaxMps`-Richtwert; feste Kanten-Dimensionen rund/eckig werden
  respektiert und auf v geprüft), Reibungs-Δp (λ/Dh·p_dyn·L), Einzelwiderstände
  aus eigenen ζ-Startwerten in `DuctCalcOptions` (Bogen 0.3 ab 30°-Knick aus der
  3D-Geometrie; T-Stück am Streckenanfang: gerade weiter = Durchgang 0.3, abbiegend =
  Abzweig 1.5; am Festpunkt zählen schon zwei Abgänge als Abzweig; Auslass pauschal
  30 Pa – am Leitungsende in der letzten Teilstrecke, mitten in der Leitung nur im
  eigenen Strang), Strang-Verkettung Festpunkt→Auslass (jeder Auslass hat seinen Strang),
  **massgebender Strang + Abgleich-Δp je Festpunkt-Komponente**. VM/Tab:
  Teilstrecken-Tabelle mit Dim/v/Δp (massgebend fett, v-Überschreitung rot),
  Stränge-Panel („● … massgebender Strang" / „Abgleich +x Pa"), massgebender
  Strang im Canvas dicker, Summary mit max-Δp je Medium.
- **Phase 5 FERTIG (2026-07-03)**: 3D-Viewer per WebView2 + three.js (r147 UMD
  + OrbitControls vendored in `Assets/Web/lib/`, CDN-Fallback wie beim
  Hx-Diagramm). Button „3D-Ansicht" im Tab blendet den Viewer über die
  2D-Zeichnung; `LeitungsnetzViewModel.BuildSceneJson()` liefert die Szene
  (Meter, Z-up): Grundriss-Linien auf z=0, Leitungen als Rohre mit Ø aus der
  Phase-3-Berechnung (eckig → gleichwertiger Rund-Ø; massgebender Strang voll
  deckend, Rest 80 %), Kugel-Gelenke an Knicken, Auslässe als Kegel nach
  unten, Festpunkte als Würfel; ZUL rot/ABL gelb (Schema-Farben);
  Orbit/Zoom/Pan + Auto-Fit. Injektion via `window.setScene(json)`
  (ExecuteScriptAsync, gleiches Muster wie Hx).
- **Phase 6 FERTIG (2026-07-03)**: (1) **PDF-Block** `ReportBlockId.Leitungsnetz`
  (Kategorie Auslegung): Summary, Stränge-Liste (massgebend fett) und
  Teilstrecken-Tabelle (Nr/Dim/L/V̇/v/Δp) mit Vorentwurfs-Fussnote; Factory
  ruft `RunAnalyze()` für frische Werte. (2) **DXF-Export** („DXF…"-Button):
  3D-Linien in mm auf Layern LN-ZUL (rot)/LN-ABL (gelb), Auslässe als Kreis
  + V̇-Beschriftung, Festpunkte als Kreis (`LeitungsnetzDxfExporter`).
  (3) **Kanal-Aufmass** im Materialauszug: `LeitungsnetzMaterialProvider`
  (Wickelfalzrohr-Längen je Ø/Medium, Bögen Stk, Auslässe Stk; via
  `BuildAufmass()` aus der letzten Berechnung) — beim Material-Export als
  additionalProvider eingehängt.
- **Zusatzfunktionen FERTIG (2026-07-03)**:
  (1) **Durchbruchsplanung light** — `Core/DuctNetwork/DurchbruchFinder`
  schneidet Leitungskanten (2D) mit den Raumpolygon-Kanten (Raumgrenzen =
  Wände); Öffnungs-Ø = Kanal-Ø + 100 mm Freiraum, auf 50 mm aufgerundet;
  Doppeltreffer an gemeinsamen Wänden dedupliziert. Anzeige als
  Magenta-Rauten-Marker im Canvas (Tooltip), Panel „Durchbrüche" rechts,
  DXF-Layer LN-DURCHBRUCH (Kreis in Öffnungsgrösse + „DB Ø…"-Text).
  (2) **Auto-Beschriftung** — „Dimension · V̇" am Längen-Mittelpunkt jeder
  Teilstrecke, Medium-Farbe, Checkbox „Beschriftung" (Default an).
  (3) **Schacht-Erkennung** — Button „Schächte → Festpunkte": Räume mit
  Schacht/Steigzone im Namen bekommen einen Festpunkt am Schwerpunkt im
  aktiven Netz (1-m-Duplikatschutz).
  (4) **R-Grenzen-Redimensionierung** — `DuctCalcOptions.MaxRPaPerM`
  (Default 1.0 Pa/m): liegt die Reibung über dem Limit, wird auf die
  nächstgrössere Rohr-Dimension hochdimensioniert.

## Phase 7 (Skizze): Schall entlang des Netzes

Denkbar ist die Oktavband-Schallkette raumorientiert durchs Kanalnetz —
jeder Auslass emittiert in seinen Raum. Bei uns existiert die komplette
Schall-Infrastruktur (SoundChain, RoomAcoustics, Referenzraum-Lp); die
Verallgemeinerung auf das Leitungsnetz braucht:
1. **Kanaldämpfung je Oktave** [dB/m] für runde/eckige Kanäle als eigene
   editierbare Richtwerte (Lehrbuch-Strömungsakustik, KEINE Norm-Daten) —
   neues kleines Core-Modul.
2. **Verzweigungs-Aufteilung**: an T-Stücken teilt sich die Schallleistung
   nach Flächenverhältnis (10·log(A_zweig/A_gesamt)).
3. **Ketten-Mapping**: pro Strang (Festpunkt→Auslass) Quelle (Lw-Spektrum
   des Ventilators aus dem Schall-Tab) → Dämpfung je Teilstrecke → Auslass
   (Endreflexion vorhanden: RoomAcoustics.EndReflectionLoss) → Raum-Lp über
   RoomAcoustics mit Raumdaten aus dem Raumbuch.
4. UI: Lp-Wert je Auslass als Overlay + Spalte in der Strang-Liste.
Eigene Session empfohlen (fachliche Abnahme der Richtwerte durch den User).

- **Verbleibend: Phase 4** (KI-Trassenvorschlag) — blockiert durch die
  Bereitstellung des KI-Proxys — und Phase 7 (Schall im Netz,
  Skizze oben). Visuelle Abnahme des gesamten Tabs (2D + 3D + Exporte +
  Durchbrüche/Labels) durch den User steht aus.
