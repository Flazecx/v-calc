using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Schema;
using Lueftungstool.Wpf.ViewModels;
using Psy = Lueftungstool.Core.Psychrometrics.Psychrometrics;

namespace Lueftungstool.Tests;

/// <summary>
/// Luftwege einer Anlage: Eine reine Abluft- oder Zuluftanlage rechnet nur ihre eine
/// Luftseite, und zwar in der Reihenfolge, in der die Luft die Apparate durchströmt.
/// Der Druckverlust eines Apparats zählt auch, wenn er saisonal ausser Betrieb ist, der
/// Ventilator erwärmt die Luft mit dem Gesamtdruck seiner Luftseite, und der Bericht
/// rechnet mit dem Volumenstrom des jeweiligen Mediums.
/// </summary>
public class AnlagenLuftwegeTests
{
    private const double HoeheM = 400;

    // ── Hilfen ───────────────────────────────────────────────────────────

    private static SchemaViewModel NewPlant(AnlagenArt art = AnlagenArt.ZuUndAbluft)
    {
        var vm = new SchemaViewModel();
        vm.WrgEnabled = false;
        Assert.True(vm.ApplyAnlagenArt(art));
        vm.Anlagenhoehe_m = HoeheM;
        vm.Volumenstrom_m3h = 3000;
        vm.UseWinter = true;

        if (vm.HasSupplyAir) vm.StartAussenluft = Psy.StateFromTRh(-8, 80, HoeheM);
        if (vm.HasExhaustAir) vm.StartAbluft = Psy.StateFromTRh(22, 40, HoeheM);
        return vm;
    }

    private static DeviceViewModel Device(SchemaViewModel vm, int id, Medium medium, ApparatTyp typ, double x, string? dpPa = null)
    {
        var dev = new DeviceViewModel(id, medium, $"{typ} {id}", x, 0)
        {
            Typ = typ,
            Width = 40,
            Height = 40,
            IncludePressure = true,
            ActiveSummer = true,
            ActiveWinter = true,
        };
        if (dpPa != null) dev.Params["dp_Pa"] = dpPa;
        if (typ == ApparatTyp.Ventilator) dev.Params["eta"] = "60";
        vm.Devices.Add(dev);
        return dev;
    }

    private static DeviceViewModel Heater(SchemaViewModel vm, int id, Medium medium, double x, string tOut, string? dpPa = null)
    {
        var dev = Device(vm, id, medium, ApparatTyp.Lufterhitzer, x, dpPa);
        dev.Params["t_out"] = tOut;
        return dev;
    }

    private static void FillDuct(DuctSegmentViewModel row)
    {
        row.ItemType = DuctItemType.Kanal;
        row.WidthM = 0.5;
        row.HeightM = 0.3;
        row.LengthM = 25;
        row.ZetaSum = 3;
    }

    private static double TempRise(DeviceViewModel dev)
        => dev.OutletState!.Value.T_C - dev.InletState!.Value.T_C;

    private static double PowerInText(string text)
    {
        var m = Regex.Match(text, @"Q=([\d.,]+) kW");
        Assert.True(m.Success, $"keine Leistung in «{text}»");
        return double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
    }

    private static double ReportValue(SchemaViewModel vm, DeviceViewModel dev, string fieldId)
    {
        var snap = ReportContextFactory.BuildApparatedatenSnapshot(vm, vm.UseWinter);
        var value = snap.Medien.SelectMany(m => m.Apparate)
            .Single(a => a.Id == dev.Id.ToString())
            .CalculatedValues.Single(v => v.FieldId == fieldId);
        return double.Parse(value.FormattedValue.Replace(',', '.'), CultureInfo.InvariantCulture);
    }

    // ── Luftrichtung ─────────────────────────────────────────────────────

    [Fact]
    public void ZuUndAbluft_AirFlowsAsDrawn()
    {
        var vm = NewPlant();

        Assert.True(vm.FlowsLeftToRight(Medium.Aussenluft));     // von aussen zum Gerät
        Assert.True(vm.FlowsLeftToRight(Medium.Zuluft));         // vom Gerät in den Raum
        Assert.False(vm.FlowsLeftToRight(Medium.Abluft));        // aus dem Raum zum Gerät
        Assert.False(vm.FlowsLeftToRight(Medium.Fortluft));      // vom Gerät nach aussen
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void ZuUndAbluft_WithHeatRecovery_AirFlowsAsDrawn(WrgTyp typ)
    {
        var vm = NewPlant();
        vm.WrgEnabled = true;
        vm.SelectedWrgTyp = typ;

        Assert.True(vm.FlowsLeftToRight(Medium.Aussenluft));
        Assert.True(vm.FlowsLeftToRight(Medium.Zuluft));
        Assert.False(vm.FlowsLeftToRight(Medium.Abluft));
        Assert.False(vm.FlowsLeftToRight(Medium.Fortluft));
    }

    [Fact]
    public void NurAbluft_AirFlowsFromTheRoomOnTheLeftToTheOutletOnTheRight()
    {
        var vm = NewPlant(AnlagenArt.NurAbluft);

        Assert.True(vm.FlowsLeftToRight(Medium.Abluft));
        Assert.True(vm.FlowsLeftToRight(Medium.Fortluft));
    }

    [Fact]
    public void NurAbluft_DevicesAreCalculatedInTheOrderTheAirPassesThem()
    {
        var vm = NewPlant(AnlagenArt.NurAbluft);
        var first = Heater(vm, 1, Medium.Abluft, 100, "25");       // links: zuerst durchströmt
        var second = Heater(vm, 2, Medium.Abluft, 400, "30");
        var inFortluft = Device(vm, 3, Medium.Fortluft, ApparatTyp.Filter, 900, "50");

        vm.Recalculate();

        Assert.Equal(22.0, first.InletState!.Value.T_C, 3);        // Raumluft
        Assert.Equal(25.0, first.OutletState!.Value.T_C, 3);
        Assert.Equal(25.0, second.InletState!.Value.T_C, 3);       // übernimmt vom ersten
        Assert.Equal(30.0, second.OutletState!.Value.T_C, 3);
        Assert.Equal(30.0, inFortluft.InletState!.Value.T_C, 3);   // Fortluft schliesst an die Abluft an

        Assert.Equal(new[] { 1, 2 }, vm.DevicesInFlowOrder(Medium.Abluft).Select(d => d.Id));
    }

    [Fact]
    public void NurZuluft_DevicesAreCalculatedInTheOrderTheAirPassesThem()
    {
        var vm = NewPlant(AnlagenArt.NurZuluft);
        var inAussenluft = Device(vm, 1, Medium.Aussenluft, ApparatTyp.Filter, 200, "80");
        var first = Heater(vm, 2, Medium.Zuluft, 700, "15");
        var second = Heater(vm, 3, Medium.Zuluft, 1000, "20");

        vm.Recalculate();

        Assert.Equal(-8.0, inAussenluft.InletState!.Value.T_C, 3);
        Assert.Equal(-8.0, first.InletState!.Value.T_C, 3);
        Assert.Equal(15.0, second.InletState!.Value.T_C, 3);
        Assert.Equal(20.0, second.OutletState!.Value.T_C, 3);
    }

    // ── Nur die vorhandene Luftseite ───────────────────────────────────

    [Fact]
    public void NurAbluft_HasNoSupplySide()
    {
        var vm = NewPlant(AnlagenArt.NurAbluft);
        FillDuct(vm.DuctLoss.SupplySegments[0]);                   // Eingaben einer früheren Zuluftseite
        FillDuct(vm.DuctLoss.ExhaustSegments[0]);
        Device(vm, 1, Medium.Abluft, ApparatTyp.Filter, 200, "60");
        var fan = Device(vm, 2, Medium.Fortluft, ApparatTyp.Ventilator, 900);

        vm.Recalculate();                                          // ohne Aussenluftzustand

        Assert.False(vm.HasSupplyAir);
        Assert.True(vm.HasExhaustAir);
        Assert.False(vm.DuctLoss.HasSupply);
        Assert.False(vm.DuctLoss.HasWrg);

        Assert.Equal(0.0, vm.DuctLoss.TotalSupplyPa, 9);
        Assert.Equal(0.0, vm.DuctLoss.NetworkSupplyPa, 9);
        Assert.True(vm.DuctLoss.TotalExhaustPa > 60);
        Assert.Equal(vm.DuctLoss.TotalExhaustPa, fan.RequiredDpPa, 6);
        Assert.NotNull(fan.OutletState);

        Assert.Equal(new[] { "FOL", "ABL" }, vm.SoundMedia);
        Assert.Contains(vm.SelectedSoundMedium, vm.SoundMedia);
        Assert.All(vm.HxSeries, s => Assert.True(s.Medium is Medium.Abluft or Medium.Fortluft));
        Assert.StartsWith("Abluft", vm.SelectedPressureProfileName);
        Assert.NotEmpty(vm.SelectedPressureProfile);
    }

    [Fact]
    public void NurZuluft_HasNoExhaustSide()
    {
        var vm = NewPlant(AnlagenArt.NurZuluft);
        FillDuct(vm.DuctLoss.SupplySegments[0]);
        FillDuct(vm.DuctLoss.ExhaustSegments[0]);
        Device(vm, 1, Medium.Aussenluft, ApparatTyp.Filter, 200, "100");
        var fan = Device(vm, 2, Medium.Zuluft, ApparatTyp.Ventilator, 900);

        vm.Recalculate();                                          // ohne Abluftzustand

        Assert.True(vm.HasSupplyAir);
        Assert.False(vm.HasExhaustAir);
        Assert.False(vm.DuctLoss.HasExhaust);

        Assert.Equal(0.0, vm.DuctLoss.TotalExhaustPa, 9);
        Assert.True(vm.DuctLoss.TotalSupplyPa > 100);
        Assert.Equal(vm.DuctLoss.TotalSupplyPa, fan.RequiredDpPa, 6);

        Assert.Equal(new[] { "AUL", "ZUL" }, vm.SoundMedia);
        Assert.All(vm.HxSeries, s => Assert.True(s.Medium is Medium.Aussenluft or Medium.Zuluft));
        Assert.StartsWith("Zuluft", vm.SelectedPressureProfileName);
    }

    [Fact]
    public void NurAbluft_ReportListsOnlyTheExhaustSide()
    {
        var vm = NewPlant(AnlagenArt.NurAbluft);
        FillDuct(vm.DuctLoss.SupplySegments[0]);
        FillDuct(vm.DuctLoss.ExhaustSegments[0]);
        Device(vm, 1, Medium.Fortluft, ApparatTyp.Ventilator, 900);
        vm.Recalculate();

        var duct = ReportContextFactory.BuildDuctLossSnapshot(vm);
        var sound = vm.BuildSoundReportSnapshot();

        Assert.Empty(duct.Supply);
        Assert.NotEmpty(duct.Exhaust);
        Assert.Equal(0.0, duct.TotalSupplyPa, 9);
        Assert.All(sound.Media, m => Assert.True(m.Medium is Medium.Abluft or Medium.Fortluft));
    }

    [Fact]
    public void WrgPressureLoss_CountsOnlyWithBothAirSides()
    {
        var vm = NewPlant();
        vm.WrgEnabled = true;
        vm.DuctLoss.WrgDpPa = 150;
        vm.Recalculate();
        var withBoth = vm.DuctLoss.TotalExhaustPa;

        var exhaustOnly = NewPlant(AnlagenArt.NurAbluft);
        exhaustOnly.DuctLoss.WrgDpPa = 150;
        exhaustOnly.Recalculate();

        Assert.Equal(150.0, withBoth, 6);
        Assert.Equal(0.0, exhaustOnly.DuctLoss.TotalExhaustPa, 6);
    }

    [Fact]
    public void WrgPressureLoss_CountsOnlyWhileTheRecoveryIsSwitchedOn()
    {
        // Zu- und Abluftanlage: Mit WRG zählt ihr Druckverlust auf beiden Luftseiten. Wird die
        // WRG ausgeschaltet, darf der einmal eingetragene Wert nicht stehen bleiben und den
        // Ventilatoren weiter angerechnet werden. Die Eingabe selbst bleibt erhalten.
        var vm = NewPlant();
        vm.WrgEnabled = true;
        vm.DuctLoss.WrgDpPa = 150;
        var zulFan = Device(vm, 1, Medium.Zuluft, ApparatTyp.Ventilator, 900);
        var folFan = Device(vm, 2, Medium.Fortluft, ApparatTyp.Ventilator, 900);
        vm.Recalculate();

        Assert.True(vm.DuctLoss.HasWrg);
        Assert.Equal(150.0, vm.DuctLoss.TotalSupplyPa, 6);
        Assert.Equal(150.0, vm.DuctLoss.TotalExhaustPa, 6);
        Assert.Equal(150.0, zulFan.RequiredDpPa, 6);

        vm.WrgEnabled = false;
        vm.Recalculate();

        Assert.False(vm.DuctLoss.HasWrg);
        Assert.Equal(0.0, vm.DuctLoss.TotalSupplyPa, 6);
        Assert.Equal(0.0, vm.DuctLoss.TotalExhaustPa, 6);
        Assert.Equal(0.0, zulFan.RequiredDpPa, 6);
        Assert.Equal(0.0, folFan.RequiredDpPa, 6);
        Assert.Equal(150.0, vm.DuctLoss.WrgDpPa, 9);               // Eingabe bleibt gespeichert

        vm.WrgEnabled = true;
        vm.Recalculate();

        Assert.Equal(150.0, vm.DuctLoss.TotalSupplyPa, 6);
    }

    [Fact]
    public void BackToZuUndAbluft_BringsTheSupplySideBack()
    {
        var vm = NewPlant(AnlagenArt.NurAbluft);
        FillDuct(vm.DuctLoss.SupplySegments[0]);
        vm.Recalculate();
        Assert.Equal(0.0, vm.DuctLoss.TotalSupplyPa, 9);

        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));
        vm.StartAussenluft = Psy.StateFromTRh(-8, 80, HoeheM);
        vm.Recalculate();

        Assert.True(vm.DuctLoss.HasSupply);
        Assert.True(vm.DuctLoss.TotalSupplyPa > 0);                // Eingaben waren nur ausgeblendet
        Assert.Equal(new[] { "AUL", "FOL", "ZUL", "ABL" }, vm.SoundMedia);
    }

    [Fact]
    public void SavedExhaustOnlyPlant_LoadsWithOneAirSide()
    {
        var vm = NewPlant(AnlagenArt.NurAbluft);
        FillDuct(vm.DuctLoss.ExhaustSegments[0]);
        Device(vm, 1, Medium.Fortluft, ApparatTyp.Ventilator, 900);
        vm.Recalculate();

        var loaded = new SchemaViewModel();
        loaded.ApplySchemaDto(vm.ToSchemaDto());
        loaded.Anlagenhoehe_m = HoeheM;                            // Höhe und Volumenstrom kommen aus dem Projekt
        loaded.Volumenstrom_m3h = 3000;
        loaded.StartAbluft = Psy.StateFromTRh(22, 40, HoeheM);
        loaded.Recalculate();

        Assert.Equal(AnlagenArt.NurAbluft, loaded.AnlagenArt);
        Assert.False(loaded.DuctLoss.HasSupply);
        Assert.Equal(new[] { "FOL", "ABL" }, loaded.SoundMedia);
        Assert.Contains(loaded.SelectedSoundMedium, loaded.SoundMedia);
        Assert.Equal(vm.DuctLoss.TotalExhaustPa, loaded.DuctLoss.TotalExhaustPa, 6);
    }

    // ── Saisonal ausser Betrieb: Druckverlust bleibt ───────────────────

    [Fact]
    public void SeasonallyInactiveHeater_KeepsItsPressureLoss()
    {
        var vm = NewPlant();
        FillDuct(vm.DuctLoss.SupplySegments[0]);
        Device(vm, 1, Medium.Aussenluft, ApparatTyp.Filter, 200, "100");
        var heater = Heater(vm, 2, Medium.Zuluft, 900, "20", dpPa: "40");
        heater.ActiveSummer = false;                               // nur im Winter in Betrieb
        var fan = Device(vm, 3, Medium.Zuluft, ApparatTyp.Ventilator, 1000);

        vm.Recalculate();
        var totalWinter = vm.DuctLoss.TotalSupplyPa;
        var fanWinter = fan.RequiredDpPa;
        Assert.Equal(20.0, heater.OutletState!.Value.T_C, 3);

        vm.UseWinter = false;
        vm.StartAussenluft = Psy.StateFromTRh(30, 45, HoeheM);
        vm.Recalculate();

        Assert.Equal(totalWinter, vm.DuctLoss.TotalSupplyPa, 6);   // der Apparat sitzt weiter im Luftstrom
        Assert.Equal(fanWinter, fan.RequiredDpPa, 6);
        Assert.Equal(140.0, vm.DuctLoss.DeviceSupplyPa, 6);
        Assert.Equal(40.0, vm.SumLossZul_Pa, 6);

        Assert.StartsWith("OFF (Sommer)", heater.StatusText);
        Assert.Equal(heater.InletState!.Value.T_C, heater.OutletState!.Value.T_C, 9);   // Luft geht unverändert durch
        Assert.Equal(30.0, heater.OutletState!.Value.T_C, 3);
    }

    [Fact]
    public void ExcludedFromPressure_StillDropsOut()
    {
        var vm = NewPlant();
        var filter = Device(vm, 1, Medium.Aussenluft, ApparatTyp.Filter, 200, "100");
        filter.IncludePressure = false;                            // ausdrücklich abgewählt

        vm.Recalculate();

        Assert.Equal(0.0, vm.DuctLoss.DeviceSupplyPa, 6);
        Assert.Equal(0.0, vm.SumLossAul_Pa, 6);
    }

    // ── Ventilatorwärme ─────────────────────────────────────────────────

    private static (SchemaViewModel vm, DeviceViewModel fan) FanPlant()
    {
        var vm = NewPlant();
        FillDuct(vm.DuctLoss.SupplySegments[0]);
        Device(vm, 1, Medium.Aussenluft, ApparatTyp.Filter, 200, "100");
        var fan = Device(vm, 2, Medium.Zuluft, ApparatTyp.Ventilator, 1000);
        vm.Recalculate();
        return (vm, fan);
    }

    [Fact]
    public void Fan_WarmsTheAirWithTheTotalPressureOfItsAirSide()
    {
        var (vm, fan) = FanPlant();

        var total = vm.DuctLoss.TotalSupplyPa;
        var expected = total / (new PlantAir(HoeheM).DensityKgM3 * 1006.0 * 0.60);

        Assert.True(total > 100);
        Assert.Equal(total, fan.RequiredDpPa, 6);
        Assert.Equal(expected, TempRise(fan), 3);
        Assert.Equal(DeviceEngine.FanTemperatureRise_K(total, 60, HoeheM), TempRise(fan), 3);
        Assert.Equal(fan.InletState!.Value.X_gPerKg, fan.OutletState!.Value.X_gPerKg, 6);   // nur fühlbare Wärme
        Assert.Contains("Ventilatorwärme", fan.StatusText);
    }

    [Fact]
    public void Fan_HeatFollowsThePressureTab()
    {
        var (vm, fan) = FanPlant();
        var before = TempRise(fan);
        var totalBefore = vm.DuctLoss.TotalSupplyPa;

        vm.DuctLoss.SupplySegments.First(r => !r.IsAutoFromSchema).LengthM = 80;    // ohne erneutes Rechnen von Hand

        Assert.True(vm.DuctLoss.TotalSupplyPa > totalBefore);
        Assert.Equal(vm.DuctLoss.TotalSupplyPa, fan.RequiredDpPa, 6);
        Assert.Equal(before * vm.DuctLoss.TotalSupplyPa / totalBefore, TempRise(fan), 3);
    }

    [Fact]
    public void Fan_HeatFollowsTheEfficiency()
    {
        var (vm, fan) = FanPlant();
        var at60 = TempRise(fan);

        fan.Params["eta"] = "80";
        vm.Recalculate();

        Assert.Equal(at60 * 60.0 / 80.0, TempRise(fan), 3);
    }

    [Fact]
    public void Fan_HeatCanBeNeglected()
    {
        var (vm, fan) = FanPlant();
        var total = vm.DuctLoss.TotalSupplyPa;

        fan.Params[VentilatorWaerme.ParamKey] = VentilatorWaerme.Vernachlaessigen;
        vm.Recalculate();

        Assert.Equal(0.0, TempRise(fan), 9);
        Assert.DoesNotContain("Ventilatorwärme", fan.StatusText);
        Assert.Equal(total, vm.DuctLoss.TotalSupplyPa, 6);         // der Druck bleibt
        Assert.Equal(total, fan.RequiredDpPa, 6);
    }

    [Fact]
    public void Fan_HeatIsAPointInTheHxDiagram()
    {
        var (vm, fan) = FanPlant();

        var zul = vm.HxSeries.Single(s => s.Medium == Medium.Zuluft);
        var punkt = Assert.Single(zul.Points, p => p.DeviceId == fan.Id);

        // Die Linie endet beim Zustand, mit dem danach weitergerechnet wird
        Assert.Equal(fan.OutletState!.Value.T_C, punkt.T_C, 9);
        Assert.Equal(fan.OutletState!.Value.T_C, zul.Points[^1].T_C, 9);
        Assert.False(vm.IsHxEditableDevice(fan.Id));      // kein Punkt zum Ziehen
    }

    [Fact]
    public void Fan_WithoutHeat_IsNoPointInTheHxDiagram()
    {
        var (vm, fan) = FanPlant();
        fan.Params[VentilatorWaerme.ParamKey] = VentilatorWaerme.Vernachlaessigen;
        vm.Recalculate();

        var zul = vm.HxSeries.Single(s => s.Medium == Medium.Zuluft);
        Assert.DoesNotContain(zul.Points, p => p.DeviceId == fan.Id);
    }

    [Fact]
    public void Fan_DevicesBehindItStartWithTheWarmerAir()
    {
        var vm = NewPlant();
        FillDuct(vm.DuctLoss.SupplySegments[0]);
        var fan = Device(vm, 1, Medium.Zuluft, ApparatTyp.Ventilator, 850);
        var heater = Heater(vm, 2, Medium.Zuluft, 1000, "20");
        vm.Recalculate();

        Assert.True(TempRise(fan) > 0.05);
        Assert.Equal(fan.OutletState!.Value.T_C, heater.InletState!.Value.T_C, 6);

        // Der Erhitzer muss um die Ventilatorwärme weniger leisten
        var dh = heater.OutletState!.Value.H_kJPerKg - heater.InletState!.Value.H_kJPerKg;
        Assert.Equal(3000 / 3600.0 * new PlantAir(HoeheM).DensityKgM3 * dh, PowerInText(heater.StatusText), 1);
    }

    [Fact]
    public void TwoFansInSeries_ShareThePressureAndTheHeat()
    {
        var vm = NewPlant();
        FillDuct(vm.DuctLoss.SupplySegments[0]);
        Device(vm, 1, Medium.Aussenluft, ApparatTyp.Filter, 200, "100");
        var fanA = Device(vm, 2, Medium.Aussenluft, ApparatTyp.Ventilator, 400);
        var fanB = Device(vm, 3, Medium.Zuluft, ApparatTyp.Ventilator, 1000);
        vm.Recalculate();

        var total = vm.DuctLoss.TotalSupplyPa;

        Assert.Equal(total / 2, fanA.RequiredDpPa, 6);
        Assert.Equal(total / 2, fanB.RequiredDpPa, 6);
        Assert.Equal(TempRise(fanA), TempRise(fanB), 6);
        Assert.Equal(DeviceEngine.FanTemperatureRise_K(total, 60, HoeheM), TempRise(fanA) + TempRise(fanB), 3);
    }

    [Fact]
    public void InactiveFan_GivesNeitherPressureNorHeat()
    {
        var (vm, fan) = FanPlant();
        fan.ActiveWinter = false;

        vm.Recalculate();

        Assert.Equal(0.0, fan.RequiredDpPa, 9);
        Assert.Equal(0.0, TempRise(fan), 9);
        Assert.True(vm.DuctLoss.TotalSupplyPa > 100);              // der Bedarf bleibt ausgewiesen
    }

    [Fact]
    public void Report_ShowsTheFanHeat()
    {
        var (vm, fan) = FanPlant();

        Assert.Equal(TempRise(fan), ReportValue(vm, fan, "fan_heat_K"), 1);
    }

    // ── Bericht: Volumenstrom des Mediums ──────────────────────────────

    [Fact]
    public void Report_CalculatesThePowerWithTheVolumeFlowOfTheMedium()
    {
        var vm = NewPlant();
        vm.SupplyVdot_m3h = 2000;
        vm.ExtractVdot_m3h = 1200;
        var supplyHeater = Heater(vm, 1, Medium.Zuluft, 900, "20");
        var exhaustHeater = Heater(vm, 2, Medium.Abluft, 1000, "30");
        vm.Recalculate();

        var rho = new PlantAir(HoeheM).DensityKgM3;
        var dhSupply = supplyHeater.OutletState!.Value.H_kJPerKg - supplyHeater.InletState!.Value.H_kJPerKg;
        var dhExhaust = exhaustHeater.OutletState!.Value.H_kJPerKg - exhaustHeater.InletState!.Value.H_kJPerKg;

        Assert.Equal(2000 / 3600.0 * rho * dhSupply, ReportValue(vm, supplyHeater, "air_power_kW"), 1);
        Assert.Equal(1200 / 3600.0 * rho * dhExhaust, ReportValue(vm, exhaustHeater, "air_power_kW"), 1);

        // Bericht und Bildschirm zeigen dieselbe Zahl
        Assert.Equal(PowerInText(supplyHeater.StatusText), ReportValue(vm, supplyHeater, "air_power_kW"), 1);
        Assert.Equal(PowerInText(exhaustHeater.StatusText), ReportValue(vm, exhaustHeater, "air_power_kW"), 1);
    }

    [Fact]
    public void Report_FallsBackToThePlantVolumeFlow()
    {
        var vm = NewPlant();                                       // 3000 m³/h, keine getrennten Werte
        var heater = Heater(vm, 1, Medium.Zuluft, 900, "20");
        vm.Recalculate();

        var dh = heater.OutletState!.Value.H_kJPerKg - heater.InletState!.Value.H_kJPerKg;

        Assert.Equal(3000 / 3600.0 * new PlantAir(HoeheM).DensityKgM3 * dh, ReportValue(vm, heater, "air_power_kW"), 1);
    }

    [Fact]
    public void Report_ListsTheDevicesInTheOrderTheAirPassesThem()
    {
        var vm = NewPlant();
        Device(vm, 1, Medium.Abluft, ApparatTyp.Filter, 850, "60");        // näher am Gerät: zuletzt durchströmt
        Device(vm, 2, Medium.Abluft, ApparatTyp.Schalldaempfer, 1100, "30");
        vm.Recalculate();

        var snap = ReportContextFactory.BuildApparatedatenSnapshot(vm, vm.UseWinter);
        var abluft = snap.Medien.Single(m => m.MediumCode == "ABL");

        Assert.Equal(new[] { "2", "1" }, abluft.Apparate.Select(a => a.Id));
    }

    // ── Abgleich der Raumanschlüsse ─────────────────────────────────────

    private static HydraulicBranchResult Branch(SchemaViewModel vm, string room)
        => vm.HydraulicBranches.Single(b => b.RoomName == room);

    private static void Link(SchemaViewModel vm, Medium medium, double x, string room)
        => vm.RoomLinks.Add(new RoomLinkViewModel(room) { Medium = medium, X = x, DisplayName = room });

    /// <summary>
    /// Zwei Apparate im Strang (30 Pa nahe am Gerät, 60 Pa weiter weg) und zwei Räume: der
    /// nahe schliesst zwischen den Apparaten an, der ferne hinter beiden.
    /// </summary>
    [Theory]
    [InlineData(AnlagenArt.ZuUndAbluft, Medium.Zuluft, 850, 1000, 920, 1150)]     // Gerät links
    [InlineData(AnlagenArt.ZuUndAbluft, Medium.Abluft, 850, 1000, 920, 1150)]     // Gerät links, Luft strömt zurück
    [InlineData(AnlagenArt.NurZuluft, Medium.Zuluft, 700, 900, 800, 1100)]        // Gerät links
    [InlineData(AnlagenArt.NurAbluft, Medium.Abluft, 500, 300, 380, 100)]         // Gerät rechts
    public void RoomBalance_CountsTheDevicesBetweenRoomAndUnit(
        AnlagenArt art, Medium medium, double xNearUnit, double xFar, double xRoomNear, double xRoomFar)
    {
        var vm = NewPlant(art);
        Device(vm, 1, medium, ApparatTyp.Schalldaempfer, xNearUnit, "30");
        Device(vm, 2, medium, ApparatTyp.Filter, xFar, "60");
        Link(vm, medium, xRoomNear, "nah");
        Link(vm, medium, xRoomFar, "fern");

        vm.Recalculate();

        // Die Luft des nahen Raums geht nur durch den Apparat zwischen ihm und dem Gerät
        Assert.Equal(30.0, Branch(vm, "nah").DpStrang_Pa, 6);
        Assert.Equal(90.0, Branch(vm, "fern").DpStrang_Pa, 6);

        // Der ferne Raum ist massgebend, der nahe wird um die Differenz gedrosselt
        Assert.True(Branch(vm, "fern").IsCritical);
        Assert.False(Branch(vm, "nah").IsCritical);
        Assert.Equal(60.0, Branch(vm, "nah").DpVentil_Pa, 6);
        Assert.Equal(0.0, Branch(vm, "fern").DpVentil_Pa, 6);
    }
}
