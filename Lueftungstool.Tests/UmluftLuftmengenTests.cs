using System.Linq;
using Lueftungstool.Core.Energy;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using Psy = Lueftungstool.Core.Psychrometrics.Psychrometrics;

namespace Lueftungstool.Tests;

/// <summary>
/// Luftmenge am Ort eines Apparats bei Umluft. Die Mischbox mischt Abluft in die Zuluft:
/// Vor ihr (Aussenluft, Zuluft bis zur Mischbox) strömt nur der Aussenluftanteil, nach dem
/// Abgriff (Abluft ab dem Abgriff, Fortluft) nur die Abluft ohne die Umluft. Ein Erhitzer vor
/// der Mischbox braucht deshalb nur die Leistung für die Aussenluft, und die WRG gewinnt nur
/// aus der Aussenluft zurück.
/// </summary>
public class UmluftLuftmengenTests
{
    private const double HoeheM = 400;

    private static SchemaViewModel NewPlant(double zulM3h, double ablM3h, bool wrg = false)
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));
        vm.Anlagenhoehe_m = HoeheM;
        vm.UseWinter = true;
        vm.SupplyVdot_m3h = zulM3h;
        vm.ExtractVdot_m3h = ablM3h;
        vm.WrgEnabled = wrg;
        vm.SelectedWrgTyp = WrgTyp.Plattentauscher;
        vm.WrgEpsT_text = "75";
        vm.FrostschutzEnabled = false;
        vm.StartAussenluft = Psy.StateFromTRh(-8, 80, HoeheM);
        vm.StartAbluft = Psy.StateFromTRh(22, 10, HoeheM);
        return vm;
    }

    private static DeviceViewModel Device(
        SchemaViewModel vm, int id, Medium medium, ApparatTyp typ, double x,
        string? linkId = null, string? umluftPct = null, string? tOut = null,
        bool winter = true, bool summer = true)
    {
        var dev = new DeviceViewModel(id, medium, $"{typ} {id}", x, 0)
        {
            Typ = typ,
            Width = 40,
            Height = 40,
            IncludePressure = false,
            ActiveSummer = summer,
            ActiveWinter = winter,
        };
        // Vor dem Einfügen setzen: Änderungen an einem eingefügten Apparat stossen die
        // verzögerte Neuberechnung der Oberfläche an, die es im Test nicht gibt.
        if (linkId != null) dev.LinkId = linkId;
        if (umluftPct != null) dev.Params["uml_pct"] = umluftPct;
        if (tOut != null) dev.Params["t_out"] = tOut;
        vm.Devices.Add(dev);
        return dev;
    }

    /// <summary>
    /// Zuluft: Filter – Mischbox – Filter, Abluft: Filter – Abgriff – Filter, je in Luftrichtung.
    /// Die Lage auf dem Schirm folgt der Luftrichtung der Anlage, nicht einer Annahme im Test.
    /// </summary>
    private sealed record Umluftanlage(
        SchemaViewModel Vm,
        DeviceViewModel InAussenluft,
        DeviceViewModel ZuluftVorMischbox, DeviceViewModel Mischbox, DeviceViewModel ZuluftNachMischbox,
        DeviceViewModel AbluftVorAbgriff, DeviceViewModel Abgriff, DeviceViewModel AbluftNachAbgriff,
        DeviceViewModel InFortluft);

    private static Umluftanlage Bauen(
        double zulM3h, double ablM3h, string umluftPct,
        bool mischboxWinter = true, bool mischboxSommer = true, bool mitAbgriff = true, bool wrg = false)
    {
        var vm = NewPlant(zulM3h, ablM3h, wrg);

        var aul = Device(vm, 1, Medium.Aussenluft, ApparatTyp.Filter, 200);

        // Drei Plätze je Luftweg; welcher zuerst durchströmt wird, sagt die Anlage.
        var zulPlaetze = vm.FlowsLeftToRight(Medium.Zuluft) ? new[] { 500.0, 600.0, 700.0 } : new[] { 700.0, 600.0, 500.0 };
        var ablPlaetze = vm.FlowsLeftToRight(Medium.Abluft) ? new[] { 500.0, 600.0, 700.0 } : new[] { 700.0, 600.0, 500.0 };

        var zulVor = Device(vm, 2, Medium.Zuluft, ApparatTyp.Filter, zulPlaetze[0]);
        var mischbox = Device(vm, 3, Medium.Zuluft, ApparatTyp.Mischbox, zulPlaetze[1],
            linkId: "U1", umluftPct: umluftPct, winter: mischboxWinter, summer: mischboxSommer);
        var zulNach = Device(vm, 4, Medium.Zuluft, ApparatTyp.Filter, zulPlaetze[2]);

        var ablVor = Device(vm, 5, Medium.Abluft, ApparatTyp.Filter, ablPlaetze[0]);
        var abgriff = Device(vm, 6, Medium.Abluft, mitAbgriff ? ApparatTyp.UmluftAbgriff : ApparatTyp.Filter, ablPlaetze[1],
            linkId: mitAbgriff ? "U1" : null, winter: mischboxWinter, summer: mischboxSommer);
        var ablNach = Device(vm, 7, Medium.Abluft, ApparatTyp.Filter, ablPlaetze[2]);

        var fol = Device(vm, 8, Medium.Fortluft, ApparatTyp.Filter, 200);

        vm.Recalculate();

        // Die Reihenfolge, auf die sich der Test stützt, gilt wirklich
        Assert.Equal(new[] { zulVor, mischbox, zulNach }, vm.DevicesInFlowOrder(Medium.Zuluft));
        Assert.Equal(new[] { ablVor, abgriff, ablNach }, vm.DevicesInFlowOrder(Medium.Abluft));

        return new Umluftanlage(vm, aul, zulVor, mischbox, zulNach, ablVor, abgriff, ablNach, fol);
    }

    // ── Luftmenge je Apparat ───────────────────────────────────────────

    [Fact]
    public void WithoutRecirculation_EveryDeviceCarriesTheFlowOfItsSide()
    {
        var a = Bauen(10000, 8000, umluftPct: "0");

        Assert.Equal(10000, a.Vm.VolumeFlowAt(a.InAussenluft), 6);
        Assert.Equal(10000, a.Vm.VolumeFlowAt(a.ZuluftVorMischbox), 6);
        Assert.Equal(10000, a.Vm.VolumeFlowAt(a.Mischbox), 6);
        Assert.Equal(10000, a.Vm.VolumeFlowAt(a.ZuluftNachMischbox), 6);
        Assert.Equal(8000, a.Vm.VolumeFlowAt(a.AbluftVorAbgriff), 6);
        Assert.Equal(8000, a.Vm.VolumeFlowAt(a.Abgriff), 6);
        Assert.Equal(8000, a.Vm.VolumeFlowAt(a.AbluftNachAbgriff), 6);
        Assert.Equal(8000, a.Vm.VolumeFlowAt(a.InFortluft), 6);
    }

    [Fact]
    public void Recirculation_SplitsTheAirPaths_AtMixingBoxAndTap()
    {
        // 10 000 m³/h Zuluft mit 40 % Umluft: 4000 m³/h Umluft, 6000 m³/h Aussenluft.
        // 8000 m³/h Abluft: nach dem Abgriff bleiben 4000 m³/h für die Fortluft.
        var a = Bauen(10000, 8000, umluftPct: "40");

        Assert.Equal(6000, a.Vm.VolumeFlowAt(a.InAussenluft), 6);
        Assert.Equal(6000, a.Vm.VolumeFlowAt(a.ZuluftVorMischbox), 6);
        Assert.Equal(10000, a.Vm.VolumeFlowAt(a.Mischbox), 6);          // führt schon die gemischte Luft
        Assert.Equal(10000, a.Vm.VolumeFlowAt(a.ZuluftNachMischbox), 6);

        Assert.Equal(8000, a.Vm.VolumeFlowAt(a.AbluftVorAbgriff), 6);
        Assert.Equal(8000, a.Vm.VolumeFlowAt(a.Abgriff), 6);            // führt noch die ganze Abluft
        Assert.Equal(4000, a.Vm.VolumeFlowAt(a.AbluftNachAbgriff), 6);
        Assert.Equal(4000, a.Vm.VolumeFlowAt(a.InFortluft), 6);
    }

    [Fact]
    public void Recirculation_KeepsTheAirBalance()
    {
        // Was in die Zuluft gemischt wird, fehlt der Fortluft: Aussenluft + Umluft = Zuluft,
        // Fortluft + Umluft = Abluft.
        var a = Bauen(7300, 6100, umluftPct: "35");
        var umluft = 7300 * 0.35;

        Assert.Equal(7300, a.Vm.VolumeFlowAt(a.InAussenluft) + umluft, 6);
        Assert.Equal(6100, a.Vm.VolumeFlowAt(a.InFortluft) + umluft, 6);
    }

    [Fact]
    public void MoreRecirculationThanExtractAir_GivesNoNegativeFlow()
    {
        // 5000 m³/h Zuluft mit 80 % Umluft wären 4000 m³/h – die Abluft hat nur 2000 m³/h.
        var a = Bauen(5000, 2000, umluftPct: "80");

        Assert.Equal(0, a.Vm.VolumeFlowAt(a.InFortluft), 6);
        Assert.Equal(0, a.Vm.VolumeFlowAt(a.AbluftNachAbgriff), 6);
        Assert.Equal(1000, a.Vm.VolumeFlowAt(a.InAussenluft), 6);
    }

    [Fact]
    public void MixingBox_OutOfOperation_DoesNotSplitTheAirPaths()
    {
        var a = Bauen(10000, 8000, umluftPct: "40", mischboxWinter: false);

        Assert.Equal(10000, a.Vm.VolumeFlowAt(a.InAussenluft), 6);
        Assert.Equal(10000, a.Vm.VolumeFlowAt(a.ZuluftVorMischbox), 6);
        Assert.Equal(8000, a.Vm.VolumeFlowAt(a.InFortluft), 6);
    }

    [Fact]
    public void MixingBox_WithoutTap_DoesNotSplitTheAirPaths()
    {
        // Ohne Abgriff mischt auch der Rechenkern nicht – die Luftmengen folgen derselben Bedingung.
        var a = Bauen(10000, 8000, umluftPct: "40", mitAbgriff: false);

        Assert.Equal(10000, a.Vm.VolumeFlowAt(a.InAussenluft), 6);
        Assert.Equal(8000, a.Vm.VolumeFlowAt(a.InFortluft), 6);
        // und die Mischbox lässt die Luft unverändert durch
        Assert.Equal(a.Mischbox.InletState!.Value.T_C, a.Mischbox.OutletState!.Value.T_C, 9);
    }

    [Fact]
    public void TwoMixingBoxesInSeries_EachMixesItsShareOfTheAirLeavingIt()
    {
        // Zuluft 10 000 m³/h. Zweite Mischbox 20 %: 2000 m³/h Umluft, davor 8000 m³/h.
        // Erste Mischbox 50 % von 8000: 4000 m³/h Umluft, davor 4000 m³/h Aussenluft.
        var vm = NewPlant(10000, 9000);
        var zul = vm.FlowsLeftToRight(Medium.Zuluft) ? new[] { 400.0, 500.0, 600.0, 700.0 } : new[] { 700.0, 600.0, 500.0, 400.0 };
        var abl = vm.FlowsLeftToRight(Medium.Abluft) ? new[] { 400.0, 500.0, 600.0 } : new[] { 600.0, 500.0, 400.0 };

        var aul = Device(vm, 1, Medium.Aussenluft, ApparatTyp.Filter, 200);
        var ersteBox = Device(vm, 2, Medium.Zuluft, ApparatTyp.Mischbox, zul[0], linkId: "U1", umluftPct: "50");
        var dazwischen = Device(vm, 3, Medium.Zuluft, ApparatTyp.Filter, zul[1]);
        var zweiteBox = Device(vm, 4, Medium.Zuluft, ApparatTyp.Mischbox, zul[2], linkId: "U2", umluftPct: "20");
        var danach = Device(vm, 5, Medium.Zuluft, ApparatTyp.Filter, zul[3]);

        var abgriff2 = Device(vm, 6, Medium.Abluft, ApparatTyp.UmluftAbgriff, abl[0], linkId: "U2");
        var zwischenAbgriffen = Device(vm, 7, Medium.Abluft, ApparatTyp.Filter, abl[1]);
        var abgriff1 = Device(vm, 8, Medium.Abluft, ApparatTyp.UmluftAbgriff, abl[2], linkId: "U1");
        var fol = Device(vm, 9, Medium.Fortluft, ApparatTyp.Filter, 200);

        vm.Recalculate();
        Assert.Equal(new[] { ersteBox, dazwischen, zweiteBox, danach }, vm.DevicesInFlowOrder(Medium.Zuluft));
        Assert.Equal(new[] { abgriff2, zwischenAbgriffen, abgriff1 }, vm.DevicesInFlowOrder(Medium.Abluft));

        Assert.Equal(4000, vm.VolumeFlowAt(aul), 6);
        Assert.Equal(8000, vm.VolumeFlowAt(ersteBox), 6);
        Assert.Equal(8000, vm.VolumeFlowAt(dazwischen), 6);
        Assert.Equal(10000, vm.VolumeFlowAt(zweiteBox), 6);
        Assert.Equal(10000, vm.VolumeFlowAt(danach), 6);

        Assert.Equal(9000, vm.VolumeFlowAt(abgriff2), 6);
        Assert.Equal(7000, vm.VolumeFlowAt(zwischenAbgriffen), 6);   // 2000 m³/h für die zweite Mischbox weg
        Assert.Equal(7000, vm.VolumeFlowAt(abgriff1), 6);
        Assert.Equal(3000, vm.VolumeFlowAt(fol), 6);                 // weitere 4000 m³/h weg
    }

    // ── Leistung eines Apparats vor der Mischbox ────────────────────────────

    [Fact]
    public void Heater_BeforeTheMixingBox_NeedsThePowerForTheOutdoorAirOnly()
    {
        // Vorerhitzer in der Aussenluft: −8 °C auf +5 °C. Mit 40 % Umluft strömen 6000 statt
        // 10 000 m³/h durch ihn – die Leistung ist 60 % der Leistung ohne Umluft.
        static (SchemaViewModel Vm, DeviceViewModel Erhitzer) Anlage(string umluftPct)
        {
            var vm = NewPlant(10000, 8000);
            var erhitzer = Device(vm, 1, Medium.Aussenluft, ApparatTyp.Lufterhitzer, 200, tOut: "5");
            Device(vm, 2, Medium.Zuluft, ApparatTyp.Mischbox, 600, linkId: "U1", umluftPct: umluftPct);
            Device(vm, 3, Medium.Abluft, ApparatTyp.UmluftAbgriff, 600, linkId: "U1");
            vm.Recalculate();
            return (vm, erhitzer);
        }

        var ohne = Anlage("0");
        var mit = Anlage("40");

        var erwartetOhne = AirFlowCalc.ThermalPower_kW(
            ohne.Erhitzer.InletState!.Value, ohne.Erhitzer.OutletState!.Value, 10000, ohne.Vm.Luftzustand);
        Assert.Equal(5.0, ohne.Erhitzer.OutletState!.Value.T_C, 6);
        Assert.Equal(erwartetOhne, ohne.Vm.AirPowerOf_kW(ohne.Erhitzer), 9);
        Assert.InRange(erwartetOhne, 40.0, 46.0);   // Handrechnung: 10000/3600 · 1.14 · 1.006 · 13 ≈ 41.5 kW

        Assert.Equal(0.60 * erwartetOhne, mit.Vm.AirPowerOf_kW(mit.Erhitzer), 9);
    }

    [Fact]
    public void Heater_AfterTheMixingBox_HeatsTheWholeSupplyAir()
    {
        var vm = NewPlant(10000, 8000);
        var plaetze = vm.FlowsLeftToRight(Medium.Zuluft) ? new[] { 500.0, 700.0 } : new[] { 700.0, 500.0 };
        Device(vm, 1, Medium.Zuluft, ApparatTyp.Mischbox, plaetze[0], linkId: "U1", umluftPct: "40");
        var erhitzer = Device(vm, 2, Medium.Zuluft, ApparatTyp.Lufterhitzer, plaetze[1], tOut: "20");
        Device(vm, 3, Medium.Abluft, ApparatTyp.UmluftAbgriff, 600, linkId: "U1");
        vm.Recalculate();

        Assert.Equal(10000, vm.VolumeFlowAt(erhitzer), 6);
        var erwartet = AirFlowCalc.ThermalPower_kW(
            erhitzer.InletState!.Value, erhitzer.OutletState!.Value, 10000, vm.Luftzustand);
        Assert.Equal(erwartet, vm.AirPowerOf_kW(erhitzer), 9);
    }

    // ── WRG und Jahres-Wärmerückgewinnung ─────────────────────────────────

    [Fact]
    public void HeatRecoveryBalance_UsesTheSameFlowsAsTheDevices()
    {
        // 5000 / 4000 m³/h mit 50 % Umluft: 2500 m³/h Aussenluft und 1500 m³/h Fortluft –
        // dieselben Zahlen nennt der Hinweis der WRG.
        var a = Bauen(5000, 4000, umluftPct: "50", wrg: true);

        Assert.Equal(2500, a.Vm.VolumeFlowAt(a.InAussenluft), 6);
        Assert.Equal(1500, a.Vm.VolumeFlowAt(a.InFortluft), 6);
        Assert.Contains("2500 m³/h Aussenluft", a.Vm.WrgBilanzText);
        Assert.Contains("1500 m³/h Fortluft", a.Vm.WrgBilanzText);
    }

    [Fact]
    public void BuildReport_Recirculation_RecoversHeatFromTheOutdoorAirOnly()
    {
        // 5000 / 5000 m³/h, 75 %, 3400 Kd. Mit 50 % Umluft strömen 2500 m³/h durch beide Seiten
        // des Übertragers: die halbe Einsparung, die Rückwärmzahl bleibt erreichbar.
        var seite = new FanSide(5000, 500, 60);

        var ohne = EnergyCalc.BuildReport(seite, seite, 75, "Plattentauscher", 3400, 8760);
        var mit = EnergyCalc.BuildReport(seite, seite, 75, "Plattentauscher", 3400, 8760, recirculatedShare: 0.5);

        // Handrechnung ohne Umluft: 5000/3600 · 1.2 · 1.006 · 3400 · 24 · 0.75 = 102 612 kWh
        Assert.Equal(102612.0, ohne.HeatingEnergySaved_kWhPerA, 0);
        Assert.Equal(ohne.HeatingEnergySaved_kWhPerA / 2.0, mit.HeatingEnergySaved_kWhPerA, 6);
        Assert.Equal(75.0, mit.WrgEfficiencyUsedPercent, 9);

        // Die Ventilatoren fördern weiter die ganze Luftmenge
        Assert.Equal(ohne.FanEnergy_kWhPerA, mit.FanEnergy_kWhPerA, 9);

        Assert.Contains("Umluft 50 %", mit.WrgTargetRemark);
        Assert.Contains("2500 m³/h Aussenluft", mit.WrgTargetRemark);
        Assert.DoesNotContain("Umluft", ohne.WrgTargetRemark);
    }

    [Fact]
    public void BuildReport_Recirculation_LimitsTheRecoveryRate_ByTheAirThroughTheExchanger()
    {
        // 5000 / 4000 m³/h mit 50 % Umluft: 2500 m³/h Aussenluft, 1500 m³/h Fortluft → höchstens 60 %.
        var r = EnergyCalc.BuildReport(
            new FanSide(5000, 500, 60), new FanSide(4000, 400, 60),
            75, "Plattentauscher", 3400, 8760, recirculatedShare: 0.5);

        Assert.Equal(60.0, r.WrgEfficiencyUsedPercent, 9);
        // 2500/3600 · 1.2 · 1.006 · 3400 · 24 · 0.60
        Assert.Equal(2500.0 / 3600.0 * 1.2 * 1.006 * 3400 * 24 * 0.60, r.HeatingEnergySaved_kWhPerA, 6);
        Assert.Contains("1500 m³/h Fortluft", r.WrgTargetRemark);
        Assert.Contains("erreichbar: 60 %", r.WrgTargetRemark);
    }

    [Fact]
    public void BuildReport_AllExtractAirRecirculated_RecoversNothing()
    {
        var r = EnergyCalc.BuildReport(
            new FanSide(5000, 500, 60), new FanSide(2000, 400, 60),
            75, "Plattentauscher", 3400, 8760, recirculatedShare: 0.5);

        Assert.Equal(0.0, r.HeatingEnergySaved_kWhPerA, 9);
        Assert.Contains("keine Fortluft", r.WrgTargetRemark);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(-0.3)]
    public void BuildReport_InvalidShare_CountsAsNoRecirculation(double anteil)
    {
        var seite = new FanSide(5000, 500, 60);
        var ohne = EnergyCalc.BuildReport(seite, seite, 75, "Plattentauscher", 3400, 8760);
        var r = EnergyCalc.BuildReport(seite, seite, 75, "Plattentauscher", 3400, 8760, recirculatedShare: anteil);

        Assert.Equal(ohne.HeatingEnergySaved_kWhPerA, r.HeatingEnergySaved_kWhPerA, 9);
    }

    [Fact]
    public void Energy_TakesTheRecirculationOfTheHeatingSeason_WhateverSeasonIsShown()
    {
        // Umluft nur im Winter in Betrieb. Die Jahres-Wärmerückgewinnung gilt für die Heizzeit –
        // sie darf sich nicht ändern, wenn am Schirm auf Sommer umgeschaltet wird.
        var a = Bauen(5000, 5000, umluftPct: "50", mischboxWinter: true, mischboxSommer: false, wrg: true);
        a.Vm.EnergyReport.Heizgradtage = 3400;
        a.Vm.EnergyReport.Recalc();
        var imWinter = a.Vm.EnergyReport.HeatingEnergySaved;

        a.Vm.UseWinter = false;
        a.Vm.Recalculate();
        a.Vm.EnergyReport.Recalc();

        Assert.True(imWinter > 0);
        Assert.Equal(imWinter, a.Vm.EnergyReport.HeatingEnergySaved, 6);

        // und sie entspricht der halben Aussenluftmenge
        var ohneUmluft = Bauen(5000, 5000, umluftPct: "0", wrg: true);
        ohneUmluft.Vm.EnergyReport.Heizgradtage = 3400;
        ohneUmluft.Vm.EnergyReport.Recalc();
        Assert.Equal(ohneUmluft.Vm.EnergyReport.HeatingEnergySaved / 2.0, imWinter, 6);
    }
}
