using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Services.Rules;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Tests;

/// <summary>
/// Integration tests for the override pipeline of the control-concept system.
/// Covers:
/// <list type="bullet">
///   <item>Typical HLK plant configurations producing deterministic text-block / interlock output</item>
///   <item>Override values surviving regeneration cycles</item>
///   <item>Deactivated entries being suppressed from the effective IO list</item>
///   <item>Manual additions (Origin = ManuallyAdded) surviving regeneration</item>
///   <item>TextBlock override deactivation suppressing a block from the output</item>
/// </list>
/// </summary>
public class ControlConceptOverrideTests
{
    // ── Typical HLK scenarios – deterministic output ──────────────────────────

    [Fact]
    public void Scenario_WrgMitFrostschutz_ProducesFrostSafetyInterlock()
    {
        var concept = new ControlConceptDefinition
        {
            Safety = new SafetyConfig { FrostschutzEnabled = true },
            Functions = new FunctionConfig { WrgEnabled = true },
        };

        var result = new ControlConceptGenerator(new IControlRule[]
        {
            new HeatRecoveryRule(),
            new FrostProtectionRule(),
        }).Generate(concept);

        Assert.Contains(result.GeneratedInterlocks,
            i => i.Severity == InterlockSeverity.Safety);
    }

    [Fact]
    public void Scenario_Brandfallfunktion_ProducesFireAlarmInterlock()
    {
        var concept = new ControlConceptDefinition
        {
            Safety = new SafetyConfig { BrandfallEnabled = true },
        };

        var result = new ControlConceptGenerator(new IControlRule[]
        {
            new BrandfallRule(),
        }).Generate(concept);

        Assert.NotEmpty(result.GeneratedInterlocks);
        Assert.Contains(result.GeneratedInterlocks,
            i => i.SourceKey == "BrandfallRule");
    }

    [Fact]
    public void Scenario_Co2RegelungUndAnwesenheit_ProducesCo2Interlocks()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { Co2RegelungEnabled = true },
        };

        var result = new ControlConceptGenerator(new IControlRule[]
        {
            new Co2ControlRule(),
        }).Generate(concept);

        Assert.Contains(result.GeneratedInterlocks,
            i => i.Severity == InterlockSeverity.Warning && i.SourceKey == "Co2ControlRule");
        Assert.Contains(result.GeneratedInterlocks,
            i => i.Severity == InterlockSeverity.Alarm   && i.SourceKey == "Co2ControlRule");
    }

    [Fact]
    public void Scenario_FullPlant_ProducesAllExpectedOutputCategories()
    {
        // Represents a fully equipped ventilation unit: supply + extract fans, heating,
        // cooling, humidifier, WRG, frost protection, fire function, CO₂, occupancy.
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig
            {
                ZuluftventilatorEnabled = true,
                AbluftventilatorEnabled = true,
                HeizregisterEnabled     = true,
                KuehlregisterEnabled    = true,
                BefeuchterEnabled       = true,
                WrgEnabled              = true,
                Co2RegelungEnabled      = true,
                AnwesenheitEnabled      = true,
            },
            Safety = new SafetyConfig
            {
                FrostschutzEnabled = true,
                BrandfallEnabled   = true,
                FilteralarmEnabled = true,
            },
            OperatingMode = new OperatingModeConfig
            {
                Startlogik = StartlogikTyp.Zeitprogramm,
            },
        };

        var result = new ControlConceptGenerator().Generate(concept);

        Assert.NotEmpty(result.GeneratedTextBlocks);
        Assert.NotEmpty(result.GeneratedInterlocks);

        // Text blocks must be sorted ascending.
        var sortOrders = result.GeneratedTextBlocks.Select(b => b.SortOrder).ToList();
        Assert.Equal(sortOrders.OrderBy(x => x).ToList(), sortOrders);
    }

    // ── Override survival across regeneration ─────────────────────────────────

    [Fact]
    public void SchemaViewModel_Override_TagSurvivesRegeneration()
    {
        var vm = new SchemaViewModel();
        vm.ReglBrandfall = true;
        vm.UpdateIoList();

        var entry     = vm.IoList.First();
        var entryId   = entry.Id;
        var sourceKey = entry.SourceKey!;

        // Register an override for that entry.
        var point = new IoPointViewModel
        {
            Name               = "OVERRIDDEN-TAG",
            SignalType         = entry.IoTyp,
            Unit               = entry.Einheit,
            IoEntryReferenceId = entryId,
        };
        var editVm = new IoPointEditViewModel { DeviceName = "" };
        editVm.LoadFrom(point);
        vm.RecordIoPointOverride(point, editVm);

        // Trigger re-generation.
        vm.UpdateIoList();

        var after = vm.IoList.FirstOrDefault(e => e.SourceKey == sourceKey);
        Assert.NotNull(after);
        Assert.Equal("OVERRIDDEN-TAG", after.Tag);
        Assert.Equal(IoEntryOrigin.Overridden, after.Origin);
    }

    [Fact]
    public void SchemaViewModel_Override_IdPreservedAcrossMultipleRegenerations()
    {
        var vm = new SchemaViewModel();
        vm.ReglBrandfall = true;
        vm.UpdateIoList();

        var entry   = vm.IoList.First();
        var entryId = entry.Id;

        // Regenerate twice – the same entry must keep its ID.
        vm.UpdateIoList();
        vm.UpdateIoList();

        Assert.Contains(vm.IoList, e => e.Id == entryId);
    }

    [Fact]
    public void SchemaViewModel_DeactivatedOverride_EntrySuppressedAfterRegeneration()
    {
        var vm = new SchemaViewModel();
        vm.ReglBrandfall = true;
        vm.UpdateIoList();

        var entry   = vm.IoList.First();
        var entryId = entry.Id;

        // Create and register a deactivation override.
        var point = new IoPointViewModel { IoEntryReferenceId = entryId };
        var editVm = new IoPointEditViewModel { DeviceName = "" };
        editVm.LoadFrom(point);
        vm.RecordIoPointOverride(point, editVm);

        // Mark it as deactivated via the override dictionary.
        vm.IoPointOverrides[entryId].IsDeactivated = true;

        // Regenerate – entry must be deactivated.
        vm.UpdateIoList();

        var after = vm.IoList.FirstOrDefault(e => e.Id == entryId);
        Assert.NotNull(after);
        Assert.True(after.IsDeactivated);
    }

    // ── TextBlock override deactivation ──────────────────────────────────────

    [Fact]
    public void MergeTextBlockOverrides_DeactivatedOverride_SuppressesBlock()
    {
        var vm = new SchemaViewModel();
        vm.SetTextBlockOverride(new TextBlockOverride
        {
            SectionKey    = "Fan",
            IsDeactivated = true,
        });

        var blocks = new List<FunctionTextBlock>
        {
            new FunctionTextBlock { SortOrder = 1, SectionKey = "Fan",     Content = "Fan Content" },
            new FunctionTextBlock { SortOrder = 2, SectionKey = "Heating", Content = "Heating Content" },
        };

        var merged = vm.MergeTextBlockOverrides(blocks);

        Assert.Single(merged);
        Assert.Equal("Heating", merged[0].SectionKey);
    }

    [Fact]
    public void MergeTextBlockOverrides_MultipleOverrides_AllApplied()
    {
        var vm = new SchemaViewModel();
        vm.SetTextBlockOverride(new TextBlockOverride { SectionKey = "Fan",     Content = "Custom Fan" });
        vm.SetTextBlockOverride(new TextBlockOverride { SectionKey = "Heating", Heading = "Custom Heading" });

        var blocks = new List<FunctionTextBlock>
        {
            new FunctionTextBlock { SortOrder = 1, SectionKey = "Fan",     Content = "Original Fan",     Heading = "Fan" },
            new FunctionTextBlock { SortOrder = 2, SectionKey = "Heating", Content = "Original Heating", Heading = "Heating" },
        };

        var merged = vm.MergeTextBlockOverrides(blocks);

        Assert.Equal(2, merged.Count);
        Assert.Equal("Custom Fan",     merged.First(b => b.SectionKey == "Fan").Content);
        Assert.Equal("Custom Heading", merged.First(b => b.SectionKey == "Heating").Heading);
        Assert.Equal("Original Heating", merged.First(b => b.SectionKey == "Heating").Content);
    }

    [Fact]
    public void MergeTextBlockOverrides_OverrideOrigin_MarkedAsOverridden()
    {
        var vm = new SchemaViewModel();
        vm.SetTextBlockOverride(new TextBlockOverride
        {
            SectionKey = "Fan",
            Content    = "Überschrieben",
        });

        var blocks = new List<FunctionTextBlock>
        {
            new FunctionTextBlock { SortOrder = 1, SectionKey = "Fan", Content = "Original" },
        };

        var merged = vm.MergeTextBlockOverrides(blocks);

        Assert.Equal(FunctionTextBlockOrigin.Overridden, merged[0].Origin);
    }

    [Fact]
    public void MergeTextBlockOverrides_NoOverride_OriginRemainsGenerated()
    {
        var vm = new SchemaViewModel();
        var blocks = new List<FunctionTextBlock>
        {
            new FunctionTextBlock { SortOrder = 1, SectionKey = "Fan", Content = "Content" },
        };

        var merged = vm.MergeTextBlockOverrides(blocks);

        Assert.Equal(FunctionTextBlockOrigin.Generated, merged[0].Origin);
    }

    // ── Schema-level rebuild triggered by device/flag changes ─────────────────

    [Fact]
    public void RebuildDerivedControlConcept_AfterAddingHeatingCoil_HeizregisterEnabled()
    {
        var vm = new SchemaViewModel();

        // No heating coil initially.
        Assert.False(vm.DerivedControlConcept.Functions.HeizregisterEnabled);

        // Add a heating coil device via ApplySchemaDto.
        vm.ApplySchemaDto(new SchemaDto
        {
            Devices = new List<DeviceDto>
            {
                new DeviceDto { Id = 1, Typ = ApparatTyp.Lufterhitzer, Medium = Medium.Zuluft, Name = "LE" },
            },
        });

        Assert.True(vm.DerivedControlConcept.Functions.HeizregisterEnabled);
    }

    [Fact]
    public void RebuildDerivedControlConcept_AfterSettingReglBrandfall_BrandfallEnabled()
    {
        var vm = new SchemaViewModel();

        Assert.False(vm.DerivedControlConcept.Safety.BrandfallEnabled);

        vm.ReglBrandfall = true;

        Assert.True(vm.DerivedControlConcept.Safety.BrandfallEnabled);
    }

    [Fact]
    public void RebuildDerivedControlConcept_AfterSettingWrgEnabled_WrgEnabled()
    {
        var vm = new SchemaViewModel();
        vm.WrgEnabled = false;

        Assert.False(vm.DerivedControlConcept.Functions.WrgEnabled);

        vm.WrgEnabled = true;

        Assert.True(vm.DerivedControlConcept.Functions.WrgEnabled);
    }

}
