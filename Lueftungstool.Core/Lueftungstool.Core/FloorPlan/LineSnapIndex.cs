using System;
using System.Collections.Generic;

namespace Lueftungstool.Core.FloorPlan;

/// <summary>
/// Räumlicher Index über die Liniensegmente eines Grundrisses für das Einrasten beim
/// manuellen Raum-Zeichnen (Linien-Snap). Endpunkte haben Vorrang vor Punkten auf der
/// Linie (Lotpunkt), damit Wandecken bevorzugt getroffen werden.
///
/// Die Segmente werden einmalig in ein gleichmässiges Gitter einsortiert; eine Abfrage
/// prüft nur die Segmente der Zellen im Toleranzradius statt alle Linien des Plans.
/// Koordinaten sind beliebig (hier: Canvas-Koordinaten des Grundriss-Tabs) – die
/// Toleranz muss in denselben Einheiten übergeben werden.
/// </summary>
public sealed class LineSnapIndex
{
    /// <summary>Ergebnis einer Snap-Abfrage.</summary>
    /// <param name="IsEndpoint">True = Linien-Endpunkt (Wandecke), false = Lotpunkt auf der Linie.</param>
    public readonly record struct SnapResult(double X, double Y, bool IsEndpoint);

    private readonly struct Segment
    {
        public readonly double X1, Y1, X2, Y2;
        public Segment(double x1, double y1, double x2, double y2)
        { X1 = x1; Y1 = y1; X2 = x2; Y2 = y2; }
    }

    private readonly List<Segment> _segments = new();
    private readonly Dictionary<(int Cx, int Cy), List<int>> _grid = new();
    private readonly double _cellSize;

    public LineSnapIndex(
        IEnumerable<(double X1, double Y1, double X2, double Y2)> segments,
        double cellSize = 32.0)
    {
        _cellSize = cellSize > 0 ? cellSize : 32.0;

        foreach (var (x1, y1, x2, y2) in segments)
        {
            int index = _segments.Count;
            _segments.Add(new Segment(x1, y1, x2, y2));

            // Segment in alle Zellen seiner Bounding-Box eintragen. Grundriss-Linien sind
            // überwiegend kurz (Wandstücke), damit bleibt die Streuung klein.
            var (minCx, minCy) = Cell(Math.Min(x1, x2), Math.Min(y1, y2));
            var (maxCx, maxCy) = Cell(Math.Max(x1, x2), Math.Max(y1, y2));
            for (int cx = minCx; cx <= maxCx; cx++)
            for (int cy = minCy; cy <= maxCy; cy++)
            {
                if (!_grid.TryGetValue((cx, cy), out var list))
                    _grid[(cx, cy)] = list = new List<int>();
                list.Add(index);
            }
        }
    }

    public int SegmentCount => _segments.Count;

    /// <summary>
    /// Sucht den besten Fangpunkt im Umkreis von <paramref name="tolerance"/> um (x, y).
    /// Endpunkte gewinnen gegen Lotpunkte, auch wenn ein Lotpunkt geringfügig näher liegt.
    /// </summary>
    public bool TrySnap(double x, double y, double tolerance, out SnapResult result)
    {
        result = default;
        if (tolerance <= 0 || _segments.Count == 0) return false;

        double bestEndpointDist = double.MaxValue;
        (double X, double Y) bestEndpoint = default;
        double bestOnLineDist = double.MaxValue;
        (double X, double Y) bestOnLine = default;

        double tolSq = tolerance * tolerance;

        var (minCx, minCy) = Cell(x - tolerance, y - tolerance);
        var (maxCx, maxCy) = Cell(x + tolerance, y + tolerance);

        // Ein Segment kann in mehreren Zellen liegen – Doppelprüfungen sind billiger als ein Set,
        // solange der Toleranzradius nur wenige Zellen umfasst; zur Sicherheit trotzdem markieren.
        var seen = new HashSet<int>();

        for (int cx = minCx; cx <= maxCx; cx++)
        for (int cy = minCy; cy <= maxCy; cy++)
        {
            if (!_grid.TryGetValue((cx, cy), out var list)) continue;

            foreach (var i in list)
            {
                if (!seen.Add(i)) continue;
                var s = _segments[i];

                CheckEndpoint(s.X1, s.Y1, x, y, tolSq, ref bestEndpointDist, ref bestEndpoint);
                CheckEndpoint(s.X2, s.Y2, x, y, tolSq, ref bestEndpointDist, ref bestEndpoint);

                // Lotpunkt auf das Segment (auf die Strecke begrenzt).
                double dx = s.X2 - s.X1, dy = s.Y2 - s.Y1;
                double lenSq = dx * dx + dy * dy;
                if (lenSq < 1e-12) continue;

                double t = ((x - s.X1) * dx + (y - s.Y1) * dy) / lenSq;
                if (t <= 0 || t >= 1) continue; // Endbereiche deckt die Endpunkt-Prüfung ab
                double px = s.X1 + t * dx, py = s.Y1 + t * dy;
                double distSq = (px - x) * (px - x) + (py - y) * (py - y);
                if (distSq <= tolSq && distSq < bestOnLineDist)
                {
                    bestOnLineDist = distSq;
                    bestOnLine = (px, py);
                }
            }
        }

        if (bestEndpointDist < double.MaxValue)
        {
            result = new SnapResult(bestEndpoint.X, bestEndpoint.Y, IsEndpoint: true);
            return true;
        }
        if (bestOnLineDist < double.MaxValue)
        {
            result = new SnapResult(bestOnLine.X, bestOnLine.Y, IsEndpoint: false);
            return true;
        }
        return false;
    }

    private static void CheckEndpoint(
        double ex, double ey, double x, double y, double tolSq,
        ref double bestDistSq, ref (double X, double Y) best)
    {
        double distSq = (ex - x) * (ex - x) + (ey - y) * (ey - y);
        if (distSq <= tolSq && distSq < bestDistSq)
        {
            bestDistSq = distSq;
            best = (ex, ey);
        }
    }

    private (int, int) Cell(double x, double y)
        => ((int)Math.Floor(x / _cellSize), (int)Math.Floor(y / _cellSize));
}
