using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Lueftungstool.Core.Loads;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Ein Luftzustand je Anlage: die Dichte aus Anlagenhöhe und 20 °C gilt für Raumbuch,
/// Apparate-Leistungen, Energie, Abgleich, Druckverlust und Bericht. Der Massenstrom
/// bleibt entlang der Anlage erhalten.
/// </summary>
public class PlantAirTests
{
    private static double Rho(double altitudeM) => new PlantAir(altitudeM).DensityKgM3;

    // ── Bezugszustand ────────────────────────────────────────────────────

    [Fact]
    public void Density_AtSeaLevel20C_IsTheIdealGasValue()
    {
        // 101 325 Pa / (287.058 J/(kg·K) · 293.15 K) = 1.2041 kg/m³
        Assert.Equal(1.2041, PlantAir.SeaLevel.DensityKgM3, 3);
        Assert.Equal(101325.0, PlantAir.SeaLevel.PressurePa, 0);
    }

    [Fact]
    public void Density_FallsWithAltitude()
    {
        Assert.InRange(Rho(400) / Rho(0), 0.94, 0.96);       // Mittelland: rund 5 % weniger
        Assert.InRange(Rho(1500) / Rho(0), 0.82, 0.85);      // Berggebiet: rund 17 % weniger
    }

    [Fact]
    public void SensibleFactor_IsTheRuleOfThumbScaledByDensity()
    {
        var air = new PlantAir(1500);

        Assert.Equal(0.34 * air.DensityKgM3 / 1.2, air.SensibleFactorWhPerM3K, 9);
        Assert.Equal(0.3412, PlantAir.SeaLevel.SensibleFactorWhPerM3K, 3);
    }

    [Fact]
    public void MassFlow_IsVolumeFlowTimesDensity()
    {
        var air = new PlantAir(800);

        Assert.Equal(air.DensityKgM3, air.MassFlowKgS(3600), 9);
    }

    [Fact]
    public void PressureLossDensity_IsTheSameFunction()
    {
        Assert.Equal(new PlantAir(650, 12).DensityKgM3, DuctPressureLoss.AirDensityKgPerM3(650, 12), 12);
    }

    // ── Massenstrom der Anlage ───────────────────────────────────────────

    [Fact]
    public void PlantMassFlow_DoesNotDependOnTheInletTemperature()
    {
        var air = new PlantAir(400);
        var cold = Lueftungstool.Core.Psychrometrics.Psychrometrics.StateFromTRh(-8, 80, 400);
        var warm = Lueftungstool.Core.Psychrometrics.Psychrometrics.StateFromTRh(32, 40, 400);
        var supply = Lueftungstool.Core.Psychrometrics.Psychrometrics.StateFrom_Tx(20, cold.X_gPerKg, 400);

        var mDot = AirFlowCalc.DryAirMassFlow_kgs(3000, air);
        Assert.Equal(3000 / 3600.0 * air.DensityKgM3, mDot, 9);

        // Dieselbe Enthalpiedifferenz gibt dieselbe Leistung, egal wie kalt die Luft eintritt.
        var q = AirFlowCalc.ThermalPower_kW(cold, supply, 3000, air);
        Assert.Equal(mDot * (supply.H_kJPerKg - cold.H_kJPerKg), q, 9);

        // Die frühere Rechnung nahm die Dichte am Eintritt: bei −8 °C gut 10 % mehr Massenstrom.
        var perInlet = AirFlowCalc.DryAirMassFlow_kgs(3000, cold, 400);
        Assert.InRange(perInlet / mDot, 1.09, 1.12);
        Assert.True(AirFlowCalc.DryAirMassFlow_kgs(3000, warm, 400) < mDot);
    }

    [Fact]
    public void PlantMassFlow_WithoutVolumeFlow_IsNaN()
    {
        Assert.True(double.IsNaN(AirFlowCalc.DryAirMassFlow_kgs(0, PlantAir.SeaLevel)));
    }

    // ── Raumbuch ─────────────────────────────────────────────────────────

    private static RoomRowViewModel LoadRoom() => new()
    {
        Area_m2 = 100,
        PhiInt_Wm2 = 20,            // 2000 W
        DeltaT_SupIda_K = 6,
        GInt_ghm2 = 10,             // 1000 g/h
        DeltaX_gkg = 2,
    };

    [Fact]
    public void Room_ThermalAirFlow_UsesThePlantDensity()
    {
        var room = LoadRoom();

        // Meereshöhe: Φ / (0.34 · ρ/1.2 · ΔT)
        Assert.Equal(2000 / (0.34 * Rho(0) / 1.2 * 6), room.Qv_e_C_m3h, 6);
        Assert.InRange(room.Qv_e_C_m3h, 975, 981);           // Faustformel mit 0.34: 980 m³/h

        room.AirDensity_kgm3 = Rho(1500);

        Assert.Equal(2000 / (0.34 * Rho(1500) / 1.2 * 6), room.Qv_e_C_m3h, 6);
        Assert.InRange(room.Qv_e_C_m3h, 1150, 1200);         // dünnere Luft braucht mehr Volumen
    }

    [Fact]
    public void Room_MoistureAirFlow_UsesThePlantDensity()
    {
        var room = LoadRoom();

        Assert.Equal(1000 / (Rho(0) * 2), room.Qv_e_X_m3h, 6);

        room.AirDensity_kgm3 = Rho(1500);

        Assert.Equal(1000 / (Rho(1500) * 2), room.Qv_e_X_m3h, 6);
    }

    [Fact]
    public void RoomBook_AltitudeReachesAllRooms_AlsoNewOnes()
    {
        var rooms = new RoomsViewModel();
        var first = LoadRoom();
        rooms.Rooms.Add(first);
        var atSeaLevel = first.Qv_e_C_m3h;

        rooms.Anlagenhoehe_m = 1500;

        Assert.Equal(Rho(1500), first.AirDensity_kgm3, 9);
        Assert.True(first.Qv_e_C_m3h > atSeaLevel * 1.15);
        Assert.Contains("1500 m ü. M.", rooms.AirDensityText);

        var later = LoadRoom();
        rooms.Rooms.Add(later);

        Assert.Equal(first.Qv_e_C_m3h, later.Qv_e_C_m3h, 6);
    }

    [Fact]
    public void RoomState_SameLoad_WarmsThinAirMore()
    {
        var supply = Lueftungstool.Core.Psychrometrics.Psychrometrics.StateFromTRh(18, 50, 0);

        var low = RoomStateCalculator.DeriveRoomState(supply, 1000, 2000, 0, height_m: 0);
        var high = RoomStateCalculator.DeriveRoomState(supply, 1000, 2000, 0, height_m: 1500);

        var ratio = (high.T_C - supply.T_C) / (low.T_C - supply.T_C);
        Assert.Equal(Rho(0) / Rho(1500), ratio, 6);
    }

    // ── Schema, Bericht, Energie, Abgleich ───────────────────────────────

    private static (SchemaViewModel vm, DeviceViewModel heater) HeaterPlant(double altitudeM)
    {
        var vm = new SchemaViewModel();
        vm.Anlagenhoehe_m = altitudeM;
        vm.Volumenstrom_m3h = 3600;
        vm.WrgEnabled = false;
        vm.UseWinter = true;
        vm.StartAussenluft = Lueftungstool.Core.Psychrometrics.Psychrometrics.StateFromTRh(-8, 80, altitudeM);
        vm.StartAbluft = Lueftungstool.Core.Psychrometrics.Psychrometrics.StateFromTRh(22, 40, altitudeM);

        var heater = new DeviceViewModel(1, Medium.Zuluft, "Erhitzer", 900, 0)
        {
            Typ = ApparatTyp.Lufterhitzer,
            ActiveSummer = true,
            ActiveWinter = true,
        };
        heater.Params["t_out"] = "20";
        vm.Devices.Add(heater);
        vm.Recalculate();
        return (vm, heater);
    }

    private static double PowerInText(string text)
    {
        var m = Regex.Match(text, @"Q=([\d.,]+) kW");
        Assert.True(m.Success, $"keine Leistung in «{text}»");
        return double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1500)]
    public void Schema_HeaterPower_UsesThePlantMassFlow(double altitudeM)
    {
        var (vm, heater) = HeaterPlant(altitudeM);

        var dh = heater.OutletState!.Value.H_kJPerKg - heater.InletState!.Value.H_kJPerKg;
        var expected = 3600 / 3600.0 * Rho(altitudeM) * dh;

        Assert.True(dh > 25);                                       // −8 °C → 20 °C
        Assert.Equal(expected, PowerInText(heater.StatusText), 1);
        Assert.Equal(Rho(altitudeM), vm.Luftzustand.DensityKgM3, 9);
    }

    [Fact]
    public void Report_ShowsTheSameHeaterPowerAsTheSchema()
    {
        var (vm, heater) = HeaterPlant(1500);

        var snap = ReportContextFactory.BuildApparatedatenSnapshot(vm, useWinter: true);
        var value = snap.Medien.SelectMany(m => m.Apparate).Single()
            .CalculatedValues.Single(v => v.FieldId == "air_power_kW");

        var inReport = double.Parse(value.FormattedValue.Replace(',', '.'), CultureInfo.InvariantCulture);
        Assert.Equal(PowerInText(heater.StatusText), inReport, 1);
    }

    [Fact]
    public void Energy_HeatRecovery_ScalesWithThePlantDensity()
    {
        var vm = new SchemaViewModel();
        vm.Volumenstrom_m3h = 3000;
        vm.WrgEnabled = true;
        vm.WrgEpsT_text = "75";

        vm.Anlagenhoehe_m = 0;
        vm.EnergyReport.Recalc();
        var atSeaLevel = vm.EnergyReport.HeatingEnergySaved;

        vm.Anlagenhoehe_m = 1500;
        vm.EnergyReport.Recalc();

        Assert.True(atSeaLevel > 0);
        Assert.Equal(Rho(1500) / Rho(0), vm.EnergyReport.HeatingEnergySaved / atSeaLevel, 6);
    }

    [Fact]
    public void Balancing_UsesTheDensityOfThePressureLossCalculation()
    {
        var altitude = 0.0;
        var duct = new DuctLossViewModel { GetAltitudeM = () => altitude };

        var main = duct.SupplySegments[0];
        main.VdotM3h = 2000; main.WidthM = 0.4; main.HeightM = 0.3; main.LengthM = 40; main.ZetaSum = 4;
        duct.AddSupplyCommand.Execute(null);
        var branch = duct.SupplySegments[1];
        branch.VdotM3h = 800; branch.WidthM = 0.3; branch.HeightM = 0.2; branch.LengthM = 5;

        var balancing = duct.HydraulicBalancing;
        balancing.SupplyStraenge.Add(new HydraulicStrangViewModel { Name = "Haupt", SegmentNrsText = "1" });
        balancing.SupplyStraenge.Add(new HydraulicStrangViewModel { Name = "Abzweig", SegmentNrsText = "2" });
        duct.RecalcAll();

        var throttled = balancing.SupplyStraenge[1];
        Assert.True(throttled.NeedsThrottling);
        Assert.Equal(
            ThrottleCalc.RequiredKv(throttled.DpBalancePa, 800, duct.AirDensityKgM3),
            throttled.RequiredKv, 9);

        altitude = 1500;
        duct.RecalcAll();

        Assert.Equal(Rho(1500), duct.AirDensityKgM3, 9);
        Assert.Equal(
            ThrottleCalc.RequiredKv(throttled.DpBalancePa, 800, Rho(1500)),
            throttled.RequiredKv, 9);
    }
}
