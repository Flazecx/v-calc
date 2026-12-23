using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Reporting;
using System.Collections.Generic;

namespace Lueftungstool.Tests.Pruefung;

/// <summary>
/// Tests for the Prüfbericht PDF block: snapshot factory, composer null-safety,
/// and single global rendering in combined documents.
/// </summary>
public class PruefberichtReportTests
{
    private static readonly ReportBlockSpec PruefberichtSpec =
        new(ReportBlockId.Pruefbericht, "Prüfbericht (Plausibilitäts-Checks)");

    private static AnlageContentVm MakeAnlageTab(string name)
    {
        var anlage = new AnlageViewModel { Name = name };
        var rooms = new RoomsViewModel();
        return new AnlageContentVm(
            anlage,
            new SystemSizingViewModel(rooms),
            new TemperaturenViewModel(),
            new FunctionalDescriptionViewModel(),
            new MaintenanceDocumentViewModel(),
            new InbetriebnahmeViewModel());
    }

    private static ReportContext MakeContext(AnlageContentVm anlage)
        => ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

    // ── Snapshot-Factory ──────────────────────────────────────────────────────

    [Fact]
    public void BuildPruefberichtSnapshot_EmptyProject_ContainsProjectInfoFinding()
    {
        var rooms = new RoomsViewModel();
        rooms.Rooms.Clear();

        var snap = ReportContextFactory.BuildPruefberichtSnapshot(
            new List<AnlageContentVm>(), rooms, new AnlagenInfoViewModel());

        // Sachbearbeiter/Standort fehlen → genau ein Info-Befund
        var e = Assert.Single(snap.Eintraege);
        Assert.Equal("Info", e.Severity);
        Assert.Equal("Projekt", e.Quelle);
    }

    [Fact]
    public void BuildPruefberichtSnapshot_AnlageWithFanWithoutRegelTyp_ContainsMsrlFinding()
    {
        var tab = MakeAnlageTab("Anlage 1");
        tab.Anlage.Schema.Devices.Add(new DeviceViewModel(1, Medium.Zuluft, "V1", 0, 0)
        {
            Typ = ApparatTyp.Ventilator
        });

        var snap = ReportContextFactory.BuildPruefberichtSnapshot(
            new List<AnlageContentVm> { tab }, new RoomsViewModel(), new AnlagenInfoViewModel());

        Assert.Contains(snap.Eintraege, e => e.Kategorie == "Msrl" && e.Quelle == "Anlage 1");
    }

    // ── Composer ──────────────────────────────────────────────────────────────

    [Fact]
    public void Build_NullPruefberichtSnapshot_DoesNotThrow()
    {
        var ctx = MakeContext(MakeAnlageTab("Anlage 1")); // Pruefbericht = null

        var doc = MigraDocReportComposer.Build(ctx, new[] { PruefberichtSpec }, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_WithSnapshot_DoesNotThrow()
    {
        var tab = MakeAnlageTab("Anlage 1");
        var snap = ReportContextFactory.BuildPruefberichtSnapshot(
            new List<AnlageContentVm> { tab }, new RoomsViewModel(), new AnlagenInfoViewModel());
        var ctx = MakeContext(tab) with { Pruefbericht = snap };

        var doc = MigraDocReportComposer.Build(ctx, new[] { PruefberichtSpec }, includeToc: true);

        Assert.NotNull(doc);
    }

    [Fact]
    public void BuildCombined_RendersPruefberichtExactlyOnce()
    {
        var tab1 = MakeAnlageTab("Anlage 1");
        var tab2 = MakeAnlageTab("Anlage 2");
        var snap = ReportContextFactory.BuildPruefberichtSnapshot(
            new List<AnlageContentVm> { tab1, tab2 }, new RoomsViewModel(), new AnlagenInfoViewModel());

        var contexts = new List<(ReportContext ctx, string anlageName)>
        {
            (MakeContext(tab1) with { Pruefbericht = snap }, "Anlage 1"),
            (MakeContext(tab2) with { Pruefbericht = snap }, "Anlage 2"),
        };

        var doc = MigraDocReportComposer.BuildCombined(
            contexts, new[] { PruefberichtSpec }, includeToc: true);

        // Genau ein "Prüfbericht (Projekt)"-Heading im gesamten Dokument
        // (global gerendert, nicht pro Anlage).
        var headingCount = CountParagraphsWithText(doc, "Prüfbericht (Projekt)");
        Assert.Equal(1, headingCount);
    }

    private static int CountParagraphsWithText(MigraDoc.DocumentObjectModel.Document doc, string text)
    {
        var count = 0;
        foreach (MigraDoc.DocumentObjectModel.Section? section in doc.Sections)
        {
            if (section is null) continue;
            foreach (var element in section.Elements)
            {
                if (element is MigraDoc.DocumentObjectModel.Paragraph p)
                {
                    foreach (var item in p.Elements)
                    {
                        // EndsWith: toleriert die Kapitelnummern-Präfixe ("6 Prüfbericht (Projekt)").
                        if (item is MigraDoc.DocumentObjectModel.Text t && t.Content.EndsWith(text))
                            count++;
                    }
                }
            }
        }
        return count;
    }
}
