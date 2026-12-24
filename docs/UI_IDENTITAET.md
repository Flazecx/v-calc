# UI-Identität: Technisch/CAD

Stand: 2026-08-10.

Die Richtung „Technisch/CAD" wurde 2026-07-09 gewählt und mit Phase 1 (`5715bcd`)
umgesetzt — existierte danach aber **nur** in einer Commit-Message und in
XAML-Kommentaren. Dieses Dokument ist der Anker, damit sie nicht wieder erodiert.

## Die Leitidee

Die App soll wie ein **Instrument** aussehen, nicht wie eine Website: technisches
Papier, Tuschelinien, Messwerte in Mono, Farbe nur wo sie Bedeutung trägt.
Qualität entsteht aus **Präzision und Hierarchie**, nicht aus Effekten.

Bewusst nicht: Gradienten, Glow, Glas, 3D-Anmutung, Schatten als Dekoration.

## Tokens

Definiert in `Themes\LightTheme.xaml` / `DarkTheme.xaml` (identische Key-Sätze),
Typografie und Spacing in `App.xaml`.

| Zweck | Key | Light | Dark |
|---|---|---|---|
| Papierfläche | `ChromeBackground` | `#FAFAF7` | `#20242B` |
| Tusche | `ChromeText` | `#22272E` | `#E8EAED` |
| Tusche, zurückgenommen | `ChromeTextSecondary` | `#6B7280` | `#9AA0A6` |
| Konstruktionslinie | `ChromeBorder` | `#D8D5CC` | `#3A4048` |
| Hover auf Papier | `ChromeHover` | `#EFEDE6` | `#2C313A` |

Schrift: `AppFont` = Segoe UI Variable für Text, **`TechnicalMonoFont`** =
Cascadia Mono/Consolas für Messwerte, Tags, Pfade, Kennzahlen.
Grössen: `FontSizeCaption` 10 · `Body` 13 · `Subhead` 14 · `Title` 18 · `Display` 24.
Abstände: `SpaceXS/SM/MD/LG/XL/XXL/Section` = 2/4/8/12/16/24/32.

## Regeln

1. **Mono ist semantisch, nicht dekorativ.** Alles was gemessen, gezählt oder
   adressiert wird, steht in `TechnicalMonoFont`: Tags, Kennzahlen, Zeitstempel,
   Pfade, Signalarten. Fliesstext nie.
2. **Labels in Grossbuchstaben, klein und zurückgenommen** — wie eine
   Instrumentenbeschriftung (`SCHRANK`, `STANDORT`, `ANSCHLÜSSE`).
3. **Linien tragen Information.** Strichstärke, Strichmuster und Pfeilspitze sind
   Bedeutungsträger, nicht Zierde. Eine Zeichnung, in der alle Linien gleich
   aussehen, hat ihre Hierarchie verloren.
4. **Farbe ist niemals der einzige Träger.** Jede Farbkodierung wird von
   Beschriftung, Form oder Strichmuster begleitet.
5. **Radien klein und einheitlich.** Neue Flächen: 2–3 px. (Bestand schwankt über
   3/4/6/7/8/18 — beim Anfassen angleichen, nicht flächendeckend umbauen.)
6. **Keine Schatten auf Papier.** Trennung über 1-px-Linien in `ChromeBorder`.
7. **Alles muss 0.8× überleben.** `UiZoomService` legt einen `LayoutTransform`
   0.8–1.1 auf jedes Fenster-Root. Haarlinien nicht unter 0.6 px ansetzen,
   Mono nicht unter 9 px.
8. **`PrimaryColor` und `AccentColor` sind benutzerkonfigurierbar** (je 7 Swatches
   im Einstellungsdialog). Kein Design darf Signalorange hart annehmen.

## Signalfarben (kategorial)

`Config\SignalPalette.cs` — feste Zuordnung AI/AO/DI/DO, niemals durchrotiert.
Gegen Papier-Weiss und Dunkelgrund maschinell geprüft: Helligkeitsband, Chroma,
Farbfehlsichtigkeits-Trennung (schlechtestes Nachbarpaar ΔE 11.5 deutan),
Normalsicht-Trennung ΔE 17.1, Kontrast ≥ 3:1 — alle bestanden.
**Wer die Farben ändert, prüft erneut statt zu schätzen.**

Die Luftarten-Farben (`BrushAUL/ABL/ZUL/FOL`) sind ein davon getrenntes System und
bleiben den Medien vorbehalten. Einzige Quelle ist `Config\LuftartFarben.cs`: Schema,
h-x-Diagramm, PDF und DXF lesen dort. Die beiden Webseiten unter `Assets\Web` führen
dieselben Werte; `LuftartFarbenTests` hält sie gleich.

## Zeichenbausteine

Wiederverwendbar, alle in `Views\Controls\`:

| Baustein | Zweck |
|---|---|
| `SchematicDraw` | Pfeilspitzen, verrundete Manhattan-Pfade, **Kreuzungssprünge** |
| `SchematicSheet` | Papier, Konstruktionsraster, Zeichnungsrahmen, Schriftfeld |
| `SchematicEdgeLayer` | Leitungen mit Strichstärken-Hierarchie, Pfeilen, Anschlusspunkten |
| `ZoomPanController` | Cursor-verankerter Zoom + Mittelmaustasten-Pan |
| `HvacSymbolControl` | Schema-Symbole aus `HvacSchemaSymbols` |

**Kreuzungssprünge** sind das Merkmal, an dem man eine echte Schaltung von einem
Kästchen-Diagramm unterscheidet: kreuzen sich zwei Leitungen ohne Verbindung,
springt die waagrechte über die senkrechte. Konvention fest, damit an jeder
Kreuzung genau eine Leitung springt.

**Schriftfeld auf dem Bildschirm**, nicht nur im DXF-Export. Bildschirm und Export
sollen dieselbe Sprache sprechen.

## Stand und offene Punkte

Umgesetzt: Phase 1 (Chrome, Marke = Programmsymbol, Mono-Statusbar, Graphit-Sidebar,
Signalorange-Unterstreichung) und die Zeichenbausteine oben, angewendet im
Schaltschrank-Tab.

Offen:

- **Durchzug in den Content.** `ContentPanelStyle` und `CardStyle` haben noch
  Schatten und 6-px-Radien; die CAD-Sprache endet praktisch an der Titelzeile.
- **Mono-Adoption.** `TechnicalMonoFont` wird an 5 Stellen benutzt, dagegen stehen
  rund 30 hartcodierte `FontFamily="Consolas"` und viele hartcodierte FontSizes.
  Es fehlt ein `MonoValueStyle`-Key, auf den die konvergieren können.
- **`ChromeIconButtonStyle`** liegt lokal in `MainWindow.xaml` statt im globalen
  Design-System.
- **Eigenes Icon-Set.** Aktuell ausschliesslich Segoe MDL2 mit inline
  Unicode-Literalen; keine Icon-Ressourcendatei.
- **Bausteine nachziehen.** Regelkreis-Linien im Schema-Tab haben noch keine
  Pfeilspitzen, obwohl `SchematicDraw` sie jetzt liefert; Leitungsnetz und
  Grundriss haben kein Blatt und kein Schriftfeld.
- **Visuelle Abnahme** des Schaltschrank-Blatts am echten Projekt.

## Behoben

`SuccessColor`, `SubTabActiveBg` und `SubTabActiveFg` waren doppelt definiert — in
`App.xaml` **und** in beiden Theme-Dateien. In WPF gewinnen direkt im Dictionary
liegende Keys gegen MergedDictionaries, die Dark-Werte griffen deshalb nie. Die
drei Definitionen in `App.xaml` sind entfernt (2026-08-10); die Themes sind jetzt
alleinige Quelle.
