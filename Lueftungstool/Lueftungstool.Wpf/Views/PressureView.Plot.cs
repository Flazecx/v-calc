using System;
using System.Collections.Generic;
using System.Linq;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using OxyPlot;
using OxyPlot.Annotations;
using OxyPlot.Axes;
using OxyPlot.Series;

namespace Lueftungstool.Wpf.Views;

/// <summary>
/// Druckverlauf-Diagramm (OxyPlot): Verlauf des statischen Drucks entlang
/// der Apparatekette — ersetzt die frühere Hand-Zeichnung auf einem Canvas.
/// Optik folgt der CAD-Identität: Papierfläche, Tusche-Achsen, Mono-Ticks,
/// gestrichelte Gitterlinien, Über-/Unterdruck als zweifarbige Füllung.
/// </summary>
public partial class PressureView
{
    // Tusche/Papier-Palette — bewusst theme-unabhängig: ein technisches
    // Zeichnungsblatt bleibt auch im Dark-Theme hell (wie im CAD).
    private static readonly OxyColor PaperBg  = OxyColor.FromRgb(0xFA, 0xFA, 0xF7);
    private static readonly OxyColor InkAxis  = OxyColor.FromRgb(0x22, 0x27, 0x2E);
    private static readonly OxyColor InkLabel = OxyColor.FromRgb(0x23, 0x23, 0x32);
    private static readonly OxyColor GridLine = OxyColor.FromArgb(60, 130, 130, 155);
    private static readonly OxyColor AhuZone  = OxyColor.FromArgb(18, 100, 120, 220);
    private static readonly OxyColor NetZone  = OxyColor.FromArgb(12, 60, 200, 100);
    private static readonly OxyColor FillPos  = OxyColor.FromArgb(50, 210, 75, 65);
    private static readonly OxyColor FillNeg  = OxyColor.FromArgb(50, 65, 130, 215);
    private static readonly OxyColor SepColor = OxyColor.FromArgb(160, 100, 100, 130);
    private static readonly OxyColor ZeroLine = OxyColor.FromArgb(160, 70, 70, 90);
    private static readonly OxyColor FanColor = OxyColor.FromRgb(0xFF, 0x45, 0x00);

    private const string MonoFont = "Consolas";

    /// <summary>Tracker-Datensatz pro Messstelle (X = Stationsindex).</summary>
    private sealed record PressureMarker(double X, double Y, string Label, double SumL, double DP);

    private void Redraw()
    {
        if (PressurePlot is null) return;

        // Hover-Tracker statt Klick-Tracker (ersetzt die alten Punkt-Tooltips);
        // Pan/Zoom bleibt wie beim alten Canvas deaktiviert.
        PressurePlot.Controller ??= CreateHoverController();

        if (DataContext is not SchemaViewModel vm)
        {
            PressurePlot.Model = null;
            return;
        }

        var pts = vm.SelectedPressureProfile ?? Array.Empty<PressurePoint>();
        if (pts.Count < 2)
        {
            PressurePlot.Model = null;
            return;
        }

        int n = pts.Count;

        var model = new PlotModel
        {
            Background = PaperBg,
            PlotAreaBorderColor = InkAxis,
            PlotAreaBorderThickness = new OxyThickness(1.4, 0, 0, 1.4),
            TextColor = InkLabel,
            Padding = new OxyThickness(6, 8, 14, 6)
        };

        // ── Y-Bereich: 0 immer enthalten, 12 % Rand (wie zuvor) ──────────────
        double minP = Math.Min(pts.Min(p => p.P_Pa), 0.0);
        double maxP = Math.Max(pts.Max(p => p.P_Pa), 0.0);
        if (Math.Abs(maxP - minP) < 1e-6) maxP = minP + 10;
        double pad = 0.12 * (maxP - minP);
        minP -= pad;
        maxP += pad;
        double span = maxP - minP;

        model.Axes.Add(new LinearAxis
        {
            Position = AxisPosition.Left,
            Title = "p [Pa]",
            TitleFontSize = 11,
            Minimum = minP,
            Maximum = maxP,
            MajorGridlineStyle = LineStyle.Dash,
            MajorGridlineColor = GridLine,
            TicklineColor = InkAxis,
            FontSize = 10,
            Font = MonoFont,
            StringFormat = "0",
            IsPanEnabled = false,
            IsZoomEnabled = false
        });

        model.Axes.Add(new LinearAxis
        {
            Position = AxisPosition.Bottom,
            Title = "Apparate / Strecken →",
            TitleFontSize = 11,
            Minimum = 0,
            Maximum = n - 1,
            MajorStep = 1,
            MinorStep = 1,
            TicklineColor = InkAxis,
            LabelFormatter = _ => string.Empty,
            IsPanEnabled = false,
            IsZoomEnabled = false
        });

        // ── Zonen Lüftungsgerät / Leitungsnetz + Separator ───────────────────
        // Zuluft: Gerät → Netz; Abluft: Netz → Gerät (Flussrichtung)
        int sepIdx = -1;
        for (int i = 0; i < n; i++)
            if (pts[i].Label.StartsWith("Übergang ", StringComparison.Ordinal)) { sepIdx = i; break; }
        double sepX = sepIdx >= 0 ? sepIdx : 0;
        bool netFirst = sepIdx >= 0 && pts[sepIdx].Label.Contains("Leitung → Gerät", StringComparison.Ordinal);

        model.Annotations.Add(new RectangleAnnotation
        {
            MinimumX = 0, MaximumX = sepX,
            Fill = netFirst ? NetZone : AhuZone,
            Layer = AnnotationLayer.BelowSeries
        });
        model.Annotations.Add(new RectangleAnnotation
        {
            MinimumX = sepX, MaximumX = n - 1,
            Fill = netFirst ? AhuZone : NetZone,
            Layer = AnnotationLayer.BelowSeries
        });
        if (sepIdx >= 0)
        {
            model.Annotations.Add(new LineAnnotation
            {
                Type = LineAnnotationType.Vertical,
                X = sepX,
                Color = SepColor,
                StrokeThickness = 1.5,
                LineStyle = LineStyle.Dash
            });
        }

        double yZone = maxP - 0.02 * span;
        model.Annotations.Add(Note(netFirst ? "Leitungsnetz" : "Lüftungsgerät",
            0.02 * (n - 1), yZone, InkLabel, bold: true, size: 11));
        model.Annotations.Add(Note(netFirst ? "Lüftungsgerät" : "Leitungsnetz",
            sepX + 0.02 * (n - 1), yZone, InkLabel, bold: true, size: 11));

        // ── p₀ = 0-Referenzlinie ──────────────────────────────────────────────
        model.Annotations.Add(new LineAnnotation
        {
            Type = LineAnnotationType.Horizontal,
            Y = 0,
            Color = ZeroLine,
            StrokeThickness = 1.2,
            LineStyle = LineStyle.Dash
        });
        model.Annotations.Add(Note("p₀ = 0 Pa", 0.02 * (n - 1), -0.01 * span, ZeroLine, size: 9));

        // ── Ventilator-Position (Unter-/Überdruck-Wechsel) ───────────────────
        int fanIdx = -1;
        for (int i = 0; i < n; i++)
            if (pts[i].IsFan && pts[i].IsActive) { fanIdx = i; break; }

        if (fanIdx >= 0)
        {
            model.Annotations.Add(new LineAnnotation
            {
                Type = LineAnnotationType.Vertical,
                X = fanIdx,
                Color = FanColor,
                StrokeThickness = 2.0
            });

            double yFan = maxP - 0.10 * span;
            var left = Note("← Unterdruck", fanIdx - 0.02 * (n - 1), yFan, FanColor);
            left.TextHorizontalAlignment = OxyPlot.HorizontalAlignment.Right;
            model.Annotations.Add(left);
            model.Annotations.Add(Note("Überdruck →", fanIdx + 0.02 * (n - 1), yFan, FanColor));
        }

        // ── Kurve: direkte Verbindung Punkt zu Punkt (Verluste bauen sich
        // kontinuierlich über die Strecke ab — keine Treppenstufen) ──────────
        var curvePts = new List<DataPoint>(n);
        for (int i = 0; i < n; i++)
            curvePts.Add(new DataPoint(i, pts[i].P_Pa));

        var curveColor = OxyFromResource(
            vm.SelectedPressureProfileName.StartsWith("Zuluft", StringComparison.Ordinal)
                ? "BrushZUL" : "BrushABL");

        // Zweifarbige Füllung: Überdruck warm, Unterdruck kühl (Grenze bei 0 Pa)
        var area = new TwoColorAreaSeries
        {
            Limit = 0,
            Fill = FillPos,
            Fill2 = FillNeg,
            Color = OxyColors.Transparent,
            Color2 = OxyColors.Transparent,
            StrokeThickness = 0,
            TrackerFormatString = "p = {4:0} Pa"
        };
        area.Points.AddRange(curvePts);
        model.Series.Add(area);

        var line = new LineSeries
        {
            Color = curveColor,
            StrokeThickness = 2.2,
            TrackerFormatString = "p = {4:0} Pa"
        };
        line.Points.AddRange(curvePts);
        model.Series.Add(line);

        // ── Messstellen-Marker mit Hover-Tracker (ersetzt Punkt-Tooltips) ────
        var markers = pts.Select((p, i) => new PressureMarker(i, p.P_Pa, p.Label, p.SchemaX, p.dP_Pa)).ToList();
        model.Series.Add(new LineSeries
        {
            ItemsSource = markers,
            DataFieldX = nameof(PressureMarker.X),
            DataFieldY = nameof(PressureMarker.Y),
            LineStyle = LineStyle.None,
            MarkerType = MarkerType.Circle,
            MarkerSize = 4.5,
            MarkerFill = OxyColors.White,
            MarkerStroke = curveColor,
            MarkerStrokeThickness = 2,
            TrackerFormatString = "{Label}\nΣL = {SumL:0.##} m\np = {Y:0} Pa\nΔp = {DP:+0;-0;0} Pa"
        });

        // Apparate-Beschriftungen (nur Stationen mit DeviceId, wie zuvor)
        for (int i = 0; i < n; i++)
        {
            if (pts[i].DeviceId is null) continue;
            model.Annotations.Add(Note(pts[i].Label, i + 0.012 * (n - 1), pts[i].P_Pa + 0.055 * span, InkLabel));
        }

        // ── Betriebspunkt als Untertitel ─────────────────────────────────────
        // Mit Ventilator: dessen Druckerhöhung = Gesamtverluste des Strangs
        // (Kurve endet bei 0); ohne Ventilator: Endwert der Verlustkurve.
        var fanPt = pts.FirstOrDefault(p => p.IsFan && p.IsActive);
        double dpTotal = fanPt is not null ? Math.Abs(fanPt.dP_Pa) : Math.Abs(pts[^1].P_Pa);
        model.Subtitle = $"Betriebspunkt:  Δp = {dpTotal:0} Pa   |   V̇ = {vm.Volumenstrom_m3h:0} m³/h";
        model.SubtitleFontSize = 11;
        model.SubtitleColor = InkLabel;
        model.SubtitleFont = MonoFont;

        PressurePlot.Model = model;
    }

    private static IPlotController CreateHoverController()
    {
        var controller = new PlotController();
        controller.UnbindAll();
        controller.BindMouseEnter(PlotCommands.HoverSnapTrack);
        return controller;
    }

    private static TextAnnotation Note(string text, double x, double y, OxyColor color,
                                       double size = 10, bool bold = false) => new()
    {
        Text = text,
        TextPosition = new DataPoint(x, y),
        TextHorizontalAlignment = OxyPlot.HorizontalAlignment.Left,
        TextVerticalAlignment = OxyPlot.VerticalAlignment.Top,
        StrokeThickness = 0,
        FontSize = size,
        FontWeight = bold ? OxyPlot.FontWeights.Bold : OxyPlot.FontWeights.Normal,
        TextColor = color,
        Background = OxyColor.FromAColor(210, OxyColors.White),
        Padding = new OxyThickness(2, 1, 2, 1)
    };

    /// <summary>SolidColorBrush-Ressource (BrushZUL/BrushABL) → OxyColor.</summary>
    private static OxyColor OxyFromResource(string key)
    {
        if (System.Windows.Application.Current?.TryFindResource(key) is System.Windows.Media.SolidColorBrush b)
            return OxyColor.FromArgb(b.Color.A, b.Color.R, b.Color.G, b.Color.B);
        return InkAxis;
    }
}
