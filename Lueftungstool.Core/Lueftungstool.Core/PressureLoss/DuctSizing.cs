using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Core.PressureLoss;

public enum DuctShape { Rectangular, Circular }

/// <summary>Proposed duct dimensions with resulting velocity and area.</summary>
public sealed record DuctSizeProposal(
    DuctShape Shape,
    double WidthM,
    double HeightM,
    double DiameterM,
    double ActualVelocityMps,
    double ActualAreaM2
);

/// <summary>
/// Auto-dimensioning for rectangular and circular ducts based on airflow and target velocity.
/// Uses common trade sizes for rectangular ducts and spiral pipes.
/// </summary>
public static class DuctSizing
{
    /// <summary>Common rectangular duct widths/heights in mm.</summary>
    public static readonly int[] StandardSizesMm =
        { 100, 150, 200, 250, 300, 400, 500, 600, 800, 1000, 1200, 1500, 2000 };

    /// <summary>Standard circular duct diameters in mm (common spiral pipe sizes CH/DE).</summary>
    public static readonly int[] StandardDiametersMm =
        { 80, 100, 125, 150, 160, 180, 200, 224, 250, 280, 315, 355, 400, 450, 500, 560, 630, 710, 800, 900, 1000, 1120, 1250 };

    /// <summary>
    /// Suggest rectangular duct dimensions (width x height) from standard sizes.
    /// Picks the smallest standard combination whose area meets the required airflow at target velocity.
    /// </summary>
    /// <param name="vdotM3h">Airflow in m3/h.</param>
    /// <param name="targetVelocityMps">Target air velocity in m/s.</param>
    /// <param name="maxAspectRatio">Maximum width/height ratio (default 4.0).</param>
    public static DuctSizeProposal? SuggestRectangular(double vdotM3h, double targetVelocityMps, double maxAspectRatio = 4.0)
    {
        if (vdotM3h <= 0 || targetVelocityMps <= 0) return null;

        var aReq = (vdotM3h / 3600.0) / targetVelocityMps; // m2

        DuctSizeProposal? best = null;

        foreach (var wMm in StandardSizesMm)
        {
            foreach (var hMm in StandardSizesMm)
            {
                if (hMm > wMm) continue; // enforce width >= height
                if (maxAspectRatio > 0 && (double)wMm / hMm > maxAspectRatio) continue;

                var w = wMm / 1000.0;
                var h = hMm / 1000.0;
                var area = w * h;

                if (area < aReq) continue;

                if (best is null || area < best.ActualAreaM2)
                {
                    var v = (vdotM3h / 3600.0) / area;
                    best = new DuctSizeProposal(DuctShape.Rectangular, w, h, 0, v, area);
                }
            }
        }

        return best;
    }

    /// <summary>
    /// Suggest circular duct diameter from standard spiral pipe sizes.
    /// Picks the smallest standard diameter whose area meets the required airflow at target velocity.
    /// </summary>
    public static DuctSizeProposal? SuggestCircular(double vdotM3h, double targetVelocityMps)
    {
        if (vdotM3h <= 0 || targetVelocityMps <= 0) return null;

        var aReq = (vdotM3h / 3600.0) / targetVelocityMps;
        var dReqMm = Math.Sqrt(4.0 * aReq / Math.PI) * 1000.0;

        foreach (var dMm in StandardDiametersMm)
        {
            if (dMm >= dReqMm)
            {
                var d = dMm / 1000.0;
                var area = Math.PI * d * d / 4.0;
                var v = (vdotM3h / 3600.0) / area;
                return new DuctSizeProposal(DuctShape.Circular, 0, 0, d, v, area);
            }
        }

        // Flow exceeds largest standard size — use the largest available
        var maxD = StandardDiametersMm[^1] / 1000.0;
        var maxArea = Math.PI * maxD * maxD / 4.0;
        var maxV = (vdotM3h / 3600.0) / maxArea;
        return new DuctSizeProposal(DuctShape.Circular, 0, 0, maxD, maxV, maxArea);
    }

    /// <summary>
    /// Suggest duct dimensions based on duct type (Kanal → rectangular, Rohr → circular).
    /// Returns null for Geraet type or invalid inputs.
    /// </summary>
    public static DuctSizeProposal? Suggest(double vdotM3h, double targetVelocityMps, DuctItemType type, double maxAspectRatio = 4.0)
    {
        return type switch
        {
            DuctItemType.Kanal => SuggestRectangular(vdotM3h, targetVelocityMps, maxAspectRatio),
            DuctItemType.Rohr => SuggestCircular(vdotM3h, targetVelocityMps),
            _ => null
        };
    }
}
