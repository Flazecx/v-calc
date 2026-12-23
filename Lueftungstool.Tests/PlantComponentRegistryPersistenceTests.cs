using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using System.IO;
using System.Linq;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the persistence (save/load round-trip) and migration of
/// <see cref="PlantComponentEntryDto"/> / <see cref="AnlageDto.PlantComponentRegistry"/>.
/// </summary>
public class PlantComponentRegistryPersistenceTests
{
    // ── PlantComponentEntryDto – defaults ─────────────────────────────────────

    [Fact]
    public void PlantComponentEntryDto_NewInstance_HasEmptyName()
    {
        var dto = new PlantComponentEntryDto();
        Assert.Equal("", dto.Name);
    }

    [Fact]
    public void PlantComponentEntryDto_NewInstance_DefaultsToManualSource()
    {
        var dto = new PlantComponentEntryDto();
        Assert.Equal(PlantComponentSource.Manual, dto.Source);
    }

    [Fact]
    public void PlantComponentEntryDto_NewInstance_RelevanceFlagsAreFalseByDefault()
    {
        var dto = new PlantComponentEntryDto();
        Assert.False(dto.RelevantForFunktionsbeschrieb);
        Assert.False(dto.RelevantForWartungsdokument);
        Assert.False(dto.RelevantForInbetriebnahme);
    }

    // ── AnlageDto – PlantComponentRegistry field ──────────────────────────────

    [Fact]
    public void AnlageDto_PlantComponentRegistry_IsNullByDefault()
    {
        var dto = new AnlageDto { Name = "Anlage 1" };
        Assert.Null(dto.PlantComponentRegistry);
    }

    // ── JSON round-trip ───────────────────────────────────────────────────────

    [Fact]
    public void ProjectSerializer_PlantComponentRegistry_RoundTrip()
    {
        var entryId = Guid.NewGuid();
        var schemaDeviceId = Guid.NewGuid();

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
                            Id                            = entryId,
                            Name                          = "Zuluftventilator",
                            Bezeichnung                   = "ZLV-01",
                            Typ                           = PlantComponentType.Ventilator,
                            Source                        = PlantComponentSource.SchemaDerived,
                            SchemaDeviceId                = schemaDeviceId,
                            RelevantForFunktionsbeschrieb = true,
                            RelevantForWartungsdokument   = true,
                            RelevantForInbetriebnahme     = false,
                            IsAutoSuggested               = true,
                            Herkunft                      = "Abgeleitet aus Schemaapparat",
                            DokumentBezeichnung           = "Zuluftventilator (Lüftungsgerät)",
                        },
                        new()
                        {
                            Id     = Guid.NewGuid(),
                            Name   = "Handschalter",
                            Typ    = PlantComponentType.Sonstiges,
                            Source = PlantComponentSource.Manual,
                            RelevantForWartungsdokument = true,
                        }
                    }
                }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_pcr_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            var registry = loaded.Anlagen[0].PlantComponentRegistry;
            Assert.NotNull(registry);
            Assert.Equal(2, registry!.Count);

            var fan = registry[0];
            Assert.Equal(entryId, fan.Id);
            Assert.Equal("Zuluftventilator", fan.Name);
            Assert.Equal("ZLV-01", fan.Bezeichnung);
            Assert.Equal(PlantComponentType.Ventilator, fan.Typ);
            Assert.Equal(PlantComponentSource.SchemaDerived, fan.Source);
            Assert.Equal(schemaDeviceId, fan.SchemaDeviceId);
            Assert.True(fan.RelevantForFunktionsbeschrieb);
            Assert.True(fan.RelevantForWartungsdokument);
            Assert.False(fan.RelevantForInbetriebnahme);
            Assert.True(fan.IsAutoSuggested);
            Assert.Equal("Abgeleitet aus Schemaapparat", fan.Herkunft);
            Assert.Equal("Zuluftventilator (Lüftungsgerät)", fan.DokumentBezeichnung);

            var manual = registry[1];
            Assert.Equal("Handschalter", manual.Name);
            Assert.Equal(PlantComponentSource.Manual, manual.Source);
            Assert.Null(manual.SchemaDeviceId);
            Assert.True(manual.RelevantForWartungsdokument);
            Assert.False(manual.RelevantForFunktionsbeschrieb);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectSerializer_NullPlantComponentRegistry_RoundTrip_StaysNull()
    {
        // Old project file: PlantComponentRegistry is not set → must remain null after round-trip.
        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new() { Name = "Anlage 1" /* PlantComponentRegistry intentionally not set */ }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_pcr_null_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            Assert.Null(loaded.Anlagen[0].PlantComponentRegistry);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectSerializer_EmptyPlantComponentRegistry_RoundTrip()
    {
        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new()
                {
                    Name = "Anlage 1",
                    PlantComponentRegistry = new List<PlantComponentEntryDto>()
                }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_pcr_empty_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            var registry = loaded.Anlagen[0].PlantComponentRegistry;
            Assert.NotNull(registry);
            Assert.Empty(registry!);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectSerializer_MultipleAnlagen_EachHasSeparateRegistry()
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
                        new() { Name = "Ventilator A1", Typ = PlantComponentType.Ventilator }
                    }
                },
                new()
                {
                    Name = "Anlage 2",
                    PlantComponentRegistry = new List<PlantComponentEntryDto>
                    {
                        new() { Name = "Filter A2",   Typ = PlantComponentType.Filter },
                        new() { Name = "Ventilator A2", Typ = PlantComponentType.Ventilator }
                    }
                },
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_pcr_multi_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Equal(2, loaded.Anlagen.Count);

            var r1 = loaded.Anlagen[0].PlantComponentRegistry;
            Assert.NotNull(r1);
            Assert.Single(r1!);
            Assert.Equal("Ventilator A1", r1[0].Name);

            var r2 = loaded.Anlagen[1].PlantComponentRegistry;
            Assert.NotNull(r2);
            Assert.Equal(2, r2!.Count);
            Assert.Equal("Filter A2", r2[0].Name);
            Assert.Equal("Ventilator A2", r2[1].Name);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }
}
