using System;
using System.Collections.Generic;

namespace Lueftungstool.Core.FloorPlan;

/// <summary>
/// Reine, testbare Polygon-Bearbeitungen für die manuelle Korrektur erkannter Räume im
/// Grundriss (Vertex einfügen/entfernen). Das Verschieben eines Vertex ist ein direkter
/// Listen-Zugriff und braucht keine Hilfsfunktion.
/// </summary>
public static class PolygonEditing
{
    /// <summary>
    /// Fügt einen neuen Eckpunkt auf der Kante ein, die <paramref name="point"/> am nächsten
    /// liegt. So lässt sich ein Polygon an der gewünschten Stelle verfeinern.
    /// </summary>
    public static List<(double X, double Y)> InsertVertexOnNearestEdge(
        IReadOnlyList<(double X, double Y)> polygon, (double X, double Y) point)
    {
        var result = new List<(double X, double Y)>(polygon);
        if (polygon.Count < 2)
        {
            result.Add(point);
            return result;
        }

        int bestEdge = 0;
        double bestDist = double.MaxValue;
        for (int i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Count];
            var d = PointToSegmentDistance(point, a, b);
            if (d < bestDist)
            {
                bestDist = d;
                bestEdge = i;
            }
        }

        // Zwischen Kanten-Start und -Ende einfügen.
        result.Insert(bestEdge + 1, point);
        return result;
    }

    /// <summary>
    /// Entfernt den Eckpunkt an <paramref name="index"/>. Gibt <c>null</c> zurück, wenn dadurch
    /// weniger als 3 Punkte übrig blieben (kein gültiges Polygon mehr) oder der Index ungültig ist.
    /// </summary>
    public static List<(double X, double Y)>? RemoveVertexAt(
        IReadOnlyList<(double X, double Y)> polygon, int index)
    {
        if (polygon.Count <= 3) return null;
        if (index < 0 || index >= polygon.Count) return null;

        var result = new List<(double X, double Y)>(polygon);
        result.RemoveAt(index);
        return result;
    }

    /// <summary>
    /// Teilt ein einfaches Polygon entlang der Geraden durch <paramref name="p1"/> und
    /// <paramref name="p2"/> in zwei Polygone. Gibt <c>null</c> zurück, wenn die Gerade den
    /// Rand nicht in genau zwei Kanten schneidet (z.B. Trennlinie verfehlt den Raum oder ein
    /// konkaver Raum würde in mehr als zwei Teile zerfallen).
    /// </summary>
    public static (List<(double X, double Y)> A, List<(double X, double Y)> B)? SplitByChord(
        IReadOnlyList<(double X, double Y)> polygon,
        (double X, double Y) p1, (double X, double Y) p2)
    {
        int n = polygon.Count;
        if (n < 3) return null;

        var hits = new List<(int Edge, (double X, double Y) Point)>();
        for (int k = 0; k < n; k++)
        {
            var a = polygon[k];
            var b = polygon[(k + 1) % n];
            if (LineSegmentIntersection(p1, p2, a, b, out var pt))
            {
                // Schnitt durch einen Eckpunkt zählt sonst doppelt → deduplizieren.
                bool dup = hits.Exists(h =>
                    PolygonMath.Distance(h.Point.X, h.Point.Y, pt.X, pt.Y) < 1e-6);
                if (!dup) hits.Add((k, pt));
            }
        }

        if (hits.Count != 2) return null;

        hits.Sort((x, y) => x.Edge.CompareTo(y.Edge));
        var (pEdge, ip) = hits[0];
        var (qEdge, iq) = hits[1];

        // Teil A: Schnittpunkt auf Kante p → Eckpunkte bis Kante q → Schnittpunkt auf q.
        var polyA = new List<(double X, double Y)> { ip };
        for (int k = pEdge + 1; k <= qEdge; k++) polyA.Add(polygon[k]);
        polyA.Add(iq);

        // Teil B: Schnittpunkt auf q → restliche Eckpunkte (umlaufend) → Schnittpunkt auf p.
        var polyB = new List<(double X, double Y)> { iq };
        for (int k = qEdge + 1; k < n; k++) polyB.Add(polygon[k]);
        for (int k = 0; k <= pEdge; k++) polyB.Add(polygon[k]);
        polyB.Add(ip);

        if (polyA.Count < 3 || polyB.Count < 3) return null;
        if (Math.Abs(PolygonMath.ComputeAreaM2(polyA)) < 1e-12) return null;
        if (Math.Abs(PolygonMath.ComputeAreaM2(polyB)) < 1e-12) return null;

        return (polyA, polyB);
    }

    /// <summary>
    /// Schnittpunkt der (unendlichen) Geraden durch <paramref name="l1"/>/<paramref name="l2"/>
    /// mit dem Segment <paramref name="a"/>–<paramref name="b"/>. True, wenn der Schnitt auf dem
    /// Segment liegt.
    /// </summary>
    private static bool LineSegmentIntersection(
        (double X, double Y) l1, (double X, double Y) l2,
        (double X, double Y) a, (double X, double Y) b,
        out (double X, double Y) point)
    {
        point = default;
        double rx = l2.X - l1.X, ry = l2.Y - l1.Y;   // Geraden-Richtung
        double sx = b.X - a.X, sy = b.Y - a.Y;        // Segment-Richtung
        double denom = rx * sy - ry * sx;
        if (Math.Abs(denom) < 1e-12) return false;     // parallel

        double u = ((a.X - l1.X) * ry - (a.Y - l1.Y) * rx) / denom;
        if (u < 0.0 || u > 1.0) return false;          // Schnitt nicht innerhalb des Segments

        point = (a.X + u * sx, a.Y + u * sy);
        return true;
    }

    private static double PointToSegmentDistance(
        (double X, double Y) p, (double X, double Y) a, (double X, double Y) b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        double lenSq = dx * dx + dy * dy;
        if (lenSq < 1e-12)
            return PolygonMath.Distance(p.X, p.Y, a.X, a.Y);

        double t = ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lenSq;
        t = Math.Clamp(t, 0.0, 1.0);
        double projX = a.X + t * dx, projY = a.Y + t * dy;
        return PolygonMath.Distance(p.X, p.Y, projX, projY);
    }
}
