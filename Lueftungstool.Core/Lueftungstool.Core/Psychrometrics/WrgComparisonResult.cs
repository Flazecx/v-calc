namespace Lueftungstool.Core.Psychrometrics;

/// <summary>
/// Ergebnis eines WRG-Szenariovergleichs.
/// Enthält die Ergebnisse aller Szenarien sowie die Baseline (ohne WRG).
/// </summary>
public sealed record WrgComparisonResult(
    /// <summary>Ergebnis der Baseline (ohne WRG).</summary>
    WrgScenarioResult Baseline,

    /// <summary>Ergebnisse der WRG-Szenarien.</summary>
    IReadOnlyList<WrgScenarioResult> ScenarioResults,

    /// <summary>
    /// Zusammenfassung in einem Satz: Fall, Szenario mit der grössten Bedarfsdeckung, Rest.
    /// </summary>
    string? Summary = null
)
{
    /// <summary>
    /// Wahr, wenn mindestens ein Szenario den Heiz- bzw. Kühlbedarf senkt. Falsch, wenn kein
    /// Bedarf besteht oder die WRG ihm in allen Szenarien entgegenwirkt.
    /// </summary>
    public bool Beneficial { get; init; }
}
