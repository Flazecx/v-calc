using Lueftungstool.Core.Psychrometrics;

namespace Lueftungstool.Tests;

/// <summary>
/// Unit tests for AirFlowCalc (air-side mass-flow and thermal-power calculations).
/// </summary>
public class AirFlowCalcTests
{
    private const double Height = 0.0; // sea level

    private static AirState MakeState(double t, double rh, double x, double h) =>
        new AirState(t, rh, x, h, 1013.25);

    // ── DryAirMassFlow_kgs ───────────────────────────────────────────────────

    [Fact]
    public void DryAirMassFlow_TypicalValues_ReturnsPositive()
    {
        var state = MakeState(t: 20.0, rh: 50.0, x: 7.3, h: 38.5);
        var mDot = AirFlowCalc.DryAirMassFlow_kgs(1000.0, state, Height);

        Assert.True(double.IsFinite(mDot));
        Assert.True(mDot > 0.0, "Mass flow should be positive");
        // ~1000 m³/h at 20°C ≈ 0.33 kg/s dry air (rough check)
        Assert.InRange(mDot, 0.25, 0.40);
    }

    [Fact]
    public void DryAirMassFlow_ZeroVolume_ReturnsNaN()
    {
        var state = MakeState(t: 20.0, rh: 50.0, x: 7.3, h: 38.5);
        var mDot = AirFlowCalc.DryAirMassFlow_kgs(0.0, state, Height);

        Assert.True(double.IsNaN(mDot));
    }

    [Fact]
    public void DryAirMassFlow_NegativeVolume_ReturnsNaN()
    {
        var state = MakeState(t: 20.0, rh: 50.0, x: 7.3, h: 38.5);
        var mDot = AirFlowCalc.DryAirMassFlow_kgs(-500.0, state, Height);

        Assert.True(double.IsNaN(mDot));
    }

    [Fact]
    public void DryAirMassFlow_HigherTemperature_LowerDensity()
    {
        var cold = MakeState(t: 0.0, rh: 50.0, x: 2.0, h: 5.0);
        var warm = MakeState(t: 35.0, rh: 50.0, x: 18.0, h: 81.0);

        var mCold = AirFlowCalc.DryAirMassFlow_kgs(1000.0, cold, Height);
        var mWarm = AirFlowCalc.DryAirMassFlow_kgs(1000.0, warm, Height);

        Assert.True(mCold > mWarm, "Cold air is denser → higher mass flow for same volume");
    }

    // ── ThermalPower_kW ──────────────────────────────────────────────────────

    [Fact]
    public void ThermalPower_Heating_ReturnsPositive()
    {
        var inlet  = MakeState(t: 10.0, rh: 50.0, x: 3.8, h: 19.6);
        var outlet = MakeState(t: 25.0, rh: 20.0, x: 3.8, h: 34.8);

        var power = AirFlowCalc.ThermalPower_kW(inlet, outlet, 1000.0, Height);

        Assert.True(double.IsFinite(power));
        Assert.True(power > 0.0, "Heating power should be positive");
    }

    [Fact]
    public void ThermalPower_Cooling_ReturnsNegative()
    {
        var inlet  = MakeState(t: 30.0, rh: 50.0, x: 13.5, h: 64.5);
        var outlet = MakeState(t: 18.0, rh: 80.0, x: 10.3, h: 44.2);

        var power = AirFlowCalc.ThermalPower_kW(inlet, outlet, 1000.0, Height);

        Assert.True(double.IsFinite(power));
        Assert.True(power < 0.0, "Cooling power should be negative");
    }

    [Fact]
    public void ThermalPower_NoChange_ReturnsZero()
    {
        var state = MakeState(t: 20.0, rh: 50.0, x: 7.3, h: 38.5);

        var power = AirFlowCalc.ThermalPower_kW(state, state, 1000.0, Height);

        Assert.Equal(0.0, power, precision: 6);
    }

    [Fact]
    public void ThermalPower_ZeroVolume_ReturnsNaN()
    {
        var inlet  = MakeState(t: 10.0, rh: 50.0, x: 3.8, h: 19.6);
        var outlet = MakeState(t: 25.0, rh: 20.0, x: 3.8, h: 34.8);

        var power = AirFlowCalc.ThermalPower_kW(inlet, outlet, 0.0, Height);

        Assert.True(double.IsNaN(power));
    }
}
