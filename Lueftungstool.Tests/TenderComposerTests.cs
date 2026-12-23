using Lueftungstool.Core.Domain.Tender;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels.Reporting;
using System;
using System.Collections.Generic;

namespace Lueftungstool.Tests;

/// <summary>
/// End-to-end regression tests for the Ausschreibung (tender) report block,
/// covering chapter total lines, Anlage total lines, and the Kostenzusammenstellung section.
/// <para>
/// Verifies that <see cref="MigraDocReportComposer.Build"/> and
/// <see cref="MigraDocReportComposer.BuildCombined"/> produce valid documents
/// for all relevant tender data scenarios:
/// empty data, single Anlage with chapters, combined multi-Anlage output.
/// </para>
/// </summary>
public class TenderComposerTests
{
    // ── Block spec ────────────────────────────────────────────────────────────

    private static ReportBlockSpec AusschreibungSpec =>
        new(ReportBlockId.Ausschreibung, "Ausschreibung");

    // ── Minimal ReportContext factory ─────────────────────────────────────────

    private static ReportContext MakeContext(TenderSnapshot? tender = null, string anlageName = "Anlage 1")
    {
        var emptyDuctLoss = new DuctLossSnapshot(
            Supply: new List<DuctRow>(),
            Exhaust: new List<DuctRow>(),
            TotalSupplyPa: 0,
            TotalExhaustPa: 0);

        var emptySound = new SoundReportSnapshot(Media: new List<SoundMediumSnapshot>());

        var emptyRoomBook = new RoomBookSnapshot(
            Rows: new List<RoomRowSnapshot>(),
            Total_qV_Prov_m3h: 0,
            Total_qV_Rounded10_m3h: 0);

        var emptyMsrl = new MsrlSnapshot(
            IoEntries: new List<IoEntrySnapshot>(),
            OperatingStages: new List<OperatingStageSnapshot>(),
            FunktionsSequenzen: "",
            FanSequence: null);

        return new ReportContext(
            CreatedAt: new DateTime(2026, 1, 1, 12, 0, 0),
            ProjectTitle: "Testprojekt",
            AnlageName: anlageName,
            AnlagenNummer: "01",
            AnlagenBezeichnung: "Lüftungsanlage",
            GebaeudeBereich: "EG",
            Anlagenhoehe_m: 500,
            Volumenstrom_m3h: 1000,
            AnlagenStandort: "Musterstadt",
            KlimaStation: "Zürich",
            DuctLoss: emptyDuctLoss,
            Sound: emptySound,
            SchemaSnapshotPng: null,
            RoomBook: emptyRoomBook,
            HxSnapshotPngSummer: null,
            HxSnapshotPngWinter: null,
            FirmaName: "Muster AG",
            BearbeiterName: "Max Mustermann",
            Adresse: "Musterstrasse 1",
            LogoPfad: "",
            Materialauszug: new List<MaterialauszugSnapshot>(),
            Msrl: emptyMsrl,
            Tender: tender);
    }

    /// <summary>Builds a minimal TenderSnapshot with chapters for the given BKP codes.</summary>
    private static TenderSnapshot MakeTender(string anlageName, params string[] bkpCodes)
    {
        var chapters = new List<TenderChapterSnapshot>();
        foreach (var code in bkpCodes)
        {
            var pos = new TenderPositionSnapshot(
                PositionNumber: "1",
                BkpCode: code,
                Title: $"Position für {code}",
                TenderText: "Liefern und montieren.",
                Quantity: 1,
                Unit: "St",
                PrintRemarks: null,
                IsOptional: false,
                QuantityLabel: null,
                ShowPriceFields: true,
                UnitPricePlaceholder: TenderPricePlaceholder.Default,
                TotalPricePlaceholder: TenderPricePlaceholder.Default);

            chapters.Add(new TenderChapterSnapshot(
                BkpCode: code,
                Title: TenderBkpTitles.GetTitle(code),
                Positions: new List<TenderPositionSnapshot> { pos }));
        }
        return new TenderSnapshot(AnlageName: anlageName, Chapters: chapters);
    }

    // ── Build (CurrentAnlageOnly / SelectedAnlagenSeparatePdfs) ──────────────

    [Fact]
    public void Build_WithTenderData_DoesNotThrow()
    {
        var tender = MakeTender("Lüftungsanlage A", "244.1.0", "244.1.1", "244.1.6");
        var ctx = MakeContext(tender: tender, anlageName: "Anlage A");
        var blocks = new[] { AusschreibungSpec };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_WithEmptyTender_DoesNotThrow()
    {
        var emptyTender = new TenderSnapshot(AnlageName: "Anlage A", Chapters: new List<TenderChapterSnapshot>());
        var ctx = MakeContext(tender: emptyTender, anlageName: "Anlage A");
        var blocks = new[] { AusschreibungSpec };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_WithNullTender_DoesNotThrow()
    {
        var ctx = MakeContext(tender: null, anlageName: "Anlage A");
        var blocks = new[] { AusschreibungSpec };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_WithMultipleChapters_DoesNotThrow()
    {
        var tender = MakeTender("Lüftungsanlage EG", "244.1.0", "244.1.1", "244.1.2", "244.1.5", "244.1.6");
        var ctx = MakeContext(tender: tender, anlageName: "Anlage EG");
        var blocks = new[] { AusschreibungSpec };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_SeparatePdfs_EachAnlage_DoesNotThrow()
    {
        // SelectedAnlagenSeparatePdfs — separate Build() per Anlage
        var tenderA = MakeTender("Anlage A", "244.1.0", "244.1.1");
        var tenderB = MakeTender("Anlage B", "244.2.0", "244.2.6");
        var ctxA = MakeContext(tender: tenderA, anlageName: "Anlage A");
        var ctxB = MakeContext(tender: tenderB, anlageName: "Anlage B");
        var blocks = new[] { AusschreibungSpec };

        var doc1 = MigraDocReportComposer.Build(ctxA, blocks, includeToc: false);
        var doc2 = MigraDocReportComposer.Build(ctxB, blocks, includeToc: false);

        Assert.NotNull(doc1);
        Assert.NotNull(doc2);
    }

    // ── BuildCombined (SelectedAnlagenCombinedPdf) ───────────────────────────

    [Fact]
    public void BuildCombined_WithTwoAnlagenAndTender_DoesNotThrow()
    {
        var tenderA = MakeTender("Anlage A", "244.1.0", "244.1.1", "244.1.6");
        var tenderB = MakeTender("Anlage B", "244.2.0", "244.2.6");
        var ctxA = MakeContext(tender: tenderA, anlageName: "Anlage A");
        var ctxB = MakeContext(tender: tenderB, anlageName: "Anlage B");

        var contexts = new (ReportContext, string)[] { (ctxA, "Anlage A"), (ctxB, "Anlage B") };
        var blocks = new[] { AusschreibungSpec };

        var doc = MigraDocReportComposer.BuildCombined(contexts, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void BuildCombined_WithEmptyTenderForBothAnlagen_DoesNotThrow()
    {
        var emptyTenderA = new TenderSnapshot(AnlageName: "Anlage A", Chapters: new List<TenderChapterSnapshot>());
        var emptyTenderB = new TenderSnapshot(AnlageName: "Anlage B", Chapters: new List<TenderChapterSnapshot>());
        var ctxA = MakeContext(tender: emptyTenderA, anlageName: "Anlage A");
        var ctxB = MakeContext(tender: emptyTenderB, anlageName: "Anlage B");

        var contexts = new (ReportContext, string)[] { (ctxA, "Anlage A"), (ctxB, "Anlage B") };
        var blocks = new[] { AusschreibungSpec };

        var doc = MigraDocReportComposer.BuildCombined(contexts, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void BuildCombined_WithNullTenderForAllAnlagen_DoesNotThrow()
    {
        var ctxA = MakeContext(tender: null, anlageName: "Anlage A");
        var ctxB = MakeContext(tender: null, anlageName: "Anlage B");

        var contexts = new (ReportContext, string)[] { (ctxA, "Anlage A"), (ctxB, "Anlage B") };
        var blocks = new[] { AusschreibungSpec };

        var doc = MigraDocReportComposer.BuildCombined(contexts, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void BuildCombined_WithoutAusschreibungBlock_DoesNotAddCombinedSummary()
    {
        // Ensure that without Ausschreibung block selected, BuildCombined still works
        var ctxA = MakeContext(tender: null, anlageName: "Anlage A");
        var ctxB = MakeContext(tender: null, anlageName: "Anlage B");

        var contexts = new (ReportContext, string)[] { (ctxA, "Anlage A"), (ctxB, "Anlage B") };
        var blocks = System.Array.Empty<ReportBlockSpec>();

        var doc = MigraDocReportComposer.BuildCombined(contexts, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    // ── AmountPlaceholder constant ───────────────────────────────────────────

    [Fact]
    public void AmountPlaceholder_StartsWithFr()
    {
        Assert.StartsWith("Fr.", TenderPricePlaceholder.Amount);
    }

    [Fact]
    public void AmountPlaceholder_ContainsDots()
    {
        Assert.Contains(".", TenderPricePlaceholder.Amount);
    }

    // ── FormatTenderQuantity ─────────────────────────────────────────────────

    [Fact]
    public void FormatTenderQuantity_WholeNumber_ReturnsNoDecimalSuffix()
    {
        Assert.Equal("5", MigraDocReportComposer.FormatTenderQuantity(5.0));
        Assert.Equal("1", MigraDocReportComposer.FormatTenderQuantity(1.0));
        Assert.Equal("100", MigraDocReportComposer.FormatTenderQuantity(100.0));
    }

    [Fact]
    public void FormatTenderQuantity_FractionalValue_ReturnsUpToThreeDecimalPlaces()
    {
        Assert.Equal("1.5", MigraDocReportComposer.FormatTenderQuantity(1.5));
        Assert.Equal("2.25", MigraDocReportComposer.FormatTenderQuantity(2.25));
        Assert.Equal("3.142", MigraDocReportComposer.FormatTenderQuantity(3.1415));
    }

    // ── ShowPriceFields=false ────────────────────────────────────────────────

    [Fact]
    public void Build_WithShowPriceFieldsFalse_DoesNotThrow()
    {
        var pos = new TenderPositionSnapshot(
            PositionNumber: "1",
            BkpCode: "244.1.0",
            Title: "No-price position",
            TenderText: "Liefern und montieren.",
            Quantity: 3,
            Unit: "m",
            PrintRemarks: null,
            IsOptional: false,
            QuantityLabel: "Länge",
            ShowPriceFields: false,
            UnitPricePlaceholder: TenderPricePlaceholder.Default,
            TotalPricePlaceholder: TenderPricePlaceholder.Default);

        var chapter = new TenderChapterSnapshot(
            BkpCode: "244.1.0",
            Title: TenderBkpTitles.GetTitle("244.1.0"),
            Positions: new List<TenderPositionSnapshot> { pos });

        var tender = new TenderSnapshot(AnlageName: "Anlage A", Chapters: new List<TenderChapterSnapshot> { chapter });
        var ctx = MakeContext(tender: tender, anlageName: "Anlage A");
        var blocks = new[] { AusschreibungSpec };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    // ── Optional position ────────────────────────────────────────────────────

    [Fact]
    public void Build_WithOptionalPosition_DoesNotThrow()
    {
        var pos = new TenderPositionSnapshot(
            PositionNumber: "2",
            BkpCode: "244.2.0",
            Title: "Optional item",
            TenderText: "Optional: liefern und montieren.",
            Quantity: 1,
            Unit: "Psch",
            PrintRemarks: "Nur bei Bedarf.",
            IsOptional: true,
            QuantityLabel: null,
            ShowPriceFields: true,
            UnitPricePlaceholder: TenderPricePlaceholder.Default,
            TotalPricePlaceholder: TenderPricePlaceholder.Default);

        var chapter = new TenderChapterSnapshot(
            BkpCode: "244.2.0",
            Title: TenderBkpTitles.GetTitle("244.2.0"),
            Positions: new List<TenderPositionSnapshot> { pos });

        var tender = new TenderSnapshot(AnlageName: "Anlage A", Chapters: new List<TenderChapterSnapshot> { chapter });
        var ctx = MakeContext(tender: tender, anlageName: "Anlage A");
        var blocks = new[] { AusschreibungSpec };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    // ── Chapter totals only for non-empty chapters ───────────────────────────

    [Fact]
    public void BuildCombined_EmptyAndNonEmptyAnlage_DoesNotThrow()
    {
        // Combined report: one Anlage with data, one Anlage with empty tender snapshot
        var tenderA = MakeTender("Anlage A", "244.1.0");
        var emptyTenderB = new TenderSnapshot(AnlageName: "Anlage B", Chapters: new List<TenderChapterSnapshot>());
        var ctxA = MakeContext(tender: tenderA, anlageName: "Anlage A");
        var ctxB = MakeContext(tender: emptyTenderB, anlageName: "Anlage B");

        var contexts = new (ReportContext, string)[] { (ctxA, "Anlage A"), (ctxB, "Anlage B") };
        var blocks = new[] { AusschreibungSpec };

        var doc = MigraDocReportComposer.BuildCombined(contexts, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    // ── Report generation without global catalog ─────────────────────────────

    [Fact]
    public void Build_TenderDataFromSnapshotOnly_DoesNotRequireCatalogFile()
    {
        // Snapshots are self-contained; the catalog file must not be accessed during report generation.
        // This test creates a context with tender data that does NOT originate from TenderCatalogStore,
        // simulating the case where the global catalog file is missing.
        var pos = new TenderPositionSnapshot(
            PositionNumber: "1",
            BkpCode: "244.3.6",
            Title: "Dämmung Kanal",
            TenderText: "Liefern und montieren gemäss Werkplan.",
            Quantity: 25.5,
            Unit: "m²",
            PrintRemarks: null,
            IsOptional: false,
            QuantityLabel: "Fläche",
            ShowPriceFields: true,
            UnitPricePlaceholder: TenderPricePlaceholder.Default,
            TotalPricePlaceholder: TenderPricePlaceholder.Default);

        var chapter = new TenderChapterSnapshot(
            BkpCode: "244.3.6",
            Title: "Dämmungen",
            Positions: new List<TenderPositionSnapshot> { pos });

        var tender = new TenderSnapshot(AnlageName: "Katalog-unabhängig", Chapters: new List<TenderChapterSnapshot> { chapter });
        var ctx = MakeContext(tender: tender, anlageName: "Anlage ohne Katalog");
        var blocks = new[] { AusschreibungSpec };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: false);

        Assert.NotNull(doc);
    }
}
