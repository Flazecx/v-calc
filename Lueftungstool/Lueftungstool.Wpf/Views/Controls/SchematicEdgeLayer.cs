using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Lueftungstool.Wpf.Views.Controls;

/// <summary>Eine Leitung, wie sie <see cref="SchematicEdgeLayer"/> zum Zeichnen braucht.</summary>
public interface ISchematicEdge
{
    /// <summary>Stützpunkte des Manhattan-Verlaufs, mindestens zwei.</summary>
    IReadOnlyList<Point> Points { get; }

    Brush Stroke { get; }
    double StrokeThickness { get; }

    /// <summary>Strichmuster in Vielfachen der Strichstärke; <c>null</c> = durchgezogen.</summary>
    IReadOnlyList<double>? Dashes { get; }

    /// <summary>
    /// <c>true</c> = Pfeil am Ziel (Befehl vom Schrank zum Gerät),
    /// <c>false</c> = Pfeil am Ursprung (Meldung vom Gerät zum Schrank).
    /// </summary>
    bool ArrowAtEnd { get; }

    /// <summary>Deckkraft für das Abdunkeln nicht beteiligter Leitungen (0–1).</summary>
    double DimOpacity { get; }

    string? Label { get; }
    Point LabelPosition { get; }
}

/// <summary>
/// Zeichnet alle Leitungen eines Schemas mit Strichstärken-Hierarchie,
/// Richtungspfeilen, Anschlusspunkten und <b>Kreuzungssprüngen</b>.
/// </summary>
/// <remarks>
/// Bewusst ein gezeichnetes Control statt vieler <c>Polyline</c>-Elemente: Sprünge an
/// Kreuzungen brauchen den Gesamtbestand aller Segmente, das lässt sich in XAML je
/// Element nicht ausdrücken.
/// </remarks>
public class SchematicEdgeLayer : FrameworkElement
{
    public static readonly DependencyProperty EdgesProperty =
        DependencyProperty.Register(nameof(Edges), typeof(IEnumerable), typeof(SchematicEdgeLayer),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Zähler, den das ViewModel erhöht, wenn sich nur Eigenschaften der Leitungen
    /// geändert haben (z. B. Abdunkeln bei Hover) und nicht die Sammlung selbst.
    /// </summary>
    public static readonly DependencyProperty VersionProperty =
        DependencyProperty.Register(nameof(Version), typeof(int), typeof(SchematicEdgeLayer),
            new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty HaloBrushProperty =
        DependencyProperty.Register(nameof(HaloBrush), typeof(Brush), typeof(SchematicEdgeLayer),
            new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LabelBrushProperty =
        DependencyProperty.Register(nameof(LabelBrush), typeof(Brush), typeof(SchematicEdgeLayer),
            new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MonoFontFamilyProperty =
        DependencyProperty.Register(nameof(MonoFontFamily), typeof(FontFamily), typeof(SchematicEdgeLayer),
            new FrameworkPropertyMetadata(new FontFamily("Cascadia Mono, Consolas, monospace"),
                FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowLabelsProperty =
        DependencyProperty.Register(nameof(ShowLabels), typeof(bool), typeof(SchematicEdgeLayer),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public IEnumerable? Edges { get => (IEnumerable?)GetValue(EdgesProperty); set => SetValue(EdgesProperty, value); }
    public int Version { get => (int)GetValue(VersionProperty); set => SetValue(VersionProperty, value); }
    public Brush HaloBrush { get => (Brush)GetValue(HaloBrushProperty); set => SetValue(HaloBrushProperty, value); }
    public Brush LabelBrush { get => (Brush)GetValue(LabelBrushProperty); set => SetValue(LabelBrushProperty, value); }
    public bool ShowLabels { get => (bool)GetValue(ShowLabelsProperty); set => SetValue(ShowLabelsProperty, value); }

    public FontFamily MonoFontFamily
    {
        get => (FontFamily)GetValue(MonoFontFamilyProperty);
        set => SetValue(MonoFontFamilyProperty, value);
    }

    private const double AnschlussPunktRadius = 2.4;
    private const double PfeilLaenge = 8.0;
    private const double PfeilHalbbreite = 3.0;
    private const double PfeilAbstandVomAnschluss = 4.5;
    private const double LabelGroesse = 9.5;
    private const double HaloStaerke = 2.6;

    protected override void OnRender(DrawingContext dc)
    {
        var edges = Edges?.OfType<ISchematicEdge>().Where(e => e.Points is { Count: >= 2 }).ToList();
        if (edges is null || edges.Count == 0) return;

        // Segmentbestand für die Sprungerkennung: je Segment merken, zu welcher
        // Leitung es gehört, damit eine Leitung nicht über sich selbst springt.
        var segmente = new List<(int Edge, Point A, Point B)>();
        for (int e = 0; e < edges.Count; e++)
        {
            var p = edges[e].Points;
            for (int s = 0; s < p.Count - 1; s++)
                segmente.Add((e, p[s], p[s + 1]));
        }

        for (int e = 0; e < edges.Count; e++)
        {
            var edge = edges[e];
            var punkte = edge.Points;

            // Nur waagrechte Segmente springen — Konvention aus SchematicDraw.
            var fremde = segmente.Where(s => s.Edge != e).Select(s => (s.A, s.B)).ToList();
            IReadOnlyList<Point> Hops(int segIndex)
                => SchematicDraw.HopsOnHorizontalSegment(punkte[segIndex], punkte[segIndex + 1], fremde);

            var pfad = SchematicDraw.BuildPath(punkte, SchematicDraw.CornerRadius, Hops);
            var pen = BuildPen(edge);

            bool gedimmt = edge.DimOpacity < 0.999;
            if (gedimmt) dc.PushOpacity(edge.DimOpacity);

            dc.DrawGeometry(null, pen, pfad);
            DrawAnschlussPunkt(dc, edge);
            DrawPfeil(dc, edge);

            if (gedimmt) dc.Pop();
        }

        if (!ShowLabels) return;

        // Beschriftung zuletzt, damit sie über allen Leitungen liegt.
        foreach (var edge in edges)
        {
            if (string.IsNullOrEmpty(edge.Label)) continue;

            bool gedimmt = edge.DimOpacity < 0.999;
            if (gedimmt) dc.PushOpacity(edge.DimOpacity);
            DrawLabel(dc, edge.Label!, edge.LabelPosition);
            if (gedimmt) dc.Pop();
        }
    }

    private static Pen BuildPen(ISchematicEdge edge)
    {
        var pen = new Pen(edge.Stroke, Math.Max(0.5, edge.StrokeThickness))
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round,
        };

        if (edge.Dashes is { Count: > 0 } d)
            pen.DashStyle = new DashStyle(d, 0);

        pen.Freeze();
        return pen;
    }

    /// <summary>Anschlusspunkt am Schrankabgang — der Punkt, an dem geklemmt wird.</summary>
    private static void DrawAnschlussPunkt(DrawingContext dc, ISchematicEdge edge)
        => dc.DrawEllipse(edge.Stroke, null, edge.Points[0], AnschlussPunktRadius, AnschlussPunktRadius);

    private static void DrawPfeil(DrawingContext dc, ISchematicEdge edge)
    {
        var p = edge.Points;

        if (edge.ArrowAtEnd)
        {
            // Befehl: Spitze am Gerät, Richtung aus dem letzten Segment.
            var tip = p[^1];
            var richtung = tip - p[^2];
            dc.DrawGeometry(edge.Stroke, null,
                SchematicDraw.ArrowHead(tip, richtung, PfeilLaenge, PfeilHalbbreite));
            return;
        }

        // Meldung: Spitze zeigt zurück auf den Anschlusspunkt am Schrank, ein
        // Stück davon abgesetzt, damit Punkt und Spitze sich nicht überdecken.
        var einwaerts = p[1] - p[0];
        if (einwaerts.Length < 1e-9) return;
        einwaerts.Normalize();

        var spitze = p[0] + einwaerts * PfeilAbstandVomAnschluss;
        dc.DrawGeometry(edge.Stroke, null,
            SchematicDraw.ArrowHead(spitze, -einwaerts, PfeilLaenge, PfeilHalbbreite));
    }

    /// <summary>
    /// Beschriftung mit Halo statt Hintergrundkästchen: der Text wird zuerst mit
    /// einer breiten Papier-Feder umrandet, dann gefüllt. Damit bleibt er über
    /// Leitungen und Raster lesbar, ohne eine Fläche auszustanzen.
    /// </summary>
    private void DrawLabel(DrawingContext dc, string text, Point at)
    {
        var ft = new FormattedText(
            text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface(MonoFontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
            LabelGroesse,
            LabelBrush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

        var geo = ft.BuildGeometry(at);

        var halo = new Pen(HaloBrush, HaloStaerke)
        {
            LineJoin = PenLineJoin.Round,
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };
        halo.Freeze();

        dc.DrawGeometry(null, halo, geo);
        dc.DrawGeometry(LabelBrush, null, geo);
    }
}
