using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Core.Components;

/// <summary>A single operating point on a fan or pump performance curve.</summary>
public sealed record CurvePoint(double VdotM3h, double DpPa);

/// <summary>
/// Performance curve (flow vs pressure) for fans and pumps.
/// Supports linear interpolation and operating point validation.
/// </summary>
public sealed class PerformanceCurve
{
    public List<CurvePoint> Points { get; set; } = new();

    /// <summary>
    /// Interpolate pressure at a given volume flow.
    /// Uses linear interpolation between the two nearest points.
    /// Returns 0 if no valid interpolation is possible.
    /// </summary>
    public double InterpolateDp(double vdotM3h)
    {
        if (Points.Count == 0) return 0;
        if (Points.Count == 1) return Points[0].DpPa;

        var sorted = Points.OrderBy(p => p.VdotM3h).ToList();

        // Clamp to range
        if (vdotM3h <= sorted[0].VdotM3h) return sorted[0].DpPa;
        if (vdotM3h >= sorted[^1].VdotM3h) return sorted[^1].DpPa;

        // Find bracketing points
        for (int i = 0; i < sorted.Count - 1; i++)
        {
            if (vdotM3h >= sorted[i].VdotM3h && vdotM3h <= sorted[i + 1].VdotM3h)
            {
                var x0 = sorted[i].VdotM3h;
                var x1 = sorted[i + 1].VdotM3h;
                var y0 = sorted[i].DpPa;
                var y1 = sorted[i + 1].DpPa;

                if (Math.Abs(x1 - x0) < 1e-9) return y0;

                var t = (vdotM3h - x0) / (x1 - x0);
                return y0 + t * (y1 - y0);
            }
        }

        return 0;
    }

    /// <summary>
    /// Check if an operating point falls within the valid range of the curve.
    /// An operating point is valid if the flow is within the curve range
    /// and the pressure at that flow is at or above the required pressure.
    /// </summary>
    public bool IsInRange(double vdotM3h, double dpPa)
    {
        if (Points.Count < 2) return false;

        var sorted = Points.OrderBy(p => p.VdotM3h).ToList();
        if (vdotM3h < sorted[0].VdotM3h || vdotM3h > sorted[^1].VdotM3h)
            return false;

        var availableDp = InterpolateDp(vdotM3h);
        return availableDp >= dpPa;
    }

    /// <summary>
    /// Get the minimum and maximum flow rates of the curve.
    /// </summary>
    public (double MinVdot, double MaxVdot) GetFlowRange()
    {
        if (Points.Count == 0) return (0, 0);
        var sorted = Points.OrderBy(p => p.VdotM3h).ToList();
        return (sorted[0].VdotM3h, sorted[^1].VdotM3h);
    }
}
