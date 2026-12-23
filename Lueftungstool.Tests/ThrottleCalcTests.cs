using Lueftungstool.Core.PressureLoss;

namespace Lueftungstool.Tests;

public class ThrottleCalcTests
{
    // ── RequiredKv ───────────────────────────────────────────────────────────

    [Fact]
    public void RequiredKv_TypicalValues_ReturnsPositive()
    {
        // 100 Pa at 1000 m3/h, air density 1.2 kg/m3
        var kv = ThrottleCalc.RequiredKv(100, 1000, 1.2);
        Assert.True(kv > 0);
    }

    [Fact]
    public void RequiredKv_HigherDp_ReturnsLowerKv()
    {
        // Higher dp = more restriction = lower Kv
        var kvLow = ThrottleCalc.RequiredKv(50, 1000, 1.2);
        var kvHigh = ThrottleCalc.RequiredKv(200, 1000, 1.2);
        Assert.True(kvHigh < kvLow);
    }

    [Fact]
    public void RequiredKv_ZeroDp_ReturnsZero()
    {
        Assert.Equal(0, ThrottleCalc.RequiredKv(0, 1000, 1.2));
    }

    [Fact]
    public void RequiredKv_NegativeDp_ReturnsZero()
    {
        Assert.Equal(0, ThrottleCalc.RequiredKv(-10, 1000, 1.2));
    }

    [Fact]
    public void RequiredKv_ZeroFlow_ReturnsZero()
    {
        Assert.Equal(0, ThrottleCalc.RequiredKv(100, 0, 1.2));
    }

    // ── OrificeDiameterM ─────────────────────────────────────────────────────

    [Fact]
    public void OrificeDiameter_TypicalValues_ReturnsSmallerThanDuct()
    {
        // 50 Pa at 500 m3/h, 1.2 kg/m3, duct area 0.04 m2 (200x200 mm)
        var d = ThrottleCalc.OrificeDiameterM(50, 500, 1.2, 0.04);
        Assert.True(d > 0);

        // Orifice area should be smaller than duct area
        var orificeArea = Math.PI * d * d / 4.0;
        Assert.True(orificeArea < 0.04);
    }

    [Fact]
    public void OrificeDiameter_HigherDp_ReturnsSmallerDiameter()
    {
        var dLow = ThrottleCalc.OrificeDiameterM(20, 500, 1.2, 0.04);
        var dHigh = ThrottleCalc.OrificeDiameterM(200, 500, 1.2, 0.04);
        Assert.True(dHigh < dLow, "Higher dp requires smaller orifice");
    }

    [Fact]
    public void OrificeDiameter_ZeroDp_ReturnsZero()
    {
        Assert.Equal(0, ThrottleCalc.OrificeDiameterM(0, 500, 1.2, 0.04));
    }

    [Fact]
    public void OrificeDiameter_ZeroArea_ReturnsZero()
    {
        Assert.Equal(0, ThrottleCalc.OrificeDiameterM(50, 500, 1.2, 0));
    }

    [Fact]
    public void OrificeDiameter_RoundTrip_ProducesTheRequestedPressureDrop()
    {
        // Rohr D = 250 mm, 1000 m³/h, ρ = 1.2: w = 5.66 m/s, p_dyn = 19.2 Pa, Ziel 50 Pa.
        const double ductArea = Math.PI * 0.25 * 0.25 / 4.0;
        const double rho = 1.2;
        var w = 1000.0 / 3600.0 / ductArea;
        var pdyn = 0.5 * rho * w * w;

        var d = ThrottleCalc.OrificeDiameterM(50, 1000, rho, ductArea);

        // Rückrechnung mit dem Blendenbeiwert: die Blende muss 50 Pa erzeugen.
        var m = (Math.PI * d * d / 4.0) / ductArea;
        Assert.Equal(50.0, ThrottleCalc.OrificeZeta(m) * pdyn, 6);

        // Die frühere Auslegung ohne Strahleinschnürung lieferte 155 mm – eine solche Blende
        // drosselt real rund 190 Pa statt 50 Pa. Richtig sind rund 190 mm.
        Assert.InRange(d * 1000.0, 185, 195);
        var mOld = Math.Pow(0.1547 / 0.25, 2);
        Assert.InRange(ThrottleCalc.OrificeZeta(mOld) * pdyn, 180, 200);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(20)]
    [InlineData(100)]
    [InlineData(400)]
    public void OrificeDiameter_RoundTrip_RectangularDuct(double dpPa)
    {
        // Kanal 400×250, 2500 m³/h
        const double ductArea = 0.4 * 0.25;
        const double rho = 1.2;
        var w = 2500.0 / 3600.0 / ductArea;
        var pdyn = 0.5 * rho * w * w;

        var d = ThrottleCalc.OrificeDiameterM(dpPa, 2500, rho, ductArea);
        var m = (Math.PI * d * d / 4.0) / ductArea;

        Assert.InRange(m, 0.0, 1.0);
        Assert.Equal(dpPa, ThrottleCalc.OrificeZeta(m) * pdyn, 6);
    }

    [Fact]
    public void OrificeZeta_MatchesFormulaAndLimits()
    {
        // m = 0.5: [0.707·0.5^0.375 + 0.5]² / 0.25 = 4.37
        Assert.Equal(4.37, ThrottleCalc.OrificeZeta(0.5), 2);
        // m = 0.2: [0.707·0.8^0.375 + 0.8]² / 0.04 = 52.6
        Assert.Equal(52.6, ThrottleCalc.OrificeZeta(0.2), 1);

        Assert.Equal(0, ThrottleCalc.OrificeZeta(1.0));
        Assert.Equal(0, ThrottleCalc.OrificeZeta(1.5));
        Assert.True(double.IsPositiveInfinity(ThrottleCalc.OrificeZeta(0)));
        Assert.True(double.IsPositiveInfinity(ThrottleCalc.OrificeZeta(double.NaN)));
    }

    [Fact]
    public void OrificeZeta_ExceedsPureExpansionLoss_AndFallsWithOpening()
    {
        // Reiner Stossverlust (ohne Einschnürung): (1/m − 1)². Die scharfkantige Blende
        // liegt wegen der Strahleinschnürung überall deutlich darüber.
        var previous = double.PositiveInfinity;
        for (var m = 0.05; m < 0.96; m += 0.05)
        {
            var zeta = ThrottleCalc.OrificeZeta(m);
            var expansionOnly = Math.Pow(1.0 / m - 1.0, 2);

            Assert.True(zeta > expansionOnly, $"m={m:F2}: ζ={zeta:F2} ≤ {expansionOnly:F2}");
            Assert.True(zeta < previous, $"ζ muss mit der Öffnung fallen (m={m:F2}).");
            previous = zeta;
        }
    }

    [Fact]
    public void RequiredKv_MatchesDefinition()
    {
        // 100 Pa = 0.001 bar, ρ = 1.2 kg/m³: Kv = 1000 / sqrt(0.001 / 0.0012) = 1095.4
        Assert.Equal(1095.4, ThrottleCalc.RequiredKv(100, 1000, 1.2), 1);
    }

    // ── RequiredZeta ─────────────────────────────────────────────────────────

    [Fact]
    public void RequiredZeta_TypicalValues_ReturnsCorrectRatio()
    {
        // dp = 100 Pa, pdyn = 50 Pa → zeta = 2.0
        var zeta = ThrottleCalc.RequiredZeta(100, 50);
        Assert.Equal(2.0, zeta, 3);
    }

    [Fact]
    public void RequiredZeta_ZeroDp_ReturnsZero()
    {
        Assert.Equal(0, ThrottleCalc.RequiredZeta(0, 50));
    }

    [Fact]
    public void RequiredZeta_ZeroPdyn_ReturnsZero()
    {
        Assert.Equal(0, ThrottleCalc.RequiredZeta(100, 0));
    }
}
