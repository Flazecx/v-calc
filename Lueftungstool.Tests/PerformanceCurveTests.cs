using Lueftungstool.Core.Components;

namespace Lueftungstool.Tests;

public class PerformanceCurveTests
{
    private static PerformanceCurve MakeFanCurve() => new()
    {
        Points = new()
        {
            new CurvePoint(200, 550),
            new CurvePoint(400, 500),
            new CurvePoint(600, 420),
            new CurvePoint(800, 320),
            new CurvePoint(1000, 200),
            new CurvePoint(1200, 80),
        }
    };

    // ── InterpolateDp ────────────────────────────────────────────────────────

    [Fact]
    public void InterpolateDp_AtExactPoint_ReturnsExactValue()
    {
        var curve = MakeFanCurve();
        Assert.Equal(500, curve.InterpolateDp(400), 1);
        Assert.Equal(320, curve.InterpolateDp(800), 1);
    }

    [Fact]
    public void InterpolateDp_BetweenPoints_ReturnsInterpolated()
    {
        var curve = MakeFanCurve();
        // Between 400 (500 Pa) and 600 (420 Pa), at 500: midpoint = 460
        var result = curve.InterpolateDp(500);
        Assert.Equal(460, result, 1);
    }

    [Fact]
    public void InterpolateDp_BelowRange_ReturnsFirstPoint()
    {
        var curve = MakeFanCurve();
        Assert.Equal(550, curve.InterpolateDp(100), 1);
    }

    [Fact]
    public void InterpolateDp_AboveRange_ReturnsLastPoint()
    {
        var curve = MakeFanCurve();
        Assert.Equal(80, curve.InterpolateDp(1500), 1);
    }

    [Fact]
    public void InterpolateDp_EmptyCurve_ReturnsZero()
    {
        var curve = new PerformanceCurve();
        Assert.Equal(0, curve.InterpolateDp(500));
    }

    [Fact]
    public void InterpolateDp_SinglePoint_ReturnsThatPoint()
    {
        var curve = new PerformanceCurve { Points = new() { new CurvePoint(500, 300) } };
        Assert.Equal(300, curve.InterpolateDp(500));
        Assert.Equal(300, curve.InterpolateDp(1000)); // single point always returned
    }

    // ── IsInRange ─────────────────────────────────────────────────────────────

    [Fact]
    public void IsInRange_ValidOperatingPoint_ReturnsTrue()
    {
        var curve = MakeFanCurve();
        // At 600 m3/h, curve gives 420 Pa — requesting 400 Pa should be fine
        Assert.True(curve.IsInRange(600, 400));
    }

    [Fact]
    public void IsInRange_ExceedsCurve_ReturnsFalse()
    {
        var curve = MakeFanCurve();
        // At 600 m3/h, curve gives 420 Pa — requesting 500 Pa exceeds available
        Assert.False(curve.IsInRange(600, 500));
    }

    [Fact]
    public void IsInRange_OutsideFlowRange_ReturnsFalse()
    {
        var curve = MakeFanCurve();
        Assert.False(curve.IsInRange(100, 300)); // below min flow
        Assert.False(curve.IsInRange(1500, 50)); // above max flow
    }

    // ── GetFlowRange ──────────────────────────────────────────────────────────

    [Fact]
    public void GetFlowRange_ReturnCorrectMinMax()
    {
        var curve = MakeFanCurve();
        var (min, max) = curve.GetFlowRange();
        Assert.Equal(200, min);
        Assert.Equal(1200, max);
    }

    [Fact]
    public void GetFlowRange_EmptyCurve_ReturnsZeros()
    {
        var curve = new PerformanceCurve();
        var (min, max) = curve.GetFlowRange();
        Assert.Equal(0, min);
        Assert.Equal(0, max);
    }
}
