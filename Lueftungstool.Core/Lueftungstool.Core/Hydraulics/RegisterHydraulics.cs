namespace Lueftungstool.Core.Hydraulics;

/// <summary>
/// Ergebnis der wasserseitigen Registerauslegung.
/// </summary>
/// <param name="PowerKW">Thermische Leistung [kW].</param>
/// <param name="MassFlowKgS">Massenstrom des Mediums [kg/s].</param>
/// <param name="VolumeFlowM3h">Volumenstrom des Mediums [m³/h].</param>
/// <param name="SpreadK">Spreizung (|VL – RL|) [K].</param>
public sealed record HydraulicResult(
    double PowerKW,
    double MassFlowKgS,
    double VolumeFlowM3h,
    double SpreadK)
{
    /// <summary>Spezifische Wärmekapazität, mit der gerechnet wurde [kJ/(kg·K)].</summary>
    public double CpKJperKgK { get; init; }

    /// <summary>Dichte, mit der gerechnet wurde [kg/m³].</summary>
    public double DensityKgM3 { get; init; }
}

/// <summary>
/// Rechenkern für die wasserseitige Auslegung von Heiz- und Kühlregistern.
///
/// Die Klasse ist bewusst als reine Funktion (static) gestaltet, damit der Rechenkern
/// unabhängig von der UI testbar bleibt und später um KVS-/Ventilwahl ergänzt werden kann.
/// </summary>
public static class RegisterHydraulics
{
    /// <summary>
    /// Dichte von Wasser [kg/m³] bei der Temperatur <paramref name="t_C"/> (Ausgleichsgleichung,
    /// 0–100 °C; ausserhalb wird auf den Bereich begrenzt). 20 °C: 998.2, 60 °C: 983.2, 80 °C: 971.8.
    /// </summary>
    public static double WaterDensity_kgPerM3(double t_C)
    {
        var t = double.IsFinite(t_C) ? Math.Clamp(t_C, 0.0, 100.0) : 20.0;
        var zaehler = 999.83952
                      + 16.945176 * t
                      - 7.9870401e-3 * t * t
                      - 46.170461e-6 * t * t * t
                      + 105.56302e-9 * t * t * t * t
                      - 280.54253e-12 * t * t * t * t * t;
        return zaehler / (1.0 + 16.879850e-3 * t);
    }

    /// <summary>
    /// Spezifische Wärmekapazität von Wasser [kJ/(kg·K)] bei der Temperatur <paramref name="t_C"/>
    /// (Ausgleichsgleichung, 0–100 °C; ausserhalb wird auf den Bereich begrenzt).
    /// 20 °C: 4.18, 40 °C: 4.18, 80 °C: 4.20.
    /// </summary>
    public static double WaterCp_kJperKgK(double t_C)
    {
        var t = double.IsFinite(t_C) ? Math.Clamp(t_C, 0.0, 100.0) : 20.0;
        return 4.2174356
               - 0.0056181625 * t
               + 0.0012992528 * Math.Pow(t, 1.5)
               - 0.00011535353 * t * t
               + 4.14964e-6 * Math.Pow(t, 2.5);
    }

    /// <summary>
    /// Berechnet die wasserseitigen Grössen eines Heiz- oder Kühlregisters.
    /// </summary>
    /// <param name="powerKW">
    ///   Luftseitige Registerleistung [kW] (immer positiv übergeben, d.h. Betrag).
    /// </param>
    /// <param name="twVl_C">Vorlauftemperatur [°C].</param>
    /// <param name="twRl_C">Rücklauftemperatur [°C].</param>
    /// <param name="cpKJperKgK">
    ///   Spezifische Wärmekapazität des Mediums [kJ/(kg·K)], z. B. für ein Wasser-Glykol-Gemisch;
    ///   null = Wasser bei der mittleren Temperatur.
    /// </param>
    /// <param name="densityKgM3">Dichte des Mediums [kg/m³]; null = Wasser bei der mittleren Temperatur.</param>
    /// <returns>
    ///   <see cref="HydraulicResult"/> oder <c>null</c>, wenn die Eingaben ungültig sind
    ///   (Spreizung &lt; 0,1 K oder Leistung ≤ 0).
    /// </returns>
    public static HydraulicResult? Calculate(
        double powerKW, double twVl_C, double twRl_C,
        double? cpKJperKgK = null, double? densityKgM3 = null)
    {
        var spreadK = Math.Abs(twVl_C - twRl_C);

        if (!double.IsFinite(powerKW) || powerKW <= 0.0)
            return null;

        if (!double.IsFinite(spreadK) || spreadK < 0.1)
            return null;

        // Stoffwerte bei der mittleren Temperatur des Mediums; eigene Werte gehen vor
        var tMittel = (twVl_C + twRl_C) / 2.0;
        var cp = cpKJperKgK is double c && double.IsFinite(c) && c > 0 ? c : WaterCp_kJperKgK(tMittel);
        var rho = densityKgM3 is double r && double.IsFinite(r) && r > 0 ? r : WaterDensity_kgPerM3(tMittel);

        // ṁ_w = Q / (c_p · ΔT)
        var massFlowKgS = powerKW / (cp * spreadK);

        // V̇_w = ṁ_w / ρ  (in m³/h)
        var volumeFlowM3h = (massFlowKgS / rho) * 3600.0;

        return new HydraulicResult(
            PowerKW: powerKW,
            MassFlowKgS: massFlowKgS,
            VolumeFlowM3h: volumeFlowM3h,
            SpreadK: spreadK)
        {
            CpKJperKgK = cp,
            DensityKgM3 = rho,
        };
    }

    /// <summary>
    /// Prüft, ob das Medium die Luft überhaupt so erwärmen oder kühlen kann, wie es die
    /// Luftseite verlangt. Wärme fliesst nur vom Wärmeren zum Kälteren: Ein Erhitzer braucht
    /// einen Vorlauf über der Luftaustrittstemperatur, und sein Rücklauf kann nicht kälter
    /// sein als die eintretende Luft; beim Kühler umgekehrt.
    /// </summary>
    /// <param name="heizen">true = Lufterhitzer, false = Luftkühler.</param>
    /// <param name="twVl_C">Vorlauftemperatur [°C].</param>
    /// <param name="twRl_C">Rücklauftemperatur [°C].</param>
    /// <param name="tLuftEin_C">Lufttemperatur vor dem Register [°C].</param>
    /// <param name="tLuftAus_C">Lufttemperatur nach dem Register [°C].</param>
    /// <returns>Hinweis in Klartext; null, wenn nichts auffällt.</returns>
    public static string? Plausibilitaet(
        bool heizen, double twVl_C, double twRl_C, double tLuftEin_C, double tLuftAus_C)
    {
        if (!double.IsFinite(twVl_C) || !double.IsFinite(twRl_C)
            || !double.IsFinite(tLuftEin_C) || !double.IsFinite(tLuftAus_C))
            return null;

        const double tol = 0.05;

        if (heizen)
        {
            if (twVl_C < twRl_C - tol)
                return $"Vorlauf {twVl_C:0.#} °C kälter als Rücklauf {twRl_C:0.#} °C – vertauscht?";
            if (twVl_C <= tLuftAus_C + tol)
                return $"Vorlauf {twVl_C:0.#} °C liegt nicht über der Luftaustrittstemperatur {tLuftAus_C:0.#} °C";
            if (twRl_C < tLuftEin_C - tol)
                return $"Rücklauf {twRl_C:0.#} °C liegt unter der Lufteintrittstemperatur {tLuftEin_C:0.#} °C";
            return null;
        }

        if (twVl_C > twRl_C + tol)
            return $"Vorlauf {twVl_C:0.#} °C wärmer als Rücklauf {twRl_C:0.#} °C – vertauscht?";
        if (twVl_C >= tLuftAus_C - tol)
            return $"Vorlauf {twVl_C:0.#} °C liegt nicht unter der Luftaustrittstemperatur {tLuftAus_C:0.#} °C";
        if (twRl_C > tLuftEin_C + tol)
            return $"Rücklauf {twRl_C:0.#} °C liegt über der Lufteintrittstemperatur {tLuftEin_C:0.#} °C";
        return null;
    }
}
