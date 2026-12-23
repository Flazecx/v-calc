using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Reporting;
using System.IO;

namespace Lueftungstool.Tests.Reporting;

/// <summary>
/// Kanonische Dokumentreihenfolge der PDF-Ausgabe: Vollständigkeits-Guard,
/// zentrale Sortierung im Composer und der aus dem Plan abgeleitete Aufbau
/// (Nummerierung, TOC, Kombi-Front-/Endmatter).
/// </summary>
public class ReportBlockOrderTests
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

    private static ReportContext MakeContext(string anlageName = "Anlage 1")
        => ReportContextFactory.CreateForAnlage(
            MakeAnlage(anlageName), new AnlagenInfoViewModel { ProjektName = "Testprojekt" }, new RoomsViewModel());

    private static ReportBlockSpec Spec(ReportBlockId id, string? title = null)
        => new(id, title ?? id.ToString());

    // ── Guard: Vollständigkeit der kanonischen Ordnung ────────────────────────

    [Fact]
    public void Canonical_ContainsEveryBlockIdExactlyOnce()
    {
        // Schlägt fehl, sobald jemand eine neue ReportBlockId ergänzt, ohne sie
        // in ReportBlockOrder.Canonical einzuordnen.
        var all = Enum.GetValues<ReportBlockId>().ToHashSet();
        var canonical = ReportBlockOrder.Canonical.ToList();

        Assert.Equal(canonical.Count, canonical.Distinct().Count());
        Assert.Equal(all, canonical.ToHashSet());
    }

    [Fact]
    public void Sort_OrdnetBeliebigePermutationKanonisch()
    {
        var shuffled = new[]
        {
            Spec(ReportBlockId.FormulaSound),
            Spec(ReportBlockId.RoomBook),
            Spec(ReportBlockId.Wirtschaftlichkeit),
            Spec(ReportBlockId.Vorblaetter),
            Spec(ReportBlockId.DuctLoss),
            Spec(ReportBlockId.Materialauszug),
            Spec(ReportBlockId.Ausschreibung),
        };

        var sorted = ReportBlockOrder.Sort(shuffled).Select(s => s.Id).ToList();

        Assert.Equal(new[]
        {
            ReportBlockId.Vorblaetter,
            ReportBlockId.RoomBook,
            ReportBlockId.DuctLoss,
            ReportBlockId.Ausschreibung,
            ReportBlockId.Materialauszug,
            ReportBlockId.FormulaSound,
            ReportBlockId.Wirtschaftlichkeit,
        }, sorted);
    }

    // ── Zentrale Sortierung im Composer ──────────────────────────────────────

    [Fact]
    public void Build_RendertBloeckeKanonisch_UnabhaengigVonUebergabeReihenfolge()
    {
        // Bewusst verkehrt herum übergeben: Druckverlust vor Raumbuch.
        var specs = new[]
        {
            Spec(ReportBlockId.FormulaDuctLoss, "Formel-Auszug – Druckverlust"),
            Spec(ReportBlockId.DuctLoss, "Druckverlust"),
            Spec(ReportBlockId.RoomBook, "Raumbuch"),
        };

        var doc = MigraDocReportComposer.Build(MakeContext(), specs, includeToc: false);
        var text = ReportTextCollector.CollectText(doc);

        int raumbuch = text.IndexOf("Raumbuch", StringComparison.Ordinal);
        int druckverlust = text.IndexOf("Druckverlust", StringComparison.Ordinal);
        int formeln = text.IndexOf("Formel", StringComparison.Ordinal); // Heading nutzt Gedankenstrich

        Assert.True(raumbuch >= 0 && druckverlust >= 0 && formeln >= 0);
        Assert.True(raumbuch < druckverlust, "Raumbuch (Basis) muss vor dem Druckverlust kommen");
        Assert.True(druckverlust < formeln, "Formeln (Nachweis-Anhang) kommen zuletzt");
    }

    // ── Nummerierung: Einzel-Modus ───────────────────────────────────────────

    [Fact]
    public void CreateSingle_NummeriertLueckenlosInKanonischerOrdnung()
    {
        var plan = ReportDocumentPlan.CreateSingle(new[]
        {
            Spec(ReportBlockId.Sound, "Schall"),
            Spec(ReportBlockId.RoomBook, "Raumbuch"),
            Spec(ReportBlockId.DuctLoss, "Druckverlust"),
        });

        Assert.Equal(new[] { "1", "2", "3" }, plan.Entries.Select(e => e.Number).ToArray());
        Assert.Equal(new[] { "Raumbuch", "Druckverlust", "Schall" },
            plan.Entries.Select(e => e.Title).ToArray());
        Assert.All(plan.Entries, e => Assert.Equal(0, e.Level));
    }

    [Fact]
    public void Build_ErsteUeberschriftBeginntMitNummer_UndSubIstNummeriert()
    {
        var specs = new[] { Spec(ReportBlockId.DuctLoss, "Druckverlust (Zuluft/Abluft)") };

        var doc = MigraDocReportComposer.Build(MakeContext(), specs, includeToc: false);
        var text = ReportTextCollector.CollectText(doc);

        Assert.Contains("1 Druckverlust", text);
        // Block-interne Unterüberschrift bekommt N.M im Einzel-Modus.
        Assert.Contains("1.1 Zuluftseite", text);
    }

    // ── Nummerierung + Aufbau: Kombi-Modus ───────────────────────────────────

    [Fact]
    public void CreateCombined_SchemaFrontmatterAnlagenEndmatter()
    {
        var plan = ReportDocumentPlan.CreateCombined(
            new[] { "Anlage A", "Anlage B" },
            new[]
            {
                Spec(ReportBlockId.Wirtschaftlichkeit),
                Spec(ReportBlockId.ProjectOverview, "Projektübersicht"),
                Spec(ReportBlockId.DuctLoss, "Druckverlust"),
                Spec(ReportBlockId.Vorblaetter),
                Spec(ReportBlockId.Ausschreibung, "Ausschreibung"),
                Spec(ReportBlockId.Pruefbericht),
            });

        var top = plan.Entries.Where(e => e.Level == 0).Select(e => $"{e.Number} {e.Title}").ToList();
        Assert.Equal(new[]
        {
            "1 Vorblätter zur Ausschreibung",
            "2 Projektübersicht",
            "3 Anlage A",
            "4 Anlage B",
            "5 Kostenzusammenstellung",
            "6 Prüfbericht (Projekt)",
            "7 Wirtschaftlichkeit (Projekt)",
        }, top);

        // Blöcke der Anlage A: n.m, ProjectOverview heisst dort "Anlageninfo".
        var anlageA = plan.Entries.Where(e => e.Level == 1 && e.Number.StartsWith("3.")).ToList();
        Assert.Equal(new[] { "3.1 Anlageninfo", "3.2 Druckverlust", "3.3 Ausschreibung" },
            anlageA.Select(e => $"{e.Number} {e.Title}").ToArray());

        // Projektweite Blöcke tauchen NICHT pro Anlage auf.
        Assert.DoesNotContain(plan.Entries, e => e.Level == 1 && e.Title.Contains("Prüfbericht"));
    }

    [Fact]
    public void BuildCombined_VorblaetterVorn_PruefberichtHinten()
    {
        var contexts = new List<(ReportContext, string)>
        {
            (MakeContext("Anlage A"), "Anlage A"),
            (MakeContext("Anlage B"), "Anlage B"),
        };
        var specs = new[]
        {
            Spec(ReportBlockId.Pruefbericht, "Prüfbericht"),
            Spec(ReportBlockId.ProjectOverview, "Projektübersicht"),
            Spec(ReportBlockId.Temperaturen, "Temperaturen"),
        };

        var doc = MigraDocReportComposer.BuildCombined(contexts, specs, includeToc: false);
        var text = ReportTextCollector.CollectText(doc);

        int pruef = text.IndexOf("Prüfbericht (Projekt)", StringComparison.Ordinal);
        int anlageB = text.IndexOf("Anlage B", StringComparison.Ordinal);
        Assert.True(pruef > anlageB, "Prüfbericht (Endmatter) muss nach der letzten Anlage kommen");
    }

    [Fact]
    public void BuildCombined_TocEnthaeltNummernUndKostenzusammenstellung()
    {
        var contexts = new List<(ReportContext, string)>
        {
            (MakeContext("Anlage A"), "Anlage A"),
        };
        var specs = new[]
        {
            Spec(ReportBlockId.ProjectOverview, "Projektübersicht"),
            Spec(ReportBlockId.Ausschreibung, "Ausschreibung"),
        };

        var doc = MigraDocReportComposer.BuildCombined(contexts, specs, includeToc: true);
        var text = ReportTextCollector.CollectText(doc);

        Assert.Contains("Inhaltsverzeichnis", text);
        Assert.Contains("1 Projektübersicht", text);
        Assert.Contains("2 Anlage A", text);
        Assert.Contains("2.1 Anlageninfo", text);
        Assert.Contains("3 Kostenzusammenstellung", text); // fehlte im alten Kombi-TOC
    }

    // ── Vorblätter: interne Kapitel als N.M ──────────────────────────────────

    [Fact]
    public void Vorblaetter_InterneKapitelBekommenSubNummern()
    {
        var anlage = MakeAnlage();
        var info = new AnlagenInfoViewModel();
        var vorblaetter = new Lueftungstool.Wpf.ViewModels.Tender.VorblaetterViewModel(
            info,
            () => new List<AnlageContentVm> { anlage },
            () => new Lueftungstool.Wpf.Settings.AppSettings(),
            new Lueftungstool.Wpf.Persistence.Tender.VorblattTemplateStore(
                Path.Combine(Path.GetTempPath(), "vcalc-tests", Guid.NewGuid().ToString("N"), "v.json")));
        vorblaetter.Chapters.First(c => c.Key == "vb-apparate")
            .Fields.First(f => f.Key == "VAP.Gehaeuse").Text = "Spezifikation";

        var ctx = ReportContextFactory.CreateForAnlage(
            anlage, new AnlagenInfoViewModel(), new RoomsViewModel());
        ctx = ctx with { Vorblaetter = ReportContextFactory.BuildVorblaetterSnapshot(vorblaetter) };

        var doc = MigraDocReportComposer.Build(
            ctx, new[] { Spec(ReportBlockId.Vorblaetter, "Vorblätter") }, includeToc: false);
        var text = ReportTextCollector.CollectText(doc);

        // Vorblätter = Kapitel 1; interne Kapitel (Titelblatt-Gruppe etc.) = 1.1, 1.2 …
        Assert.Contains("1.1 ", text);
        Assert.Contains("Vorbedingungen für Ausschreibung", text);
    }
}
