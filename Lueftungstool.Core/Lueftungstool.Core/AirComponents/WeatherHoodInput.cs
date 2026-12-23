namespace Lueftungstool.Core.AirComponents;

/// <summary>
/// Input parameters for weather protection grille (Wetterschutzgitter) sizing.
/// </summary>
/// <param name="VdotM3H">Airflow in m³/h.</param>
/// <param name="VelocityMs">Target air velocity at the grille in m/s.</param>
/// <param name="FreeAreaFactor">Free-area ratio φ (dimensionless, 0 &lt; φ ≤ 1).</param>
/// <param name="Shape">Geometry shape: rectangular or round.</param>
/// <param name="PreferredWidthM">Optional preferred width for rectangular sizing in m. Null = auto-suggest.</param>
public record WeatherHoodInput(
    double VdotM3H,
    double VelocityMs,
    double FreeAreaFactor,
    WeatherHoodShape Shape,
    double? PreferredWidthM = null
);
