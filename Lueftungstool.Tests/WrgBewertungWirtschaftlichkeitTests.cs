using System;
using System.Collections.Generic;
using Lueftungstool.Core.Energy;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Bewertung der Wärmerückgewinnung und Wirtschaftlichkeit: Der Richtwert wird mit der
/// Rückwärmzahl verglichen, die die Anlage mit ihren Luftmengen erreicht; die Amortisation
/// rechnet mit der Einsparung abzüglich des Ventilatorstroms für den Druckverlust der WRG;
/// die Projektübersicht addiert keine Druckverluste verschiedener Anlagen.
/// </summary>
public class WrgBewertungWirtschaftlichkeitTests
{
    // ── Richtwert: verglichen wird, was die Anlage erreicht ─────────────────────

    [Fact]
    public void Richtwert_WirdMitDerErreichbarenRueckwaermzahlVerglichen()
    {
        // 5000 m³/h Zuluft, 3000 m³/h Abluft: die Zuluftseite erreicht höchstens 3000/5000 = 60 %.
        // Eingetragen sind 80 % – der Richtwert 70 % ist damit nicht erreicht.
        var report = EnergyCalc.BuildReport(
            new FanSide(5000, 500, 60), new FanSide(3000, 400, 60),
            80, "Plattentauscher", 3400, 6000, wrgTargetPercent: 70);

        Assert.Equal(60, report.WrgEfficiencyUsedPercent, 6);
        Assert.False(report.WrgTargetMet);
        Assert.StartsWith("Rückwärmzahl 60 % (eingegeben 80 %) < Richtwert 70 %.", report.WrgTargetRemark);
    }

    [Fact]
    public void Richtwert_ErreichbarerWertUeberDemRichtwert_IstErreicht()
    {
        var report = EnergyCalc.BuildReport(
            new FanSide(5000, 500, 60), new FanSide(3000, 400, 60),
            80, "Plattentauscher", 3400, 6000, wrgTargetPercent: 55);

        Assert.True(report.WrgTargetMet);
        Assert.StartsWith("Rückwärmzahl 60 % (eingegeben 80 %) ≥ Richtwert 55 %.", report.WrgTargetRemark);
    }

    [Fact]
    public void Richtwert_GleicheLuftmengen_UrteilWieEingegeben()
    {
        var report = EnergyCalc.BuildReport(
            new FanSide(4000, 500, 60), new FanSide(4000, 400, 60),
            75, "Plattentauscher", 3400, 6000, wrgTargetPercent: 60);

        Assert.True(report.WrgTargetMet);
        Assert.Equal("Rückwärmzahl 75 % ≥ Richtwert 60 %.", report.WrgTargetRemark);
    }

    [Fact]
    public void Richtwert_OhneAbluftseite_GibtEsKeineWaermerueckgewinnung()
    {
        var report = EnergyCalc.BuildReport(
            new FanSide(2000, 500, 60), new FanSide(0, 0, 60),
            75, "Plattentauscher", 3400, 6000, wrgTargetPercent: 60);

        Assert.False(report.WrgTargetMet);
        Assert.Equal(0, report.HeatingEnergySaved_kWhPerA, 6);
        Assert.StartsWith("Keine Wärmerückgewinnung (eingegeben 75 %).", report.WrgTargetRemark);
    }

    // ── Ventilatorstrom für den Druckverlust der WRG ────────────────────────────

    [Fact]
    public void WrgStrom_IstDruckverlustMalLuftmengeAufBeidenSeiten()
    {
        // je Seite 1 m³/s · 150 Pa / 0.5 = 300 W; beide Seiten 600 W; 1000 h → 600 kWh/a
        var report = EnergyCalc.BuildReport(
            new FanSide(3600, 500, 50), new FanSide(3600, 400, 50),
            75, "Plattentauscher", 3400, 1000, wrgDpPa: 150);

        Assert.Equal(600, report.WrgFanEnergy_kWhPerA, 6);
        Assert.Equal(1800, report.FanEnergy_kWhPerA, 6);   // (500 + 400) Pa · 1 m³/s / 0.5 · 1000 h
    }

    [Fact]
    public void WrgStrom_OhneWrg_IstNull()
    {
        var report = EnergyCalc.BuildReport(
            new FanSide(3600, 500, 50), new FanSide(3600, 400, 50),
            0, "Plattentauscher", 3400, 1000, wrgDpPa: 150);

        Assert.Equal(0, report.WrgFanEnergy_kWhPerA, 6);
    }

    [Fact]
    public void WrgStrom_IstHoechstensDerGanzeVentilatorstrom()
    {
        // Druckverlust der WRG grösser als der Gesamtdruck der Seite (eigener Wert): begrenzt
        var report = EnergyCalc.BuildReport(
            new FanSide(3600, 500, 50), new FanSide(3600, 400, 50),
            75, "Plattentauscher", 3400, 1000, wrgDpPa: 900);

        Assert.Equal(report.FanEnergy_kWhPerA, report.WrgFanEnergy_kWhPerA, 6);
    }

    [Fact]
    public void WrgStrom_BeiUmluft_ZaehltNurDieLuftDurchDenUebertrager()
    {
        // 50 % Umluft: 1800 m³/h Aussenluft und 1800 m³/h Fortluft durch den Übertrager
        var report = EnergyCalc.BuildReport(
            new FanSide(3600, 500, 50), new FanSide(3600, 400, 50),
            75, "Plattentauscher", 3400, 1000, recirculatedShare: 0.5, wrgDpPa: 150);

        Assert.Equal(300, report.WrgFanEnergy_kWhPerA, 6);
    }

    // ── Amortisation ────────────────────────────────────────────────────────────

    [Fact]
    public void Amortisation_ZiehtDenStromDerWrgVonDerEinsparungAb()
    {
        // Einsparung 8000 kWh · 0.12 = 960 CHF/a; Strom WRG 1200 kWh · 0.25 = 300 CHF/a;
        // netto 660 CHF/a; 6600 CHF Mehrinvestition → 10 Jahre (ohne Abzug wären es 6.9)
        var r = LccCalc.Compute(5000, 8000, 0.25, 0.12, 6600, 15, wrgFanEnergyKWhPerA: 1200);

        Assert.Equal(300, r.WrgStromkostenChfPerA, 6);
        Assert.Equal(660, r.NettonutzenChfPerA, 6);
        Assert.Equal(10.0, r.AmortisationJahre!.Value, 6);
        // Die Lebenszykluskosten enthalten den Strom der WRG schon in den Ventilator-Stromkosten
        Assert.Equal((1250 - 960) * 15 + 6600, r.LccSummeChf, 6);
    }

    [Fact]
    public void Amortisation_OhneNettonutzen_WirdNichtAusgewiesen()
    {
        // Einsparung 240 CHF/a, Strom der WRG 300 CHF/a: die WRG kostet mehr, als sie spart
        var r = LccCalc.Compute(5000, 2000, 0.25, 0.12, 5000, 15, wrgFanEnergyKWhPerA: 1200);

        Assert.Equal(-60, r.NettonutzenChfPerA, 6);
        Assert.Null(r.AmortisationJahre);
    }

    [Fact]
    public void Amortisation_StromDerWrg_HoechstensDerVentilatorstrom()
    {
        var r = LccCalc.Compute(1000, 8000, 0.25, 0.12, 1000, 15, wrgFanEnergyKWhPerA: 5000);

        Assert.Equal(250, r.WrgStromkostenChfPerA, 6);
    }

    [Fact]
    public void Summe_FuehrtDenStromDerWrgMit()
    {
        var a = LccCalc.Compute(5000, 8000, 0.25, 0.12, 0, 15, wrgFanEnergyKWhPerA: 1200);
        var b = LccCalc.Compute(3000, 4000, 0.25, 0.12, 0, 15, wrgFanEnergyKWhPerA: 400);

        var summe = LccCalc.Sum(new[] { a, b });

        Assert.Equal(400, summe.WrgStromkostenChfPerA, 6);
        Assert.Equal(960 + 480 - 400, summe.NettonutzenChfPerA, 6);
    }

    // ── Energiebewertung der Anlage ─────────────────────────────────────────────

    private sealed class Quelle
    {
        public double DruckZuluft = 400, DruckAbluft = 350, VdotZuluft = 2000, VdotAbluft = 1800, EpsT = 75;
        public double WrgDp = 150;
    }

    private static EnergyReportViewModel Bewertung(Quelle q) => new(
        getTotalSupplyPa: () => q.DruckZuluft,
        getTotalExhaustPa: () => q.DruckAbluft,
        getVdotM3h: () => q.VdotZuluft,
        getWrgEpsT: () => q.EpsT,
        getWrgType: () => "Plattentauscher",
        getExhaustVdotM3h: () => q.VdotAbluft,
        getWrgTarget: _ => 70,
        getWrgDpPa: () => q.WrgDp);

    [Fact]
    public void Bewertung_WeistStromDerWrgUndGerechneteRueckwaermzahlAus()
    {
        var q = new Quelle { VdotZuluft = 5000, VdotAbluft = 3000, EpsT = 80 };
        var er = Bewertung(q);
        er.Recalc();

        var kern = EnergyCalc.BuildReport(
            new FanSide(5000, 400, er.EtaZuluft.Wert), new FanSide(3000, 350, er.EtaAbluft.Wert),
            80, "Plattentauscher", er.Heizgradtage, er.OperatingHoursPerA,
            densityKgM3: Lueftungstool.Core.Psychrometrics.PlantAir.StandardDensityKgM3,
            wrgTargetPercent: 70, wrgDpPa: 150);

        Assert.Equal(80, er.WrgEfficiency, 6);          // eingetragen
        Assert.Equal(60, er.WrgEfficiencyUsed, 6);      // gerechnet
        Assert.False(er.WrgTargetMet);                  // 60 % < Richtwert 70 %
        Assert.True(er.WrgFanEnergy > 0);
        Assert.Equal(kern.WrgFanEnergy_kWhPerA, er.WrgFanEnergy, 6);
        Assert.True(er.WrgFanEnergy < er.FanEnergy);
    }

    [Fact]
    public void Wirkungsgrad_Null_IstKeineAngabe_EsGiltWiederDerWertDerAnlage()
    {
        var er = Bewertung(new Quelle());
        er.Recalc();
        var vorher = er.FanEnergy;
        Assert.True(vorher > 0);

        er.EtaZuluft.Eingabe = 0;                       // ein Ventilator ohne Wirkungsgrad gibt es nicht

        Assert.True(er.EtaZuluft.Automatisch);
        Assert.True(er.EtaZuluft.Wert > 0);
        Assert.Equal(vorher, er.FanEnergy, 6);
    }

    [Fact]
    public void Wirkungsgrad_EigenerWertDannNull_SchaltetDieUebernahmeWiederEin()
    {
        var er = Bewertung(new Quelle());
        er.Recalc();
        var vorher = er.FanEnergy;

        er.EtaAbluft.Eingabe = 40;
        Assert.True(er.EtaAbluft.IstEigenerWert);
        Assert.True(er.FanEnergy > vorher);             // schlechterer Wirkungsgrad, mehr Strom

        er.EtaAbluft.Eingabe = 0;

        Assert.True(er.EtaAbluft.Automatisch);
        Assert.Equal(vorher, er.FanEnergy, 6);
    }

    [Fact]
    public void Wirkungsgrad_NullAusDerProjektdatei_WirdNichtUebernommen()
    {
        var er = Bewertung(new Quelle());

        er.EtaZuluft.SetzeEigenenWert(0);

        Assert.True(er.EtaZuluft.Automatisch);
    }

    [Fact]
    public void Gesamtdruck_Null_BleibtAlsEigenerWertMoeglich()
    {
        // «Dieser Ventilator fördert gegen keinen Druck» ist eine Aussage, 0 % Wirkungsgrad nicht.
        var er = Bewertung(new Quelle());
        er.Recalc();

        er.DruckZuluft.Eingabe = 0;

        Assert.True(er.DruckZuluft.IstEigenerWert);
        Assert.Equal(0, er.DruckZuluft.Wert, 6);
    }

    // ── Projektübersicht ────────────────────────────────────────────────────────

    private static AnlageContentVm MakeAnlage(string name, double vdot, string epsT, double wrgDp)
    {
        var anlage = new AnlageViewModel { Name = name };
        var rooms = new RoomsViewModel();
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var (fd, maint, ibn) = factory.CreateModules();
        var tab = new AnlageContentVm(
            anlage, new SystemSizingViewModel(rooms), new TemperaturenViewModel(), fd, maint, ibn);

        var s = tab.Schema;
        Assert.True(s.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));
        s.SupplyVdot_m3h = vdot;
        s.ExtractVdot_m3h = vdot;
        s.WrgEnabled = true;
        s.WrgEpsT_text = epsT;
        s.DuctLoss.WrgDpPa = wrgDp;
        s.Recalculate();
        s.EnergyReport.Recalc();
        return tab;
    }

    private static DashboardViewModel Uebersicht(params AnlageContentVm[] anlagen)
    {
        var dash = new DashboardViewModel();
        dash.Update(Array.Empty<RoomRowViewModel>(), null, null, null, null, anlagen);
        return dash;
    }

    [Fact]
    public void Uebersicht_MehrereAnlagen_ZeigtDenHoechstenDruckverlust_NichtDieSumme()
    {
        var nord = MakeAnlage("Anlage Nord", 6000, "80", wrgDp: 100);
        var sued = MakeAnlage("Anlage Süd", 2000, "60", wrgDp: 250);
        var pNord = nord.Schema.DuctLoss.TotalSupplyPa;
        var pSued = sued.Schema.DuctLoss.TotalSupplyPa;
        Assert.True(pNord > 0 && pSued > 0);
        Assert.NotEqual(pNord, pSued);

        var dash = Uebersicht(nord, sued);

        Assert.Equal(Math.Max(pNord, pSued), dash.MaxSupplyPressureLoss_Pa, 6);
        Assert.True(dash.MaxSupplyPressureLoss_Pa < pNord + pSued);
        var hoechste = pNord > pSued ? "Anlage Nord" : "Anlage Süd";
        Assert.Equal($"Δp Zuluft · höchster Wert ({hoechste})", dash.SupplyPressureLabel);
        Assert.Equal(
            Math.Max(nord.Schema.DuctLoss.TotalExhaustPa, sued.Schema.DuctLoss.TotalExhaustPa),
            dash.MaxExhaustPressureLoss_Pa, 6);
    }

    [Fact]
    public void Uebersicht_MittlereRueckwaermzahl_IstNachLuftmengeGewichtet()
    {
        // (80 % · 6000 + 60 % · 2000) / 8000 = 75 % – das einfache Mittel wäre 70 %
        var dash = Uebersicht(
            MakeAnlage("Anlage Nord", 6000, "80", wrgDp: 100),
            MakeAnlage("Anlage Süd", 2000, "60", wrgDp: 250));

        Assert.True(dash.HasWrg);
        Assert.Equal(75, dash.AvgWrgEfficiency_Pct, 6);
        Assert.Equal("Ø Rückwärmzahl (nach Luftmenge)", dash.WrgLabel);
    }

    [Fact]
    public void Uebersicht_EineAnlage_ZeigtIhreWerteOhneZusatz()
    {
        var nord = MakeAnlage("Anlage Nord", 6000, "80", wrgDp: 100);

        var dash = Uebersicht(nord);

        Assert.Equal(nord.Schema.DuctLoss.TotalSupplyPa, dash.MaxSupplyPressureLoss_Pa, 6);
        Assert.Equal("Δp Zuluft", dash.SupplyPressureLabel);
        Assert.Equal("Δp Abluft", dash.ExhaustPressureLabel);
        Assert.Equal(80, dash.AvgWrgEfficiency_Pct, 6);
        Assert.Equal("Rückwärmzahl", dash.WrgLabel);
    }

    // ── Wirtschaftlichkeit des Projekts ─────────────────────────────────────────

    [Fact]
    public void Wirtschaftlichkeit_AmortisationRechnetMitDemNettonutzen()
    {
        var anlage = MakeAnlage("Anlage Nord", 6000, "80", wrgDp: 200);
        var er = anlage.Schema.EnergyReport;
        Assert.True(er.WrgFanEnergy > 0);
        Assert.True(er.HeatingEnergySaved > 0);

        var vm = new WirtschaftlichkeitViewModel(() => (IReadOnlyList<AnlageContentVm>)new[] { anlage })
        {
            StrompreisChfPerKwh = 0.30,
            WaermepreisChfPerKwh = 0.10,
            WrgMehrinvestitionChf = 20000,
        };

        var einsparung = er.HeatingEnergySaved * 0.10;
        var stromWrg = er.WrgFanEnergy * 0.30;
        Assert.Equal(stromWrg, vm.TotalWrgStromkostenChfPerA, 6);
        Assert.Equal(einsparung - stromWrg, vm.TotalNettonutzenChfPerA, 6);
        Assert.Equal(stromWrg, vm.Rows[0].WrgStromkostenChfPerA, 6);
        Assert.True(einsparung > stromWrg);
        Assert.Equal(20000 / (einsparung - stromWrg), vm.AmortisationJahre!.Value, 6);
    }

    // ── Neue Anlage ─────────────────────────────────────────────────────────────

    [Fact]
    public void NeueAnlage_UebernimmtDieHeizgradtageDesProjekts()
    {
        var sizing = new SystemSizingViewModel(new RoomsViewModel());
        sizing.Anlagen[0].Schema.EnergyReport.Heizgradtage = 2950;

        sizing.AddAnlageCommand.Execute(null);

        Assert.Equal(2, sizing.Anlagen.Count);
        Assert.Equal(2950, sizing.Anlagen[1].Schema.EnergyReport.Heizgradtage, 6);
    }

    [Fact]
    public void LetzteAnlageEntfernt_DieErsatzanlageBehaeltDieHeizgradtage()
    {
        var sizing = new SystemSizingViewModel(new RoomsViewModel());
        sizing.Anlagen[0].Schema.EnergyReport.Heizgradtage = 2950;
        sizing.SelectedAnlage = sizing.Anlagen[0];

        sizing.RemoveSelectedAnlageCommand.Execute(null);

        Assert.Single(sizing.Anlagen);
        Assert.Equal(2950, sizing.Anlagen[0].Schema.EnergyReport.Heizgradtage, 6);
    }
}
