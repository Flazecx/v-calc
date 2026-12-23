using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Lueftungstool.Core.Psychrometrics;

/// <summary>
/// Vergleicht WRG-Szenarien an einem Betriebspunkt: Zuluft und Fortluft nach dem Übertrager,
/// Gewinne gegenüber der Aussenluft und der Anteil des Heiz- bzw. Kühlbedarfs, den die WRG
/// bis zur Zieltemperatur der Zuluft deckt.
/// <para>
/// Der Bedarf ist der Temperaturhub von der Aussenluft zur Zieltemperatur. Angerechnet wird
/// die Wirkung der WRG nur bis zur Zieltemperatur: Was darüber hinausgeht, senkt keinen
/// Bedarf, sondern muss weggeregelt werden (Bypass, Leistungsregelung).
/// </para>
/// </summary>
public static class WrgAnalyzer
{
    /// <summary>
    /// Unterhalb dieser Differenz zwischen Aussenluft und Zieltemperatur besteht kein Bedarf [K]
    /// (halbe Auflösung der Anzeige von 0.1 K).
    /// </summary>
    public const double NoDemandThreshold_K = 0.05;

    /// <summary>Kleinste Menge, die als Kondensat ausgewiesen wird [g/kg trockene Luft].</summary>
    public const double CondensateThreshold_gPerKg = 0.005;

    /// <summary>
    /// Analysiert ein einzelnes WRG-Szenario und berechnet die resultierenden Luftzustände
    /// sowie die Kennwerte gegenüber der Zieltemperatur.
    /// </summary>
    /// <param name="input">Szenario-Eingabedaten.</param>
    /// <param name="targetRoomTemperature_C">Zieltemperatur der Zuluft [°C].</param>
    /// <returns>Szenario-Ergebnis mit Luftzuständen und Kennwerten.</returns>
    /// <exception cref="ArgumentNullException">Wenn <paramref name="input"/> null ist.</exception>
    public static WrgScenarioResult AnalyzeScenario(
        WrgScenarioInput input,
        double targetRoomTemperature_C = 20.0)
    {
        if (input is null)
            throw new ArgumentNullException(nameof(input));

        // Bestimme ob latente Übertragung stattfindet
        var hasLatentTransfer = input.LatentEfficiency_Percent > 0.0;

        // Berechne WRG-Übertragung
        (AirState supplyAir, AirState exhaustOutlet) = hasLatentTransfer
            ? WrgEngine.ApplyEnthalpyPlate(
                input.OutdoorAir,
                input.ExhaustAir,
                input.SensibleEfficiency_Percent,
                input.LatentEfficiency_Percent,
                input.Height_m)
            : WrgEngine.ApplySensible(
                input.OutdoorAir,
                input.ExhaustAir,
                input.SensibleEfficiency_Percent,
                input.Height_m);

        // Gewinne gegenüber der Aussenluft
        var tempLift = supplyAir.T_C - input.OutdoorAir.T_C;
        var enthalpyGain = supplyAir.H_kJPerKg - input.OutdoorAir.H_kJPerKg;
        var moistureGain = supplyAir.X_gPerKg - input.OutdoorAir.X_gPerKg;

        // Bedarf ohne WRG und Rest mit WRG, beide gegenüber der Zieltemperatur
        var demand = targetRoomTemperature_C - input.OutdoorAir.T_C;      // > 0 heizen, < 0 kühlen
        var remaining = targetRoomTemperature_C - supplyAir.T_C;

        var heatingReduction = 0.0;
        var coolingReduction = 0.0;
        double? coverage = null;

        if (demand >= NoDemandThreshold_K)
        {
            // Heizfall: Die Erwärmung zählt nur bis zur Zieltemperatur.
            heatingReduction = Math.Min(supplyAir.T_C, targetRoomTemperature_C) - input.OutdoorAir.T_C;
            coverage = heatingReduction / demand * 100.0;
        }
        else if (demand <= -NoDemandThreshold_K)
        {
            // Kühlfall: Die Abkühlung zählt nur bis zur Zieltemperatur.
            coolingReduction = input.OutdoorAir.T_C - Math.Max(supplyAir.T_C, targetRoomTemperature_C);
            coverage = coolingReduction / -demand * 100.0;
        }

        // Kondensat: Feuchte, die nach der Übertragung über der Sättigung läge. Der Rechenkern
        // begrenzt den Zustand auf die Sättigung; hier wird die Differenz ausgewiesen.
        var epsX = hasLatentTransfer
            ? Math.Clamp(input.LatentEfficiency_Percent, 0.0, 100.0) / 100.0
            : 0.0;
        var transferred = epsX * (input.ExhaustAir.X_gPerKg - input.OutdoorAir.X_gPerKg);
        var supplyCondensate = Math.Max(0.0, input.OutdoorAir.X_gPerKg + transferred - supplyAir.X_gPerKg);
        var exhaustCondensate = Math.Max(0.0, input.ExhaustAir.X_gPerKg - transferred - exhaustOutlet.X_gPerKg);
        if (supplyCondensate < CondensateThreshold_gPerKg) supplyCondensate = 0.0;
        if (exhaustCondensate < CondensateThreshold_gPerKg) exhaustCondensate = 0.0;

        return new WrgScenarioResult(
            ScenarioName: input.ScenarioName,
            SupplyAir: supplyAir,
            ExhaustOutlet: exhaustOutlet,
            TemperatureLift_K: tempLift,
            EnthalpyGain_kJPerKg: enthalpyGain,
            MoistureGain_gPerKg: moistureGain,
            HeatingReduction_Indicator: heatingReduction,
            CoolingReduction_Indicator: coolingReduction,
            Note: BuildNote(exhaustOutlet, supplyCondensate, exhaustCondensate))
        {
            DemandWithoutWrg_K = demand,
            RemainingToTarget_K = remaining,
            DemandCoverage_Percent = coverage,
            SupplyCondensate_gPerKg = supplyCondensate,
            ExhaustCondensate_gPerKg = exhaustCondensate,
        };
    }

    /// <summary>
    /// Hinweise zu Kondensat und Vereisung. Die Rechnung ist trocken: Die Kondensationswärme
    /// ist nicht bilanziert, die gerechnete Fortluft liegt damit auf der kalten Seite.
    /// </summary>
    private static string? BuildNote(AirState exhaustOutlet, double supplyCondensate, double exhaustCondensate)
    {
        var notes = new List<string>();

        if (supplyCondensate > 0.0)
            notes.Add($"Zuluftseite gesättigt: {Zahl(supplyCondensate, 2)} g/kg fallen im Übertrager als Kondensat aus");

        if (exhaustCondensate > 0.0)
        {
            notes.Add(exhaustOutlet.T_C < 0.0
                ? $"Fortluftseite: {Zahl(exhaustCondensate, 2)} g/kg Kondensat bei {Zahl(exhaustOutlet.T_C, 1)} °C – Vereisung des Übertragers möglich"
                : $"Fortluftseite: {Zahl(exhaustCondensate, 2)} g/kg Kondensat");
        }

        return notes.Count == 0 ? null : string.Join(" · ", notes);
    }

    /// <summary>
    /// Führt einen Vergleich mehrerer WRG-Szenarien durch.
    /// Berechnet für jedes Szenario die Ergebnisse und vergleicht sie mit einer Baseline (ohne WRG).
    /// </summary>
    /// <param name="request">Vergleichsanfrage mit Szenarien.</param>
    /// <returns>Vergleichsergebnis mit Baseline und allen Szenarien.</returns>
    /// <exception cref="ArgumentNullException">Wenn <paramref name="request"/> null ist.</exception>
    /// <exception cref="ArgumentException">Wenn keine Szenarien angegeben wurden.</exception>
    public static WrgComparisonResult CompareScenarios(WrgComparisonRequest request)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));

        if (request.Scenarios is null || request.Scenarios.Count == 0)
            throw new ArgumentException("Mindestens ein Szenario muss angegeben werden.", nameof(request));

        // Erstelle Baseline (ohne WRG) vom ersten Szenario
        var firstScenario = request.Scenarios[0];
        var baselineInput = new WrgScenarioInput(
            ScenarioName: "Ohne WRG",
            OutdoorAir: firstScenario.OutdoorAir,
            ExhaustAir: firstScenario.ExhaustAir,
            SensibleEfficiency_Percent: 0.0,
            LatentEfficiency_Percent: 0.0,
            Height_m: firstScenario.Height_m,
            WrgType: null
        );

        var baseline = AnalyzeScenario(baselineInput, request.TargetRoomTemperature_C);

        // Analysiere alle Szenarien
        var scenarioResults = request.Scenarios
            .Select(s => AnalyzeScenario(s, request.TargetRoomTemperature_C))
            .ToList();

        var (summary, beneficial) = GenerateSummary(baseline, scenarioResults, request.TargetRoomTemperature_C);

        return new WrgComparisonResult(
            Baseline: baseline,
            ScenarioResults: scenarioResults,
            Summary: summary)
        {
            Beneficial = beneficial,
        };
    }

    /// <summary>
    /// Szenario mit der grössten Bedarfsdeckung. Bei gleicher Deckung entscheidet die Enthalpie:
    /// im Heizfall der grössere Gewinn (Feuchterückgewinn), im Kühlfall die tiefere Zuluftenthalpie.
    /// Null, wenn kein Bedarf besteht.
    /// </summary>
    public static WrgScenarioResult? BestScenario(IReadOnlyList<WrgScenarioResult> scenarios)
    {
        if (scenarios is null || scenarios.Count == 0) return null;
        if (scenarios[0].DemandCoverage_Percent is null) return null;

        var heating = scenarios[0].DemandWithoutWrg_K > 0.0;
        return scenarios
            .OrderByDescending(s => Math.Round(s.DemandCoverage_Percent ?? double.NegativeInfinity, 6))
            .ThenByDescending(s => heating ? s.EnthalpyGain_kJPerKg : -s.EnthalpyGain_kJPerKg)
            .First();
    }

    private static (string Text, bool Beneficial) GenerateSummary(
        WrgScenarioResult baseline,
        IReadOnlyList<WrgScenarioResult> scenarios,
        double targetTemp)
    {
        if (scenarios.Count == 0)
            return ("Keine Szenarien vorhanden.", false);

        var outdoorTemp = baseline.SupplyAir.T_C;      // Baseline = Aussenluft
        var demand = baseline.DemandWithoutWrg_K;
        var best = BestScenario(scenarios);

        // Kein Bedarf: Die Aussenluft liegt auf der Zieltemperatur.
        if (best is null)
        {
            var verschiebt = scenarios.Any(s => Math.Abs(s.TemperatureLift_K) >= NoDemandThreshold_K);
            return ($"Kein Heiz- und kein Kühlbedarf: Die Aussenluft liegt auf der Zieltemperatur ({Zahl(targetTemp, 1)} °C)."
                    + (verschiebt ? " Die WRG verschiebt die Zuluft vom Ziel weg – WRG umgehen (Bypass)." : ""),
                    false);
        }

        var coverage = best.DemandCoverage_Percent ?? 0.0;
        var rest = best.RemainingToTarget_K;

        if (demand > 0.0)
        {
            var kopf = $"Heizfall (Aussenluft {Zahl(outdoorTemp, 1)} °C, Ziel {Zahl(targetTemp, 1)} °C): ";

            if (coverage <= 0.0)
            {
                return (kopf + (best.TemperatureLift_K <= -NoDemandThreshold_K
                    ? "Die Abluft ist kälter als die Aussenluft – die WRG kühlt die Zuluft ab. WRG umgehen (Bypass)."
                    : "Kein Szenario erwärmt die Zuluft."), false);
            }

            if (rest >= NoDemandThreshold_K)
                return (kopf + $"«{best.ScenarioName}» deckt {Zahl(coverage, 0)} % des Temperaturhubs von {Zahl(demand, 1)} K; " +
                        $"es bleiben {Zahl(rest, 1)} K nachzuheizen.", true);

            return (kopf + $"«{best.ScenarioName}» deckt den Temperaturhub von {Zahl(demand, 1)} K ganz."
                    + (rest <= -NoDemandThreshold_K
                        ? $" Ungeregelt läge die Zuluft {Zahl(-rest, 1)} K über dem Ziel – Leistung der WRG begrenzen (Bypass oder Regelung)."
                        : ""), true);
        }
        else
        {
            var kopf = $"Kühlfall (Aussenluft {Zahl(outdoorTemp, 1)} °C, Ziel {Zahl(targetTemp, 1)} °C): ";

            if (coverage <= 0.0)
            {
                return (kopf + (best.TemperatureLift_K >= NoDemandThreshold_K
                    ? "Die Abluft ist wärmer als die Aussenluft – die WRG erwärmt die Zuluft. WRG umgehen (Bypass)."
                    : "Kein Szenario kühlt die Zuluft."), false);
            }

            if (rest <= -NoDemandThreshold_K)
                return (kopf + $"«{best.ScenarioName}» deckt {Zahl(coverage, 0)} % der Abkühlung von {Zahl(-demand, 1)} K; " +
                        $"es bleiben {Zahl(-rest, 1)} K nachzukühlen.", true);

            return (kopf + $"«{best.ScenarioName}» deckt die Abkühlung von {Zahl(-demand, 1)} K ganz."
                    + (rest >= NoDemandThreshold_K
                        ? $" Ungeregelt läge die Zuluft {Zahl(rest, 1)} K unter dem Ziel – Leistung der WRG begrenzen (Bypass oder Regelung)."
                        : ""), true);
        }
    }

    /// <summary>Zahl mit Dezimalpunkt, unabhängig von der Sprache des Rechners; kein «-0.0».</summary>
    private static string Zahl(double wert, int stellen)
    {
        var gerundet = Math.Round(wert, stellen, MidpointRounding.AwayFromZero);
        if (gerundet == 0.0) gerundet = 0.0;      // −0 → 0
        return gerundet.ToString("F" + stellen, CultureInfo.InvariantCulture);
    }
}
