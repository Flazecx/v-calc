using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Services;
using System;

namespace Lueftungstool.Wpf.ViewModels.Tender;

/// <summary>
/// Ein bearbeitbares Feld eines Vorblatt-Kapitels.
/// <para>
/// Eine Klasse für alle Feldtypen: reines Freitextfeld (<c>autoProvider == null</c>),
/// auto-fähiges Feld (Wert live aus Projekt-/Anlagendaten, pro Feld manuell
/// übersteuerbar via <see cref="IsManual"/>) oder vom Nutzer ergänztes eigenes Feld
/// (<see cref="IsCustom"/>, Label editierbar, löschbar).
/// Felder können per <see cref="IsIncluded"/> aus PDF-Export und Vollständigkeit
/// ausgenommen werden, ohne ihren Text zu verlieren.
/// Provider liefern fertig formatierte Strings ("–" bei fehlendem Wert),
/// damit UI, PDF und Vollständigkeit denselben Text sehen.
/// </para>
/// </summary>
public partial class VorblattFieldVm : ObservableObject
{
    /// <summary>Stabiler Persistenz-Schlüssel (z. B. "TD.Volumenstrom", "ANL.&lt;guid&gt;", "customfield:&lt;guid&gt;").</summary>
    public string Key { get; }

    /// <summary>Anzeige-Label; bei eigenen Feldern und Anlagen-Sektionen änderbar.</summary>
    [ObservableProperty] private string label;

    /// <summary>Platzhaltertext (→ TextBox.Tag, vom Standard-Template gerendert).</summary>
    public string Placeholder { get; }

    /// <summary>True für mehrzeilige Textfelder.</summary>
    public bool IsMultiline { get; }

    /// <summary>True für vom Nutzer ergänzte Felder (löschbar, Label editierbar).</summary>
    public bool IsCustom { get; init; }

    /// <summary>False = Feld erscheint nicht im PDF-Export und zählt nicht zur Vollständigkeit.</summary>
    [ObservableProperty] private bool isIncluded = true;

    private readonly Func<string>? _autoProvider;

    /// <summary>True, wenn das Feld einen berechneten Vorschlagswert besitzt.</summary>
    public bool HasAutoValue => _autoProvider != null;

    /// <summary>
    /// Liefert den Kapiteltitel für Änderungsprotokoll-Einträge; wird vom
    /// besitzenden <see cref="VorblattKapitelVm"/> gesetzt (folgt Umbenennungen).
    /// </summary>
    internal Func<string>? OwnerChapterTitleProvider { get; set; }

    /// <summary>Manuell eingegebener Text (bei Auto-Feldern nur wirksam wenn <see cref="IsManual"/>).</summary>
    [ObservableProperty] private string text = "";

    /// <summary>True, wenn ein Auto-Feld manuell übersteuert wurde.</summary>
    [ObservableProperty] private bool isManual;

    public VorblattFieldVm(
        string key,
        string label,
        string placeholder = "",
        bool isMultiline = false,
        Func<string>? autoProvider = null,
        string initialText = "")
    {
        Key = key;
        this.label = label;
        Placeholder = placeholder;
        IsMultiline = isMultiline;
        _autoProvider = autoProvider;
        text = initialText; // Backing-Feld: kein ChangeLog-Eintrag für Katalog-Defaults
    }

    /// <summary>Aktueller berechneter Vorschlagswert ("" für reine Textfelder).</summary>
    public string AutoValue => _autoProvider?.Invoke() ?? "";

    /// <summary>Der wirksame Text, den PDF und Vollständigkeit sehen.</summary>
    public string EffectiveText => HasAutoValue && !IsManual ? AutoValue : Text;

    /// <summary>True, wenn das Feld inhaltlich gefüllt ist ("–" zählt als leer).</summary>
    public bool IsFilled => !string.IsNullOrWhiteSpace(EffectiveText) && EffectiveText.Trim() != "–";

    /// <summary>Setzt ein übersteuertes Auto-Feld auf den berechneten Wert zurück.</summary>
    [RelayCommand]
    private void ResetToAuto()
    {
        if (!HasAutoValue) return;
        IsManual = false;
        Text = "";
    }

    /// <summary>
    /// Benachrichtigt die UI über einen geänderten berechneten Wert
    /// (nach Recalc / Projektdaten-Änderung). Manuell übersteuerte Felder bleiben unberührt.
    /// </summary>
    public void RefreshAuto()
    {
        if (!HasAutoValue) return;
        OnPropertyChanged(nameof(AutoValue));
        if (!IsManual)
        {
            OnPropertyChanged(nameof(EffectiveText));
            OnPropertyChanged(nameof(IsFilled));
        }
    }

    partial void OnTextChanged(string? oldValue, string newValue)
    {
        OnPropertyChanged(nameof(EffectiveText));
        OnPropertyChanged(nameof(IsFilled));
        ChangeLogService.Instance.Record(Subject(), oldValue, newValue, tab: "Vorblätter");
    }

    partial void OnIsManualChanged(bool value)
    {
        OnPropertyChanged(nameof(EffectiveText));
        OnPropertyChanged(nameof(IsFilled));
        ChangeLogService.Instance.Record(
            Subject(),
            value ? "Automatisch" : "Manuell",
            value ? "Manuell" : "Automatisch",
            tab: "Vorblätter");
    }

    partial void OnIsIncludedChanged(bool value)
        => ChangeLogService.Instance.Record(
            Subject(),
            value ? "ausgeblendet" : "im Export",
            value ? "im Export" : "ausgeblendet",
            tab: "Vorblätter");

    partial void OnLabelChanged(string? oldValue, string newValue)
    {
        if (!string.IsNullOrWhiteSpace(oldValue) && oldValue != newValue)
            ChangeLogService.Instance.Record("Vorblätter · Feldname", oldValue, newValue, tab: "Vorblätter");
    }

    private string Subject()
    {
        var chapter = OwnerChapterTitleProvider?.Invoke();
        return string.IsNullOrWhiteSpace(chapter)
            ? $"Vorblätter · {Label}"
            : $"Vorblätter · {chapter} · {Label}";
    }
}
