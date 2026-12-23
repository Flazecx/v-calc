using System;

namespace Lueftungstool.Core.AirComponents;

/// <summary>
/// Core sizing model for weather protection grilles (Wetterschutzgitter).
///
/// Engineering relationships:
///   A_effective = Vdot [m³/s] / w [m/s]
///   A_real      = A_effective / φ
///
/// For rectangular geometry a width-to-height ratio of approximately 1.6 : 1 is used
/// when no preferred width is specified.
/// For round geometry the diameter is derived from A_real = π × d² / 4.
/// </summary>
public static class WeatherHoodModel
{
    private const double DefaultAspectRatio = 1.6; // width : height

    /// <summary>
    /// Calculates the required grille dimensions from the given inputs.
    /// Returns an invalid result when any input is out of range.
    /// </summary>
    public static WeatherHoodResult Calculate(WeatherHoodInput input)
    {
        if (input.VdotM3H <= 0.0
            || input.VelocityMs <= 0.0
            || input.FreeAreaFactor <= 0.0
            || input.FreeAreaFactor > 1.0)
        {
            return new WeatherHoodResult(0.0, 0.0, 0.0, 0.0, 0.0, false);
        }

        // Convert airflow from m³/h to m³/s
        var vdotM3S = input.VdotM3H / 3600.0;

        // Effective area
        var effectiveArea = vdotM3S / input.VelocityMs;

        // Real gross area
        var realArea = effectiveArea / input.FreeAreaFactor;

        if (input.Shape == WeatherHoodShape.Round)
        {
            var diameter = Math.Sqrt(4.0 * realArea / Math.PI);
            return new WeatherHoodResult(effectiveArea, realArea, 0.0, 0.0, diameter, true);
        }
        else // Rectangular
        {
            double width, height;

            if (input.PreferredWidthM.HasValue && input.PreferredWidthM.Value > 0.0)
            {
                width = input.PreferredWidthM.Value;
                height = realArea / width;
            }
            else
            {
                // Suggest dimensions using the default aspect ratio (width : height = 1.6 : 1)
                width = Math.Sqrt(realArea * DefaultAspectRatio);
                height = realArea / width;
            }

            return new WeatherHoodResult(effectiveArea, realArea, width, height, 0.0, true);
        }
    }
}
