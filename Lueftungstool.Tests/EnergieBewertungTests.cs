using System.Linq;
using Lueftungstool.Core.Energy;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using Psy = Lueftungstool.Core.Psychrometrics.Psychrometrics;

namespace Lueftungstool.Tests;

/// <summary>
/// Energetische Bewertung: Sie rechnet bei jeder Neuberechnung der Anlage und bei jeder
/// Änderung im Druckverlust-Tab von selbst mit, und jeder Ventilator fördert den
/// Volumenstrom seiner Luftseite.
/// </summary>
public class EnergieBewertungTests
{
    // η = 0.65 · 0.90 (Vorgabe im Energie-Tab)
    private const double Eta = 0.65 * 0.90;

    // Anlage: Gesamtwirkungsgrad vom Ventilator im Schema (Hilfsfunktion Device: 60 %)
    private const double EtaAnlage = 0.60;

    // ── Rechenkern ───────────────────────────────────────────────────────

    [Fact]
    public void BuildReport_EachFanMovesTheVolumeFlowOfItsAirSide()
    {
        var report = EnergyCalc.BuildReport(5000, 600, 500, 75, "Plattentauscher", 3400, 65, 90, 6000,
            vdotExhaustM3h: 3000);

        // P = V̇ · Δp / η je Ventilator
        var pSupplyW = 5000 / 3600.0 * 600 / Eta;
        var pExhaustW = 3000 / 3600.0 * 500 / Eta;

        Assert.Equal((pSupplyW + pExhaustW) * 6000 / 1000.0, report.FanEnergy_kWhPerA, 6);

        // SFP je Ventilator hängt nur von Druck und Wirkungsgrad ab
        Assert.Equal(600 / Eta, report.SfpSupply_WPerM3s, 6);
        Assert.Equal(500 / Eta, report.SfpExhaust_WPerM3s, 6);

        // Anlagenkennwert: Leistung beider Ventilatoren je grösserem Volumenstrom
        Assert.Equal((pSupplyW + pExhaustW) / (5000 / 3600.0), report.SfpValue_WPerM3s, 6);
    }

    [Fact]
    public void BuildReport_EqualVolumeFlows_GiveTheSameAsBefore()
    {
        var oneFlow = EnergyCalc.BuildReport(5000, 600, 500, 75, "Plattentauscher", 3400, 65, 90, 6000);
        var twoFlows = EnergyCalc.BuildReport(5000, 600, 500, 75, "Plattentauscher", 3400, 65, 90, 6000,
            vdotExhaustM3h: 5000);

        Assert.Equal(oneFlow.FanEnergy_kWhPerA, twoFlows.FanEnergy_kWhPerA, 6);
        Assert.Equal(oneFlow.HeatingEnergySaved_kWhPerA, twoFlows.HeatingEnergySaved_kWhPerA, 6);
        Assert.Equal(oneFlow.SfpSupply_WPerM3s + oneFlow.SfpExhaust_WPerM3s, twoFlows.SfpValue_WPerM3s, 6);

        // Ventilatorenergie = V̇ · (Δp Zuluft + Δp Abluft) / η · h
        Assert.Equal(5000 / 3600.0 * 1100 / Eta * 6000 / 1000.0, oneFlow.FanEnergy_kWhPerA, 6);
    }

    // Die Rückwärmzahl gilt für die Zuluftseite (wie im Schema): Einsparung = Zuluft × Rückwärmzahl.
    // Begrenzt ist sie durch das, was die Abluft hergibt: Zuluft × Rückwärmzahl ≤ Abluft × 100 %.
    [Theory]
    [InlineData(5000, 4000, 75.0)]   // 75 % ≤ 4000/5000 = 80 % → erreichbar
    [InlineData(3000, 5000, 75.0)]   // mehr Abluft als Zuluft → erreichbar
    [InlineData(5000, 3000, 60.0)]   // 75 % > 3000/5000 = 60 % → auf 60 % begrenzt
    public void BuildReport_HeatRecovery_FollowsTheSupplySide_LimitedByTheExhaustAir(
        double supply, double exhaust, double erreichbar)
    {
        var report = EnergyCalc.BuildReport(supply, 600, 500, 75, "Plattentauscher", 3400, 65, 90, 8760,
            vdotExhaustM3h: exhaust);
        var balanced = EnergyCalc.BuildReport(supply, 600, 500, erreichbar, "Plattentauscher", 3400, 65, 90, 8760);

        Assert.Equal(balanced.HeatingEnergySaved_kWhPerA, report.HeatingEnergySaved_kWhPerA, 6);
        Assert.Equal(erreichbar, report.WrgEfficiencyUsedPercent, 6);
    }

    [Fact]
    public void BuildReport_UnreachableRecoveryRate_IsNamedInTheRemark()
    {
        var begrenzt = EnergyCalc.BuildReport(5000, 600, 500, 75, "Plattentauscher", 3400, 65, 90, 8760,
            vdotExhaustM3h: 3000);
        var erreichbar = EnergyCalc.BuildReport(5000, 600, 500, 75, "Plattentauscher", 3400, 65, 90, 8760,
            vdotExhaustM3h: 4000);

        Assert.Equal(75.0, begrenzt.WrgEfficiencyPercent, 6);          // eingegeben
        Assert.Contains("erreichbar: 60 %", begrenzt.WrgTargetRemark);
        Assert.Contains("3000 m³/h Abluft", begrenzt.WrgTargetRemark);
        Assert.DoesNotContain("erreichbar:", erreichbar.WrgTargetRemark);
    }

    [Fact]
    public void BuildReport_WithoutExhaustSide_HasOnlyTheSupplyFan()
    {
        var report = EnergyCalc.BuildReport(4000, 600, 0, 0, null, 3400, 65, 90, 6000, vdotExhaustM3h: 0);

        Assert.Equal(0.0, report.SfpExhaust_WPerM3s, 9);
        Assert.Equal(report.SfpSupply_WPerM3s, report.SfpValue_WPerM3s, 6);
        Assert.Equal(4000 / 3600.0 * 600 / Eta * 6000 / 1000.0, report.FanEnergy_kWhPerA, 6);
        Assert.Equal(0.0, report.HeatingEnergySaved_kWhPerA, 9);
    }

    // ── Anlage ───────────────────────────────────────────────────────────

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

    /// <summary>
    /// Zu-/Abluftanlage mit WRG (75 %), Filter und Ventilator je Luftseite und je einem
    /// Kanalstück im Druckverlust-Tab.
    /// </summary>
    private static SchemaViewModel Plant(AnlagenArt art = AnlagenArt.ZuUndAbluft)
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(art));
        vm.Anlagenhoehe_m = 400;
        vm.Volumenstrom_m3h = 3000;
        vm.UseWinter = true;
        if (art == AnlagenArt.ZuUndAbluft)
        {
            vm.WrgEnabled = true;
            vm.WrgEpsT_text = "75";
        }

        if (vm.HasSupplyAir)
        {
            vm.StartAussenluft = Psy.StateFromTRh(-8, 80, 400);
            Device(vm, 1, Medium.Aussenluft, ApparatTyp.Filter, 200, "100");
            Device(vm, 2, Medium.Zuluft, ApparatTyp.Ventilator, 1000);
        }

        if (vm.HasExhaustAir)
        {
            vm.StartAbluft = Psy.StateFromTRh(22, 40, 400);
            if (art == AnlagenArt.ZuUndAbluft)
            {
                Device(vm, 3, Medium.Abluft, ApparatTyp.Filter, 1000, "60");
                Device(vm, 4, Medium.Fortluft, ApparatTyp.Ventilator, 300);
            }
            else
            {
                Device(vm, 3, Medium.Abluft, ApparatTyp.Filter, 200, "60");
                Device(vm, 4, Medium.Fortluft, ApparatTyp.Ventilator, 900);
            }
        }

        foreach (var row in new[] { vm.DuctLoss.SupplySegments[0], vm.DuctLoss.ExhaustSegments[0] })
        {
            row.ItemType = DuctItemType.Kanal;
            row.WidthM = 0.5;
            row.HeightM = 0.3;
            row.LengthM = 25;
            row.ZetaSum = 3;
        }

        vm.Recalculate();
        return vm;
    }

    private static double FanEnergy(double vdotM3h, double dpPa, double hours = 6000)
        => vdotM3h / 3600.0 * dpPa / EtaAnlage * hours / 1000.0;

    [Fact]
    public void Energy_IsCalculatedWithEveryRecalculationOfThePlant()
    {
        var vm = Plant();                                           // niemand hat «Berechnen» gedrückt

        var expected = FanEnergy(3000, vm.DuctLoss.TotalSupplyPa) + FanEnergy(3000, vm.DuctLoss.TotalExhaustPa);

        Assert.True(vm.DuctLoss.TotalSupplyPa > 100);
        Assert.Equal(expected, vm.EnergyReport.FanEnergy, 6);
        Assert.True(vm.EnergyReport.HeatingEnergySaved > 0);
        Assert.Equal(75.0, vm.EnergyReport.WrgEfficiency, 6);
    }

    [Fact]
    public void Energy_FollowsThePressureTab()
    {
        var vm = Plant();
        var before = vm.EnergyReport.FanEnergy;

        vm.DuctLoss.SupplySegments.First(r => !r.IsAutoFromSchema).LengthM = 80;

        Assert.True(vm.EnergyReport.FanEnergy > before);
        Assert.Equal(
            FanEnergy(3000, vm.DuctLoss.TotalSupplyPa) + FanEnergy(3000, vm.DuctLoss.TotalExhaustPa),
            vm.EnergyReport.FanEnergy, 6);
    }

    [Fact]
    public void Energy_FollowsTheHeatRecovery()
    {
        var vm = Plant();
        var with75 = vm.EnergyReport.HeatingEnergySaved;

        vm.WrgEpsT_text = "60";

        Assert.Equal(with75 * 60.0 / 75.0, vm.EnergyReport.HeatingEnergySaved, 6);

        vm.WrgEnabled = false;

        Assert.Equal(0.0, vm.EnergyReport.HeatingEnergySaved, 9);
    }

    [Fact]
    public void Energy_FollowsThePlantAltitude()
    {
        var vm = Plant();
        var at400 = vm.EnergyReport.HeatingEnergySaved;

        vm.Anlagenhoehe_m = 1500;

        Assert.True(vm.EnergyReport.HeatingEnergySaved < at400);    // dünnere Luft trägt weniger Wärme
    }

    [Fact]
    public void Energy_EachFanMovesTheVolumeFlowOfItsAirSide()
    {
        var vm = Plant();
        vm.SupplyVdot_m3h = 2000;
        vm.ExtractVdot_m3h = 1200;
        vm.Recalculate();

        var expected = FanEnergy(2000, vm.DuctLoss.TotalSupplyPa) + FanEnergy(1200, vm.DuctLoss.TotalExhaustPa);

        Assert.Equal(expected, vm.EnergyReport.FanEnergy, 6);
        Assert.Contains($"Zuluft {2000:N0} m³/h", vm.EnergyReport.BasisText);
        Assert.Contains($"Abluft {1200:N0} m³/h", vm.EnergyReport.BasisText);
    }

    [Fact]
    public void Energy_FollowsTheVolumeFlowWithoutManualRecalculation()
    {
        var vm = Plant();
        var before = vm.EnergyReport.FanEnergy;

        vm.SupplyVdot_m3h = 4000;                                   // z. B. aus dem Raumbuch

        Assert.True(vm.EnergyReport.FanEnergy > before);
        Assert.Contains($"Zuluft {4000:N0} m³/h", vm.EnergyReport.BasisText);
    }

    [Fact]
    public void Energy_ExhaustOnlyPlant_HasNoSupplyFan()
    {
        var vm = Plant(AnlagenArt.NurAbluft);

        Assert.Equal("–", vm.EnergyReport.SfpSupplyText);
        Assert.NotEqual("–", vm.EnergyReport.SfpExhaustText);
        Assert.Equal(FanEnergy(3000, vm.DuctLoss.TotalExhaustPa), vm.EnergyReport.FanEnergy, 6);
        Assert.Equal(0.0, vm.EnergyReport.HeatingEnergySaved, 9);
        Assert.StartsWith("Zuluft –", vm.EnergyReport.BasisText);
    }

    [Fact]
    public void Energy_StillFollowsItsOwnInputs()
    {
        var vm = Plant();
        var at6000 = vm.EnergyReport.FanEnergy;

        vm.EnergyReport.OperatingHoursPerA = 3000;

        Assert.Equal(at6000 / 2, vm.EnergyReport.FanEnergy, 6);
    }

    [Fact]
    public void Report_CarriesTheBasisOfTheEnergyCalculation()
    {
        var vm = Plant();
        vm.SupplyVdot_m3h = 2000;
        vm.ExtractVdot_m3h = 1200;
        vm.Recalculate();

        var snap = ReportContextFactory.BuildEnergieSnapshot(vm);

        Assert.Equal(vm.EnergyReport.FanEnergy, snap.FanEnergy_kWhPerA, 6);
        Assert.Contains("Zuluft", snap.Basis);
        Assert.Contains("Abluft", snap.Basis);
    }

    // ── Heizgradtage und gespeicherte Eingaben ─────────────

    [Fact]
    public void Energy_HeatRecoverySaving_FollowsTheDegreeDays()
    {
        var vm = Plant();

        vm.EnergyReport.Heizgradtage = 2000;
        var at2000 = vm.EnergyReport.HeatingEnergySaved;

        vm.EnergyReport.Heizgradtage = 4000;

        Assert.True(at2000 > 0);
        Assert.Equal(2 * at2000, vm.EnergyReport.HeatingEnergySaved, 6);
    }

    [Fact]
    public void Energy_NegativeDegreeDays_GiveNoSaving()
    {
        var vm = Plant();

        vm.EnergyReport.Heizgradtage = -500;

        Assert.Equal(0, vm.EnergyReport.HeatingEnergySaved, 6);
    }

    [Fact]
    public void SavedPlant_KeepsTheEnergyInputs()
    {
        var vm = Plant();
        vm.EnergyReport.OperatingHoursPerA = 4200;
        vm.EnergyReport.Heizgradtage = 2900;
        vm.EnergyReport.EtaZuluft.Eingabe = 52;                     // eigener Wert statt Ventilator im Schema

        // über den Text der Projektdatei, damit auch die Feldnamen stimmen
        var json = System.Text.Json.JsonSerializer.Serialize(vm.ToSchemaDto());
        var dto = System.Text.Json.JsonSerializer.Deserialize<Lueftungstool.Wpf.Persistence.SchemaDto>(json)!;

        var loaded = new SchemaViewModel();
        loaded.ApplySchemaDto(dto);

        Assert.Equal(4200, loaded.EnergyReport.OperatingHoursPerA, 6);
        Assert.Equal(2900, loaded.EnergyReport.Heizgradtage, 6);
        Assert.False(loaded.EnergyReport.EtaZuluft.Automatisch);
        Assert.Equal(52, loaded.EnergyReport.EtaZuluft.Wert, 6);
        Assert.True(loaded.EnergyReport.EtaAbluft.Automatisch);     // nicht überschrieben: wird übernommen
    }

    [Fact]
    public void OlderProject_WithoutDegreeDays_StartsWithTheDefault()
    {
        var dto = Plant().ToSchemaDto();
        dto.EnergyHdd_KdPerA = null;                                // Angabe fehlt in älteren Projektdateien

        var loaded = new SchemaViewModel();
        loaded.EnergyReport.Heizgradtage = 1234;
        loaded.ApplySchemaDto(dto);

        Assert.Equal(EnergyReportViewModel.DefaultHeizgradtage, loaded.EnergyReport.Heizgradtage, 6);
    }

    [Fact]
    public void Report_CarriesTheDegreeDays()
    {
        var vm = Plant();
        vm.EnergyReport.Heizgradtage = 3150;

        var snap = ReportContextFactory.BuildEnergieSnapshot(vm);

        Assert.Equal(3150, snap.Hdd_KdPerA, 6);
    }

    // ── Richtwert der Rückwärmzahl: eigene Vorgabe des Anwenders ─────────────

    private static EnergyReportViewModel EnergyVm(double epsT, string wrgTyp, Func<string?, double?> richtwert)
        => new(
            getTotalSupplyPa: () => 400,
            getTotalExhaustPa: () => 350,
            getVdotM3h: () => 2000,
            getWrgEpsT: () => epsT,
            getWrgType: () => wrgTyp,
            getWrgTarget: richtwert);

    [Fact]
    public void WrgTarget_WithoutOwnGuideValue_IsNotJudged()
    {
        var er = EnergyVm(75, "Plattentauscher", _ => null);
        er.Recalc();

        Assert.True(er.WrgPresent);
        Assert.False(er.WrgTargetDefined);
        Assert.False(er.WrgTargetMet);
        Assert.Contains("Kein eigener Richtwert", er.WrgTargetRemarkText);
    }

    [Theory]
    [InlineData(75, 60, true)]
    [InlineData(55, 60, false)]
    public void WrgTarget_OwnGuideValue_IsCompared(double epsT, double richtwert, bool erreicht)
    {
        var er = EnergyVm(epsT, "Plattentauscher", _ => richtwert);
        er.Recalc();

        Assert.True(er.WrgTargetDefined);
        Assert.Equal(erreicht, er.WrgTargetMet);
        Assert.Contains($"Richtwert {richtwert:0} %", er.WrgTargetRemarkText);
    }

    [Fact]
    public void WrgTarget_IsAskedForTheSystemTypeOfThePlant()
    {
        string? gefragt = "–";
        var er = EnergyVm(60, "KVS", typ => { gefragt = typ; return 50; });
        er.Recalc();

        Assert.Equal("KVS", gefragt);
        Assert.True(er.WrgTargetMet);
    }

    [Fact]
    public void Report_WithoutOwnGuideValue_NamesTheEfficiencyButNoVerdict()
    {
        // Ohne eigene Vorgaben (Ausgangszustand) trägt der Bericht kein «erreicht / nicht erreicht»
        var vm = Plant();

        var snap = ReportContextFactory.BuildEnergieSnapshot(vm);

        Assert.False(snap.WrgTargetDefined);
        Assert.False(snap.WrgTargetMet);
    }

    // ── Übernommene Werte: Herkunft sichtbar, durch eigene Werte ersetzbar ───

    [Fact]
    public void TakenOverValues_ComeFromThePlantAndThePressureTab()
    {
        var vm = Plant();
        vm.Recalculate();
        var er = vm.EnergyReport;

        Assert.Equal(vm.DuctLoss.TotalSupplyPa, er.DruckZuluft.Wert);
        Assert.Equal(vm.DuctLoss.TotalExhaustPa, er.DruckAbluft.Wert);
        Assert.Equal(vm.SupplySideVdot_m3h, er.VdotZuluft.Wert);
        Assert.Equal(vm.ExtractSideVdot_m3h, er.VdotAbluft.Wert);
        Assert.Equal(75, er.Rueckwaermzahl.Wert);
        Assert.All(er.Uebergabewerte, u => Assert.True(u.Verfuegbar && u.Automatisch));
        Assert.Equal("", er.EigeneWerteText);
    }

    [Fact]
    public void OwnValue_InTheEnergyEvaluation_LeavesThePressureTabAlone()
    {
        var vm = Plant();
        vm.Recalculate();
        var druck = vm.DuctLoss.TotalSupplyPa;

        vm.EnergyReport.DruckZuluft.Eingabe = druck + 200;
        vm.Recalculate();                                   // Neuberechnung der Anlage überschreibt den eigenen Wert nicht

        Assert.Equal(druck, vm.DuctLoss.TotalSupplyPa, 6);
        Assert.Equal(druck + 200, vm.EnergyReport.DruckZuluft.Wert, 6);
        Assert.False(vm.EnergyReport.DruckZuluft.Automatisch);
    }

    [Fact]
    public void SavedPlant_KeepsOwnValuesOfTheEnergyEvaluation()
    {
        var vm = Plant();
        vm.Recalculate();
        vm.EnergyReport.DruckZuluft.Eingabe = 640;
        vm.EnergyReport.Rueckwaermzahl.Eingabe = 68.5;

        // über den Text der Projektdatei, damit auch die Feldnamen stimmen
        var json = System.Text.Json.JsonSerializer.Serialize(vm.ToSchemaDto());
        var dto = System.Text.Json.JsonSerializer.Deserialize<Lueftungstool.Wpf.Persistence.SchemaDto>(json)!;
        Assert.Contains("\"EnergyOwnDpSupply_Pa\":640", json);

        var loaded = new SchemaViewModel();
        loaded.ApplySchemaDto(dto);

        Assert.False(loaded.EnergyReport.DruckZuluft.Automatisch);
        Assert.Equal(640, loaded.EnergyReport.DruckZuluft.EigenerWert);
        Assert.Equal(68.5, loaded.EnergyReport.Rueckwaermzahl.EigenerWert);
        Assert.True(loaded.EnergyReport.VdotZuluft.Automatisch);
        Assert.True(loaded.EnergyReport.VdotAbluft.Automatisch);
        Assert.True(loaded.EnergyReport.DruckAbluft.Automatisch);
    }

    [Fact]
    public void OlderProject_WithoutOwnValues_TakesEverythingOver()
    {
        var dto = Plant().ToSchemaDto();
        Assert.Null(dto.EnergyOwnDpSupply_Pa);              // so sehen auch ältere Projektdateien aus

        var loaded = new SchemaViewModel();
        loaded.EnergyReport.DruckZuluft.SetzeEigenenWert(999);
        loaded.ApplySchemaDto(dto);

        Assert.All(loaded.EnergyReport.Uebergabewerte, u => Assert.True(u.Automatisch));
    }

    [Fact]
    public void Report_NamesOwnValuesOfTheEnergyEvaluation()
    {
        var vm = Plant();
        vm.Recalculate();
        Assert.Equal("", ReportContextFactory.BuildEnergieSnapshot(vm).EigeneWerte);

        vm.EnergyReport.DruckZuluft.Eingabe = 640;
        var snap = ReportContextFactory.BuildEnergieSnapshot(vm);

        Assert.Contains("Gesamtdruck Zuluft 640 Pa", snap.EigeneWerte);
        Assert.Contains("Druckverlust-Tab", snap.EigeneWerte);
        Assert.Contains("640 Pa", snap.Basis);
    }

    [Fact]
    public void SupplyOnlyPlant_OffersNoExhaustValues()
    {
        var vm = Plant(AnlagenArt.NurZuluft);
        vm.Recalculate();
        var er = vm.EnergyReport;

        Assert.True(er.VdotZuluft.Verfuegbar);
        Assert.True(er.DruckZuluft.Verfuegbar);
        Assert.False(er.VdotAbluft.Verfuegbar);
        Assert.False(er.DruckAbluft.Verfuegbar);
        Assert.False(er.Rueckwaermzahl.Verfuegbar);         // ohne WRG keine Rückwärmzahl
    }

    // ── Ein Gesamtwirkungsgrad je Ventilator ─────────────────────────────────
    // Der Wirkungsgrad steht am Ventilator im Schema. Dort rechnet er die Erwärmung der Luft,
    // hier die elektrische Leistung – eine Eingabe, zwei Rechnungen.

    private static DeviceViewModel Fan(SchemaViewModel vm, Medium medium)
        => vm.Devices.First(d => d.Typ == ApparatTyp.Ventilator && d.Medium == medium);

    [Fact]
    public void Energy_TakesTheEfficiencyFromTheFanInTheSchema()
    {
        var vm = Plant();
        Fan(vm, Medium.Zuluft).Params["eta"] = "50";
        var abluftFan = vm.Devices.First(d => d.Typ == ApparatTyp.Ventilator
            && (d.Medium == Medium.Abluft || d.Medium == Medium.Fortluft));
        abluftFan.Params["eta"] = "70";

        vm.Recalculate();
        var er = vm.EnergyReport;

        Assert.Equal(50, er.EtaZuluft.Wert, 6);
        Assert.Equal(70, er.EtaAbluft.Wert, 6);
        Assert.Equal("aus Ventilator im Schema", er.EtaZuluft.Herkunftstext);
        Assert.Equal("", er.EigeneWerteText);

        // Leistung = V̇ · Δp / η, je Ventilator mit seinem Wirkungsgrad
        var erwartet = (vm.SupplySideVdot_m3h / 3600.0 * vm.DuctLoss.TotalSupplyPa / 0.50
                      + vm.ExtractSideVdot_m3h / 3600.0 * vm.DuctLoss.TotalExhaustPa / 0.70)
                     * er.OperatingHoursPerA / 1000.0;
        Assert.True(erwartet > 0);
        Assert.Equal(erwartet, er.FanEnergy, 6);
    }

    [Fact]
    public void Energy_BetterFan_NeedsLessEnergy_AndHeatsTheAirLess()
    {
        var vm = Plant();
        var fan = Fan(vm, Medium.Zuluft);

        fan.Params["eta"] = "50";
        vm.Recalculate();
        var energie50 = vm.EnergyReport.FanEnergy;
        var waerme50 = fan.OutletState!.Value.T_C - fan.InletState!.Value.T_C;

        fan.Params["eta"] = "75";
        vm.Recalculate();
        var energie75 = vm.EnergyReport.FanEnergy;
        var waerme75 = fan.OutletState!.Value.T_C - fan.InletState!.Value.T_C;

        Assert.True(energie75 < energie50);
        Assert.True(waerme50 > 0);
        Assert.Equal(waerme50 * 50 / 75, waerme75, 6);       // ΔT ~ 1 / η: derselbe Wert in beiden Rechnungen
    }

    [Fact]
    public void Energy_OwnEfficiency_ReplacesTheFanValue_OnlyInTheEvaluation()
    {
        var vm = Plant();
        var fan = Fan(vm, Medium.Zuluft);
        vm.Recalculate();
        var waermeVorher = fan.OutletState!.Value.T_C - fan.InletState!.Value.T_C;

        vm.EnergyReport.EtaZuluft.Eingabe = 45;
        vm.Recalculate();

        Assert.Equal(45, vm.EnergyReport.EtaZuluft.Wert, 6);
        Assert.Equal("60", fan.Params["eta"]);                                        // der Ventilator bleibt
        Assert.Equal(waermeVorher, fan.OutletState!.Value.T_C - fan.InletState!.Value.T_C, 9);
        Assert.Contains("Wirkungsgrad Zuluftventilator 45.0 % (Ventilator im Schema: 60.0 %)", vm.EnergyReport.EigeneWerteText);
    }

    [Fact]
    public void Energy_WithoutFanInTheSchema_UsesTheStartValue_AndSaysSo()
    {
        var vm = Plant();
        foreach (var fan in vm.Devices.Where(d => d.Typ == ApparatTyp.Ventilator).ToList())
            vm.Devices.Remove(fan);

        vm.Recalculate();

        Assert.Equal(60, vm.EnergyReport.EtaZuluft.Wert, 6);
        Assert.Equal("aus Startwert, kein Ventilator im Schema", vm.EnergyReport.EtaZuluft.Herkunftstext);
    }

    [Fact]
    public void Energy_TwoFansOnOneSide_ShareThePressure_AndCombineTheirEfficiencies()
    {
        // Zwei Ventilatoren teilen sich den Druck je zur Hälfte: P = V̇ · (Δp/2/η1 + Δp/2/η2).
        // Der Wirkungsgrad der Luftseite ist das harmonische Mittel: 2 / (1/50 + 1/75) = 60 %.
        var vm = Plant();
        Fan(vm, Medium.Zuluft).Params["eta"] = "50";
        Device(vm, 90, Medium.Aussenluft, ApparatTyp.Ventilator, 400).Params["eta"] = "75";

        vm.Recalculate();

        Assert.Equal(60, vm.EnergyReport.EtaZuluft.Wert, 6);
    }

    [Fact]
    public void OlderProject_KeepsItsEfficiencyAsOwnValue_SoThatNoResultChangesSilently()
    {
        var vm = Plant();
        var dto = vm.ToSchemaDto();
        dto.EnergyEtaJeVentilator = false;                  // so sehen ältere Projektdateien aus
        dto.EnergyEtaFanPercent = 65;
        dto.EnergyEtaMotorPercent = 90;

        var loaded = new SchemaViewModel();
        loaded.ApplySchemaDto(dto);
        var er = loaded.EnergyReport;

        // bisher: 65 % × 90 % = 58.5 % für beide Ventilatoren; am Ventilator im Schema stehen 60 %
        Assert.False(er.EtaZuluft.Automatisch);
        Assert.False(er.EtaAbluft.Automatisch);
        Assert.Equal(58.5, er.EtaZuluft.Wert, 6);
        Assert.Equal(58.5, er.EtaAbluft.Wert, 6);
        Assert.Contains("eigener Wert", er.EtaZuluft.Herkunftstext);
        Assert.Contains("Ventilator im Schema: 60.0 %", er.EtaZuluft.Herkunftstext);

        // «übernehmen» schaltet auf den Wert des Ventilators um
        er.EtaZuluft.Automatisch = true;
        Assert.Equal(60, er.EtaZuluft.Wert, 6);
    }

    [Fact]
    public void OlderProject_WhoseEfficiencyMatchesTheFan_TakesItOver()
    {
        var vm = Plant();
        foreach (var fan in vm.Devices.Where(d => d.Typ == ApparatTyp.Ventilator))
            fan.Params["eta"] = "58.5";
        var dto = vm.ToSchemaDto();
        dto.EnergyEtaJeVentilator = false;
        dto.EnergyEtaFanPercent = 65;
        dto.EnergyEtaMotorPercent = 90;

        var loaded = new SchemaViewModel();
        loaded.ApplySchemaDto(dto);

        Assert.True(loaded.EnergyReport.EtaZuluft.Automatisch);
        Assert.True(loaded.EnergyReport.EtaAbluft.Automatisch);
    }

    [Fact]
    public void SavedPlant_MarksTheNewFormat_AndTakesTheEfficiencyOverAfterLoading()
    {
        var vm = Plant();

        var json = System.Text.Json.JsonSerializer.Serialize(vm.ToSchemaDto());
        Assert.Contains("\"EnergyEtaJeVentilator\":true", json);
        var dto = System.Text.Json.JsonSerializer.Deserialize<Lueftungstool.Wpf.Persistence.SchemaDto>(json)!;

        var loaded = new SchemaViewModel();
        loaded.ApplySchemaDto(dto);

        Assert.True(loaded.EnergyReport.EtaZuluft.Automatisch);
        Assert.True(loaded.EnergyReport.EtaAbluft.Automatisch);
    }

    [Fact]
    public void Report_ListsTheEfficiencyOfEachFan()
    {
        var vm = Plant();
        Fan(vm, Medium.Zuluft).Params["eta"] = "52";
        vm.Recalculate();

        var snap = Lueftungstool.Wpf.Factories.ReportContextFactory.BuildEnergieSnapshot(vm);

        Assert.Equal(52, snap.EtaSupplyPercent, 6);
        Assert.Equal(60, snap.EtaExhaustPercent, 6);
    }

    [Fact]
    public void Report_SupplyOnlyPlant_HasNoExhaustFanEfficiency()
    {
        var vm = Plant(AnlagenArt.NurZuluft);
        vm.Recalculate();

        var snap = Lueftungstool.Wpf.Factories.ReportContextFactory.BuildEnergieSnapshot(vm);

        Assert.True(snap.EtaSupplyPercent > 0);
        Assert.Equal(0, snap.EtaExhaustPercent, 9);
    }
}
