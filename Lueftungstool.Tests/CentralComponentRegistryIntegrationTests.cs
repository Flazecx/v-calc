using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.ObjectModel;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests that verify the three document modules
/// (FunctionalDescription, MaintenanceDocument, Inbetriebnahme)
/// read from the central <see cref="PlantComponentEntry"/> registry
/// rather than maintaining their own parallel data sources.
/// </summary>
public class CentralComponentRegistryIntegrationTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static ObservableCollection<PlantComponentEntry> MakeRegistry(
        params PlantComponentEntry[] entries)
        => new(entries);

    private static PlantComponentEntry Entry(
        string name,
        PlantComponentType typ,
        bool forFb   = false,
        bool forWart = false,
        bool forIbn  = false)
        => new()
        {
            Name                          = name,
            Bezeichnung                   = name,
            Typ                           = typ,
            RelevantForFunktionsbeschrieb = forFb,
            RelevantForWartungsdokument   = forWart,
            RelevantForInbetriebnahme     = forIbn,
        };

    // ── FunctionalDescriptionViewModel ────────────────────────────────────────

    [Fact]
    public void FunctionalDescriptionVm_PlantComponentRegistry_IsNullByDefault()
    {
        var vm = new FunctionalDescriptionViewModel();
        Assert.Null(vm.PlantComponentRegistry);
    }

    [Fact]
    public void FunctionalDescriptionVm_SyncOptionsFromRegistry_SetsZuluftventilatorFlag()
    {
        var vm = new FunctionalDescriptionViewModel();
        var registry = MakeRegistry(
            Entry("Zuluftventilator", PlantComponentType.Ventilator, forFb: true));

        vm.PlantComponentRegistry = registry;

        Assert.True(vm.Options.ZuluftventilatorEnabled);
    }

    [Fact]
    public void FunctionalDescriptionVm_SyncOptionsFromRegistry_SetsAbluftventilatorFlag()
    {
        var vm = new FunctionalDescriptionViewModel();
        var registry = MakeRegistry(
            Entry("Abluftventilator", PlantComponentType.Ventilator, forFb: true));

        vm.PlantComponentRegistry = registry;

        Assert.True(vm.Options.AbluftventilatorEnabled);
    }

    [Fact]
    public void FunctionalDescriptionVm_SyncOptionsFromRegistry_SetsFilterZuluftFlag()
    {
        var vm = new FunctionalDescriptionViewModel();
        var registry = MakeRegistry(
            Entry("Zuluftfilter", PlantComponentType.Filter, forFb: true));

        vm.PlantComponentRegistry = registry;

        Assert.True(vm.Options.FilterZuluftEnabled);
    }

    [Fact]
    public void FunctionalDescriptionVm_SyncOptionsFromRegistry_SetsFilterAbluftFlag()
    {
        var vm = new FunctionalDescriptionViewModel();
        var registry = MakeRegistry(
            Entry("Abluftfilter", PlantComponentType.Filter, forFb: true));

        vm.PlantComponentRegistry = registry;

        Assert.True(vm.Options.FilterAbluftEnabled);
    }

    [Fact]
    public void FunctionalDescriptionVm_SyncOptionsFromRegistry_SetsWrgFlag()
    {
        var vm = new FunctionalDescriptionViewModel();
        var registry = MakeRegistry(
            Entry("Wärmerückgewinnung", PlantComponentType.Waermerueckgewinnung, forFb: true));

        vm.PlantComponentRegistry = registry;

        Assert.True(vm.Options.WaermerueckgewinnungEnabled);
    }

    [Fact]
    public void FunctionalDescriptionVm_SyncOptionsFromRegistry_SetsLufterhitzerFlag()
    {
        var vm = new FunctionalDescriptionViewModel();
        var registry = MakeRegistry(
            Entry("Lufterhitzer", PlantComponentType.Lufterhitzer, forFb: true));

        vm.PlantComponentRegistry = registry;

        Assert.True(vm.Options.LufterhitzerEnabled);
    }

    [Fact]
    public void FunctionalDescriptionVm_SyncOptionsFromRegistry_SetsBefeuchterFlag()
    {
        var vm = new FunctionalDescriptionViewModel();
        var registry = MakeRegistry(
            Entry("Befeuchter", PlantComponentType.Befeuchter, forFb: true));

        vm.PlantComponentRegistry = registry;

        Assert.True(vm.Options.BefeuchterEnabled);
    }

    [Fact]
    public void FunctionalDescriptionVm_SyncOptionsFromRegistry_SetsBrandfallfunktionFlag()
    {
        var vm = new FunctionalDescriptionViewModel();
        var registry = MakeRegistry(
            Entry("Brandschutzklappe", PlantComponentType.Brandschutzklappe, forFb: true));

        vm.PlantComponentRegistry = registry;

        Assert.True(vm.Options.BrandfallfunktionEnabled);
    }

    [Fact]
    public void FunctionalDescriptionVm_SyncOptionsFromRegistry_SetsFrostschutzFlag()
    {
        var vm = new FunctionalDescriptionViewModel();
        var registry = MakeRegistry(
            Entry("Frostschutzthermostat", PlantComponentType.Frostschutzthermostat, forFb: true));

        vm.PlantComponentRegistry = registry;

        Assert.True(vm.Options.FrostschutzEnabled);
    }

    [Fact]
    public void FunctionalDescriptionVm_SyncOptionsFromRegistry_DoesNotSetFlagsForNonFbEntries()
    {
        var vm = new FunctionalDescriptionViewModel();
        // Entry is NOT flagged for Funktionsbeschrieb.
        var registry = MakeRegistry(
            Entry("Zuluftventilator", PlantComponentType.Ventilator, forFb: false));

        vm.PlantComponentRegistry = registry;

        Assert.False(vm.Options.ZuluftventilatorEnabled);
    }

    [Fact]
    public void FunctionalDescriptionVm_SyncOptionsFromRegistry_ResetsExistingFlagsNotInRegistry()
    {
        var vm = new FunctionalDescriptionViewModel();
        // Pre-set a flag manually.
        vm.Options.LufterhitzerEnabled = true;

        // Registry contains only a fan – Lufterhitzer is absent.
        var registry = MakeRegistry(
            Entry("Zuluftventilator", PlantComponentType.Ventilator, forFb: true));

        vm.PlantComponentRegistry = registry;

        Assert.False(vm.Options.LufterhitzerEnabled);
        Assert.True(vm.Options.ZuluftventilatorEnabled);
    }

    // ── MaintenanceDocumentViewModel ──────────────────────────────────────────

    [Fact]
    public void MaintenanceVm_WithRegistry_SyncsAvailableDevicesFromRegistry()
    {
        var vm = new MaintenanceDocumentViewModel();
        var registry = MakeRegistry(
            Entry("Zuluftventilator", PlantComponentType.Ventilator, forWart: true),
            Entry("Zuluftfilter",     PlantComponentType.Filter,      forWart: true));

        vm.PlantComponentRegistry = registry;

        Assert.Equal(2, vm.AvailableDevices.Count);
        Assert.Contains(vm.AvailableDevices, d => d.Name == "Zuluftventilator");
        Assert.Contains(vm.AvailableDevices, d => d.Name == "Zuluftfilter");
    }

    [Fact]
    public void MaintenanceVm_WithRegistry_OnlyIncludesWartungsrelevantEntries()
    {
        var vm = new MaintenanceDocumentViewModel();
        var registry = MakeRegistry(
            Entry("Zuluftventilator", PlantComponentType.Ventilator, forWart: true),
            Entry("Aussenluftgitter", PlantComponentType.Aussenluftgitter, forFb: true, forWart: false));

        vm.PlantComponentRegistry = registry;

        Assert.Single(vm.AvailableDevices);
        Assert.Equal("Zuluftventilator", vm.AvailableDevices[0].Name);
    }

    [Fact]
    public void MaintenanceVm_WithRegistry_DevicesArePreSelected()
    {
        var vm = new MaintenanceDocumentViewModel();
        var registry = MakeRegistry(
            Entry("Lufterhitzer", PlantComponentType.Lufterhitzer, forWart: true));

        vm.PlantComponentRegistry = registry;

        Assert.True(vm.AvailableDevices[0].IsSelected);
    }

    [Fact]
    public void MaintenanceVm_WithEmptyRegistry_KeepsStandardDevices()
    {
        var vm = new MaintenanceDocumentViewModel();
        int standardCount = vm.AvailableDevices.Count;
        Assert.True(standardCount > 0, "Standard devices should be present after construction.");

        // Setting an empty registry should not wipe the standard devices.
        vm.PlantComponentRegistry = new ObservableCollection<PlantComponentEntry>();

        Assert.Equal(standardCount, vm.AvailableDevices.Count);
    }

    [Fact]
    public void MaintenanceVm_WithRegistry_BrandschutzFlagMappedCorrectly()
    {
        var vm = new MaintenanceDocumentViewModel();
        var registry = MakeRegistry(
            Entry("Brandschutzklappe", PlantComponentType.Brandschutzklappe, forWart: true));

        vm.PlantComponentRegistry = registry;

        var device = Assert.Single(vm.AvailableDevices);
        Assert.True(device.BrandschutzRelevant);
    }

    [Fact]
    public void MaintenanceVm_WithRegistry_CanGenerateWhenDeviceSelected()
    {
        var vm = new MaintenanceDocumentViewModel
        {
            ProjectInfo = new AnlagenInfoViewModel { ProjektName = "Testprojekt" }
        };
        var registry = MakeRegistry(
            Entry("Zuluftventilator", PlantComponentType.Ventilator, forWart: true));

        vm.PlantComponentRegistry = registry;

        // The synced device should be pre-selected → CanGenerate should be true.
        Assert.True(vm.CanGenerate);
    }

    [Fact]
    public void MaintenanceVm_WithRegistry_ReplacesStandardDevices()
    {
        var vm = new MaintenanceDocumentViewModel();
        int standardCount = vm.AvailableDevices.Count;

        var registry = MakeRegistry(
            Entry("Zuluftventilator", PlantComponentType.Ventilator, forWart: true));

        vm.PlantComponentRegistry = registry;

        // Registry has fewer entries → standard list was replaced.
        Assert.True(vm.AvailableDevices.Count < standardCount);
        Assert.Single(vm.AvailableDevices);
    }

    // ── InbetriebnahmeViewModel ───────────────────────────────────────────────

    [Fact]
    public void InbetriebnahmeVm_CanSuggestFromRegistry_FalseWhenRegistryIsNull()
    {
        var vm = new InbetriebnahmeViewModel();
        Assert.False(vm.CanSuggestFromRegistry);
    }

    [Fact]
    public void InbetriebnahmeVm_CanSuggestFromRegistry_FalseWhenNoIbnRelevantEntries()
    {
        var vm = new InbetriebnahmeViewModel();
        var registry = MakeRegistry(
            Entry("Aussenluftgitter", PlantComponentType.Aussenluftgitter, forFb: true));

        vm.PlantComponentRegistry = registry;

        Assert.False(vm.CanSuggestFromRegistry);
    }

    [Fact]
    public void InbetriebnahmeVm_CanSuggestFromRegistry_TrueWhenRegistryHasIbnEntries()
    {
        var vm = new InbetriebnahmeViewModel();
        var registry = MakeRegistry(
            Entry("Zuluftventilator", PlantComponentType.Ventilator, forIbn: true));

        vm.PlantComponentRegistry = registry;

        Assert.True(vm.CanSuggestFromRegistry);
    }

    [Fact]
    public void InbetriebnahmeVm_SuggestFromRegistryCommand_PopulatesMesspunkte()
    {
        var vm = new InbetriebnahmeViewModel();
        var registry = MakeRegistry(
            Entry("Zuluftventilator", PlantComponentType.Ventilator, forIbn: true),
            Entry("Lufterhitzer",     PlantComponentType.Lufterhitzer, forIbn: true));

        vm.PlantComponentRegistry = registry;
        vm.SuggestMesspunkteFromRegistryCommand.Execute(null);

        Assert.Equal(2, vm.Messpunkte.Count);
        Assert.Contains(vm.Messpunkte, mp => mp.Bezeichnung == "Zuluftventilator");
        Assert.Contains(vm.Messpunkte, mp => mp.Bezeichnung == "Lufterhitzer");
    }

    [Fact]
    public void InbetriebnahmeVm_SuggestFromRegistryCommand_OnlyIncludesIbnEntries()
    {
        var vm = new InbetriebnahmeViewModel();
        var registry = MakeRegistry(
            Entry("Zuluftventilator", PlantComponentType.Ventilator, forIbn: true),
            Entry("Aussenluftgitter", PlantComponentType.Aussenluftgitter, forFb: true, forIbn: false));

        vm.PlantComponentRegistry = registry;
        vm.SuggestMesspunkteFromRegistryCommand.Execute(null);

        Assert.Single(vm.Messpunkte);
        Assert.Equal("Zuluftventilator", vm.Messpunkte[0].Bezeichnung);
    }

    [Fact]
    public void InbetriebnahmeVm_SuggestFromRegistryCommand_ReplacesExistingMesspunkte()
    {
        var vm = new InbetriebnahmeViewModel();
        // Add a manual entry first.
        vm.AddMesspunktCommand.Execute(null);
        vm.Messpunkte[0].Bezeichnung = "Manueller Punkt";

        var registry = MakeRegistry(
            Entry("Zuluftventilator", PlantComponentType.Ventilator, forIbn: true));

        vm.PlantComponentRegistry = registry;
        vm.SuggestMesspunkteFromRegistryCommand.Execute(null);

        Assert.Single(vm.Messpunkte);
        Assert.Equal("Zuluftventilator", vm.Messpunkte[0].Bezeichnung);
    }

    [Fact]
    public void InbetriebnahmeVm_SuggestFromRegistryCommand_NumbersStartAtOne()
    {
        var vm = new InbetriebnahmeViewModel();
        var registry = MakeRegistry(
            Entry("Zuluftventilator", PlantComponentType.Ventilator, forIbn: true),
            Entry("Lufterhitzer",     PlantComponentType.Lufterhitzer, forIbn: true));

        vm.PlantComponentRegistry = registry;
        vm.SuggestMesspunkteFromRegistryCommand.Execute(null);

        Assert.Equal(1, vm.Messpunkte[0].Nr);
        Assert.Equal(2, vm.Messpunkte[1].Nr);
    }

    [Fact]
    public void InbetriebnahmeVm_SuggestFromRegistryCommand_AssignsVentilatorEinheit()
    {
        var vm = new InbetriebnahmeViewModel();
        var registry = MakeRegistry(
            Entry("Zuluftventilator", PlantComponentType.Ventilator, forIbn: true));

        vm.PlantComponentRegistry = registry;
        vm.SuggestMesspunkteFromRegistryCommand.Execute(null);

        Assert.Equal("m³/h", vm.Messpunkte[0].Einheit);
    }

    [Fact]
    public void InbetriebnahmeVm_SuggestFromRegistryCommand_AssignsLufterhitzerEinheit()
    {
        var vm = new InbetriebnahmeViewModel();
        var registry = MakeRegistry(
            Entry("Lufterhitzer", PlantComponentType.Lufterhitzer, forIbn: true));

        vm.PlantComponentRegistry = registry;
        vm.SuggestMesspunkteFromRegistryCommand.Execute(null);

        Assert.Equal("°C", vm.Messpunkte[0].Einheit);
    }

    [Fact]
    public void InbetriebnahmeVm_SuggestFromRegistryCommand_CannotExecuteWhenNoRegistry()
    {
        var vm = new InbetriebnahmeViewModel();
        Assert.False(vm.SuggestMesspunkteFromRegistryCommand.CanExecute(null));
    }

    [Fact]
    public void InbetriebnahmeVm_SuggestFromRegistryCommand_CanExecuteAfterRegistrySet()
    {
        var vm = new InbetriebnahmeViewModel();
        var registry = MakeRegistry(
            Entry("Zuluftventilator", PlantComponentType.Ventilator, forIbn: true));

        vm.PlantComponentRegistry = registry;

        Assert.True(vm.SuggestMesspunkteFromRegistryCommand.CanExecute(null));
    }

    [Fact]
    public void InbetriebnahmeVm_CanSuggestFromRegistry_UpdatesWhenRegistryEntryAdded()
    {
        var vm = new InbetriebnahmeViewModel();
        var registry = MakeRegistry(); // empty initially
        vm.PlantComponentRegistry = registry;
        Assert.False(vm.CanSuggestFromRegistry);

        // Add an entry afterwards – CanSuggestFromRegistry should now be true.
        registry.Add(Entry("Zuluftventilator", PlantComponentType.Ventilator, forIbn: true));

        Assert.True(vm.CanSuggestFromRegistry);
    }

    [Fact]
    public void MaintenanceVm_AvailableDevices_UpdatesWhenRegistryEntryAdded()
    {
        var vm = new MaintenanceDocumentViewModel();
        var registry = MakeRegistry(
            Entry("Zuluftventilator", PlantComponentType.Ventilator, forWart: true));
        vm.PlantComponentRegistry = registry;
        Assert.Single(vm.AvailableDevices);

        // Add a second entry – AvailableDevices should re-sync.
        registry.Add(Entry("Lufterhitzer", PlantComponentType.Lufterhitzer, forWart: true));

        Assert.Equal(2, vm.AvailableDevices.Count);
    }

    [Fact]
    public void FunctionalDescriptionVm_OptionsFlags_UpdateWhenRegistryEntryAdded()
    {
        var vm = new FunctionalDescriptionViewModel();
        var registry = MakeRegistry(); // empty initially
        vm.PlantComponentRegistry = registry;
        Assert.False(vm.Options.ZuluftventilatorEnabled);

        // Add an entry afterwards – Options flag should update.
        registry.Add(Entry("Zuluftventilator", PlantComponentType.Ventilator, forFb: true));

        Assert.True(vm.Options.ZuluftventilatorEnabled);
    }
}
