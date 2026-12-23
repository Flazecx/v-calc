using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.ObjectModel;
using System.IO;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the PlantComponentRegistry migration path in
/// <see cref="AnlageContentVm.RestorePlantComponentRegistry"/> and
/// <see cref="AnlageContentVm.RegistryToDto"/>, covering:
/// <list type="bullet">
///   <item>Old project files (no persisted registry) → automatic Rebuild</item>
///   <item>New project files (persisted registry) → entries loaded from DTOs</item>
///   <item>Round-trip: RegistryToDto → RestorePlantComponentRegistry</item>
///   <item>JSON backward-compatibility: missing PlantComponentRegistry field</item>
/// </list>
/// </summary>
public class PlantComponentMigrationTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Creates a minimal <see cref="AnlageContentVm"/> suitable for unit testing.
    /// </summary>
    private static AnlageContentVm MakeVm(AnlageViewModel? anlage = null)
    {
        anlage ??= new AnlageViewModel();
        var rooms = new RoomsViewModel();
        return new AnlageContentVm(
            anlage,
            new SystemSizingViewModel(rooms),
            new TemperaturenViewModel(),
            new FunctionalDescriptionViewModel(),
            new MaintenanceDocumentViewModel(),
            new InbetriebnahmeViewModel());
    }

    // ── RestorePlantComponentRegistry – migration (null / empty) ──────────────

    [Fact]
    public void RestorePlantComponentRegistry_NullDtos_RebuildsFromSchemaAndConcept()
    {
        // Arrange: VM with a fan device in the schema
        var anlage = new AnlageViewModel();
        anlage.Schema.Devices.Add(new DeviceViewModel(1, Medium.Zuluft, "Zuluftventilator", 0, 0)
        {
            Typ = ApparatTyp.Ventilator
        });
        var vm = MakeVm(anlage);
        var before = vm.PlantComponentRegistry.Count;

        // Act: simulate old-project load with no persisted registry
        vm.PlantComponentRegistry.Clear();
        vm.RestorePlantComponentRegistry(null);

        // Assert: registry is rebuilt automatically from schema device
        Assert.NotEmpty(vm.PlantComponentRegistry);
        Assert.Contains(vm.PlantComponentRegistry,
            e => e.Typ == PlantComponentType.Ventilator);
    }

    [Fact]
    public void RestorePlantComponentRegistry_EmptyList_RebuildsFromSchemaAndConcept()
    {
        // An empty persisted list is treated the same as null (old project).
        var anlage = new AnlageViewModel();
        anlage.Schema.Devices.Add(new DeviceViewModel(1, Medium.Zuluft, "", 0, 0)
        {
            Typ = ApparatTyp.Filter
        });
        var vm = MakeVm(anlage);

        vm.PlantComponentRegistry.Clear();
        vm.RestorePlantComponentRegistry(new List<PlantComponentEntryDto>());

        Assert.NotEmpty(vm.PlantComponentRegistry);
        Assert.Contains(vm.PlantComponentRegistry,
            e => e.Typ == PlantComponentType.Filter);
    }

    [Fact]
    public void RestorePlantComponentRegistry_NullDtos_EmptySchema_RebuildsOnlyConceptRuleEntries()
    {
        // A schema without devices still derives safety-rule entries, because
        // Revisionsschalter/Frostschutz are enabled by default in the concept.
        // The rebuilt registry must contain only such concept-derived entries.
        var vm = MakeVm();
        vm.PlantComponentRegistry.Clear();
        vm.RestorePlantComponentRegistry(null);

        Assert.NotEmpty(vm.PlantComponentRegistry);
        Assert.All(vm.PlantComponentRegistry,
            e => Assert.Equal(PlantComponentSource.ControlConceptDerived, e.Source));
    }

    // ── RestorePlantComponentRegistry – loading persisted DTOs ────────────────

    [Fact]
    public void RestorePlantComponentRegistry_WithDtos_LoadsAllEntries()
    {
        var vm = MakeVm();
        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();

        var dtos = new List<PlantComponentEntryDto>
        {
            new()
            {
                Id     = id1,
                Name   = "Zuluftventilator",
                Typ    = PlantComponentType.Ventilator,
                Source = PlantComponentSource.SchemaDerived,
                RelevantForFunktionsbeschrieb = true,
                RelevantForWartungsdokument   = true,
                IsAutoSuggested               = true,
                Herkunft                      = "Abgeleitet aus Schemaapparat",
                DokumentBezeichnung           = "ZLV-01",
            },
            new()
            {
                Id     = id2,
                Name   = "Handschalter",
                Typ    = PlantComponentType.Sonstiges,
                Source = PlantComponentSource.Manual,
                RelevantForWartungsdokument = true,
            }
        };

        vm.RestorePlantComponentRegistry(dtos);

        Assert.Equal(2, vm.PlantComponentRegistry.Count);
    }

    [Fact]
    public void RestorePlantComponentRegistry_WithDtos_PreservesId()
    {
        var vm = MakeVm();
        var id = Guid.NewGuid();
        vm.RestorePlantComponentRegistry(new List<PlantComponentEntryDto>
        {
            new() { Id = id, Name = "Zuluftventilator" }
        });
        Assert.Equal(id, vm.PlantComponentRegistry[0].Id);
    }

    [Fact]
    public void RestorePlantComponentRegistry_WithDtos_PreservesName()
    {
        var vm = MakeVm();
        vm.RestorePlantComponentRegistry(new List<PlantComponentEntryDto>
        {
            new() { Name = "Zuluftventilator" }
        });
        Assert.Equal("Zuluftventilator", vm.PlantComponentRegistry[0].Name);
    }

    [Fact]
    public void RestorePlantComponentRegistry_WithDtos_PreservesRelevanceFlags()
    {
        var vm = MakeVm();
        vm.RestorePlantComponentRegistry(new List<PlantComponentEntryDto>
        {
            new()
            {
                Name                          = "Lufterhitzer",
                RelevantForFunktionsbeschrieb = true,
                RelevantForWartungsdokument   = true,
                RelevantForInbetriebnahme     = false,
            }
        });
        var entry = vm.PlantComponentRegistry[0];
        Assert.True(entry.RelevantForFunktionsbeschrieb);
        Assert.True(entry.RelevantForWartungsdokument);
        Assert.False(entry.RelevantForInbetriebnahme);
    }

    [Fact]
    public void RestorePlantComponentRegistry_WithDtos_PreservesSource()
    {
        var vm = MakeVm();
        vm.RestorePlantComponentRegistry(new List<PlantComponentEntryDto>
        {
            new() { Name = "Aussenluftgitter", Source = PlantComponentSource.ControlConceptDerived }
        });
        Assert.Equal(PlantComponentSource.ControlConceptDerived,
            vm.PlantComponentRegistry[0].Source);
    }

    [Fact]
    public void RestorePlantComponentRegistry_WithDtos_PreservesHerkunft()
    {
        var vm = MakeVm();
        const string herkunft = "Abgeleitet aus ControlConcept";
        vm.RestorePlantComponentRegistry(new List<PlantComponentEntryDto>
        {
            new() { Name = "Revisionsschalter", Herkunft = herkunft }
        });
        Assert.Equal(herkunft, vm.PlantComponentRegistry[0].Herkunft);
    }

    [Fact]
    public void RestorePlantComponentRegistry_WithDtos_PreservesDokumentBezeichnung()
    {
        var vm = MakeVm();
        vm.RestorePlantComponentRegistry(new List<PlantComponentEntryDto>
        {
            new() { Name = "Ventilator", DokumentBezeichnung = "ZLV-01 (Lüftungsanlage)" }
        });
        Assert.Equal("ZLV-01 (Lüftungsanlage)",
            vm.PlantComponentRegistry[0].DokumentBezeichnung);
    }

    [Fact]
    public void RestorePlantComponentRegistry_WithDtos_ReplacesExistingEntries()
    {
        var vm = MakeVm();
        // Fill registry first
        vm.RestorePlantComponentRegistry(new List<PlantComponentEntryDto>
        {
            new() { Name = "Erster Eintrag" }
        });
        Assert.Single(vm.PlantComponentRegistry);

        // Restore with a different set
        vm.RestorePlantComponentRegistry(new List<PlantComponentEntryDto>
        {
            new() { Name = "Zweiter Eintrag A" },
            new() { Name = "Zweiter Eintrag B" },
        });

        Assert.Equal(2, vm.PlantComponentRegistry.Count);
        Assert.DoesNotContain(vm.PlantComponentRegistry,
            e => e.Name == "Erster Eintrag");
    }

    // ── RegistryToDto ─────────────────────────────────────────────────────────

    [Fact]
    public void RegistryToDto_EmptyRegistry_ReturnsEmptyList()
    {
        var vm = MakeVm();
        vm.PlantComponentRegistry.Clear();
        var dtos = vm.RegistryToDto();
        Assert.Empty(dtos);
    }

    [Fact]
    public void RegistryToDto_WithEntries_CountMatches()
    {
        var vm = MakeVm();
        vm.PlantComponentRegistry.Clear(); // auto-derived default entries would skew the count
        vm.PlantComponentRegistry.Add(new PlantComponentEntry { Name = "A" });
        vm.PlantComponentRegistry.Add(new PlantComponentEntry { Name = "B" });

        var dtos = vm.RegistryToDto();
        Assert.Equal(2, dtos.Count);
    }

    [Fact]
    public void RegistryToDto_PreservesId()
    {
        var vm = MakeVm();
        vm.PlantComponentRegistry.Clear(); // index [0] must hit the entry added below
        var id = Guid.NewGuid();
        vm.PlantComponentRegistry.Add(new PlantComponentEntry { Id = id, Name = "Test" });

        var dto = vm.RegistryToDto()[0];
        Assert.Equal(id, dto.Id);
    }

    [Fact]
    public void RegistryToDto_PreservesName()
    {
        var vm = MakeVm();
        vm.PlantComponentRegistry.Clear(); // index [0] must hit the entry added below
        vm.PlantComponentRegistry.Add(new PlantComponentEntry { Name = "Zuluftventilator" });

        var dto = vm.RegistryToDto()[0];
        Assert.Equal("Zuluftventilator", dto.Name);
    }

    [Fact]
    public void RegistryToDto_PreservesRelevanceFlags()
    {
        var vm = MakeVm();
        vm.PlantComponentRegistry.Clear(); // index [0] must hit the entry added below
        vm.PlantComponentRegistry.Add(new PlantComponentEntry
        {
            Name                          = "Lufterhitzer",
            RelevantForFunktionsbeschrieb = true,
            RelevantForWartungsdokument   = true,
            RelevantForInbetriebnahme     = false,
        });

        var dto = vm.RegistryToDto()[0];
        Assert.True(dto.RelevantForFunktionsbeschrieb);
        Assert.True(dto.RelevantForWartungsdokument);
        Assert.False(dto.RelevantForInbetriebnahme);
    }

    // ── Full round-trip: RegistryToDto → RestorePlantComponentRegistry ────────

    [Fact]
    public void RegistryRoundTrip_AutoSuggestedEntries_SurviveRoundTrip()
    {
        // 1. Set up VM and pre-populate registry via Rebuild.
        var anlage = new AnlageViewModel();
        anlage.Schema.Devices.Add(new DeviceViewModel(1, Medium.Zuluft, "", 0, 0)
        {
            Typ = ApparatTyp.Ventilator
        });
        var vm = MakeVm(anlage);
        Assert.Contains(vm.PlantComponentRegistry,
            e => e.Typ == PlantComponentType.Ventilator);

        // 2. Serialize to DTOs.
        var dtos = vm.RegistryToDto();
        Assert.NotEmpty(dtos);

        // 3. Create fresh VM and restore.
        var vm2 = MakeVm(anlage);
        vm2.PlantComponentRegistry.Clear();
        vm2.RestorePlantComponentRegistry(dtos);

        // 4. Verify the ventilator entry survived the round-trip.
        Assert.Contains(vm2.PlantComponentRegistry,
            e => e.Typ == PlantComponentType.Ventilator);
    }

    [Fact]
    public void RegistryRoundTrip_ManualEntries_SurviveRoundTrip()
    {
        var vm = MakeVm();
        vm.PlantComponentRegistry.Add(new PlantComponentEntry
        {
            Name   = "Sonderbauteil",
            Source = PlantComponentSource.Manual,
            RelevantForWartungsdokument = true,
        });

        var dtos = vm.RegistryToDto();
        var vm2 = MakeVm();
        vm2.PlantComponentRegistry.Clear();
        vm2.RestorePlantComponentRegistry(dtos);

        var entry = vm2.PlantComponentRegistry.Single(e => e.Name == "Sonderbauteil");
        Assert.Equal(PlantComponentSource.Manual, entry.Source);
        Assert.True(entry.RelevantForWartungsdokument);
    }

    // ── JSON backward-compatibility ───────────────────────────────────────────

    [Fact]
    public void ProjectSerializer_OldProjectWithoutPlantComponentRegistryField_LoadsWithNullRegistry()
    {
        // Simulate an old JSON file that pre-dates the PlantComponentRegistry field.
        const string json = """
            {
              "fileType": "Project",
              "version": 1,
              "anlagen": [
                {
                  "name": "Alte Anlage",
                  "schema": {
                    "wrgEnabled": false,
                    "devices": []
                  }
                }
              ]
            }
            """;

        var tempFile = Path.Combine(Path.GetTempPath(),
            $"test_pcr_migration_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, json);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            // The field was absent → must deserialise as null (not throw).
            Assert.Null(loaded.Anlagen[0].PlantComponentRegistry);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectSerializer_OldProjectWithNullRegistry_RestoreRebuildsFromSchema()
    {
        // Verify that the migration path (null → Rebuild) works end-to-end:
        // save a project without a registry, load it, then call
        // RestorePlantComponentRegistry(null) and verify the registry is rebuilt.
        var anlage = new AnlageViewModel();
        anlage.Schema.Devices.Add(new DeviceViewModel(1, Medium.Zuluft, "", 0, 0)
        {
            Typ = ApparatTyp.Lufterhitzer
        });

        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new()
                {
                    Name = "Alte Anlage",
                    // PlantComponentRegistry intentionally omitted (old project).
                }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(),
            $"test_pcr_rebuild_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            // The field is absent → null.
            Assert.Null(loaded.Anlagen[0].PlantComponentRegistry);

            // Simulate what the app does on load: Restore with null → Rebuild.
            var vm = MakeVm(anlage);
            vm.PlantComponentRegistry.Clear();
            vm.RestorePlantComponentRegistry(loaded.Anlagen[0].PlantComponentRegistry);

            // Registry should now be populated from the schema.
            Assert.NotEmpty(vm.PlantComponentRegistry);
            Assert.Contains(vm.PlantComponentRegistry,
                e => e.Typ == PlantComponentType.Lufterhitzer);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }
}
