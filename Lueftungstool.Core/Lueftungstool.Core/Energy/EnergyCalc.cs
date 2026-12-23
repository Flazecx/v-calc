using System;

namespace Lueftungstool.Core.Energy;

/// <summary>
/// Result record for energy performance calculations.
/// </summary>
/// <param name="HeatingEnergySaved_kWhPerA">Durch die WRG eingesparte Heizenergie.</param>
/// <param name="FanEnergy_kWhPerA">Strombedarf beider Ventilatoren zusammen.</param>
/// <param name="SfpValue_WPerM3s">
/// Anlagenkennwert: elektrische Leistung beider Ventilatoren, bezogen auf den grösseren der
/// beiden Volumenströme. Bei gleichen Volumenströmen die Summe der beiden Einzelwerte.
/// </param>
/// <param name="WrgEfficiencyPercent">Rückwärmzahl der WRG in %; 0 = keine WRG.</param>
/// <param name="WrgTargetMet">Rückwärmzahl erreicht den Richtwert des Anwenders; ohne Richtwert false.</param>
/// <param name="WrgTargetRemark">Klartext zum Vergleich mit dem Richtwert.</param>
/// <param name="SfpSupply_WPerM3s">Spezifische Ventilatorleistung Zuluft; 0 = kein Zuluftventilator.</param>
/// <param name="SfpExhaust_WPerM3s">Spezifische Ventilatorleistung Abluft; 0 = kein Abluftventilator.</param>
/// <param name="WrgTargetPercent">Richtwert des Anwenders für die Rückwärmzahl in %; null = keiner hinterlegt.</param>
public sealed record EnergyReport(
    double HeatingEnergySaved_kWhPerA,
    double FanEnergy_kWhPerA,
    double SfpValue_WPerM3s,
    double WrgEfficiencyPercent,
    bool WrgTargetMet,
    string WrgTargetRemark,
    double SfpSupply_WPerM3s,
    double SfpExhaust_WPerM3s,
    double? WrgTargetPercent = null,
    // Rückwärmzahl, mit der die Einsparung gerechnet ist: die eingegebene, begrenzt durch
    // das, was die Abluft hergibt (bei mehr Zuluft als Abluft)
    double WrgEfficiencyUsedPercent = 0,
    // Anteil des Ventilatorstroms, den der Druckverlust der WRG verursacht (beide Luftseiten)
    double WrgFanEnergy_kWhPerA = 0
);

/// <summary>
/// Ein Ventilator der Anlage für die energetische Bewertung: sein Volumenstrom, sein
/// Gesamtdruck und sein Gesamtwirkungsgrad (elektrische Leistung → Luftleistung, also
/// Ventilator × Motor × Antrieb).
/// </summary>
/// <param name="VdotM3h">Volumenstrom der Luftseite in m³/h; 0 = Luftseite fehlt.</param>
/// <param name="DpTotalPa">Gesamtdruck des Ventilators in Pa.</param>
/// <param name="EtaTotalPercent">Gesamtwirkungsgrad in % (0..100).</param>
public readonly record struct FanSide(double VdotM3h, double DpTotalPa, double EtaTotalPercent);

/// <summary>
/// Energy performance calculations for ventilation systems.
/// Includes heating energy savings via WRG (degree-day method),
/// fan energy consumption, SFP classification per fan,
/// and a comparison of the heat recovery efficiency with a guide value.
/// </summary>
public static class EnergyCalc
{
    /// <summary>Stunden eines Jahres (Dauerbetrieb).</summary>
    public const double HoursPerYear = 8760.0;

    /// <summary>
    /// Hinweistext zum WRG-Richtwert für Oberfläche und Bericht.
    /// </summary>
    public const string WrgTargetNote =
        "Der Richtwert für die Rückwärmzahl ist eine eigene Vorgabe des Anwenders " +
        "(«Daten → Eigene Vorgaben…»). Orientierung für die Auslegung, kein Nachweis.";

    /// <summary>
    /// Annual heating energy saved by the heat recovery unit using the degree-day method.
    ///
    /// Q = V̇ · ρ · cp · HDD · 24 h/d · εT · (Betriebsstunden / 8760)
    ///
    /// Die Gradtagzahl beschreibt die Heizperiode bei Dauerbetrieb. Läuft die Anlage nur
    /// einen Teil des Jahres, wird die Einsparung im Verhältnis der Betriebsstunden gekürzt
    /// (Annahme: Betriebszeit gleichmässig über die Heizperiode verteilt).
    /// </summary>
    /// <param name="vdotM3h">Airflow in m3/h.</param>
    /// <param name="epsT_percent">Temperature effectiveness of WRG in % (0-100).</param>
    /// <param name="heatingDegreeDays">Heating degree days (Kd) for the location.</param>
    /// <param name="densityKgM3">Air density in kg/m3 (default 1.2).</param>
    /// <param name="cpKjKgK">Specific heat capacity of air in kJ/(kg·K) (default 1.006).</param>
    /// <param name="operatingHoursPerA">Operating hours per year (default: continuous, 8760 h).</param>
    /// <returns>Annual heating energy saved in kWh/a.</returns>
    public static double HeatingEnergySaved_kWhPerA(
        double vdotM3h,
        double epsT_percent,
        double heatingDegreeDays,
        double densityKgM3 = 1.2,
        double cpKjKgK = 1.006,
        double operatingHoursPerA = HoursPerYear)
    {
        if (vdotM3h <= 0 || epsT_percent <= 0 || heatingDegreeDays <= 0 || operatingHoursPerA <= 0) return 0;

        var vdotM3s = vdotM3h / 3600.0;
        var epsT = Math.Clamp(epsT_percent / 100.0, 0, 1);
        var operatingShare = Math.Clamp(operatingHoursPerA / HoursPerYear, 0, 1);

        // V̇[m³/s] · ρ[kg/m³] · cp[kJ/(kg·K)] = kW/K;  · HDD[K·d] · 24[h/d] = kWh
        return vdotM3s * densityKgM3 * cpKjKgK * heatingDegreeDays * 24.0 * epsT * operatingShare;
    }

    /// <summary>
    /// Annual fan energy consumption.
    /// P_fan = (V_dot * dp_total) / (eta_fan * eta_motor)
    /// E_fan = P_fan * operating_hours / 1000
    /// </summary>
    /// <param name="vdotM3h">Airflow in m3/h.</param>
    /// <param name="dpTotalPa">Total pressure loss in Pa (both supply + exhaust combined).</param>
    /// <param name="etaFanPercent">Fan efficiency in % (0-100).</param>
    /// <param name="etaMotorPercent">Motor efficiency in % (0-100).</param>
    /// <param name="operatingHoursPerA">Operating hours per year.</param>
    /// <returns>Annual fan energy in kWh/a.</returns>
    public static double FanEnergy_kWhPerA(
        double vdotM3h,
        double dpTotalPa,
        double etaFanPercent,
        double etaMotorPercent,
        double operatingHoursPerA)
    {
        if (vdotM3h <= 0 || dpTotalPa <= 0 || etaFanPercent <= 0 || etaMotorPercent <= 0 || operatingHoursPerA <= 0)
            return 0;

        var vdotM3s = vdotM3h / 3600.0;
        var etaFan = Math.Clamp(etaFanPercent / 100.0, 0.01, 1.0);
        var etaMotor = Math.Clamp(etaMotorPercent / 100.0, 0.01, 1.0);

        // P_el [W] = (V_dot [m3/s] * dp [Pa]) / (eta_fan * eta_motor)
        var pelW = (vdotM3s * dpTotalPa) / (etaFan * etaMotor);

        // E [kWh/a] = P [W] * hours / 1000
        return pelW * operatingHoursPerA / 1000.0;
    }

    /// <summary>
    /// Elektrische Leistung eines Ventilators in W aus Volumenstrom, Gesamtdruck und
    /// Gesamtwirkungsgrad: P = V̇ · Δp / η.
    /// </summary>
    /// <param name="vdotM3h">Volumenstrom in m³/h.</param>
    /// <param name="dpTotalPa">Gesamtdruck des Ventilators in Pa.</param>
    /// <param name="etaTotalPercent">Gesamtwirkungsgrad in % (Ventilator × Motor × Antrieb).</param>
    /// <returns>Leistung in W; 0 ohne Volumenstrom, Druck oder Wirkungsgrad.</returns>
    public static double FanPower_W(double vdotM3h, double dpTotalPa, double etaTotalPercent)
    {
        if (!(vdotM3h > 0) || !(dpTotalPa > 0) || !(etaTotalPercent > 0)) return 0;

        var eta = Math.Clamp(etaTotalPercent / 100.0, 0.0001, 1.0);
        return (vdotM3h / 3600.0) * dpTotalPa / eta;
    }

    /// <summary>
    /// Specific Fan Power: SFP = P_el [W] / V_dot [m3/s].
    /// </summary>
    public static double Sfp_WPerM3s(double pelWatts, double vdotM3h)
    {
        if (pelWatts <= 0 || vdotM3h <= 0) return 0;
        var vdotM3s = vdotM3h / 3600.0;
        return pelWatts / vdotM3s;
    }

    /// <summary>
    /// Compute SFP of one fan from its pressure rise and efficiencies (convenience overload).
    /// </summary>
    public static double Sfp_WPerM3s(double vdotM3h, double dpTotalPa, double etaFanPercent, double etaMotorPercent)
    {
        if (vdotM3h <= 0 || dpTotalPa <= 0 || etaFanPercent <= 0 || etaMotorPercent <= 0) return 0;

        var vdotM3s = vdotM3h / 3600.0;
        var etaFan = Math.Clamp(etaFanPercent / 100.0, 0.01, 1.0);
        var etaMotor = Math.Clamp(etaMotorPercent / 100.0, 0.01, 1.0);

        var pelW = (vdotM3s * dpTotalPa) / (etaFan * etaMotor);
        return pelW / vdotM3s;
    }

    /// <summary>
    /// Die WRG ist ein Kreislaufverbundsystem. Für diese Bauart kann der Anwender einen
    /// eigenen Richtwert hinterlegen, weil sie bauartbedingt tiefere Rückwärmzahlen erreicht.
    /// </summary>
    /// <param name="wrgType">WRG type identifier (e.g. "Plattentauscher", "Rotationswaermetauscher", "KVS").</param>
    public static bool IsRunAroundCoil(string? wrgType)
    {
        if (string.IsNullOrWhiteSpace(wrgType)) return false;
        return wrgType.Contains("KVS", StringComparison.OrdinalIgnoreCase)
            || wrgType.Contains("Kreislaufverbund", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Vergleicht die Rückwärmzahl mit dem Richtwert des Anwenders.
    /// Orientierung für die Auslegung, kein Nachweis. Ohne Richtwert gibt es kein «erreicht».
    /// </summary>
    /// <param name="epsT_percent">Temperature effectiveness in %.</param>
    /// <param name="targetPercent">Richtwert des Anwenders in %; null oder 0 = keiner hinterlegt.</param>
    public static bool MeetsWrgTarget(double epsT_percent, double? targetPercent)
        => targetPercent is > 0 && epsT_percent >= targetPercent.Value;

    /// <summary>
    /// Klartext zum Vergleich der Rückwärmzahl mit dem Richtwert des Anwenders.
    /// </summary>
    /// <param name="epsT_percent">Rückwärmzahl, die bewertet wird, in %.</param>
    /// <param name="targetPercent">Richtwert des Anwenders in %; null oder 0 = keiner hinterlegt.</param>
    /// <param name="eingegeben">Eingegebene Rückwärmzahl in %, wenn sie von der bewerteten abweicht.</param>
    public static string GetWrgTargetRemark(double epsT_percent, double? targetPercent, double? eingegeben = null)
    {
        // Eingegeben, aber mit diesen Luftmengen nicht erreichbar: beide Zahlen nennen
        var zusatz = eingegeben is { } e && e > epsT_percent + 0.05 ? $" (eingegeben {e:0.#} %)" : "";
        if (epsT_percent <= 0 && zusatz.Length > 0)
            return $"Keine Wärmerückgewinnung{zusatz}.";

        if (epsT_percent <= 0)
            return "Keine Wärmerückgewinnung.";

        if (targetPercent is not > 0)
            return $"Rückwärmzahl {epsT_percent:0} %{zusatz}. Kein eigener Richtwert hinterlegt.";

        var target = targetPercent.Value;
        return epsT_percent >= target
            ? $"Rückwärmzahl {epsT_percent:0} %{zusatz} ≥ Richtwert {target:0} %."
            : $"Rückwärmzahl {epsT_percent:0} %{zusatz} < Richtwert {target:0} %.";
    }

    /// <summary>
    /// Build a complete energy report from system parameters. Ein Wirkungsgradpaar
    /// (Ventilator, Motor) gilt hier für beide Ventilatoren; ihr Produkt ist der
    /// Gesamtwirkungsgrad. Mit einem eigenen Gesamtwirkungsgrad je Ventilator: die
    /// Überladung mit <see cref="FanSide"/>.
    /// </summary>
    /// <param name="vdotM3h">Volumenstrom der Zuluftseite in m³/h (ohne <paramref name="vdotExhaustM3h"/> auch der Abluftseite).</param>
    /// <param name="dpTotalSupplyPa">Pressure rise of the supply fan in Pa.</param>
    /// <param name="dpTotalExhaustPa">Pressure rise of the exhaust fan in Pa.</param>
    /// <param name="epsT_percent">Temperature effectiveness of the WRG in %; 0 = no WRG.</param>
    /// <param name="wrgType">WRG type identifier.</param>
    /// <param name="heatingDegreeDays">Heating degree days (Kd).</param>
    /// <param name="etaFanPercent">Fan efficiency in %.</param>
    /// <param name="etaMotorPercent">Motor efficiency in %.</param>
    /// <param name="operatingHoursPerA">Operating hours per year.</param>
    /// <param name="densityKgM3">Air density in kg/m3.</param>
    /// <param name="vdotExhaustM3h">Volumenstrom der Abluftseite in m³/h; null = wie Zuluft.</param>
    public static EnergyReport BuildReport(
        double vdotM3h,
        double dpTotalSupplyPa,
        double dpTotalExhaustPa,
        double epsT_percent,
        string? wrgType,
        double heatingDegreeDays,
        double etaFanPercent,
        double etaMotorPercent,
        double operatingHoursPerA,
        double densityKgM3 = 1.2,
        double? vdotExhaustM3h = null,
        double? wrgTargetPercent = null)
    {
        var etaTotal = TotalEfficiency_Percent(etaFanPercent, etaMotorPercent);

        return BuildReport(
            new FanSide(vdotM3h, dpTotalSupplyPa, etaTotal),
            new FanSide(vdotExhaustM3h ?? vdotM3h, dpTotalExhaustPa, etaTotal),
            epsT_percent, wrgType, heatingDegreeDays, operatingHoursPerA, densityKgM3, wrgTargetPercent);
    }

    /// <summary>
    /// Gesamtwirkungsgrad in % aus Ventilator- und Motorwirkungsgrad (Produkt); 0, wenn
    /// einer der beiden fehlt.
    /// </summary>
    public static double TotalEfficiency_Percent(double etaFanPercent, double etaMotorPercent)
    {
        if (!(etaFanPercent > 0) || !(etaMotorPercent > 0)) return 0;
        return Math.Min(etaFanPercent, 100.0) * Math.Min(etaMotorPercent, 100.0) / 100.0;
    }

    /// <summary>
    /// Energetische Bewertung einer Anlage mit einem Gesamtwirkungsgrad je Ventilator.
    /// </summary>
    /// <param name="supply">Zuluftventilator: Volumenstrom, Gesamtdruck, Gesamtwirkungsgrad.</param>
    /// <param name="exhaust">Abluftventilator: Volumenstrom, Gesamtdruck, Gesamtwirkungsgrad.</param>
    /// <param name="epsT_percent">Rückwärmzahl der Zuluftseite in %; 0 = keine WRG.</param>
    /// <param name="wrgType">Bauart der WRG.</param>
    /// <param name="heatingDegreeDays">Heizgradtage (Kd).</param>
    /// <param name="operatingHoursPerA">Betriebsstunden pro Jahr.</param>
    /// <param name="densityKgM3">Luftdichte in kg/m³.</param>
    /// <param name="wrgTargetPercent">Eigener Richtwert der Rückwärmzahl in %; null = keiner.</param>
    /// <param name="recirculatedShare">Anteil der Umluft an der Zuluft im Heizbetrieb (0..1). Umluft strömt am
    /// Übertrager vorbei: zurückgewonnen wird nur aus der Aussenluft.</param>
    /// <param name="wrgDpPa">Druckverlust der WRG je Luftseite in Pa; 0 = unbekannt oder keine WRG.</param>
    public static EnergyReport BuildReport(
        FanSide supply,
        FanSide exhaust,
        double epsT_percent,
        string? wrgType,
        double heatingDegreeDays,
        double operatingHoursPerA,
        double densityKgM3 = 1.2,
        double? wrgTargetPercent = null,
        double recirculatedShare = 0.0,
        double wrgDpPa = 0.0)
    {
        var vSupply = Math.Max(0.0, supply.VdotM3h);
        var vExhaust = Math.Max(0.0, exhaust.VdotM3h);

        // Luftmengen durch den Übertrager: Umluft strömt an ihm vorbei.
        var umluft = double.IsFinite(recirculatedShare) ? Math.Clamp(recirculatedShare, 0.0, 1.0) : 0.0;
        var vOutdoor = vSupply * (1.0 - umluft);
        var vExhaustWrg = Math.Max(0.0, vExhaust - vSupply * umluft);

        // WRG: Die Rückwärmzahl gilt für die Zuluftseite – wie im Schema. Übertragen werden kann
        // höchstens, was die Abluft hergibt (Abkühlung bis auf die Aussenlufttemperatur); bei mehr
        // Zuluft als Abluft ist die Zuluftseite deshalb auf V̇_ABL / V̇_ZUL begrenzt.
        // Ohne eine der beiden Luftseiten gibt es keine Wärmerückgewinnung.
        var epsWrg = vOutdoor > 0 && vExhaustWrg > 0
            ? Psychrometrics.WrgEngine.EffectiveEps_Percent(epsT_percent, vOutdoor / vExhaustWrg)
            : 0.0;
        var heatSaved = HeatingEnergySaved_kWhPerA(
            vOutdoor, epsWrg, heatingDegreeDays, densityKgM3,
            operatingHoursPerA: operatingHoursPerA);

        // Leistung je Ventilator: Volumenstrom und Gesamtdruck seiner Luftseite, sein Gesamtwirkungsgrad
        var pSupplyW = FanPower_W(vSupply, supply.DpTotalPa, supply.EtaTotalPercent);
        var pExhaustW = FanPower_W(vExhaust, exhaust.DpTotalPa, exhaust.EtaTotalPercent);

        // Energie: beide Ventilatoren zusammen
        var hours = Math.Max(0.0, operatingHoursPerA);
        var fanEnergy = (pSupplyW + pExhaustW) * hours / 1000.0;

        // SFP je Ventilator
        var sfpSupply = Sfp_WPerM3s(pSupplyW, vSupply);
        var sfpExhaust = Sfp_WPerM3s(pExhaustW, vExhaust);

        // Anlagenkennwert: Leistung beider Ventilatoren, bezogen auf den grösseren Volumenstrom.
        // (SFP je Ventilator × sein Volumenstrom = seine Leistung; die Einheit des Volumenstroms kürzt sich.)
        var vMax = Math.Max(vSupply, vExhaust);
        var sfpPlant = vMax > 0 ? (sfpSupply * vSupply + sfpExhaust * vExhaust) / vMax : 0.0;

        // Was die WRG an Ventilatorstrom kostet: ihr Druckverlust auf beiden Luftseiten, mit der
        // Luftmenge, die durch den Übertrager strömt. Höchstens der Gesamtdruck der Seite.
        var dpWrg = epsT_percent > 0 && double.IsFinite(wrgDpPa) ? Math.Max(0.0, wrgDpPa) : 0.0;
        var pWrgW = FanPower_W(vOutdoor, Math.Min(dpWrg, Math.Max(0.0, supply.DpTotalPa)), supply.EtaTotalPercent)
                  + FanPower_W(vExhaustWrg, Math.Min(dpWrg, Math.Max(0.0, exhaust.DpTotalPa)), exhaust.EtaTotalPercent);
        var wrgFanEnergy = pWrgW * hours / 1000.0;

        var target = wrgTargetPercent is > 0 ? wrgTargetPercent : null;

        // Bewertet wird die Rückwärmzahl, die die Anlage mit ihren Luftmengen erreicht – nicht eine
        // eingegebene, die an den Luftmengen scheitert.
        var beideSeiten = vSupply > 0 && vExhaust > 0;
        var epsBewertet = epsT_percent > 0 && beideSeiten ? Math.Min(epsT_percent, epsWrg) : 0.0;
        var targetMet = MeetsWrgTarget(epsBewertet, target);
        var targetRemark = GetWrgTargetRemark(epsBewertet, target, eingegeben: epsT_percent);
        if (epsT_percent > 0 && !beideSeiten)
            targetRemark += " Ohne Zuluft- oder Abluftseite gibt es keine Wärmerückgewinnung.";

        // Offen ausweisen, womit die Einsparung gerechnet ist, wenn es nicht die eingegebenen Werte sind:
        // Umluft strömt am Übertrager vorbei, und die Rückwärmzahl kann an den Luftmengen scheitern.
        if (epsT_percent > 0 && vSupply > 0 && vExhaust > 0)
        {
            if (umluft > 0)
            {
                targetRemark += $" Umluft {umluft * 100.0:0.#} % der Zuluft strömt am Übertrager vorbei – die Einsparung ist mit {vOutdoor:0} m³/h Aussenluft gerechnet.";

                if (!(vExhaustWrg > 0))
                    targetRemark += " Durch den Übertrager strömt keine Fortluft – ohne Wärmerückgewinnung gerechnet.";
                else if (vOutdoor > 0 && epsWrg < epsT_percent - 0.05)
                    targetRemark += $" Mit {vOutdoor:0} m³/h Aussenluft und {vExhaustWrg:0} m³/h Fortluft durch den Übertrager erreichbar: {epsWrg:0.#} %.";
            }
            else if (epsWrg < epsT_percent - 0.05)
            {
                targetRemark += $" Mit {vSupply:0} m³/h Zuluft und {vExhaust:0} m³/h Abluft erreichbar: {epsWrg:0.#} % – damit ist die Einsparung gerechnet.";
            }
        }

        return new EnergyReport(
            HeatingEnergySaved_kWhPerA: heatSaved,
            FanEnergy_kWhPerA: fanEnergy,
            SfpValue_WPerM3s: sfpPlant,
            WrgEfficiencyPercent: epsT_percent,
            WrgTargetMet: targetMet,
            WrgTargetRemark: targetRemark,
            SfpSupply_WPerM3s: sfpSupply,
            SfpExhaust_WPerM3s: sfpExhaust,
            WrgTargetPercent: target,
            WrgEfficiencyUsedPercent: epsWrg,
            WrgFanEnergy_kWhPerA: wrgFanEnergy);
    }
}
