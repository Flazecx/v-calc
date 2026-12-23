using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Wpf.Views.Controls;

/// <summary>
/// Custom WPF control that renders a fan sequence engineering diagram.
/// Supports two visual modes driven by <see cref="FanSequenceDiagramData"/>:
/// <list type="bullet">
///   <item>Step diagram (CO₂ + Stufen): horizontal plateaus with vertical transitions</item>
///   <item>Linear diagram (Stufenlos): min plateau → linear ramp → max plateau</item>
/// </list>
/// The control re-renders immediately whenever <see cref="Data"/> changes.
/// </summary>
public class FanSequenceDiagramControl : FrameworkElement
{
    // ── Layout constants ──────────────────────────────────────────────────

    private const double LeftMargin   = 50;   // space for Y-axis tick labels
    private const double BottomMargin = 26;   // space for X-axis tick labels
    private const double TopMargin    = 10;   // breathing room at top
    private const double RightMargin  = 12;   // breathing room at right

    // ── Font / style constants ────────────────────────────────────────────

    private const double TickFontSize  = 9.5;
    private static readonly Typeface  TickTypeface  = new("Segoe UI");

    // ── Pens (frozen for thread safety and perf) ──────────────────────────

    private static readonly Pen AxisPen =
        FreezePen(new Pen(new SolidColorBrush(Color.FromRgb(100, 100, 100)), 1.5));

    private static readonly Pen GridPen =
        FreezePen(new Pen(new SolidColorBrush(Color.FromRgb(220, 225, 230)), 1.0));

    private static readonly Pen TickPen =
        FreezePen(new Pen(new SolidColorBrush(Color.FromRgb(140, 140, 140)), 1.0));

    private static readonly Pen ShapePen =
        FreezePen(new Pen(new SolidColorBrush(Color.FromRgb(21, 101, 192)), 2.0));

    private static readonly Pen DashPen = MakeDashedPen();

    private static readonly Brush ShapeLabelBrush =
        FreezeBrush(new SolidColorBrush(Color.FromRgb(21, 101, 192)));

    private static readonly Brush TickLabelBrush =
        FreezeBrush(new SolidColorBrush(Color.FromRgb(80, 80, 80)));

    private static readonly Brush AxisLabelBrush =
        FreezeBrush(new SolidColorBrush(Color.FromRgb(100, 100, 100)));

    // ── Dependency property ───────────────────────────────────────────────

    public static readonly DependencyProperty DataProperty =
        DependencyProperty.Register(
            nameof(Data),
            typeof(FanSequenceDiagramData),
            typeof(FanSequenceDiagramControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Diagram data to render.  Set to <c>null</c> to show an empty placeholder.
    /// Changing this property triggers an immediate visual re-render.
    /// </summary>
    public FanSequenceDiagramData? Data
    {
        get => (FanSequenceDiagramData?)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    // ── Rendering ─────────────────────────────────────────────────────────

    protected override void OnRender(DrawingContext dc)
    {
        var data = Data;

        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        double plotW = w - LeftMargin - RightMargin;
        double plotH = h - TopMargin - BottomMargin;
        if (plotW <= 4 || plotH <= 4) return;

        // Compute pixels-per-DIP once for all FormattedText calls
        double ppd = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        if (data is null)
        {
            DrawPlaceholder(dc, plotW, plotH, ppd);
            return;
        }

        double xMin = data.XMin;
        double xMax = data.XMax;
        double yMin = data.YMin;
        double yMax = data.YMax;

        if (xMax <= xMin) xMax = xMin + 1;
        if (yMax <= yMin) yMax = yMin + 1;

        // ── Coordinate helpers (data → canvas) ────────────────────────────
        double Sx(double xv) => LeftMargin + (xv - xMin) / (xMax - xMin) * plotW;
        double Sy(double yv) => TopMargin  + (1.0 - (yv - yMin) / (yMax - yMin)) * plotH;

        var xTicks = NiceTicks(xMin, xMax, 5);
        var yTicks = NiceTicks(yMin, yMax, 5);

        // ── Horizontal grid lines + Y ticks ────────────────────────────────
        foreach (var ty in yTicks)
        {
            double cy = Sy(ty);
            dc.DrawLine(GridPen, new Point(LeftMargin, cy), new Point(LeftMargin + plotW, cy));
            dc.DrawLine(TickPen, new Point(LeftMargin - 4, cy), new Point(LeftMargin, cy));
        }

        // ── Vertical grid lines + X ticks ─────────────────────────────────
        foreach (var tx in xTicks)
        {
            double cx = Sx(tx);
            dc.DrawLine(GridPen, new Point(cx, TopMargin), new Point(cx, TopMargin + plotH));
            dc.DrawLine(TickPen,
                new Point(cx, TopMargin + plotH),
                new Point(cx, TopMargin + plotH + 4));
        }

        // ── Axis lines ─────────────────────────────────────────────────────
        dc.DrawLine(AxisPen,
            new Point(LeftMargin, TopMargin),
            new Point(LeftMargin, TopMargin + plotH));
        dc.DrawLine(AxisPen,
            new Point(LeftMargin, TopMargin + plotH),
            new Point(LeftMargin + plotW, TopMargin + plotH));

        // ── Y tick labels (right-aligned) ──────────────────────────────────
        foreach (var ty in yTicks)
        {
            double cy = Sy(ty);
            var ft = MakeText(FormatTick(ty), TickFontSize, TickLabelBrush, ppd);
            dc.DrawText(ft, new Point(LeftMargin - 6 - ft.Width, cy - ft.Height / 2));
        }

        // ── X tick labels (centered) ───────────────────────────────────────
        foreach (var tx in xTicks)
        {
            double cx = Sx(tx);
            var ft = MakeText(FormatTick(tx), TickFontSize, TickLabelBrush, ppd);
            dc.DrawText(ft, new Point(cx - ft.Width / 2, TopMargin + plotH + 5));
        }

        // ── X-axis unit label ──────────────────────────────────────────────
        if (!string.IsNullOrEmpty(data.XAxisLabel))
        {
            var ft = MakeText(data.XAxisLabel, TickFontSize, AxisLabelBrush, ppd);
            dc.DrawText(ft, new Point(LeftMargin + plotW - ft.Width, TopMargin + plotH + 5 + ft.Height));
        }

        // ── Y-axis unit label (top of Y axis) ─────────────────────────────
        if (!string.IsNullOrEmpty(data.YAxisLabel))
        {
            var ft = MakeText(data.YAxisLabel, TickFontSize, AxisLabelBrush, ppd);
            dc.DrawText(ft, new Point(LeftMargin + 2, 0));
        }

        // ── Diagram shape ──────────────────────────────────────────────────
        if (data.DiagramType == FanSequenceDiagramType.Steps)
            DrawStepShape(dc, data, xMin, Sx, Sy, ppd);
        else
            DrawLinearShape(dc, data, Sx, Sy, ppd);
    }

    // ── Step diagram ───────────────────────────────────────────────────────

    private static void DrawStepShape(
        DrawingContext dc,
        FanSequenceDiagramData data,
        double xMin,
        Func<double, double> Sx,
        Func<double, double> Sy,
        double ppd)
    {
        var steps = data.Steps;
        if (steps.Count == 0) return;

        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            // Start at the left edge at the first stage's airflow level
            ctx.BeginFigure(new Point(Sx(xMin), Sy(steps[0].Airflow)), false, false);

            for (int i = 0; i < steps.Count; i++)
            {
                var s = steps[i];
                // Horizontal plateau from XFrom (or xMin for first) to XTo
                ctx.LineTo(new Point(Sx(s.XTo), Sy(s.Airflow)), true, false);

                // Vertical step to next stage (if any)
                if (i < steps.Count - 1)
                    ctx.LineTo(new Point(Sx(s.XTo), Sy(steps[i + 1].Airflow)), true, false);
            }
        }
        geo.Freeze();
        dc.DrawGeometry(null, ShapePen, geo);

        // Stage labels above each plateau midpoint
        foreach (var s in steps)
        {
            if (string.IsNullOrEmpty(s.Label)) continue;
            double midX = Sx((s.XFrom + s.XTo) / 2.0);
            double midY = Sy(s.Airflow);
            var ft = MakeText(s.Label, TickFontSize - 0.5, ShapeLabelBrush, ppd);
            // Only draw label if it fits within the canvas
            double labelX = midX - ft.Width / 2;
            dc.DrawText(ft, new Point(labelX, midY - ft.Height - 3));
        }
    }

    // ── Linear (Stufenlos) diagram ─────────────────────────────────────────

    private static void DrawLinearShape(
        DrawingContext dc,
        FanSequenceDiagramData data,
        Func<double, double> Sx,
        Func<double, double> Sy,
        double ppd)
    {
        double ls  = data.LinearStart;
        double le  = data.LinearEnd;
        double minY = data.MinAirflow;
        double maxY = data.MaxAirflow;

        double xLeft  = data.XMin;
        double xRight = data.XMax;

        // Clamp ramp endpoints within the visible x range
        double lsClamped = Math.Max(xLeft,  Math.Min(xRight, ls));
        double leClamped = Math.Max(xLeft,  Math.Min(xRight, le));

        // Draw the piecewise-linear shape
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Point(Sx(xLeft),     Sy(minY)), false, false);
            ctx.LineTo(new Point(Sx(lsClamped),      Sy(minY)), true, false);  // min plateau
            ctx.LineTo(new Point(Sx(leClamped),      Sy(maxY)), true, false);  // ramp
            ctx.LineTo(new Point(Sx(xRight),         Sy(maxY)), true, false);  // max plateau
        }
        geo.Freeze();
        dc.DrawGeometry(null, ShapePen, geo);

        // Dashed vertical marker lines at ramp start and end
        dc.DrawLine(DashPen,
            new Point(Sx(lsClamped), Sy(data.YMin)),
            new Point(Sx(lsClamped), Sy(minY)));
        dc.DrawLine(DashPen,
            new Point(Sx(leClamped), Sy(data.YMin)),
            new Point(Sx(leClamped), Sy(maxY)));

        // Annotate min and max airflow on the shape
        var annoBrush = ShapeLabelBrush;

        var ftMin = MakeText($"{minY:0}", TickFontSize - 0.5, annoBrush, ppd);
        dc.DrawText(ftMin, new Point(Sx(xLeft) + 2, Sy(minY) - ftMin.Height - 2));

        var ftMax = MakeText($"{maxY:0}", TickFontSize - 0.5, annoBrush, ppd);
        dc.DrawText(ftMax, new Point(Sx(leClamped) + 3, Sy(maxY) - ftMax.Height - 2));
    }

    // ── Placeholder (no data) ──────────────────────────────────────────────

    private static void DrawPlaceholder(
        DrawingContext dc,
        double plotW, double plotH,
        double ppd)
    {
        dc.DrawLine(AxisPen,
            new Point(LeftMargin, TopMargin),
            new Point(LeftMargin, TopMargin + plotH));
        dc.DrawLine(AxisPen,
            new Point(LeftMargin, TopMargin + plotH),
            new Point(LeftMargin + plotW, TopMargin + plotH));

        var ft = MakeText("–", TickFontSize, TickLabelBrush, ppd);
        dc.DrawText(ft, new Point(LeftMargin + plotW / 2 - ft.Width / 2, TopMargin + plotH / 2 - ft.Height / 2));
    }

    // ── Tick generation ────────────────────────────────────────────────────

    private static IReadOnlyList<double> NiceTicks(double min, double max, int targetCount)
    {
        if (max <= min) max = min + 1;
        if (targetCount < 2) targetCount = 2;

        double range    = max - min;
        double rawStep  = range / (targetCount - 1);
        double step     = NiceNumber(rawStep);
        if (step <= 0) step = 1;

        double start = Math.Floor(min / step) * step;

        var ticks = new List<double>();
        for (double v = start; v <= max + step * 0.001; v += step)
        {
            double rounded = Math.Round(v, 8);
            if (rounded >= min - step * 0.001)
                ticks.Add(rounded);
        }
        return ticks;
    }

    private static double NiceNumber(double x) => DiagramMath.NiceNumber(x);

    private static string FormatTick(double v)
    {
        double rounded = Math.Round(v, 4);
        if (rounded == Math.Floor(rounded))
            return ((long)Math.Round(rounded)).ToString(CultureInfo.InvariantCulture);
        return rounded.ToString("G4", CultureInfo.InvariantCulture);
    }

    // ── Text helpers ───────────────────────────────────────────────────────

    private static FormattedText MakeText(string text, double fontSize, Brush brush, double ppd = 1.0)
    {
        return new FormattedText(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            TickTypeface,
            fontSize,
            brush,
            ppd);
    }

    // ── Pen / brush factory helpers ────────────────────────────────────────

    private static Pen FreezePen(Pen pen)   { pen.Freeze();   return pen; }
    private static Brush FreezeBrush(Brush b) { b.Freeze(); return b; }

    private static Pen MakeDashedPen()
    {
        var pen = new Pen(new SolidColorBrush(Color.FromRgb(100, 149, 237)), 1.0)
        {
            DashStyle = new DashStyle(new double[] { 4, 3 }, 0),
        };
        pen.Freeze();
        return pen;
    }
}
