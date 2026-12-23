using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Services;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels.Tender;

/// <summary>Vollständigkeits-Status eines Vorblatt-Kapitels (Punkt in der Kapitelliste).</summary>
public enum VorblattCompletion
{
    Empty,
    Partial,
    Complete
}

/// <summary>Art eines Vorblatt-Kapitels.</summary>
public enum VorblattKapitelArt
{
    /// <summary>Normales Kapitel mit editierbaren Feldern.</summary>
    Standard,

    /// <summary>Anlage-/Funktionsbeschrieb: je Anlage eine automatisch verwaltete Sektion (ANL.*-Felder).</summary>
    AnlagenBeschriebe,

    /// <summary>Kostenzusammenstellung: BKP-Blöcke werden aus den Anlagen generiert.</summary>
    Kosten
}

/// <summary>
/// Ein Kapitel des projektweiten Vorblatt-Dokuments: fix aus dem Katalog
/// (<see cref="VorblattChapterCatalog"/>) oder vom Nutzer angelegt. Fixe Kapitel
/// können nicht gelöscht, aber über <see cref="IsIncluded"/> ausgeblendet werden.
/// Felder lassen sich einzeln ein-/ausblenden, verschieben und (bei Standard-
/// Kapiteln) um eigene Felder ergänzen.
/// </summary>
public partial class VorblattKapitelVm : ObservableObject
{
    /// <summary>Stabiler Schlüssel: fix z. B. "vb-apparate", eigen "custom:&lt;guid&gt;".</summary>
    public string Key { get; }

    /// <summary>True für Kapitel aus dem festen Katalog (Titel nicht editierbar, nicht löschbar).</summary>
    public bool IsFixed { get; }

    /// <summary>Kapitel-Art (Standard / AnlagenBeschriebe / Kosten).</summary>
    public VorblattKapitelArt Art { get; init; } = VorblattKapitelArt.Standard;

    /// <summary>Gruppierungs-Schlüssel (z. B. "vorbedingungen"); null = eigenständiges Kapitel.</summary>
    public string? GroupKey { get; init; }

    /// <summary>Gruppen-Überschrift für Liste + PDF (z. B. "Vorbedingungen für Ausschreibung"); "" = ungruppiert.</summary>
    public string GroupTitle { get; init; } = "";

    /// <summary>True beim ersten Kapitel einer Gruppe — rendert die Gruppen-Überschrift in der Liste.</summary>
    public bool IsGroupStart { get; init; }

    /// <summary>Kapiteltitel; nur bei eigenen Kapiteln editierbar.</summary>
    [ObservableProperty] private string title;

    /// <summary>False = Kapitel wird im PDF-Export ausgelassen (statt gelöscht).</summary>
    [ObservableProperty] private bool isIncluded = true;

    public ObservableCollection<VorblattFieldVm> Fields { get; } = new();

    public VorblattKapitelVm(string key, string title, bool isFixed, params VorblattFieldVm[] fields)
    {
        Key = key;
        this.title = title;
        IsFixed = isFixed;

        foreach (var f in fields)
            AddField(f);
    }

    /// <summary>Fügt ein Feld hinzu und verdrahtet Vollständigkeits- und Protokoll-Hooks.</summary>
    public void AddField(VorblattFieldVm field)
    {
        field.OwnerChapterTitleProvider = () => Title;
        field.PropertyChanged += OnFieldPropertyChanged;
        Fields.Add(field);
        RaiseCompletionChanged();
    }

    /// <summary>Fügt ein Feld an einer bestimmten Position ein (für Anlagen-Sektionen).</summary>
    public void InsertField(int index, VorblattFieldVm field)
    {
        field.OwnerChapterTitleProvider = () => Title;
        field.PropertyChanged += OnFieldPropertyChanged;
        Fields.Insert(index, field);
        RaiseCompletionChanged();
    }

    /// <summary>Entfernt ein Feld inkl. Handler-Abmeldung (nur intern/für eigene Felder).</summary>
    public void RemoveFieldInternal(VorblattFieldVm field)
    {
        field.PropertyChanged -= OnFieldPropertyChanged;
        Fields.Remove(field);
        RaiseCompletionChanged();
    }

    // ── Feld-Verwaltung (Anpassen-Modus) ──

    /// <summary>Eigenes Feld ans Kapitelende anfügen (nur Standard-Kapitel).</summary>
    [RelayCommand]
    private void AddCustomField()
    {
        if (Art != VorblattKapitelArt.Standard) return;
        var field = VorblattChapterCatalog.CreateCustomField();
        AddField(field);
        ChangeLogService.Instance.Record($"Vorblätter · {Title} · Feld", null, field.Label, tab: "Vorblätter");
    }

    /// <summary>Eigenes Feld entfernen (fixe Felder sind nur ausblendbar).</summary>
    [RelayCommand]
    private void RemoveField(VorblattFieldVm? field)
    {
        if (field is not { IsCustom: true }) return;
        RemoveFieldInternal(field);
        ChangeLogService.Instance.Record($"Vorblätter · {Title} · Feld", field.Label, null, tab: "Vorblätter");
    }

    [RelayCommand]
    private void MoveFieldUp(VorblattFieldVm? field)
    {
        if (field == null) return;
        int i = Fields.IndexOf(field);
        if (i <= 0) return;
        Fields.Move(i, i - 1);
    }

    [RelayCommand]
    private void MoveFieldDown(VorblattFieldVm? field)
    {
        if (field == null) return;
        int i = Fields.IndexOf(field);
        if (i < 0 || i >= Fields.Count - 1) return;
        Fields.Move(i, i + 1);
    }

    /// <summary>True, wenn mindestens ein Feld einen berechneten Vorschlagswert hat (Info-Zeile im Editor).</summary>
    public bool HasAutoFields => Fields.Any(f => f.HasAutoValue);

    // ── Vollständigkeit (nur exportierte Felder zählen) ──

    public int IncludedCount => Fields.Count(f => f.IsIncluded);

    public int FilledCount => Fields.Count(f => f.IsIncluded && f.IsFilled);

    public VorblattCompletion Completion =>
        Art == VorblattKapitelArt.Kosten ? VorblattCompletion.Complete // generiert sich selbst
        : FilledCount == 0 ? VorblattCompletion.Empty
        : FilledCount == IncludedCount ? VorblattCompletion.Complete
        : VorblattCompletion.Partial;

    /// <summary>Untertitel in der Kapitelliste, z. B. "3/9 Felder".</summary>
    public string CompletionSummary =>
        Art == VorblattKapitelArt.Kosten
            ? "Automatisch generiert"
            : IncludedCount == 0
                ? "Alle Felder ausgeblendet"
                : IncludedCount == 1 && !IsFixed
                    ? (FilledCount == 1 ? "Ausgefüllt" : "Leer")
                    : $"{FilledCount}/{IncludedCount} Felder";

    private void OnFieldPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(VorblattFieldVm.IsFilled)
            or nameof(VorblattFieldVm.EffectiveText)
            or nameof(VorblattFieldVm.IsIncluded))
            RaiseCompletionChanged();
    }

    /// <summary>Benachrichtigt Punkt + Untertitel in der Kapitelliste.</summary>
    public void RaiseCompletionChanged()
    {
        OnPropertyChanged(nameof(IncludedCount));
        OnPropertyChanged(nameof(FilledCount));
        OnPropertyChanged(nameof(Completion));
        OnPropertyChanged(nameof(CompletionSummary));
        OnPropertyChanged(nameof(HasAutoFields));
    }

    partial void OnTitleChanged(string? oldValue, string newValue)
        => ChangeLogService.Instance.Record("Vorblätter · Kapitel", oldValue, newValue, tab: "Vorblätter");

    partial void OnIsIncludedChanged(bool value)
        => ChangeLogService.Instance.Record(
            $"Vorblätter · Kapitel „{Title}“",
            value ? "ausgeblendet" : "im Export",
            value ? "im Export" : "ausgeblendet",
            tab: "Vorblätter");
}
