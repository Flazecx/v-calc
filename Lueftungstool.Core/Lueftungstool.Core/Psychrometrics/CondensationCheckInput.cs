namespace Lueftungstool.Core.Psychrometrics;

/// <summary>
/// Eingabedaten für eine Kondensationsrisikoprüfung.
/// </summary>
/// <param name="AirState">Luftzustand (Quelle für Taupunktberechnung).</param>
/// <param name="SurfaceTemperature_C">Oberflächentemperatur in °C.</param>
/// <param name="Context">Optionaler Bezeichner des Apparats oder Abschnitts (z.B. "Luftkühler").</param>
public sealed record CondensationCheckInput(
    AirState AirState,
    double SurfaceTemperature_C,
    string? Context = null
);
