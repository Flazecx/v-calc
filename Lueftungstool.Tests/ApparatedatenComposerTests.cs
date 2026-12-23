using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels.Reporting;
using System;
using System.Collections.Generic;

namespace Lueftungstool.Tests;

/// <summary>
/// End-to-end regression tests for the Apparatedaten report block.
/// <para>
/// Verifies that <see cref="MigraDocReportComposer.Build"/> and
/// <see cref="MigraDocReportComposer.BuildCombined"/> produce valid documents
/// for all relevant data scenarios: null/empty data, all device types,
/// seasonal parameter sets, missing air-state information, and all three
/// output modes (CurrentAnlageOnly, SelectedAnlagenCombinedPdf, SelectedAnlagenSeparatePdfs).
/// </para>
/// <para>
/// Covers the validation cases defined in the issue:
/// Fall 1 – einfache Anlage, Fall 2 – gemischte Apparate,
/// Fall 3 – saisonale Daten, Fall 4 – fehlende Teilinformationen,
/// Fall 5 – verschiedene Output-Modi.
/// </para>
/// </summary>
public class ApparatedatenComposerTests
{
    // ── Block spec helper ─────────────────────────────────────────────────────

    private static ReportBlockSpec ApparatedatenSpec =>
        new(ReportBlockId.Apparatedaten, "Apparatedaten");

    // ── Minimal ReportContext factory ─────────────────────────────────────────

    /// <summary>
    /// Builds a minimal but valid <see cref="ReportContext"/> with the given
    /// <paramref name="apparatedaten"/> snapshot.  All other fields are
    /// set to empty/zero equivalents so that only the Apparatedaten block
    /// exercises its own rendering path.
    /// </summary>
    private static ReportContext MakeContext(
        ApparatedatenSnapshot? apparatedaten = null,
        string anlageName = "Anlage 1")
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
            Apparatedaten: apparatedaten);
    }

    /// <summary>
    /// Builds an <see cref="ApparatReportSnapshot"/> with all required fields
    /// and the given optional parameters.
    /// </summary>
    private static ApparatReportSnapshot MakeApparat(
        string id = "1",
        string name = "Gerät",
        string typLabel = "Filter",
        string mediumCode = "ZUL",
        AirStateSnapshot? entry = null,
        AirStateSnapshot? exit = null,
        IReadOnlyList<ApparatValueSnapshot>? inputValues = null,
        IReadOnlyList<ApparatValueSnapshot>? calculatedValues = null,
        bool isActive = true,
        double requiredDpPa = 0)
        => new ApparatReportSnapshot(
            Id: id,
            RefKey: $"{mediumCode}{id}",
            Name: name,
            TypLabel: typLabel,
            IsActiveInCurrentSeason: isActive,
            ActiveSummer: true,
            ActiveWinter: true,
            IncludePressure: true,
            IncludeSound: false,
            LinkId: "",
            ParamsSummary: "",
            StatusText: "",
            CondensationWarning: "",
            RequiredDpPa: requiredDpPa,
            AirStateEntry: entry,
            AirStateExit: exit,
            InputValues: inputValues ?? new List<ApparatValueSnapshot>(),
            CalculatedValues: calculatedValues ?? new List<ApparatValueSnapshot>());

    private static AirStateSnapshot MakeAirState(double t = 20, double rh = 50, double x = 7.2, double h = 38.3)
        => new AirStateSnapshot(
            Temperature_C: t,
            RelativeHumidity: rh,
            AbsoluteHumidity_gPerKg: x,
            Enthalpy_kJPerKg: h);

    // ── Fall 4: fehlende Teilinformationen ────────────────────────────────────

    [Fact]
    public void Build_NullApparatedaten_DoesNotThrow()
    {
        var ctx = MakeContext(apparatedaten: null);
        var blocks = new[] { ApparatedatenSpec };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_EmptyMedienList_DoesNotThrow()
    {
        var snap = new ApparatedatenSnapshot(
            Saisonlabel: "Sommer",
            Berechnungsstand: "2026-01-01 12:00",
            Medien: new List<ApparateMediumSnapshot>());

        var ctx = MakeContext(snap);
        var blocks = new[] { ApparatedatenSpec };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_DeviceWithoutAirStates_DoesNotThrow()
    {
        // Fall 4: Apparat without InletState or OutletState
        var apparat = MakeApparat(entry: null, exit: null);
        var medien = new List<ApparateMediumSnapshot>
        {
            new("ZUL", new List<ApparatReportSnapshot> { apparat })
        };
        var snap = new ApparatedatenSnapshot("Sommer", "2026-01-01", medien);

        var ctx = MakeContext(snap);
        var blocks = new[] { ApparatedatenSpec };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_DeviceWithoutCalculatedValues_DoesNotThrow()
    {
        // Fall 4: Apparat without calculated values
        var apparat = MakeApparat(calculatedValues: new List<ApparatValueSnapshot>());
        var medien = new List<ApparateMediumSnapshot>
        {
            new("ZUL", new List<ApparatReportSnapshot> { apparat })
        };
        var snap = new ApparatedatenSnapshot("Sommer", "2026-01-01", medien);

        var ctx = MakeContext(snap);
        var blocks = new[] { ApparatedatenSpec };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_DeviceWithoutInputValues_DoesNotThrow()
    {
        // Fall 4: Apparat without input values
        var apparat = MakeApparat(inputValues: new List<ApparatValueSnapshot>());
        var medien = new List<ApparateMediumSnapshot>
        {
            new("ZUL", new List<ApparatReportSnapshot> { apparat })
        };
        var snap = new ApparatedatenSnapshot("Sommer", "2026-01-01", medien);

        var ctx = MakeContext(snap);
        var blocks = new[] { ApparatedatenSpec };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    // ── Fall 1: einfache Anlage ───────────────────────────────────────────────

    [Fact]
    public void Build_SingleStrang_FewDevices_NoSeasonal_DoesNotThrow()
    {
        // Fall 1: single Strang (ZUL), 2 devices, no seasonal data
        var filter = MakeApparat("1", "Einlassfilter", "Filter", "ZUL",
            entry: MakeAirState(0), exit: MakeAirState(1));
        var vent = MakeApparat("2", "Zuluftventilator", "Ventilator", "ZUL",
            entry: MakeAirState(20), exit: MakeAirState(20),
            calculatedValues: new List<ApparatValueSnapshot>
            {
                new("required_dp_Pa", "Erforderl. Druckdiff.", "Pa", "350")
            });

        var medien = new List<ApparateMediumSnapshot>
        {
            new("ZUL", new List<ApparatReportSnapshot> { filter, vent })
        };
        var snap = new ApparatedatenSnapshot("Sommer", "2026-01-01", medien);

        var ctx = MakeContext(snap);
        var blocks = new[] { ApparatedatenSpec };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    // ── Fall 2: gemischte Apparate ────────────────────────────────────────────

    [Fact]
    public void Build_Filter_DoesNotThrow()
    {
        var apparat = MakeApparat(typLabel: "Filter",
            inputValues: new List<ApparatValueSnapshot>
            {
                new("dp_Pa", "Druckverlust", "Pa", "120")
            });
        var ctx = MakeContext(MakeSnapWithApparat("AUL", apparat));
        var doc = MigraDocReportComposer.Build(ctx, new[] { ApparatedatenSpec }, includeToc: false);
        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_Schalldaempfer_DoesNotThrow()
    {
        var apparat = MakeApparat(typLabel: "Schalldämpfer",
            inputValues: new List<ApparatValueSnapshot>
            {
                new("length_m", "Länge", "m", "1.0")
            });
        var ctx = MakeContext(MakeSnapWithApparat("ZUL", apparat));
        var doc = MigraDocReportComposer.Build(ctx, new[] { ApparatedatenSpec }, includeToc: false);
        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_Ventilator_DoesNotThrow()
    {
        var apparat = MakeApparat(typLabel: "Ventilator", requiredDpPa: 350,
            inputValues: new List<ApparatValueSnapshot>
            {
                new("eta", "Wirkungsgrad", "%", "65")
            },
            calculatedValues: new List<ApparatValueSnapshot>
            {
                new("required_dp_Pa", "Erforderl. Druckdiff.", "Pa", "350"),
                new("P_el_W", "Elektrische Leistung", "W", "800")
            });
        var ctx = MakeContext(MakeSnapWithApparat("ZUL", apparat));
        var doc = MigraDocReportComposer.Build(ctx, new[] { ApparatedatenSpec }, includeToc: false);
        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_Lufterhitzer_DoesNotThrow()
    {
        var apparat = MakeApparat(typLabel: "Lufterhitzer",
            entry: MakeAirState(-8, 80, 2.0, 5.0),
            exit: MakeAirState(20, 30, 2.0, 25.5),
            inputValues: new List<ApparatValueSnapshot>
            {
                new("t_out", "Austrittstemperatur", "°C", "20")
            },
            calculatedValues: new List<ApparatValueSnapshot>
            {
                new("P_heat_W", "Heizleistung", "W", "5000")
            });
        var ctx = MakeContext(MakeSnapWithApparat("ZUL", apparat));
        var doc = MigraDocReportComposer.Build(ctx, new[] { ApparatedatenSpec }, includeToc: false);
        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_Luftkuehler_DoesNotThrow()
    {
        var apparat = MakeApparat(typLabel: "Luftkühler",
            entry: MakeAirState(32, 45, 13.0, 65.0),
            exit: MakeAirState(16, 90, 10.2, 42.0),
            inputValues: new List<ApparatValueSnapshot>
            {
                new("t_out", "Austrittstemperatur", "°C", "16")
            },
            calculatedValues: new List<ApparatValueSnapshot>
            {
                new("P_cool_W", "Kühlleistung", "W", "8000")
            });
        var ctx = MakeContext(MakeSnapWithApparat("ZUL", apparat));
        var doc = MigraDocReportComposer.Build(ctx, new[] { ApparatedatenSpec }, includeToc: false);
        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_AllDeviceTypes_MultipleMedia_DoesNotThrow()
    {
        // Fall 2: mixed device types, multiple media (AUL, ZUL, ABL, FOL)
        var aulDevices = new List<ApparatReportSnapshot>
        {
            MakeApparat("1", "Aussenluftfilter", "Filter", "AUL",
                entry: MakeAirState(-5, 80), exit: MakeAirState(-4, 78))
        };
        var zulDevices = new List<ApparatReportSnapshot>
        {
            MakeApparat("2", "Erhitzer",   "Lufterhitzer", "ZUL",
                entry: MakeAirState(-4, 78), exit: MakeAirState(20, 30)),
            MakeApparat("3", "Kühler",     "Luftkühler",   "ZUL",
                entry: MakeAirState(32, 45), exit: MakeAirState(16, 90)),
            MakeApparat("4", "Zuluftvent", "Ventilator",   "ZUL",
                requiredDpPa: 300,
                calculatedValues: new List<ApparatValueSnapshot>
                {
                    new("required_dp_Pa", "Erforderl. Druckdiff.", "Pa", "300")
                })
        };
        var ablDevices = new List<ApparatReportSnapshot>
        {
            MakeApparat("5", "Schall ABL", "Schalldämpfer", "ABL"),
            MakeApparat("6", "Abluftvent", "Ventilator",    "ABL",
                requiredDpPa: 280,
                calculatedValues: new List<ApparatValueSnapshot>
                {
                    new("required_dp_Pa", "Erforderl. Druckdiff.", "Pa", "280")
                })
        };
        var folDevices = new List<ApparatReportSnapshot>
        {
            MakeApparat("7", "Fortluftfilter", "Filter", "FOL")
        };

        var medien = new List<ApparateMediumSnapshot>
        {
            new("AUL", aulDevices),
            new("ZUL", zulDevices),
            new("ABL", ablDevices),
            new("FOL", folDevices)
        };
        var snap = new ApparatedatenSnapshot("Sommer", "2026-01-01 12:00", medien);

        var ctx = MakeContext(snap);
        var blocks = new[] { ApparatedatenSpec };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    // ── Fall 3: saisonale Daten ────────────────────────────────────────────────

    [Fact]
    public void Build_SommerSaisonlabel_DoesNotThrow()
    {
        var apparat = MakeApparat(
            inputValues: new List<ApparatValueSnapshot>
            {
                new("t_out", "Austrittstemperatur", "°C", "22")  // summer override
            });
        var snap = new ApparatedatenSnapshot(
            Saisonlabel: "Sommer",
            Berechnungsstand: "2026-01-01 12:00",
            Medien: new List<ApparateMediumSnapshot> { new("ZUL", new List<ApparatReportSnapshot> { apparat }) });

        var ctx = MakeContext(snap);
        var doc = MigraDocReportComposer.Build(ctx, new[] { ApparatedatenSpec }, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_WinterSaisonlabel_DoesNotThrow()
    {
        var apparat = MakeApparat(
            isActive: true,
            inputValues: new List<ApparatValueSnapshot>
            {
                new("t_out", "Austrittstemperatur", "°C", "18")  // winter override
            });
        var snap = new ApparatedatenSnapshot(
            Saisonlabel: "Winter",
            Berechnungsstand: "2026-01-01 12:00",
            Medien: new List<ApparateMediumSnapshot> { new("ZUL", new List<ApparatReportSnapshot> { apparat }) });

        var ctx = MakeContext(snap);
        var doc = MigraDocReportComposer.Build(ctx, new[] { ApparatedatenSpec }, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_InactiveDeviceInCurrentSeason_DoesNotThrow()
    {
        // Fall 3: device inactive in current season (summer-only device in winter context)
        var apparat = MakeApparat(isActive: false);
        var snap = new ApparatedatenSnapshot(
            Saisonlabel: "Winter",
            Berechnungsstand: "2026-01-01",
            Medien: new List<ApparateMediumSnapshot> { new("ZUL", new List<ApparatReportSnapshot> { apparat }) });

        var ctx = MakeContext(snap);
        var doc = MigraDocReportComposer.Build(ctx, new[] { ApparatedatenSpec }, includeToc: false);

        Assert.NotNull(doc);
    }

    // ── Fall 5: Output-Modi ───────────────────────────────────────────────────

    [Fact]
    public void Build_CurrentAnlageOnly_WithApparatedaten_DoesNotThrow()
    {
        // Fall 5: CurrentAnlageOnly – single Build() call
        var snap = MakeSimpleSnapshot("Sommer");
        var ctx = MakeContext(snap, "Anlage EG");
        var blocks = new[] { ApparatedatenSpec };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_CurrentAnlageOnly_WithTableOfContents_DoesNotThrow()
    {
        // Fall 5: CurrentAnlageOnly with TOC
        var snap = MakeSimpleSnapshot("Sommer");
        var ctx = MakeContext(snap, "Anlage EG");
        var blocks = new[] { ApparatedatenSpec };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: true);

        Assert.NotNull(doc);
    }

    [Fact]
    public void BuildCombined_TwoAnlagen_WithApparatedaten_DoesNotThrow()
    {
        // Fall 5: SelectedAnlagenCombinedPdf – two contexts via BuildCombined()
        var ctx1 = MakeContext(MakeSimpleSnapshot("Sommer"), "Anlage EG");
        var ctx2 = MakeContext(MakeSimpleSnapshot("Sommer"), "Anlage OG");
        var contexts = new List<(ReportContext ctx, string anlageName)>
        {
            (ctx1, "Anlage EG"),
            (ctx2, "Anlage OG")
        };
        var blocks = new[] { ApparatedatenSpec };

        var doc = MigraDocReportComposer.BuildCombined(contexts, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void BuildCombined_TwoAnlagen_NullApparatedaten_DoesNotThrow()
    {
        // Fall 5: CombinedPdf where Apparatedaten is null in both contexts
        var ctx1 = MakeContext(null, "Anlage EG");
        var ctx2 = MakeContext(null, "Anlage OG");
        var contexts = new List<(ReportContext ctx, string anlageName)>
        {
            (ctx1, "Anlage EG"),
            (ctx2, "Anlage OG")
        };
        var blocks = new[] { ApparatedatenSpec };

        var doc = MigraDocReportComposer.BuildCombined(contexts, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void BuildCombined_TwoAnlagen_MixedApparatedaten_DoesNotThrow()
    {
        // Fall 5: CombinedPdf – one context has data, one has null Apparatedaten
        var ctx1 = MakeContext(MakeSimpleSnapshot("Sommer"), "Anlage EG");
        var ctx2 = MakeContext(null, "Anlage OG");
        var contexts = new List<(ReportContext ctx, string anlageName)>
        {
            (ctx1, "Anlage EG"),
            (ctx2, "Anlage OG")
        };
        var blocks = new[] { ApparatedatenSpec };

        var doc = MigraDocReportComposer.BuildCombined(contexts, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_SeparatePdfs_EachAnlage_DoesNotThrow()
    {
        // Fall 5: SelectedAnlagenSeparatePdfs – separate Build() call per Anlage
        var ctx1 = MakeContext(MakeSimpleSnapshot("Sommer"), "Anlage EG");
        var ctx2 = MakeContext(MakeSimpleSnapshot("Winter"), "Anlage OG");
        var blocks = new[] { ApparatedatenSpec };

        var doc1 = MigraDocReportComposer.Build(ctx1, blocks, includeToc: false);
        var doc2 = MigraDocReportComposer.Build(ctx2, blocks, includeToc: false);

        Assert.NotNull(doc1);
        Assert.NotNull(doc2);
    }

    [Fact]
    public void Build_SeparatePdfs_DifferentSeasons_ProduceIndependentDocuments()
    {
        // Fall 5: SeparatePdfs – summer and winter contexts are independent
        var ctxSummer = MakeContext(MakeSimpleSnapshot("Sommer"), "Anlage EG");
        var ctxWinter  = MakeContext(MakeSimpleSnapshot("Winter"), "Anlage EG");
        var blocks = new[] { ApparatedatenSpec };

        var docSummer = MigraDocReportComposer.Build(ctxSummer, blocks, includeToc: false);
        var docWinter  = MigraDocReportComposer.Build(ctxWinter,  blocks, includeToc: false);

        Assert.NotNull(docSummer);
        Assert.NotNull(docWinter);
        // The two documents are different object instances (no shared state)
        Assert.NotSame(docSummer, docWinter);
    }

    // ── Block ordering / pipeline regression ─────────────────────────────────

    [Fact]
    public void Build_ApparatedatenCombinedWithOtherBlocks_DoesNotThrow()
    {
        // Ensures the Apparatedaten block does not break pipeline when combined
        // with ProjectOverview and SchemaSnapshot (the most common combination).
        var snap = MakeSimpleSnapshot("Sommer");
        var ctx = MakeContext(snap);
        var blocks = new[]
        {
            new ReportBlockSpec(ReportBlockId.ProjectOverview,  "Projektübersicht"),
            new ReportBlockSpec(ReportBlockId.SchemaSnapshot,   "Schema"),
            ApparatedatenSpec
        };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: true);

        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_ApparatedatenBetweenOtherBlocks_DoesNotThrow()
    {
        // Regression: Apparatedaten sandwiched between other blocks must not
        // corrupt section/page state for the following blocks.
        var snap = MakeSimpleSnapshot("Sommer");
        var ctx = MakeContext(snap);
        var blocks = new[]
        {
            new ReportBlockSpec(ReportBlockId.ProjectOverview, "Projektübersicht"),
            ApparatedatenSpec,
            new ReportBlockSpec(ReportBlockId.FormulaDuctLoss, "Formel – Druckverlust")
        };

        var doc = MigraDocReportComposer.Build(ctx, blocks, includeToc: false);

        Assert.NotNull(doc);
    }

    // ── Air-state display ─────────────────────────────────────────────────────

    [Fact]
    public void Build_DeviceWithBothAirStates_DoesNotThrow()
    {
        var apparat = MakeApparat(
            entry: MakeAirState(t: 20, rh: 50, x: 7.2, h: 38.3),
            exit:  MakeAirState(t: 19, rh: 52, x: 7.2, h: 37.2));
        var ctx = MakeContext(MakeSnapWithApparat("ZUL", apparat));
        var doc = MigraDocReportComposer.Build(ctx, new[] { ApparatedatenSpec }, includeToc: false);
        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_DeviceWithOnlyEntryAirState_DoesNotThrow()
    {
        // Fall 4: only InletState provided, OutletState is null
        var apparat = MakeApparat(
            entry: MakeAirState(),
            exit: null);
        var ctx = MakeContext(MakeSnapWithApparat("ZUL", apparat));
        var doc = MigraDocReportComposer.Build(ctx, new[] { ApparatedatenSpec }, includeToc: false);
        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_DeviceWithOnlyExitAirState_DoesNotThrow()
    {
        // Fall 4: only OutletState provided, InletState is null
        var apparat = MakeApparat(
            entry: null,
            exit:  MakeAirState());
        var ctx = MakeContext(MakeSnapWithApparat("ZUL", apparat));
        var doc = MigraDocReportComposer.Build(ctx, new[] { ApparatedatenSpec }, includeToc: false);
        Assert.NotNull(doc);
    }

    // ── Condensation warning ──────────────────────────────────────────────────

    [Fact]
    public void Build_DeviceWithCondensationWarning_DoesNotThrow()
    {
        var apparat = MakeApparat() with { CondensationWarning = "Kondensatgefahr bei Kühlbetrieb" };
        var ctx = MakeContext(MakeSnapWithApparat("ZUL", apparat));
        var doc = MigraDocReportComposer.Build(ctx, new[] { ApparatedatenSpec }, includeToc: false);
        Assert.NotNull(doc);
    }

    [Fact]
    public void Build_DeviceWithStatusText_DoesNotThrow()
    {
        var apparat = MakeApparat() with { StatusText = "Nicht ausreichend dimensioniert" };
        var ctx = MakeContext(MakeSnapWithApparat("ZUL", apparat));
        var doc = MigraDocReportComposer.Build(ctx, new[] { ApparatedatenSpec }, includeToc: false);
        Assert.NotNull(doc);
    }

    // ── Private helpers ───────────────────────────────────────────────────────

    private static ApparatedatenSnapshot MakeSimpleSnapshot(string saisonlabel)
    {
        var apparat = MakeApparat(
            entry: MakeAirState(20, 50),
            exit:  MakeAirState(18, 55),
            inputValues: new List<ApparatValueSnapshot>
            {
                new("dp_Pa", "Druckverlust", "Pa", "120")
            });

        return new ApparatedatenSnapshot(
            Saisonlabel: saisonlabel,
            Berechnungsstand: "2026-01-01 12:00",
            Medien: new List<ApparateMediumSnapshot>
            {
                new("ZUL", new List<ApparatReportSnapshot> { apparat })
            });
    }

    private static ApparatedatenSnapshot MakeSnapWithApparat(string mediumCode, ApparatReportSnapshot apparat)
        => new ApparatedatenSnapshot(
            Saisonlabel: "Sommer",
            Berechnungsstand: "2026-01-01 12:00",
            Medien: new List<ApparateMediumSnapshot>
            {
                new(mediumCode, new List<ApparatReportSnapshot> { apparat })
            });
}
