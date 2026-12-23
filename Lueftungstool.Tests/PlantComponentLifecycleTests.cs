using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the lifecycle of <see cref="PlantComponentEntry"/> instances:
/// <list type="bullet">
///   <item>Removing a manually added component.</item>
///   <item>Deactivating and suppressing an auto-derived component.</item>
///   <item>Registry stability across <see cref="PlantComponentRegistryBuilder.Rebuild"/> calls.</item>
/// </list>
/// </summary>
public class PlantComponentLifecycleTests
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

    // ── Manual component removal ──────────────────────────────────────────────

    [Fact]
    public void ManualEntry_Remove_IsNoLongerInRegistry()
    {
        var vm = MakeVm();
        var entry = new PlantComponentEntry
        {
            Name   = "Handschalter",
            Source = PlantComponentSource.Manual,
        };
        vm.PlantComponentRegistry.Add(entry);

        vm.PlantComponentRegistry.Remove(entry);

        Assert.DoesNotContain(vm.PlantComponentRegistry, e => e.Name == "Handschalter");
    }

    [Fact]
    public void ManualEntry_Remove_OtherEntriesUnaffected()
    {
        var vm = MakeVm();
        vm.PlantComponentRegistry.Clear(); // start without the auto-derived default entries
        var keep  = new PlantComponentEntry { Name = "Bleibt",   Source = PlantComponentSource.Manual };
        var remove = new PlantComponentEntry { Name = "Entfernt", Source = PlantComponentSource.Manual };
        vm.PlantComponentRegistry.Add(keep);
        vm.PlantComponentRegistry.Add(remove);

        vm.PlantComponentRegistry.Remove(remove);

        Assert.Single(vm.PlantComponentRegistry);
        Assert.Equal("Bleibt", vm.PlantComponentRegistry[0].Name);
    }

    // ── Auto-derived component deactivation ───────────────────────────────────

    [Fact]
    public void AutoDerivedEntry_Deactivate_IsActiveFalse()
    {
        var anlage = new AnlageViewModel();
        anlage.Schema.Devices.Add(new DeviceViewModel(1, Medium.Zuluft, "", 0, 0)
        {
            Typ = ApparatTyp.Ventilator
        });
        var vm = MakeVm(anlage);

        var fan = vm.PlantComponentRegistry.Single(e => e.Typ == PlantComponentType.Ventilator);
        fan.IsActive = false;

        Assert.False(fan.IsActive);
    }

    [Fact]
    public void AutoDerivedEntry_Suppress_IsSuppressedTrue()
    {
        var anlage = new AnlageViewModel();
        anlage.Schema.Devices.Add(new DeviceViewModel(1, Medium.Zuluft, "", 0, 0)
        {
            Typ = ApparatTyp.Filter
        });
        var vm = MakeVm(anlage);

        var filter = vm.PlantComponentRegistry.Single(e => e.Typ == PlantComponentType.Filter);
        filter.IsSuppressed = true;

        Assert.True(filter.IsSuppressed);
    }

    [Fact]
    public void AutoDerivedEntry_ActiveAndSuppressedAreIndependent()
    {
        // An entry may be IsActive=true yet IsSuppressed=true (present in registry but
        // hidden from document output), or IsActive=false (fully excluded from logic).
        var entry = new PlantComponentEntry
        {
            Name   = "Luftkühler",
            Source = PlantComponentSource.SchemaDerived,
        };

        entry.IsActive    = true;
        entry.IsSuppressed = true;

        Assert.True(entry.IsActive);
        Assert.True(entry.IsSuppressed);
    }

    // ── Re-generation stability ───────────────────────────────────────────────

    [Fact]
    public void Rebuild_ManualEntries_ArePreserved()
    {
        var anlage = new AnlageViewModel();
        anlage.Schema.Devices.Add(new DeviceViewModel(1, Medium.Zuluft, "", 0, 0)
        {
            Typ = ApparatTyp.Ventilator
        });
        var vm = MakeVm(anlage);
        vm.PlantComponentRegistry.Add(new PlantComponentEntry
        {
            Name   = "Sonderbauteil",
            Source = PlantComponentSource.Manual,
        });

        // Simulate a re-generation triggered by a schema change.
        PlantComponentRegistryBuilder.Rebuild(
            vm.PlantComponentRegistry,
            anlage.Schema.Devices,
            anlage.Schema.DerivedControlConcept);

        Assert.Contains(vm.PlantComponentRegistry, e => e.Name == "Sonderbauteil");
    }

    [Fact]
    public void Rebuild_AutoDerivedEntries_AreRefreshed()
    {
        // After rebuild the auto-derived entries match the current schema devices.
        var anlage = new AnlageViewModel();
        anlage.Schema.Devices.Add(new DeviceViewModel(1, Medium.Zuluft, "", 0, 0)
        {
            Typ = ApparatTyp.Ventilator
        });
        var vm = MakeVm(anlage);

        PlantComponentRegistryBuilder.Rebuild(
            vm.PlantComponentRegistry,
            anlage.Schema.Devices,
            anlage.Schema.DerivedControlConcept);

        Assert.Contains(vm.PlantComponentRegistry, e => e.Typ == PlantComponentType.Ventilator);
    }

    [Fact]
    public void Rebuild_RemovesAutoEntries_NoLongerInSchema()
    {
        // After a device is removed and the registry is rebuilt, the corresponding
        // auto-derived entry should no longer be present.
        var anlage = new AnlageViewModel();
        var device = new DeviceViewModel(1, Medium.Zuluft, "", 0, 0)
        {
            Typ = ApparatTyp.Filter
        };
        anlage.Schema.Devices.Add(device);
        var vm = MakeVm(anlage);

        Assert.Contains(vm.PlantComponentRegistry, e => e.Typ == PlantComponentType.Filter);

        // Remove the device and rebuild.
        anlage.Schema.Devices.Remove(device);
        PlantComponentRegistryBuilder.Rebuild(
            vm.PlantComponentRegistry,
            anlage.Schema.Devices,
            anlage.Schema.DerivedControlConcept);

        Assert.DoesNotContain(vm.PlantComponentRegistry, e => e.Typ == PlantComponentType.Filter);
    }

    [Fact]
    public void Rebuild_EmptySchema_RegistryContainsOnlyManualEntries()
    {
        var vm = MakeVm();
        vm.PlantComponentRegistry.Add(new PlantComponentEntry
        {
            Name   = "Manuell",
            Source = PlantComponentSource.Manual,
        });

        // Disable the rules that are on by default in a fresh concept
        // (Zuluftventilator, Revisionsschalter, Frostschutz), so that the
        // rebuild really derives no entries.
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { ZuluftventilatorEnabled = false },
            Safety    = new SafetyConfig   { RevisionsschalterEnabled = false, FrostschutzEnabled = false },
        };

        PlantComponentRegistryBuilder.Rebuild(
            vm.PlantComponentRegistry,
            Enumerable.Empty<DeviceViewModel>(),
            concept);

        Assert.Single(vm.PlantComponentRegistry);
        Assert.Equal("Manuell", vm.PlantComponentRegistry[0].Name);
    }
}
