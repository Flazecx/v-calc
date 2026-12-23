using Lueftungstool.Core.Psychrometrics;
using CoreApparatTyp = Lueftungstool.Core.Domain.ApparatTyp;

namespace Lueftungstool.Tests;

/// <summary>
/// Unit tests for DeviceEngine apparatus physics.
/// Tests individual device calculations for cooler, heater, fan, and humidifier.
/// </summary>
public class DeviceEngineTests
{
    // ── Helpers ──────────────────────────────────────────────────────────────

    // Builds a physically consistent state: with explicit x, Rh/H are derived from T/x
    // (via ClampState); otherwise x/H are derived from T/Rh.
    private static AirState MakeState(double t = 20.0, double rh = 50.0, double? x = null) =>
        x.HasValue
            ? Psychrometrics.ClampState(new AirState(t, rh, x.Value, 0.0, 0.0), Height)
            : Psychrometrics.StateFrom_TRh(t, rh, Height);

    private const double Height = 0.0; // Sea level for tests

    // ── Luftkuehler (Cooler) Tests ───────────────────────────────────────────

    [Fact]
    public void ApplyCooler_DryCooling_TemperatureDecreasesHumidityConstant()
    {
        // Inlet: 25°C, 50% RH (dew point ~14°C)
        // Surface: 18°C (above dew point)
        // Expected: dry cooling, x remains constant
        var inlet = MakeState(t: 25.0, rh: 50.0, x: 10.0);
        var tSurface = 18.0;
        var eps = 60.0; // 60% effectiveness

        var outlet = DeviceEngine.ApplyCooler(inlet, tSurface, eps, Height);

        // Temperature should decrease
        Assert.True(outlet.T_C < inlet.T_C, "Temperature should decrease during cooling");

        // Temperature should be between surface and inlet
        Assert.True(outlet.T_C >= tSurface, "Outlet temp should be >= surface temp");
        Assert.True(outlet.T_C <= inlet.T_C, "Outlet temp should be <= inlet temp");

        // Absolute humidity should remain constant (dry cooling)
        Assert.Equal(inlet.X_gPerKg, outlet.X_gPerKg, precision: 2);

        // Relative humidity should increase (same x, lower T)
        Assert.True(outlet.Rh_Percent > inlet.Rh_Percent, "RH should increase during dry cooling");
    }

    [Fact]
    public void ApplyCooler_WetCooling_DehumidificationOccurs()
    {
        // Inlet: 30°C, 70% RH (dew point ~24°C)
        // Surface: 10°C (well below dew point)
        // Expected: wet cooling with dehumidification
        var inlet = MakeState(t: 30.0, rh: 70.0, x: 18.5);
        var tSurface = 10.0;
        var eps = 70.0; // 70% effectiveness

        var outlet = DeviceEngine.ApplyCooler(inlet, tSurface, eps, Height);

        // Temperature should decrease significantly
        Assert.True(outlet.T_C < inlet.T_C, "Temperature should decrease");

        // Absolute humidity should decrease (dehumidification)
        Assert.True(outlet.X_gPerKg < inlet.X_gPerKg, "Dehumidification should occur");

        // Both T and x should be physically valid
        Assert.True(outlet.T_C >= tSurface, "Outlet temp >= surface temp");
        Assert.True(outlet.X_gPerKg > 0, "Humidity must be positive");
    }

    [Fact]
    public void ApplyCooler_SurfaceWarmerThanInlet_NoChange()
    {
        // Surface warmer than inlet - cooler cannot heat
        var inlet = MakeState(t: 20.0, rh: 50.0);
        var tSurface = 25.0;
        var eps = 50.0;

        var outlet = DeviceEngine.ApplyCooler(inlet, tSurface, eps, Height);

        // Should return inlet unchanged
        Assert.Equal(inlet.T_C, outlet.T_C);
        Assert.Equal(inlet.X_gPerKg, outlet.X_gPerKg);
    }

    [Fact]
    public void ApplyCooler_HighEffectiveness_StrongerCooling()
    {
        var inlet = MakeState(t: 28.0, rh: 60.0);
        var tSurface = 12.0;

        var outletLowEps = DeviceEngine.ApplyCooler(inlet, tSurface, 30.0, Height);
        var outletHighEps = DeviceEngine.ApplyCooler(inlet, tSurface, 80.0, Height);

        // Higher effectiveness = lower bypass factor = stronger cooling
        Assert.True(outletHighEps.T_C < outletLowEps.T_C,
            "Higher effectiveness should result in lower outlet temperature");
    }

    [Fact]
    public void ApplyCooler_WetCoil_OutletLiesOnLineToAdp()
    {
        // 26 °C / 50 % auf 400 m, Oberfläche 6 °C (weit unter dem Taupunkt von rund 14.8 °C).
        // ε = 56 %: die gemischte Austrittsluft (14.8 °C) liegt noch knapp über dem
        // Eintrittstaupunkt – entfeuchtet wird trotzdem, weil die Oberfläche kondensiert.
        const double h = 400.0;
        var inlet = Psychrometrics.StateFrom_TRh(26.0, 50.0, h);
        var xAdp = Psychrometrics.SaturationHumidity_gPerKg(6.0, h);

        var outlet = DeviceEngine.ApplyCooler(inlet, 6.0, 56.0, h);

        Assert.Equal(6.0 + 0.44 * (26.0 - 6.0), outlet.T_C, 6);
        Assert.Equal(xAdp + 0.44 * (inlet.X_gPerKg - xAdp), outlet.X_gPerKg, 6);
        Assert.True(outlet.X_gPerKg < inlet.X_gPerKg - 1.0, "Der Kühler muss entfeuchten.");
    }

    [Fact]
    public void ApplyCooler_WetCoil_IsContinuousInEffectiveness()
    {
        // Früher sprang x beim Überschreiten von T_aus = Taupunkt (hier zwischen 56 und 57 %)
        // von «keine Entfeuchtung» auf die volle Bypass-Gerade; die Kühlleistung sprang um 60 %.
        const double h = 400.0;
        var inlet = Psychrometrics.StateFrom_TRh(26.0, 50.0, h);
        var xAdp = Psychrometrics.SaturationHumidity_gPerKg(6.0, h);
        // 1 % Zuschlag: bei ε = 100 % rundet die Sättigungsbegrenzung x minimal ab.
        var maxStepX = (inlet.X_gPerKg - xAdp) / 100.0 * 1.01;

        var previous = inlet;
        for (var eps = 1; eps <= 100; eps++)
        {
            var outlet = DeviceEngine.ApplyCooler(inlet, 6.0, eps, h);

            var stepX = previous.X_gPerKg - outlet.X_gPerKg;
            Assert.True(stepX > 0, $"x muss mit ε fallen (ε={eps} %).");
            Assert.True(stepX <= maxStepX + 1e-9, $"Sprung in x bei ε={eps} %: {stepX:F3} g/kg.");

            var stepH = previous.H_kJPerKg - outlet.H_kJPerKg;
            Assert.InRange(stepH, 0.0, 0.5);

            previous = outlet;
        }

        // ε = 100 %: Austritt = gesättigte Luft bei Oberflächentemperatur
        // (Toleranz 0.001 g/kg: die Sättigungsbegrenzung rechnet mit 0.62198 statt 0.622.)
        Assert.Equal(6.0, previous.T_C, 6);
        Assert.InRange(previous.X_gPerKg, xAdp - 0.001, xAdp + 0.001);
        Assert.Equal(100.0, previous.Rh_Percent, 0);
    }

    [Fact]
    public void ApplyCooler_SurfaceBetweenDewPointAndInlet_StaysDryForAnyEffectiveness()
    {
        // Taupunkt der Eintrittsluft rund 14.8 °C, Oberfläche 17 °C: keine Kondensation möglich.
        const double h = 400.0;
        var inlet = Psychrometrics.StateFrom_TRh(26.0, 50.0, h);

        foreach (var eps in new[] { 10.0, 50.0, 90.0, 100.0 })
        {
            var outlet = DeviceEngine.ApplyCooler(inlet, 17.0, eps, h);
            Assert.Equal(inlet.X_gPerKg, outlet.X_gPerKg, 6);
            Assert.Equal(17.0 + (1.0 - eps / 100.0) * 9.0, outlet.T_C, 6);
        }
    }

    [Fact]
    public void ApplyCooler_LineThroughFogRegion_OutletIsLimitedToSaturation()
    {
        // Fast gesättigte Warmluft und kalte Oberfläche: die Gerade zum ADP schneidet das
        // Nebelgebiet. Der Austritt darf nicht übersättigt sein.
        var inlet = Psychrometrics.StateFrom_TRh(30.0, 97.0, Height);

        var outlet = DeviceEngine.ApplyCooler(inlet, 5.0, 50.0, Height);

        Assert.Equal(17.5, outlet.T_C, 6);
        Assert.True(outlet.X_gPerKg <= Psychrometrics.SaturationHumidity_gPerKg(17.5, Height) * 1.001);
        Assert.Equal(100.0, outlet.Rh_Percent, 0);
    }

    [Fact]
    public void CoolerDehumidifies_DependsOnSurfaceNotOnOutlet()
    {
        const double h = 400.0;
        var inlet = Psychrometrics.StateFrom_TRh(26.0, 50.0, h);

        Assert.True(DeviceEngine.CoolerDehumidifies(inlet, 6.0, h, out var xAdpWet));
        Assert.True(xAdpWet < inlet.X_gPerKg);

        Assert.False(DeviceEngine.CoolerDehumidifies(inlet, 17.0, h, out _));   // über dem Taupunkt
        Assert.False(DeviceEngine.CoolerDehumidifies(inlet, 30.0, h, out _));   // wärmer als Eintritt
    }

    // ── Lufterhitzer (Heater) Tests ──────────────────────────────────────────

    [Fact]
    public void ApplyHeater_TemperatureIncreasesHumidityConstant()
    {
        var inlet = MakeState(t: 15.0, rh: 70.0, x: 7.5);
        var tOut = 25.0;

        var outlet = DeviceEngine.ApplyHeater_ToTOut(inlet, tOut, Height);

        // Temperature should increase to target
        Assert.Equal(tOut, outlet.T_C, precision: 1);

        // Absolute humidity should remain constant
        Assert.Equal(inlet.X_gPerKg, outlet.X_gPerKg, precision: 2);

        // Relative humidity should decrease (same x, higher T)
        Assert.True(outlet.Rh_Percent < inlet.Rh_Percent,
            "RH should decrease during heating");
    }

    [Fact]
    public void ApplyHeater_TargetBelowInlet_NoChange()
    {
        // Heater cannot cool
        var inlet = MakeState(t: 25.0, rh: 50.0);
        var tOut = 20.0;

        var outlet = DeviceEngine.ApplyHeater_ToTOut(inlet, tOut, Height);

        // Should return inlet unchanged
        Assert.Equal(inlet.T_C, outlet.T_C);
        Assert.Equal(inlet.X_gPerKg, outlet.X_gPerKg);
    }

    [Fact]
    public void ApplyHeater_LargeTemperatureIncrease_ValidState()
    {
        var inlet = MakeState(t: 10.0, rh: 80.0, x: 6.0);
        var tOut = 40.0; // Large increase

        var outlet = DeviceEngine.ApplyHeater_ToTOut(inlet, tOut, Height);

        Assert.Equal(tOut, outlet.T_C, precision: 1);
        Assert.Equal(inlet.X_gPerKg, outlet.X_gPerKg, precision: 2);
        Assert.True(outlet.Rh_Percent < 100.0, "RH should be valid");
        Assert.True(outlet.Rh_Percent > 0.0, "RH should be positive");
    }

    // ── Ventilator (Fan) Tests ───────────────────────────────────────────────

    [Fact]
    public void ApplyFan_TemperatureIncreasesFromWork()
    {
        var inlet = MakeState(t: 20.0, rh: 50.0);
        var dp = 500.0; // 500 Pa pressure rise
        var eta = 70.0; // 70% efficiency

        var outlet = DeviceEngine.ApplyFan(inlet, dp, eta, Height);

        // Temperature should increase due to fan work
        Assert.True(outlet.T_C > inlet.T_C,
            "Fan work should increase temperature");

        // Absolute humidity remains constant
        Assert.Equal(inlet.X_gPerKg, outlet.X_gPerKg, precision: 2);

        // Temperature increase should be small (< 1°C for typical values)
        var deltaT = outlet.T_C - inlet.T_C;
        Assert.True(deltaT < 2.0, "Temperature rise should be modest for typical fan");
    }

    [Fact]
    public void ApplyFan_ZeroPressure_NoChange()
    {
        var inlet = MakeState(t: 22.0, rh: 55.0);
        var dp = 0.0;
        var eta = 70.0;

        var outlet = DeviceEngine.ApplyFan(inlet, dp, eta, Height);

        // Should return inlet unchanged
        Assert.Equal(inlet.T_C, outlet.T_C, precision: 3);
        Assert.Equal(inlet.X_gPerKg, outlet.X_gPerKg, precision: 3);
    }

    [Fact]
    public void ApplyFan_HigherPressure_MoreHeating()
    {
        var inlet = MakeState(t: 20.0, rh: 50.0);
        var eta = 60.0;

        var outletLowDp = DeviceEngine.ApplyFan(inlet, 200.0, eta, Height);
        var outletHighDp = DeviceEngine.ApplyFan(inlet, 800.0, eta, Height);

        // Higher pressure rise = more work = more heating
        var deltaTLow = outletLowDp.T_C - inlet.T_C;
        var deltaTHigh = outletHighDp.T_C - inlet.T_C;

        Assert.True(deltaTHigh > deltaTLow,
            "Higher pressure should result in more temperature rise");
    }

    // ── Befeuchter (Humidifier) Tests ────────────────────────────────────────

    [Fact]
    public void ApplyHumidifier_Adiabatic_IncreasesHumidity()
    {
        var inlet = MakeState(t: 25.0, rh: 40.0, x: 8.0);
        var rhTarget = 70.0;

        var outlet = DeviceEngine.ApplyHumidifier_Adiabatic_ToRh(inlet, rhTarget, Height);

        // RH should increase toward target
        Assert.True(outlet.Rh_Percent > inlet.Rh_Percent,
            "RH should increase");
        Assert.True(outlet.Rh_Percent >= rhTarget - 5.0,
            "RH should be close to target");

        // Absolute humidity should increase
        Assert.True(outlet.X_gPerKg > inlet.X_gPerKg,
            "Absolute humidity should increase");

        // Adiabatic: temperature should decrease
        Assert.True(outlet.T_C < inlet.T_C,
            "Adiabatic humidification should cool the air");
    }

    [Fact]
    public void ApplyHumidifier_Adiabatic_TargetBelowCurrent_NoChange()
    {
        var inlet = MakeState(t: 22.0, rh: 80.0, x: 13.2);
        var rhTarget = 60.0; // Below current

        var outlet = DeviceEngine.ApplyHumidifier_Adiabatic_ToRh(inlet, rhTarget, Height);

        // Humidifier cannot dehumidify
        Assert.Equal(inlet.T_C, outlet.T_C, precision: 1);
        Assert.Equal(inlet.X_gPerKg, outlet.X_gPerKg, precision: 1);
    }

    [Fact]
    public void ApplyHumidifier_Steam_IncreasesHumidityAndTemperature()
    {
        var inlet = MakeState(t: 20.0, rh: 40.0, x: 6.0);
        var dx = 3.0; // Add 3 g/kg
        var hvap = 2676.0; // kJ/kg — enthalpy of saturated steam (~100 °C); must exceed
                           // ~2501 + 1.86·T for the outlet temperature to rise

        var outlet = DeviceEngine.ApplyHumidifier_Steam(inlet, dx, hvap, Height);

        // Absolute humidity should increase by dx
        Assert.True(outlet.X_gPerKg >= inlet.X_gPerKg + dx - 0.1,
            "Humidity should increase by dx");

        // Steam adds enthalpy, so temperature should increase
        Assert.True(outlet.T_C > inlet.T_C,
            "Steam humidification should increase temperature");
    }

    [Fact]
    public void ApplyHumidifier_Steam_SaturatedSteam_IsNearlyIsothermal()
    {
        // 20 °C / 20 % auf 400 m, +5 g/kg mit Sattdampf (2676 kJ/kg):
        // Δh = 0.005 · 2676 = 13.38 kJ/kg, davon bleiben nach Abzug der Dampfenthalpie in der
        // Luft (2501 + 1.86·t) rund 0.7 kJ/kg fühlbar → Erwärmung um etwa 0.7 K.
        const double h = 400.0;
        var inlet = Psychrometrics.StateFrom_TRh(20.0, 20.0, h);

        var outlet = DeviceEngine.ApplyHumidifier_Steam(inlet, 5.0, DeviceEngine.DefaultSteamEnthalpy_kJPerKg, h);

        Assert.Equal(inlet.X_gPerKg + 5.0, outlet.X_gPerKg, 6);
        Assert.InRange(outlet.T_C - inlet.T_C, 0.5, 0.9);
        Assert.Equal(inlet.H_kJPerKg + 0.005 * 2676.0, outlet.H_kJPerKg, 6);
    }

    [Fact]
    public void ApplyHumidifier_Steam_DefaultIsSteamEnthalpyNotLatentHeat()
    {
        // Ohne Angabe (0) gilt der Standardwert – und der muss die Luft erwärmen, nicht kühlen.
        // Mit der Verdampfungswärme 2257 kJ/kg kühlte die Luft um rund 1.4 K ab.
        const double h = 400.0;
        var inlet = Psychrometrics.StateFrom_TRh(20.0, 20.0, h);

        var byDefault = DeviceEngine.ApplyHumidifier_Steam(inlet, 5.0, 0.0, h);
        var explicitDefault = DeviceEngine.ApplyHumidifier_Steam(inlet, 5.0, DeviceEngine.DefaultSteamEnthalpy_kJPerKg, h);

        Assert.Equal(explicitDefault.T_C, byDefault.T_C, 9);
        Assert.True(byDefault.T_C > inlet.T_C);
        Assert.Equal(2676.0, DeviceEngine.DefaultSteamEnthalpy_kJPerKg);
    }

    [Fact]
    public void ApplyDevice_HumidifierSteam_WithoutEnthalpyParameter_UsesSteamDefault()
    {
        var inlet = MakeState(t: 20.0, rh: 20.0);
        var @params = new Dictionary<string, string>
        {
            ["hum_mode"] = "Dampf",
            ["dx_gPerKg"] = "5"
        };

        var outlet = DeviceEngine.ApplyDevice(CoreApparatTyp.Befeuchter, @params, inlet, Height);

        Assert.InRange(outlet.T_C - inlet.T_C, 0.5, 0.9);
    }

    [Fact]
    public void ApplyHumidifier_Steam_BeyondSaturation_IsLimitedToSaturation()
    {
        // +20 g/kg in 20-grädige Luft: mehr, als die Luft aufnehmen kann.
        const double h = 400.0;
        var inlet = Psychrometrics.StateFrom_TRh(20.0, 20.0, h);

        var outlet = DeviceEngine.ApplyHumidifier_Steam(inlet, 20.0, DeviceEngine.DefaultSteamEnthalpy_kJPerKg, h);

        Assert.Equal(100.0, outlet.Rh_Percent, 6);
        Assert.Equal(Psychrometrics.SaturationHumidity_gPerKg(outlet.T_C, h), outlet.X_gPerKg, 6);
        Assert.Equal(Psychrometrics.Enthalpy_kJPerKg(outlet.T_C, outlet.X_gPerKg), outlet.H_kJPerKg, 6);
    }

    [Fact]
    public void ApplyHumidifier_Steam_ZeroDx_NoChange()
    {
        var inlet = MakeState(t: 22.0, rh: 50.0);
        var dx = 0.0;
        var hvap = 2500.0;

        var outlet = DeviceEngine.ApplyHumidifier_Steam(inlet, dx, hvap, Height);

        // Should return inlet essentially unchanged
        Assert.Equal(inlet.T_C, outlet.T_C, precision: 1);
        Assert.Equal(inlet.X_gPerKg, outlet.X_gPerKg, precision: 1);
    }

    // ── ApplyDevice Dispatch Tests ───────────────────────────────────────────

    [Fact]
    public void ApplyDevice_Cooler_UsesCorrectParameters()
    {
        var inlet = MakeState(t: 28.0, rh: 60.0);
        var @params = new Dictionary<string, string>
        {
            ["t_surface"] = "12.0",
            ["eps"] = "65.0"
        };

        var outlet = DeviceEngine.ApplyDevice(
            CoreApparatTyp.Luftkuehler,
            @params,
            inlet,
            Height);

        // Should apply cooling
        Assert.True(outlet.T_C < inlet.T_C, "Cooler should reduce temperature");
    }

    [Fact]
    public void ApplyDevice_Heater_UsesCorrectParameters()
    {
        var inlet = MakeState(t: 18.0, rh: 60.0);
        var @params = new Dictionary<string, string>
        {
            ["t_out"] = "30.0"
        };

        var outlet = DeviceEngine.ApplyDevice(
            CoreApparatTyp.Lufterhitzer,
            @params,
            inlet,
            Height);

        // Should apply heating
        Assert.True(outlet.T_C > inlet.T_C, "Heater should increase temperature");
        Assert.Equal(30.0, outlet.T_C, precision: 1);
    }

    [Fact]
    public void ApplyDevice_Fan_UsesCorrectParameters()
    {
        var inlet = MakeState(t: 20.0, rh: 50.0);
        var @params = new Dictionary<string, string>
        {
            ["dp_Pa"] = "600",
            ["eta"] = "65"
        };

        var outlet = DeviceEngine.ApplyDevice(
            CoreApparatTyp.Ventilator,
            @params,
            inlet,
            Height);

        // Should apply fan heating
        Assert.True(outlet.T_C >= inlet.T_C, "Fan should maintain or increase temperature");
    }

    [Fact]
    public void ApplyDevice_HumidifierSteam_UsesCorrectParameters()
    {
        var inlet = MakeState(t: 22.0, rh: 40.0, x: 6.5);
        var @params = new Dictionary<string, string>
        {
            ["hum_mode"] = "Dampf",
            ["dx_gPerKg"] = "2.5",
            ["hvap_kJkg"] = "2500"
        };

        var outlet = DeviceEngine.ApplyDevice(
            CoreApparatTyp.Befeuchter,
            @params,
            inlet,
            Height);

        // Should add humidity
        Assert.True(outlet.X_gPerKg > inlet.X_gPerKg,
            "Steam humidifier should add moisture");
    }

    [Fact]
    public void ApplyDevice_HumidifierAdiabatic_UsesCorrectParameters()
    {
        var inlet = MakeState(t: 25.0, rh: 35.0);
        var @params = new Dictionary<string, string>
        {
            ["hum_mode"] = "Adiabat",
            ["rh_target_pct"] = "75"
        };

        var outlet = DeviceEngine.ApplyDevice(
            CoreApparatTyp.Befeuchter,
            @params,
            inlet,
            Height);

        // Should add humidity and cool
        Assert.True(outlet.X_gPerKg > inlet.X_gPerKg, "Should add moisture");
        Assert.True(outlet.T_C < inlet.T_C, "Should cool");
    }

    [Fact]
    public void ApplyDevice_PassThroughDevices_NoChange()
    {
        var inlet = MakeState(t: 22.0, rh: 50.0);
        var @params = new Dictionary<string, string>();

        // Test all pass-through device types
        var passThroughTypes = new[]
        {
            CoreApparatTyp.Filter,
            CoreApparatTyp.Schalldaempfer,
            CoreApparatTyp.Tropfenabscheider,
            CoreApparatTyp.Leerteil,
            CoreApparatTyp.Geraet
        };

        foreach (var typ in passThroughTypes)
        {
            var outlet = DeviceEngine.ApplyDevice(typ, @params, inlet, Height);

            Assert.Equal(inlet.T_C, outlet.T_C, precision: 3);
            Assert.Equal(inlet.X_gPerKg, outlet.X_gPerKg, precision: 3);
        }
    }

    [Fact]
    public void ApplyDevice_MissingParameters_UsesSaneDefaults()
    {
        var inlet = MakeState(t: 25.0, rh: 50.0);
        var @params = new Dictionary<string, string>(); // Empty params

        // Cooler with no params should use defaults and not crash
        var outletCooler = DeviceEngine.ApplyDevice(
            CoreApparatTyp.Luftkuehler,
            @params,
            inlet,
            Height);
        Assert.True(outletCooler.T_C <= inlet.T_C); // Remove NotNull check on struct

        // Heater with no params should return inlet (can't heat to same temp)
        var outletHeater = DeviceEngine.ApplyDevice(
            CoreApparatTyp.Lufterhitzer,
            @params,
            inlet,
            Height);
        Assert.Equal(inlet.T_C, outletHeater.T_C, precision: 1);

        // Fan with no params should return inlet (zero pressure)
        var outletFan = DeviceEngine.ApplyDevice(
            CoreApparatTyp.Ventilator,
            @params,
            inlet,
            Height);
        Assert.Equal(inlet.T_C, outletFan.T_C, precision: 1);
    }
}
