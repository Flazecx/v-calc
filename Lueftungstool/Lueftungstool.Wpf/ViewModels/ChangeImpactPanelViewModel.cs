using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Models;
using System.Collections.ObjectModel;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel for the "Auswirkungen letzter Änderung" panel.
/// <para>
/// Holds the list of <see cref="ChangeImpactEntry"/> instances produced by the last
/// user action, optionally grouped by causality, and exposes a command to clear the list.
/// </para>
/// </summary>
public partial class ChangeImpactPanelViewModel : ObservableObject
{
    /// <summary>
    /// Current list of change-impact entries produced by the most recent diff.
    /// Bound to the impact list in the corresponding view panel.
    /// </summary>
    public ObservableCollection<ChangeImpactEntry> Entries { get; } = new();

    /// <summary>
    /// <c>true</c> when <see cref="Entries"/> contains at least one item and the panel
    /// should be visible to the user.
    /// </summary>
    public bool HasEntries => Entries.Count > 0;

    /// <summary>
    /// Human-readable label describing the user action that triggered the change,
    /// e.g. "CO₂-Steuerung aktiviert".  <c>null</c> when no trigger is known.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTrigger))]
    private string? triggerLabel;

    /// <summary><c>true</c> when a <see cref="TriggerLabel"/> is available for display.</summary>
    public bool HasTrigger => !string.IsNullOrEmpty(TriggerLabel);

    /// <summary>Direct-consequence entries (Component changes).</summary>
    public ObservableCollection<ChangeImpactEntry> DirectEntries { get; } = new();

    /// <summary>Indirect / derived-consequence entries (IO, FunctionText, etc.).</summary>
    public ObservableCollection<ChangeImpactEntry> IndirectEntries { get; } = new();

    /// <summary><c>true</c> when there is at least one direct entry to display.</summary>
    public bool HasDirectEntries => DirectEntries.Count > 0;

    /// <summary><c>true</c> when there is at least one indirect entry to display.</summary>
    public bool HasIndirectEntries => IndirectEntries.Count > 0;

    /// <summary>
    /// Replaces the current <see cref="Entries"/> with the supplied list and raises
    /// the necessary property-change notifications so that bindings refresh correctly.
    /// When <paramref name="entries"/> contains no items the panel hides itself via
    /// <see cref="HasEntries"/>.
    /// </summary>
    /// <param name="entries">The new set of impact entries to display.</param>
    /// <param name="trigger">
    /// Optional trigger that caused this change cycle.  When provided the panel
    /// displays the trigger label as an "Auslöser" line above the entries.
    /// </param>
    public void SetEntries(IEnumerable<ChangeImpactEntry> entries, ChangeTrigger? trigger = null)
    {
        TriggerLabel = trigger?.Label;

        Entries.Clear();
        DirectEntries.Clear();
        IndirectEntries.Clear();

        foreach (var e in entries)
        {
            Entries.Add(e);

            if (e.Causality == ChangeImpactCausality.Indirect)
                IndirectEntries.Add(e);
            else
                DirectEntries.Add(e);
        }

        OnPropertyChanged(nameof(HasEntries));
        OnPropertyChanged(nameof(HasDirectEntries));
        OnPropertyChanged(nameof(HasIndirectEntries));
    }

    /// <summary>Clears all entries from the panel and hides it.</summary>
    [RelayCommand]
    private void Clear()
    {
        TriggerLabel = null;
        Entries.Clear();
        DirectEntries.Clear();
        IndirectEntries.Clear();
        OnPropertyChanged(nameof(HasEntries));
        OnPropertyChanged(nameof(HasDirectEntries));
        OnPropertyChanged(nameof(HasIndirectEntries));
    }
}
