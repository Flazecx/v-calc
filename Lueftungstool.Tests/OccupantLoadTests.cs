using Lueftungstool.Core.Loads;
using Lueftungstool.Core.Psychrometrics;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>
/// Raumzustand aus Zuluft und Lasten im Raum.
/// </summary>
public class OccupantLoadTests
{
    // ========================================================================
    // SECTION: Room State Derivation Tests
    // ========================================================================

    [Fact]
    public void DeriveRoomState_WithOccupantLoads_IncreasesTemperatureAndHumidity()
    {
        // Arrange
        // Supply air: 20°C, 50% RH
        var supplyState = Psychrometrics.StateFrom_TRh(20.0, 50.0, 0.0);
        var airflow_m3h = 1000.0; // 1000 m³/h
        var sensibleLoad_W = 375.0; // 5 persons × 75 W
        var latentLoad_W = 275.0;   // 5 persons × 55 W

        // Act
        var roomState = RoomAirStateCalculator.DeriveRoomState(
            supplyState,
            airflow_m3h,
            sensibleLoad_W,
            latentLoad_W,
            height_m: 0.0);

        // Assert
        // Room temperature should be higher than supply temperature
        Assert.True(roomState.T_C > supplyState.T_C,
            $"Room temp ({roomState.T_C:F2}°C) should be higher than supply ({supplyState.T_C:F2}°C)");

        // Room absolute humidity should be higher than supply
        Assert.True(roomState.X_gPerKg > supplyState.X_gPerKg,
            $"Room humidity ({roomState.X_gPerKg:F2} g/kg) should be higher than supply ({supplyState.X_gPerKg:F2} g/kg)");

        // Room state should be physically valid
        Assert.InRange(roomState.Rh_Percent, 0.0, 100.0);
        Assert.True(roomState.X_gPerKg >= 0.0);
        Assert.True(double.IsFinite(roomState.T_C));
        Assert.True(double.IsFinite(roomState.H_kJPerKg));
    }

    [Fact]
    public void DeriveRoomStateFromMoisture_EntsprichtDerLatentenLeistung()
    {
        // 5 Personen mit je 70 W sensibel und 80 g/h Feuchteabgabe
        var supplyState = Psychrometrics.StateFrom_TRh(18.0, 45.0, 0.0);
        const double airflow_m3h = 500.0;
        const double sensibel_W = 5 * 70.0;
        const double feuchte_gh = 5 * 80.0;

        var roomState = RoomStateCalculator.DeriveRoomStateFromMoisture(
            supplyState, airflow_m3h, sensibel_W, feuchte_gh, height_m: 0.0);

        // Feuchtebilanz: Δx = Feuchteabgabe ÷ Luftmassenstrom
        var massenstrom_kgh = airflow_m3h * new PlantAir(0.0).DensityKgM3;
        Assert.Equal(feuchte_gh / massenstrom_kgh, roomState.X_gPerKg - supplyState.X_gPerKg, 3);

        // Dieselbe Rechnung über die latente Leistung (g/h · r ÷ 3600)
        var ueberLeistung = RoomStateCalculator.DeriveRoomState(
            supplyState, airflow_m3h, sensibel_W,
            feuchte_gh / 3600.0 * RoomStateCalculator.EvaporationEnthalpy_kJPerKg, height_m: 0.0);
        Assert.Equal(ueberLeistung.T_C, roomState.T_C, 9);
        Assert.Equal(ueberLeistung.X_gPerKg, roomState.X_gPerKg, 9);

        Assert.True(roomState.T_C > supplyState.T_C);
        Assert.InRange(roomState.Rh_Percent, 0.0, 100.0);
    }

    [Fact]
    public void DeriveRoomState_ZeroAirflow_ReturnsSupplyStateUnchanged()
    {
        // Arrange
        var supplyState = Psychrometrics.StateFrom_TRh(20.0, 50.0, 0.0);
        var airflow_m3h = 0.0;
        var sensibleLoad_W = 375.0;
        var latentLoad_W = 275.0;

        // Act
        var roomState = RoomAirStateCalculator.DeriveRoomState(
            supplyState,
            airflow_m3h,
            sensibleLoad_W,
            latentLoad_W,
            height_m: 0.0);

        // Assert
        Assert.Equal(supplyState.T_C, roomState.T_C);
        Assert.Equal(supplyState.X_gPerKg, roomState.X_gPerKg);
    }

    [Fact]
    public void DeriveRoomState_ZeroLoads_ReturnsSupplyStateUnchanged()
    {
        // Arrange
        var supplyState = Psychrometrics.StateFrom_TRh(20.0, 50.0, 0.0);
        var airflow_m3h = 1000.0;
        var sensibleLoad_W = 0.0;
        var latentLoad_W = 0.0;

        // Act
        var roomState = RoomAirStateCalculator.DeriveRoomState(
            supplyState,
            airflow_m3h,
            sensibleLoad_W,
            latentLoad_W,
            height_m: 0.0);

        // Assert
        // With zero loads, room state should be very close to supply state
        Assert.InRange(roomState.T_C, supplyState.T_C - 0.01, supplyState.T_C + 0.01);
        Assert.InRange(roomState.X_gPerKg, supplyState.X_gPerKg - 0.01, supplyState.X_gPerKg + 0.01);
    }

    [Fact]
    public void DeriveRoomState_HighLoads_MaintainsPhysicalValidity()
    {
        // Arrange
        // Extreme case: many people in small airflow
        var supplyState = Psychrometrics.StateFrom_TRh(18.0, 40.0, 0.0);
        var airflow_m3h = 300.0; // Small airflow
        var sensibleLoad_W = 2000.0; // 10 persons heavy activity
        var latentLoad_W = 1700.0;

        // Act
        var roomState = RoomAirStateCalculator.DeriveRoomState(
            supplyState,
            airflow_m3h,
            sensibleLoad_W,
            latentLoad_W,
            height_m: 0.0);

        // Assert
        // Even with extreme loads, state should remain physically valid
        Assert.InRange(roomState.Rh_Percent, 0.0, 100.0);
        Assert.True(roomState.X_gPerKg >= 0.0);
        Assert.True(double.IsFinite(roomState.T_C));
        Assert.True(double.IsFinite(roomState.H_kJPerKg));

        // Temperature rise should be significant
        Assert.True(roomState.T_C > supplyState.T_C + 1.0,
            "With high loads and low airflow, room temp should rise significantly");
    }

    [Fact]
    public void DeriveRoomState_ChecksEnergyBalance_Plausibility()
    {
        // Arrange
        var supplyState = Psychrometrics.StateFrom_TRh(20.0, 50.0, 0.0);
        var airflow_m3h = 1000.0;
        var sensibleLoad_W = 750.0; // 10 persons × 75 W
        var latentLoad_W = 550.0;   // 10 persons × 55 W

        // Act
        var roomState = RoomAirStateCalculator.DeriveRoomState(
            supplyState,
            airflow_m3h,
            sensibleLoad_W,
            latentLoad_W,
            height_m: 0.0);

        // Assert
        // Energy balance check: room enthalpy should be higher than supply
        Assert.True(roomState.H_kJPerKg > supplyState.H_kJPerKg,
            "Room enthalpy should be higher than supply due to heat addition");

        // Temperature rise check
        var deltaT = roomState.T_C - supplyState.T_C;
        Assert.True(deltaT > 0.5,
            $"With 750W sensible load and 1000 m³/h, temperature rise should be significant (got {deltaT:F2}K)");

        // Moisture increase check
        var deltaX = roomState.X_gPerKg - supplyState.X_gPerKg;
        Assert.True(deltaX > 0.1,
            $"With 550W latent load, moisture increase should be measurable (got {deltaX:F2} g/kg)");
    }
}
