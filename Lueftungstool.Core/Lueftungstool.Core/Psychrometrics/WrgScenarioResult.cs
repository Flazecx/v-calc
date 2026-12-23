namespace Lueftungstool.Core.Psychrometrics;

/// <summary>
/// Ergebnis der WRG-Berechnung für ein einzelnes Szenario.
/// Enthält die resultierenden Luftzustände sowie abgeleitete Engineering-Metriken.
/// </summary>
public sealed record WrgScenarioResult(
    /// <summary>Name des Szenarios.</summary>
    string ScenarioName,

    /// <summary>Zuluft-Zustand nach WRG (verbesserter Außenluft-Zustand).</summary>
    AirState SupplyAir,

    /// <summary>Fortluft-Zustand nach WRG.</summary>
    AirState ExhaustOutlet,

    /// <summary>Temperaturgewinn der Zuluft gegenüber Außenluft [K].</summary>
    double TemperatureLift_K,

    /// <summary>Enthalpiegewinn der Zuluft gegenüber Außenluft [kJ/kg].</summary>
    double EnthalpyGain_kJPerKg,

    /// <summary>Feuchteübertragung auf die Zuluft [g/kg].</summary>
    double MoistureGain_gPerKg,

    /// <summary>
    /// Heizfall (Aussenluft kälter als das Ziel): Erwärmung der Aussenluft durch die WRG,
    /// angerechnet nur bis zur Zieltemperatur [K]. Negativ = die WRG kühlt die Zuluft und
    /// erhöht den Heizbedarf. Ausserhalb des Heizfalls 0.
    /// </summary>
    double HeatingReduction_Indicator,

    /// <summary>
    /// Kühlfall (Aussenluft wärmer als das Ziel): Abkühlung der Aussenluft durch die WRG,
    /// angerechnet nur bis zur Zieltemperatur [K]. Negativ = die WRG erwärmt die Zuluft und
    /// erhöht den Kühlbedarf. Ausserhalb des Kühlfalls 0.
    /// </summary>
    double CoolingReduction_Indicator,

    /// <summary>Hinweise zu besonderen Zuständen (Kondensat, Vereisung); null, wenn es keine gibt.</summary>
    string? Note = null
)
{
    /// <summary>
    /// Bedarf ohne WRG: Zieltemperatur − Aussenlufttemperatur [K].
    /// Positiv = heizen, negativ = kühlen.
    /// </summary>
    public double DemandWithoutWrg_K { get; init; }

    /// <summary>
    /// Rest mit WRG: Zieltemperatur − Zulufttemperatur nach dem Übertrager [K].
    /// Positiv = nachheizen, negativ = die Zuluft liegt über dem Ziel.
    /// </summary>
    public double RemainingToTarget_K { get; init; }

    /// <summary>
    /// Anteil des Bedarfs, den die WRG deckt [%]: höchstens 100, negativ = die WRG wirkt dem
    /// Bedarf entgegen. Null, wenn die Aussenluft auf der Zieltemperatur liegt (kein Bedarf).
    /// </summary>
    public double? DemandCoverage_Percent { get; init; }

    /// <summary>
    /// Feuchte, die auf der Zuluftseite über der Sättigung läge und im Übertrager ausfällt
    /// [g/kg trockene Luft]. Die Zuluft ist dann gesättigt.
    /// </summary>
    public double SupplyCondensate_gPerKg { get; init; }

    /// <summary>Kondensat auf der Fortluftseite [g/kg trockene Luft].</summary>
    public double ExhaustCondensate_gPerKg { get; init; }
}
