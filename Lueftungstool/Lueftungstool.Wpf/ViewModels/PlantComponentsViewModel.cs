using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using System.Collections.ObjectModel;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel for the "Komponenten" sub-tab inside the "Funktion &amp; Regelung" module.
/// <para>
/// Acts as the central Drehscheibe for document-relevant plant components:
/// it surfaces the shared <see cref="PlantComponentRegistry"/>, allows manual
/// additions/removals, and exposes per-entry document-relevance flags
/// (Funktionsbeschrieb, Wartung, Inbetriebnahme) for interactive editing.
/// </para>
/// </summary>
public partial class PlantComponentsViewModel : ObservableObject
{
    /// <summary>
    /// The per-Anlage central component registry.
    /// This is the same <see cref="ObservableCollection{T}"/> instance held by
    /// <c>AnlageContentVm.PlantComponentRegistry</c> — changes here are
    /// immediately visible in all document modules.
    /// </summary>
    public ObservableCollection<PlantComponentEntry> Components { get; }

    /// <summary>Currently selected entry in the component list.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveSelectedCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeactivateSelectedCommand))]
    [NotifyCanExecuteChangedFor(nameof(SuppressSelectedCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReEnableSelectedCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetToSuggestedStateCommand))]
    private PlantComponentEntry? selectedComponent;

    /// <summary>Name entered by the user for a new manual component.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddComponentCommand))]
    private string newComponentName = string.Empty;

    /// <summary>Returns <c>true</c> when a removable (Manual) component is selected.</summary>
    public bool CanRemoveSelected =>
        SelectedComponent?.Source == PlantComponentSource.Manual;

    /// <summary>
    /// Returns <c>true</c> when an auto-derived, currently active entry is selected.
    /// Manual entries must be removed, not deactivated.
    /// </summary>
    public bool CanDeactivateSelected =>
        SelectedComponent is { Source: not PlantComponentSource.Manual, IsActive: true };

    /// <summary>
    /// Returns <c>true</c> when an auto-derived, currently non-suppressed entry is selected.
    /// </summary>
    public bool CanSuppressSelected =>
        SelectedComponent is { Source: not PlantComponentSource.Manual, IsSuppressed: false };

    /// <summary>
    /// Returns <c>true</c> when an auto-derived entry that is either deactivated or
    /// suppressed is selected.
    /// </summary>
    public bool CanReEnableSelected =>
        SelectedComponent is { Source: not PlantComponentSource.Manual } selected &&
        (!selected.IsActive || selected.IsSuppressed);

    /// <summary>
    /// Returns <c>true</c> when an auto-derived entry is selected (re-generation
    /// state can be reset for any auto-derived entry, regardless of active/suppressed).
    /// </summary>
    public bool CanResetToSuggestedState =>
        SelectedComponent?.Source != PlantComponentSource.Manual &&
        SelectedComponent is not null;

    /// <summary>Returns <c>true</c> when <see cref="NewComponentName"/> is not empty.</summary>
    public bool CanAddComponent =>
        !string.IsNullOrWhiteSpace(NewComponentName);

    private readonly AppNotificationService _notifications;

    public PlantComponentsViewModel(
        ObservableCollection<PlantComponentEntry> registry,
        AppNotificationService? notifications = null)
    {
        Components = registry;
        _notifications = notifications ?? AppNotificationService.Instance;
    }

    // ── Commands ──────────────────────────────────────────────────────────

    /// <summary>
    /// Adds a new manual <see cref="PlantComponentEntry"/> to the registry using
    /// the name typed in <see cref="NewComponentName"/>.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanAddComponent))]
    private void AddComponent()
    {
        var entry = new PlantComponentEntry
        {
            Name                          = NewComponentName.Trim(),
            Source                        = PlantComponentSource.Manual,
            IsAutoSuggested               = false,
            Herkunft                      = "Manuell ergänzt",
            RelevantForFunktionsbeschrieb = true,
            RelevantForWartungsdokument   = true,
            RelevantForInbetriebnahme     = false,
        };
        Components.Add(entry);
        SelectedComponent  = entry;
        NotifyComponentAction("Komponente hinzugefügt", "+", entry.Name);
        NewComponentName   = string.Empty;
    }

    /// <summary>
    /// Removes the currently selected component from the registry.
    /// Only manually added entries can be removed; auto-derived entries are
    /// protected to preserve the single-source-of-truth principle.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanRemoveSelected))]
    private void RemoveSelected()
    {
        if (SelectedComponent is null) return;
        var name = SelectedComponent.Name;
        Components.Remove(SelectedComponent);
        SelectedComponent = null;

        NotifyComponentAction("Komponente entfernt", "−", name);
    }

    /// <summary>
    /// Deactivates the currently selected auto-derived entry by setting
    /// <see cref="PlantComponentEntry.IsActive"/> to <c>false</c>.
    /// The entry remains in the registry so that re-generation can respect
    /// the user's deliberate choice and avoid re-creating it unexpectedly.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanDeactivateSelected))]
    private void DeactivateSelected()
    {
        if (SelectedComponent is null) return;
        SelectedComponent.IsActive = false;
        DeactivateSelectedCommand.NotifyCanExecuteChanged();
        SuppressSelectedCommand.NotifyCanExecuteChanged();
        ReEnableSelectedCommand.NotifyCanExecuteChanged();
        ResetToSuggestedStateCommand.NotifyCanExecuteChanged();

        NotifyComponentAction("Komponente deaktiviert", "~", SelectedComponent.Name);
    }

    /// <summary>
    /// Suppresses the currently selected auto-derived entry by setting
    /// <see cref="PlantComponentEntry.IsSuppressed"/> to <c>true</c>.
    /// The entry stays active and participates in re-generation logic, but is
    /// excluded from all document output.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanSuppressSelected))]
    private void SuppressSelected()
    {
        if (SelectedComponent is null) return;
        SelectedComponent.IsSuppressed = true;
        SuppressSelectedCommand.NotifyCanExecuteChanged();
        ReEnableSelectedCommand.NotifyCanExecuteChanged();
        ResetToSuggestedStateCommand.NotifyCanExecuteChanged();

        NotifyComponentAction("Komponente unterdrückt", "~", SelectedComponent.Name);
    }

    /// <summary>
    /// Re-enables the currently selected auto-derived entry that was previously
    /// deactivated or suppressed: sets <see cref="PlantComponentEntry.IsActive"/>
    /// to <c>true</c> and <see cref="PlantComponentEntry.IsSuppressed"/> to <c>false</c>.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanReEnableSelected))]
    private void ReEnableSelected()
    {
        if (SelectedComponent is null) return;
        SelectedComponent.IsActive     = true;
        SelectedComponent.IsSuppressed = false;
        DeactivateSelectedCommand.NotifyCanExecuteChanged();
        SuppressSelectedCommand.NotifyCanExecuteChanged();
        ReEnableSelectedCommand.NotifyCanExecuteChanged();
        ResetToSuggestedStateCommand.NotifyCanExecuteChanged();

        NotifyComponentAction("Komponente reaktiviert", "+", SelectedComponent.Name);
    }

    /// <summary>
    /// Resets all user-applied overrides on the currently selected auto-derived entry
    /// back to the auto-suggested defaults (active, not suppressed, auto maintenance interval).
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanResetToSuggestedState))]
    private void ResetToSuggestedState()
    {
        if (SelectedComponent is null) return;
        SelectedComponent.IsActive     = true;
        SelectedComponent.IsSuppressed = false;
        SelectedComponent.ResetToSuggestedInterval();
        DeactivateSelectedCommand.NotifyCanExecuteChanged();
        SuppressSelectedCommand.NotifyCanExecuteChanged();
        ReEnableSelectedCommand.NotifyCanExecuteChanged();
        ResetToSuggestedStateCommand.NotifyCanExecuteChanged();
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    /// <summary>
    /// Returns a German display label for <paramref name="source"/>.
    /// Intended for use from XAML via a static binding helper on this ViewModel.
    /// </summary>
    public static string SourceLabel(PlantComponentSource source) => source switch
    {
        PlantComponentSource.SchemaDerived        => "Schema",
        PlantComponentSource.ControlConceptDerived => "Regelkonzept",
        PlantComponentSource.Manual               => "Manuell",
        PlantComponentSource.RoomBookDerived      => "Raumbuch",
        _                                          => source.ToString(),
    };

    /// <summary>
    /// Returns a German display label for <paramref name="intervalSource"/>.
    /// </summary>
    public static string IntervalSourceLabel(MaintenanceIntervalSource intervalSource) => intervalSource switch
    {
        MaintenanceIntervalSource.Auto   => "Automatisch",
        MaintenanceIntervalSource.Manual => "Manuell",
        _                                => intervalSource.ToString(),
    };

    /// <summary>
    /// Returns a German display label for <paramref name="typ"/>.
    /// </summary>
    public static string TypLabel(PlantComponentType typ) => typ switch
    {
        PlantComponentType.Ventilator         => "Ventilator",
        PlantComponentType.Filter             => "Filter",
        PlantComponentType.Waermerueckgewinnung => "WRG",
        PlantComponentType.Lufterhitzer       => "Lufterhitzer",
        PlantComponentType.Luftkuehler        => "Luftkühler",
        PlantComponentType.Befeuchter         => "Befeuchter",
        PlantComponentType.Tropfenabscheider  => "Tropfenabscheider",
        PlantComponentType.Schalldaempfer     => "Schalldämpfer",
        PlantComponentType.Brandschutzklappe  => "Brandschutzklappe",
        PlantComponentType.Regelklappe        => "Regelklappe",
        PlantComponentType.Volumenstromregler => "Volumenstromregler",
        PlantComponentType.Luftauslass        => "Luftauslass",
        PlantComponentType.Aussenluftgitter   => "Aussenluftgitter",
        PlantComponentType.Regenhut           => "Regenhut",
        PlantComponentType.Revisionsschalter  => "Revisionsschalter",
        PlantComponentType.Frostschutzthermostat => "Frostschutzthermostat",
        PlantComponentType.Druckfuehler       => "Druckfühler",
        PlantComponentType.Temperaturfuehler  => "Temperaturfühler",
        PlantComponentType.Sonstiges          => "Sonstiges",
        _                                     => typ.ToString(),
    };

    // ── Notification helper ──────────────────────────────────────────────

    /// <summary>
    /// Fires a global notification for a single-component user action
    /// (add, remove, deactivate, suppress, re-enable).
    /// </summary>
    private void NotifyComponentAction(string title, string kindSymbol, string componentName)
    {
        _notifications.Show(new AppNotification
        {
            Title    = title,
            Lines    = [$"{kindSymbol} {componentName}"],
            Severity = AppNotificationSeverity.Info,
            Source   = "Komponenten",
        });

        // Änderungsprotokoll (Issue #432): "+" = neu vorhanden, "−" = entfernt, "~" = Statuswechsel.
        // Der Titel (z. B. "Komponente hinzugefügt") beschreibt bereits die Aktion.
        var aktion = title.StartsWith("Komponente ", StringComparison.Ordinal)
            ? title["Komponente ".Length..]
            : title;
        var (alt, neu) = kindSymbol switch
        {
            "+" => ("—", aktion),
            "−" => (aktion, "—"),
            _   => ("—", aktion),
        };
        ChangeLogService.Instance.Record(componentName, alt, neu, tab: "Komponenten");
    }
}
