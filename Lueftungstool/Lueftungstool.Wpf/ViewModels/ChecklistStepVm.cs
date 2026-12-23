using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Services.Pruefung;
using System;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel eines einzelnen Checklisten-Schritts im Dashboard-Cockpit.
/// Der Klick springt über den injizierten Navigations-Delegaten zur Quelle.
/// </summary>
public partial class ChecklistStepVm : ObservableObject
{
    private readonly Action _navigate;

    public ChecklistStep Step { get; }

    public ChecklistStepVm(ChecklistStep step, Action navigate)
    {
        Step = step;
        _navigate = navigate;
    }

    public string Label => Step.Label;
    public bool IsDone => Step.IsDone;
    public string? Hint => Step.Hint;

    /// <summary>Häkchen (✓) wenn erledigt, sonst offener Kreis (○).</summary>
    public string Glyph => Step.IsDone ? "✓" : "○";

    [RelayCommand]
    private void Navigate() => _navigate();
}
