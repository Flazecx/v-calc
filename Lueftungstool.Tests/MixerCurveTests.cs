using Lueftungstool.Core.Psychrometrics;

namespace Lueftungstool.Tests;

/// <summary>
/// Unit tests for <see cref="MixerCurve"/>.
/// Verifies that the physical mixing helper produces thermodynamically correct
/// results and that the nearest-fraction projection is stable and monotonic.
/// </summary>
public class MixerCurveTests
{
    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Create an AirState from temperature and humidity ratio (sea-level).
    /// Enthalpy is derived from the standard formula: h = 1.006·T + W·(2501 + 1.86·T).
    /// </summary>
    private static AirState MakeState(double t_C, double x_gPerKg)
    {
        var W = x_gPerKg / 1000.0;
        var h = 1.006 * t_C + W * (2501.0 + 1.86 * t_C);
        // rH is not needed for mixing math – pass a plausible placeholder.
        return new AirState(t_C, Rh_Percent: 50.0, x_gPerKg, h, P_hPa: 1013.25);
    }

    // ── GetMixStateAtFraction ────────────────────────────────────────────────

    [Fact]
    public void GetMixStateAtFraction_f0_ReturnsInletState()
    {
        var inlet = MakeState(10.0, 5.0);
        var tap   = MakeState(25.0, 12.0);

        var (t, x) = MixerCurve.GetMixStateAtFraction(0.0, inlet, tap);

        Assert.Equal(inlet.T_C,      t, precision: 6);
        Assert.Equal(inlet.X_gPerKg, x, precision: 6);
    }

    [Fact]
    public void GetMixStateAtFraction_f1_ReturnsTapState()
    {
        var inlet = MakeState(10.0, 5.0);
        var tap   = MakeState(25.0, 12.0);

        var (t, x) = MixerCurve.GetMixStateAtFraction(1.0, inlet, tap);

        Assert.Equal(tap.T_C,      t, precision: 6);
        Assert.Equal(tap.X_gPerKg, x, precision: 6);
    }

    [Fact]
    public void GetMixStateAtFraction_IntermediateF_XIsMonotonic()
    {
        // Inlet: cold/dry; Tap: warm/humid – x must increase monotonically with f.
        var inlet = MakeState(5.0, 3.0);
        var tap   = MakeState(30.0, 15.0);

        double prevX = double.NegativeInfinity;
        for (int i = 0; i <= 20; i++)
        {
            var f = (double)i / 20;
            var (_, x) = MixerCurve.GetMixStateAtFraction(f, inlet, tap);
            Assert.True(x >= prevX - 1e-9, $"x must be non-decreasing at f={f:F2}");
            prevX = x;
        }
    }

    [Fact]
    public void GetMixStateAtFraction_IntermediateF_HIsMonotonic()
    {
        // Inlet: cold/dry (lower h); Tap: warm/humid (higher h) – h increases with f.
        var inlet = MakeState(5.0, 3.0);
        var tap   = MakeState(30.0, 15.0);

        double prevH = double.NegativeInfinity;
        for (int i = 0; i <= 20; i++)
        {
            var f = (double)i / 20;
            var (t, x) = MixerCurve.GetMixStateAtFraction(f, inlet, tap);
            // Recompute h from the returned state
            var W = x / 1000.0;
            var h = 1.006 * t + W * (2501.0 + 1.86 * t);
            Assert.True(h >= prevH - 1e-9, $"h must be non-decreasing at f={f:F2}");
            prevH = h;
        }
    }

    [Fact]
    public void GetMixStateAtFraction_MidPoint_IsInterpolated()
    {
        var inlet = MakeState(10.0, 5.0);
        var tap   = MakeState(30.0, 15.0);

        var (t, x) = MixerCurve.GetMixStateAtFraction(0.5, inlet, tap);

        // x must be exactly the midpoint (linear in x)
        var xExpected = (inlet.X_gPerKg + tap.X_gPerKg) / 2.0;
        Assert.Equal(xExpected, x, precision: 6);

        // T must lie strictly between inlet and tap (non-linearity in T is expected)
        Assert.True(t > inlet.T_C, "Mixed T should exceed inlet T");
        Assert.True(t < tap.T_C,   "Mixed T should be below tap T");
    }

    [Fact]
    public void GetMixStateAtFraction_EqualStates_ReturnsSameState()
    {
        var s = MakeState(20.0, 8.0);

        var (t, x) = MixerCurve.GetMixStateAtFraction(0.5, s, s);

        Assert.Equal(s.T_C,      t, precision: 5);
        Assert.Equal(s.X_gPerKg, x, precision: 5);
    }

    [Fact]
    public void GetMixStateAtFraction_ColdDry_WarmHumid_ProducesValidState()
    {
        // Typical HVAC scenario: cold/dry outdoor + warm/humid recirculation
        var inlet = MakeState(-5.0, 1.5);
        var tap   = MakeState(22.0, 9.0);

        for (int i = 0; i <= 10; i++)
        {
            var f = (double)i / 10;
            var (t, x) = MixerCurve.GetMixStateAtFraction(f, inlet, tap);
            Assert.True(double.IsFinite(t), $"T must be finite at f={f:F1}");
            Assert.True(double.IsFinite(x), $"x must be finite at f={f:F1}");
            Assert.True(x >= 0.0, $"x must be >= 0 at f={f:F1}");
        }
    }

    // ── FindNearestFraction ──────────────────────────────────────────────────

    [Fact]
    public void FindNearestFraction_CursorAtInlet_ReturnsNearZero()
    {
        var inlet = MakeState(10.0, 5.0);
        var tap   = MakeState(28.0, 13.0);

        var f = MixerCurve.FindNearestFraction(inlet.T_C, inlet.X_gPerKg, inlet, tap);

        Assert.True(f < 0.05, $"f should be near 0 at inlet; got {f:F4}");
    }

    [Fact]
    public void FindNearestFraction_CursorAtTap_ReturnsNearOne()
    {
        var inlet = MakeState(10.0, 5.0);
        var tap   = MakeState(28.0, 13.0);

        var f = MixerCurve.FindNearestFraction(tap.T_C, tap.X_gPerKg, inlet, tap);

        Assert.True(f > 0.95, $"f should be near 1 at tap; got {f:F4}");
    }

    [Fact]
    public void FindNearestFraction_CursorOnCurve_ReturnsCorrectFraction()
    {
        var inlet = MakeState(8.0, 4.0);
        var tap   = MakeState(26.0, 12.0);

        // Generate a point exactly on the mixing curve at f = 0.4
        var (tExpected, xExpected) = MixerCurve.GetMixStateAtFraction(0.4, inlet, tap);

        var f = MixerCurve.FindNearestFraction(tExpected, xExpected, inlet, tap);

        Assert.True(Math.Abs(f - 0.4) < 0.01, $"Expected f ≈ 0.4, got {f:F4}");
    }

    [Fact]
    public void FindNearestFraction_CursorFarFromCurve_ResultIsClamped()
    {
        var inlet = MakeState(10.0, 5.0);
        var tap   = MakeState(25.0, 12.0);

        // Cursor placed far outside the mixing curve
        var f = MixerCurve.FindNearestFraction(40.0, 20.0, inlet, tap);

        Assert.True(f >= 0.0 && f <= 1.0, $"f must be in [0, 1]; got {f:F4}");
    }

    [Fact]
    public void FindNearestFraction_IsMonotonicAlongCurve()
    {
        // Sampling the mixing curve itself from inlet to tap should produce
        // monotonically increasing fractions.
        var inlet = MakeState(5.0, 2.0);
        var tap   = MakeState(30.0, 14.0);

        double prevF = -1;
        for (int i = 0; i <= 10; i++)
        {
            var fTrue = (double)i / 10;
            var (t, x) = MixerCurve.GetMixStateAtFraction(fTrue, inlet, tap);
            var fFound = MixerCurve.FindNearestFraction(t, x, inlet, tap);

            Assert.True(fFound >= prevF - 1e-3,
                $"Fraction should increase; got {fFound:F4} after {prevF:F4} at step {i}");
            prevF = fFound;
        }
    }
}
