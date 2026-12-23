using CommunityToolkit.Mvvm.ComponentModel;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Holds anlage-specific identification fields for one ventilation system (Anlage).
/// Project-wide fields (ProjektName, Standort, Sachbearbeiter, etc.) are stored
/// in the global <see cref="AnlagenInfoViewModel"/> of the project.
/// </summary>
public partial class AnlageInfoVm : ObservableObject
{
    /// <summary>System/plant number (Anlagennummer).</summary>
    [ObservableProperty] private string anlagenNummer = string.Empty;

    /// <summary>Short description of the ventilation system (Anlagenbezeichnung).</summary>
    [ObservableProperty] private string anlagenBezeichnung = string.Empty;

    /// <summary>Building area or zone served by the system (Gebäudebereich).</summary>
    [ObservableProperty] private string gebaeudeBereich = string.Empty;

    /// <summary>
    /// Completion score (0–100) indicating how complete this Anlage's identification is.
    /// </summary>
    public int CompletionPercent
    {
        get
        {
            int filled = 0;
            if (!string.IsNullOrWhiteSpace(AnlagenNummer)) filled++;
            if (!string.IsNullOrWhiteSpace(AnlagenBezeichnung)) filled++;
            if (!string.IsNullOrWhiteSpace(GebaeudeBereich)) filled++;
            return (int)(filled / 3.0 * 100);
        }
    }

    /// <summary>Readable completion label for the UI badge.</summary>
    public string CompletionLabel => CompletionPercent switch
    {
        100 => "✅ Vollständig",
        > 0 => $"⚠ {CompletionPercent}% ausgefüllt",
        _ => "❌ Nicht ausgefüllt"
    };

    partial void OnAnlagenNummerChanged(string value)
    {
        OnPropertyChanged(nameof(CompletionPercent));
        OnPropertyChanged(nameof(CompletionLabel));
    }

    partial void OnAnlagenBezeichnungChanged(string value)
    {
        OnPropertyChanged(nameof(CompletionPercent));
        OnPropertyChanged(nameof(CompletionLabel));
    }

    partial void OnGebaeudeBereichChanged(string value)
    {
        OnPropertyChanged(nameof(CompletionPercent));
        OnPropertyChanged(nameof(CompletionLabel));
    }
}
