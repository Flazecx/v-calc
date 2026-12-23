using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Core.FloorPlan;

public static class PolygonMath
{
    public static double ComputeAreaMm2(IReadOnlyList<(double X, double Y)> points)
    {
        if (points.Count < 3) return 0;

        double sum = 0;
        for (int i = 0; i < points.Count; i++)
        {
            var j = (i + 1) % points.Count;
            sum += points[i].X * points[j].Y;
            sum -= points[j].X * points[i].Y;
        }

        return Math.Abs(sum) / 2.0;
    }

    public static double ComputeAreaM2(IReadOnlyList<(double X, double Y)> points, double unitScaleToMm = 1.0)
    {
        var areaMm2 = ComputeAreaMm2(points);
        var scaledArea = areaMm2 * unitScaleToMm * unitScaleToMm;
        return scaledArea / 1_000_000.0;
    }

    public static (double X, double Y) ComputeCentroid(IReadOnlyList<(double X, double Y)> points)
    {
        if (points.Count == 0) return (0, 0);
        var cx = points.Average(p => p.X);
        var cy = points.Average(p => p.Y);
        return (cx, cy);
    }

    public static bool PointInPolygon((double X, double Y) point, IReadOnlyList<(double X, double Y)> polygon)
    {
        if (polygon.Count < 3) return false;

        bool inside = false;
        int j = polygon.Count - 1;

        for (int i = 0; i < polygon.Count; i++)
        {
            var pi = polygon[i];
            var pj = polygon[j];

            if ((pi.Y > point.Y) != (pj.Y > point.Y) &&
                point.X < (pj.X - pi.X) * (point.Y - pi.Y) / (pj.Y - pi.Y) + pi.X)
            {
                inside = !inside;
            }

            j = i;
        }

        return inside;
    }

    public static double Distance(double x1, double y1, double x2, double y2)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    public static double AngleBetweenVectors(double ax, double ay, double bx, double by)
    {
        var dot = ax * bx + ay * by;
        var cross = ax * by - ay * bx;
        return Math.Atan2(cross, dot);
    }

    public static bool AreCollinear(
        double ax, double ay, double bx, double by,
        double cx, double cy, double thresholdDeg)
    {
        var v1x = bx - ax;
        var v1y = by - ay;
        var v2x = cx - bx;
        var v2y = cy - by;

        var len1 = Math.Sqrt(v1x * v1x + v1y * v1y);
        var len2 = Math.Sqrt(v2x * v2x + v2y * v2y);
        if (len1 < 1e-9 || len2 < 1e-9) return true;

        var dot = (v1x * v2x + v1y * v2y) / (len1 * len2);
        dot = Math.Clamp(dot, -1.0, 1.0);
        var angleDeg = Math.Acos(dot) * 180.0 / Math.PI;

        return angleDeg < thresholdDeg || angleDeg > (180.0 - thresholdDeg);
    }

    /// <summary>Achsparallele Bounding-Box (min/max) eines Polygons.</summary>
    public static (double MinX, double MinY, double MaxX, double MaxY) BoundingBox(
        IReadOnlyList<(double X, double Y)> polygon)
    {
        double minX = double.MaxValue, minY = double.MaxValue;
        double maxX = double.MinValue, maxY = double.MinValue;
        foreach (var (x, y) in polygon)
        {
            if (x < minX) minX = x;
            if (y < minY) minY = y;
            if (x > maxX) maxX = x;
            if (y > maxY) maxY = y;
        }
        if (polygon.Count == 0) return (0, 0, 0, 0);
        return (minX, minY, maxX, maxY);
    }

    /// <summary>Kürzeste Seite der achsparallelen Bounding-Box (Roh-Einheiten).</summary>
    public static double BoundingBoxShortSide(IReadOnlyList<(double X, double Y)> polygon)
    {
        var (minX, minY, maxX, maxY) = BoundingBox(polygon);
        return Math.Min(maxX - minX, maxY - minY);
    }

    public static bool IsPolygonClockwise(IReadOnlyList<(double X, double Y)> polygon)
    {
        double sum = 0;
        for (int i = 0; i < polygon.Count; i++)
        {
            var j = (i + 1) % polygon.Count;
            sum += (polygon[j].X - polygon[i].X) * (polygon[j].Y + polygon[i].Y);
        }
        return sum > 0;
    }
}
