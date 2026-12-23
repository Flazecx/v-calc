using Lueftungstool.Core.Psychrometrics;

namespace Lueftungstool.Tests;

/// <summary>
/// Unit tests for <see cref="WrgAnalyzer"/>.
/// Covers scenario analysis, baseline comparison, and engineering metrics.
/// </summary>
public class WrgAnalyzerTests
{
    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>Creates an AirState from temperature and RH at sea level.</summary>
    private static AirState MakeState(double t, double rh)
        => Psychrometrics.StateFrom_TRh(t, rh, 0.0);

    /// <summary>Creates a typical heating season scenario (outdoor: 0°C, exhaust: 22°C).</summary>
    private static WrgScenarioInput MakeHeatingScenario(
        string name,
        double epsT,
        double epsX = 0.0)
    {
        return new WrgScenarioInput(
            ScenarioName: name,
            OutdoorAir: MakeState(0.0, 50.0),    // Cold outdoor air
            ExhaustAir: MakeState(22.0, 40.0),   // Warm exhaust air
            SensibleEfficiency_Percent: epsT,
            LatentEfficiency_Percent: epsX,
            Height_m: 0.0
        );
    }

    // ── Single Scenario Analysis ─────────────────────────────────────────────

    [Fact]
    public void AnalyzeScenario_NullInput_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            WrgAnalyzer.AnalyzeScenario(null!));
    }

    [Fact]
    public void AnalyzeScenario_NoWrgBaseline_NoTemperatureLift()
    {
        // Arrange: 0% efficiency = no heat recovery
        var input = MakeHeatingScenario("Baseline", epsT: 0.0);

        // Act
        var result = WrgAnalyzer.AnalyzeScenario(input);

        // Assert
        Assert.Equal("Baseline", result.ScenarioName);
        Assert.Equal(0.0, result.TemperatureLift_K, precision: 3);
        Assert.Equal(input.OutdoorAir.T_C, result.SupplyAir.T_C, precision: 3);
    }

    [Fact]
    public void AnalyzeScenario_SensibleWrg70Percent_PositiveTemperatureLift()
    {
        // Arrange: Outdoor 0°C, Exhaust 22°C, eps=70% → ~15.4°C lift
        var input = MakeHeatingScenario("Sensibel 70%", epsT: 70.0);

        // Act
        var result = WrgAnalyzer.AnalyzeScenario(input);

        // Assert
        Assert.Equal("Sensibel 70%", result.ScenarioName);
        Assert.True(result.TemperatureLift_K > 10.0,
            "70% efficiency should give significant temperature lift");
        Assert.True(result.SupplyAir.T_C > input.OutdoorAir.T_C,
            "Supply air should be warmer than outdoor air");
    }

    [Fact]
    public void AnalyzeScenario_SensibleWrg80Percent_HigherLiftThan70Percent()
    {
        // Arrange: Same conditions, but 80% vs 70% efficiency
        var input70 = MakeHeatingScenario("Sensibel 70%", epsT: 70.0);
        var input80 = MakeHeatingScenario("Sensibel 80%", epsT: 80.0);

        // Act
        var result70 = WrgAnalyzer.AnalyzeScenario(input70);
        var result80 = WrgAnalyzer.AnalyzeScenario(input80);

        // Assert
        Assert.True(result80.TemperatureLift_K > result70.TemperatureLift_K,
            "Higher efficiency should give higher temperature lift");
        Assert.True(result80.SupplyAir.T_C > result70.SupplyAir.T_C,
            "80% efficiency should result in warmer supply air than 70%");
    }

    [Fact]
    public void AnalyzeScenario_EnthalpyWrg_HasMoistureTransfer()
    {
        // Arrange: Enthalpy WRG with latent efficiency
        var input = new WrgScenarioInput(
            ScenarioName: "Enthalpie 80%/60%",
            OutdoorAir: MakeState(0.0, 30.0),   // Cold, dry
            ExhaustAir: MakeState(22.0, 50.0),  // Warm, humid
            SensibleEfficiency_Percent: 80.0,
            LatentEfficiency_Percent: 60.0,
            Height_m: 0.0
        );

        // Act
        var result = WrgAnalyzer.AnalyzeScenario(input);

        // Assert
        Assert.True(result.MoistureGain_gPerKg > 0.0,
            "Enthalpy WRG should transfer moisture from exhaust to supply");
        Assert.True(result.SupplyAir.X_gPerKg > input.OutdoorAir.X_gPerKg,
            "Supply air should be more humid than outdoor air");
    }

    [Fact]
    public void AnalyzeScenario_HeatingCase_PositiveHeatingReduction()
    {
        // Arrange: Cold outdoor air (heating season)
        var input = MakeHeatingScenario("Sensibel 75%", epsT: 75.0);

        // Act
        var result = WrgAnalyzer.AnalyzeScenario(input, targetRoomTemperature_C: 20.0);

        // Assert
        Assert.True(result.HeatingReduction_Indicator > 0.0,
            "In heating season, WRG should reduce heating demand");
    }

    [Fact]
    public void AnalyzeScenario_ResultIncludesEnthalpyGain()
    {
        // Arrange
        var input = MakeHeatingScenario("Test", epsT: 70.0);

        // Act
        var result = WrgAnalyzer.AnalyzeScenario(input);

        // Assert
        Assert.True(result.EnthalpyGain_kJPerKg > 0.0,
            "Enthalpy gain should be positive in heating case");
    }

    // ── Comparison ────────────────────────────────────────────────────────────

    [Fact]
    public void CompareScenarios_NullRequest_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            WrgAnalyzer.CompareScenarios(null!));
    }

    [Fact]
    public void CompareScenarios_EmptyScenarios_ThrowsArgumentException()
    {
        // Arrange
        var request = new WrgComparisonRequest(
            Scenarios: Array.Empty<WrgScenarioInput>()
        );

        // Act & Assert
        Assert.Throws<ArgumentException>(() =>
            WrgAnalyzer.CompareScenarios(request));
    }

    [Fact]
    public void CompareScenarios_SingleScenario_ReturnsBaselineAndScenario()
    {
        // Arrange
        var scenario = MakeHeatingScenario("Sensibel 70%", epsT: 70.0);
        var request = new WrgComparisonRequest(
            Scenarios: new[] { scenario }
        );

        // Act
        var result = WrgAnalyzer.CompareScenarios(request);

        // Assert
        Assert.NotNull(result.Baseline);
        Assert.Equal("Ohne WRG", result.Baseline.ScenarioName);
        Assert.Single(result.ScenarioResults);
        Assert.Equal("Sensibel 70%", result.ScenarioResults[0].ScenarioName);
    }

    [Fact]
    public void CompareScenarios_Baseline_HasZeroTemperatureLift()
    {
        // Arrange
        var scenario = MakeHeatingScenario("Test", epsT: 70.0);
        var request = new WrgComparisonRequest(Scenarios: new[] { scenario });

        // Act
        var result = WrgAnalyzer.CompareScenarios(request);

        // Assert
        Assert.Equal(0.0, result.Baseline.TemperatureLift_K, precision: 3);
    }

    [Fact]
    public void CompareScenarios_MultipleScenarios_AllAnalyzed()
    {
        // Arrange
        var scenarios = new[]
        {
            MakeHeatingScenario("Sensibel 70%", epsT: 70.0),
            MakeHeatingScenario("Sensibel 80%", epsT: 80.0),
            MakeHeatingScenario("Enthalpie 75%/50%", epsT: 75.0, epsX: 50.0)
        };
        var request = new WrgComparisonRequest(Scenarios: scenarios);

        // Act
        var result = WrgAnalyzer.CompareScenarios(request);

        // Assert
        Assert.Equal(3, result.ScenarioResults.Count);
        Assert.All(result.ScenarioResults, r =>
            Assert.True(r.TemperatureLift_K > 0.0,
                "All scenarios should have positive temperature lift"));
    }

    [Fact]
    public void CompareScenarios_OrderedByEfficiency_ShowsProgression()
    {
        // Arrange
        var scenarios = new[]
        {
            MakeHeatingScenario("Low", epsT: 50.0),
            MakeHeatingScenario("Medium", epsT: 70.0),
            MakeHeatingScenario("High", epsT: 90.0)
        };
        var request = new WrgComparisonRequest(Scenarios: scenarios);

        // Act
        var result = WrgAnalyzer.CompareScenarios(request);

        // Assert: Temperature lift should increase with efficiency
        Assert.True(result.ScenarioResults[0].TemperatureLift_K <
                    result.ScenarioResults[1].TemperatureLift_K);
        Assert.True(result.ScenarioResults[1].TemperatureLift_K <
                    result.ScenarioResults[2].TemperatureLift_K);
    }

    [Fact]
    public void CompareScenarios_IncludesSummary()
    {
        // Arrange
        var scenario = MakeHeatingScenario("Test", epsT: 70.0);
        var request = new WrgComparisonRequest(Scenarios: new[] { scenario });

        // Act
        var result = WrgAnalyzer.CompareScenarios(request);

        // Assert
        Assert.NotNull(result.Summary);
        Assert.NotEmpty(result.Summary);
    }

    [Fact]
    public void CompareScenarios_HeatingSeason_SummaryMentionsHeating()
    {
        // Arrange: Cold outdoor air = heating case
        var scenario = MakeHeatingScenario("Test", epsT: 70.0);
        var request = new WrgComparisonRequest(Scenarios: new[] { scenario });

        // Act
        var result = WrgAnalyzer.CompareScenarios(request);

        // Assert
        Assert.Contains("Heizfall", result.Summary);
    }

    // ── Physical Plausibility ─────────────────────────────────────────────────

    [Fact]
    public void AnalyzeScenario_SensibleWrg_MoistureConstant()
    {
        // Arrange: Sensible WRG (plate/KVS) should not transfer moisture
        var input = new WrgScenarioInput(
            ScenarioName: "Sensibel",
            OutdoorAir: MakeState(0.0, 30.0),
            ExhaustAir: MakeState(22.0, 60.0),
            SensibleEfficiency_Percent: 75.0,
            LatentEfficiency_Percent: 0.0,  // No latent transfer
            Height_m: 0.0
        );

        // Act
        var result = WrgAnalyzer.AnalyzeScenario(input);

        // Assert
        Assert.Equal(0.0, result.MoistureGain_gPerKg, precision: 3);
        Assert.Equal(input.OutdoorAir.X_gPerKg, result.SupplyAir.X_gPerKg, precision: 3);
    }

    [Fact]
    public void AnalyzeScenario_PhysicalLimits_SupplyBetweenOutdoorAndExhaust()
    {
        // Arrange
        var input = MakeHeatingScenario("Test", epsT: 75.0);

        // Act
        var result = WrgAnalyzer.AnalyzeScenario(input);

        // Assert: Supply temp should be between outdoor and exhaust
        Assert.True(result.SupplyAir.T_C >= input.OutdoorAir.T_C,
            "Supply cannot be colder than outdoor");
        Assert.True(result.SupplyAir.T_C <= input.ExhaustAir.T_C,
            "Supply cannot be warmer than exhaust");
    }

    // ── Core Dependency Check ─────────────────────────────────────────────────

    [Fact]
    public void WrgAnalyzer_HasNoDependencyOnWpf()
    {
        // Verify that the analyzer lives in Core (not WPF)
        var analyzerAssembly = typeof(WrgAnalyzer).Assembly.GetName().Name;
        Assert.Equal("Lueftungstool.Core", analyzerAssembly);
    }
}
