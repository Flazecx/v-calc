using System;
using System.Collections.Generic;
using Lueftungstool.Core.Psychrometrics;

namespace Lueftungstool.Core.PressureLoss;

public enum DuctItemType
{
    Kanal,
    Rohr,
    Geraet
}

public sealed record DuctMaterial(string Name, double RoughnessMm);

/// <summary>Ergebnis der Rechnung einer Strecke (<see cref="DuctPressureLoss.CalcSegment(double,double,double,double,double,double,double,double)"/>).</summary>
/// <param name="AreaM2">Querschnittsfläche [m²]</param>
/// <param name="DhM">hydraulischer Durchmesser [m]</param>
/// <param name="VelocityMps">Luftgeschwindigkeit [m/s]</param>
/// <param name="PdynPa">Staudruck [Pa]</param>
/// <param name="Re">Reynolds-Zahl</param>
/// <param name="Lambda">Rohrreibungszahl λ</param>
/// <param name="R_PaPerM">Druckgefälle der Reibung [Pa/m]</param>
/// <param name="DpReibungPa">Reibungsverlust über die Länge [Pa]</param>
/// <param name="DpEinzelPa">Verlust der Einzelwiderstände [Pa]</param>
public readonly record struct DuctSegmentResult(
    double AreaM2, double DhM, double VelocityMps, double PdynPa, double Re, double Lambda,
    double R_PaPerM, double DpReibungPa, double DpEinzelPa)
{
    /// <summary>Reibung plus Einzelwiderstände [Pa].</summary>
    public double DpTotalPa => DpReibungPa + DpEinzelPa;
}

public static class DuctPressureLoss
{
    // Material-Rauhigkeiten: praxisnah (kannst du später 1:1 an dein Excel anpassen)
    public static readonly IReadOnlyList<DuctMaterial> Materials = new List<DuctMaterial>
    {
        new("Glatt", 0.05),
        new("Lüftungskanal Blech", 0.15),
        new("Wickelfalzrohr", 0.10),
        new("Flexible Leitung", 0.60),
        new("Beton", 1.50),
        new("Gemauert", 1.00),
        new("Holz", 0.50),
    };

    // Bezeichnung des Wickelfalzrohrs in älteren Projektdateien
    private const string FruehereBezeichnungWickelfalzrohr = "Spirorohr";

    /// <summary>Stellt eine Materialbezeichnung aus einer älteren Projektdatei auf die heutige um.</summary>
    public static string? NormalizeMaterialName(string? materialName)
        => string.Equals(materialName?.Trim(), FruehereBezeichnungWickelfalzrohr, StringComparison.OrdinalIgnoreCase)
            ? "Wickelfalzrohr"
            : materialName;

    public static double RoughnessFromMaterial(string? materialName, double fallbackMm = 0.15)
    {
        materialName = NormalizeMaterialName(materialName);
        if (string.IsNullOrWhiteSpace(materialName)) return fallbackMm;
        foreach (var m in Materials)
            if (string.Equals(m.Name, materialName, StringComparison.OrdinalIgnoreCase))
                return m.RoughnessMm;
        return fallbackMm;
    }

    public static double AirDensityKgPerM3(double altitudeM, double airTempC)
        => new Lueftungstool.Core.Psychrometrics.PlantAir(altitudeM, airTempC).DensityKgM3;
    public static double DynamicViscosity_PaS(double airTempC)
    {
        // Sutherland (Luft), T in K
        var T = airTempC + 273.15;
        const double T0 = 273.15;
        const double mu0 = 1.716e-5; // Pa*s
        const double C = 111.0;      // K
        return mu0 * Math.Pow(T / T0, 1.5) * (T0 + C) / (T + C);
    }

    public static double KinematicViscosityMm2s(double altitudeM, double airTempC)
    {
        var rho = AirDensityKgPerM3(altitudeM, airTempC); // kg/m³
        var mu = DynamicViscosity_PaS(airTempC);          // Pa*s
        var nu_m2s = (rho > 1e-9) ? (mu / rho) : 0.0;     // m²/s
        return nu_m2s * 1e6;                               // mm²/s
    }

    public static double AreaM2(DuctItemType type, double widthM, double heightM, double diameterM)
    {
        return type switch
        {
            DuctItemType.Kanal => Math.Max(0, widthM) * Math.Max(0, heightM),
            DuctItemType.Rohr => Math.PI * Math.Pow(Math.Max(0, diameterM) / 2.0, 2),
            _ => 0
        };
    }

    // wie Excel: Dh = 4A / Umfang
    public static double HydraulicDiameterM(DuctItemType type, double areaM2, double widthM, double heightM, double diameterM)
    {
        return type switch
        {
            DuctItemType.Kanal =>
                areaM2 <= 0 ? 0 : 4.0 * areaM2 / (2.0 * Math.Max(0, widthM) + 2.0 * Math.Max(0, heightM)),
            DuctItemType.Rohr => Math.Max(0, diameterM),
            _ => 0
        };
    }

    /// <summary>
    /// Rechnet eine gerade Strecke samt ihren Einzelwiderständen – die eine Stelle im Programm,
    /// an der aus Volumenstrom, Querschnitt und Luft der Druckverlust wird. Druckverlust-Tabelle,
    /// Leitungsnetz und Schnell-Dimensionierung rufen alle diese Funktion auf.
    ///
    ///   w    = V̇ / A
    ///   p_d  = ρ/2 · w²
    ///   Re   = w · d_h / ν
    ///   R    = λ(Re, ε/d_h) / d_h · p_d
    ///   Δp   = R · l + Σζ · p_d
    /// </summary>
    /// <param name="vdotM3h">Volumenstrom [m³/h]</param>
    /// <param name="areaM2">Querschnittsfläche [m²]</param>
    /// <param name="dhM">hydraulischer Durchmesser [m]</param>
    /// <param name="lengthM">Länge [m]; negative Werte zählen als 0</param>
    /// <param name="zetaSum">Summe der Einzelwiderstandsbeiwerte Σζ; negative Werte zählen als 0</param>
    /// <param name="roughnessMm">absolute Rauheit ε [mm]</param>
    /// <param name="rhoKgM3">Luftdichte [kg/m³]</param>
    /// <param name="nuM2s">kinematische Zähigkeit [m²/s]</param>
    public static DuctSegmentResult CalcSegment(
        double vdotM3h, double areaM2, double dhM, double lengthM, double zetaSum,
        double roughnessMm, double rhoKgM3, double nuM2s)
    {
        var w = areaM2 > 0 ? vdotM3h / 3600.0 / areaM2 : 0;
        var pdyn = 0.5 * rhoKgM3 * w * w;
        var re = (nuM2s > 0 && dhM > 0) ? (w * dhM / nuM2s) : 0;
        var lambda = DarcyLambda(re, roughnessMm, dhM);
        var r = dhM > 0 ? (lambda / dhM * pdyn) : 0;

        return new DuctSegmentResult(
            AreaM2: areaM2,
            DhM: dhM,
            VelocityMps: w,
            PdynPa: pdyn,
            Re: re,
            Lambda: lambda,
            R_PaPerM: r,
            DpReibungPa: Math.Max(0, lengthM) * r,
            DpEinzelPa: Math.Max(0, zetaSum) * pdyn);
    }

    /// <summary>
    /// Wie <see cref="CalcSegment(double,double,double,double,double,double,double,double)"/>,
    /// Querschnitt und hydraulischer Durchmesser aus den Abmessungen.
    /// </summary>
    public static DuctSegmentResult CalcSegment(
        DuctItemType type, double widthM, double heightM, double diameterM,
        double vdotM3h, double lengthM, double zetaSum,
        double roughnessMm, double rhoKgM3, double nuM2s)
    {
        var area = AreaM2(type, widthM, heightM, diameterM);
        var dh = HydraulicDiameterM(type, area, widthM, heightM, diameterM);
        return CalcSegment(vdotM3h, area, dh, lengthM, zetaSum, roughnessMm, rhoKgM3, nuM2s);
    }

    /// <summary>
    /// Richtgeschwindigkeit für einen Volumenstrom aus den Vorgaben des Anwenders
    /// (<see cref="DuctVelocityGuide"/>); 0 = kein Richtwert hinterlegt.
    /// </summary>
    public static double VelocityMaxMps(double vdotM3h) => DuctVelocityGuide.VMaxMps(vdotM3h);

    /// <summary>Grösste relative Rauheit ε/D, bis zu der die Rohrreibungsformel ausgewertet wird.</summary>
    private const double MaxRelativeRoughness = 0.05;

    /// <summary>
    /// Rohrreibungszahl λ (Darcy).
    ///
    /// Laminar (Re &lt; 2320): λ = 64/Re.
    /// Turbulent: Prandtl-Colebrook
    ///   1/√λ = −2·log10( 2.51/(Re·√λ) + k/3.71 ),  k = ε/D.
    /// Eine einzige Gleichung für hydraulisch glatt (k → 0), den Übergangsbereich und
    /// voll rau (Re → ∞); dadurch gibt es zwischen diesen turbulenten Bereichen keine Sprünge.
    /// Am Umschlag laminar → turbulent (Re = 2320) springt λ dagegen nach oben; das bildet den
    /// Umschlag der Strömung ab. In Lüftungsleitungen liegt Re in aller Regel weit darüber.
    /// </summary>
    /// <param name="re">Reynolds-Zahl.</param>
    /// <param name="roughnessMm">Absolute Rauheit ε in mm.</param>
    /// <param name="dhM">Hydraulischer Durchmesser in m.</param>
    public static double DarcyLambda(double re, double roughnessMm, double dhM)
    {
        if (re <= 0 || dhM <= 0) return 0;

        // laminar
        if (re < 2320) return 64.0 / re;

        // dimensionslos: k = ε/D; oberhalb von 5 % ist die Formel nicht mehr belegt.
        var k = Math.Max(0.0, roughnessMm) / 1000.0 / dhM;
        k = Math.Min(k, MaxRelativeRoughness);

        // Lösung in y = 1/√λ. Startwert aus der expliziten Näherung nach Swamee-Jain,
        // danach Fixpunkt-Iteration (Kontraktion < 0.25, konvergiert in wenigen Schritten).
        var y = -2.0 * Math.Log10(k / 3.71 + 5.74 / Math.Pow(re, 0.9));
        for (var i = 0; i < 50; i++)
        {
            var yNext = -2.0 * Math.Log10(k / 3.71 + 2.51 * y / re);
            var done = Math.Abs(yNext - y) < 1e-12;
            y = yNext;
            if (done) break;
        }

        return 1.0 / (y * y);
    }
}
