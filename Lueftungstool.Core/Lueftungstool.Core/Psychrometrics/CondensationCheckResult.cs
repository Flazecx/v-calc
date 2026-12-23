namespace Lueftungstool.Core.Psychrometrics;

/// <summary>
/// Ergebnis einer Kondensationsrisikoprüfung für eine Oberfläche im Luftleitungspfad.
/// </summary>
/// <param name="DewPoint_C">Berechneter Taupunkt der Luft in °C.</param>
/// <param name="SurfaceTemperature_C">Oberflächentemperatur in °C.</param>
/// <param name="Margin_C">
/// Temperaturdifferenz: SurfaceTemperature_C − DewPoint_C.
/// Positive Werte bedeuten kein Risiko, negative Werte bedeuten Kondensation.
/// </param>
/// <param name="RiskLevel">Klassifiziertes Kondensationsrisiko.</param>
/// <param name="Note">Optionale technische Hinweismeldung.</param>
public sealed record CondensationCheckResult(
    double DewPoint_C,
    double SurfaceTemperature_C,
    double Margin_C,
    CondensationRiskLevel RiskLevel,
    string? Note = null
);
