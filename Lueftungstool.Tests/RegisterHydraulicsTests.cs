using Lueftungstool.Core.Hydraulics;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Models.Pruefung;
using Lueftungstool.Wpf.Services.Pruefung;
using Lueftungstool.Wpf.Services.Schema;
using Lueftungstool.Wpf.ViewModels;
using Psy = Lueftungstool.Core.Psychrometrics.Psychrometrics;
using static Lueftungstool.Wpf.Services.Pruefung.ProjektPruefungService;

namespace Lueftungstool.Tests;

public class RegisterHydraulicsTests
{
    // ── Stoffwerte von Wasser ───────────────────────────────────────────────────

    [Theory]
    [InlineData(4, 999.97, 0.05)]
    [InlineData(20, 998.2, 0.1)]
    [InlineData(60, 983.2, 0.1)]
    [InlineData(80, 971.8, 0.1)]
    public void WaterDensity_MatchesKnownValues(double t, double erwartet, double toleranz)
    {
        Assert.InRange(RegisterHydraulics.WaterDensity_kgPerM3(t), erwartet - toleranz, erwartet + toleranz);
    }

    [Theory]
    [InlineData(20, 4.182)]
    [InlineData(40, 4.179)]
    [InlineData(60, 4.185)]
    [InlineData(80, 4.197)]
    public void WaterCp_MatchesKnownValues(double t, double erwartet)
    {
        Assert.InRange(RegisterHydraulics.WaterCp_kJperKgK(t), erwartet - 0.003, erwartet + 0.003);
    }

    [Fact]
    public void WaterProperties_OutsideTheRange_AreClamped()
    {
        Assert.Equal(RegisterHydraulics.WaterDensity_kgPerM3(0), RegisterHydraulics.WaterDensity_kgPerM3(-10), 9);
        Assert.Equal(RegisterHydraulics.WaterCp_kJperKgK(100), RegisterHydraulics.WaterCp_kJperKgK(150), 9);
        Assert.Equal(RegisterHydraulics.WaterDensity_kgPerM3(20), RegisterHydraulics.WaterDensity_kgPerM3(double.NaN), 9);
    }

    // ── Calculate – valid inputs ────────────────────────────────────────────────

    [Fact]
    public void Calculate_HeatingRegister_UsesWaterAtTheMeanTemperature()
    {
        // Q = 5 kW, VL=40°C, RL=30°C  →  ΔT=10 K, Wasser bei 35 °C: c_p 4.179, ρ 994.0
        // ṁ = 5 / (4.179 · 10) = 0.1197 kg/s;  V̇ = 0.1197 / 994.0 · 3600 = 0.4334 m³/h
        var result = RegisterHydraulics.Calculate(powerKW: 5.0, twVl_C: 40.0, twRl_C: 30.0);

        Assert.NotNull(result);
        Assert.Equal(5.0, result!.PowerKW, precision: 6);
        Assert.Equal(10.0, result.SpreadK, precision: 6);
        Assert.Equal(RegisterHydraulics.WaterCp_kJperKgK(35), result.CpKJperKgK, precision: 9);
        Assert.Equal(RegisterHydraulics.WaterDensity_kgPerM3(35), result.DensityKgM3, precision: 9);
        Assert.Equal(5.0 / (result.CpKJperKgK * 10.0), result.MassFlowKgS, precision: 9);
        Assert.Equal(result.MassFlowKgS / result.DensityKgM3 * 3600.0, result.VolumeFlowM3h, precision: 9);
        Assert.InRange(result.VolumeFlowM3h, 0.4329, 0.4339);
    }

    [Fact]
    public void Calculate_HotWater_NeedsMoreVolumeThanWithColdWaterProperties()
    {
        // 80/60 °C: Wasser ist bei 70 °C gut 2 % leichter als bei 20 °C – der Volumenstrom ist
        // entsprechend grösser als mit ρ = 1000 kg/m³ und c_p = 4.186 kJ/(kg·K).
        var result = RegisterHydraulics.Calculate(powerKW: 10.0, twVl_C: 80.0, twRl_C: 60.0);
        var mitFestenWerten = 10.0 / (4.186 * 20.0) / 1000.0 * 3600.0;

        Assert.NotNull(result);
        Assert.InRange(result!.VolumeFlowM3h / mitFestenWerten, 1.020, 1.024);
    }

    [Fact]
    public void Calculate_OwnMedium_UsesItsProperties()
    {
        // Wasser-Glykol-Gemisch mit eigenen Stoffwerten: c_p 3.7 kJ/(kg·K), ρ 1040 kg/m³
        var result = RegisterHydraulics.Calculate(5.0, 40.0, 30.0, cpKJperKgK: 3.7, densityKgM3: 1040);

        Assert.NotNull(result);
        Assert.Equal(5.0 / 37.0, result!.MassFlowKgS, precision: 9);
        Assert.Equal(5.0 / 37.0 / 1040.0 * 3600.0, result.VolumeFlowM3h, precision: 9);
    }

    [Theory]
    [InlineData(0.0, 1040.0)]
    [InlineData(-3.7, 1040.0)]
    [InlineData(double.NaN, double.NaN)]
    public void Calculate_InvalidOwnMedium_FallsBackToWater(double cp, double rho)
    {
        var wasser = RegisterHydraulics.Calculate(5.0, 40.0, 30.0);
        var result = RegisterHydraulics.Calculate(5.0, 40.0, 30.0, cp, double.IsNaN(rho) ? double.NaN : null);

        Assert.Equal(wasser!.MassFlowKgS, result!.MassFlowKgS, precision: 9);
        Assert.Equal(wasser.VolumeFlowM3h, result.VolumeFlowM3h, precision: 9);
    }

    [Fact]
    public void Calculate_CoolingRegister_SpreadIsAbsoluteValue()
    {
        // For a cooler: VL (cold supply) < RL (warm return), e.g. VL=6°C, RL=12°C
        // |ΔT| = 6 K
        var result = RegisterHydraulics.Calculate(powerKW: 3.0, twVl_C: 6.0, twRl_C: 12.0);

        Assert.NotNull(result);
        Assert.Equal(6.0, result.SpreadK, precision: 6);
    }

    [Fact]
    public void Calculate_SpreadIsSymmetric_VlRlSwapped()
    {
        // Regardless of which temperature is higher, result is the same
        var r1 = RegisterHydraulics.Calculate(5.0, 40.0, 30.0);
        var r2 = RegisterHydraulics.Calculate(5.0, 30.0, 40.0);

        Assert.NotNull(r1);
        Assert.NotNull(r2);
        Assert.Equal(r1!.SpreadK, r2!.SpreadK, precision: 9);
        Assert.Equal(r1.MassFlowKgS, r2.MassFlowKgS, precision: 9);
        Assert.Equal(r1.VolumeFlowM3h, r2.VolumeFlowM3h, precision: 9);
    }

    [Fact]
    public void Calculate_HigherPower_ProportionallyHigherFlow()
    {
        var r1 = RegisterHydraulics.Calculate(5.0, 40.0, 30.0);
        var r2 = RegisterHydraulics.Calculate(10.0, 40.0, 30.0);

        Assert.NotNull(r1);
        Assert.NotNull(r2);
        Assert.Equal(r2!.VolumeFlowM3h, 2.0 * r1!.VolumeFlowM3h, precision: 9);
    }

    // ── Calculate – invalid inputs ──────────────────────────────────────────────

    [Fact]
    public void Calculate_ZeroPower_ReturnsNull()
    {
        var result = RegisterHydraulics.Calculate(powerKW: 0.0, twVl_C: 40.0, twRl_C: 30.0);
        Assert.Null(result);
    }

    [Fact]
    public void Calculate_NegativePower_ReturnsNull()
    {
        var result = RegisterHydraulics.Calculate(powerKW: -1.0, twVl_C: 40.0, twRl_C: 30.0);
        Assert.Null(result);
    }

    [Fact]
    public void Calculate_SpreadBelowMinimum_ReturnsNull()
    {
        // ΔT = 0.05 K → below threshold of 0.1 K
        var result = RegisterHydraulics.Calculate(powerKW: 5.0, twVl_C: 40.0, twRl_C: 39.95);
        Assert.Null(result);
    }

    [Fact]
    public void Calculate_EqualTemperatures_ReturnsNull()
    {
        var result = RegisterHydraulics.Calculate(powerKW: 5.0, twVl_C: 30.0, twRl_C: 30.0);
        Assert.Null(result);
    }

    [Fact]
    public void Calculate_NaNPower_ReturnsNull()
    {
        var result = RegisterHydraulics.Calculate(double.NaN, 40.0, 30.0);
        Assert.Null(result);
    }

    [Fact]
    public void Calculate_InfinitePower_ReturnsNull()
    {
        var result = RegisterHydraulics.Calculate(double.PositiveInfinity, 40.0, 30.0);
        Assert.Null(result);
    }

    // ── Plausibilität: Wärme fliesst vom Wärmeren zum Kälteren ──────────────────

    [Fact]
    public void Plausibilitaet_UeblicheAuslegung_OhneHinweis()
    {
        Assert.Null(RegisterHydraulics.Plausibilitaet(heizen: true, 40, 30, tLuftEin_C: -8, tLuftAus_C: 21));
        Assert.Null(RegisterHydraulics.Plausibilitaet(heizen: false, 6, 12, tLuftEin_C: 28, tLuftAus_C: 16));
    }

    [Fact]
    public void Plausibilitaet_Erhitzer_VorlaufUnterDerLuftaustrittstemperatur()
    {
        var hinweis = RegisterHydraulics.Plausibilitaet(heizen: true, 40, 30, tLuftEin_C: 10, tLuftAus_C: 45);

        Assert.NotNull(hinweis);
        Assert.Contains("Vorlauf 40 °C", hinweis);
        Assert.Contains("Luftaustrittstemperatur 45 °C", hinweis);
    }

    [Fact]
    public void Plausibilitaet_Erhitzer_RuecklaufUnterDerLufteintrittstemperatur()
    {
        var hinweis = RegisterHydraulics.Plausibilitaet(heizen: true, 40, 5, tLuftEin_C: 10, tLuftAus_C: 21);

        Assert.Contains("Rücklauf 5 °C", hinweis);
    }

    [Fact]
    public void Plausibilitaet_VertauschteTemperaturen_WerdenBenannt()
    {
        Assert.Contains("vertauscht", RegisterHydraulics.Plausibilitaet(heizen: true, 30, 40, -8, 21));
        Assert.Contains("vertauscht", RegisterHydraulics.Plausibilitaet(heizen: false, 12, 6, 28, 16));
    }

    [Fact]
    public void Plausibilitaet_Kuehler_WasserZuWarm()
    {
        Assert.Contains("Vorlauf 18 °C",
            RegisterHydraulics.Plausibilitaet(heizen: false, 18, 24, tLuftEin_C: 28, tLuftAus_C: 16));
        Assert.Contains("Rücklauf 30 °C",
            RegisterHydraulics.Plausibilitaet(heizen: false, 6, 30, tLuftEin_C: 26, tLuftAus_C: 16));
    }

    [Fact]
    public void Plausibilitaet_OhneGueltigeWerte_KeinHinweis()
    {
        Assert.Null(RegisterHydraulics.Plausibilitaet(heizen: true, double.NaN, 30, -8, 21));
    }

    // ── In der Anlage ───────────────────────────────────────────────────────────

    private const double HoeheM = 400;

    private static SchemaViewModel Anlage(out DeviceViewModel erhitzer, string tOut, string vl, string rl)
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));
        vm.Anlagenhoehe_m = HoeheM;
        vm.UseWinter = true;
        vm.SupplyVdot_m3h = 3000;
        vm.ExtractVdot_m3h = 3000;
        vm.WrgEnabled = false;
        vm.StartAussenluft = Psy.StateFromTRh(-8, 80, HoeheM);
        vm.StartAbluft = Psy.StateFromTRh(22, 40, HoeheM);

        foreach (var alt in vm.Devices.Where(d => d.Typ == ApparatTyp.Lufterhitzer).ToList())
            vm.Devices.Remove(alt);

        erhitzer = new DeviceViewModel(950, Medium.Zuluft, "Lufterhitzer", 600, 0)
        {
            Typ = ApparatTyp.Lufterhitzer, Width = 40, Height = 40,
            IncludePressure = false, ActiveSummer = true, ActiveWinter = true,
        };
        erhitzer.Params["t_out"] = tOut;
        erhitzer.Params["tw_vl"] = vl;
        erhitzer.Params["tw_rl"] = rl;
        vm.Devices.Add(erhitzer);
        vm.Recalculate();
        return vm;
    }

    [Fact]
    public void Anlage_Erhitzer_ZeigtWasserstromMitStoffwertenBeiMittlererTemperatur()
    {
        Anlage(out var erhitzer, tOut: "21", vl: "60", rl: "40");

        Assert.Contains("ΔT_w=20", erhitzer.StatusText);
        Assert.Contains("V̇w=", erhitzer.StatusText);
        Assert.DoesNotContain("⚠", erhitzer.StatusText);
        Assert.Null(erhitzer.WasserseiteHinweis);
    }

    [Fact]
    public void Anlage_Erhitzer_VorlaufZuKalt_WirdGemeldet()
    {
        // Die Luft soll auf 35 °C, der Vorlauf hat 30 °C
        Anlage(out var erhitzer, tOut: "35", vl: "30", rl: "25");

        Assert.NotNull(erhitzer.WasserseiteHinweis);
        Assert.Contains("Vorlauf 30 °C", erhitzer.WasserseiteHinweis);
        Assert.Contains("⚠", erhitzer.StatusText);
    }

    [Fact]
    public void Anlage_ErhitzerOhneLast_NenntKeineUngueltigeSpreizung()
    {
        // Sollwert unter der Eintrittstemperatur: der Erhitzer hat nichts zu tun
        Anlage(out var erhitzer, tOut: "-20", vl: "60", rl: "40");

        Assert.StartsWith("Q=0.0 kW", erhitzer.StatusText.Replace(',', '.'));
        Assert.DoesNotContain("ungültig", erhitzer.StatusText);
        Assert.Null(erhitzer.WasserseiteHinweis);
    }

    [Fact]
    public void Projektpruefung_MeldetEineUnmoeglicheWasserseite()
    {
        var anlage = new AnlagenPruefDaten(
            "A1", "Anlage 1", Array.Empty<KondensatEintrag>(), "", 0, double.NegativeInfinity,
            Array.Empty<MsrlEmpfehlung>(), "", false, "", false, "",
            Wasserseite: new[] { new KondensatEintrag("Lufterhitzer", "Vorlauf 30 °C liegt nicht über der Luftaustrittstemperatur 35 °C") });
        var daten = new ProjektPruefDaten(
            new[] { anlage }, Array.Empty<RaumPruefDaten>(), 0, false, "", 0, false, "SB", "Ort");

        var eintrag = Assert.Single(ProjektPruefungService.Build(daten),
            e => e.Titel == "Wasserseite prüfen: Lufterhitzer");

        Assert.Equal(PruefSeverity.Warnung, eintrag.Severity);
        Assert.Contains("Vorlauf 30 °C", eintrag.Meldung);
    }

    [Fact]
    public void Befeuchter_Kachel_ZeigtDieEingabeDieGilt()
    {
        var befeuchter = new DeviceViewModel(960, Medium.Zuluft, "Befeuchter", 700, 0) { Typ = ApparatTyp.Befeuchter };
        befeuchter.Params["dx_gPerKg"] = "2.5";
        befeuchter.Params["rh_target_pct"] = "85";

        // Adiabat (Luftwäscher): die Ziel-Feuchte gilt, Δx ist ohne Wirkung
        befeuchter.Params[ApparatBauart.ParamKey] = ApparatBauart.Luftwaescher;
        Assert.Contains("adiabat auf 85 % r.F.", befeuchter.ParamsSummary);
        Assert.DoesNotContain("Δx", befeuchter.ParamsSummary);

        // Dampf: Δx gilt
        befeuchter.Params[ApparatBauart.ParamKey] = ApparatBauart.Dampfbefeuchter;
        Assert.Contains("Dampf Δx 2.5 g/kg", befeuchter.ParamsSummary);
    }

    [Fact]
    public void Anlage_EigenesMedium_AendertDenVolumenstrom()
    {
        Anlage(out var wasser, tOut: "21", vl: "60", rl: "40");
        var vm = Anlage(out var glykol, tOut: "21", vl: "60", rl: "40");
        glykol.Params["cp_medium"] = "3.7";
        glykol.Params["rho_medium"] = "1040";
        vm.Recalculate();

        Assert.NotEqual(wasser.StatusText, glykol.StatusText);
        Assert.Contains("V̇w=", glykol.StatusText);
    }
}
