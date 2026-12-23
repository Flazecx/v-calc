namespace Lueftungstool.Core.Psychrometrics;

/// <summary>
/// Physical moist-air mixing curve helper.
/// Real mixing between two air states is linear in both humidity ratio (x) and
/// enthalpy (h).  Temperature T is NOT linear in x; it must be derived by
/// inverting the enthalpy formula:
///   h = 1.006·T + W·(2501 + 1.86·T)   where W = x/1000 [kg/kg]
///   → T = (h − 2501·W) / (1.006 + 1.86·W)
/// </summary>
public static class MixerCurve
{
    /// <summary>
    /// Returns the mixed air state at mixing fraction <paramref name="f"/> along the
    /// physical mixing curve between <paramref name="inlet"/> and <paramref name="tap"/>.
    /// </summary>
    /// <param name="f">Mixing fraction (0 = pure inlet, 1 = pure tap).</param>
    /// <param name="inlet">Fresh-air / inlet state (e.g. Mischbox inlet).</param>
    /// <param name="tap">Recirculation tap state (UmluftAbgriff).</param>
    /// <returns>
    /// Tuple (T_C, X_gPerKg) of the mixed state at fraction <paramref name="f"/>.
    /// </returns>
    public static (double T_C, double X_gPerKg) GetMixStateAtFraction(
        double f,
        AirState inlet,
        AirState tap)
    {
        f = Math.Clamp(f, 0.0, 1.0);

        // Linear interpolation in x [g/kg]
        var xMix = (1.0 - f) * inlet.X_gPerKg + f * tap.X_gPerKg;

        // Linear interpolation in h [kJ/kg]
        var hMix = (1.0 - f) * inlet.H_kJPerKg + f * tap.H_kJPerKg;

        // Invert h(T, x) for T
        var W     = Math.Max(0.0, xMix / 1000.0); // kg/kg
        var denom = 1.006 + 1.86 * W;
        var tMix  = denom > 1e-9 ? (hMix - 2501.0 * W) / denom : inlet.T_C;

        return (tMix, xMix);
    }

    /// <summary>
    /// Finds the fraction <c>f ∈ [0, 1]</c> on the physical mixing curve whose
    /// (T, x) coordinates are closest to the given cursor position in T-x space.
    /// Uses a coarse uniform scan followed by a fine uniform scan around the best candidate.
    /// </summary>
    /// <param name="tC">Cursor temperature [°C].</param>
    /// <param name="xg">Cursor absolute humidity [g/kg].</param>
    /// <param name="inlet">Inlet air state.</param>
    /// <param name="tap">Recirculation tap state.</param>
    /// <param name="coarseSamples">Number of equally-spaced samples for the initial scan (default 60).</param>
    /// <returns>Best-fit fraction f ∈ [0, 1].</returns>
    public static double FindNearestFraction(
        double tC,
        double xg,
        AirState inlet,
        AirState tap,
        int coarseSamples = 60)
    {
        // 1) Coarse scan
        double bestF  = 0.0;
        double bestD2 = double.PositiveInfinity;

        for (int i = 0; i <= coarseSamples; i++)
        {
            var f = (double)i / coarseSamples;
            var (tm, xm) = GetMixStateAtFraction(f, inlet, tap);
            var dt = tm - tC;
            var dx = xm - xg;
            var d2 = dt * dt + dx * dx;
            if (d2 < bestD2)
            {
                bestD2 = d2;
                bestF  = f;
            }
        }

        // 2) Refine: narrow the interval around bestF and re-scan
        var step = 1.0 / coarseSamples;
        var lo   = Math.Max(0.0, bestF - step);
        var hi   = Math.Min(1.0, bestF + step);

        const int RefineSteps = 40;
        for (int i = 0; i <= RefineSteps; i++)
        {
            var f = lo + (hi - lo) * i / RefineSteps;
            var (tm, xm) = GetMixStateAtFraction(f, inlet, tap);
            var dt = tm - tC;
            var dx = xm - xg;
            var d2 = dt * dt + dx * dx;
            if (d2 < bestD2)
            {
                bestD2 = d2;
                bestF  = f;
            }
        }

        return Math.Clamp(bestF, 0.0, 1.0);
    }
}
