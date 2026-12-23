using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.Generic;
using System.IO;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the migration and persistence of the control-concept pipeline.
/// Covers:
/// <list type="bullet">
///   <item><see cref="SchemaToControlConceptMapper"/> deriving a concept from SchemaViewModel state</item>
///   <item>Legacy project files (null ControlConcept) migrating via Regl* flags</item>
///   <item>ProjectSerializer round-trips for control-concept related data</item>
/// </list>
/// </summary>
public class ControlConceptMigrationTests
{
    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Builds a SchemaDto containing a single device of the given type on the
    /// given medium, with an optional RegelTyp string.
    /// </summary>
    private static SchemaDto SingleDeviceSchema(
        ApparatTyp typ,
        Medium medium = Medium.Zuluft,
        string? regelTyp = null)
    {
        return new SchemaDto
        {
            Devices = new List<DeviceDto>
            {
                new DeviceDto
                {
                    Id       = 1,
                    Typ      = typ,
                    Medium   = medium,
                    Name     = typ.ToString(),
                    RegelTyp = regelTyp,
                },
            },
        };
    }

    // ── SchemaToControlConceptMapper – device inventory ──────────────────────

    [Fact]
    public void Mapper_DefaultSchema_FanFlagsMatchDefaultInventory()
    {
        // Fresh SchemaViewModel has no devices → both fan flags false.
        var vm = new SchemaViewModel();
        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.False(concept.Functions.ZuluftventilatorEnabled);
        Assert.False(concept.Functions.AbluftventilatorEnabled);
    }

    [Fact]
    public void Mapper_SupplyFan_SetsZuluftventilatorEnabled()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(SingleDeviceSchema(ApparatTyp.Ventilator, Medium.Zuluft));

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Functions.ZuluftventilatorEnabled);
        Assert.False(concept.Functions.AbluftventilatorEnabled);
    }

    [Fact]
    public void Mapper_ExtractFan_SetsAbluftventilatorEnabled()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(SingleDeviceSchema(ApparatTyp.Ventilator, Medium.Abluft));

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.False(concept.Functions.ZuluftventilatorEnabled);
        Assert.True(concept.Functions.AbluftventilatorEnabled);
    }

    [Fact]
    public void Mapper_FanWithDruckregelungRegelTyp_SetsDruckregelungEnabled()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(SingleDeviceSchema(
            ApparatTyp.Ventilator, Medium.Zuluft,
            regelTyp: "Druckregelung Staudruck"));

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Functions.DruckregelungEnabled);
    }

    [Fact]
    public void Mapper_FanWithoutDruckregelung_LeavesDruckregelungDisabled()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(SingleDeviceSchema(
            ApparatTyp.Ventilator, Medium.Zuluft,
            regelTyp: "Einfache Drehzahlregelung"));

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.False(concept.Functions.DruckregelungEnabled);
    }

    [Fact]
    public void Mapper_HeatingCoil_SetsHeizregisterEnabled()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(SingleDeviceSchema(ApparatTyp.Lufterhitzer));

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Functions.HeizregisterEnabled);
    }

    [Fact]
    public void Mapper_CoolingCoil_SetsKuehlregisterEnabled()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(SingleDeviceSchema(ApparatTyp.Luftkuehler));

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Functions.KuehlregisterEnabled);
    }

    [Fact]
    public void Mapper_CoolingCoilWithKaskadenregelung_SetsKaskadenregelungEnabled()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(SingleDeviceSchema(
            ApparatTyp.Luftkuehler, Medium.Zuluft,
            regelTyp: "Kaskadenregelung Raum-Zuluft"));

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Functions.KaskadenregelungEnabled);
    }

    [Fact]
    public void Mapper_HeatingCoilWithKaskadenregelung_SetsKaskadenregelungEnabled()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(SingleDeviceSchema(
            ApparatTyp.Lufterhitzer, Medium.Zuluft,
            regelTyp: "Kaskadenregelung Raum-Zuluft"));

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Functions.KaskadenregelungEnabled);
    }

    [Fact]
    public void Mapper_Befeuchter_SetsBefeuchterEnabled()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(SingleDeviceSchema(ApparatTyp.Befeuchter));

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Functions.BefeuchterEnabled);
    }

    [Fact]
    public void Mapper_WrgEnabled_SetsWrgEnabled()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(new SchemaDto { WrgEnabled = true, SelectedWrgTyp = WrgTyp.Rotationswaermetauscher });

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Functions.WrgEnabled);
        Assert.Equal(WrgTypConfig.Rotationswaermetauscher, concept.Functions.WrgTyp);
    }

    [Fact]
    public void Mapper_WrgDisabled_LeavesWrgDisabled()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(new SchemaDto { WrgEnabled = false });

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.False(concept.Functions.WrgEnabled);
    }

    [Fact]
    public void Mapper_FrostschutzEnabled_SetsFrostschutzEnabled()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(new SchemaDto { FrostschutzEnabled = true });

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Safety.FrostschutzEnabled);
    }

    [Fact]
    public void Mapper_ReglBrandfall_SetsBrandfallEnabled()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(new SchemaDto { ReglBrandfall = true });

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Safety.BrandfallEnabled);
        Assert.True(concept.OperatingMode.Brandfall);
    }

    [Fact]
    public void Mapper_ReglCo2Steuerung_SetsCo2RegelungEnabled()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(new SchemaDto { ReglCo2Steuerung = true });

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Functions.Co2RegelungEnabled);
    }

    [Fact]
    public void Mapper_ReglAnwesenheit_SetsAnwesenheitEnabled()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(new SchemaDto { ReglAnwesenheit = true });

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Functions.AnwesenheitEnabled);
    }

    [Fact]
    public void Mapper_ReglNachtAuskuehlung_SetsNachtMode()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(new SchemaDto { ReglNachtAuskuehlung = true });

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.OperatingMode.Nacht);
    }

    // ── Typical HLK scenarios via mapper ─────────────────────────────────────

    [Fact]
    public void Mapper_VentilatorMitDruckregelung_CorrectFunctionConfig()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(SingleDeviceSchema(
            ApparatTyp.Ventilator, Medium.Zuluft,
            regelTyp: "Druckregelung Staudruck"));

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Functions.ZuluftventilatorEnabled);
        Assert.True(concept.Functions.DruckregelungEnabled);
        Assert.False(concept.Functions.HeizregisterEnabled);
    }

    [Fact]
    public void Mapper_LufterhitzerMitZulufttemperaturregelung_CorrectFunctionConfig()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(new SchemaDto
        {
            Devices = new List<DeviceDto>
            {
                new DeviceDto { Id = 1, Typ = ApparatTyp.Ventilator,    Medium = Medium.Zuluft, Name = "V-ZUL" },
                new DeviceDto { Id = 2, Typ = ApparatTyp.Lufterhitzer,  Medium = Medium.Zuluft, Name = "LE-ZUL",
                                RegelTyp = "Einfache Zulufttemperaturregelung" },
            },
        });

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Functions.ZuluftventilatorEnabled);
        Assert.True(concept.Functions.HeizregisterEnabled);
        Assert.False(concept.Functions.KaskadenregelungEnabled);
    }

    [Fact]
    public void Mapper_LuftkaehlerMitKaskadenregelung_CorrectFunctionConfig()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(new SchemaDto
        {
            Devices = new List<DeviceDto>
            {
                new DeviceDto { Id = 1, Typ = ApparatTyp.Ventilator,   Medium = Medium.Zuluft, Name = "V-ZUL" },
                new DeviceDto { Id = 2, Typ = ApparatTyp.Luftkuehler,  Medium = Medium.Zuluft, Name = "LK-ZUL",
                                RegelTyp = "Kaskadenregelung Raum-Zuluft" },
            },
        });

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Functions.KuehlregisterEnabled);
        Assert.True(concept.Functions.KaskadenregelungEnabled);
        Assert.False(concept.Functions.HeizregisterEnabled);
    }

    [Fact]
    public void Mapper_WrgMitFrostschutz_BothFlagsSet()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(new SchemaDto
        {
            WrgEnabled         = true,
            SelectedWrgTyp     = WrgTyp.Plattentauscher,
            FrostschutzEnabled = true,
        });

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Functions.WrgEnabled);
        Assert.Equal(WrgTypConfig.Plattenwaermetauscher, concept.Functions.WrgTyp);
        Assert.True(concept.Safety.FrostschutzEnabled);
    }

    [Fact]
    public void Mapper_Co2RegelungUndAnwesenheit_BothFlagsSet()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(new SchemaDto
        {
            ReglCo2Steuerung = true,
            ReglAnwesenheit  = true,
        });

        var concept = SchemaToControlConceptMapper.Map(vm);

        Assert.True(concept.Functions.Co2RegelungEnabled);
        Assert.True(concept.Functions.AnwesenheitEnabled);
    }

    // ── Legacy project migration (null ControlConcept) ────────────────────────

    [Fact]
    public void Migration_LegacyProject_NullControlConcept_DoesNotThrow()
    {
        var vm = new SchemaViewModel();
        var dto = new SchemaDto { ControlConcept = null };

        var ex = Record.Exception(() => vm.ApplySchemaDto(dto));

        Assert.Null(ex);
    }

    [Fact]
    public void Migration_LegacyProject_NullControlConcept_DerivedConceptIsNonNull()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(new SchemaDto { ControlConcept = null });

        Assert.NotNull(vm.DerivedControlConcept);
    }

    [Fact]
    public void Migration_LegacyProject_ReglBrandfallTrue_BrandfallEnabledInDerivedConcept()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(new SchemaDto
        {
            ReglBrandfall   = true,
            ControlConcept  = null,  // simulate old project file
        });

        Assert.True(vm.DerivedControlConcept.Safety.BrandfallEnabled);
        Assert.True(vm.DerivedControlConcept.OperatingMode.Brandfall);
    }

    [Fact]
    public void Migration_LegacyProject_ReglCo2True_Co2EnabledInDerivedConcept()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(new SchemaDto
        {
            ReglCo2Steuerung = true,
            ControlConcept   = null,
        });

        Assert.True(vm.DerivedControlConcept.Functions.Co2RegelungEnabled);
    }

    [Fact]
    public void Migration_LegacyProject_DeviceInventory_DerivedFromDevices()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(new SchemaDto
        {
            ControlConcept = null,
            Devices = new List<DeviceDto>
            {
                new DeviceDto { Id = 1, Typ = ApparatTyp.Ventilator,   Medium = Medium.Zuluft, Name = "V-ZUL" },
                new DeviceDto { Id = 2, Typ = ApparatTyp.Ventilator,   Medium = Medium.Abluft, Name = "V-ABL" },
                new DeviceDto { Id = 3, Typ = ApparatTyp.Lufterhitzer, Medium = Medium.Zuluft, Name = "LE" },
            },
        });

        Assert.True(vm.DerivedControlConcept.Functions.ZuluftventilatorEnabled);
        Assert.True(vm.DerivedControlConcept.Functions.AbluftventilatorEnabled);
        Assert.True(vm.DerivedControlConcept.Functions.HeizregisterEnabled);
    }

    [Fact]
    public void Migration_LegacyProject_DefaultSetpoints_AreUsed()
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(new SchemaDto { ControlConcept = null });

        var defaults = new SetpointConfig();
        Assert.Equal(defaults.SollZulufttemperaturHeizen,  vm.DerivedControlConcept.Setpoints.SollZulufttemperaturHeizen);
        Assert.Equal(defaults.SollZulufttemperaturKuehlen, vm.DerivedControlConcept.Setpoints.SollZulufttemperaturKuehlen);
        Assert.Equal(defaults.Drucksollwert,               vm.DerivedControlConcept.Setpoints.Drucksollwert);
    }

    // ── ProjectSerializer round-trips for override data ───────────────────────

    [Fact]
    public void ProjectSerializer_IoPointOverrideDto_RoundTrip()
    {
        var overrideId = Guid.NewGuid();
        var schema = new SchemaDto
        {
            IoPointOverrides = new List<IoPointOverrideDto>
            {
                new IoPointOverrideDto
                {
                    SourceId      = overrideId,
                    Tag           = "CUSTOM-AI-01",
                    Bezeichnung   = "Angepasste Bezeichnung",
                    Einheit       = "°C",
                    Bemerkung     = "Kommentar",
                    SignalType    = "AI",
                    IsDeactivated = false,
                },
            },
        };

        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new AnlageDto { Name = "Test", Schema = schema }
            },
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_ovr_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            var loadedOverrides = loaded.Anlagen[0].Schema!.IoPointOverrides;
            Assert.Single(loadedOverrides);

            var ovr = loadedOverrides[0];
            Assert.Equal(overrideId,        ovr.SourceId);
            Assert.Equal("CUSTOM-AI-01",    ovr.Tag);
            Assert.Equal("Angepasste Bezeichnung", ovr.Bezeichnung);
            Assert.Equal("°C",              ovr.Einheit);
            Assert.Equal("Kommentar",       ovr.Bemerkung);
            Assert.Equal("AI",              ovr.SignalType);
            Assert.False(ovr.IsDeactivated);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectSerializer_IoPointOverrideDto_IsDeactivated_RoundTrip()
    {
        var overrideId = Guid.NewGuid();
        var schema = new SchemaDto
        {
            IoPointOverrides = new List<IoPointOverrideDto>
            {
                new IoPointOverrideDto
                {
                    SourceId      = overrideId,
                    IsDeactivated = true,
                },
            },
        };

        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new AnlageDto { Name = "Test", Schema = schema }
            },
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_ovrd_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            var ovr = loaded.Anlagen[0].Schema!.IoPointOverrides[0];
            Assert.Equal(overrideId, ovr.SourceId);
            Assert.True(ovr.IsDeactivated);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectSerializer_TextBlockOverrideDto_RoundTrip()
    {
        var schema = new SchemaDto
        {
            TextBlockOverrides = new List<TextBlockOverrideDto>
            {
                new TextBlockOverrideDto
                {
                    SectionKey    = "Fan",
                    Heading       = "Angepasster Titel",
                    Content       = "Angepasster Inhalt",
                    IsDeactivated = false,
                },
            },
        };

        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new AnlageDto { Name = "Test", Schema = schema }
            },
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_tbo_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            var loadedOverrides = loaded.Anlagen[0].Schema!.TextBlockOverrides;
            Assert.Single(loadedOverrides);

            var ovr = loadedOverrides[0];
            Assert.Equal("Fan",                  ovr.SectionKey);
            Assert.Equal("Angepasster Titel",    ovr.Heading);
            Assert.Equal("Angepasster Inhalt",   ovr.Content);
            Assert.False(ovr.IsDeactivated);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectSerializer_TextBlockOverrideDto_Deactivated_RoundTrip()
    {
        var schema = new SchemaDto
        {
            TextBlockOverrides = new List<TextBlockOverrideDto>
            {
                new TextBlockOverrideDto { SectionKey = "Safety.Frost", IsDeactivated = true },
            },
        };

        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new AnlageDto { Name = "Test", Schema = schema }
            },
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_tbod_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            var ovr = loaded.Anlagen[0].Schema!.TextBlockOverrides[0];
            Assert.Equal("Safety.Frost", ovr.SectionKey);
            Assert.True(ovr.IsDeactivated);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectSerializer_ControlConcept_RoundTrip()
    {
        var concept = new ControlConceptDefinition
        {
            Setpoints     = new SetpointConfig { Drucksollwert = 250.0, SollZulufttemperaturHeizen = 22.5 },
            OperatingMode = new OperatingModeConfig { Startlogik = StartlogikTyp.Kombiniert },
            Safety        = new SafetyConfig { Froststrategie = FrostrategieTyp.Vorheizregister },
        };

        var schema = new SchemaDto { ControlConcept = concept };
        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new AnlageDto { Name = "Test", Schema = schema }
            },
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_cc_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            var loadedConcept = loaded.Anlagen[0].Schema!.ControlConcept!;
            Assert.Equal(250.0,                             loadedConcept.Setpoints.Drucksollwert);
            Assert.Equal(22.5,                              loadedConcept.Setpoints.SollZulufttemperaturHeizen);
            Assert.Equal(StartlogikTyp.Kombiniert,          loadedConcept.OperatingMode.Startlogik);
            Assert.Equal(FrostrategieTyp.Vorheizregister,   loadedConcept.Safety.Froststrategie);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectSerializer_NullControlConcept_RoundTrip()
    {
        var schema = new SchemaDto { ControlConcept = null };
        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new AnlageDto { Name = "Test", Schema = schema }
            },
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_ccnull_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            // Null ControlConcept must survive the round-trip (not fabricated on save).
            Assert.Null(loaded.Anlagen[0].Schema!.ControlConcept);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }
}
