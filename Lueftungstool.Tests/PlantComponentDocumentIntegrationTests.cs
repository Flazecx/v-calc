using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.ObjectModel;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the layout-near ViewModel and component-state logic introduced by the
/// PlantComponentRegistry feature:
/// <list type="bullet">
///   <item><see cref="PlantComponentsViewModel"/> – add/remove/state/labels</item>
///   <item>Document-relevance flag mapping (component → Funktionsbeschrieb / Wartung / Inbetriebnahme)</item>
///   <item>End-to-end: shared registry changes propagate to all document modules</item>
/// </list>
/// </summary>
public class PlantComponentDocumentIntegrationTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static ObservableCollection<PlantComponentEntry> EmptyRegistry() => new();

    private static PlantComponentEntry SchemaDerivedEntry(
        string name,
        PlantComponentType typ = PlantComponentType.Ventilator)
        => new()
        {
            Name            = name,
            Typ             = typ,
            Source          = PlantComponentSource.SchemaDerived,
            IsAutoSuggested = true,
        };

    private static PlantComponentEntry ManualEntry(
        string name,
        PlantComponentType typ = PlantComponentType.Sonstiges)
        => new()
        {
            Name            = name,
            Typ             = typ,
            Source          = PlantComponentSource.Manual,
            IsAutoSuggested = false,
        };

    // ── PlantComponentsViewModel – construction ───────────────────────────────

    [Fact]
    public void PlantComponentsVm_Construction_ComponentsRefersToPassedRegistry()
    {
        var registry = EmptyRegistry();
        var vm = new PlantComponentsViewModel(registry);
        Assert.Same(registry, vm.Components);
    }

    [Fact]
    public void PlantComponentsVm_NewInstance_SelectedComponentIsNull()
    {
        var vm = new PlantComponentsViewModel(EmptyRegistry());
        Assert.Null(vm.SelectedComponent);
    }

    [Fact]
    public void PlantComponentsVm_NewInstance_NewComponentNameIsEmpty()
    {
        var vm = new PlantComponentsViewModel(EmptyRegistry());
        Assert.Equal(string.Empty, vm.NewComponentName);
    }

    // ── PlantComponentsViewModel – AddComponent ───────────────────────────────

    [Fact]
    public void AddComponent_AddsEntryToRegistry()
    {
        var registry = EmptyRegistry();
        var vm = new PlantComponentsViewModel(registry) { NewComponentName = "Sonderbauteil" };
        vm.AddComponentCommand.Execute(null);
        Assert.Single(registry);
    }

    [Fact]
    public void AddComponent_EntryNameMatchesInput()
    {
        var registry = EmptyRegistry();
        var vm = new PlantComponentsViewModel(registry) { NewComponentName = "Abluftventilator" };
        vm.AddComponentCommand.Execute(null);
        Assert.Equal("Abluftventilator", registry[0].Name);
    }

    [Fact]
    public void AddComponent_EntrySourceIsManual()
    {
        var registry = EmptyRegistry();
        var vm = new PlantComponentsViewModel(registry) { NewComponentName = "Handschalter" };
        vm.AddComponentCommand.Execute(null);
        Assert.Equal(PlantComponentSource.Manual, registry[0].Source);
    }

    [Fact]
    public void AddComponent_EntryIsNotAutoSuggested()
    {
        var registry = EmptyRegistry();
        var vm = new PlantComponentsViewModel(registry) { NewComponentName = "Handschalter" };
        vm.AddComponentCommand.Execute(null);
        Assert.False(registry[0].IsAutoSuggested);
    }

    [Fact]
    public void AddComponent_EntryRelevantForFunktionsbeschriebAndWartung()
    {
        // Default document flags for a manually added entry.
        var registry = EmptyRegistry();
        var vm = new PlantComponentsViewModel(registry) { NewComponentName = "Sondergerät" };
        vm.AddComponentCommand.Execute(null);
        Assert.True(registry[0].RelevantForFunktionsbeschrieb);
        Assert.True(registry[0].RelevantForWartungsdokument);
    }

    [Fact]
    public void AddComponent_ClearsNewComponentName()
    {
        var registry = EmptyRegistry();
        var vm = new PlantComponentsViewModel(registry) { NewComponentName = "Test" };
        vm.AddComponentCommand.Execute(null);
        Assert.Equal(string.Empty, vm.NewComponentName);
    }

    [Fact]
    public void AddComponent_SelectsNewEntry()
    {
        var registry = EmptyRegistry();
        var vm = new PlantComponentsViewModel(registry) { NewComponentName = "Neues Gerät" };
        vm.AddComponentCommand.Execute(null);
        Assert.Same(registry[0], vm.SelectedComponent);
    }

    [Fact]
    public void AddComponent_TrimsWhitespaceFromName()
    {
        var registry = EmptyRegistry();
        var vm = new PlantComponentsViewModel(registry) { NewComponentName = "  Gerät  " };
        vm.AddComponentCommand.Execute(null);
        Assert.Equal("Gerät", registry[0].Name);
    }

    // ── PlantComponentsViewModel – CanAddComponent ────────────────────────────

    [Fact]
    public void CanAddComponent_TrueWhenNameIsNonEmpty()
    {
        var vm = new PlantComponentsViewModel(EmptyRegistry()) { NewComponentName = "Test" };
        Assert.True(vm.CanAddComponent);
    }

    [Fact]
    public void CanAddComponent_FalseWhenNameIsEmpty()
    {
        var vm = new PlantComponentsViewModel(EmptyRegistry()) { NewComponentName = "" };
        Assert.False(vm.CanAddComponent);
    }

    [Fact]
    public void CanAddComponent_FalseWhenNameIsWhitespaceOnly()
    {
        var vm = new PlantComponentsViewModel(EmptyRegistry()) { NewComponentName = "   " };
        Assert.False(vm.CanAddComponent);
    }

    // ── PlantComponentsViewModel – RemoveSelected ─────────────────────────────

    [Fact]
    public void RemoveSelected_ManualEntry_RemovesFromRegistry()
    {
        var registry = EmptyRegistry();
        var entry = ManualEntry("Handschalter");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        vm.RemoveSelectedCommand.Execute(null);
        Assert.Empty(registry);
    }

    [Fact]
    public void RemoveSelected_ManualEntry_ClearsSelectedComponent()
    {
        var registry = EmptyRegistry();
        var entry = ManualEntry("Handschalter");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        vm.RemoveSelectedCommand.Execute(null);
        Assert.Null(vm.SelectedComponent);
    }

    [Fact]
    public void CanRemoveSelected_TrueOnlyWhenManualEntrySelected()
    {
        var registry = EmptyRegistry();
        var entry = ManualEntry("Handschalter");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        Assert.True(vm.CanRemoveSelected);
    }

    [Fact]
    public void CanRemoveSelected_FalseWhenSchemaDerivedEntrySelected()
    {
        var registry = EmptyRegistry();
        var entry = SchemaDerivedEntry("Zuluftventilator");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        Assert.False(vm.CanRemoveSelected);
    }

    [Fact]
    public void CanRemoveSelected_FalseWhenNoEntrySelected()
    {
        var vm = new PlantComponentsViewModel(EmptyRegistry());
        Assert.False(vm.CanRemoveSelected);
    }

    [Fact]
    public void CanRemoveSelected_FalseWhenControlConceptDerivedEntrySelected()
    {
        var registry = EmptyRegistry();
        var entry = new PlantComponentEntry
        {
            Name   = "Aussenluftgitter",
            Source = PlantComponentSource.ControlConceptDerived,
        };
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        Assert.False(vm.CanRemoveSelected);
    }

    // ── PlantComponentsViewModel – SourceLabel ────────────────────────────────

    [Fact]
    public void SourceLabel_SchemaDerived_ReturnsSchema()
    {
        Assert.Equal("Schema", PlantComponentsViewModel.SourceLabel(PlantComponentSource.SchemaDerived));
    }

    [Fact]
    public void SourceLabel_ControlConceptDerived_ReturnsRegelkonzept()
    {
        Assert.Equal("Regelkonzept",
            PlantComponentsViewModel.SourceLabel(PlantComponentSource.ControlConceptDerived));
    }

    [Fact]
    public void SourceLabel_Manual_ReturnsManuell()
    {
        Assert.Equal("Manuell", PlantComponentsViewModel.SourceLabel(PlantComponentSource.Manual));
    }

    // ── PlantComponentsViewModel – TypLabel ───────────────────────────────────

    [Fact]
    public void TypLabel_Ventilator_ReturnsGermanLabel()
    {
        Assert.Equal("Ventilator", PlantComponentsViewModel.TypLabel(PlantComponentType.Ventilator));
    }

    [Fact]
    public void TypLabel_Filter_ReturnsGermanLabel()
    {
        Assert.Equal("Filter", PlantComponentsViewModel.TypLabel(PlantComponentType.Filter));
    }

    [Fact]
    public void TypLabel_Waermerueckgewinnung_ReturnsGermanLabel()
    {
        Assert.Equal("WRG",
            PlantComponentsViewModel.TypLabel(PlantComponentType.Waermerueckgewinnung));
    }

    [Fact]
    public void TypLabel_Brandschutzklappe_ReturnsGermanLabel()
    {
        Assert.Equal("Brandschutzklappe",
            PlantComponentsViewModel.TypLabel(PlantComponentType.Brandschutzklappe));
    }

    [Fact]
    public void TypLabel_Volumenstromregler_ReturnsGermanLabel()
    {
        Assert.Equal("Volumenstromregler",
            PlantComponentsViewModel.TypLabel(PlantComponentType.Volumenstromregler));
    }

    [Fact]
    public void TypLabel_Aussenluftgitter_ReturnsGermanLabel()
    {
        Assert.Equal("Aussenluftgitter",
            PlantComponentsViewModel.TypLabel(PlantComponentType.Aussenluftgitter));
    }

    [Fact]
    public void TypLabel_Regenhut_ReturnsGermanLabel()
    {
        Assert.Equal("Regenhut", PlantComponentsViewModel.TypLabel(PlantComponentType.Regenhut));
    }

    [Fact]
    public void TypLabel_Revisionsschalter_ReturnsGermanLabel()
    {
        Assert.Equal("Revisionsschalter",
            PlantComponentsViewModel.TypLabel(PlantComponentType.Revisionsschalter));
    }

    [Fact]
    public void TypLabel_Sonstiges_ReturnsGermanLabel()
    {
        Assert.Equal("Sonstiges", PlantComponentsViewModel.TypLabel(PlantComponentType.Sonstiges));
    }

    // ── Component-status / Dokumentflags ─────────────────────────────────────

    [Fact]
    public void ComponentDocumentFlags_RelevantForFunktionsbeschrieb_ExcludesNonRelevant()
    {
        var registry = new ObservableCollection<PlantComponentEntry>
        {
            new() { Name = "A", Typ = PlantComponentType.Ventilator,   RelevantForFunktionsbeschrieb = true  },
            new() { Name = "B", Typ = PlantComponentType.Schalldaempfer, RelevantForFunktionsbeschrieb = false },
        };
        var fbEntries = registry.Where(e => e.RelevantForFunktionsbeschrieb).ToList();
        Assert.Single(fbEntries);
        Assert.Equal("A", fbEntries[0].Name);
    }

    [Fact]
    public void ComponentDocumentFlags_RelevantForWartungsdokument_ExcludesNonRelevant()
    {
        var registry = new ObservableCollection<PlantComponentEntry>
        {
            new() { Name = "Ventilator",     Typ = PlantComponentType.Ventilator,     RelevantForWartungsdokument = true  },
            new() { Name = "Aussenluftgitter", Typ = PlantComponentType.Aussenluftgitter, RelevantForWartungsdokument = false },
        };
        var wartEntries = registry.Where(e => e.RelevantForWartungsdokument).ToList();
        Assert.Single(wartEntries);
        Assert.Equal("Ventilator", wartEntries[0].Name);
    }

    [Fact]
    public void ComponentDocumentFlags_RelevantForInbetriebnahme_ExcludesNonRelevant()
    {
        var registry = new ObservableCollection<PlantComponentEntry>
        {
            new() { Name = "Ventilator",     Typ = PlantComponentType.Ventilator,     RelevantForInbetriebnahme = true  },
            new() { Name = "Aussenluftgitter", Typ = PlantComponentType.Aussenluftgitter, RelevantForInbetriebnahme = false },
        };
        var ibnEntries = registry.Where(e => e.RelevantForInbetriebnahme).ToList();
        Assert.Single(ibnEntries);
        Assert.Equal("Ventilator", ibnEntries[0].Name);
    }

    // ── End-to-end: shared registry changes visible in document modules ────────

    [Fact]
    public void SharedRegistry_AddManualEntry_VisibleInMaintenanceVm()
    {
        var registry = EmptyRegistry();
        var maintenanceVm = new MaintenanceDocumentViewModel { PlantComponentRegistry = registry };

        // Add a maintenance-relevant entry through the registry directly.
        registry.Add(new PlantComponentEntry
        {
            Name                        = "Sondergerät",
            Typ                         = PlantComponentType.Sonstiges,
            Source                      = PlantComponentSource.Manual,
            RelevantForWartungsdokument = true,
        });

        Assert.Contains(maintenanceVm.AvailableDevices, d => d.Name == "Sondergerät");
    }

    [Fact]
    public void SharedRegistry_AddManualEntry_VisibleInInbetriebnahmeVm_WhenIbnRelevant()
    {
        var registry = EmptyRegistry();
        var ibnVm = new InbetriebnahmeViewModel { PlantComponentRegistry = registry };

        registry.Add(new PlantComponentEntry
        {
            Name                      = "Temperaturregler",
            Typ                       = PlantComponentType.Temperaturfuehler,
            Source                    = PlantComponentSource.Manual,
            RelevantForInbetriebnahme = true,
        });

        Assert.True(ibnVm.CanSuggestFromRegistry);
    }

    [Fact]
    public void SharedRegistry_AddManualEntry_VisibleInFunctionalDescriptionVm_WhenFbRelevant()
    {
        var registry = EmptyRegistry();
        var fbVm = new FunctionalDescriptionViewModel { PlantComponentRegistry = registry };

        // No Lufterhitzer yet → flag is false.
        Assert.False(fbVm.Options.LufterhitzerEnabled);

        registry.Add(new PlantComponentEntry
        {
            Name                          = "Lufterhitzer",
            Typ                           = PlantComponentType.Lufterhitzer,
            Source                        = PlantComponentSource.Manual,
            RelevantForFunktionsbeschrieb = true,
        });

        Assert.True(fbVm.Options.LufterhitzerEnabled);
    }

    [Fact]
    public void PlantComponentsVm_AddEntry_PropagatesImmediatelyToMaintenanceVm()
    {
        var registry    = EmptyRegistry();
        var componentsVm = new PlantComponentsViewModel(registry);
        var mainVm      = new MaintenanceDocumentViewModel { PlantComponentRegistry = registry };

        // Use the ViewModel command to add a manually tagged entry.
        componentsVm.NewComponentName = "Neugerät";
        componentsVm.AddComponentCommand.Execute(null);

        // Default document flags set by AddComponent include Wartung = true.
        Assert.Contains(mainVm.AvailableDevices, d => d.Name == "Neugerät");
    }

    [Fact]
    public void PlantComponentsVm_RemoveManualEntry_PropagatesImmediatelyToMaintenanceVm()
    {
        var registry = EmptyRegistry();
        var entry = new PlantComponentEntry
        {
            Name                        = "Entfernbar",
            Typ                         = PlantComponentType.Sonstiges,
            Source                      = PlantComponentSource.Manual,
            RelevantForWartungsdokument = true,
        };
        registry.Add(entry);

        var componentsVm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        var mainVm       = new MaintenanceDocumentViewModel { PlantComponentRegistry = registry };
        Assert.Contains(mainVm.AvailableDevices, d => d.Name == "Entfernbar");

        // Remove via command.
        componentsVm.RemoveSelectedCommand.Execute(null);

        Assert.DoesNotContain(mainVm.AvailableDevices, d => d.Name == "Entfernbar");
    }

    // ── apparatezentrierte Anzeige (component-centric display) ────────────────

    [Fact]
    public void ComponentDisplay_SchemaDerivedEntryHasSchemaDeviceId()
    {
        var deviceId = Guid.NewGuid();
        var entry = new PlantComponentEntry
        {
            Name           = "Zuluftventilator",
            Typ            = PlantComponentType.Ventilator,
            Source         = PlantComponentSource.SchemaDerived,
            SchemaDeviceId = deviceId,
        };
        Assert.Equal(deviceId, entry.SchemaDeviceId);
    }

    [Fact]
    public void ComponentDisplay_ManualEntryHasNoSchemaDeviceId()
    {
        var entry = ManualEntry("Handschalter");
        Assert.Null(entry.SchemaDeviceId);
    }

    [Fact]
    public void ComponentDisplay_DokumentBezeichnung_UsedForDocumentOutput()
    {
        var entry = new PlantComponentEntry
        {
            Name                = "Zuluftventilator",
            DokumentBezeichnung = "ZLV-01 Zuluftventilator",
        };
        // When DokumentBezeichnung is set it should be non-empty and differ from Name.
        Assert.NotEmpty(entry.DokumentBezeichnung);
        Assert.NotEqual(entry.Name, entry.DokumentBezeichnung);
    }

    // ── Component lifecycle: IsActive / IsSuppressed defaults ─────────────────

    [Fact]
    public void PlantComponentEntry_NewInstance_IsActiveTrue()
    {
        var entry = new PlantComponentEntry { Name = "Ventilator" };
        Assert.True(entry.IsActive);
    }

    [Fact]
    public void PlantComponentEntry_NewInstance_IsSuppressedFalse()
    {
        var entry = new PlantComponentEntry { Name = "Ventilator" };
        Assert.False(entry.IsSuppressed);
    }

    // ── PlantComponentsViewModel – DeactivateSelected ─────────────────────────

    [Fact]
    public void CanDeactivateSelected_TrueForActiveSchemaDerivedEntry()
    {
        var registry = EmptyRegistry();
        var entry = SchemaDerivedEntry("Zuluftventilator");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        Assert.True(vm.CanDeactivateSelected);
    }

    [Fact]
    public void CanDeactivateSelected_FalseForManualEntry()
    {
        var registry = EmptyRegistry();
        var entry = ManualEntry("Handschalter");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        Assert.False(vm.CanDeactivateSelected);
    }

    [Fact]
    public void CanDeactivateSelected_FalseWhenNoEntrySelected()
    {
        var vm = new PlantComponentsViewModel(EmptyRegistry());
        Assert.False(vm.CanDeactivateSelected);
    }

    [Fact]
    public void DeactivateSelected_SetsIsActiveToFalse()
    {
        var registry = EmptyRegistry();
        var entry = SchemaDerivedEntry("Zuluftventilator");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        vm.DeactivateSelectedCommand.Execute(null);
        Assert.False(entry.IsActive);
    }

    [Fact]
    public void DeactivateSelected_EntryRemainsInRegistry()
    {
        var registry = EmptyRegistry();
        var entry = SchemaDerivedEntry("Zuluftventilator");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        vm.DeactivateSelectedCommand.Execute(null);
        Assert.Contains(entry, registry);
    }

    [Fact]
    public void CanDeactivateSelected_FalseAfterDeactivation()
    {
        var registry = EmptyRegistry();
        var entry = SchemaDerivedEntry("Zuluftventilator");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        vm.DeactivateSelectedCommand.Execute(null);
        Assert.False(vm.CanDeactivateSelected);
    }

    // ── PlantComponentsViewModel – SuppressSelected ───────────────────────────

    [Fact]
    public void CanSuppressSelected_TrueForNonSuppressedAutoDerivedEntry()
    {
        var registry = EmptyRegistry();
        var entry = SchemaDerivedEntry("Zuluftventilator");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        Assert.True(vm.CanSuppressSelected);
    }

    [Fact]
    public void CanSuppressSelected_FalseForManualEntry()
    {
        var registry = EmptyRegistry();
        var entry = ManualEntry("Handschalter");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        Assert.False(vm.CanSuppressSelected);
    }

    [Fact]
    public void SuppressSelected_SetsIsSuppressedToTrue()
    {
        var registry = EmptyRegistry();
        var entry = SchemaDerivedEntry("Zuluftventilator");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        vm.SuppressSelectedCommand.Execute(null);
        Assert.True(entry.IsSuppressed);
    }

    [Fact]
    public void SuppressSelected_EntryRemainsInRegistry()
    {
        var registry = EmptyRegistry();
        var entry = SchemaDerivedEntry("Zuluftventilator");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        vm.SuppressSelectedCommand.Execute(null);
        Assert.Contains(entry, registry);
    }

    [Fact]
    public void SuppressSelected_EntryStaysActive()
    {
        var registry = EmptyRegistry();
        var entry = SchemaDerivedEntry("Zuluftventilator");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        vm.SuppressSelectedCommand.Execute(null);
        Assert.True(entry.IsActive);
    }

    // ── PlantComponentsViewModel – ReEnableSelected ───────────────────────────

    [Fact]
    public void CanReEnableSelected_TrueForDeactivatedEntry()
    {
        var registry = EmptyRegistry();
        var entry = SchemaDerivedEntry("Zuluftventilator");
        entry.IsActive = false;
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        Assert.True(vm.CanReEnableSelected);
    }

    [Fact]
    public void CanReEnableSelected_TrueForSuppressedEntry()
    {
        var registry = EmptyRegistry();
        var entry = SchemaDerivedEntry("Zuluftventilator");
        entry.IsSuppressed = true;
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        Assert.True(vm.CanReEnableSelected);
    }

    [Fact]
    public void CanReEnableSelected_FalseForActiveNonSuppressedAutoDerivedEntry()
    {
        var registry = EmptyRegistry();
        var entry = SchemaDerivedEntry("Zuluftventilator");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        Assert.False(vm.CanReEnableSelected);
    }

    [Fact]
    public void CanReEnableSelected_FalseForManualEntry()
    {
        var registry = EmptyRegistry();
        var entry = ManualEntry("Handschalter");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        Assert.False(vm.CanReEnableSelected);
    }

    [Fact]
    public void ReEnableSelected_SetsIsActiveToTrue()
    {
        var registry = EmptyRegistry();
        var entry = SchemaDerivedEntry("Zuluftventilator");
        entry.IsActive = false;
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        vm.ReEnableSelectedCommand.Execute(null);
        Assert.True(entry.IsActive);
    }

    [Fact]
    public void ReEnableSelected_ClearsIsSuppressed()
    {
        var registry = EmptyRegistry();
        var entry = SchemaDerivedEntry("Zuluftventilator");
        entry.IsSuppressed = true;
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        vm.ReEnableSelectedCommand.Execute(null);
        Assert.False(entry.IsSuppressed);
    }

    // ── PlantComponentsViewModel – ResetToSuggestedState ─────────────────────

    [Fact]
    public void CanResetToSuggestedState_TrueForAutoDerivedEntry()
    {
        var registry = EmptyRegistry();
        var entry = SchemaDerivedEntry("Zuluftventilator");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        Assert.True(vm.CanResetToSuggestedState);
    }

    [Fact]
    public void CanResetToSuggestedState_FalseForManualEntry()
    {
        var registry = EmptyRegistry();
        var entry = ManualEntry("Handschalter");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        Assert.False(vm.CanResetToSuggestedState);
    }

    [Fact]
    public void ResetToSuggestedState_RestoresIsActiveAndClearsIsSuppressed()
    {
        var registry = EmptyRegistry();
        var entry = SchemaDerivedEntry("Zuluftventilator");
        entry.IsActive     = false;
        entry.IsSuppressed = true;
        entry.SetManualMaintenanceInterval("Quartalsweise");
        registry.Add(entry);
        var vm = new PlantComponentsViewModel(registry) { SelectedComponent = entry };
        vm.ResetToSuggestedStateCommand.Execute(null);
        Assert.True(entry.IsActive);
        Assert.False(entry.IsSuppressed);
        Assert.Equal(MaintenanceIntervalSource.Auto, entry.MaintenanceIntervalSource);
    }

    // ── Deactivated entries excluded from document modules ────────────────────

    [Fact]
    public void MaintenanceVm_DeactivatedEntry_ExcludedFromAvailableDevices()
    {
        var registry = EmptyRegistry();
        registry.Add(new PlantComponentEntry
        {
            Name                        = "Zuluftventilator",
            Typ                         = PlantComponentType.Ventilator,
            Source                      = PlantComponentSource.SchemaDerived,
            RelevantForWartungsdokument = true,
            IsActive                    = false,
        });
        var mainVm = new MaintenanceDocumentViewModel { PlantComponentRegistry = registry };
        Assert.DoesNotContain(mainVm.AvailableDevices, d => d.Name == "Zuluftventilator");
    }

    [Fact]
    public void MaintenanceVm_SuppressedEntry_ExcludedFromAvailableDevices()
    {
        var registry = EmptyRegistry();
        registry.Add(new PlantComponentEntry
        {
            Name                        = "Zuluftventilator",
            Typ                         = PlantComponentType.Ventilator,
            Source                      = PlantComponentSource.SchemaDerived,
            RelevantForWartungsdokument = true,
            IsSuppressed                = true,
        });
        var mainVm = new MaintenanceDocumentViewModel { PlantComponentRegistry = registry };
        Assert.DoesNotContain(mainVm.AvailableDevices, d => d.Name == "Zuluftventilator");
    }

    [Fact]
    public void MaintenanceVm_ReEnabledEntry_VisibleAfterDeactivateAndReEnable()
    {
        // When an entry is deactivated then re-enabled, syncing the registry again
        // must include the entry in the maintenance view.
        var registry = EmptyRegistry();
        var entry = new PlantComponentEntry
        {
            Name                        = "Zuluftventilator",
            Typ                         = PlantComponentType.Ventilator,
            Source                      = PlantComponentSource.SchemaDerived,
            RelevantForWartungsdokument = true,
            IsActive                    = false,   // starts deactivated
        };
        registry.Add(entry);

        var mainVm = new MaintenanceDocumentViewModel { PlantComponentRegistry = registry };

        // Deactivated – should not be visible.
        Assert.DoesNotContain(mainVm.AvailableDevices, d => d.Name == "Zuluftventilator");

        // Re-enable the entry and trigger a re-sync via a registry collection change.
        entry.IsActive = true;
        // Simulate registry change to trigger re-sync (e.g. as would happen after re-generation).
        var dummy = new PlantComponentEntry { Name = "_trigger" };
        registry.Add(dummy);
        registry.Remove(dummy);

        Assert.Contains(mainVm.AvailableDevices, d => d.Name == "Zuluftventilator");
    }
}
