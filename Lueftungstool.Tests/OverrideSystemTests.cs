using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the manual override system for generated IO entries and text blocks.
/// Verifies that overrides survive re-generation cycles, that Origin tracking works,
/// and that persistence round-trips preserve override data.
/// </summary>
public class OverrideSystemTests
{
    // ── IoEntryOrigin ────────────────────────────────────────────────────────

    [Fact]
    public void IoEntry_Origin_DefaultsToGenerated()
    {
        var entry = new IoEntry();
        Assert.Equal(IoEntryOrigin.Generated, entry.Origin);
    }

    [Fact]
    public void IoEntry_Origin_CanBeSetToOverridden()
    {
        var entry = new IoEntry { Origin = IoEntryOrigin.Overridden };
        Assert.Equal(IoEntryOrigin.Overridden, entry.Origin);
    }

    [Fact]
    public void IoEntry_Origin_CanBeSetToManuallyAdded()
    {
        var entry = new IoEntry { Origin = IoEntryOrigin.ManuallyAdded };
        Assert.Equal(IoEntryOrigin.ManuallyAdded, entry.Origin);
    }

    [Fact]
    public void IoEntry_SourceKey_DefaultsNull()
    {
        var entry = new IoEntry();
        Assert.Null(entry.SourceKey);
    }

    [Fact]
    public void IoEntry_SourceKey_CanBeSet()
    {
        var entry = new IoEntry { SourceKey = "FAN-ZUL-SA" };
        Assert.Equal("FAN-ZUL-SA", entry.SourceKey);
    }

    // ── FunctionTextBlockOrigin ──────────────────────────────────────────────

    [Fact]
    public void FunctionTextBlock_Origin_DefaultsToGenerated()
    {
        var block = new FunctionTextBlock();
        Assert.Equal(FunctionTextBlockOrigin.Generated, block.Origin);
    }

    [Fact]
    public void FunctionTextBlock_Origin_CanBeSetToOverridden()
    {
        var block = new FunctionTextBlock { Origin = FunctionTextBlockOrigin.Overridden };
        Assert.Equal(FunctionTextBlockOrigin.Overridden, block.Origin);
    }

    // ── IoPointOverride model ────────────────────────────────────────────────

    [Fact]
    public void IoPointOverride_AllFieldsNullByDefault()
    {
        var ovr = new IoPointOverride();
        Assert.Null(ovr.Tag);
        Assert.Null(ovr.Bezeichnung);
        Assert.Null(ovr.Einheit);
        Assert.Null(ovr.Bemerkung);
        Assert.Null(ovr.SignalType);
        Assert.False(ovr.IsDeactivated);
    }

    [Fact]
    public void IoPointOverride_CanSetAllFields()
    {
        var id = Guid.NewGuid();
        var ovr = new IoPointOverride
        {
            SourceId      = id,
            Tag           = "AI-01",
            Bezeichnung   = "Zulufttemperatur",
            Einheit       = "°C",
            Bemerkung     = "Angepasst",
            SignalType    = "AI",
            IsDeactivated = false,
        };

        Assert.Equal(id, ovr.SourceId);
        Assert.Equal("AI-01", ovr.Tag);
        Assert.Equal("Zulufttemperatur", ovr.Bezeichnung);
        Assert.Equal("°C", ovr.Einheit);
        Assert.Equal("Angepasst", ovr.Bemerkung);
        Assert.Equal("AI", ovr.SignalType);
        Assert.False(ovr.IsDeactivated);
    }

    [Fact]
    public void IoPointOverride_IsDeactivated_CanBeSetToTrue()
    {
        var ovr = new IoPointOverride { IsDeactivated = true };
        Assert.True(ovr.IsDeactivated);
    }

    // ── TextBlockOverride model ──────────────────────────────────────────────

    [Fact]
    public void TextBlockOverride_AllFieldsNullOrDefaultByDefault()
    {
        var ovr = new TextBlockOverride();
        Assert.Equal(string.Empty, ovr.SectionKey);
        Assert.Null(ovr.Heading);
        Assert.Null(ovr.Content);
        Assert.False(ovr.IsDeactivated);
    }

    [Fact]
    public void TextBlockOverride_CanSetAllFields()
    {
        var ovr = new TextBlockOverride
        {
            SectionKey    = "Fan",
            Heading       = "Lüfter",
            Content       = "Angepasster Inhalt",
            IsDeactivated = false,
        };

        Assert.Equal("Fan", ovr.SectionKey);
        Assert.Equal("Lüfter", ovr.Heading);
        Assert.Equal("Angepasster Inhalt", ovr.Content);
        Assert.False(ovr.IsDeactivated);
    }

    // ── SchemaViewModel – IoPoint override management ───────────────────────

    [Fact]
    public void SchemaViewModel_IoPointOverrides_EmptyByDefault()
    {
        var vm = new SchemaViewModel();
        Assert.Empty(vm.IoPointOverrides);
    }

    [Fact]
    public void SchemaViewModel_RemoveIoPointOverride_NoopWhenNotPresent()
    {
        // Should not throw when removing a non-existent override.
        var vm = new SchemaViewModel();
        var ex = Record.Exception(() => vm.RemoveIoPointOverride(Guid.NewGuid()));
        Assert.Null(ex);
    }

    [Fact]
    public void SchemaViewModel_RemoveIoPointOverride_RemovesExistingOverride()
    {
        var vm     = new SchemaViewModel();
        var point  = new IoPointViewModel { IoEntryReferenceId = Guid.NewGuid() };
        var editVm = new IoPointEditViewModel { DeviceName = "" };
        editVm.LoadFrom(point);

        // Add a fake IoEntry so RecordIoPointOverride can find the linked entry.
        // (Even without a linked entry, the override is still stored.)
        vm.RecordIoPointOverride(point, editVm);
        Assert.Contains(point.IoEntryReferenceId!.Value, vm.IoPointOverrides.Keys);

        vm.RemoveIoPointOverride(point.IoEntryReferenceId!.Value);
        Assert.DoesNotContain(point.IoEntryReferenceId!.Value, vm.IoPointOverrides.Keys);
    }

    // ── SchemaViewModel – TextBlock override management ─────────────────────

    [Fact]
    public void SchemaViewModel_TextBlockOverrides_EmptyByDefault()
    {
        var vm = new SchemaViewModel();
        Assert.Empty(vm.TextBlockOverrides);
    }

    [Fact]
    public void SchemaViewModel_SetTextBlockOverride_AddsOverride()
    {
        var vm  = new SchemaViewModel();
        var ovr = new TextBlockOverride { SectionKey = "Fan", Content = "Angepasst" };

        vm.SetTextBlockOverride(ovr);

        Assert.Single(vm.TextBlockOverrides);
        Assert.Equal("Fan", vm.TextBlockOverrides[0].SectionKey);
        Assert.Equal("Angepasst", vm.TextBlockOverrides[0].Content);
    }

    [Fact]
    public void SchemaViewModel_SetTextBlockOverride_ReplacesExistingForSameSectionKey()
    {
        var vm   = new SchemaViewModel();
        var ovr1 = new TextBlockOverride { SectionKey = "Fan", Content = "Erster Inhalt" };
        var ovr2 = new TextBlockOverride { SectionKey = "Fan", Content = "Neuer Inhalt" };

        vm.SetTextBlockOverride(ovr1);
        vm.SetTextBlockOverride(ovr2);

        Assert.Single(vm.TextBlockOverrides);
        Assert.Equal("Neuer Inhalt", vm.TextBlockOverrides[0].Content);
    }

    [Fact]
    public void SchemaViewModel_RemoveTextBlockOverride_RemovesExisting()
    {
        var vm  = new SchemaViewModel();
        var ovr = new TextBlockOverride { SectionKey = "Fan", Content = "Inhalt" };

        vm.SetTextBlockOverride(ovr);
        vm.RemoveTextBlockOverride("Fan");

        Assert.Empty(vm.TextBlockOverrides);
    }

    [Fact]
    public void SchemaViewModel_RemoveTextBlockOverride_NoopWhenNotPresent()
    {
        var vm = new SchemaViewModel();
        var ex = Record.Exception(() => vm.RemoveTextBlockOverride("Fan"));
        Assert.Null(ex);
    }

    // ── SchemaViewModel – MergeTextBlockOverrides ────────────────────────────

    [Fact]
    public void MergeTextBlockOverrides_PassesThroughBlocksWithoutOverride()
    {
        var vm = new SchemaViewModel();
        var blocks = new List<FunctionTextBlock>
        {
            new() { SortOrder = 1, SectionKey = "Fan",     Content = "Original Fan" },
            new() { SortOrder = 2, SectionKey = "Heating", Content = "Original Heating" },
        };

        var merged = vm.MergeTextBlockOverrides(blocks);

        Assert.Equal(2, merged.Count);
        Assert.Equal("Original Fan", merged[0].Content);
        Assert.Equal("Original Heating", merged[1].Content);
        Assert.All(merged, b => Assert.Equal(FunctionTextBlockOrigin.Generated, b.Origin));
    }

    [Fact]
    public void MergeTextBlockOverrides_AppliesContentOverride()
    {
        var vm = new SchemaViewModel();
        vm.SetTextBlockOverride(new TextBlockOverride
        {
            SectionKey = "Fan",
            Content    = "Überschriebener Inhalt",
        });

        var blocks = new List<FunctionTextBlock>
        {
            new() { SortOrder = 1, SectionKey = "Fan", Content = "Original", Heading = "Lüfter" },
        };

        var merged = vm.MergeTextBlockOverrides(blocks);

        Assert.Single(merged);
        Assert.Equal("Überschriebener Inhalt", merged[0].Content);
        Assert.Equal("Lüfter", merged[0].Heading); // heading not overridden → kept
        Assert.Equal(FunctionTextBlockOrigin.Overridden, merged[0].Origin);
    }

    [Fact]
    public void MergeTextBlockOverrides_AppliesHeadingOverride()
    {
        var vm = new SchemaViewModel();
        vm.SetTextBlockOverride(new TextBlockOverride
        {
            SectionKey = "Fan",
            Heading    = "Neuer Titel",
        });

        var blocks = new List<FunctionTextBlock>
        {
            new() { SortOrder = 1, SectionKey = "Fan", Content = "Inhalt", Heading = "Alter Titel" },
        };

        var merged = vm.MergeTextBlockOverrides(blocks);

        Assert.Equal("Neuer Titel", merged[0].Heading);
        Assert.Equal("Inhalt", merged[0].Content); // content not overridden → kept
    }

    [Fact]
    public void MergeTextBlockOverrides_DeactivatedBlock_IsRemovedFromOutput()
    {
        var vm = new SchemaViewModel();
        vm.SetTextBlockOverride(new TextBlockOverride
        {
            SectionKey    = "Fan",
            IsDeactivated = true,
        });

        var blocks = new List<FunctionTextBlock>
        {
            new() { SortOrder = 1, SectionKey = "Fan",     Content = "Fan Content" },
            new() { SortOrder = 2, SectionKey = "Heating", Content = "Heating Content" },
        };

        var merged = vm.MergeTextBlockOverrides(blocks);

        Assert.Single(merged);
        Assert.Equal("Heating", merged[0].SectionKey);
    }

    [Fact]
    public void MergeTextBlockOverrides_ResultIsSortedBySortOrder()
    {
        var vm = new SchemaViewModel();
        var blocks = new List<FunctionTextBlock>
        {
            new() { SortOrder = 30, SectionKey = "C", Content = "C" },
            new() { SortOrder = 10, SectionKey = "A", Content = "A" },
            new() { SortOrder = 20, SectionKey = "B", Content = "B" },
        };

        var merged = vm.MergeTextBlockOverrides(blocks);

        Assert.Equal("A", merged[0].Content);
        Assert.Equal("B", merged[1].Content);
        Assert.Equal("C", merged[2].Content);
    }

    // ── UpdateIoList – override applied after regeneration ───────────────────

    [Fact]
    public void UpdateIoList_SetsSourceKeyToOriginalGeneratedTag()
    {
        var vm = new SchemaViewModel();
        vm.ReglBrandfall = true;  // triggers generation of Brandfall entries
        vm.UpdateIoList();

        Assert.All(vm.IoList, e => Assert.NotNull(e.SourceKey));
        // SourceKey must equal the original Tag before any override
        Assert.All(vm.IoList, e => Assert.Equal(e.Tag, e.SourceKey));
    }

    [Fact]
    public void UpdateIoList_Override_SurvivesRegeneration()
    {
        var vm = new SchemaViewModel();
        vm.ReglBrandfall = true;
        vm.UpdateIoList();

        // Pick the first generated entry to override
        var entry = vm.IoList.First();
        var entryId   = entry.Id;
        var sourceKey = entry.SourceKey!;
        var origTag   = entry.Tag;

        // Record an override (mimics the user editing the entry via dialog)
        var ovr = new IoPointOverride
        {
            SourceId = entryId,
            Tag      = "CUSTOM-TAG",
        };
        // Set override directly (bypassing the dialog path for test isolation)
        vm.RemoveIoPointOverride(entryId); // ensure clean slate
        // Use the internal dictionary indirectly via SetTextBlockOverride workaround:
        // Instead, use RecordIoPointOverride via a fake IoPointViewModel.
        var fakePoint = new IoPointViewModel
        {
            Name               = "CUSTOM-TAG",
            SignalType         = entry.IoTyp,
            Unit               = entry.Einheit,
            IoEntryReferenceId = entryId,
        };
        var editVm = new IoPointEditViewModel { DeviceName = "" };
        editVm.LoadFrom(fakePoint);
        vm.RecordIoPointOverride(fakePoint, editVm);

        // Trigger re-generation
        vm.UpdateIoList();

        // The overridden entry should still exist and reflect the override
        var overriddenEntry = vm.IoList.FirstOrDefault(e => e.SourceKey == sourceKey);
        Assert.NotNull(overriddenEntry);
        Assert.Equal("CUSTOM-TAG", overriddenEntry.Tag);
        Assert.Equal(IoEntryOrigin.Overridden, overriddenEntry.Origin);
    }

    [Fact]
    public void UpdateIoList_Override_IdPreservedAcrossRegeneration()
    {
        var vm = new SchemaViewModel();
        vm.ReglBrandfall = true;
        vm.UpdateIoList();

        var entry   = vm.IoList.First();
        var entryId = entry.Id;

        // Re-generate without any changes
        vm.UpdateIoList();

        // The same entry should keep its ID
        Assert.Contains(vm.IoList, e => e.Id == entryId);
    }

    [Fact]
    public void UpdateIoList_DeactivatedOverride_SuppressesEntry()
    {
        var vm = new SchemaViewModel();
        vm.ReglBrandfall = true;
        vm.UpdateIoList();

        var entry   = vm.IoList.First();
        var entryId = entry.Id;

        // Record a deactivation override
        var fakePoint = new IoPointViewModel
        {
            IoEntryReferenceId = entryId,
        };
        var editVm = new IoPointEditViewModel { DeviceName = "" };
        editVm.LoadFrom(fakePoint);

        // Manually set override as deactivated
        vm.RecordIoPointOverride(fakePoint, editVm);
        // Access and mutate the stored override to set IsDeactivated
        var stored = vm.IoPointOverrides[entryId];
        stored.IsDeactivated = true;

        // Re-generate – the entry should now be deactivated
        vm.UpdateIoList();

        var after = vm.IoList.FirstOrDefault(e => e.Id == entryId);
        Assert.NotNull(after);
        Assert.True(after.IsDeactivated);
    }

    // ── ControlConceptDefinition – SchemaDto persistence round-trip ──────────

    [Fact]
    public void ToSchemaDto_IncludesControlConcept()
    {
        var vm = new SchemaViewModel();
        var dto = vm.ToSchemaDto();

        // ControlConcept must always be non-null after ToSchemaDto (newly created schema).
        Assert.NotNull(dto.ControlConcept);
    }

    [Fact]
    public void ApplySchemaDto_RestoresControlConceptSetpoints()
    {
        var vm = new SchemaViewModel();

        var setpoints = new SetpointConfig
        {
            SollZulufttemperaturHeizen  = 23.0,
            SollZulufttemperaturKuehlen = 16.0,
            RaumtemperaturKomfort       = 23.5,
        };

        var schemaDto = vm.ToSchemaDto();
        schemaDto.ControlConcept = new ControlConceptDefinition
        {
            Setpoints = setpoints,
        };

        // Apply the dto with the custom setpoints
        vm.ApplySchemaDto(schemaDto);

        // After loading, DerivedControlConcept must have the persisted setpoints
        Assert.Equal(23.0,  vm.DerivedControlConcept.Setpoints.SollZulufttemperaturHeizen);
        Assert.Equal(16.0,  vm.DerivedControlConcept.Setpoints.SollZulufttemperaturKuehlen);
        Assert.Equal(23.5, vm.DerivedControlConcept.Setpoints.RaumtemperaturKomfort);
    }

    [Fact]
    public void ApplySchemaDto_NullControlConcept_UsesDefaultSetpoints()
    {
        var vm = new SchemaViewModel();

        var schemaDto = vm.ToSchemaDto();
        schemaDto.ControlConcept = null; // simulate old project

        vm.ApplySchemaDto(schemaDto);

        // Defaults must be intact (no crash, sensible defaults)
        var defaults = new SetpointConfig();
        Assert.Equal(defaults.SollZulufttemperaturHeizen,  vm.DerivedControlConcept.Setpoints.SollZulufttemperaturHeizen);
        Assert.Equal(defaults.SollZulufttemperaturKuehlen, vm.DerivedControlConcept.Setpoints.SollZulufttemperaturKuehlen);
        Assert.Equal(defaults.RaumtemperaturKomfort,       vm.DerivedControlConcept.Setpoints.RaumtemperaturKomfort);
    }

    [Fact]
    public void ApplySchemaDto_RestoresControlConceptStartlogik()
    {
        var vm = new SchemaViewModel();

        var schemaDto = vm.ToSchemaDto();
        schemaDto.ControlConcept = new ControlConceptDefinition
        {
            OperatingMode = new OperatingModeConfig
            {
                Startlogik = StartlogikTyp.ExterneFreigabe,
            },
        };

        vm.ApplySchemaDto(schemaDto);

        Assert.Equal(StartlogikTyp.ExterneFreigabe,
            vm.DerivedControlConcept.OperatingMode.Startlogik);
    }

    [Fact]
    public void ApplySchemaDto_RestoresControlConceptFroststrategie()
    {
        var vm = new SchemaViewModel();

        var schemaDto = vm.ToSchemaDto();
        schemaDto.ControlConcept = new ControlConceptDefinition
        {
            Safety = new SafetyConfig
            {
                Froststrategie = FrostrategieTyp.Vorheizregister,
            },
        };

        vm.ApplySchemaDto(schemaDto);

        Assert.Equal(FrostrategieTyp.Vorheizregister,
            vm.DerivedControlConcept.Safety.Froststrategie);
    }

    [Fact]
    public void ToSchemaDto_ApplySchemaDto_ControlConcept_Roundtrip()
    {
        // Full round-trip: set user values, save, load, verify restored.
        var vm = new SchemaViewModel();

        // Simulate persisted user values being set by restoring a custom concept
        vm.RestoreControlConceptUserValues(new ControlConceptDefinition
        {
            Setpoints     = new SetpointConfig { RaumtemperaturKomfort = 23.5 },
            OperatingMode = new OperatingModeConfig { Startlogik = StartlogikTyp.Kombiniert },
            Safety        = new SafetyConfig { Froststrategie = FrostrategieTyp.Umluft },
        });

        // Save → load
        var dto = vm.ToSchemaDto();
        var vm2 = new SchemaViewModel();
        vm2.ApplySchemaDto(dto);

        Assert.Equal(23.5,                     vm2.DerivedControlConcept.Setpoints.RaumtemperaturKomfort);
        Assert.Equal(StartlogikTyp.Kombiniert, vm2.DerivedControlConcept.OperatingMode.Startlogik);
        Assert.Equal(FrostrategieTyp.Umluft,   vm2.DerivedControlConcept.Safety.Froststrategie);
    }
}
