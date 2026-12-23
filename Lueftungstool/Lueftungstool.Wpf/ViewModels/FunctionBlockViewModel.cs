using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Ein Kapitel des einheitlichen Funktionsbeschrieb-Dokuments: zeigt den (ggf.
/// überschriebenen) generierten Text bzw. ein manuelles Kapitel, erlaubt
/// Bearbeiten/Zurücksetzen/Deaktivieren und meldet, wenn ein Override veraltet
/// ist (der generierte Text hat sich seit dem Override geändert).
/// </summary>
public partial class FunctionBlockViewModel : ObservableObject
{
    private readonly SchemaViewModel _schema;
    private readonly string? _generatedHeading;
    private readonly string? _generatedContent;

    public string SectionKey { get; }

    /// <summary>Dokument-Sortierung (Kapitel-Reihenfolge).</summary>
    public int SortOrder { get; }

    [ObservableProperty] private string heading;
    [ObservableProperty] private string content;

    /// <summary>Fortlaufende Kapitelnummer im Dokument (0 = deaktiviert, ohne Nummer).</summary>
    [ObservableProperty] private int chapterNumber;

    /// <summary>Kapitelnummer als Anzeige-Präfix („3." bzw. leer für deaktivierte Kapitel).</summary>
    public string ChapterNumberLabel => ChapterNumber > 0 ? $"{ChapterNumber}." : "–";

    partial void OnChapterNumberChanged(int value) => OnPropertyChanged(nameof(ChapterNumberLabel));

    /// <summary>Bearbeitungsmodus (Inline-Editor sichtbar).</summary>
    [ObservableProperty] private bool isEditing;

    /// <summary>Generiert / Überschrieben / Manuell.</summary>
    public FunctionTextBlockOrigin Origin { get; }

    /// <summary>Override aktiv (Bearbeitung weicht vom generierten Text ab).</summary>
    public bool IsOverridden => Origin == FunctionTextBlockOrigin.Overridden;

    /// <summary>Manuell hinzugefügtes Kapitel (löschbar, kein Override-Mechanismus).</summary>
    public bool IsManual => Origin == FunctionTextBlockOrigin.ManuallyAdded;

    /// <summary>Kapitel ist deaktiviert (erscheint nicht in Ausgabe/PDF, bleibt reaktivierbar).</summary>
    public bool IsDeactivated { get; }

    /// <summary>
    /// Override existiert, aber der generierte Text hat sich seit dem Override
    /// geändert — die manuelle Fassung könnte die Anlage nicht mehr korrekt beschreiben.
    /// </summary>
    public bool IsStale { get; }

    public string OriginLabel => Origin switch
    {
        FunctionTextBlockOrigin.Overridden    => "Überschrieben",
        FunctionTextBlockOrigin.ManuallyAdded => "Manuell",
        _                                     => "Generiert",
    };

    /// <summary>Badge nur zeigen, wenn das Kapitel NICHT der generierte Standard ist.</summary>
    public bool ShowOriginBadge => Origin != FunctionTextBlockOrigin.Generated;

    /// <summary>Aktueller generierter Text — Vorschau für „Neu übernehmen"/Diff.</summary>
    public string GeneratedContentPreview => _generatedContent ?? string.Empty;

    public FunctionBlockViewModel(
        SchemaViewModel schema,
        FunctionTextBlock merged,
        FunctionTextBlock? generated,
        TextBlockOverride? ovr)
    {
        _schema = schema;
        _generatedHeading = generated?.Heading;
        _generatedContent = generated?.Content;

        SectionKey = merged.SectionKey;
        SortOrder = merged.SortOrder;
        heading = merged.Heading;
        content = merged.Content;
        Origin = merged.Origin;
        IsDeactivated = ovr?.IsDeactivated ?? false;

        IsStale = !IsDeactivated && TextBlockStaleness.IsStale(ovr, generated);
    }

    // ── Bearbeiten ───────────────────────────────────────────────────────────

    [RelayCommand]
    private void BeginEdit() => IsEditing = true;

    /// <summary>Verwirft die laufende Bearbeitung und stellt den gespeicherten Stand wieder her.</summary>
    [RelayCommand]
    private void CancelEdit()
    {
        IsEditing = false;
        _schema.RebuildFunctionBlocks();
    }

    /// <summary>Speichert die aktuelle Bearbeitung (Override bzw. manuelles Kapitel).</summary>
    [RelayCommand]
    private void Save()
    {
        IsEditing = false;
        if (IsManual)
            _schema.UpdateManualTextBlock(SectionKey, Heading, Content);
        else
            PersistOverride();
    }

    /// <summary>
    /// „Neu übernehmen": behält die manuelle Fassung, aktualisiert aber die Baseline
    /// auf den aktuellen generierten Stand — die Veraltet-Markierung verschwindet.
    /// </summary>
    [RelayCommand]
    private void Readopt() => PersistOverride();

    /// <summary>Verwirft den Override und zeigt wieder den generierten Text.</summary>
    [RelayCommand]
    private void Reset()
    {
        _schema.RemoveTextBlockOverride(SectionKey);
        _schema.RebuildFunctionBlocks();
    }

    // ── Deaktivieren / Löschen ───────────────────────────────────────────────

    /// <summary>Blendet das Kapitel aus Ausgabe/PDF aus (bleibt reaktivierbar).</summary>
    [RelayCommand]
    private void Deactivate()
    {
        if (IsManual)
        {
            // Manuelle Kapitel kennen keine Deaktivierung — löschen ist die Aktion.
            _schema.RemoveManualTextBlock(SectionKey);
            return;
        }
        _schema.SetTextBlockDeactivated(SectionKey, true);
    }

    /// <summary>Nimmt das Kapitel wieder ins Dokument auf.</summary>
    [RelayCommand]
    private void Reactivate() => _schema.SetTextBlockDeactivated(SectionKey, false);

    /// <summary>Löscht ein manuelles Kapitel endgültig.</summary>
    [RelayCommand]
    private void Delete()
    {
        if (IsManual)
            _schema.RemoveManualTextBlock(SectionKey);
    }

    // ── Override-Persistenz ──────────────────────────────────────────────────

    private void PersistOverride()
    {
        var heading = string.Equals(Heading, _generatedHeading, StringComparison.Ordinal) ? null : Heading;
        var content = string.Equals(Content, _generatedContent, StringComparison.Ordinal) ? null : Content;

        if (heading is null && content is null)
        {
            // Identisch zum generierten Text → kein Override nötig.
            _schema.RemoveTextBlockOverride(SectionKey);
        }
        else
        {
            _schema.SetTextBlockOverride(new TextBlockOverride
            {
                SectionKey = SectionKey,
                Heading = heading,
                Content = content,
            });
        }

        _schema.RebuildFunctionBlocks();
    }
}
