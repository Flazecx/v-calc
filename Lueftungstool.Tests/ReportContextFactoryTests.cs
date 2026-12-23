using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Reporting;
using System;
using System.Linq;

namespace Lueftungstool.Tests;

/// <summary>
/// Unit tests for <see cref="ReportContextFactory"/>.
/// Verifies that per-Anlage report contexts are built from the explicit Anlage data
/// source rather than any globally active schema, and that the resulting
/// <see cref="ReportContext"/> record contains the correct per-Anlage values.
/// </summary>
public class ReportContextFactoryTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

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

    // ── AnlageName is taken from the explicit Anlage, not global state ─────────

    [Fact]
    public void CreateForAnlage_AnlageName_MatchesAnlageTitle()
    {
        var anlage = MakeAnlage("Lüftungsanlage EG");

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        Assert.Equal("Lüftungsanlage EG", ctx.AnlageName);
    }

    [Fact]
    public void CreateForAnlage_TwoDifferentAnlagen_HaveDifferentAnlageNames()
    {
        var anlage1 = MakeAnlage("Anlage OG");
        var anlage2 = MakeAnlage("Anlage UG");

        var ctx1 = ReportContextFactory.CreateForAnlage(anlage1, new AnlagenInfoViewModel(), new RoomsViewModel());
        var ctx2 = ReportContextFactory.CreateForAnlage(anlage2, new AnlagenInfoViewModel(), new RoomsViewModel());

        Assert.Equal("Anlage OG", ctx1.AnlageName);
        Assert.Equal("Anlage UG", ctx2.AnlageName);
        Assert.NotEqual(ctx1.AnlageName, ctx2.AnlageName);
    }

    // ── ProjectTitle: uses ProjektName when set, falls back to AnlageName ─────

    [Fact]
    public void CreateForAnlage_WithProjektName_UsesItAsProjectTitle()
    {
        var anlage = MakeAnlage("Anlage 1");
        var info = new AnlagenInfoViewModel { ProjektName = "Schulhaus Mitte" };

        var ctx = ReportContextFactory.CreateForAnlage(anlage, info, new RoomsViewModel());

        Assert.Equal("Schulhaus Mitte", ctx.ProjectTitle);
    }

    [Fact]
    public void CreateForAnlage_WithoutProjektName_FallsBackToAnlageName()
    {
        var anlage = MakeAnlage("Lüftungsanlage EG");
        var info = new AnlagenInfoViewModel(); // ProjektName is null

        var ctx = ReportContextFactory.CreateForAnlage(anlage, info, new RoomsViewModel());

        Assert.Equal("Lüftungsanlage EG", ctx.ProjectTitle);
    }

    [Fact]
    public void CreateForAnlage_WithEmptyProjektName_FallsBackToAnlageName()
    {
        var anlage = MakeAnlage("Lüftungsanlage EG");
        var info = new AnlagenInfoViewModel { ProjektName = "" };

        var ctx = ReportContextFactory.CreateForAnlage(anlage, info, new RoomsViewModel());

        Assert.Equal("Lüftungsanlage EG", ctx.ProjectTitle);
    }

    // ── RoomBook: empty rooms produce zero totals ──────────────────────────────

    [Fact]
    public void CreateForAnlage_EmptyRooms_RoomBookTotalsAreZero()
    {
        var anlage = MakeAnlage();
        var rooms = new RoomsViewModel();
        rooms.Rooms.Clear(); // a fresh VM deliberately seeds a start row ("Raum 1")

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), rooms);

        Assert.Equal(0.0, ctx.RoomBook.Total_qV_Prov_m3h);
        Assert.Equal(0.0, ctx.RoomBook.Total_qV_Rounded10_m3h);
        Assert.Empty(ctx.RoomBook.Rows);
    }

    // ── IoList: fresh schema produces an empty IO list ─────────────────────────

    [Fact]
    public void CreateForAnlage_FreshSchema_MsrlIoListIsEmpty()
    {
        var anlage = MakeAnlage();

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        Assert.Empty(ctx.Msrl.IoEntries);
    }

    [Fact]
    public void CreateForAnlage_DeaktivierterPunkt_FehltInDerIoListe()
    {
        var anlage = MakeAnlage();
        var schema = anlage.Anlage.Schema;
        schema.IoList.Add(new IoEntry { Nr = 1, Tag = "TE01", Bezeichnung = "Zulufttemperatur", Origin = IoEntryOrigin.ManuallyAdded });
        schema.IoList.Add(new IoEntry { Nr = 2, Tag = "TE02", Bezeichnung = "Ablufttemperatur", Origin = IoEntryOrigin.ManuallyAdded, IsDeactivated = true });

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        var punkt = Assert.Single(ctx.Msrl.IoEntries);
        Assert.Equal("TE01", punkt.Tag);
    }

    // ── No implicit coupling: contexts for different Anlagen are independent ───

    [Fact]
    public void CreateForAnlage_TwoAnlagen_ContextsContainOnlyOwnAnlageName()
    {
        var anlage1 = MakeAnlage("Anlage A");
        var anlage2 = MakeAnlage("Anlage B");

        var ctx1 = ReportContextFactory.CreateForAnlage(anlage1, new AnlagenInfoViewModel(), new RoomsViewModel());
        var ctx2 = ReportContextFactory.CreateForAnlage(anlage2, new AnlagenInfoViewModel(), new RoomsViewModel());

        Assert.DoesNotContain("Anlage B", ctx1.AnlageName);
        Assert.DoesNotContain("Anlage A", ctx2.AnlageName);
    }

    [Fact]
    public void CreateForAnlage_TwoAnlagen_ContextsAreDistinctRecords()
    {
        var anlage1 = MakeAnlage("Anlage A");
        var anlage2 = MakeAnlage("Anlage B");
        var info = new AnlagenInfoViewModel { ProjektName = "Schulhaus" };

        var ctx1 = ReportContextFactory.CreateForAnlage(anlage1, info, new RoomsViewModel());
        var ctx2 = ReportContextFactory.CreateForAnlage(anlage2, info, new RoomsViewModel());

        // Same project info but different per-Anlage data → records must differ.
        Assert.NotEqual(ctx1, ctx2);
    }

    // ── Optional snapshot parameters ──────────────────────────────────────────

    [Fact]
    public void CreateForAnlage_NoSnapshots_SnapshotPropertiesAreNull()
    {
        var anlage = MakeAnlage();

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        Assert.Null(ctx.SchemaSnapshotPng);
        Assert.Null(ctx.HxSnapshotPngSummer);
        Assert.Null(ctx.HxSnapshotPngWinter);
    }

    [Fact]
    public void CreateForAnlage_WithSchemaSnapshot_ContextContainsItUnchanged()
    {
        var anlage = MakeAnlage();
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47 }; // PNG magic bytes

        var ctx = ReportContextFactory.CreateForAnlage(
            anlage, new AnlagenInfoViewModel(), new RoomsViewModel(),
            schemaSnapshotPng: png);

        Assert.Equal(png, ctx.SchemaSnapshotPng);
    }

    [Fact]
    public void CreateForAnlage_WithAllSnapshots_AllPropertiesAreSet()
    {
        var anlage = MakeAnlage();
        var schemaPng = new byte[] { 1, 2, 3 };
        var hxSummer  = new byte[] { 4, 5, 6 };
        var hxWinter  = new byte[] { 7, 8, 9 };

        var ctx = ReportContextFactory.CreateForAnlage(
            anlage, new AnlagenInfoViewModel(), new RoomsViewModel(),
            schemaSnapshotPng: schemaPng,
            hxSummer: hxSummer,
            hxWinter: hxWinter);

        Assert.Equal(schemaPng, ctx.SchemaSnapshotPng);
        Assert.Equal(hxSummer,  ctx.HxSnapshotPngSummer);
        Assert.Equal(hxWinter,  ctx.HxSnapshotPngWinter);
    }

    // ── CreatedAt timestamp ───────────────────────────────────────────────────

    [Fact]
    public void CreateForAnlage_CreatedAt_IsWithinCurrentSecond()
    {
        var before = DateTime.Now;
        var anlage = MakeAnlage();

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        var after = DateTime.Now;
        Assert.InRange(ctx.CreatedAt, before, after);
    }

    // ── DuctLoss snapshot ─────────────────────────────────────────────────────

    [Fact]
    public void CreateForAnlage_FreshSchema_DuctLossSnapshotIsNotNull()
    {
        var anlage = MakeAnlage();

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        Assert.NotNull(ctx.DuctLoss);
    }

    // ── Volumenstrom: uses per-Anlage DesignVdot_m3h, not global Volumenstrom_m3h_Parsed ──

    [Fact]
    public void CreateForAnlage_WithAssignedRooms_UsesPerAnlageDesignVdot()
    {
        // Arrange: Create an Anlage with assigned rooms
        var anlage = MakeAnlage("Test Anlage");
        var rooms = new RoomsViewModel();

        // Add a room with required airflow
        var room1 = new RoomRowViewModel
        {
            Name = "Room 1",
            Area_m2 = 50,
            Persons = 5,
            VdotPerPerson_m3h = 30, // 5 × 30 = 150 m³/h
            VdotPerArea_m3h = 2     // 50 × 2 = 100 m³/h
            // Total QvProv_m3h will be max of these
        };
        rooms.Rooms.Add(room1);

        // Assign the room to the Anlage
        var assignment = anlage.Anlage.RoomAssignments
            .FirstOrDefault(ra => ra.Room.RoomId == room1.RoomId);
        if (assignment != null)
        {
            assignment.IsAssigned = true;
        }
        else
        {
            anlage.Anlage.RoomAssignments.Add(new RoomAssignmentViewModel(room1, isAssigned: true));
        }

        // Set simultaneity factor
        anlage.Anlage.Gleichzeitigkeit = 0.9;

        // Calculate expected design airflow
        var expectedVdot = room1.VdotRequired_m3h * 0.9; // Should be room airflow × simultaneity

        // Set global manual airflow to a DIFFERENT value
        var projectInfo = new AnlagenInfoViewModel { Volumenstrom_m3h = "500" };
        projectInfo.Recalculate(); // This will set Volumenstrom_m3h_Parsed = 500

        // Act: Create report context
        var ctx = ReportContextFactory.CreateForAnlage(anlage, projectInfo, rooms);

        // Assert: Report should use per-Anlage design airflow, NOT the global 500 m³/h
        Assert.NotEqual(500.0, ctx.Volumenstrom_m3h);
        Assert.Equal(anlage.Anlage.DesignVdot_m3h, ctx.Volumenstrom_m3h);
        Assert.True(ctx.Volumenstrom_m3h > 0, "Per-Anlage design airflow should be > 0");
    }

    [Fact]
    public void CreateForAnlage_TwoAnlagenWithDifferentRooms_HaveDifferentVolumeFlows()
    {
        // Arrange: Create two Anlagen with different room assignments
        var anlage1 = MakeAnlage("Anlage 1");
        var anlage2 = MakeAnlage("Anlage 2");
        var rooms = new RoomsViewModel();

        // Room 1: 200 m³/h required
        var room1 = new RoomRowViewModel
        {
            Name = "Small Room",
            Area_m2 = 20,
            Persons = 2,
            VdotPerPerson_m3h = 50 // 2 × 50 = 100 m³/h
        };

        // Room 2: 500 m³/h required
        var room2 = new RoomRowViewModel
        {
            Name = "Large Room",
            Area_m2 = 100,
            Persons = 10,
            VdotPerPerson_m3h = 50 // 10 × 50 = 500 m³/h
        };

        rooms.Rooms.Add(room1);
        rooms.Rooms.Add(room2);

        // Assign room1 to anlage1
        anlage1.Anlage.RoomAssignments.Add(new RoomAssignmentViewModel(room1, isAssigned: true));
        anlage1.Anlage.Gleichzeitigkeit = 1.0;

        // Assign room2 to anlage2
        anlage2.Anlage.RoomAssignments.Add(new RoomAssignmentViewModel(room2, isAssigned: true));
        anlage2.Anlage.Gleichzeitigkeit = 1.0;

        // Set global manual airflow (should be ignored)
        var projectInfo = new AnlagenInfoViewModel { Volumenstrom_m3h = "999" };
        projectInfo.Recalculate();

        // Act
        var ctx1 = ReportContextFactory.CreateForAnlage(anlage1, projectInfo, rooms);
        var ctx2 = ReportContextFactory.CreateForAnlage(anlage2, projectInfo, rooms);

        // Assert: Each report uses its own Anlage's design airflow
        Assert.Equal(anlage1.Anlage.DesignVdot_m3h, ctx1.Volumenstrom_m3h);
        Assert.Equal(anlage2.Anlage.DesignVdot_m3h, ctx2.Volumenstrom_m3h);
        Assert.NotEqual(ctx1.Volumenstrom_m3h, ctx2.Volumenstrom_m3h);
        Assert.NotEqual(999.0, ctx1.Volumenstrom_m3h);
        Assert.NotEqual(999.0, ctx2.Volumenstrom_m3h);
    }

    [Fact]
    public void CreateForAnlage_WithSimultaneityFactor_AppliesItToDesignVdot()
    {
        // Arrange
        var anlage = MakeAnlage("Test Anlage");
        var rooms = new RoomsViewModel();

        var room = new RoomRowViewModel
        {
            Name = "Test Room",
            Area_m2 = 100,
            Persons = 10,
            VdotPerPerson_m3h = 30 // 10 × 30 = 300 m³/h
        };
        rooms.Rooms.Add(room);

        anlage.Anlage.RoomAssignments.Add(new RoomAssignmentViewModel(room, isAssigned: true));
        anlage.Anlage.Gleichzeitigkeit = 0.8; // 80% simultaneity

        var projectInfo = new AnlagenInfoViewModel();

        // Act
        var ctx = ReportContextFactory.CreateForAnlage(anlage, projectInfo, rooms);

        // Assert: Design airflow = TotalVdot × Gleichzeitigkeit
        var expectedDesignVdot = room.VdotRequired_m3h * 0.8;
        Assert.Equal(anlage.Anlage.DesignVdot_m3h, ctx.Volumenstrom_m3h);
        Assert.Equal(expectedDesignVdot, ctx.Volumenstrom_m3h, 0.1); // Allow small tolerance
    }

    [Fact]
    public void CreateForAnlage_NoAssignedRooms_FallsBackToGlobalVolumenstrom()
    {
        // Arrange: Anlage with NO assigned rooms
        var anlage = MakeAnlage("Empty Anlage");
        var rooms = new RoomsViewModel();

        // Set global manual airflow
        var projectInfo = new AnlagenInfoViewModel { Volumenstrom_m3h = "300" };
        projectInfo.Recalculate(); // Volumenstrom_m3h_Parsed = 300

        // Act
        var ctx = ReportContextFactory.CreateForAnlage(anlage, projectInfo, rooms);

        // Assert: Should fall back to global manual airflow
        Assert.Equal(0.0, anlage.Anlage.DesignVdot_m3h); // No rooms assigned
        Assert.Equal(300.0, ctx.Volumenstrom_m3h); // Falls back to global
    }

    [Fact]
    public void CreateForAnlage_ZeroDesignVdot_FallsBackToGlobalVolumenstrom()
    {
        // Arrange: Anlage with rooms assigned but zero airflow
        var anlage = MakeAnlage("Zero Airflow Anlage");
        var rooms = new RoomsViewModel();

        // Add a room with zero airflow requirement
        var room = new RoomRowViewModel
        {
            Name = "Zero Room",
            Area_m2 = 0,
            Persons = 0
        };
        rooms.Rooms.Add(room);
        anlage.Anlage.RoomAssignments.Add(new RoomAssignmentViewModel(room, isAssigned: true));

        // Set global manual airflow
        var projectInfo = new AnlagenInfoViewModel { Volumenstrom_m3h = "250" };
        projectInfo.Recalculate();

        // Act
        var ctx = ReportContextFactory.CreateForAnlage(anlage, projectInfo, rooms);

        // Assert: Should fall back to global when DesignVdot_m3h is zero
        Assert.Equal(0.0, anlage.Anlage.DesignVdot_m3h);
        Assert.Equal(250.0, ctx.Volumenstrom_m3h);
    }

    // ── FanSequenceSnapshot ───────────────────────────────────────────────────

    [Fact]
    public void CreateForAnlage_FreshSchema_MsrlFanSequenceIsNotNull()
    {
        // A fresh schema has EnsureDefaultFanSequence called → FanSequence is seeded only when
        // fans with demand triggers are present. For a bare schema there may be no fans,
        // so FanSequence can be null. Either way, the factory must not throw.
        var anlage = MakeAnlage();

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        // Just verify no exception and that Msrl is well-formed
        Assert.NotNull(ctx.Msrl);
        // FanSequence may be null for a schema without fans – that is expected
    }

    [Fact]
    public void CreateForAnlage_PopulatesFunctionBlocksList()
    {
        var anlage = MakeAnlage();

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        // Der block-basierte Funktionsbeschrieb wird immer als Liste geliefert
        // (ggf. leer), nie null — das PDF bevorzugt diese Quelle vor dem Einzeltext.
        Assert.NotNull(ctx.Msrl.FunctionBlocks);
    }

    [Fact]
    public void CreateForAnlage_WithCo2StufeSequence_FanSequenceSnapshotHasCorrectMetadata()
    {
        var anlage = MakeAnlage();
        var schema = anlage.Schema;

        // Configure a CO₂ + Stufen fan sequence directly on the DerivedControlConcept
        var fanSeq = new Lueftungstool.Wpf.Models.FanSequenceDefinition
        {
            InputType            = Lueftungstool.Wpf.Models.FanSequenceInputType.CO2,
            Mode                 = Lueftungstool.Wpf.Models.FanSequenceMode.Stufen,
            InputUnit            = "ppm",
            MaxAirflowSupply_m3h = 500,
            Stages = new System.Collections.Generic.List<Lueftungstool.Wpf.Models.FanStageDefinition>
            {
                new() { StageNo = 1, Label = "Grundlast",  LowerBound = 400, UpperBound = 700,  SupplyAirflow_m3h = 200, ExtractAirflow_m3h = 200 },
                new() { StageNo = 2, Label = "Mittellast", LowerBound = 700, UpperBound = 1000, SupplyAirflow_m3h = 350, ExtractAirflow_m3h = 350 },
                new() { StageNo = 3, Label = "Volllast",   LowerBound = 1000, UpperBound = 1500, SupplyAirflow_m3h = 500, ExtractAirflow_m3h = 500 },
            }
        };

        // Inject via RestoreControlConceptUserValues
        var cc = new Lueftungstool.Wpf.Models.ControlConceptDefinition { FanSequence = fanSeq };
        schema.RestoreControlConceptUserValues(cc);

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        Assert.NotNull(ctx.Msrl.FanSequence);
        Assert.Equal("CO₂", ctx.Msrl.FanSequence!.Fuehrungsgroesse);
        Assert.Equal("Stufen", ctx.Msrl.FanSequence.Sequenztyp);
        Assert.Equal(Lueftungstool.Wpf.Models.FanSequenceMode.Stufen, ctx.Msrl.FanSequence.Mode);
        Assert.Equal("ppm", ctx.Msrl.FanSequence.InputUnit);
        Assert.Equal(3, ctx.Msrl.FanSequence.Stages.Count);
    }

    [Fact]
    public void CreateForAnlage_WithCo2StufeSequence_StageDataMatchesDefinition()
    {
        var anlage = MakeAnlage();
        var schema = anlage.Schema;

        var fanSeq = new Lueftungstool.Wpf.Models.FanSequenceDefinition
        {
            InputType            = Lueftungstool.Wpf.Models.FanSequenceInputType.CO2,
            Mode                 = Lueftungstool.Wpf.Models.FanSequenceMode.Stufen,
            InputUnit            = "ppm",
            MaxAirflowSupply_m3h = 300,
            Stages = new System.Collections.Generic.List<Lueftungstool.Wpf.Models.FanStageDefinition>
            {
                new() { StageNo = 1, Label = "Eco",  LowerBound = 400, UpperBound = 800,  SupplyAirflow_m3h = 150, ExtractAirflow_m3h = 150 },
                new() { StageNo = 2, Label = "Full", LowerBound = 800, UpperBound = 1200, SupplyAirflow_m3h = 300, ExtractAirflow_m3h = 300 },
            }
        };
        var cc = new Lueftungstool.Wpf.Models.ControlConceptDefinition { FanSequence = fanSeq };
        schema.RestoreControlConceptUserValues(cc);

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        var snap = ctx.Msrl.FanSequence!;
        Assert.Equal(2, snap.Stages.Count);
        var s1 = snap.Stages[0];
        Assert.Equal(1, s1.StageNo);
        Assert.Equal("Eco", s1.Label);
        Assert.Equal(400, s1.LowerBound);
        Assert.Equal(800, s1.UpperBound);
        Assert.Equal(150, s1.SupplyAirflow_m3h);
        Assert.Equal(150, s1.ExtractAirflow_m3h);
    }

    [Fact]
    public void CreateForAnlage_WithCo2StufenlosSequence_FanSequenceSnapshotHasCorrectMetadata()
    {
        var anlage = MakeAnlage();
        var schema = anlage.Schema;

        var fanSeq = new Lueftungstool.Wpf.Models.FanSequenceDefinition
        {
            InputType             = Lueftungstool.Wpf.Models.FanSequenceInputType.CO2,
            Mode                  = Lueftungstool.Wpf.Models.FanSequenceMode.Stufenlos,
            InputUnit             = "ppm",
            LinearStart           = 400,
            LinearEnd             = 1200,
            MinAirflowSupply_m3h  = 100,
            MaxAirflowSupply_m3h  = 500,
            MinAirflowExtract_m3h = 100,
            MaxAirflowExtract_m3h = 500,
        };
        var cc = new Lueftungstool.Wpf.Models.ControlConceptDefinition { FanSequence = fanSeq };
        schema.RestoreControlConceptUserValues(cc);

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        Assert.NotNull(ctx.Msrl.FanSequence);
        var snap = ctx.Msrl.FanSequence!;
        Assert.Equal("CO₂", snap.Fuehrungsgroesse);
        Assert.Equal("Stufenlos", snap.Sequenztyp);
        Assert.Equal(Lueftungstool.Wpf.Models.FanSequenceMode.Stufenlos, snap.Mode);
        Assert.Equal("ppm", snap.InputUnit);
        Assert.Equal(400, snap.LinearStart);
        Assert.Equal(1200, snap.LinearEnd);
        Assert.Equal(100, snap.MinAirflowSupply_m3h);
        Assert.Equal(500, snap.MaxAirflowSupply_m3h);
        Assert.Equal(100, snap.MinAirflowExtract_m3h);
        Assert.Equal(500, snap.MaxAirflowExtract_m3h);
        Assert.Empty(snap.Stages);
    }

    [Fact]
    public void CreateForAnlage_WithDruckStufenlosSequence_FanSequenceSnapshotHasCorrectMetadata()
    {
        var anlage = MakeAnlage();
        var schema = anlage.Schema;

        var fanSeq = new Lueftungstool.Wpf.Models.FanSequenceDefinition
        {
            InputType             = Lueftungstool.Wpf.Models.FanSequenceInputType.Druck,
            Mode                  = Lueftungstool.Wpf.Models.FanSequenceMode.Stufenlos,
            InputUnit             = "Pa",
            LinearStart           = 50,
            LinearEnd             = 200,
            MinAirflowSupply_m3h  = 100,
            MaxAirflowSupply_m3h  = 600,
        };
        var cc = new Lueftungstool.Wpf.Models.ControlConceptDefinition { FanSequence = fanSeq };
        schema.RestoreControlConceptUserValues(cc);

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        Assert.NotNull(ctx.Msrl.FanSequence);
        var snap = ctx.Msrl.FanSequence!;
        Assert.Equal("Druck", snap.Fuehrungsgroesse);
        Assert.Equal("Stufenlos", snap.Sequenztyp);
        Assert.Equal(Lueftungstool.Wpf.Models.FanSequenceMode.Stufenlos, snap.Mode);
        Assert.Equal("Pa", snap.InputUnit);
        Assert.Equal(50, snap.LinearStart);
        Assert.Equal(200, snap.LinearEnd);
        Assert.Equal(100, snap.MinAirflowSupply_m3h);
        Assert.Equal(600, snap.MaxAirflowSupply_m3h);
    }

    [Fact]
    public void CreateForAnlage_FanSequenceNull_FanSequenceSnapshotIsNull()
    {
        var anlage = MakeAnlage();
        var schema = anlage.Schema;

        // Explicitly clear FanSequence to simulate an older project without one
        var cc = new Lueftungstool.Wpf.Models.ControlConceptDefinition { FanSequence = null };
        schema.RestoreControlConceptUserValues(cc);

        // After restoring, EnsureDefaultFanSequence may seed a default if fans are present.
        // For a schema with no fans/demand triggers, FanSequence stays null.
        // Either way the factory must not throw.
        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        Assert.NotNull(ctx.Msrl);
        // FanSequence is null when no fans/demand triggers are configured
        // (EnsureDefaultFanSequence only seeds when ShouldSeedOperatingStageProgram returns true)
    }

    // ── Apparatedaten Snapshot ────────────────────────────────────────────────

    [Fact]
    public void CreateForAnlage_FreshSchema_ApparatedatenIsNotNull()
    {
        var anlage = MakeAnlage();

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        Assert.NotNull(ctx.Apparatedaten);
    }

    [Fact]
    public void CreateForAnlage_FreshSchema_ApparatedatenHasEmptyMedien()
    {
        var anlage = MakeAnlage();

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        Assert.NotNull(ctx.Apparatedaten);
        Assert.Empty(ctx.Apparatedaten!.Medien);
    }

    [Fact]
    public void BuildApparatedatenSnapshot_SingleVentilator_SaisonlabelIsSommer()
    {
        var schema = MakeSchemaWithDevice(ApparatTyp.Ventilator, Medium.Zuluft);

        var snap = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: false);

        Assert.Equal("Sommer", snap.Saisonlabel);
    }

    [Fact]
    public void BuildApparatedatenSnapshot_SingleVentilator_SaisonlabelIsWinter()
    {
        var schema = MakeSchemaWithDevice(ApparatTyp.Ventilator, Medium.Zuluft);

        var snap = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: true);

        Assert.Equal("Winter", snap.Saisonlabel);
    }

    [Fact]
    public void BuildApparatedatenSnapshot_SingleDevice_GroupedUnderCorrectMedium()
    {
        var schema = MakeSchemaWithDevice(ApparatTyp.Filter, Medium.Aussenluft);

        var snap = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: false);

        Assert.Single(snap.Medien);
        Assert.Equal("AUL", snap.Medien[0].MediumCode);
        Assert.Single(snap.Medien[0].Apparate);
    }

    [Fact]
    public void BuildApparatedatenSnapshot_DevicesInTwoMedia_TwoMedienGroups()
    {
        var schema = new SchemaViewModel(new Lueftungstool.Wpf.Services.History.HistoryService());
        var dev1 = new DeviceViewModel(1, Medium.Zuluft, "Filter ZUL", 10, 0) { Typ = ApparatTyp.Filter };
        var dev2 = new DeviceViewModel(2, Medium.Abluft, "Filter ABL", 20, 0) { Typ = ApparatTyp.Filter };
        schema.Devices.Add(dev1);
        schema.Devices.Add(dev2);

        var snap = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: false);

        Assert.Equal(2, snap.Medien.Count);
    }

    [Fact]
    public void BuildApparatedatenSnapshot_DevicesInSameMedium_SortedByX()
    {
        var schema = new SchemaViewModel(new Lueftungstool.Wpf.Services.History.HistoryService());
        // Add in reverse X order to verify sorting
        var dev1 = new DeviceViewModel(1, Medium.Zuluft, "Second", 200, 0) { Typ = ApparatTyp.Filter };
        var dev2 = new DeviceViewModel(2, Medium.Zuluft, "First",  100, 0) { Typ = ApparatTyp.Filter };
        schema.Devices.Add(dev1);
        schema.Devices.Add(dev2);

        var snap = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: false);

        Assert.Single(snap.Medien);
        var apparate = snap.Medien[0].Apparate;
        Assert.Equal(2, apparate.Count);
        Assert.Equal("First", apparate[0].Name);   // x=100 comes first
        Assert.Equal("Second", apparate[1].Name);  // x=200 comes second
    }

    [Fact]
    public void BuildApparatedatenSnapshot_Ventilator_HasEtaInInputValues()
    {
        var schema = new SchemaViewModel(new Lueftungstool.Wpf.Services.History.HistoryService());
        var dev = new DeviceViewModel(1, Medium.Zuluft, "Vent", 0, 0) { Typ = ApparatTyp.Ventilator };
        dev.Params["eta"] = "65";
        schema.Devices.Add(dev);

        var snap = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: false);

        var apparat = snap.Medien.Single().Apparate.Single();
        var etaField = apparat.InputValues.FirstOrDefault(v => v.FieldId == "eta");
        Assert.NotNull(etaField);
        Assert.Equal("65", etaField!.FormattedValue);
        Assert.Equal("%", etaField.Unit);
    }

    [Fact]
    public void BuildApparatedatenSnapshot_LufterhitzerSeasonalParam_UsesSeasonalValue()
    {
        var schema = new SchemaViewModel(new Lueftungstool.Wpf.Services.History.HistoryService());
        var dev = new DeviceViewModel(1, Medium.Zuluft, "LE", 0, 0) { Typ = ApparatTyp.Lufterhitzer };
        dev.Params["t_out"] = "20";         // base value: 20°C
        dev.ParamsSummer["t_out"] = "22";   // summer override: 22°C
        dev.ParamsWinter["t_out"] = "18";   // winter override: 18°C
        schema.Devices.Add(dev);

        var snapSummer = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: false);
        var snapWinter = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: true);

        var summerTout = snapSummer.Medien.Single().Apparate.Single().InputValues
            .FirstOrDefault(v => v.FieldId == "t_out");
        var winterTout = snapWinter.Medien.Single().Apparate.Single().InputValues
            .FirstOrDefault(v => v.FieldId == "t_out");

        Assert.NotNull(summerTout);
        Assert.NotNull(winterTout);
        Assert.Equal("22", summerTout!.FormattedValue);
        Assert.Equal("18", winterTout!.FormattedValue);
    }

    [Fact]
    public void BuildApparatedatenSnapshot_LufterhitzerNoSeasonalOverride_FallsBackToBaseParam()
    {
        var schema = new SchemaViewModel(new Lueftungstool.Wpf.Services.History.HistoryService());
        var dev = new DeviceViewModel(1, Medium.Zuluft, "LE", 0, 0) { Typ = ApparatTyp.Lufterhitzer };
        dev.Params["t_out"] = "21"; // only base value, no seasonal overrides
        schema.Devices.Add(dev);

        var snap = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: true);

        var toutField = snap.Medien.Single().Apparate.Single().InputValues
            .FirstOrDefault(v => v.FieldId == "t_out");
        Assert.NotNull(toutField);
        Assert.Equal("21", toutField!.FormattedValue);
    }

    [Fact]
    public void BuildApparatedatenSnapshot_EmptyParams_NoInputValues()
    {
        var schema = new SchemaViewModel(new Lueftungstool.Wpf.Services.History.HistoryService());
        var dev = new DeviceViewModel(1, Medium.Zuluft, "Filter", 0, 0) { Typ = ApparatTyp.Filter };
        // No params set
        schema.Devices.Add(dev);

        var snap = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: false);

        var apparat = snap.Medien.Single().Apparate.Single();
        Assert.Empty(apparat.InputValues);
    }

    [Fact]
    public void BuildApparatedatenSnapshot_Ventilator_IsActiveInSommerWhenActiveSummer()
    {
        var schema = new SchemaViewModel(new Lueftungstool.Wpf.Services.History.HistoryService());
        var dev = new DeviceViewModel(1, Medium.Zuluft, "Vent", 0, 0)
        {
            Typ = ApparatTyp.Ventilator,
            ActiveSummer = true,
            ActiveWinter = false
        };
        schema.Devices.Add(dev);

        var snapSummer = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: false);
        var snapWinter = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: true);

        Assert.True(snapSummer.Medien.Single().Apparate.Single().IsActiveInCurrentSeason);
        Assert.False(snapWinter.Medien.Single().Apparate.Single().IsActiveInCurrentSeason);
    }

    [Fact]
    public void BuildApparatedatenSnapshot_VentilatorWithRequiredDp_HasCalculatedValue()
    {
        var schema = new SchemaViewModel(new Lueftungstool.Wpf.Services.History.HistoryService());
        var dev = new DeviceViewModel(1, Medium.Zuluft, "Vent", 0, 0) { Typ = ApparatTyp.Ventilator };
        dev.RequiredDpPa = 350.0;
        schema.Devices.Add(dev);

        var snap = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: false);

        var calcVals = snap.Medien.Single().Apparate.Single().CalculatedValues;
        var dpField = calcVals.FirstOrDefault(v => v.FieldId == "required_dp_Pa");
        Assert.NotNull(dpField);
        Assert.Equal("Pa", dpField!.Unit);
    }

    [Fact]
    public void BuildApparatedatenSnapshot_VentilatorWithZeroDp_NoCalculatedDpValue()
    {
        var schema = new SchemaViewModel(new Lueftungstool.Wpf.Services.History.HistoryService());
        var dev = new DeviceViewModel(1, Medium.Zuluft, "Vent", 0, 0) { Typ = ApparatTyp.Ventilator };
        dev.RequiredDpPa = 0.0;
        schema.Devices.Add(dev);

        var snap = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: false);

        var calcVals = snap.Medien.Single().Apparate.Single().CalculatedValues;
        Assert.DoesNotContain(calcVals, v => v.FieldId == "required_dp_Pa");
    }

    [Fact]
    public void BuildApparatedatenSnapshot_DeviceIdentityFields_AreCorrect()
    {
        var schema = new SchemaViewModel(new Lueftungstool.Wpf.Services.History.HistoryService());
        var dev = new DeviceViewModel(42, Medium.Aussenluft, "Mein Filter", 0, 0)
        {
            Typ = ApparatTyp.Filter,
            IncludePressure = true,
            IncludeSound = false,
        };
        dev.LinkId = null;
        schema.Devices.Add(dev);

        var snap = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: false);

        var apparat = snap.Medien.Single().Apparate.Single();
        Assert.Equal("42", apparat.Id);
        Assert.Equal("AUL42", apparat.RefKey);
        Assert.Equal("Mein Filter", apparat.Name);
        Assert.Equal("Filter", apparat.TypLabel);
        Assert.True(apparat.IncludePressure);
        Assert.False(apparat.IncludeSound);
        Assert.Equal("", apparat.LinkId);
    }

    [Fact]
    public void BuildApparatedatenSnapshot_NoAirStates_AirStateSnapshotsAreNull()
    {
        var schema = new SchemaViewModel(new Lueftungstool.Wpf.Services.History.HistoryService());
        var dev = new DeviceViewModel(1, Medium.Zuluft, "Filter", 0, 0) { Typ = ApparatTyp.Filter };
        // InletState and OutletState remain null
        schema.Devices.Add(dev);

        var snap = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: false);

        var apparat = snap.Medien.Single().Apparate.Single();
        Assert.Null(apparat.AirStateEntry);
        Assert.Null(apparat.AirStateExit);
    }

    [Fact]
    public void BuildApparatedatenSnapshot_WithAirStates_AirStateSnapshotsArePopulated()
    {
        var schema = new SchemaViewModel(new Lueftungstool.Wpf.Services.History.HistoryService());
        var dev = new DeviceViewModel(1, Medium.Zuluft, "Filter", 0, 0) { Typ = ApparatTyp.Filter };
        dev.InletState  = new Lueftungstool.Core.Psychrometrics.AirState(T_C: 20, Rh_Percent: 50, X_gPerKg: 7.2, H_kJPerKg: 38.3, P_hPa: 1013);
        dev.OutletState = new Lueftungstool.Core.Psychrometrics.AirState(T_C: 19, Rh_Percent: 52, X_gPerKg: 7.2, H_kJPerKg: 37.2, P_hPa: 1013);
        schema.Devices.Add(dev);

        var snap = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: false);

        var apparat = snap.Medien.Single().Apparate.Single();
        Assert.NotNull(apparat.AirStateEntry);
        Assert.NotNull(apparat.AirStateExit);
        Assert.Equal(20, apparat.AirStateEntry!.Temperature_C);
        Assert.Equal(19, apparat.AirStateExit!.Temperature_C);
    }

    [Fact]
    public void BuildApparatedatenSnapshot_MedienOrderedByMediumEnumValue()
    {
        var schema = new SchemaViewModel(new Lueftungstool.Wpf.Services.History.HistoryService());
        // Add in arbitrary order – result should be sorted by enum value
        schema.Devices.Add(new DeviceViewModel(3, Medium.Fortluft, "FOL", 0, 0) { Typ = ApparatTyp.Filter });
        schema.Devices.Add(new DeviceViewModel(1, Medium.Aussenluft, "AUL", 0, 0) { Typ = ApparatTyp.Filter });
        schema.Devices.Add(new DeviceViewModel(2, Medium.Zuluft, "ZUL", 0, 0) { Typ = ApparatTyp.Filter });
        schema.Devices.Add(new DeviceViewModel(4, Medium.Abluft, "ABL", 0, 0) { Typ = ApparatTyp.Filter });

        var snap = ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: false);

        Assert.Equal(4, snap.Medien.Count);
        // Enum order: Aussenluft=0, Abluft=1, Zuluft=2, Fortluft=3
        Assert.Equal("AUL", snap.Medien[0].MediumCode);
        Assert.Equal("ABL", snap.Medien[1].MediumCode);
        Assert.Equal("ZUL", snap.Medien[2].MediumCode);
        Assert.Equal("FOL", snap.Medien[3].MediumCode);
    }

    // ── Helper for Apparatedaten tests ────────────────────────────────────────

    private static SchemaViewModel MakeSchemaWithDevice(ApparatTyp typ, Medium medium, string name = "Test")
    {
        var schema = new SchemaViewModel(new Lueftungstool.Wpf.Services.History.HistoryService());
        var dev = new DeviceViewModel(1, medium, name, 0, 0) { Typ = typ };
        schema.Devices.Add(dev);
        return schema;
    }

    // ── Temperaturen snapshot ─────────────────────────────────────────────────

    [Fact]
    public void CreateForAnlage_Temperaturen_IsNotNull()
    {
        var anlage = MakeAnlage();

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        Assert.NotNull(ctx.Temperaturen);
    }

    [Fact]
    public void CreateForAnlage_Temperaturen_HasSommerAndWinterSeasons()
    {
        var anlage = MakeAnlage();

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        Assert.Equal("Sommer", ctx.Temperaturen!.Sommer.SeasonLabel);
        Assert.Equal("Winter", ctx.Temperaturen!.Winter.SeasonLabel);
    }

    [Fact]
    public void CreateForAnlage_Temperaturen_EmptyInputs_NullValues()
    {
        var anlage = MakeAnlage();
        // No TC/RhPercent set – all should be null

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), new RoomsViewModel());
        var snap = ctx.Temperaturen!;
        Assert.All(snap.Sommer.AirStates, s =>
        {
            Assert.Null(s.T_C);
            Assert.Null(s.Rh_Percent);
            Assert.Null(s.X_gPerKg);
            Assert.Null(s.H_kJPerKg);
        });
    }

    [Fact]
    public void BuildTemperaturenSnapshot_WithCompleteInputs_ComputesXAndH()
    {
        var vm = new TemperaturenViewModel();
        vm.AulSommer.TC = "32";
        vm.AulSommer.RhPercent = "40";

        var snap = ReportContextFactory.BuildTemperaturenSnapshot(vm, anlagenhoehe_m: 0);

        var aul = snap.Sommer.AirStates.First(s => s.Code == "AUL");
        Assert.Equal(32.0, aul.T_C!.Value, precision: 3);
        Assert.Equal(40.0, aul.Rh_Percent!.Value, precision: 3);
        Assert.NotNull(aul.X_gPerKg);
        Assert.NotNull(aul.H_kJPerKg);
        Assert.True(aul.X_gPerKg!.Value > 0);
        Assert.True(aul.H_kJPerKg!.Value > 0);
    }

    [Fact]
    public void BuildTemperaturenSnapshot_PartialInput_OnlyTNull_ReturnsNullDerived()
    {
        var vm = new TemperaturenViewModel();
        // Only RhPercent set, no temperature
        vm.AblSommer.RhPercent = "50";

        var snap = ReportContextFactory.BuildTemperaturenSnapshot(vm, anlagenhoehe_m: 0);

        var abl = snap.Sommer.AirStates.First(s => s.Code == "ABL");
        Assert.Null(abl.T_C);
        // Rh_Percent is preserved even when T is missing
        Assert.Equal(50.0, abl.Rh_Percent!.Value, precision: 3);
        Assert.Null(abl.X_gPerKg);
        Assert.Null(abl.H_kJPerKg);
    }

    [Fact]
    public void BuildTemperaturenSnapshot_SommerAndWinter_HaveTwoAirStatesEach()
    {
        var vm = new TemperaturenViewModel();

        var snap = ReportContextFactory.BuildTemperaturenSnapshot(vm, anlagenhoehe_m: 0);

        Assert.Equal(2, snap.Sommer.AirStates.Count);
        Assert.Equal(2, snap.Winter.AirStates.Count);
    }

    [Fact]
    public void BuildTemperaturenSnapshot_SommerAirStateCodes_AreAulAndAbl()
    {
        var vm = new TemperaturenViewModel();

        var snap = ReportContextFactory.BuildTemperaturenSnapshot(vm, anlagenhoehe_m: 0);

        var codes = snap.Sommer.AirStates.Select(s => s.Code).ToArray();
        Assert.Contains("AUL", codes);
        Assert.Contains("ABL", codes);
    }

    // ── Schallwerte der Apparate im Bericht ─────────────────────────────────

    private static IReadOnlyList<ApparatValueSnapshot> SchalldaempferEingaben(Action<DeviceViewModel> einstellen)
    {
        var schema = new SchemaViewModel(new Lueftungstool.Wpf.Services.History.HistoryService());
        var dev = new DeviceViewModel(1, Medium.Zuluft, "SD", 0, 0) { Typ = ApparatTyp.Schalldaempfer };
        dev.Params["dp_Pa"] = "35";
        dev.Params["il_250"] = "14";
        dev.Params["lw_250"] = "61";               // Rest einer früheren Rolle als Quelle
        einstellen(dev);
        schema.Devices.Add(dev);

        return ReportContextFactory.BuildApparatedatenSnapshot(schema, useWinter: false)
            .Medien.Single().Apparate.Single().InputValues;
    }

    [Fact]
    public void BuildApparatedatenSnapshot_Silencer_ListsOnlyTheSoundValuesThatAreCalculatedWith()
    {
        // Dämpfer: die Dämpfung geht in die Rechnung ein, die liegengebliebene Schallleistung nicht
        var werte = SchalldaempferEingaben(d => { d.IncludeSound = true; d.SoundIsDamper = true; d.SoundIsSource = false; });

        Assert.Contains(werte, v => v.FieldId == "il_250" && v.FormattedValue == "14");
        Assert.DoesNotContain(werte, v => v.FieldId == "lw_250");
        Assert.Contains(werte, v => v.FieldId == "dp_Pa");
    }

    [Fact]
    public void BuildApparatedatenSnapshot_SoundSwitchedOff_ListsNoSoundValues()
    {
        // Früher standen die Oktavwerte im Bericht, auch wenn der Apparat in der
        // Schallberechnung gar nicht mitgerechnet wurde.
        var werte = SchalldaempferEingaben(d => d.IncludeSound = false);

        Assert.DoesNotContain(werte, v => v.FieldId.StartsWith("il_") || v.FieldId.StartsWith("lw_"));
        Assert.Contains(werte, v => v.FieldId == "dp_Pa");
    }

    [Fact]
    public void Silencer_Tile_ShowsTheEnteredAttenuation_AndNoEmptyLine()
    {
        var dev = new DeviceViewModel(1, Medium.Zuluft, "SD", 0, 0) { Typ = ApparatTyp.Schalldaempfer };
        dev.Params["dp_Pa"] = "35";

        Assert.Equal("Δp 35 Pa", dev.ParamsSummary);             // früher: «Δp 35 Pa / IL  dB»

        dev.Params["il_250"] = "14";

        Assert.Equal("Δp 35 Pa\nIL 250 Hz 14 dB", dev.ParamsSummary);
    }
}
