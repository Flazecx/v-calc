using System;
using System.Windows;
using System.Windows.Media;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Schema;

namespace Lueftungstool.Wpf.Views.Controls;

/// <summary>
/// Custom WPF control that renders HVAC device symbols as lines and arcs.
/// Replaces the previous PNG Image icons so that the schema can be exported to DXF.
/// MUST have IsHitTestVisible="False" in XAML to preserve Thumb drag behavior.
/// Supports both <see cref="ApparatTyp"/> (device symbols) and
/// <see cref="WrgTyp"/> (heat-recovery symbols) via the shared geometry pipeline.
/// </summary>
public class HvacSymbolControl : FrameworkElement
{
    public static readonly DependencyProperty ApparatTypProperty =
        DependencyProperty.Register(
            nameof(ApparatTyp),
            typeof(ApparatTyp),
            typeof(HvacSymbolControl),
            new FrameworkPropertyMetadata(
                ApparatTyp.Leerteil,
                FrameworkPropertyMetadataOptions.AffectsRender));

    public ApparatTyp ApparatTyp
    {
        get => (ApparatTyp)GetValue(ApparatTypProperty);
        set => SetValue(ApparatTypProperty, value);
    }

    /// <summary>
    /// When set, the control renders the WRG symbol for this type
    /// instead of the <see cref="ApparatTyp"/> device symbol.
    /// </summary>
    public static readonly DependencyProperty WrgTypProperty =
        DependencyProperty.Register(
            nameof(WrgTyp),
            typeof(WrgTyp?),
            typeof(HvacSymbolControl),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsRender));

    public WrgTyp? WrgTyp
    {
        get => (WrgTyp?)GetValue(WrgTypProperty);
        set => SetValue(WrgTypProperty, value);
    }

    /// <summary>
    /// When set, the control renders the MSRL/IO glyph for this <see cref="Models.IoPointType"/>
    /// instead of an apparatus symbol. <c>null</c> (digital function without glyph) draws nothing.
    /// </summary>
    public static readonly DependencyProperty IoPointTypeProperty =
        DependencyProperty.Register(
            nameof(IoPointType),
            typeof(IoPointType?),
            typeof(HvacSymbolControl),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsRender));

    public IoPointType? IoPointType
    {
        get => (IoPointType?)GetValue(IoPointTypeProperty);
        set => SetValue(IoPointTypeProperty, value);
    }

    /// <summary>
    /// Direkt vorgegebene Symbol-Geometrie. Wenn gesetzt, hat sie Vorrang vor ApparatTyp/WrgTyp/IoPointType
    /// (z. B. für den Regler-Knoten via <see cref="HvacSchemaSymbols.Regler"/>).
    /// </summary>
    public static readonly DependencyProperty SymbolProperty =
        DependencyProperty.Register(
            nameof(Symbol),
            typeof(HvacSymbolData),
            typeof(HvacSymbolControl),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsRender));

    public HvacSymbolData? Symbol
    {
        get => (HvacSymbolData?)GetValue(SymbolProperty);
        set => SetValue(SymbolProperty, value);
    }

    /// <summary>Signal type ("AI"/"AO"/"DI"/"DO") — selects the actuator motor variant (AO→stetig, DO→1/0).</summary>
    public static readonly DependencyProperty IoSignalTypeProperty =
        DependencyProperty.Register(
            nameof(IoSignalType),
            typeof(string),
            typeof(HvacSymbolControl),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsRender));

    public string? IoSignalType
    {
        get => (string?)GetValue(IoSignalTypeProperty);
        set => SetValue(IoSignalTypeProperty, value);
    }

    /// <summary>
    /// Bauart-Untertyp (Geräte-Parameter <c>bauart</c>). Wählt bei Befeuchter/Filter
    /// die konkrete Symbol-Variante; null → Standard-Bauart des Typs.
    /// </summary>
    public static readonly DependencyProperty BauartProperty =
        DependencyProperty.Register(
            nameof(Bauart),
            typeof(string),
            typeof(HvacSymbolControl),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsRender));

    public string? Bauart
    {
        get => (string?)GetValue(BauartProperty);
        set => SetValue(BauartProperty, value);
    }

    /// <summary>
    /// Brush used for the symbol stroke. Defaults to <see cref="Brushes.Black"/>.
    /// Set to a light brush when the control is placed on a dark background.
    /// </summary>
    public static readonly DependencyProperty StrokeProperty =
        DependencyProperty.Register(
            nameof(Stroke),
            typeof(Brush),
            typeof(HvacSymbolControl),
            new FrameworkPropertyMetadata(
                Brushes.Black,
                FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public static readonly DependencyProperty FlipHorizontalProperty =
        DependencyProperty.Register(
            nameof(FlipHorizontal),
            typeof(bool),
            typeof(HvacSymbolControl),
            new FrameworkPropertyMetadata(
                false,
                FrameworkPropertyMetadataOptions.AffectsRender));

    public bool FlipHorizontal
    {
        get => (bool)GetValue(FlipHorizontalProperty);
        set => SetValue(FlipHorizontalProperty, value);
    }

    public static readonly DependencyProperty FlipVerticalProperty =
        DependencyProperty.Register(
            nameof(FlipVertical),
            typeof(bool),
            typeof(HvacSymbolControl),
            new FrameworkPropertyMetadata(
                false,
                FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Zeichnet das Symbol kopfstehend (an der Waagrechten gespiegelt).</summary>
    public bool FlipVertical
    {
        get => (bool)GetValue(FlipVerticalProperty);
        set => SetValue(FlipVerticalProperty, value);
    }

    /// <summary>
    /// When true, the white background fill (<see cref="HvacSymbolData.RequiresBackgroundFill"/>)
    /// is NOT drawn — used for MSRL sensors that should sit transparently on the duct line.
    /// </summary>
    public static readonly DependencyProperty SuppressBackgroundFillProperty =
        DependencyProperty.Register(
            nameof(SuppressBackgroundFill),
            typeof(bool),
            typeof(HvacSymbolControl),
            new FrameworkPropertyMetadata(
                false,
                FrameworkPropertyMetadataOptions.AffectsRender));

    public bool SuppressBackgroundFill
    {
        get => (bool)GetValue(SuppressBackgroundFillProperty);
        set => SetValue(SuppressBackgroundFillProperty, value);
    }

    private static readonly Pen DefaultPen = CreatePen(Brushes.Black);

    private static Pen CreatePen(Brush brush)
    {
        var pen = new Pen(brush, 1.5)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };
        pen.Freeze();
        return pen;
    }

    private Pen GetPen()
    {
        var brush = Stroke;
        if (brush == Brushes.Black)
            return DefaultPen;

        // Non-default brush: create a new pen (not frozen because brush may be mutable)
        return new Pen(brush, 1.5)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        bool gespiegelt = FlipHorizontal || FlipVertical;
        if (gespiegelt)
        {
            dc.PushTransform(new ScaleTransform(FlipHorizontal ? -1 : 1, FlipVertical ? -1 : 1, w / 2, h / 2));
        }

        var symbol = Symbol
            ?? (WrgTyp.HasValue
                ? HvacSymbolGeometry.GetWrgSymbol(WrgTyp.Value)
                : IoPointType.HasValue
                    ? HvacSymbolGeometry.GetIoSymbol(IoPointType.Value, IoSignalType)
                    : HvacSymbolGeometry.GetSymbol(ApparatTyp, Bauart));

        // IO-Typen ohne eigenes Symbol (digitale Funktionen) zeichnen nichts — die Box/das
        // Kürzel kommt aus dem XAML-Template.
        if (symbol is null)
        {
            if (gespiegelt) dc.Pop();
            return;
        }

        var pen = GetPen();
        var symbolRect = new Rect(0, 0, w, h);

        if (symbol.RequiresBackgroundFill && !SuppressBackgroundFill)
        {
            if (symbol.BackgroundFillShape == SymbolBackgroundShape.Ellipse)
            {
                // Runde Füllung exakt unter dem Kreis-Arc (kein weißes Quadrat in den Ecken).
                foreach (var arc in HvacSymbolRenderer.TransformArcs(symbol, symbolRect))
                {
                    if (Math.Abs(arc.SweepAngleDeg - 360.0) < 0.01)
                        dc.DrawEllipse(Brushes.White, null, arc.Center, arc.RadiusX, arc.RadiusY);
                }
            }
            else
            {
                var fillBounds = HvacSymbolRenderer.TransformViewBoxBounds(symbol, symbolRect);
                dc.DrawRectangle(Brushes.White, null, fillBounds);
            }
        }

        foreach (var line in HvacSymbolRenderer.TransformLines(symbol, symbolRect))
        {
            dc.DrawLine(pen, line.Start, line.End);
        }

        foreach (var arc in HvacSymbolRenderer.TransformArcs(symbol, symbolRect))
        {
            DrawSymbolArc(dc, pen, arc);
        }

        foreach (var poly in HvacSymbolRenderer.TransformPolylines(symbol, symbolRect))
        {
            DrawSymbolPolyline(dc, pen, poly);
        }

        foreach (var (pos, text, height, anchor) in HvacSymbolRenderer.TransformTexts(symbol, symbolRect))
        {
            DrawSymbolText(dc, pos, text, height, anchor, Stroke);
        }

        if (gespiegelt)
        {
            dc.Pop();
        }
    }

    private static readonly Typeface SymbolTypeface = new("Arial");

    private static void DrawSymbolText(DrawingContext dc, Point pos, string text, double height,
        SymbolTextAnchor anchor, Brush brush)
    {
        if (string.IsNullOrEmpty(text) || height <= 0.5) return;

        var ft = new FormattedText(
            text,
            System.Globalization.CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            SymbolTypeface,
            height,
            brush,
            1.0);

        // Aus dem Einfügepunkt + Anchor den Mittelpunkt der Textbox bestimmen…
        double cx = pos.X + AnchorColFactor(anchor) * ft.Width;
        double cy = pos.Y + AnchorRowFactor(anchor) * height;

        // …und die TATSÄCHLICHEN Glyph-Ink-Bounds darauf zentrieren. Das ist robuster als
        // die Versalhöhen-Formel (Ober-/Unterlängen, „p", „r.F." etc.) und sitzt optisch mittig.
        var ink = ft.BuildGeometry(new Point(0, 0)).Bounds;
        double inkCx = ink.IsEmpty ? ft.Width / 2 : ink.X + ink.Width / 2;
        double inkCy = ink.IsEmpty ? height / 2 : ink.Y + ink.Height / 2;
        dc.DrawText(ft, new Point(cx - inkCx, cy - inkCy));
    }

    // Einfügepunkt → Box-Mitte-X: Left = linke Kante (+½w), Center = 0, Right = rechte Kante (−½w).
    private static double AnchorColFactor(SymbolTextAnchor a) => a switch
    {
        SymbolTextAnchor.TopLeft or SymbolTextAnchor.MiddleLeft or SymbolTextAnchor.BottomLeft => 0.5,
        SymbolTextAnchor.TopRight or SymbolTextAnchor.MiddleRight or SymbolTextAnchor.BottomRight => -0.5,
        _ => 0.0,
    };

    // Einfügepunkt → Box-Mitte-Y (Y nach unten): Top = obere Kante (+½h), Middle = 0, Bottom = untere Kante (−½h).
    private static double AnchorRowFactor(SymbolTextAnchor a) => a switch
    {
        SymbolTextAnchor.TopLeft or SymbolTextAnchor.TopCenter or SymbolTextAnchor.TopRight => 0.5,
        SymbolTextAnchor.BottomLeft or SymbolTextAnchor.BottomCenter or SymbolTextAnchor.BottomRight => -0.5,
        _ => 0.0,
    };

    private static void DrawSymbolPolyline(DrawingContext dc, Pen pen, SymbolPolyline poly)
    {
        if (poly.Points.Count < 2)
            return;

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(poly.Points[0], isFilled: false, isClosed: poly.Closed);
            var remaining = new Point[poly.Points.Count - 1];
            for (int i = 0; i < remaining.Length; i++)
                remaining[i] = poly.Points[i + 1];
            ctx.PolyLineTo(remaining, isStroked: true, isSmoothJoin: false);
        }

        geometry.Freeze();
        dc.DrawGeometry(null, pen, geometry);
    }

    private static void DrawSymbolArc(DrawingContext dc, Pen pen, SymbolArc arc)
    {
        if (Math.Abs(arc.SweepAngleDeg - 360.0) < 0.01)
        {
            dc.DrawEllipse(null, pen, arc.Center, arc.RadiusX, arc.RadiusY);
            return;
        }

        var start = GetArcPoint(arc, arc.StartAngleDeg);
        var end = GetArcPoint(arc, arc.StartAngleDeg + arc.SweepAngleDeg);

        var isLargeArc = Math.Abs(arc.SweepAngleDeg) > 180.0;
        var sweepDirection = arc.SweepAngleDeg >= 0
            ? SweepDirection.Clockwise
            : SweepDirection.Counterclockwise;

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(start, isFilled: false, isClosed: false);
            ctx.ArcTo(
                end,
                new Size(arc.RadiusX, arc.RadiusY),
                rotationAngle: 0.0,
                isLargeArc: isLargeArc,
                sweepDirection: sweepDirection,
                isStroked: true,
                isSmoothJoin: false);
        }

        geometry.Freeze();
        dc.DrawGeometry(null, pen, geometry);
    }

    private static Point GetArcPoint(SymbolArc arc, double angleDeg)
    {
        var rad = angleDeg * Math.PI / 180.0;
        return new Point(
            arc.Center.X + arc.RadiusX * Math.Cos(rad),
            arc.Center.Y + arc.RadiusY * Math.Sin(rad));
    }
}
