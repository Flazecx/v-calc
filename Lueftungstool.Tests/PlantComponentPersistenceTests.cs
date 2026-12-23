using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the persistence of the new <see cref="PlantComponentEntry"/> state fields:
/// <list type="bullet">
///   <item><see cref="PlantComponentEntry.IsActive"/> / <see cref="PlantComponentEntryDto.IsActive"/></item>
///   <item><see cref="PlantComponentEntry.IsSuppressed"/> / <see cref="PlantComponentEntryDto.IsSuppressed"/></item>
///   <item><see cref="PlantComponentEntry.MaintenanceIntervalSource"/> / <see cref="PlantComponentEntryDto.MaintenanceIntervalSource"/></item>
///   <item><see cref="PlantComponentEntry.EffectiveMaintenanceInterval"/> / <see cref="PlantComponentEntryDto.EffectiveMaintenanceInterval"/></item>
/// </list>
/// <para>
/// Also verifies backward compatibility: older project files that do not contain these
/// fields can still be loaded without errors, and the loaded entries use sensible defaults.
/// </para>
/// </summary>
public class PlantComponentPersistenceTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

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

    // ── PlantComponentEntryDto – new field defaults ───────────────────────────

    [Fact]
    public void PlantComponentEntryDto_IsActive_DefaultsToTrue()
    {
        var dto = new PlantComponentEntryDto();
        Assert.True(dto.IsActive);
    }

    [Fact]
    public void PlantComponentEntryDto_IsSuppressed_DefaultsToFalse()
    {
        var dto = new PlantComponentEntryDto();
        Assert.False(dto.IsSuppressed);
    }

    [Fact]
    public void PlantComponentEntryDto_MaintenanceIntervalSource_DefaultsToAuto()
    {
        var dto = new PlantComponentEntryDto();
        Assert.Equal(MaintenanceIntervalSource.Auto, dto.MaintenanceIntervalSource);
    }

    [Fact]
    public void PlantComponentEntryDto_EffectiveMaintenanceInterval_DefaultsToNull()
    {
        var dto = new PlantComponentEntryDto();
        Assert.Null(dto.EffectiveMaintenanceInterval);
    }

    // ── JSON round-trip: IsActive / IsSuppressed ──────────────────────────────

    [Fact]
    public void ProjectSerializer_IsActiveFalse_SurvivesRoundTrip()
    {
        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new()
                {
                    Name = "Anlage 1",
                    PlantComponentRegistry = new List<PlantComponentEntryDto>
                    {
                        new()
                        {
                            Name     = "Deaktivierter Filter",
                            Typ      = PlantComponentType.Filter,
                            IsActive = false,
                        }
                    }
                }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_lifecycle_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            var entry = loaded.Anlagen[0].PlantComponentRegistry![0];
            Assert.False(entry.IsActive);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectSerializer_IsSuppressedTrue_SurvivesRoundTrip()
    {
        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new()
                {
                    Name = "Anlage 1",
                    PlantComponentRegistry = new List<PlantComponentEntryDto>
                    {
                        new()
                        {
                            Name         = "Unterdrückter Ventilator",
                            Typ          = PlantComponentType.Ventilator,
                            IsSuppressed = true,
                        }
                    }
                }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_suppressed_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            var entry = loaded.Anlagen[0].PlantComponentRegistry![0];
            Assert.True(entry.IsSuppressed);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    // ── JSON round-trip: maintenance interval ─────────────────────────────────

    [Fact]
    public void ProjectSerializer_ManualMaintenanceInterval_SurvivesRoundTrip()
    {
        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new()
                {
                    Name = "Anlage 1",
                    PlantComponentRegistry = new List<PlantComponentEntryDto>
                    {
                        new()
                        {
                            Name                         = "Zuluftventilator",
                            Typ                          = PlantComponentType.Ventilator,
                            MaintenanceIntervalSource    = MaintenanceIntervalSource.Manual,
                            EffectiveMaintenanceInterval = "Halbjährlich",
                        }
                    }
                }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_interval_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            var entry = loaded.Anlagen[0].PlantComponentRegistry![0];
            Assert.Equal(MaintenanceIntervalSource.Manual, entry.MaintenanceIntervalSource);
            Assert.Equal("Halbjährlich", entry.EffectiveMaintenanceInterval);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectSerializer_AutoMaintenanceInterval_SurvivesRoundTrip()
    {
        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new()
                {
                    Name = "Anlage 1",
                    PlantComponentRegistry = new List<PlantComponentEntryDto>
                    {
                        new()
                        {
                            Name                      = "Filter Zuluft",
                            Typ                       = PlantComponentType.Filter,
                            MaintenanceIntervalSource = MaintenanceIntervalSource.Auto,
                        }
                    }
                }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_autointerval_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            var entry = loaded.Anlagen[0].PlantComponentRegistry![0];
            Assert.Equal(MaintenanceIntervalSource.Auto, entry.MaintenanceIntervalSource);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    // ── Backward compatibility: old JSON without new fields ───────────────────

    [Fact]
    public void OldProject_WithoutIsActiveField_LoadsWithDefaultTrue()
    {
        const string json = """
            {
              "fileType": "Project",
              "version": 1,
              "anlagen": [
                {
                  "name": "Alte Anlage",
                  "schema": { "wrgEnabled": false, "devices": [] },
                  "plantComponentRegistry": [
                    { "id": "11111111-1111-1111-1111-111111111111", "name": "Ventilator", "typ": "ventilator", "source": "schemaDerived" }
                  ]
                }
              ]
            }
            """;

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_compat_active_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, json);
            var loaded = ProjectSerializer.Load(tempFile);

            var entry = loaded.Anlagen[0].PlantComponentRegistry![0];
            // IsActive defaults to true when the field is absent in the JSON.
            Assert.True(entry.IsActive);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void OldProject_WithoutIsSuppressedField_LoadsWithDefaultFalse()
    {
        const string json = """
            {
              "fileType": "Project",
              "version": 1,
              "anlagen": [
                {
                  "name": "Alte Anlage",
                  "schema": { "wrgEnabled": false, "devices": [] },
                  "plantComponentRegistry": [
                    { "id": "22222222-2222-2222-2222-222222222222", "name": "Filter", "typ": "filter", "source": "schemaDerived" }
                  ]
                }
              ]
            }
            """;

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_compat_suppressed_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, json);
            var loaded = ProjectSerializer.Load(tempFile);

            var entry = loaded.Anlagen[0].PlantComponentRegistry![0];
            // IsSuppressed defaults to false when the field is absent in the JSON.
            Assert.False(entry.IsSuppressed);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void OldProject_WithoutMaintenanceFields_LoadsWithAutoSource()
    {
        const string json = """
            {
              "fileType": "Project",
              "version": 1,
              "anlagen": [
                {
                  "name": "Alte Anlage",
                  "schema": { "wrgEnabled": false, "devices": [] },
                  "plantComponentRegistry": [
                    { "id": "33333333-3333-3333-3333-333333333333", "name": "Lufterhitzer", "typ": "lufterhitzer", "source": "schemaDerived" }
                  ]
                }
              ]
            }
            """;

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_compat_interval_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, json);
            var loaded = ProjectSerializer.Load(tempFile);

            var entry = loaded.Anlagen[0].PlantComponentRegistry![0];
            // MaintenanceIntervalSource defaults to Auto when absent in JSON.
            Assert.Equal(MaintenanceIntervalSource.Auto, entry.MaintenanceIntervalSource);
            Assert.Null(entry.EffectiveMaintenanceInterval);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    // ── VM-level: RegistryToDto preserves new fields ──────────────────────────

    [Fact]
    public void RegistryToDto_PreservesIsActive()
    {
        var vm = MakeVm();
        vm.PlantComponentRegistry.Clear(); // index [0] must hit the entry added below
        vm.PlantComponentRegistry.Add(new PlantComponentEntry
        {
            Name     = "Test",
            IsActive = false,
        });

        var dto = vm.RegistryToDto()[0];
        Assert.False(dto.IsActive);
    }

    [Fact]
    public void RegistryToDto_PreservesIsSuppressed()
    {
        var vm = MakeVm();
        vm.PlantComponentRegistry.Clear(); // index [0] must hit the entry added below
        vm.PlantComponentRegistry.Add(new PlantComponentEntry
        {
            Name         = "Test",
            IsSuppressed = true,
        });

        var dto = vm.RegistryToDto()[0];
        Assert.True(dto.IsSuppressed);
    }

    [Fact]
    public void RegistryToDto_PreservesManualMaintenanceInterval()
    {
        var vm = MakeVm();
        vm.PlantComponentRegistry.Clear(); // index [0] must hit the entry added below
        var entry = new PlantComponentEntry
        {
            Name = "Filter",
            Typ  = PlantComponentType.Filter,
        };
        entry.SetManualMaintenanceInterval("Quartalsweise");
        vm.PlantComponentRegistry.Add(entry);

        var dto = vm.RegistryToDto()[0];
        Assert.Equal(MaintenanceIntervalSource.Manual, dto.MaintenanceIntervalSource);
        Assert.Equal("Quartalsweise", dto.EffectiveMaintenanceInterval);
    }

    [Fact]
    public void RegistryToDto_AutoInterval_SourceIsAuto()
    {
        var vm = MakeVm();
        vm.PlantComponentRegistry.Add(new PlantComponentEntry
        {
            Name = "Ventilator",
            Typ  = PlantComponentType.Ventilator,
            // MaintenanceIntervalSource defaults to Auto
        });

        var dto = vm.RegistryToDto()[0];
        Assert.Equal(MaintenanceIntervalSource.Auto, dto.MaintenanceIntervalSource);
    }

    // ── VM-level: RestorePlantComponentRegistry restores new fields ───────────

    [Fact]
    public void RestoreRegistry_PreservesIsActiveFalse()
    {
        var vm = MakeVm();
        vm.RestorePlantComponentRegistry(new List<PlantComponentEntryDto>
        {
            new() { Name = "Test", IsActive = false }
        });

        Assert.False(vm.PlantComponentRegistry[0].IsActive);
    }

    [Fact]
    public void RestoreRegistry_PreservesIsSuppressedTrue()
    {
        var vm = MakeVm();
        vm.RestorePlantComponentRegistry(new List<PlantComponentEntryDto>
        {
            new() { Name = "Test", IsSuppressed = true }
        });

        Assert.True(vm.PlantComponentRegistry[0].IsSuppressed);
    }

    [Fact]
    public void RestoreRegistry_ManualInterval_RestoredCorrectly()
    {
        var vm = MakeVm();
        vm.RestorePlantComponentRegistry(new List<PlantComponentEntryDto>
        {
            new()
            {
                Name                         = "Ventilator",
                Typ                          = PlantComponentType.Ventilator,
                MaintenanceIntervalSource    = MaintenanceIntervalSource.Manual,
                EffectiveMaintenanceInterval = "Monatlich",
            }
        });

        var entry = vm.PlantComponentRegistry[0];
        Assert.Equal(MaintenanceIntervalSource.Manual, entry.MaintenanceIntervalSource);
        Assert.Equal("Monatlich", entry.EffectiveMaintenanceInterval);
    }

    [Fact]
    public void RestoreRegistry_AutoInterval_EffectiveIntervalComputedFromTyp()
    {
        // When source is Auto, the effective interval should come from the suggestion
        // service (via OnTypChanged), not a persisted override value.
        var vm = MakeVm();
        vm.RestorePlantComponentRegistry(new List<PlantComponentEntryDto>
        {
            new()
            {
                Name                      = "Filter",
                Typ                       = PlantComponentType.Filter,
                MaintenanceIntervalSource = MaintenanceIntervalSource.Auto,
                // EffectiveMaintenanceInterval not set – will be computed from Typ
            }
        });

        var entry = vm.PlantComponentRegistry[0];
        Assert.Equal(MaintenanceIntervalSource.Auto, entry.MaintenanceIntervalSource);
        // Filter → "Halbjährlich" per MaintenanceIntervalSuggestionService
        Assert.Equal("Halbjährlich", entry.EffectiveMaintenanceInterval);
    }

    // ── Full VM round-trip: RegistryToDto → RestorePlantComponentRegistry ─────

    [Fact]
    public void FullRoundTrip_IsActiveAndIsSuppressed_Preserved()
    {
        var vm = MakeVm();
        vm.PlantComponentRegistry.Add(new PlantComponentEntry
        {
            Name         = "Komponent A",
            IsActive     = false,
            IsSuppressed = true,
        });

        var dtos = vm.RegistryToDto();
        var vm2  = MakeVm();
        vm2.PlantComponentRegistry.Clear();
        vm2.RestorePlantComponentRegistry(dtos);

        var entry = vm2.PlantComponentRegistry.Single(e => e.Name == "Komponent A");
        Assert.False(entry.IsActive);
        Assert.True(entry.IsSuppressed);
    }

    [Fact]
    public void FullRoundTrip_ManualInterval_Preserved()
    {
        var vm = MakeVm();
        var source = new PlantComponentEntry
        {
            Name = "Luftkühler",
            Typ  = PlantComponentType.Luftkuehler,
        };
        source.SetManualMaintenanceInterval("Quartalsweise");
        vm.PlantComponentRegistry.Add(source);

        var dtos = vm.RegistryToDto();
        var vm2  = MakeVm();
        vm2.PlantComponentRegistry.Clear();
        vm2.RestorePlantComponentRegistry(dtos);

        var entry = vm2.PlantComponentRegistry.Single(e => e.Name == "Luftkühler");
        Assert.Equal(MaintenanceIntervalSource.Manual, entry.MaintenanceIntervalSource);
        Assert.Equal("Quartalsweise", entry.EffectiveMaintenanceInterval);
    }
}
