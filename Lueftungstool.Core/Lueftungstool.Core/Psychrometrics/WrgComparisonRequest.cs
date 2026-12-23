namespace Lueftungstool.Core.Psychrometrics;

/// <summary>
/// Anfrage für einen WRG-Szenariovergleich.
/// Enthält eine Liste von Szenarien, die verglichen werden sollen.
/// </summary>
public sealed record WrgComparisonRequest(
    /// <summary>Liste der zu vergleichenden WRG-Szenarien (mindestens eines).</summary>
    IReadOnlyList<WrgScenarioInput> Scenarios,

    /// <summary>
    /// Ziel-Raumtemperatur für Heiz-/Kühlbedarfsberechnung [°C].
    /// Standard: 20°C (typische Komforttemperatur).
    /// </summary>
    double TargetRoomTemperature_C = 20.0
);
