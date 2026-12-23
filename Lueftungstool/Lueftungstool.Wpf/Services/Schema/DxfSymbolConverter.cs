using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using IxMilia.Dxf;
using IxMilia.Dxf.Blocks;
using IxMilia.Dxf.Entities;

namespace Lueftungstool.Wpf.Services.Schema;

/// <summary>
/// Konvertiert eine benannte DXF-Block-Definition (CAD-Export) in ein
/// <see cref="HvacSymbolData"/> für den Schema-Renderer.
/// <para>
/// Regeln: Geometrie steht in Weltkoordinaten →
/// Basispunkt abziehen; CAD rechnet Y nach oben, WPF nach unten → Y spiegeln;
/// anschliessend auf den ViewBox-Ursprung (0,0) verschieben. Vorkommende
/// Entity-Typen: LINE, CIRCLE, ARC, ELLIPSE, MTEXT (kein SPLINE/HATCH/POLYLINE).
/// Bögen/Ellipsen werden in Polylinien gesampelt (umgeht Rotations-/Winkel-
/// Feinheiten und funktioniert auch für nicht-achsparallele Ellipsen).
/// </para>
/// </summary>
public static class DxfSymbolConverter
{
    public static HvacSymbolData Convert(DxfBlock block)
    {
        double bx = block.BasePoint.X, by = block.BasePoint.Y;

        // Welt → lokal (Basispunkt abziehen, Y spiegeln).
        Point Loc(double x, double y) => new(x - bx, -(y - by));

        var rawLines = new List<(Point a, Point b)>();
        var rawCircles = new List<(Point c, double r)>();
        var rawPolys = new List<List<Point>>();
        var rawTexts = new List<(Point p, string s, double h, SymbolTextAnchor anchor)>();

        foreach (var e in block.Entities)
        {
            switch (e)
            {
                case DxfLine l:
                    rawLines.Add((Loc(l.P1.X, l.P1.Y), Loc(l.P2.X, l.P2.Y)));
                    break;

                case DxfArc ar:
                    rawPolys.Add(ArcPoints(ar).Select(p => Loc(p.X, p.Y)).ToList());
                    break;

                case DxfCircle c:
                    rawCircles.Add((Loc(c.Center.X, c.Center.Y), c.Radius));
                    break;

                case DxfEllipse el:
                    rawPolys.Add(EllipsePoints(el).Select(p => Loc(p.X, p.Y)).ToList());
                    break;

                case DxfMText m:
                    var s = CleanMText(m.Text);
                    if (!string.IsNullOrEmpty(s))
                        rawTexts.Add((Loc(m.InsertionPoint.X, m.InsertionPoint.Y), s, m.InitialTextHeight, MapAnchor(m.AttachmentPoint)));
                    break;
            }
        }

        // Bounding-Box über alle Geometrie- und Textpunkte.
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        void U(Point p) { if (p.X < minX) minX = p.X; if (p.X > maxX) maxX = p.X; if (p.Y < minY) minY = p.Y; if (p.Y > maxY) maxY = p.Y; }
        foreach (var (a, b) in rawLines) { U(a); U(b); }
        foreach (var (c, r) in rawCircles) { U(new Point(c.X - r, c.Y - r)); U(new Point(c.X + r, c.Y + r)); }
        foreach (var poly in rawPolys) foreach (var p in poly) U(p);
        foreach (var (p, _, _, _) in rawTexts) U(p);

        if (maxX <= minX || maxY <= minY)
            return new HvacSymbolData(); // leerer/degenerierter Block → Standard

        double w = maxX - minX, h = maxY - minY;
        Point Shift(Point p) => new(p.X - minX, p.Y - minY); // auf ViewBox-Ursprung

        return new HvacSymbolData
        {
            ViewBoxWidth = w,
            ViewBoxHeight = h,
            StretchMode = SymbolStretchMode.UniformOnly, // Seitenverhältnis erhalten
            FitMode = SymbolFitMode.Uniform,
            FillFactor = 0.92,
            PaddingLeft = 0.04,
            PaddingRight = 0.04,
            PaddingTop = 0.04,
            PaddingBottom = 0.04,
            RequiresBackgroundFill = true, // weiße Fläche, damit Track-Linie nicht durchscheint
            Lines = rawLines.Select(t => new SymbolLine(Shift(t.a), Shift(t.b))).ToList(),
            Arcs = rawCircles.Select(t => new SymbolArc(Shift(t.c), t.r, t.r, 0, 360)).ToList(),
            Polylines = rawPolys.Select(poly => new SymbolPolyline(poly.Select(Shift).ToList())).ToList(),
            Texts = rawTexts.Select(t => new SymbolText(Shift(t.p), t.s, t.h, t.anchor)).ToList(),
        };
    }

    private static SymbolTextAnchor MapAnchor(DxfAttachmentPoint a) => a switch
    {
        DxfAttachmentPoint.TopLeft => SymbolTextAnchor.TopLeft,
        DxfAttachmentPoint.TopCenter => SymbolTextAnchor.TopCenter,
        DxfAttachmentPoint.TopRight => SymbolTextAnchor.TopRight,
        DxfAttachmentPoint.MiddleLeft => SymbolTextAnchor.MiddleLeft,
        DxfAttachmentPoint.MiddleCenter => SymbolTextAnchor.MiddleCenter,
        DxfAttachmentPoint.MiddleRight => SymbolTextAnchor.MiddleRight,
        DxfAttachmentPoint.BottomLeft => SymbolTextAnchor.BottomLeft,
        DxfAttachmentPoint.BottomCenter => SymbolTextAnchor.BottomCenter,
        DxfAttachmentPoint.BottomRight => SymbolTextAnchor.BottomRight,
        _ => SymbolTextAnchor.MiddleCenter,
    };

    private static IEnumerable<(double X, double Y)> ArcPoints(DxfArc a)
    {
        double s = a.StartAngle * Math.PI / 180, e = a.EndAngle * Math.PI / 180;
        if (e <= s) e += 2 * Math.PI;
        const int n = 24;
        for (int i = 0; i <= n; i++)
        {
            double t = s + (e - s) * i / n;
            yield return (a.Center.X + a.Radius * Math.Cos(t), a.Center.Y + a.Radius * Math.Sin(t));
        }
    }

    private static IEnumerable<(double X, double Y)> EllipsePoints(DxfEllipse el)
    {
        double mx = el.MajorAxis.X, my = el.MajorAxis.Y;
        double nx = -my * el.MinorAxisRatio, ny = mx * el.MinorAxisRatio; // 90°-Perpendikel * Achsverhältnis
        double s = el.StartParameter, e = el.EndParameter;
        if (e <= s) e += 2 * Math.PI;
        const int n = 32;
        for (int i = 0; i <= n; i++)
        {
            double t = s + (e - s) * i / n;
            yield return (el.Center.X + Math.Cos(t) * mx + Math.Sin(t) * nx,
                          el.Center.Y + Math.Cos(t) * my + Math.Sin(t) * ny);
        }
    }

    /// <summary>Entfernt MTEXT-Formatcodes (z. B. <c>{\fArial;F7}</c> → <c>F7</c>).</summary>
    private static string CleanMText(string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        var t = raw;
        int semi = t.LastIndexOf(';');
        if (semi >= 0) t = t[(semi + 1)..];
        return t.Replace("{", "").Replace("}", "").Replace("\\P", " ").Trim();
    }
}
