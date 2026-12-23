using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Reporting;

namespace Lueftungstool.Tests.Reporting;

/// <summary>
/// Revisionsverzeichnis (Planungsstände A/B/C …): Pflege im Projektdaten-Tab,
/// Persistenz-Mapping und Rendering auf dem Berichts-Deckblatt. Vorher kannte
/// der Bericht nur CreatedAt — formal kein Planungsdokument.
/// </summary>
public class RevisionsverzeichnisTests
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

    // ── ViewModel ─────────────────────────────────────────────────────────────

    [Fact]
    public void AddRevision_SchlaegtIndexBuchstabenVor_UndFuelltDatumBearbeiter()
    {
        var vm = new AnlagenInfoViewModel { Sachbearbeiter = "A. Flück" };

        vm.AddRevisionCommand.Execute(null);
        vm.AddRevisionCommand.Execute(null);

        Assert.Equal(2, vm.Revisionen.Count);
        Assert.Equal("A", vm.Revisionen[0].Index);
        Assert.Equal("B", vm.Revisionen[1].Index);
        Assert.False(string.IsNullOrWhiteSpace(vm.Revisionen[0].Datum));
        Assert.Equal("A. Flück", vm.Revisionen[0].Bearbeiter);
    }

    [Fact]
    public void RemoveSelectedRevision_EntferntZeile_UndFuehrtAuswahlNach()
    {
        var vm = new AnlagenInfoViewModel();
        vm.AddRevisionCommand.Execute(null);
        vm.AddRevisionCommand.Execute(null);
        vm.SelectedRevision = vm.Revisionen[0];

        vm.RemoveSelectedRevisionCommand.Execute(null);

        var remaining = Assert.Single(vm.Revisionen);
        Assert.Equal("B", remaining.Index);
        Assert.Same(remaining, vm.SelectedRevision);
    }

    // ── Factory ───────────────────────────────────────────────────────────────

    [Fact]
    public void BuildRevisionSnapshots_UeberspringtLeereZeilen()
    {
        var vm = new AnlagenInfoViewModel();
        vm.Revisionen.Add(new RevisionRowViewModel { Index = "A", Datum = "01.06.2026", Aenderung = "Erstausgabe" });
        vm.Revisionen.Add(new RevisionRowViewModel()); // leer → wird übersprungen
        vm.Revisionen.Add(new RevisionRowViewModel { Index = "B", Datum = "02.07.2026", Aenderung = "Raumbuch ergänzt" });

        var snaps = ReportContextFactory.BuildRevisionSnapshots(vm);

        Assert.Equal(2, snaps.Count);
        Assert.Equal("A", snaps[0].Index);
        Assert.Equal("B", snaps[1].Index);
    }

    // ── PDF-Rendering (Deckblatt) ─────────────────────────────────────────────

    [Fact]
    public void Deckblatt_MitRevisionen_RendertVerzeichnisUndAktuellenStand()
    {
        var info = new AnlagenInfoViewModel { ProjektName = "Testprojekt" };
        info.Revisionen.Add(new RevisionRowViewModel
        { Index = "A", Datum = "01.06.2026", Bearbeiter = "AF", Aenderung = "Erstausgabe" });
        info.Revisionen.Add(new RevisionRowViewModel
        { Index = "B", Datum = "02.07.2026", Bearbeiter = "AF", Aenderung = "Schall überarbeitet" });

        var ctx = ReportContextFactory.CreateForAnlage(MakeAnlage(), info, new RoomsViewModel());
        var doc = MigraDocReportComposer.Build(
            ctx, new[] { new ReportBlockSpec(ReportBlockId.Temperaturen, "Temperaturen") }, includeToc: false);
        var text = ReportTextCollector.CollectText(doc);

        Assert.Contains("Revisionsverzeichnis", text);
        Assert.Contains("Erstausgabe", text);
        Assert.Contains("Schall überarbeitet", text);
        Assert.Contains("Aktueller Stand: Revision B", text);
    }

    [Fact]
    public void Deckblatt_OhneRevisionen_RendertKeinVerzeichnis()
    {
        var ctx = ReportContextFactory.CreateForAnlage(
            MakeAnlage(), new AnlagenInfoViewModel(), new RoomsViewModel());
        var doc = MigraDocReportComposer.Build(
            ctx, new[] { new ReportBlockSpec(ReportBlockId.Temperaturen, "Temperaturen") }, includeToc: false);
        var text = ReportTextCollector.CollectText(doc);

        Assert.DoesNotContain("Revisionsverzeichnis", text);
    }

    [Fact]
    public void KombinierterBericht_RendertRevisionenAufDemDeckblatt()
    {
        var info = new AnlagenInfoViewModel { ProjektName = "Campus" };
        info.Revisionen.Add(new RevisionRowViewModel
        { Index = "A", Datum = "01.06.2026", Aenderung = "Erstausgabe" });

        var ctx1 = ReportContextFactory.CreateForAnlage(MakeAnlage("Anlage 1"), info, new RoomsViewModel());
        var ctx2 = ReportContextFactory.CreateForAnlage(MakeAnlage("Anlage 2"), info, new RoomsViewModel());

        var doc = MigraDocReportComposer.BuildCombined(
            new[] { (ctx1, "Anlage 1"), (ctx2, "Anlage 2") },
            new[] { new ReportBlockSpec(ReportBlockId.Temperaturen, "Temperaturen") },
            includeToc: false);
        var text = ReportTextCollector.CollectText(doc);

        Assert.Contains("Revisionsverzeichnis", text);
        Assert.Contains("Aktueller Stand: Revision A", text);
    }
}
