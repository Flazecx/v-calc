using System;

namespace Lueftungstool.Core.PressureLoss;

/// <summary>
/// Throttle/damper sizing calculations for hydraulic balancing.
/// Used to determine required Kv values, orifice plate diameters, and zeta values
/// to balance pressure differences between ventilation branches.
/// </summary>
public static class ThrottleCalc
{
    /// <summary>
    /// Required Kv value for a throttle damper to produce the given pressure drop at the given flow.
    /// Kv = V̇ [m³/h] / sqrt( Δp [bar] / (ρ / 1000 kg/m³) ) — Standarddefinition des Kv-Werts
    /// (Durchfluss von Wasser bei 1 bar Druckabfall), umgerechnet auf die Dichte der Luft.
    /// </summary>
    /// <param name="dpPa">Required pressure drop in Pa.</param>
    /// <param name="vdotM3h">Volume flow rate in m3/h.</param>
    /// <param name="densityKgM3">Air density in kg/m3 (default ~1.2).</param>
    /// <returns>Required Kv value in m3/h at 1 bar. Returns 0 if dp is zero or negative.</returns>
    public static double RequiredKv(double dpPa, double vdotM3h, double densityKgM3)
    {
        if (dpPa <= 0 || vdotM3h <= 0 || densityKgM3 <= 0) return 0;

        var dpBar = dpPa / 100000.0;
        var sg = densityKgM3 / 1000.0; // Dichteverhältnis zu Wasser
        if (dpBar <= 0) return 0;

        return vdotM3h / Math.Sqrt(dpBar / sg);
    }

    /// <summary>
    /// Widerstandsbeiwert ζ einer dünnen, scharfkantigen Blende im geraden Kanal, bezogen auf
    /// den Staudruck der Kanalgeschwindigkeit (Δp = ζ · ρ/2 · w_Kanal²).
    ///
    /// ζ = [ 0.707·(1 − m)^0.375 + (1 − m) ]² / m²   mit m = A_Blende / A_Kanal
    ///
    /// Der Term 0.707·(1 − m)^0.375 erfasst die Strahleinschnürung hinter der scharfen Kante;
    /// ohne ihn (reiner Stossverlust der Erweiterung) wird ζ um ein Mehrfaches unterschätzt.
    /// Gültig für dünne Blenden bei ausgebildeter turbulenter Strömung (Re ≳ 10⁵ in der Öffnung).
    /// </summary>
    /// <param name="areaRatio">Flächenverhältnis m = A_Blende / A_Kanal (0..1).</param>
    /// <returns>ζ; unendlich für m ≤ 0, 0 für m ≥ 1.</returns>
    public static double OrificeZeta(double areaRatio)
    {
        if (!(areaRatio > 0)) return double.PositiveInfinity;
        if (areaRatio >= 1.0) return 0;

        var blocked = 1.0 - areaRatio;
        var term = 0.707 * Math.Pow(blocked, 0.375) + blocked;
        return term * term / (areaRatio * areaRatio);
    }

    /// <summary>
    /// Required orifice plate diameter to produce the given pressure drop.
    /// Sucht das Flächenverhältnis, bei dem <see cref="OrificeZeta"/> den erforderlichen
    /// Widerstandsbeiwert ζ = Δp / p_dyn ergibt, und gibt den flächengleichen
    /// Kreisdurchmesser der Blendenöffnung zurück.
    /// </summary>
    /// <param name="dpPa">Required pressure drop in Pa.</param>
    /// <param name="vdotM3h">Volume flow rate in m3/h.</param>
    /// <param name="densityKgM3">Air density in kg/m3.</param>
    /// <param name="ductAreaM2">Cross-sectional area of the duct in m2.</param>
    /// <returns>Orifice diameter in meters. Returns 0 if invalid inputs.</returns>
    public static double OrificeDiameterM(double dpPa, double vdotM3h, double densityKgM3, double ductAreaM2)
    {
        if (dpPa <= 0 || vdotM3h <= 0 || densityKgM3 <= 0 || ductAreaM2 <= 0) return 0;

        var vdotM3s = vdotM3h / 3600.0;
        var wDuct = vdotM3s / ductAreaM2;
        var pdyn = 0.5 * densityKgM3 * wDuct * wDuct;

        if (pdyn <= 0) return 0;

        // zeta_required = dp / pdyn
        var zetaReq = dpPa / pdyn;

        // ζ(m) fällt streng monoton von ∞ (m → 0) auf 0 (m = 1): Bisektion.
        double lo = 0.0, hi = 1.0;
        for (var i = 0; i < 80; i++)
        {
            var mid = 0.5 * (lo + hi);
            if (OrificeZeta(mid) > zetaReq) lo = mid;   // zu eng → Öffnung vergrössern
            else hi = mid;
        }
        var aOrifice = 0.5 * (lo + hi) * ductAreaM2;

        // Diameter from circular area: D = sqrt(4A/pi)
        var diameter = Math.Sqrt(4.0 * aOrifice / Math.PI);
        return Math.Max(0, diameter);
    }

    /// <summary>
    /// Required zeta (resistance coefficient) to produce the given pressure drop.
    /// zeta = dp / pdyn
    /// </summary>
    /// <param name="dpPa">Required pressure drop in Pa.</param>
    /// <param name="pdynPa">Dynamic pressure in Pa (0.5 * rho * w^2).</param>
    /// <returns>Required zeta value. Returns 0 if pdyn is zero or negative.</returns>
    public static double RequiredZeta(double dpPa, double pdynPa)
    {
        if (dpPa <= 0 || pdynPa <= 0) return 0;
        return dpPa / pdynPa;
    }
}
