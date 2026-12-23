using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Core.DuctNetwork;

/// <summary>Ein Wand-Durchbruch: Ort (Meter, Z = Leitungshöhe), Medium, Kanal- und Öffnungs-Ø.</summary>
public sealed record Durchbruch(
    double X_m,
    double Y_m,
    double Z_m,
    string Medium,
    double DuctDiameterM,
    double OpeningDiameterM);

/// <summary>
/// Durchbruchsplanung light (auf 1-Strich-Niveau): schneidet die
/// Leitungskanten (2D-Projektion) mit den Raumpolygon-Kanten des Grundrisses —
/// Raumgrenzen sind Wände, jeder Schnittpunkt ist ein Wanddurchbruch.
/// Öffnungs-Ø = Kanal-Ø + Freiraum, aufgerundet auf 50 mm; ohne bekannte Dimension der
/// Leitung bleibt die Grösse offen (beide Durchmesser 0).
/// Doppeltreffer an gemeinsamen Wänden benachbarter Räume werden dedupliziert.
/// </summary>
public static class DurchbruchFinder
{
    public static IReadOnlyList<Durchbruch> Find(
        DuctNetworkModel network,
        string mediumCode,
        IReadOnlyList<IReadOnlyList<(double X, double Y)>> roomPolygonsM,
        IReadOnlyDictionary<string, double> edgeDiameterM,
        double clearanceM = 0.10,
        double dedupeToleranceM = 0.25)
    {
        var nodesById = network.Nodes.ToDictionary(n => n.Id);
        var raw = new List<Durchbruch>();

        foreach (var edge in network.Edges)
        {
            if (!nodesById.TryGetValue(edge.FromNodeId, out var a)
                || !nodesById.TryGetValue(edge.ToNodeId, out var b)) continue;

            // Ohne bekannte Dimension bleibt die Grösse des Durchbruchs offen (0) – nichts annehmen.
            var duct = edgeDiameterM.TryGetValue(edge.Id, out var d) && d > 0 ? d : 0.0;
            // Auf 50 mm aufrunden; Rundung vor Ceiling gegen Float-Artefakte (0.3/0.05 → 6.000…01).
            var opening = duct > 0
                ? Math.Ceiling(Math.Round((duct + clearanceM) / 0.05, 6)) * 0.05
                : 0.0;

            foreach (var poly in roomPolygonsM)
            {
                if (poly.Count < 3) continue;
                for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                {
                    if (!TryIntersect(
                            a.X_m, a.Y_m, b.X_m, b.Y_m,
                            poly[j].X, poly[j].Y, poly[i].X, poly[i].Y,
                            out var t)) continue;

                    raw.Add(new Durchbruch(
                        X_m: a.X_m + t * (b.X_m - a.X_m),
                        Y_m: a.Y_m + t * (b.Y_m - a.Y_m),
                        Z_m: a.Z_m + t * (b.Z_m - a.Z_m),
                        Medium: mediumCode,
                        DuctDiameterM: duct,
                        OpeningDiameterM: opening));
                }
            }
        }

        // Gemeinsame Wand zweier Räume liefert denselben Schnittpunkt doppelt.
        var result = new List<Durchbruch>();
        foreach (var c in raw)
        {
            var dup = result.FirstOrDefault(r =>
                Math.Abs(r.X_m - c.X_m) < dedupeToleranceM
                && Math.Abs(r.Y_m - c.Y_m) < dedupeToleranceM);
            if (dup == null) result.Add(c);
            else if (c.OpeningDiameterM > dup.OpeningDiameterM)
            {
                result.Remove(dup);
                result.Add(c);
            }
        }
        return result;
    }

    /// <summary>2D-Strecken-Schnitt; t = Parameter entlang AB (0..1).</summary>
    private static bool TryIntersect(
        double ax, double ay, double bx, double by,
        double cx, double cy, double dx, double dy,
        out double t)
    {
        t = 0;
        var rX = bx - ax; var rY = by - ay;
        var sX = dx - cx; var sY = dy - cy;
        var denom = rX * sY - rY * sX;
        if (Math.Abs(denom) < 1e-12) return false; // parallel/kollinear

        var qpX = cx - ax; var qpY = cy - ay;
        t = (qpX * sY - qpY * sX) / denom;
        var s = (qpX * rY - qpY * rX) / denom;
        return t is >= 0 and <= 1 && s is >= 0 and <= 1;
    }
}
