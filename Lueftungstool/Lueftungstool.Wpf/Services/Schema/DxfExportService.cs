using IxMilia.Dxf;
using IxMilia.Dxf.Entities;
using Lueftungstool.Wpf.Config;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace Lueftungstool.Wpf.Services.Schema;

/// <summary>Projekt-Metadaten für das DXF-Schriftfeld (Titelblock).</summary>
public sealed record SchemaDxfMeta(
    string? ProjektName, string? Anlage, string? Standort,
    string? Sachbearbeiter, string? Datum, string? Massstab);

/// <summary>
/// Exports the Schema canvas to a DXF file.
/// Coordinate mapping: 1 pixel = 1 mm. Y-axis is flipped (WPF Y↓, DXF Y↑).
/// Canvas size: 900×200 → DXF drawing 900×200 mm.
/// </summary>
public sealed class DxfExportService
{
    private const double CanvasHeight = 200.0;

    // DXF layer names
    private const string LayerTracks = "TRACKS";
    private const string LayerDevices = "DEVICES";
    private const string LayerLabels = "LABELS";
    private const string LayerConnections = "CONNECTIONS";
    private const string LayerIoPoints = "IO_POINTS";
    private const string LayerWrg = "WRG";
    private const string LayerGeraet = "GERAET";
    private const string LayerRegelung = "REGELUNG";
    private const string LayerSchaltschrank = "SCHALTSCHRANK";
    private const string LayerRahmen = "RAHMEN";
    private const string LayerSchriftfeld = "SCHRIFTFELD";

    // DXF color indices (AutoCAD Color Index)
    private const byte ColorWhite = 7;
    private const byte ColorBlack = 7; // ACI 7 = schwarz auf hellem Hintergrund (CAD-Standard "schwarz")
    private const byte ColorRed = 1;
    private const byte ColorYellow = 2;
    private const byte ColorGreen = 3;
    private const byte ColorCyan = 4;
    private const byte ColorBlue = 5;
    private const byte ColorMagenta = 6;
    private const byte ColorGray = 8;

    // Medien-Farben als echte RGB-Werte (group 420 / TrueColor) — exakt wie im Schema am Bildschirm,
    // damit die Spuren im DXF die "richtigen" Farben tragen (ACI-Index nur als Fallback).
    private const int RgbAul = Config.LuftartFarben.Aussenluft;
    private const int RgbAbl = Config.LuftartFarben.Abluft;
    private const int RgbZul = Config.LuftartFarben.Zuluft;
    private const int RgbFol = Config.LuftartFarben.Fortluft;
    private const int RgbTrack = 0x444444; // neutrale Spur (ohne WRG / unidirektional)
    private const int RgbSensor = 0xE8820C; // MSRL-Fühler – orange (wie am Bildschirm)
    private const byte ColorOrange = 30;    // ACI-Fallback orange

    // ── Korridor-Routing der Schaltschrank-Abgänge ────────────────────────
    private const double MinKorridorBreite = 16.0;        // schmalere freie Spalten verwerfen (Linien würden Apparatkanten streifen)
    private const double KorridorMergeToleranz = 2.0;     // benachbarte Apparate-X-Intervalle zusammenfassen
    private const double KorridorInnenrand = 3.0;         // Drops nicht direkt an die Korridorkante legen
    private const double SchaltschrankDropStagger = 5.0;  // parallele Drops im selben Korridor gegeneinander versetzen

    public void Export(SchemaViewModel vm, string filePath) => Export(vm, filePath, null);

    public void Export(SchemaViewModel vm, string filePath, SchemaDxfMeta? meta)
    {
        var file = new DxfFile();
        file.Header.Version = DxfAcadVersion.R2010;

        // Create layers
        EnsureLayer(file, LayerTracks, ColorWhite);
        EnsureLayer(file, LayerDevices, ColorBlack); // Apparate-Linien schwarz
        EnsureLayer(file, LayerLabels, ColorGreen);
        EnsureLayer(file, LayerConnections, ColorYellow);
        EnsureLayer(file, LayerIoPoints, ColorMagenta);
        EnsureLayer(file, LayerWrg, ColorBlack); // WRG-Körper schwarz wie ein Apparat (Medien-Farbe nur auf den Spuren)
        EnsureLayer(file, LayerGeraet, ColorGray);
        EnsureLayer(file, LayerRegelung, ColorCyan);
        EnsureLayer(file, LayerSchaltschrank, ColorGray);
        EnsureLayer(file, LayerRahmen, ColorWhite);
        EnsureLayer(file, LayerSchriftfeld, ColorWhite);

        ApplyLayerLineWeights(file); // Linienstärken pro Layer

        // Apparate pro Medium durchnummerieren (für Apparat-Label + Legende).
        var numbering = BuildDeviceNumbering(vm);

        ExportTracks(file, vm);
        ExportSpurLabels(file, vm);                 // Medium-Kürzel an den Spur-Enden
        ExportGeraetRahmen(file, vm);               // hinter den Symbolen
        ExportDevices(file, vm, numbering);
        ExportLegend(file, vm, numbering);
        ExportUmluftLinks(file, vm);
        ExportRoomLinks(file, vm);
        ExportIoPoints(file, vm);
        if (vm.WrgEnabled) ExportWrg(file, vm);
        ExportRegelkreise(file, vm);                // Regler-Knoten + Signallinien
        ExportSchaltschrank(file, vm);              // DDC-Kasten + IO-Anbindung
        ExportMedienLegende(file, vm);                  // Farb-Legende der Medien
        ExportSchriftfeld(file, meta);              // Titelblock
        ExportZeichnungsrahmen(file);               // ZULETZT — umschliesst alles

        // Save
        using var stream = File.Create(filePath);
        file.Save(stream);
    }

    /// <summary>Flip Y: WPF has Y-down, DXF has Y-up.</summary>
    private static double FlipY(double wpfY) => CanvasHeight - wpfY;

    private static void EnsureLayer(DxfFile file, string name, byte colorIndex)
    {
        if (file.Layers.All(l => l.Name != name))
        {
            file.Layers.Add(new DxfLayer(name)
            {
                Color = DxfColor.FromIndex(colorIndex),
            });
        }
    }

    private static void ExportTracks(DxfFile file, SchemaViewModel vm)
    {
        if (vm.IsUnidirectional)
        {
            // Unidirektional: EINE durchgehende Spur (y=100), neutral grau wie am Bildschirm.
            AddTrackLineWithGaps(file, 15, 1275, 100, RgbTrack, ColorGray, vm);
            return;
        }

        if (vm.WrgEnabled)
        {
            // WRG aktiv: 4 medienfarbige Spursegmente (Farben/Logik wie im Schema).
            var wrgX = vm.WrgX;
            var wrgXR = vm.WrgX + vm.WrgWidth;
            bool platte = vm.WrgIsCrossed; // Plattentauscher = gekreuzt

            // Oben links: immer AUL (grün)
            AddTrackLineWithGaps(file, 15, wrgX, 50, RgbAul, ColorGreen, vm);
            // Oben rechts: Platte→ABL, Rotor/KVS→ZUL
            AddTrackLineWithGaps(file, wrgXR, 1275, 50, platte ? RgbAbl : RgbZul, platte ? ColorYellow : ColorRed, vm);
            // Unten links: immer FOL (braun)
            AddTrackLineWithGaps(file, 15, wrgX, 150, RgbFol, (byte)30, vm);
            // Unten rechts: Platte→ZUL, Rotor/KVS→ABL
            AddTrackLineWithGaps(file, wrgXR, 1275, 150, platte ? RgbZul : RgbAbl, platte ? ColorRed : ColorYellow, vm);
        }
        else
        {
            // Ohne WRG: zwei neutrale Spuren (wie die grauen Basis-Linien am Bildschirm).
            AddTrackLineWithGaps(file, 15, 1275, 50, RgbTrack, ColorGray, vm);
            AddTrackLineWithGaps(file, 15, 1275, 150, RgbTrack, ColorGray, vm);
        }
    }

    /// <summary>
    /// Zeichnet eine Spurlinie von x1..x2 (bei wpfY), aber UNTERBROCHEN dort, wo Apparate auf
    /// dieser Spur sitzen — so läuft die Linie nicht mehr sichtbar unter/durch die Symbole
    /// (am Bildschirm verdeckt das die weisse Symbolfüllung, im DXF gibt es die nicht).
    /// </summary>
    private static void AddTrackLineWithGaps(DxfFile file, double x1, double x2, double wpfY, int rgb, byte aci, SchemaViewModel vm)
    {
        const double yTol = 8.0; // Geräte, deren vertikale Mitte auf dieser Spur liegt
        var obstacles = vm.Devices
            .Where(d => d.Typ != ApparatTyp.UmluftAbgriff)
            .Where(d => Math.Abs((d.Y + d.Height / 2.0) - wpfY) <= yTol)
            .Select(d => (Start: d.X, End: d.X + d.Width))
            .Where(o => o.End > x1 && o.Start < x2)
            .OrderBy(o => o.Start)
            .ToList();

        double cursor = x1;
        foreach (var o in obstacles)
        {
            double gapStart = Math.Max(x1, o.Start);
            if (gapStart > cursor)
                AddTrackSegment(file, cursor, gapStart, wpfY, rgb, aci);
            cursor = Math.Max(cursor, Math.Min(x2, o.End));
        }
        if (cursor < x2)
            AddTrackSegment(file, cursor, x2, wpfY, rgb, aci);
    }

    private static void AddTrackSegment(DxfFile file, double x1, double x2, double wpfY, int rgb, byte aci)
    {
        if (x2 - x1 < 0.5) return;
        file.Entities.Add(new DxfLine(
            new DxfPoint(x1, FlipY(wpfY), 0),
            new DxfPoint(x2, FlipY(wpfY), 0))
        {
            Layer = LayerTracks,
            Color = DxfColor.FromIndex(aci), // Fallback für Viewer ohne TrueColor
            Color24Bit = rgb,                // exakte Medienfarbe (group 420)
        });
    }

    private static void ExportDevices(DxfFile file, SchemaViewModel vm, Dictionary<int, int> numbering)
    {
        // Each device is rendered as direct DXF primitives (lines, arcs, polylines).
        // Outer device frames for Leerteil and Geraet are part of their symbol geometry (see HvacSymbolGeometry).
        foreach (var dev in vm.Devices)
        {
            if (dev.Typ == ApparatTyp.UmluftAbgriff) continue; // internal, not shown

            var h = dev.Height;

            // Abluft-/Fortluft-Apparate sind im Schema horizontal gespiegelt (IsFlowReversed) →
            // im DXF ebenso spiegeln.
            AddRenderedDeviceSymbol(file, dev.Typ, dev.Bauart, dev.X, dev.Y, dev.Width, dev.Height,
                dev.IsFlowReversed, dev.SymbolStehtKopf);

            // Apparat-Label: Nummer + Kurzname (z. B. „3 LE"), zentriert unter dem Apparat;
            // alle Details stehen in der Legende.
            if (numbering.TryGetValue(dev.Id, out var nr))
            {
                var lblPt = new DxfPoint(dev.X + dev.Width / 2.0, FlipY(dev.Y + h + 6), 0);
                file.Entities.Add(new DxfText(lblPt, 3.0 /* mm */, $"{nr} {dev.TypShort}")
                {
                    Layer = LayerLabels,
                    HorizontalTextJustification = DxfHorizontalTextJustification.Center,
                    SecondAlignmentPoint = lblPt,
                });
            }
        }
    }

    /// <summary>
    /// Nummeriert die Apparate (ohne internen UmluftAbgriff) durch: gruppiert pro Medium in fester
    /// Reihenfolge (Aussenluft, Zuluft, Abluft, Fortluft), innerhalb jeder Gruppe links→rechts (X).
    /// </summary>
    private static Dictionary<int, int> BuildDeviceNumbering(SchemaViewModel vm)
    {
        var order = new[] { Medium.Aussenluft, Medium.Zuluft, Medium.Abluft, Medium.Fortluft };
        var rank = new Dictionary<Medium, int>();
        for (int i = 0; i < order.Length; i++) rank[order[i]] = i;

        var result = new Dictionary<int, int>();
        int n = 1;
        foreach (var dev in vm.Devices
            .Where(d => d.Typ != ApparatTyp.UmluftAbgriff)
            .OrderBy(d => rank.TryGetValue(d.Medium, out var r) ? r : 99)
            .ThenBy(d => d.X))
        {
            result[dev.Id] = n++;
        }
        return result;
    }

    /// <summary>
    /// Zeichnet den Gerät-Rahmen (Luftaufbereitungsgerät) als dunkelgraues Rechteck — nur wenn am
    /// Bildschirm sichtbar und gesetzt.
    /// </summary>
    private static void ExportGeraetRahmen(DxfFile file, SchemaViewModel vm)
    {
        if (!vm.GeraetRahmenVisible || vm.GeraetWidth <= 0) return;

        double x1 = vm.GeraetX;
        double x2 = vm.GeraetX + vm.GeraetWidth;
        double y1 = FlipY(vm.GeraetY);
        double y2 = FlipY(vm.GeraetY + vm.GeraetHeight);

        var corners = new[]
        {
            (new DxfPoint(x1, y1, 0), new DxfPoint(x2, y1, 0)),
            (new DxfPoint(x2, y1, 0), new DxfPoint(x2, y2, 0)),
            (new DxfPoint(x2, y2, 0), new DxfPoint(x1, y2, 0)),
            (new DxfPoint(x1, y2, 0), new DxfPoint(x1, y1, 0)),
        };
        foreach (var (a, b) in corners)
        {
            file.Entities.Add(new DxfLine(a, b)
            {
                Layer = LayerGeraet,
                Color = DxfColor.FromIndex(ColorGray),
                Color24Bit = 0x4A4F55, // dunkelgrau wie am Bildschirm
            });
        }

        // Titel oben-links am Rahmen.
        file.Entities.Add(new DxfText(
            new DxfPoint(vm.GeraetX + 4, FlipY(vm.GeraetY + 9), 0),
            3.0,
            "Luftaufbereitungsgerät")
        {
            Layer = LayerLabels,
        });
    }

    /// <summary>
    /// Apparate-Legende links neben dem Gerät-Rahmen: Überschrift + je Apparat eine Zeile
    /// „Nr  BlockLabel  Kennwerte", in Nummern-Reihenfolge nach unten gestapelt.
    /// </summary>
    private static void ExportLegend(DxfFile file, SchemaViewModel vm, Dictionary<int, int> numbering)
    {
        var devices = vm.Devices
            .Where(d => d.Typ != ApparatTyp.UmluftAbgriff && numbering.ContainsKey(d.Id))
            .OrderBy(d => numbering[d.Id])
            .ToList();
        if (devices.Count == 0) return;

        const double textHeight = 3.0;
        const double lineH = 5.0;     // Zeilenhöhe INNERHALB eines Eintrags
        const double entryGap = 2.5;  // zusätzlicher Abstand ZWISCHEN Apparaten
        const double legendWidth = 220.0;
        const double margin = 14.0;

        // Eigene Spalte LINKS neben dem Gerät-Rahmen (eigener Rand, darf negativ sein — der
        // Zeichnungsrahmen umschliesst sie; so überlagert sie nie das Gehäuse).
        double anchorX = vm.GeraetWidth > 0 ? vm.GeraetX : 0;
        double topWpfY = vm.GeraetWidth > 0 ? vm.GeraetY : 0;
        double leftX = anchorX - margin - legendWidth;
        double indentX = leftX + 10;
        const double headerH = textHeight + 0.5;

        file.Entities.Add(new DxfText(
            new DxfPoint(leftX, FlipY(topWpfY), 0), headerH, "Legende")
        { Layer = LayerLabels });

        // y läuft pro tatsächlicher Textzeile weiter → variable Eintragshöhe, keine Überschneidung
        // (ParamsSummary kann mehrzeilig sein, z. B. Luftkühler mit 3 Kennwert-Zeilen).
        double y = topWpfY + lineH + 3;
        foreach (var dev in devices)
        {
            // Kopfzeile: Nummer + Apparatname.
            file.Entities.Add(new DxfText(
                new DxfPoint(leftX, FlipY(y), 0), textHeight, $"{numbering[dev.Id]}  {dev.BlockLabel}")
            { Layer = LayerLabels });
            y += lineH;

            // Kennwerte: jede Zeile EINZELN, eingerückt.
            if (!string.IsNullOrWhiteSpace(dev.ParamsSummary))
            {
                foreach (var pl in dev.ParamsSummary.Split('\n'))
                {
                    if (string.IsNullOrWhiteSpace(pl)) continue;
                    file.Entities.Add(new DxfText(
                        new DxfPoint(indentX, FlipY(y), 0), textHeight - 0.4, pl.Trim())
                    { Layer = LayerLabels });
                    y += lineH;
                }
            }

            y += entryGap;
        }
    }

    private static void AddRenderedDeviceSymbol(
    DxfFile file,
    ApparatTyp typ,
    string? bauart,
    double x,
    double y,
    double width,
    double height,
    bool flip = false,
    bool kopf = false)
    {
        var symbol = HvacSymbolGeometry.GetSymbol(typ, bauart);
        int before = file.Entities.Count;
        RenderSymbolEntities(file, symbol, new Rect(x, y, width, height), LayerDevices);

        if (flip)
        {
            double cx = x + width / 2.0; // Spiegelachse = Symbol-Mitte (wie ScaleTransform(-1,1) am Bildschirm)
            for (int i = before; i < file.Entities.Count; i++)
                MirrorEntityX(file.Entities[i], cx);
        }

        if (kopf)
        {
            double cy = FlipY(y + height / 2.0); // wie ScaleTransform(1,-1) am Bildschirm
            for (int i = before; i < file.Entities.Count; i++)
                MirrorEntityY(file.Entities[i], cy);
        }
    }

    /// <summary>Spiegelt eine DXF-Entity vertikal an der Achse y = <paramref name="cy"/>.</summary>
    private static void MirrorEntityY(DxfEntity entity, double cy)
    {
        static DxfPoint MyP(DxfPoint p, double c) => new(p.X, 2 * c - p.Y, p.Z);

        switch (entity)
        {
            case DxfLine l:
                l.P1 = MyP(l.P1, cy);
                l.P2 = MyP(l.P2, cy);
                break;
            case DxfArc a: // vor DxfCircle, siehe MirrorEntityX
                a.Center = MyP(a.Center, cy);
                // Winkel α → −α, die Durchlaufrichtung dreht: Start und Ende tauschen.
                (a.StartAngle, a.EndAngle) = (-a.EndAngle, -a.StartAngle);
                break;
            case DxfCircle c:
                c.Center = MyP(c.Center, cy);
                break;
            case DxfEllipse el:
                el.Center = MyP(el.Center, cy);
                el.MajorAxis = new DxfVector(el.MajorAxis.X, -el.MajorAxis.Y, el.MajorAxis.Z);
                break;
            case DxfText txt:
                txt.Location = MyP(txt.Location, cy);
                txt.SecondAlignmentPoint = MyP(txt.SecondAlignmentPoint, cy);
                break;
        }
    }

    /// <summary>Spiegelt eine DXF-Entity horizontal an der Achse x = <paramref name="cx"/>.</summary>
    private static void MirrorEntityX(DxfEntity entity, double cx)
    {
        static double Mx(double x, double c) => 2 * c - x;
        static DxfPoint MxP(DxfPoint p, double c) => new(Mx(p.X, c), p.Y, p.Z);

        switch (entity)
        {
            case DxfLine l:
                l.P1 = MxP(l.P1, cx);
                l.P2 = MxP(l.P2, cx);
                break;
            case DxfArc a: // DxfArc leitet von DxfCircle ab → vor DxfCircle behandeln
                a.Center = MxP(a.Center, cx);
                // Horizontale Spiegelung: Winkel α → 180−α, Durchlaufrichtung dreht (CCW→CW),
                // daher Start/Ende tauschen.
                (a.StartAngle, a.EndAngle) = (180 - a.EndAngle, 180 - a.StartAngle);
                break;
            case DxfCircle c:
                c.Center = MxP(c.Center, cx);
                break;
            case DxfEllipse el:
                el.Center = MxP(el.Center, cx);
                el.MajorAxis = new DxfVector(-el.MajorAxis.X, el.MajorAxis.Y, el.MajorAxis.Z);
                break;
            case DxfText txt:
                txt.Location = MxP(txt.Location, cx);
                txt.SecondAlignmentPoint = MxP(txt.SecondAlignmentPoint, cx);
                break;
        }
    }

    /// <summary>
    /// Rendert eine <see cref="HvacSymbolData"/> (weiße Füllung, Linien, Bögen, Polylinien, Text)
    /// als DXF-Entities auf den angegebenen Layer. Geteilt von Apparate- und IO-/MSRL-Export.
    /// </summary>
    private static void RenderSymbolEntities(DxfFile file, HvacSymbolData symbol, Rect targetRect, string layer)
    {
        // Hinweis: Die weiße Hintergrundfüllung (RequiresBackgroundFill) ist nur eine
        // Bildschirm-Hilfe (verdeckt die Track-Linie). Im DXF wurde sie früher als
        // geschlossene Polylinie exportiert → sichtbares Quadrat um Ventilator/MSRL-Symbole.
        // Daher im DXF NICHT mehr ausgeben.

        // Linien rendern
        foreach (var line in HvacSymbolRenderer.TransformLines(symbol, targetRect))
        {
            file.Entities.Add(new DxfLine(
                new DxfPoint(line.Start.X, FlipY(line.Start.Y), 0),
                new DxfPoint(line.End.X, FlipY(line.End.Y), 0))
            {
                Layer = layer,
            });
        }

        // Bögen rendern
        foreach (var arc in HvacSymbolRenderer.TransformArcs(symbol, targetRect))
        {
            if (Math.Abs(arc.SweepAngleDeg - 360) < 0.01)
            {
                var cx = arc.Center.X;
                var cy = FlipY(arc.Center.Y);
                var rx = arc.RadiusX;
                var ry = arc.RadiusY;

                if (rx <= 0 || ry <= 0)
                    continue;

                if (Math.Abs(rx - ry) < 0.5)
                {
                    file.Entities.Add(new DxfCircle(
                        new DxfPoint(cx, cy, 0), rx)
                    {
                        Layer = layer,
                    });
                }
                else
                {
                    if (rx >= ry)
                    {
                        file.Entities.Add(new DxfEllipse(
                            new DxfPoint(cx, cy, 0),
                            new DxfVector(rx, 0, 0),
                            ry / rx)
                        {
                            StartParameter = 0,
                            EndParameter = Math.PI * 2,
                            Layer = layer,
                        });
                    }
                    else
                    {
                        file.Entities.Add(new DxfEllipse(
                            new DxfPoint(cx, cy, 0),
                            new DxfVector(0, ry, 0),
                            rx / ry)
                        {
                            StartParameter = 0,
                            EndParameter = Math.PI * 2,
                            Layer = layer,
                        });
                    }
                }
            }
            else
            {
                var cx = arc.Center.X;
                var cy = FlipY(arc.Center.Y);
                var rx = arc.RadiusX;

                // WPF Y-down -> DXF Y-up
                var startAngle = -arc.StartAngleDeg;
                var endAngle = -(arc.StartAngleDeg + arc.SweepAngleDeg);

                if (endAngle < startAngle)
                    (startAngle, endAngle) = (endAngle, startAngle);

                file.Entities.Add(new DxfArc(
                    new DxfPoint(cx, cy, 0), rx, startAngle, endAngle)
                {
                    Layer = layer,
                });
            }
        }

        // Polylinen rendern
        foreach (var poly in HvacSymbolRenderer.TransformPolylines(symbol, targetRect))
        {
            if (poly.Points.Count < 2)
                continue;

            for (int i = 0; i < poly.Points.Count - 1; i++)
            {
                file.Entities.Add(new DxfLine(
                    new DxfPoint(poly.Points[i].X, FlipY(poly.Points[i].Y), 0),
                    new DxfPoint(poly.Points[i + 1].X, FlipY(poly.Points[i + 1].Y), 0))
                {
                    Layer = layer,
                });
            }

            if (poly.Closed)
            {
                int last = poly.Points.Count - 1;
                file.Entities.Add(new DxfLine(
                    new DxfPoint(poly.Points[last].X, FlipY(poly.Points[last].Y), 0),
                    new DxfPoint(poly.Points[0].X, FlipY(poly.Points[0].Y), 0))
                {
                    Layer = layer,
                });
            }
        }

        // Beschriftungen der Symbole (z. B. Fühler-Buchstaben).
        // WICHTIG: Die Symboltexte sind oben-links verankert (Einfügepunkt = obere-linke Ecke),
        // damit das Label im Kreis mittig sitzt. Früher wurde der Text im DXF entsprechend TOP
        // ausgerichtet → er saß vertikal VIEL ZU HOCH (Oberkante am Einfügepunkt). Jetzt wird er
        // — wie am Bildschirm — auf die MITTE der Textbox zentriert (Center/Middle).
        foreach (var t in HvacSymbolRenderer.TransformTexts(symbol, targetRect))
        {
            if (string.IsNullOrEmpty(t.Text) || t.Height <= 0.5)
                continue;

            // Horizontal: linksbündig am Einfügepunkt (so war die Lage gut). Vertikal: Box-Mitte
            // plus eine halbe Texthöhe tiefer (User-Feedback: Text saß immer noch zu hoch).
            double cy = t.Position.Y + AnchorRowFactor(t.Anchor) * t.Height + 0.5 * t.Height;
            var alignPt = new DxfPoint(t.Position.X, FlipY(cy), 0);

            file.Entities.Add(new DxfText(alignPt, t.Height, t.Text)
            {
                Layer = layer,
                HorizontalTextJustification = DxfHorizontalTextJustification.Left,
                VerticalTextJustification = DxfVerticalTextJustification.Middle,
                SecondAlignmentPoint = alignPt,
            });
        }
    }

    // Einfügepunkt → Box-Mitte-Y (Y nach unten); der Y-Flip erfolgt erst danach.
    private static double AnchorRowFactor(SymbolTextAnchor a) => a switch
    {
        SymbolTextAnchor.TopLeft or SymbolTextAnchor.TopCenter or SymbolTextAnchor.TopRight => 0.5,
        SymbolTextAnchor.BottomLeft or SymbolTextAnchor.BottomCenter or SymbolTextAnchor.BottomRight => -0.5,
        _ => 0.0,
    };

    private static void ExportUmluftLinks(DxfFile file, SchemaViewModel vm)
    {
        foreach (var link in vm.UmluftLinks)
        {
            // Im DXF füllt das Symbol den Apparat ohne Rand. Die Linie setzt an derselben Klappe
            // an wie im Schema.
            var (x, y1, y2) = (link.X1, link.Y1, link.Y2);
            if (vm.Devices.FirstOrDefault(d => d.Typ == ApparatTyp.Mischbox && d.LinkId == link.LinkId) is { } mischbox)
                (x, y1, y2) = vm.UmluftLinie(mischbox, symbolRand: 0);

            var line = new DxfLine(
                new DxfPoint(x, FlipY(y1), 0),
                new DxfPoint(x, FlipY(y2), 0))
            {
                Layer = LayerConnections,
                Color = DxfColor.FromIndex(ColorYellow),
            };
            file.Entities.Add(line);
        }
    }

    private static void ExportRoomLinks(DxfFile file, SchemaViewModel vm)
    {
        foreach (var link in vm.RoomLinks)
        {
            var cx = link.X + SchemaViewModel.RoomLinkWidth / 2.0; // Mitte der Marke am Bildschirm
            var cy = FlipY(link.Y);

            // Arrow symbol (small triangle)
            bool isZuluft = link.Medium == Medium.Zuluft;
            double arrowSize = 6;

            if (isZuluft)
            {
                // Arrow pointing down (into room)
                file.Entities.Add(new DxfLine(
                    new DxfPoint(cx, cy, 0),
                    new DxfPoint(cx, cy - arrowSize, 0))
                { Layer = LayerConnections });
                file.Entities.Add(new DxfLine(
                    new DxfPoint(cx - 3, cy - arrowSize + 3, 0),
                    new DxfPoint(cx, cy - arrowSize, 0))
                { Layer = LayerConnections });
                file.Entities.Add(new DxfLine(
                    new DxfPoint(cx + 3, cy - arrowSize + 3, 0),
                    new DxfPoint(cx, cy - arrowSize, 0))
                { Layer = LayerConnections });
            }
            else
            {
                // Arrow pointing up (from room)
                file.Entities.Add(new DxfLine(
                    new DxfPoint(cx, cy, 0),
                    new DxfPoint(cx, cy + arrowSize, 0))
                { Layer = LayerConnections });
                file.Entities.Add(new DxfLine(
                    new DxfPoint(cx - 3, cy + arrowSize - 3, 0),
                    new DxfPoint(cx, cy + arrowSize, 0))
                { Layer = LayerConnections });
                file.Entities.Add(new DxfLine(
                    new DxfPoint(cx + 3, cy + arrowSize - 3, 0),
                    new DxfPoint(cx, cy + arrowSize, 0))
                { Layer = LayerConnections });
            }

            // Room name label
            if (!string.IsNullOrWhiteSpace(link.DisplayName))
            {
                file.Entities.Add(new DxfText(
                    new DxfPoint(cx + 5, cy, 0),
                    2.5,
                    link.DisplayName)
                {
                    Layer = LayerLabels,
                });
            }
        }
    }

    private static void ExportIoPoints(DxfFile file, SchemaViewModel vm)
    {
        foreach (var io in vm.IoPoints)
        {
            // Allgemeine DDC-Funktionen werden NICHT als Feld-IO gezeichnet — sie stehen im Schaltschrank.
            if (io.IsSchaltschrankFunktion) continue;

            // MSRL-Symbol (Fühler/Wächter/Antrieb), sonst Box + Kürzel.
            // GetRenderSymbol liefert auch die gespreizte ∏-Variante des Δp-Wächters (über dem Apparat).
            var symbol = io.GetRenderSymbol();
            if (symbol is not null)
            {
                int before = file.Entities.Count;
                RenderSymbolEntities(file, symbol,
                    new Rect(io.CanvasLeft, io.CanvasTop, io.RenderWidth, io.RenderHeight),
                    LayerIoPoints);

                // Fühler orange einfärben (keine weisse Füllung wird ohnehin exportiert);
                // Motoren/Aktoren bleiben unverändert (Layer-Farbe).
                if (io.IsSensor)
                {
                    for (int i = before; i < file.Entities.Count; i++)
                    {
                        file.Entities[i].Color = DxfColor.FromIndex(ColorOrange);
                        file.Entities[i].Color24Bit = RgbSensor;
                    }
                }
                continue;
            }

            // Digitale Funktion ohne Glyph: Box + Kürzel.
            var x = io.CanvasLeft;
            var y = FlipY(io.CanvasTop);
            var w = io.RenderWidth;
            var h = io.RenderHeight;

            AddRectangle(file, x, y, x + w, y - h, LayerIoPoints);
            file.Entities.Add(new DxfText(
                new DxfPoint(x + 2, y - h + 2, 0),
                2.5,
                io.Symbol)
            {
                Layer = LayerIoPoints,
            });
        }
    }

    private static void ExportWrg(DxfFile file, SchemaViewModel vm)
    {
        // KVS: zwei Register (je Strang) + einfacher Vor-/Rücklauf der Sole im Gegenstrom.
        // Rot (warm) rechts, blau (kalt) links, ohne Pumpenkreis — analog zur Schema-Darstellung.
        if (vm.SelectedWrgTyp == WrgTyp.KVS)
        {
            var coil = HvacSymbolGeometry.GetWrgSymbol(WrgTyp.KVS);
            double third = vm.WrgHeight / 3.0;
            RenderSymbolEntities(file, coil, new Rect(vm.WrgX, vm.WrgY, vm.WrgWidth, third), LayerWrg);
            RenderSymbolEntities(file, coil, new Rect(vm.WrgX, vm.WrgY + 2 * third, vm.WrgWidth, third), LayerWrg);

            double cxk = vm.WrgX + vm.WrgWidth / 2.0;
            double yLoopTop = FlipY(vm.WrgY + third);
            double yLoopBot = FlipY(vm.WrgY + 2 * third);
            const double rohr = SchemaViewModel.KvsRohrAbstand;
            file.Entities.Add(new DxfLine(
                new DxfPoint(cxk - rohr, yLoopTop, 0),
                new DxfPoint(cxk - rohr, yLoopBot, 0))
            { Layer = LayerWrg, Color = DxfColor.FromIndex(ColorBlue) }); // Rücklauf (kalt) links
            file.Entities.Add(new DxfLine(
                new DxfPoint(cxk + rohr, yLoopTop, 0),
                new DxfPoint(cxk + rohr, yLoopBot, 0))
            { Layer = LayerWrg, Color = DxfColor.FromIndex(ColorRed) }); // Vorlauf (warm) rechts
            return;
        }

        var x1 = vm.WrgX;
        var y1Top = FlipY(vm.WrgY);
        var x2 = x1 + vm.WrgWidth;
        var y1Bot = FlipY(vm.WrgY + vm.WrgHeight);

        // Render WRG symbol via shared geometry pipeline
        var wrgSymbol = HvacSymbolGeometry.GetWrgSymbol(vm.SelectedWrgTyp);
        var targetRect = new Rect(vm.WrgX, vm.WrgY, vm.WrgWidth, vm.WrgHeight);

        // WRG-Körper über die gemeinsame Pipeline (ByLayer = schwarz wie ein Apparat); die Medien-
        // Spuren tragen die Farbe, nicht das Tauscher-Symbol selbst.
        RenderSymbolEntities(file, wrgSymbol, targetRect, LayerWrg);

        // Titel unter dem Tauscher; darüber stehen Antrieb und Δp-Wächter.
        if (!string.IsNullOrWhiteSpace(vm.WrgTitle))
        {
            file.Entities.Add(new DxfText(
                new DxfPoint(x1, y1Bot - 7, 0),
                3.0,
                vm.WrgTitle)
            {
                Layer = LayerLabels,
            });
        }
    }

    // Rechteck in WPF-/Logik-Koordinaten (Y wird gespiegelt).
    private static void AddRectWpf(DxfFile file, double x1, double wpfY1, double x2, double wpfY2, string layer)
        => AddRectangle(file, x1, FlipY(wpfY1), x2, FlipY(wpfY2), layer);

    // Linie in WPF-/Logik-Koordinaten (Y wird gespiegelt).
    private static void AddLineWpf(DxfFile file, double x1, double wpfY1, double x2, double wpfY2, string layer)
        => file.Entities.Add(new DxfLine(new DxfPoint(x1, FlipY(wpfY1), 0), new DxfPoint(x2, FlipY(wpfY2), 0)) { Layer = layer });

    private static void AddColoredText(DxfFile file, double x, double wpfY, double height, string text, string layer, int rgb, byte aci)
    {
        file.Entities.Add(new DxfText(new DxfPoint(x, FlipY(wpfY), 0), height, text)
        {
            Layer = layer,
            Color = DxfColor.FromIndex(aci),
            Color24Bit = rgb,
        });
    }

    private static void AddText(DxfFile file, double x, double wpfY, double height, string text, string layer)
        => file.Entities.Add(new DxfText(new DxfPoint(x, FlipY(wpfY), 0), height, text) { Layer = layer });

    // ── Linienstärken ─────────────────────────────────────────────────────
    private static void ApplyLayerLineWeights(DxfFile file)
    {
        void Set(string name, short lw100)
        {
            var layer = file.Layers.FirstOrDefault(l => l.Name == name);
            if (layer != null) layer.LineWeight = new DxfLineWeight { Value = lw100 };
        }
        Set(LayerDevices, 50);        // Apparate dick (0.50 mm)
        Set(LayerWrg, 35);
        Set(LayerTracks, 35);
        Set(LayerSchaltschrank, 35);
        Set(LayerRahmen, 50);
        Set(LayerGeraet, 25);
        Set(LayerRegelung, 25);
        Set(LayerSchriftfeld, 25);
        Set(LayerLabels, 18);         // Beschriftung dünn (0.18 mm)
        Set(LayerIoPoints, 18);
        Set(LayerConnections, 18);
    }

    // ── Medium-Kürzel an den Spur-Enden + Medien-Legende ──────────────────
    private static void ExportSpurLabels(DxfFile file, SchemaViewModel vm)
    {
        if (vm.IsUnidirectional || !vm.WrgEnabled) return; // nur die 4-farbige Spur-Variante beschriften

        bool platte = vm.WrgIsCrossed;
        const double leftX = 4, rightX = 1244, h = 4;
        // (Kürzel, x, wpfY(über der Linie), rgb, aci)
        AddColoredText(file, leftX, 45, h, "AUL", LayerLabels, RgbAul, ColorGreen);
        AddColoredText(file, rightX, 45, h, platte ? "ABL" : "ZUL", LayerLabels, platte ? RgbAbl : RgbZul, platte ? ColorYellow : ColorRed);
        AddColoredText(file, leftX, 145, h, "FOL", LayerLabels, RgbFol, (byte)30);
        AddColoredText(file, rightX, 145, h, platte ? "ZUL" : "ABL", LayerLabels, platte ? RgbZul : RgbAbl, platte ? ColorRed : ColorYellow);
    }

    private static void ExportMedienLegende(DxfFile file, SchemaViewModel vm)
    {
        // Farb-Legende oberhalb des Schemas (logisch negatives y), mittig — abseits der linken
        // Apparate-Legende (eigene linke Spalte) und der rechten Spur-/Sensorbereiche.
        double x = 540, lineLen = 24, h = 3.5;
        var rows = new (string Text, int Rgb, byte Aci)[]
        {
            ("Aussenluft", RgbAul, ColorGreen),
            ("Abluft", RgbAbl, ColorYellow),
            ("Zuluft", RgbZul, ColorRed),
            ("Fortluft", RgbFol, (byte)30),
        };
        double links = x - 6, rechts = x + lineLen + 75, oben = -100, unten = oben + 40;

        // Steht dort ein Regler oder eine Signallinie, rückt die Legende darüber.
        var belegt = vm.Regelkreise
            .Select(r => new Rect(r.ReglerLeft, r.ReglerTop, ReglerW, ReglerH))
            .Concat(vm.RegelkreisLinks.SelectMany(l => l.Points.Zip(l.Points.Skip(1), (a, b) => new Rect(a, b))))
            .Where(r => r.Right > links && r.Left < rechts && r.Bottom > oben && r.Top < unten)
            .ToList();
        if (belegt.Count > 0) oben = belegt.Min(r => r.Top) - 8 - (unten - oben);

        AddText(file, x, oben + 4, 4.0, "Medien", LayerLabels);
        double y = oben + 12;
        foreach (var (text, rgb, aci) in rows)
        {
            file.Entities.Add(new DxfLine(new DxfPoint(x, FlipY(y - 1), 0), new DxfPoint(x + lineLen, FlipY(y - 1), 0))
            { Layer = LayerLabels, Color = DxfColor.FromIndex(aci), Color24Bit = rgb });
            AddColoredText(file, x + lineLen + 5, y, h, text, LayerLabels, rgb, aci);
            y += 8;
        }

        // Rahmen um die Medien-Legende.
        AddRectWpf(file, links, oben, rechts, y - 4, LayerSchriftfeld);
    }

    // ── Regelkreise (Regler-Knoten + Signallinien) ────────────────────────
    private const double ReglerW = 48, ReglerH = 18;
    private static void ExportRegelkreise(DxfFile file, SchemaViewModel vm)
    {
        foreach (var link in vm.RegelkreisLinks)
        {
            byte aci = link.IstBegrenzer ? ColorRed : ColorCyan;
            for (int i = 0; i < link.Points.Count - 1; i++)
            {
                file.Entities.Add(new DxfLine(
                    new DxfPoint(link.Points[i].X, FlipY(link.Points[i].Y), 0),
                    new DxfPoint(link.Points[i + 1].X, FlipY(link.Points[i + 1].Y), 0))
                { Layer = LayerRegelung, Color = DxfColor.FromIndex(aci) });
            }
        }

        foreach (var node in vm.Regelkreise)
        {
            int before = file.Entities.Count;
            RenderSymbolEntities(file, node.ReglerSymbol,
                new Rect(node.ReglerLeft, node.ReglerTop, ReglerW, ReglerH), LayerRegelung);
            if (node.EingangRechts)
                for (int i = before; i < file.Entities.Count; i++)
                    MirrorEntityX(file.Entities[i], node.ReglerLeft + ReglerW / 2);

            // Kürzel neben dem Eingangs-Dreieck
            if (!string.IsNullOrWhiteSpace(node.Kuerzel))
                AddText(file, node.ReglerLeft + (node.EingangRechts ? 18 : 25), node.ReglerTop + 10.5, 3.0, node.Kuerzel, LayerRegelung);
        }
    }

    // ── Schaltschrank / DDC + IO-Anbindung ────────────────────────────────
    private static void ExportSchaltschrank(DxfFile file, SchemaViewModel vm)
    {
        var fieldIos = vm.IoPoints.Where(p => !p.IsSchaltschrankFunktion).ToList();
        var schaltFuncs = vm.IoPoints.Where(p => p.IsSchaltschrankFunktion).ToList();
        var devs = vm.Devices.Where(d => d.Typ != ApparatTyp.UmluftAbgriff).ToList();
        if (fieldIos.Count == 0 && schaltFuncs.Count == 0 && devs.Count == 0) return;

        double minX = double.MaxValue, maxX = double.MinValue;
        foreach (var d in devs) { minX = Math.Min(minX, d.X); maxX = Math.Max(maxX, d.X + d.Width); }
        foreach (var io in fieldIos) { minX = Math.Min(minX, io.CanvasLeft); maxX = Math.Max(maxX, io.CanvasLeft + io.RenderWidth); }
        if (maxX <= minX) return;

        const double boxTop = 235, rowH = 6;
        double boxBot = boxTop + Math.Max(27.0, 18 + schaltFuncs.Count * rowH);
        AddRectWpf(file, minX, boxTop, maxX, boxBot, LayerSchaltschrank);
        AddText(file, minX + 6, boxTop + 9, 4.0, "Schaltschrank / DDC", LayerSchaltschrank);

        // Allgemeine DDC-Funktionen als Klemmenliste IM Kasten.
        double yy = boxTop + 17;
        foreach (var f in schaltFuncs)
        {
            AddText(file, minX + 8, yy, 3.0, $"{f.Name}   {f.Funktion}", LayerSchaltschrank);
            yy += rowH;
        }

        // ── Korridor-Routing der Feld-IO-Abgänge ──────────────────────────
        // Statt fast senkrecht bei der Fühler-X (und nur ±gap um Apparate auszuweichen, was in der
        // dichten Kette IN den Apparaten landet), läuft jeder Abgang in den ihm NÄCHSTGELEGENEN
        // freien Korridor (NICHT gebündelt) und dort senkrecht runter — garantiert kollisionsfrei
        // über das Apparateband. Die waagrechte Strecke wird oberhalb des Bandes geführt.
        var occupied = BuildOccupiedIntervals(vm, devs);

        double domLeft = minX, domRight = maxX;
        if (vm.GeraetRahmenVisible && vm.GeraetWidth > 0)
        {
            domLeft = Math.Min(domLeft, vm.GeraetX);
            domRight = Math.Max(domRight, vm.GeraetX + vm.GeraetWidth);
        }
        var corridors = BuildFreeCorridors(occupied, domLeft, domRight);

        double boxCenter = (minX + maxX) / 2.0;

        // Pass 1: jedem Feld-IO seinen Korridor (Index) + Anker zuordnen.
        var routed = fieldIos
            .Select(io =>
            {
                var (ax, ay) = io.ConnectionAnchor();
                return (Io: io, Ax: ax, Ay: ay, Ci: ChooseCorridor(corridors, ax, boxCenter));
            })
            .ToList();

        // Pass 2: Drops im selben Korridor um SchaltschrankDropStagger gegeneinander versetzen,
        // damit sich parallele senkrechte Linien nicht exakt überdecken (innerhalb der Korridorgrenzen).
        var dropX = new Dictionary<IoPointViewModel, double>();
        foreach (var grp in routed.GroupBy(r => r.Ci))
        {
            var c = corridors[grp.Key];
            double mid = (c.Start + c.End) / 2.0;
            double innerL = c.Start + KorridorInnenrand;
            double innerR = c.End - KorridorInnenrand;
            var ordered = grp.OrderBy(r => r.Ax).ToList();
            int n = ordered.Count;
            for (int k = 0; k < n; k++)
            {
                double off = (k - (n - 1) / 2.0) * SchaltschrankDropStagger;
                dropX[ordered[k].Io] = Math.Clamp(mid + off, innerL, innerR);
            }
        }

        foreach (var r in routed)
        {
            double dx = dropX[r.Io];

            // Kopf-Stub: Aussenkante → kurzer waagrechter Jog (7) Richtung gewähltem Korridor.
            var (edge, lead) = r.Io.ConnectionLeadOut(dx);
            AddLineWpf(file, edge.X, edge.Y, lead.X, lead.Y, LayerSchaltschrank);

            // Waagrechte Strecke auf KOPFHÖHE zur Drop-X: die MSRL-Köpfe liegen im Spurband stets in
            // einer apparatefreien Höhe (über dem Band — Δp/Aktoren — oder im Zwischenraum der Spuren
            // bzw. ausserhalb des Gehäuses — Kanal-Fühler), daher kreuzt die Querführung keinen Apparat.
            // Der senkrechte Drop liegt per Korridor garantiert ausserhalb aller Apparate-X-Intervalle.
            double routeY = lead.Y;
            AddLineWpf(file, lead.X, routeY, dx, routeY, LayerSchaltschrank);  // waagrecht zur Korridor-Mitte
            AddLineWpf(file, dx, routeY, dx, boxTop, LayerSchaltschrank);      // senkrecht im Korridor runter
        }
    }

    /// <summary>
    /// Belegte X-Intervalle (Apparate-Bounding-X + WRG-Block), sortiert und benachbarte mit kleiner
    /// Toleranz (<see cref="KorridorMergeToleranz"/>) zusammengefasst. Basis für die freien Korridore.
    /// </summary>
    private static List<(double Start, double End)> BuildOccupiedIntervals(SchemaViewModel vm, List<DeviceViewModel> devs)
    {
        var raw = new List<(double Start, double End)>();
        foreach (var d in devs) raw.Add((d.X, d.X + d.Width));
        if (vm.WrgEnabled && vm.WrgWidth > 0) raw.Add((vm.WrgX, vm.WrgX + vm.WrgWidth));
        raw.Sort((a, b) => a.Start.CompareTo(b.Start));

        var merged = new List<(double Start, double End)>();
        foreach (var iv in raw)
        {
            if (merged.Count > 0 && iv.Start <= merged[^1].End + KorridorMergeToleranz)
                merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, iv.End));
            else
                merged.Add(iv);
        }
        return merged;
    }

    /// <summary>
    /// Freie Korridore = Komplement der belegten Intervalle innerhalb [<paramref name="left"/>,
    /// <paramref name="right"/>] (inkl. offenem Bereich links des ersten / rechts des letzten Apparats).
    /// Spalten schmaler als <see cref="MinKorridorBreite"/> werden verworfen (sonst streifen Linien
    /// Apparatkanten). Gibt es keinen breiten Korridor, wird der breiteste vorhandene (Notfall) bzw.
    /// die ganze Domäne zurückgegeben.
    /// </summary>
    private static List<(double Start, double End)> BuildFreeCorridors(
        List<(double Start, double End)> occupied, double left, double right)
    {
        var all = new List<(double Start, double End)>();
        double cursor = left;
        foreach (var iv in occupied)
        {
            if (iv.Start > cursor) all.Add((cursor, iv.Start));
            cursor = Math.Max(cursor, iv.End);
        }
        if (cursor < right) all.Add((cursor, right));

        var wide = all.Where(c => c.End - c.Start >= MinKorridorBreite).ToList();
        if (wide.Count > 0) return wide;
        if (all.Count > 0) return new() { all.OrderByDescending(c => c.End - c.Start).First() };
        return new() { (left, right) };
    }

    /// <summary>
    /// Wählt den Korridor für eine Anker-X: liegt der Anker bereits in einem freien Korridor, diesen;
    /// sonst den mit der geringsten waagrechten Distanz zur Korridor-Mitte. Bei Gleichstand die Seite
    /// Richtung Kastenmitte (<paramref name="boxCenter"/>) bevorzugen.
    /// </summary>
    private static int ChooseCorridor(List<(double Start, double End)> corridors, double anchorX, double boxCenter)
    {
        for (int i = 0; i < corridors.Count; i++)
            if (anchorX >= corridors[i].Start && anchorX <= corridors[i].End) return i;

        int best = 0;
        double bestDist = double.MaxValue, bestTie = double.MaxValue;
        for (int i = 0; i < corridors.Count; i++)
        {
            double mid = (corridors[i].Start + corridors[i].End) / 2.0;
            double dist = Math.Abs(mid - anchorX);
            double tie = Math.Abs(mid - boxCenter);
            if (dist < bestDist - 0.001 || (Math.Abs(dist - bestDist) <= 0.001 && tie < bestTie))
            {
                best = i; bestDist = dist; bestTie = tie;
            }
        }
        return best;
    }

    // ── Schriftfeld (Titelblock) ──────────────────────────────────────────
    private static void ExportSchriftfeld(DxfFile file, SchemaDxfMeta? meta)
    {
        if (meta is null) return;

        const double w = 320, rowH = 9;
        double x0 = 1300 - w;       // unten rechts
        double top = 280;           // logisch unterhalb des Schemas
        var rows = new (string Label, string? Value)[]
        {
            ("Projekt", meta.ProjektName),
            ("Anlage", meta.Anlage),
            ("Standort", meta.Standort),
            ("Bearbeiter", meta.Sachbearbeiter),
            ("Datum", meta.Datum),
            ("Massstab", meta.Massstab),
        };

        AddRectWpf(file, x0, top, x0 + w, top + rows.Length * rowH + 4, LayerSchriftfeld);
        double y = top + rowH;
        foreach (var (label, value) in rows)
        {
            AddText(file, x0 + 4, y, 3.0, $"{label}:  {(string.IsNullOrWhiteSpace(value) ? "—" : value)}", LayerSchriftfeld);
            y += rowH;
        }
    }

    // ── Zeichnungsrahmen (umschliesst alles) ──────────────────────────────
    private static void ExportZeichnungsrahmen(DxfFile file)
    {
        if (file.Entities.Count == 0) return;
        var (minX, minY, maxX, maxY) = ComputeExtents(file);
        if (maxX <= minX || maxY <= minY) return;
        const double m = 25;
        AddRectangle(file, minX - m, minY - m, maxX + m, maxY + m, LayerRahmen);
    }

    private static (double minX, double minY, double maxX, double maxY) ComputeExtents(DxfFile file)
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        void U(double x, double y) { if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; }
        foreach (var e in file.Entities)
        {
            switch (e)
            {
                case DxfLine l: U(l.P1.X, l.P1.Y); U(l.P2.X, l.P2.Y); break;
                case DxfArc a: U(a.Center.X - a.Radius, a.Center.Y - a.Radius); U(a.Center.X + a.Radius, a.Center.Y + a.Radius); break;
                case DxfCircle c: U(c.Center.X - c.Radius, c.Center.Y - c.Radius); U(c.Center.X + c.Radius, c.Center.Y + c.Radius); break;
                case DxfEllipse el:
                    double rx = Math.Sqrt(el.MajorAxis.X * el.MajorAxis.X + el.MajorAxis.Y * el.MajorAxis.Y);
                    U(el.Center.X - rx, el.Center.Y - rx); U(el.Center.X + rx, el.Center.Y + rx); break;
                case DxfText t: U(t.Location.X, t.Location.Y); break;
            }
        }
        return (minX, minY, maxX, maxY);
    }

    private static void AddRectangle(DxfFile file, double x1, double y1, double x2, double y2, string layer)
    {
        file.Entities.Add(new DxfLine(new DxfPoint(x1, y1, 0), new DxfPoint(x2, y1, 0)) { Layer = layer });
        file.Entities.Add(new DxfLine(new DxfPoint(x2, y1, 0), new DxfPoint(x2, y2, 0)) { Layer = layer });
        file.Entities.Add(new DxfLine(new DxfPoint(x2, y2, 0), new DxfPoint(x1, y2, 0)) { Layer = layer });
        file.Entities.Add(new DxfLine(new DxfPoint(x1, y2, 0), new DxfPoint(x1, y1, 0)) { Layer = layer });
    }
}
