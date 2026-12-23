using System;

namespace Lueftungstool.Wpf.Models.HxDiagram;

/// <summary>
/// Achsen- und Größen-Override für PNG-Exporte des HX-Diagramms (Report).
/// Wirkt nur während eines Capture-Vorgangs und beeinflusst die UI nicht
/// dauerhaft. Die Achsen werden so gewählt, dass alle tatsächlich genutzten
/// Punkte (AUL/ZUL/ABL/FOL inkl. Geräteprozesslinien Heizung/Kühlung/
/// Befeuchter/WRG) sichtbar bleiben.
/// </summary>
public sealed record HxExportOptions(
    double XMin,
    double XMax,
    double TMin,
    double TMax,
    double PixelWidth,
    double PixelHeight)
{
    /// <summary>
    /// Berechnet die Export-Achsen aus den im Diagramm verwendeten Min/Max-
    /// Werten und schnappt sie auf die nächste Vielfache von 5.
    ///
    /// Konvention (gemäß Anforderung):
    ///   xMin = 0
    ///   xMax = ceil5(maxX_used + 5)                          [g/kg]
    ///       (z. B. 19 g/kg + 5 = 24 → 25 g/kg, sodass das Label des Punktes
    ///        nicht am rechten Rand abgeschnitten wird)
    ///   tMin = min(-5, floor5(minT_used - 5))                [°C]
    ///       (Obergrenze -5 °C: bei Sommer-only bleibt der klassische Bereich
    ///        bis -5 °C sichtbar; Winter-Daten unter -5 °C werden nicht mehr
    ///        weggeklemmt – AUL Winter mit z. B. -14 °C ergibt tMin = -20 °C.)
    ///   tMax = ceil5(maxT_used + 5)                          [°C]
    ///
    /// Die Pixelgröße liefert ein Hochformat (Portrait), damit das exportierte
    /// PNG im PDF die volle Seitenhöhe nutzen kann.
    /// </summary>
    public static HxExportOptions ForPortraitReport(
        double tMinUsed,
        double tMaxUsed,
        double xMaxUsed)
    {
        static double Floor5(double v) => Math.Floor(v / 5.0) * 5.0;
        static double Ceil5(double v) => Math.Ceiling(v / 5.0) * 5.0;

        // Untere Schranke: -5 °C als Obergrenze, sodass Sommer-only die
        // klassischen -5 °C noch zeigt; Winter-Daten unterhalb -5 °C bestimmen
        // selbst die Untergrenze.
        var tMin = Math.Min(-5.0, Floor5(tMinUsed - 5.0));
        var tMax = Ceil5(tMaxUsed + 5.0);
        if (tMax - tMin < 10.0) tMax = tMin + 10.0;

        // Buffer +5 g/kg vor dem Aufrunden: verhindert, dass ein Punkt nahe
        // einer 5er-Grenze (z. B. 19 g/kg) im Diagramm am rechten Rand klebt
        // und seine Beschriftung abgeschnitten wird.
        var xMax = Ceil5(xMaxUsed + 5.0);
        if (xMax < 5.0) xMax = 5.0;

        // Hochformat-Renderfläche; tatsächliche Bildgröße im PDF wird per
        // LockAspectRatio + Höhenangabe in MigraDoc skaliert.
        const double PixelWidth = 900.0;
        const double PixelHeight = 1300.0;

        return new HxExportOptions(0.0, xMax, tMin, tMax, PixelWidth, PixelHeight);
    }
}
