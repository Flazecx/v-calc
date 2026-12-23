using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Lueftungstool.Wpf.Views.Controls;

/// <summary>
/// Zeichen-Primitive für technische Schemata: Richtungspfeile, verrundete
/// Manhattan-Pfade und Kreuzungssprünge.
/// </summary>
/// <remarks>
/// <para>
/// Bewusst frei von jedem Bezug auf Schaltschrank oder MSRL — die Primitive sind
/// auch für das Schema-Tab (Regelkreis-Linien haben heute keine Pfeilspitzen) und
/// das Leitungsnetz brauchbar.
/// </para>
/// <para>
/// <b>Kreuzungssprünge</b> sind das Merkmal, an dem man eine echte Schaltung von
/// einem Kästchen-Diagramm unterscheidet: kreuzen sich zwei Leitungen ohne
/// Verbindung, springt die eine über die andere. Ohne das bleibt unklar, ob an der
/// Kreuzung ein Knoten sitzt.
/// </para>
/// <para>
/// Alle Koordinaten in WPF-Konvention: X nach rechts, Y nach <b>unten</b>.
/// </para>
/// </remarks>
public static class SchematicDraw
{
    /// <summary>Vorgabe-Eckenradius für Manhattan-Pfade.</summary>
    public const double CornerRadius = 4.0;

    /// <summary>Vorgabe-Radius eines Kreuzungssprungs.</summary>
    public const double HopRadius = 3.5;

    /// <summary>Abstand, den ein Sprung von einer Ecke einhalten muss, damit beides Platz hat.</summary>
    public const double HopCornerClearance = 8.0;

    private const double Eps = 0.5;

    // ── Pfeilspitzen ─────────────────────────────────────────────────────────

    /// <summary>
    /// Gefüllte Pfeilspitze mit Spitze bei <paramref name="tip"/>, zeigend in
    /// <paramref name="direction"/>. Nicht normierte Richtung ist erlaubt.
    /// </summary>
    public static StreamGeometry ArrowHead(Point tip, Vector direction, double length = 8.0, double halfWidth = 3.0)
    {
        if (direction.Length < 1e-9) direction = new Vector(1, 0);
        direction.Normalize();

        // Senkrechte zur Richtung (in Y-nach-unten-Koordinaten).
        var normal = new Vector(-direction.Y, direction.X);
        var basis = tip - direction * length;

        var geo = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(tip, isFilled: true, isClosed: true);
            ctx.LineTo(basis + normal * halfWidth, isStroked: false, isSmoothJoin: false);
            ctx.LineTo(basis - normal * halfWidth, isStroked: false, isSmoothJoin: false);
        }
        geo.Freeze();
        return geo;
    }

    // ── Kreuzungssprünge ─────────────────────────────────────────────────────

    /// <summary>
    /// Liefert die Kreuzungspunkte auf dem <b>waagrechten</b> Segment
    /// <paramref name="a"/>→<paramref name="b"/> gegen die <b>senkrechten</b> Anteile von
    /// <paramref name="others"/>, sortiert in Laufrichtung.
    /// </summary>
    /// <remarks>
    /// Konvention: waagrecht springt über senkrecht. Damit springt bei jeder Kreuzung
    /// genau eine der beiden Leitungen, und zwar reproduzierbar — sonst springen beide
    /// oder keine. Berührungen an den Segmentenden zählen nicht als Kreuzung
    /// (dort sitzt ein echter Knoten).
    /// </remarks>
    public static IReadOnlyList<Point> HopsOnHorizontalSegment(
        Point a, Point b, IEnumerable<(Point A, Point B)> others)
    {
        if (Math.Abs(a.Y - b.Y) > Eps) return [];   // nicht waagrecht
        if (Math.Abs(a.X - b.X) < Eps) return [];   // entartet

        double y = a.Y;
        double xMin = Math.Min(a.X, b.X);
        double xMax = Math.Max(a.X, b.X);

        var hits = new List<double>();

        foreach (var (oa, ob) in others)
        {
            if (Math.Abs(oa.X - ob.X) > Eps) continue;   // nicht senkrecht
            double x = oa.X;

            // Kreuzung muss echt im Inneren beider Segmente liegen.
            if (x <= xMin + Eps || x >= xMax - Eps) continue;

            double oyMin = Math.Min(oa.Y, ob.Y);
            double oyMax = Math.Max(oa.Y, ob.Y);
            if (y <= oyMin + Eps || y >= oyMax - Eps) continue;

            hits.Add(x);
        }

        if (hits.Count == 0) return [];

        // In Laufrichtung sortieren und zu nah beieinanderliegende zusammenfassen.
        bool nachRechts = b.X > a.X;
        hits.Sort();
        if (!nachRechts) hits.Reverse();

        var result = new List<Point>(hits.Count);
        double? letzte = null;
        foreach (double x in hits)
        {
            if (letzte is { } l && Math.Abs(x - l) < 2 * HopRadius + 1) continue;

            // Nicht direkt in eine Ecke springen.
            if (Math.Abs(x - a.X) < HopCornerClearance) continue;
            if (Math.Abs(x - b.X) < HopCornerClearance) continue;

            result.Add(new Point(x, y));
            letzte = x;
        }

        return result;
    }

    // ── Pfadaufbau ───────────────────────────────────────────────────────────

    /// <summary>
    /// Baut einen Manhattan-Pfad mit verrundeten Ecken und optionalen
    /// Kreuzungssprüngen.
    /// </summary>
    /// <param name="points">Stützpunkte, mindestens zwei.</param>
    /// <param name="hopsPerSegment">
    /// Sprungpunkte je Segment (Index 0 = Segment <c>points[0]→points[1]</c>);
    /// <c>null</c> = keine Sprünge.
    /// </param>
    public static StreamGeometry BuildPath(
        IReadOnlyList<Point> points,
        double cornerRadius = CornerRadius,
        Func<int, IReadOnlyList<Point>>? hopsPerSegment = null,
        double hopRadius = HopRadius)
    {
        var geo = new StreamGeometry();
        if (points is null || points.Count < 2)
        {
            geo.Freeze();
            return geo;
        }

        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(points[0], isFilled: false, isClosed: false);
            var cursor = points[0];

            for (int i = 0; i < points.Count - 1; i++)
            {
                var segStart = points[i];
                var segEnd = points[i + 1];

                // Vor einer Ecke früher abbiegen, damit Platz für den Bogen bleibt.
                var zielAufSegment = segEnd;
                double radius = 0;

                if (i + 2 < points.Count && cornerRadius > 0)
                {
                    var nach = points[i + 2];
                    radius = ClampRadius(cornerRadius, segStart, segEnd, nach);
                    zielAufSegment = Verkuerzt(segEnd, segStart, radius);
                }

                // Sprünge auf diesem Segment.
                foreach (var hop in hopsPerSegment?.Invoke(i) ?? [])
                {
                    if (!ZwischenPunkten(hop, cursor, zielAufSegment)) continue;

                    var richtung = Richtung(segStart, segEnd);
                    var vorHop = hop - richtung * hopRadius;
                    var nachHop = hop + richtung * hopRadius;

                    ctx.LineTo(vorHop, isStroked: true, isSmoothJoin: false);
                    ctx.ArcTo(nachHop, new Size(hopRadius, hopRadius), 0, false,
                        // Y zeigt nach unten: nach rechts laufend wölbt sich
                        // "Clockwise" nach oben, nach links laufend genau umgekehrt.
                        richtung.X >= 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise,
                        isStroked: true, isSmoothJoin: true);
                    cursor = nachHop;
                }

                ctx.LineTo(zielAufSegment, isStroked: true, isSmoothJoin: false);
                cursor = zielAufSegment;

                // Ecke ausrunden: Bogen zum Startpunkt des nächsten Segments.
                if (radius > 0 && i + 2 < points.Count)
                {
                    var nach = points[i + 2];
                    var eckAus = Verkuerzt(segEnd, nach, radius);
                    ctx.ArcTo(eckAus, new Size(radius, radius), 0, false,
                        EckenRichtung(segStart, segEnd, nach),
                        isStroked: true, isSmoothJoin: true);
                    cursor = eckAus;
                }
            }
        }

        geo.Freeze();
        return geo;
    }

    // ── Hilfen ───────────────────────────────────────────────────────────────

    private static Vector Richtung(Point von, Point nach)
    {
        var v = nach - von;
        if (v.Length < 1e-9) return new Vector(1, 0);
        v.Normalize();
        return v;
    }

    /// <summary>Punkt auf der Strecke <paramref name="ecke"/>→<paramref name="richtungAuf"/>, <paramref name="d"/> von der Ecke entfernt.</summary>
    private static Point Verkuerzt(Point ecke, Point richtungAuf, double d)
        => ecke + Richtung(ecke, richtungAuf) * d;

    private static double ClampRadius(double wunsch, Point vor, Point ecke, Point nach)
    {
        double a = (ecke - vor).Length;
        double b = (nach - ecke).Length;
        return Math.Max(0, Math.Min(wunsch, Math.Min(a, b) / 2.0));
    }

    private static bool ZwischenPunkten(Point p, Point a, Point b)
    {
        double min = Math.Min(a.X, b.X) - Eps, max = Math.Max(a.X, b.X) + Eps;
        if (p.X < min || p.X > max) return false;
        min = Math.Min(a.Y, b.Y) - Eps; max = Math.Max(a.Y, b.Y) + Eps;
        return p.Y >= min && p.Y <= max;
    }

    /// <summary>
    /// Drehsinn der Ecke, damit der Ausrundungsbogen innen und nicht aussen liegt.
    /// Kreuzprodukt in Y-nach-unten-Koordinaten.
    /// </summary>
    private static SweepDirection EckenRichtung(Point vor, Point ecke, Point nach)
    {
        var e = ecke - vor;
        var a = nach - ecke;
        double kreuz = e.X * a.Y - e.Y * a.X;
        return kreuz > 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise;
    }
}
