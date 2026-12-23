namespace Lueftungstool.Core.AirComponents;

/// <summary>
/// Calculated sizing result for a weather protection grille (Wetterschutzgitter).
/// </summary>
/// <param name="EffectiveAreaM2">Required effective free area A_effective = Vdot / w [m²].</param>
/// <param name="RealAreaM2">Required real gross area A_real = A_effective / φ [m²].</param>
/// <param name="WidthM">Suggested width for rectangular geometry [m]. Zero for round geometry.</param>
/// <param name="HeightM">Suggested height for rectangular geometry [m]. Zero for round geometry.</param>
/// <param name="DiameterM">Required diameter for round geometry [m]. Zero for rectangular geometry.</param>
/// <param name="IsValid">True when the input values are physically valid and a result was computed.</param>
public record WeatherHoodResult(
    double EffectiveAreaM2,
    double RealAreaM2,
    double WidthM,
    double HeightM,
    double DiameterM,
    bool IsValid
);
