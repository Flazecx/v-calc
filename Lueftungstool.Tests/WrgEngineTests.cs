using Lueftungstool.Core.Psychrometrics;

namespace Lueftungstool.Tests;

/// <summary>
/// Unit tests for <see cref="WrgEngine"/>.
/// Covers frost-bypass calculation and mixing helpers.
/// </summary>
public class WrgEngineTests
{
    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>Creates an AirState from temperature and RH at sea level.</summary>
    private static AirState MakeState(double t, double rh = 50.0)
        => Psychrometrics.StateFrom_TRh(t, rh, 0.0);

    // ── Sättigungsbegrenzung (Kondensation auf der Fortluftseite) ─────────────

    [Fact]
    public void ApplySensible_ExhaustCooledBelowDewPoint_IsLimitedToSaturation()
    {
        // Winter: AUL −10 °C / 80 %, ABL 22 °C / 40 % (Taupunkt rund 7.8 °C), εT = 80 %, 400 m.
        // Die Fortluft kühlt auf −3.6 °C ab und kann dort nur noch rund 3 g/kg tragen.
        // Früher blieb x auf dem Abluftwert (6.9 g/kg) stehen – physikalisch unmöglich.
        const double h = 400.0;
        var aul = Psychrometrics.StateFrom_TRh(-10.0, 80.0, h);
        var abl = Psychrometrics.StateFrom_TRh(22.0, 40.0, h);

        var (zul, fol) = WrgEngine.ApplySensible(aul, abl, 80.0, h);

        Assert.Equal(-3.6, fol.T_C, 6);
        var xSat = Psychrometrics.SaturationHumidity_gPerKg(fol.T_C, h);
        Assert.InRange(xSat, 2.9, 3.2);
        Assert.Equal(xSat, fol.X_gPerKg, 9);
        Assert.Equal(100.0, fol.Rh_Percent, 9);
        Assert.Equal(Psychrometrics.Enthalpy_kJPerKg(fol.T_C, xSat), fol.H_kJPerKg, 9);

        // Zuluftseite: erwärmt, bleibt ungesättigt, x unverändert
        Assert.Equal(15.6, zul.T_C, 6);
        Assert.Equal(aul.X_gPerKg, zul.X_gPerKg, 9);
        Assert.True(zul.Rh_Percent < 100.0);
    }

    [Fact]
    public void ApplySensible_NoCondensation_KeepsHumidityOnBothSides()
    {
        // Milder Fall: Fortluft bleibt über ihrem Taupunkt → keine Begrenzung.
        var aul = MakeState(5.0, 60.0);
        var abl = MakeState(22.0, 30.0);

        var (zul, fol) = WrgEngine.ApplySensible(aul, abl, 70.0, 0.0);

        Assert.Equal(aul.X_gPerKg, zul.X_gPerKg, 9);
        Assert.Equal(abl.X_gPerKg, fol.X_gPerKg, 9);
        Assert.True(fol.Rh_Percent < 100.0);
    }

    [Fact]
    public void ApplyEnthalpyRotor_ExhaustSide_NeverSupersaturated()
    {
        const double h = 400.0;
        var aul = Psychrometrics.StateFrom_TRh(-12.0, 90.0, h);
        var abl = Psychrometrics.StateFrom_TRh(22.0, 50.0, h);

        foreach (var epsX in new[] { 0.0, 30.0, 60.0 })
        {
            var (zul, fol) = WrgEngine.ApplyEnthalpyRotor(aul, abl, 80.0, epsX, h);

            Assert.True(fol.X_gPerKg <= Psychrometrics.SaturationHumidity_gPerKg(fol.T_C, h) + 1e-9,
                $"Fortluft übersättigt bei εx={epsX} %.");
            Assert.True(zul.X_gPerKg <= Psychrometrics.SaturationHumidity_gPerKg(zul.T_C, h) + 1e-9,
                $"Zuluft übersättigt bei εx={epsX} %.");
        }
    }

    // ── CalcFrostBypassPct ────────────────────────────────────────────────────

    [Fact]
    public void CalcFrostBypassPct_NoBypassNeeded_ReturnsZero()
    {
        // Outdoor -5°C, exhaust 22°C, eps=75%, target=3°C
        // fol_hx = 22 - 0.75*(22-(-5)) = 22 - 20.25 = 1.75°C → above 0°C target
        // So no bypass is needed when target = 0°C (well below fol_hx of 1.75°C)
        var aul = MakeState(-5.0);
        var abl = MakeState(22.0);

        var bypass = WrgEngine.CalcFrostBypassPct(aul, abl, epsT_user: 75.0, tFolTarget_C: 0.0);

        // fol_hx = 22 - 0.75*(22-(-5)) = 1.75°C which is > 0°C target → no bypass needed
        Assert.Equal(0.0, bypass, precision: 6);
    }

    [Fact]
    public void CalcFrostBypassPct_BypassRequired_ReturnsPositiveValue()
    {
        // Outdoor -10°C, exhaust 22°C, eps=75%, frost limit=3°C
        // fol_hx = 22 - 0.75*(22-(-10)) = 22 - 24 = -2°C → below 3°C limit
        // epsT_req = (22-3)/(22-(-10)) = 19/32 = 59.375%
        // bypass = (1 - 59.375/75) * 100 = (1 - 0.79166…) * 100 ≈ 20.83%
        var aul = MakeState(-10.0);
        var abl = MakeState(22.0);

        var bypass = WrgEngine.CalcFrostBypassPct(aul, abl, epsT_user: 75.0, tFolTarget_C: 3.0);

        Assert.True(bypass > 0.0, $"Expected bypass > 0, got {bypass}");
        Assert.True(bypass <= 100.0, $"Expected bypass ≤ 100, got {bypass}");
        Assert.Equal(20.83, bypass, precision: 1);
    }

    [Fact]
    public void CalcFrostBypassPct_FullBypass_Returns100()
    {
        // Outdoor -10°C, exhaust 0°C, eps=75%, target=0°C
        // dT = 0 - (-10) = 10, epsT_req = (0-0)/10 = 0% → bypass = 100%
        var aul = MakeState(-10.0);
        var abl = MakeState(0.0);

        var bypass = WrgEngine.CalcFrostBypassPct(aul, abl, epsT_user: 75.0, tFolTarget_C: 0.0);

        Assert.Equal(100.0, bypass, precision: 6);
    }

    [Fact]
    public void CalcFrostBypassPct_EqualTemperatures_ReturnsZero()
    {
        // dT = 0 → no heat exchange possible → no bypass calculation needed
        var aul = MakeState(10.0);
        var abl = MakeState(10.0);

        var bypass = WrgEngine.CalcFrostBypassPct(aul, abl, epsT_user: 75.0, tFolTarget_C: 3.0);

        Assert.Equal(0.0, bypass, precision: 6);
    }

    [Fact]
    public void CalcFrostBypassPct_ZeroEfficiency_ReturnsZero()
    {
        // eps=0 → WRG off → no bypass needed
        var aul = MakeState(-10.0);
        var abl = MakeState(22.0);

        var bypass = WrgEngine.CalcFrostBypassPct(aul, abl, epsT_user: 0.0, tFolTarget_C: 3.0);

        Assert.Equal(0.0, bypass, precision: 6);
    }

    [Fact]
    public void CalcFrostBypassPct_ResultIsClampedToValidRange()
    {
        // Extreme values should never return values outside [0, 100]
        var aul = MakeState(-30.0);
        var abl = MakeState(25.0);

        var bypass = WrgEngine.CalcFrostBypassPct(aul, abl, epsT_user: 10.0, tFolTarget_C: 20.0);

        Assert.InRange(bypass, 0.0, 100.0);
    }
}
