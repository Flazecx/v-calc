using System;
using System.Collections.Generic;
using System.Windows;

namespace Lueftungstool.Wpf.Services.Schema;

public static class HvacSymbolRenderer
{
    // Width-to-height aspect ratio used by TallCentered fit mode.
    // A value of 0.50 gives a portrait rect suited to tall HVAC column symbols
    // while allowing the wider normalized geometry to be clearly legible.
    private const double TallCenteredAspectRatio = 0.50;

    public static IEnumerable<SymbolLine> TransformLines(HvacSymbolData symbol, Rect targetRect)
    {
        GetTransform(symbol, targetRect, out double scaleX, out double scaleY, out double offsetX, out double offsetY);

        foreach (var line in symbol.Lines)
        {
            yield return new SymbolLine(
                Transform(line.Start, scaleX, scaleY, offsetX, offsetY),
                Transform(line.End, scaleX, scaleY, offsetX, offsetY));
        }
    }

    public static IEnumerable<SymbolArc> TransformArcs(HvacSymbolData symbol, Rect targetRect)
    {
        GetTransform(symbol, targetRect, out double scaleX, out double scaleY, out double offsetX, out double offsetY);

        foreach (var arc in symbol.Arcs)
        {
            yield return new SymbolArc(
                Transform(arc.Center, scaleX, scaleY, offsetX, offsetY),
                arc.RadiusX * scaleX,
                arc.RadiusY * scaleY,
                arc.StartAngleDeg,
                arc.SweepAngleDeg);
        }
    }

    public static IEnumerable<SymbolPolyline> TransformPolylines(HvacSymbolData symbol, Rect targetRect)
    {
        GetTransform(symbol, targetRect, out double scaleX, out double scaleY, out double offsetX, out double offsetY);

        foreach (var poly in symbol.Polylines)
        {
            var pts = new List<Point>(poly.Points.Count);
            foreach (var p in poly.Points)
            {
                pts.Add(Transform(p, scaleX, scaleY, offsetX, offsetY));
            }

            yield return new SymbolPolyline(pts, poly.Closed);
        }
    }

    /// <summary>
    /// Transformiert Symbol-Beschriftungen in den Zielraum: Position skaliert/verschoben
    /// wie die Geometrie, Texthöhe in Pixel (uniformer Massstab).
    /// </summary>
    public static IEnumerable<(Point Position, string Text, double Height, SymbolTextAnchor Anchor)> TransformTexts(
        HvacSymbolData symbol, Rect targetRect)
    {
        GetTransform(symbol, targetRect, out double scaleX, out double scaleY, out double offsetX, out double offsetY);
        double heightScale = Math.Min(scaleX, scaleY);

        foreach (var t in symbol.Texts)
        {
            yield return (
                Transform(t.Position, scaleX, scaleY, offsetX, offsetY),
                t.Text,
                t.Height * heightScale,
                t.Anchor);
        }
    }

    public static Point TransformInletAnchor(HvacSymbolData symbol, Rect targetRect)
    {
        GetTransform(symbol, targetRect, out double scaleX, out double scaleY, out double offsetX, out double offsetY);
        return Transform(symbol.InletAnchor, scaleX, scaleY, offsetX, offsetY);
    }

    public static Point TransformOutletAnchor(HvacSymbolData symbol, Rect targetRect)
    {
        GetTransform(symbol, targetRect, out double scaleX, out double scaleY, out double offsetX, out double offsetY);
        return Transform(symbol.OutletAnchor, scaleX, scaleY, offsetX, offsetY);
    }

    /// <summary>
    /// Anschlusspunkt für Verbindungs-/Signallinien in Zielraum-Koordinaten: die Mitte des
    /// Symbol-„Kopfes" (Fühler-Bubble bzw. Motor-/Wächter-Kasten), NICHT der untere Stiel/Strich.
    /// Reihenfolge: expliziter <see cref="HvacSymbolData.MarkerAnchor"/> → erster 360°-Bogen
    /// (Fühler/Motor haben einen Kreis) → Mitte der Zielbox.
    /// </summary>
    public static Point TransformMarkerAnchor(HvacSymbolData symbol, Rect targetRect)
    {
        GetTransform(symbol, targetRect, out double scaleX, out double scaleY, out double offsetX, out double offsetY);

        if (symbol.MarkerAnchor is { } marker)
            return Transform(marker, scaleX, scaleY, offsetX, offsetY);

        foreach (var arc in symbol.Arcs)
        {
            if (Math.Abs(arc.SweepAngleDeg - 360.0) < 0.01)
                return Transform(arc.Center, scaleX, scaleY, offsetX, offsetY);
        }

        return new Point(
            targetRect.X + targetRect.Width / 2.0,
            targetRect.Y + targetRect.Height / 2.0);
    }

    /// <summary>
    /// Wie <see cref="TransformMarkerAnchor"/>, liefert aber zusätzlich den horizontalen Radius des
    /// Symbol-„Kopfes" in Zielraum-Einheiten (Bogenradius bei Fühler/Motor, sonst halbe Kastenbreite
    /// <see cref="HvacSymbolData.MarkerHalfWidth"/>, sonst kleiner Fallback). Für das Andocken von
    /// Verbindungs-/Signallinien an die AUSSENKANTE statt ins Zentrum.
    /// </summary>
    public static (Point Center, double RadiusX) TransformMarkerHead(HvacSymbolData symbol, Rect targetRect)
    {
        GetTransform(symbol, targetRect, out double scaleX, out double scaleY, out double offsetX, out double offsetY);

        SymbolArc? circle = null;
        foreach (var arc in symbol.Arcs)
        {
            if (Math.Abs(arc.SweepAngleDeg - 360.0) < 0.01) { circle = arc; break; }
        }

        Point center;
        if (symbol.MarkerAnchor is { } marker)
            center = Transform(marker, scaleX, scaleY, offsetX, offsetY);
        else if (circle is { } c1)
            center = Transform(c1.Center, scaleX, scaleY, offsetX, offsetY);
        else
            center = new Point(targetRect.X + targetRect.Width / 2.0, targetRect.Y + targetRect.Height / 2.0);

        double radiusX =
            circle is { } c2 ? c2.RadiusX * scaleX :
            symbol.MarkerHalfWidth > 0 ? symbol.MarkerHalfWidth * scaleX :
            6.0;

        return (center, radiusX);
    }

    public static Rect TransformViewBoxBounds(HvacSymbolData symbol, Rect targetRect)
    {
        GetTransform(symbol, targetRect, out double scaleX, out double scaleY, out double offsetX, out double offsetY);

        var viewBoxWidth = symbol.ViewBoxWidth <= 0 ? 1.0 : symbol.ViewBoxWidth;
        var viewBoxHeight = symbol.ViewBoxHeight <= 0 ? 1.0 : symbol.ViewBoxHeight;

        var topLeft = Transform(new Point(0, 0), scaleX, scaleY, offsetX, offsetY);
        var bottomRight = Transform(new Point(viewBoxWidth, viewBoxHeight), scaleX, scaleY, offsetX, offsetY);

        var left = Math.Min(topLeft.X, bottomRight.X);
        var top = Math.Min(topLeft.Y, bottomRight.Y);
        var right = Math.Max(topLeft.X, bottomRight.X);
        var bottom = Math.Max(topLeft.Y, bottomRight.Y);

        return new Rect(new Point(left, top), new Point(right, bottom));
    }

    private static Point Transform(Point p, double scaleX, double scaleY, double offsetX, double offsetY)
        => new(offsetX + p.X * scaleX, offsetY + p.Y * scaleY);

    private static void GetTransform(
        HvacSymbolData symbol,
        Rect targetRect,
        out double scaleX,
        out double scaleY,
        out double offsetX,
        out double offsetY)
    {
        double viewBoxWidth = symbol.ViewBoxWidth <= 0 ? 1.0 : symbol.ViewBoxWidth;
        double viewBoxHeight = symbol.ViewBoxHeight <= 0 ? 1.0 : symbol.ViewBoxHeight;

        double contentX = targetRect.X + targetRect.Width * symbol.PaddingLeft;
        double contentY = targetRect.Y + targetRect.Height * symbol.PaddingTop;
        double contentWidth = targetRect.Width * (1.0 - symbol.PaddingLeft - symbol.PaddingRight);
        double contentHeight = targetRect.Height * (1.0 - symbol.PaddingTop - symbol.PaddingBottom);

        if (contentWidth < 0) contentWidth = 0;
        if (contentHeight < 0) contentHeight = 0;

        double fitWidth, fitHeight;
        switch (symbol.FitMode)
        {
            case SymbolFitMode.SquareCentered:
                double side = Math.Min(contentWidth, contentHeight) * symbol.FillFactor;
                fitWidth = side;
                fitHeight = side;
                break;
            case SymbolFitMode.TallCentered:
                fitHeight = contentHeight * symbol.FillFactor;
                fitWidth = Math.Min(contentWidth, fitHeight * TallCenteredAspectRatio);
                break;
            case SymbolFitMode.WideCentered:
                // WideCentered fills both axes by FillFactor, identical math to Uniform.
                // The semantic distinction is that WideCentered is explicitly intended for
                // horizontally-dominant symbols; future callers can distinguish modes even
                // if the current fill formula is the same.
                fitWidth = contentWidth * symbol.FillFactor;
                fitHeight = contentHeight * symbol.FillFactor;
                break;
            default: // Uniform
                fitWidth = contentWidth * symbol.FillFactor;
                fitHeight = contentHeight * symbol.FillFactor;
                break;
        }

        double fitX = contentX + (contentWidth - fitWidth) / 2.0;
        double fitY = contentY + (contentHeight - fitHeight) / 2.0;

        if (symbol.StretchMode == SymbolStretchMode.UniformOnly)
        {
            double sx = fitWidth / viewBoxWidth;
            double sy = fitHeight / viewBoxHeight;
            double scale = Math.Min(sx, sy);

            scaleX = scale;
            scaleY = scale;
        }
        else
        {
            scaleX = fitWidth / viewBoxWidth;
            scaleY = fitHeight / viewBoxHeight;
        }

        double drawWidth = viewBoxWidth * scaleX;
        double drawHeight = viewBoxHeight * scaleY;

        offsetX = fitX + (fitWidth - drawWidth) / 2.0;
        offsetY = fitY + (fitHeight - drawHeight) / 2.0;
    }
}