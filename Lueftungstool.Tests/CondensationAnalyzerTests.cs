using Lueftungstool.Core.Psychrometrics;

namespace Lueftungstool.Tests;

/// <summary>
/// Unit tests for <see cref="CondensationAnalyzer"/>.
/// Covers the three risk levels, result fields, and physical plausibility.
/// </summary>
public class CondensationAnalyzerTests
{
    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>Creates an AirState at sea-level pressure.</summary>
    private static AirState MakeState(double t, double rh)
        => Psychrometrics.StateFrom_TRh(t, rh, 0.0);

    // ── Case A: No risk ───────────────────────────────────────────────────────

    [Fact]
    public void Analyze_SurfaceWellAboveDewPoint_ReturnsNone()
    {
        // Air: 24 °C / 40 % RH  → dew point ≈ 10.5 °C
        // Surface: 18 °C  (well above dew point)
        var input = new CondensationCheckInput(MakeState(24.0, 40.0), SurfaceTemperature_C: 18.0);

        var result = CondensationAnalyzer.Analyze(input);

        Assert.Equal(CondensationRiskLevel.None, result.RiskLevel);
        Assert.Null(result.Note);
    }

    [Fact]
    public void Analyze_SurfaceAboveDewPoint_MarginIsPositive()
    {
        var input = new CondensationCheckInput(MakeState(24.0, 40.0), SurfaceTemperature_C: 18.0);

        var result = CondensationAnalyzer.Analyze(input);

        Assert.True(result.Margin_C > 0.0, "Margin should be positive when no risk");
    }

    // ── Case B: Condensation expected ────────────────────────────────────────

    [Fact]
    public void Analyze_SurfaceBelowDewPoint_ReturnsExpected()
    {
        // Air: 24 °C / 60 % RH  → dew point ≈ 15.8 °C
        // Surface: 13.0 °C  (more than the 1 K tolerance below the dew point)
        var input = new CondensationCheckInput(MakeState(24.0, 60.0), SurfaceTemperature_C: 13.0);

        var result = CondensationAnalyzer.Analyze(input);

        Assert.Equal(CondensationRiskLevel.Expected, result.RiskLevel);
        Assert.NotNull(result.Note);
    }

    [Fact]
    public void Analyze_SurfaceBelowDewPoint_MarginIsNegative()
    {
        var input = new CondensationCheckInput(MakeState(24.0, 60.0), SurfaceTemperature_C: 15.0);

        var result = CondensationAnalyzer.Analyze(input);

        Assert.True(result.Margin_C < 0.0, "Margin should be negative when condensation is expected");
    }

    // ── Case C: Borderline (Possible) ────────────────────────────────────────

    [Fact]
    public void Analyze_SurfaceWithinTolerance_ReturnsPossible()
    {
        // Air: 24 °C / 60 % RH  → dew point ≈ 15.8 °C
        // Surface: 15.8 °C  (at dew point, within default tolerance of 1 K)
        var state = MakeState(24.0, 60.0);
        var dewPoint = Psychrometrics.DewPoint_C(state.T_C, state.Rh_Percent);

        // Place surface exactly at the dew point → margin = 0 → within tolerance
        var input = new CondensationCheckInput(state, SurfaceTemperature_C: dewPoint);

        var result = CondensationAnalyzer.Analyze(input);

        Assert.Equal(CondensationRiskLevel.Possible, result.RiskLevel);
    }

    [Fact]
    public void Analyze_SurfaceJustInsideUpperTolerance_ReturnsPossible()
    {
        var state = MakeState(24.0, 60.0);
        var dewPoint = Psychrometrics.DewPoint_C(state.T_C, state.Rh_Percent);

        // Surface is 0.5 K above dew point → within default 1 K tolerance
        var input = new CondensationCheckInput(state, SurfaceTemperature_C: dewPoint + 0.5);

        var result = CondensationAnalyzer.Analyze(input);

        Assert.Equal(CondensationRiskLevel.Possible, result.RiskLevel);
    }

    [Fact]
    public void Analyze_SurfaceJustOutsideTolerance_ReturnsNone()
    {
        var state = MakeState(24.0, 60.0);
        var dewPoint = Psychrometrics.DewPoint_C(state.T_C, state.Rh_Percent);

        // Surface is 1.5 K above dew point → outside default 1 K tolerance
        var input = new CondensationCheckInput(state, SurfaceTemperature_C: dewPoint + 1.5);

        var result = CondensationAnalyzer.Analyze(input);

        Assert.Equal(CondensationRiskLevel.None, result.RiskLevel);
    }

    // ── Result fields ─────────────────────────────────────────────────────────

    [Fact]
    public void Analyze_ResultIncludesDewPointAndSurfaceTemp()
    {
        var state = MakeState(24.0, 60.0);
        var input = new CondensationCheckInput(state, SurfaceTemperature_C: 15.0, Context: "Luftkühler");

        var result = CondensationAnalyzer.Analyze(input);

        Assert.True(result.DewPoint_C > 0.0, "Dew point should be calculated");
        Assert.Equal(15.0, result.SurfaceTemperature_C, precision: 5);
        Assert.Equal(result.SurfaceTemperature_C - result.DewPoint_C, result.Margin_C, precision: 5);
    }

    [Fact]
    public void Analyze_ContextAppearsInNote_WhenExpected()
    {
        var input = new CondensationCheckInput(MakeState(24.0, 60.0), SurfaceTemperature_C: 13.0, Context: "Luftkühler");

        var result = CondensationAnalyzer.Analyze(input);

        Assert.Equal(CondensationRiskLevel.Expected, result.RiskLevel);
        Assert.Contains("Luftkühler", result.Note);
    }

    // ── Custom tolerance ──────────────────────────────────────────────────────

    [Fact]
    public void Analyze_CustomTolerance_UsedForClassification()
    {
        var state = MakeState(24.0, 60.0);
        var dewPoint = Psychrometrics.DewPoint_C(state.T_C, state.Rh_Percent);

        // Surface 1.5 K above dew point → None with default 1 K, Possible with 2 K tolerance
        var input = new CondensationCheckInput(state, SurfaceTemperature_C: dewPoint + 1.5);

        var resultDefault = CondensationAnalyzer.Analyze(input, tolerance_K: 1.0);
        var resultWide    = CondensationAnalyzer.Analyze(input, tolerance_K: 2.0);

        Assert.Equal(CondensationRiskLevel.None,     resultDefault.RiskLevel);
        Assert.Equal(CondensationRiskLevel.Possible, resultWide.RiskLevel);
    }

    // ── Null guard ────────────────────────────────────────────────────────────

    [Fact]
    public void Analyze_NullInput_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => CondensationAnalyzer.Analyze(null!));
    }

    // ── Physical plausibility: no WPF dependency ──────────────────────────────

    [Fact]
    public void CondensationAnalyzer_HasNoDependencyOnWpf()
    {
        // Verify that the analyzer type lives in Core (not WPF)
        var analyzerAssembly = typeof(CondensationAnalyzer).Assembly.GetName().Name;
        Assert.Equal("Lueftungstool.Core", analyzerAssembly);
    }
}
