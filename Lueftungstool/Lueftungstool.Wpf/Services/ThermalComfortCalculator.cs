using Lueftungstool.Wpf.Models;
using System;
using System.Linq;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Calculates thermal comfort metrics (PMV, PPD, DR, PD) after Fanger's comfort model.
/// All calculation logic is centralised here; no computation occurs in the View or ViewModel.
/// </summary>
public static class ThermalComfortCalculator
{
    // ── Public entry point ───────────────────────────────────────────────────

    /// <summary>
    /// Runs the full thermal comfort calculation for the given input.
    /// Returns a <see cref="ThermalComfortResult"/> with all computed values. Bewertet wird nur
    /// gegen die eigenen Grenzwerte des Anwenders; ohne Grenzwerte bleibt es bei den Rechenwerten.
    /// </summary>
    public static ThermalComfortResult Calculate(ThermalComfortInput inp, ThermalComfortLimits? limits = null)
    {
        var res = new ThermalComfortResult();

        try
        {
            CalcGlobal(inp, res);
            CalcLocal(inp, res);
            Beurteile(res, limits ?? ThermalComfortLimits.Keine);
        }
        catch (Exception ex)
        {
            res.IsValid = false;
            res.ErrorMessage = ex.Message;
        }

        return res;
    }

    // ── Global comfort (PMV / PPD) ───────────────────────────────────────────

    /// <summary>
    /// Calculates PMV and PPD.
    /// Temperatures are handled in °C; absolute temperatures (K) are derived internally where required.
    ///
    /// Die Oberflächentemperatur der Bekleidung ist keine Eingabe, sondern folgt aus der
    /// Wärmebilanz der Bekleidung (siehe <see cref="ClothingSurfaceTemperature"/>). Wird sie
    /// frei vorgegeben, passt sie nicht zu Aktivität, Bekleidung und Raumklima, und der PMV
    /// kann um mehrere Stufen danebenliegen.
    /// </summary>
    private static void CalcGlobal(ThermalComfortInput inp, ThermalComfortResult res)
    {
        if (!(inp.A > 0))
            throw new ArgumentException("Die Körperoberfläche muss grösser als 0 sein.");
        if (!IsFinite(inp.Ta, inp.Tr, inp.Va, inp.Pv, inp.M, inp.W, inp.A, inp.R))
            throw new ArgumentException("Die Eingaben der globalen Behaglichkeit müssen Zahlen sein.");

        double ta = inp.Ta;
        double tr = inp.Tr;
        double va = Math.Max(inp.Va, 0.0);
        double pv = inp.Pv;
        double m = inp.M / inp.A;    // specific metabolic rate [W/m²]
        double w = inp.W / inp.A;    // specific mechanical work [W/m²]
        double icl = Math.Max(inp.R, 0.0);

        // Clothing factor
        double fclo = ClothingAreaFactor(icl);

        // Clothing surface temperature from the heat balance of the clothing
        double tclo = ClothingSurfaceTemperature(ta, tr, va, m - w, icl);
        double hc = ConvectiveCoefficient(tclo, ta, va);

        // Clothing surface heat loss (radiation + convection)
        double F = RadiationLoss(tclo, tr, fclo) + fclo * hc * (tclo - ta);

        // Wärmeabgabe durch Schweissverdunstung: erst oberhalb von 58.15 W/m² (1 met).
        // Darunter wäre der Term negativ, also ein Wärmegewinn – das gibt es physikalisch nicht.
        double sweat = Math.Max(0.0, 0.42 * (m - w - 58.15));

        // PMV (Fanger's comfort equation)
        double pmv = ((0.303 * Math.Exp(-0.036 * m)) + 0.028)
            * (m - w
               - 0.00305 * (5733 - 6.99 * (m - w) - pv)
               - sweat
               - 0.000017 * m * (5867 - pv)
               - 0.0014 * m * (34 - ta)
               - F);

        // PPD
        double ppd = 100 - 95 * Math.Exp(-0.03353 * Math.Pow(pmv, 4) - 0.2179 * Math.Pow(pmv, 2));

        res.Tclo = Math.Round(tclo, 2);
        res.PMV = Math.Round(pmv, 3);
        res.PPD = Math.Round(Math.Min(ppd, 100), 1);
        res.PmvText = PmvLabel(pmv);
    }

    /// <summary>Bekleidungsflächenfaktor f_cl [-] aus dem Bekleidungswiderstand [m²K/W].</summary>
    public static double ClothingAreaFactor(double icl_m2KW)
    {
        var icl = Math.Max(icl_m2KW, 0.0);
        return icl <= 0.078 ? 1.0 + 1.29 * icl : 1.05 + 0.645 * icl;
    }

    /// <summary>
    /// Konvektiver Wärmeübergangskoeffizient h_c [W/(m²K)]: der grössere Wert aus freier
    /// Konvektion (abhängig von |t_cl − t_a|) und erzwungener Konvektion (abhängig von v).
    /// </summary>
    public static double ConvectiveCoefficient(double tclo_C, double ta_C, double va_ms)
    {
        double free = 2.38 * Math.Pow(Math.Abs(tclo_C - ta_C), 0.25);
        double forced = 12.1 * Math.Sqrt(Math.Max(va_ms, 0.0));
        return Math.Max(free, forced);
    }

    /// <summary>Wärmeabgabe durch Strahlung an der Bekleidungsoberfläche [W/m²].</summary>
    private static double RadiationLoss(double tclo_C, double tr_C, double fclo)
        => 3.96e-8 * fclo * (Math.Pow(tclo_C + 273.15, 4) - Math.Pow(tr_C + 273.15, 4));

    /// <summary>
    /// Oberflächentemperatur der Bekleidung t_cl [°C] aus der Wärmebilanz:
    ///
    ///   t_cl = 35.7 − 0.028·(M − W) − I_cl·[ Strahlung(t_cl) + f_cl·h_c(t_cl)·(t_cl − t_a) ]
    ///
    /// Die Gleichung ist implizit (Strahlung und h_c hängen von t_cl ab) und wird durch
    /// Bisektion gelöst. Die rechte Seite fällt streng mit t_cl; die Lösung liegt deshalb
    /// immer zwischen der kleinsten und der grössten der drei Temperaturen t_a, t_r und
    /// der Hauttemperatur 35.7 − 0.028·(M − W).
    /// </summary>
    /// <param name="ta_C">Lufttemperatur [°C]</param>
    /// <param name="tr_C">Mittlere Strahlungstemperatur [°C]</param>
    /// <param name="va_ms">Relative Luftgeschwindigkeit [m/s]</param>
    /// <param name="mw_Wm2">Innere Wärmeproduktion M − W [W/m²]</param>
    /// <param name="icl_m2KW">Bekleidungswiderstand [m²K/W]</param>
    public static double ClothingSurfaceTemperature(double ta_C, double tr_C, double va_ms, double mw_Wm2, double icl_m2KW)
    {
        double icl = Math.Max(icl_m2KW, 0.0);
        double fclo = ClothingAreaFactor(icl);
        double tSkin = 35.7 - 0.028 * mw_Wm2;

        // Ohne Bekleidung liegt die «Bekleidungsoberfläche» auf der Haut.
        if (icl <= 0) return tSkin;

        double Residual(double tclo) =>
            tclo - (tSkin - icl * (RadiationLoss(tclo, tr_C, fclo)
                                   + fclo * ConvectiveCoefficient(tclo, ta_C, va_ms) * (tclo - ta_C)));

        double lo = Math.Min(tSkin, Math.Min(ta_C, tr_C));
        double hi = Math.Max(tSkin, Math.Max(ta_C, tr_C));

        for (int i = 0; i < 100 && hi - lo > 1e-10; i++)
        {
            double mid = 0.5 * (lo + hi);
            if (Residual(mid) > 0) hi = mid;
            else lo = mid;
        }

        return 0.5 * (lo + hi);
    }

    private static bool IsFinite(params double[] values)
    {
        foreach (var v in values)
            if (!double.IsFinite(v)) return false;
        return true;
    }

    /// <summary>Returns the German textual PMV label.</summary>
    private static string PmvLabel(double pmv) => pmv switch
    {
        < -2.5 => "kalt",
        < -1.5 => "kühl",
        < -0.5 => "etwas kühl",
        <= 0.5 => "neutral",
        <= 1.5 => "etwas warm",
        <= 2.5 => "warm",
        _      => "heiss"
    };

    // ── Local discomfort ─────────────────────────────────────────────────────

    private static void CalcLocal(ThermalComfortInput inp, ThermalComfortResult res)
    {
        res.DR             = CalcDR(inp);
        res.PD_TempGradient = CalcPD_TempGradient(inp);
        res.PD_Floor       = CalcPD_Floor(inp);
        res.PD_Ceiling     = CalcPD_Ceiling(inp);
        res.PD_Wall        = CalcPD_Wall(inp);
    }

    /// <summary>
    /// Draft Rating DR [%].
    /// Clamped at va,l ≥ 0.05 m/s to avoid invalid power calculation.
    /// Ein Anteil unzufriedener Personen: höchstens 100 %. Die Näherung selbst wächst bei hoher
    /// Luftgeschwindigkeit und Turbulenz weit darüber hinaus (mehrere hundert Prozent).
    /// </summary>
    internal static double CalcDR(ThermalComfortInput inp)
    {
        double vaL = Math.Max(inp.VaL, 0.05);
        double dr = (inp.ThetaP - inp.ThetaAL)
                    * Math.Pow(vaL - 0.05, 0.62)
                    * (37 * vaL * inp.Tu / 100.0 + 3.14);
        return Math.Round(Math.Clamp(dr, 0, 100), 1);
    }

    /// <summary>PD due to vertical air temperature gradient [%].</summary>
    private static double CalcPD_TempGradient(ThermalComfortInput inp)
    {
        double pd = 100.0 / (1 + Math.Exp(5.76 - 0.856 * inp.DeltaT));
        return Math.Round(Math.Max(pd, 0), 1);
    }

    /// <summary>PD due to floor surface temperature [%].</summary>
    private static double CalcPD_Floor(ThermalComfortInput inp)
    {
        double pd = 100 - 94 * Math.Exp(-1.387 + 0.118 * inp.ThetaF - 0.0025 * inp.ThetaF * inp.ThetaF);
        return Math.Round(Math.Max(pd, 0), 1);
    }

    /// <summary>PD due to radiant asymmetry at ceiling/floor [%].</summary>
    private static double CalcPD_Ceiling(ThermalComfortInput inp)
    {
        double dr = inp.DeltaThetaR_Ceiling;
        double pd = inp.IsWarmCeiling
            ? 100.0 / (1 + Math.Exp(3.0 - 0.19 * dr)) - 5.5
            : 100.0 / (1 + Math.Exp(5.9 - 0.215 * dr)) - 0.25;
        return Math.Round(Math.Max(pd, 0), 1);
    }

    /// <summary>PD due to radiant asymmetry at wall [%].</summary>
    private static double CalcPD_Wall(ThermalComfortInput inp)
    {
        double dr = inp.DeltaThetaR_Wall;
        double pd = inp.IsWarmWall
            ? 100.0 / (1 + Math.Exp(3.95 - 0.059 * dr)) - 1.9
            : 100.0 / (1 + Math.Exp(6.0 - 0.31 * dr)) - 0.8;
        return Math.Round(Math.Max(pd, 0), 1);
    }

    // ── Vergleich mit den eigenen Grenzwerten ───────────────────────────────

    private static void Beurteile(ThermalComfortResult res, ThermalComfortLimits g)
    {
        res.UrteilPmv          = ThermalComfortLimits.Beurteile(Math.Abs(res.PMV), g.PmvAbsMax);
        res.UrteilPpd          = ThermalComfortLimits.Beurteile(res.PPD, g.PpdMax_Pct);
        res.UrteilDR           = ThermalComfortLimits.Beurteile(res.DR, g.DrMax_Pct);
        res.UrteilTempGradient = ThermalComfortLimits.Beurteile(res.PD_TempGradient, g.PdTempGradientMax_Pct);
        res.UrteilFloor        = ThermalComfortLimits.Beurteile(res.PD_Floor, g.PdFloorMax_Pct);
        res.UrteilCeiling      = ThermalComfortLimits.Beurteile(res.PD_Ceiling, g.PdRadiantMax_Pct);
        res.UrteilWall         = ThermalComfortLimits.Beurteile(res.PD_Wall, g.PdRadiantMax_Pct);

        var alle = res.Urteile.Select(u => u.Urteil).ToList();
        res.UrteilGesamt =
            alle.Contains(ComfortVerdict.Ueberschritten) ? ComfortVerdict.Ueberschritten
          : alle.Contains(ComfortVerdict.Eingehalten) ? ComfortVerdict.Eingehalten
          : ComfortVerdict.KeinGrenzwert;
    }
}
