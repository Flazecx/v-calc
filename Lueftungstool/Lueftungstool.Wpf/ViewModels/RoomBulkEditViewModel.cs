using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel des Dialogs „Auf Auswahl anwenden": setzt ausgewählte Felder (nur angehakte) auf alle
/// markierten Räume.
/// </summary>
public partial class RoomBulkEditViewModel : ObservableObject
{
    public int TargetCount { get; }
    public IReadOnlyList<string> Nutzungsarten { get; }

    /// <summary>Auswahlliste für den Bereich (führender Leereintrag "ohne Bereich" + verwaltete Bereiche).</summary>
    public IReadOnlyList<string> BereichAuswahl { get; }

    public RoomBulkEditViewModel(int targetCount, IEnumerable<string> nutzungsarten, IEnumerable<string>? bereichAuswahl = null)
    {
        TargetCount = targetCount;
        Nutzungsarten = nutzungsarten?.ToList() ?? new List<string>();
        BereichAuswahl = bereichAuswahl?.ToList() ?? new List<string> { "" };
    }

    public string HeaderText => $"Felder auf {TargetCount} markierte Räume anwenden (nur angehakte):";

    [ObservableProperty] private bool applyNutzung;
    [ObservableProperty] private string? selectedNutzung;
    [ObservableProperty] private bool applyGeschoss;
    [ObservableProperty] private string geschoss = "";
    [ObservableProperty] private bool applyBereich;
    [ObservableProperty] private string bereich = "";

    /// <summary>Anzuwendender Nutzung-Wert oder null (nicht anwenden).</summary>
    public string? NutzungResult => ApplyNutzung ? (SelectedNutzung ?? "") : null;
    public string? GeschossResult => ApplyGeschoss ? Geschoss : null;
    public string? BereichResult => ApplyBereich ? Bereich : null;
}
