using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Reporting;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Lueftungstool.Tests.Reporting;

/// <summary>
/// Energie/SFP/WRG-Richtwert und Wirtschaftlichkeit/LCC existierten nur als Tabs und fehlten
/// im PDF-Bericht komplett. Diese Tests sichern die neuen Report-Blöcke:
/// Energie per Anlage, Wirtschaftlichkeit projektweit (in Kombi-Berichten 1×).
/// </summary>
public class EnergieWirtschaftlichkeitReportTests
{
    private static AnlageContentVm MakeAnlage(string name = "Anlage 1")
    {
        var anlage = new AnlageViewModel { Name = name };
        var rooms = new RoomsViewModel();
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var (fd, maint, ibn) = factory.CreateModules();
        return new AnlageContentVm(
            anlage,
            new SystemSizingViewModel(rooms),
            new TemperaturenViewModel(),
            fd, maint, ibn);
    }

    private static ReportContext MakeContext(AnlageContentVm anlage)
        => ReportContextFactory.CreateForAnlage(
            anlage, new AnlagenInfoViewModel { ProjektName = "Testprojekt" }, new RoomsViewModel());

    private static ReportBlockSpec Spec(ReportBlockId id, string title) => new(id, title);

    // ── Energie ───────────────────────────────────────────────────────────────

    [Fact]
    public void BuildEnergieSnapshot_LiefertAnnahmenUndKennzahlen()
    {
        var anlage = MakeAnlage();
        var snap = ReportContextFactory.BuildEnergieSnapshot(anlage.Schema);

        Assert.Equal(6000, snap.OperatingHoursPerA, 3);
        Assert.Equal(EnergyReportViewModel.DefaultHeizgradtage, snap.Hdd_KdPerA, 3);
        Assert.True(snap.Hdd_KdPerA > 0);
        // Ein Gesamtwirkungsgrad je Ventilator, übernommen vom Ventilator im Schema
        Assert.Equal(anlage.Schema.EnergyReport.EtaZuluft.Wert, snap.EtaSupplyPercent, 3);
        Assert.Equal(anlage.Schema.EnergyReport.EtaAbluft.Wert, snap.EtaExhaustPercent, 3);
        Assert.InRange(snap.EtaSupplyPercent, 1, 100);
        // WRG-Zustand muss dem Schema entsprechen; bei aktiver WRG braucht das PDF den Typ.
        Assert.Equal(anlage.Schema.WrgEnabled, snap.WrgEnabled);
        if (snap.WrgEnabled)
            Assert.False(string.IsNullOrWhiteSpace(snap.WrgTyp));
    }

    [Fact]
    public void EnergieBlock_RendertAnnahmenUndErgebnisse()
    {
        var ctx = MakeContext(MakeAnlage("Anlage EG"));

        var doc = MigraDocReportComposer.Build(
            ctx, new[] { Spec(ReportBlockId.Energie, "Energie") }, includeToc: false);
        var text = ReportTextCollector.CollectText(doc);

        Assert.Contains("Energetische Bewertung", text);
        Assert.Contains("Betriebsstunden", text);
        Assert.Contains("SFP-Wert Zuluftventilator", text);
        Assert.Contains("SFP-Wert Abluftventilator", text);
        Assert.Contains("SFP-Wert Anlage (beide Ventilatoren)", text);
        Assert.Contains("WRG-Richtwert", text);
        Assert.Contains("Gradtagzahl-Verfahren", text); // Grobbewertungs-Hinweis

        // Der Bericht nennt weder Gesetz noch Paragraf.
        Assert.DoesNotContain("§", text);
    }

    [Fact]
    public void BuildEnergieSnapshot_OhneWrg_WeistKeineEinsparungAus()
    {
        var anlage = MakeAnlage();
        anlage.Schema.WrgEnabled = false;

        var snap = ReportContextFactory.BuildEnergieSnapshot(anlage.Schema);

        Assert.False(snap.WrgEnabled);
        Assert.Equal(0, snap.WrgEfficiencyPercent, 6);
        Assert.Equal(0, snap.HeatingEnergySaved_kWhPerA, 6);
        Assert.False(snap.WrgTargetMet);
    }

    [Fact]
    public void Anlagenuebersicht_FolgtDerEnergetischenBewertung()
    {
        var anlage = MakeAnlage();
        anlage.Schema.Volumenstrom_m3h = 3000;

        var gemeldet = new List<string?>();
        anlage.PropertyChanged += (_, e) => gemeldet.Add(e.PropertyName);

        // Kanalstück im Druckverlust-Tab: Die Bewertung rechnet von selbst nach,
        // und die Kennzahlen der Übersicht melden den neuen Stand.
        var zeile = anlage.Schema.DuctLoss.SupplySegments[0];
        zeile.VdotM3h = 3000;
        zeile.WidthM = 0.5;
        zeile.HeightM = 0.3;
        zeile.LengthM = 40;

        Assert.True(anlage.FanEnergy_kWh > 0);
        Assert.Equal(anlage.Schema.EnergyReport.FanEnergy, anlage.FanEnergy_kWh, 6);
        Assert.Contains(nameof(AnlageContentVm.FanEnergy_kWh), gemeldet);
        Assert.Contains(nameof(AnlageContentVm.SupplyPressureLoss_Pa), gemeldet);
        Assert.Contains(nameof(AnlageContentVm.TechnicalSummary), gemeldet);
    }

    // ── Wirtschaftlichkeit ────────────────────────────────────────────────────

    private static WirtschaftlichkeitSnapshot MakeWirtschaftlichkeitSnapshot(params AnlageContentVm[] anlagen)
    {
        var vm = new WirtschaftlichkeitViewModel(() => (IReadOnlyList<AnlageContentVm>)anlagen)
        {
            StrompreisChfPerKwh = 0.30,
            BetrachtungszeitraumJahre = 20,
            WrgMehrinvestitionChf = 15000,
        };
        return ReportContextFactory.BuildWirtschaftlichkeitSnapshot(vm);
    }

    [Fact]
    public void BuildWirtschaftlichkeitSnapshot_AggregiertAlleAnlagen()
    {
        var snap = MakeWirtschaftlichkeitSnapshot(MakeAnlage("Anlage 1"), MakeAnlage("Anlage 2"));

        Assert.Equal(2, snap.Rows.Count);
        Assert.Equal("Anlage 1", snap.Rows[0].AnlageName);
        Assert.Equal(0.30, snap.StrompreisChfPerKwh, 6);
        Assert.Equal(20, snap.BetrachtungszeitraumJahre);
        Assert.Equal(15000, snap.WrgMehrinvestitionChf, 3);
    }

    [Fact]
    public void WirtschaftlichkeitBlock_RendertProjekttabelle()
    {
        var anlage = MakeAnlage("Anlage Nord");
        var ctx = MakeContext(anlage) with
        {
            Wirtschaftlichkeit = MakeWirtschaftlichkeitSnapshot(anlage)
        };

        var doc = MigraDocReportComposer.Build(
            ctx, new[] { Spec(ReportBlockId.Wirtschaftlichkeit, "Wirtschaftlichkeit") }, includeToc: false);
        var text = ReportTextCollector.CollectText(doc);

        Assert.Contains("Wirtschaftlichkeit (Projekt)", text);
        Assert.Contains("Strompreis", text);
        Assert.Contains("Anlage Nord", text);
        Assert.Contains("Projekt gesamt", text);
    }

    [Fact]
    public void BuildCombined_RendertWirtschaftlichkeitGenauEinmal()
    {
        var a1 = MakeAnlage("Anlage 1");
        var a2 = MakeAnlage("Anlage 2");
        var snap = MakeWirtschaftlichkeitSnapshot(a1, a2);
        var ctx1 = MakeContext(a1) with { Wirtschaftlichkeit = snap };
        var ctx2 = MakeContext(a2) with { Wirtschaftlichkeit = snap };

        var doc = MigraDocReportComposer.BuildCombined(
            new[] { (ctx1, "Anlage 1"), (ctx2, "Anlage 2") },
            new[]
            {
                Spec(ReportBlockId.Temperaturen, "Temperaturen"),
                Spec(ReportBlockId.Wirtschaftlichkeit, "Wirtschaftlichkeit"),
            },
            includeToc: false);
        var text = ReportTextCollector.CollectText(doc);

        // Projektweiter Block: genau 1× global, nicht pro Anlage.
        Assert.Single(Regex.Matches(text, Regex.Escape("Wirtschaftlichkeit (Projekt)")));
    }
}
