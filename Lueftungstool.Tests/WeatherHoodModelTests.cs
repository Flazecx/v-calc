using Lueftungstool.Core.AirComponents;

namespace Lueftungstool.Tests;

/// <summary>
/// Unit tests for WeatherHoodModel (Wetterschutzgitter free-area sizing).
/// </summary>
public class WeatherHoodModelTests
{
    // ── Reference sample from issue specification ─────────────────────────
    // Vdot = 4000 m³/h, w = 2.5 m/s, φ = 0.55
    // Expected: A_effective ≈ 0.444 m², A_real ≈ 0.807 m²

    [Fact]
    public void Calculate_AirflowConversion_CorrectM3S()
    {
        // 4000 m³/h = 1.1111... m³/s  → A_eff = 1.1111 / 2.5 ≈ 0.4444 m²
        var input = new WeatherHoodInput(VdotM3H: 4000, VelocityMs: 2.5, FreeAreaFactor: 0.55,
                                         Shape: WeatherHoodShape.Rectangular);
        var result = WeatherHoodModel.Calculate(input);

        Assert.True(result.IsValid);
        Assert.Equal(4000.0 / 3600.0 / 2.5, result.EffectiveAreaM2, precision: 6);
    }

    [Fact]
    public void Calculate_EffectiveArea_ReferenceSample()
    {
        var input = new WeatherHoodInput(4000, 2.5, 0.55, WeatherHoodShape.Rectangular);
        var result = WeatherHoodModel.Calculate(input);

        Assert.True(result.IsValid);
        Assert.Equal(0.444, result.EffectiveAreaM2, precision: 3);
    }

    [Fact]
    public void Calculate_RealArea_ReferenceSample()
    {
        var input = new WeatherHoodInput(4000, 2.5, 0.55, WeatherHoodShape.Rectangular);
        var result = WeatherHoodModel.Calculate(input);

        Assert.True(result.IsValid);
        // 4000/3600 / 2.5 / 0.55 = 0.80808 m²
        Assert.Equal(0.808, result.RealAreaM2, precision: 3);
    }

    // ── Rectangular geometry ──────────────────────────────────────────────

    [Fact]
    public void Calculate_Rectangular_DimensionsArePositive()
    {
        var input = new WeatherHoodInput(4000, 2.5, 0.55, WeatherHoodShape.Rectangular);
        var result = WeatherHoodModel.Calculate(input);

        Assert.True(result.IsValid);
        Assert.True(result.WidthM > 0, "Width must be positive for rectangular grille");
        Assert.True(result.HeightM > 0, "Height must be positive for rectangular grille");
        Assert.Equal(0.0, result.DiameterM);
    }

    [Fact]
    public void Calculate_Rectangular_AreaConsistency()
    {
        var input = new WeatherHoodInput(4000, 2.5, 0.55, WeatherHoodShape.Rectangular);
        var result = WeatherHoodModel.Calculate(input);

        Assert.True(result.IsValid);
        var computedArea = result.WidthM * result.HeightM;
        Assert.Equal(result.RealAreaM2, computedArea, precision: 6);
    }

    [Fact]
    public void Calculate_Rectangular_PreferredWidthIsRespected()
    {
        var input = new WeatherHoodInput(4000, 2.5, 0.55, WeatherHoodShape.Rectangular, PreferredWidthM: 1.2);
        var result = WeatherHoodModel.Calculate(input);

        Assert.True(result.IsValid);
        Assert.Equal(1.2, result.WidthM, precision: 6);
        Assert.Equal(result.RealAreaM2 / 1.2, result.HeightM, precision: 6);
    }

    // ── Round geometry ────────────────────────────────────────────────────

    [Fact]
    public void Calculate_Round_DiameterIsPositive()
    {
        var input = new WeatherHoodInput(4000, 2.5, 0.55, WeatherHoodShape.Round);
        var result = WeatherHoodModel.Calculate(input);

        Assert.True(result.IsValid);
        Assert.True(result.DiameterM > 0, "Diameter must be positive for round grille");
        Assert.Equal(0.0, result.WidthM);
        Assert.Equal(0.0, result.HeightM);
    }

    [Fact]
    public void Calculate_Round_AreaConsistency()
    {
        var input = new WeatherHoodInput(4000, 2.5, 0.55, WeatherHoodShape.Round);
        var result = WeatherHoodModel.Calculate(input);

        Assert.True(result.IsValid);
        var computedArea = Math.PI * result.DiameterM * result.DiameterM / 4.0;
        Assert.Equal(result.RealAreaM2, computedArea, precision: 6);
    }

    // ── Validation: invalid inputs ────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Calculate_ZeroOrNegativeAirflow_IsInvalid(double vdot)
    {
        var input = new WeatherHoodInput(vdot, 2.5, 0.55, WeatherHoodShape.Rectangular);
        var result = WeatherHoodModel.Calculate(input);

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Calculate_ZeroOrNegativeVelocity_IsInvalid(double velocity)
    {
        var input = new WeatherHoodInput(4000, velocity, 0.55, WeatherHoodShape.Rectangular);
        var result = WeatherHoodModel.Calculate(input);

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.1)]
    [InlineData(1.01)]
    public void Calculate_InvalidFreeAreaFactor_IsInvalid(double phi)
    {
        var input = new WeatherHoodInput(4000, 2.5, phi, WeatherHoodShape.Rectangular);
        var result = WeatherHoodModel.Calculate(input);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Calculate_FreeAreaFactorOfOne_IsValid()
    {
        // φ = 1.0 means 100 % free area — valid edge case
        var input = new WeatherHoodInput(4000, 2.5, 1.0, WeatherHoodShape.Rectangular);
        var result = WeatherHoodModel.Calculate(input);

        Assert.True(result.IsValid);
        Assert.Equal(result.EffectiveAreaM2, result.RealAreaM2, precision: 6);
    }

    // ── No WPF dependency ─────────────────────────────────────────────────

    [Fact]
    public void WeatherHoodModel_HasNoWpfDependency()
    {
        // The assembly that contains WeatherHoodModel must not reference any WPF assembly.
        var coreAsm = typeof(WeatherHoodModel).Assembly;
        var wpfNames = new[] { "PresentationCore", "PresentationFramework", "WindowsBase" };
        foreach (var refAsm in coreAsm.GetReferencedAssemblies())
        {
            Assert.DoesNotContain(refAsm.Name ?? "", wpfNames,
                StringComparer.OrdinalIgnoreCase);
        }
    }
}
