using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Persistence.Tender;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Settings;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace Lueftungstool.Wpf.ViewModels.Tender;

/// <summary>Ein generierter BKP-Block der Kostenzusammenstellung (readonly-Vorschau).</summary>
public sealed class VorblattKostenBlockVm
{
    public VorblattKostenBlockVm(string title, IReadOnlyList<string> subpositionen, string totalLabel)
    {
        Title = title;
        Subpositionen = subpositionen;
        TotalLabel = totalLabel;
    }

    /// <summary>z. B. "BKP 244.2 – WC Halle" oder (ohne Anlagen-Nr.) nur der Anlagenname.</summary>
    public string Title { get; }

    /// <summary>Anzeige-Zeilen, z. B. "244.2.0 Apparate".</summary>
    public IReadOnlyList<string> Subpositionen { get; }

    /// <summary>z. B. "Total BKP 244.2".</summary>
    public string TotalLabel { get; }
}

/// <summary>
/// ViewModel des projektweiten Vorblätter-Tabs (Projekt-Tab, Kapitel "Ausschreibung"):
/// Master-Detail-Editor für das objektübergreifende Submissions-Vorblatt.
/// <para>
/// Fester Kapitelsatz aus <see cref="VorblattChapterCatalog"/> (Struktur der realen
/// Kundenvorlage), eigene Kapitel als Block dahinter. Das Kapitel
/// "Anlage-/Funktionsbeschrieb" führt automatisch je Anlage eine Sektion
/// (Auto-Wert = Funktionsbeschrieb der Anlage, manuell übersteuerbar); die
/// Kostenzusammenstellung wird komplett aus den Anlagen generiert.
/// Projektübergreifende Vorlagen (Struktur + Standardtexte) über
/// <see cref="VorblattTemplateStore"/>.
/// Kein Undo (Konvention: nur Schema); Änderungen laufen ins Änderungsprotokoll.
/// </para>
/// </summary>
public partial class VorblaetterViewModel : ObservableObject
{
    private readonly AnlagenInfoViewModel _projektInfo;
    private readonly Func<IReadOnlyList<AnlageContentVm>> _anlagenProvider;
    private readonly VorblattTemplateStore _templateStore;

    /// <summary>Vorlagen-Store (für den Löschen-Callback des Anwenden-Dialogs).</summary>
    public VorblattTemplateStore TemplateStore => _templateStore;

    public ObservableCollection<VorblattKapitelVm> Chapters { get; } = new();

    /// <summary>Generierte BKP-Blöcke der Kostenzusammenstellung (readonly-Vorschau).</summary>
    public ObservableCollection<VorblattKostenBlockVm> KostenPreview { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveSelectedChapterCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveChapterUpCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveChapterDownCommand))]
    private VorblattKapitelVm? selectedChapter;

    /// <summary>Anpassen-Modus: blendet die Struktur-Werkzeuge (Kapitel/Felder) ein.</summary>
    [ObservableProperty] private bool isEditMode;

    /// <summary>
    /// Rückfrage-Dialog (Löschen mit Inhalt, Vorlage anwenden).
    /// In Produktion auf eine MessageBox verdrahtet, in Tests stubbar. Null = keine Rückfrage.
    /// </summary>
    public Func<string, string, bool>? ConfirmationInvoker { get; set; }

    /// <summary>
    /// Dialog "Als Vorlage speichern": bekommt einen Vorschlagsnamen, liefert den
    /// gewählten Namen oder null (Abbruch). In Produktion ein WPF-Dialog, in Tests stubbar.
    /// </summary>
    public Func<string, string?>? TemplateSaveDialogInvoker { get; set; }

    /// <summary>
    /// Dialog "Vorlage anwenden": bekommt die verfügbaren Vorlagen, liefert die
    /// gewählte oder null (Abbruch). In Produktion ein WPF-Dialog, in Tests stubbar.
    /// </summary>
    public Func<IReadOnlyList<VorblattVorlageDto>, VorblattVorlageDto?>? TemplateApplyDialogInvoker { get; set; }

    /// <summary>Fehler-/Info-Anzeige (Produktion: MessageBox; Tests: stumm).</summary>
    public Action<string, string>? MessageInvoker { get; set; }

    /// <summary>Wird nach dem Anlegen eines eigenen Kapitels ausgelöst, damit die View den Titel fokussiert.</summary>
    public event EventHandler? RequestTitleFocus;

    private readonly int _fixedCount;

    public VorblaetterViewModel(
        AnlagenInfoViewModel projektInfo,
        Func<IReadOnlyList<AnlageContentVm>> anlagenProvider,
        Func<AppSettings>? settingsProvider = null,
        VorblattTemplateStore? templateStore = null)
    {
        _projektInfo = projektInfo ?? throw new ArgumentNullException(nameof(projektInfo));
        _anlagenProvider = anlagenProvider ?? throw new ArgumentNullException(nameof(anlagenProvider));
        _templateStore = templateStore ?? new VorblattTemplateStore();
        var settings = settingsProvider ?? (() => App.CurrentSettings);

        foreach (var chapter in VorblattChapterCatalog.CreateFixedChapters(projektInfo, settings))
            Chapters.Add(chapter);
        _fixedCount = Chapters.Count;

        RebuildAnlagenSections();

        // Nie mit leerer rechter Seite starten.
        SelectedChapter = Chapters.FirstOrDefault();
    }

    // ── Kapitel-Kommandos (Anpassen-Modus) ──

    [RelayCommand]
    private void AddCustomChapter()
    {
        var chapter = VorblattChapterCatalog.CreateCustomChapter();
        Chapters.Add(chapter);
        SelectedChapter = chapter;
        ChangeLogService.Instance.Record("Vorblätter · Kapitel", null, chapter.Title, tab: "Vorblätter");
        RefreshMoveCommands();
        RequestTitleFocus?.Invoke(this, EventArgs.Empty);
    }

    private bool CanRemoveSelectedChapter() => SelectedChapter is { IsFixed: false };

    [RelayCommand(CanExecute = nameof(CanRemoveSelectedChapter))]
    private void RemoveSelectedChapter()
    {
        var chapter = SelectedChapter;
        if (chapter is null || chapter.IsFixed) return;

        bool hasContent = chapter.Fields.Any(f => !string.IsNullOrWhiteSpace(f.Text));
        if (hasContent && ConfirmationInvoker != null
            && !ConfirmationInvoker(
                $"Das Kapitel „{chapter.Title}“ enthält Text. Wirklich entfernen?",
                "Kapitel entfernen"))
        {
            return;
        }

        int index = Chapters.IndexOf(chapter);
        Chapters.Remove(chapter);
        ChangeLogService.Instance.Record("Vorblätter · Kapitel", chapter.Title, null, tab: "Vorblätter");

        SelectedChapter = Chapters.Count > 0
            ? Chapters[Math.Min(index, Chapters.Count - 1)]
            : null;
        RefreshMoveCommands();
    }

    private bool CanMoveChapterUp() =>
        SelectedChapter is { IsFixed: false } c && Chapters.IndexOf(c) > _fixedCount;

    [RelayCommand(CanExecute = nameof(CanMoveChapterUp))]
    private void MoveChapterUp()
    {
        var c = SelectedChapter!;
        int i = Chapters.IndexOf(c);
        Chapters.Move(i, i - 1);
        RefreshMoveCommands();
    }

    private bool CanMoveChapterDown() =>
        SelectedChapter is { IsFixed: false } c
        && Chapters.IndexOf(c) >= _fixedCount
        && Chapters.IndexOf(c) < Chapters.Count - 1;

    [RelayCommand(CanExecute = nameof(CanMoveChapterDown))]
    private void MoveChapterDown()
    {
        var c = SelectedChapter!;
        int i = Chapters.IndexOf(c);
        Chapters.Move(i, i + 1);
        RefreshMoveCommands();
    }

    private void RefreshMoveCommands()
    {
        MoveChapterUpCommand.NotifyCanExecuteChanged();
        MoveChapterDownCommand.NotifyCanExecuteChanged();
        RemoveSelectedChapterCommand.NotifyCanExecuteChanged();
    }

    // ── Anlagen-Sektionen (Kap. Anlage-/Funktionsbeschrieb) + Kosten-Vorschau ──

    /// <summary>
    /// Synchronisiert die automatisch verwalteten Anlagen-Sektionen und die
    /// Kosten-Vorschau mit dem aktuellen Anlagenbestand (Hinzufügen/Entfernen/
    /// Umbenennen von Anlagen). Manuell übersteuerte Sektionstexte bleiben pro
    /// Anlage (per <c>AnlageId</c>) erhalten.
    /// </summary>
    public void RebuildAnlagenSections()
    {
        var anlagen = _anlagenProvider();

        ChangeLogService.Instance.BeginSuppress();
        try
        {
            var chapter = Chapters.FirstOrDefault(c => c.Art == VorblattKapitelArt.AnlagenBeschriebe);
            if (chapter != null)
            {
                // Verwaiste Sektionen entfernen (Anlage gelöscht).
                var validKeys = anlagen
                    .Select(a => VorblattChapterCatalog.AnlagenFieldPrefix + a.Anlage.AnlageId)
                    .ToHashSet();
                foreach (var orphan in chapter.Fields
                             .Where(f => !validKeys.Contains(f.Key)).ToList())
                    chapter.RemoveFieldInternal(orphan);

                // Fehlende Sektionen ergänzen, Labels aktualisieren, Reihenfolge = Anlagen-Reihenfolge.
                for (int i = 0; i < anlagen.Count; i++)
                {
                    var anlage = anlagen[i];
                    var key = VorblattChapterCatalog.AnlagenFieldPrefix + anlage.Anlage.AnlageId;
                    var field = chapter.Fields.FirstOrDefault(f => f.Key == key);

                    if (field == null)
                    {
                        field = new VorblattFieldVm(
                            key,
                            AnlagenSectionLabel(anlage),
                            placeholder: "Anlage- / Funktionsbeschrieb dieser Anlage",
                            isMultiline: true,
                            autoProvider: () =>
                            {
                                var t = anlage.Schema.BuildFunktionsbeschriebText();
                                return string.IsNullOrWhiteSpace(t) ? "–" : t;
                            });
                        chapter.InsertField(Math.Min(i, chapter.Fields.Count), field);
                    }
                    else
                    {
                        field.Label = AnlagenSectionLabel(anlage);
                        int current = chapter.Fields.IndexOf(field);
                        int target = Math.Min(i, chapter.Fields.Count - 1);
                        if (current != target)
                            chapter.Fields.Move(current, target);
                    }
                }

                chapter.RaiseCompletionChanged();
            }

            RebuildKostenPreview(anlagen);
        }
        finally
        {
            ChangeLogService.Instance.EndSuppress();
        }
    }

    private static string AnlagenSectionLabel(AnlageContentVm anlage)
    {
        var s = string.Join(" – ", new[]
            {
                anlage.AnlageInfo.AnlagenNummer,
                anlage.AnlageInfo.AnlagenBezeichnung
            }
            .Where(x => !string.IsNullOrWhiteSpace(x)));
        return string.IsNullOrWhiteSpace(s) ? (anlage.Anlage.Name ?? "Anlage") : s;
    }

    private void RebuildKostenPreview(IReadOnlyList<AnlageContentVm> anlagen)
    {
        KostenPreview.Clear();

        foreach (var anlage in anlagen)
        {
            var nr = anlage.AnlageInfo.AnlagenNummer?.Trim();
            var bez = anlage.AnlageInfo.AnlagenBezeichnung?.Trim();
            if (string.IsNullOrWhiteSpace(bez))
                bez = anlage.Anlage.Name ?? "Anlage";

            bool hasNr = !string.IsNullOrWhiteSpace(nr);
            var title = hasNr ? $"BKP {nr} – {bez}" : bez;
            // Ohne BKP-Nummer nur die Bezeichnung ("Apparate" statt "244.2.0 Apparate").
            var subs = VorblattChapterCatalog.KostenSubpositionen
                .Select(s => hasNr ? $"{nr}{s}" : s[(s.IndexOf(' ') + 1)..])
                .ToList();
            var total = hasNr ? $"Total BKP {nr}" : $"Total {bez}";

            KostenPreview.Add(new VorblattKostenBlockVm(title, subs, total));
        }
    }

    // ── Live-Aktualisierung der Auto-Felder ──

    /// <summary>
    /// Aktualisiert alle berechneten Vorschlagswerte (Projektdaten, Funktionsbeschriebe).
    /// Manuell übersteuerte Felder bleiben unangetastet.
    /// </summary>
    public void RefreshAutoValues()
    {
        foreach (var chapter in Chapters)
        {
            foreach (var field in chapter.Fields)
                field.RefreshAuto();
            chapter.RaiseCompletionChanged();
        }
    }

    // ── Vorlagen ──

    /// <summary>Speichert den aktuellen Zustand als projektübergreifende Vorlage.</summary>
    [RelayCommand]
    private async Task SaveAsTemplate()
    {
        var name = TemplateSaveDialogInvoker?.Invoke("Standard");
        if (string.IsNullOrWhiteSpace(name))
            return;

        try
        {
            await _templateStore.AddOrUpdateAsync(ToTemplateDto(name.Trim()));
            ChangeLogService.Instance.Record("Vorblätter · Vorlage", null,
                $"„{name.Trim()}“ gespeichert", tab: "Vorblätter");
        }
        catch (Exception ex)
        {
            MessageInvoker?.Invoke($"Vorlage konnte nicht gespeichert werden:\n{ex.Message}", "Vorlage speichern");
        }
    }

    /// <summary>Wendet eine gespeicherte Vorlage an (überschreibt Struktur + Texte, nie ANL.*-Sektionen).</summary>
    [RelayCommand]
    private async Task ApplyTemplate()
    {
        IReadOnlyList<VorblattVorlageDto> vorlagen;
        try
        {
            vorlagen = await _templateStore.LoadAsync();
        }
        catch (Exception ex)
        {
            MessageInvoker?.Invoke($"Vorlagen konnten nicht geladen werden:\n{ex.Message}", "Vorlage anwenden");
            return;
        }

        if (vorlagen.Count == 0)
        {
            MessageInvoker?.Invoke(
                "Noch keine Vorlagen vorhanden. Speichere zuerst eine mit „Als Vorlage speichern…“.",
                "Vorlage anwenden");
            return;
        }

        var chosen = TemplateApplyDialogInvoker?.Invoke(vorlagen);
        if (chosen == null)
            return;

        if (ConfirmationInvoker != null
            && !ConfirmationInvoker(
                $"Die Vorlage „{chosen.Name}“ überschreibt alle Vorblatt-Texte und die Feld-Konfiguration dieses Projekts. Fortfahren?",
                "Vorlage anwenden"))
        {
            return;
        }

        ApplyTemplateDto(chosen);
        ChangeLogService.Instance.Record("Vorblätter · Vorlage", null,
            $"„{chosen.Name}“ angewendet", tab: "Vorblätter");
    }

    /// <summary>Serialisiert den aktuellen Zustand als Vorlage — ohne ANL.*-Sektionsinhalte.</summary>
    public VorblattVorlageDto ToTemplateDto(string name)
    {
        var dto = ToDto();
        foreach (var kapitel in dto.Kapitel)
            kapitel.Felder.RemoveAll(f =>
                f.Key?.StartsWith(VorblattChapterCatalog.AnlagenFieldPrefix, StringComparison.Ordinal) == true);

        return new VorblattVorlageDto { Name = name, Kapitel = dto.Kapitel };
    }

    /// <summary>Wendet eine Vorlage an (wie <see cref="ApplyDto"/>, aber ANL.*-Sektionen bleiben unberührt).</summary>
    public void ApplyTemplateDto(VorblattVorlageDto vorlage)
        => ApplyDtoCore(new VorblaetterDto { Kapitel = vorlage.Kapitel }, skipAnlagenSections: true);

    // ── Persistenz ──

    public VorblaetterDto ToDto()
        => new()
        {
            Kapitel = Chapters
                .Select((c, ci) => new VorblattKapitelDto
                {
                    Key = c.Key,
                    IsFixed = c.IsFixed,
                    Title = c.Title,
                    IsIncluded = c.IsIncluded,
                    SortOrder = ci,
                    Felder = c.Fields
                        .Select((f, fi) => new VorblattFeldDto
                        {
                            Key = f.Key,
                            Label = f.Label,
                            Text = f.Text,
                            IsManual = f.IsManual,
                            IsIncluded = f.IsIncluded,
                            IsCustom = f.IsCustom,
                            IsMultiline = f.IsMultiline,
                            SortOrder = fi
                        })
                        .ToList()
                })
                .ToList()
        };

    /// <summary>
    /// Setzt alle Kapitel auf den Katalog-Default zurück (neues Projekt):
    /// Texte leeren, eigene Kapitel/Felder entfernen, Anlagen-Sektionen neu aufbauen.
    /// </summary>
    public void Reset()
        => ApplyDtoCore(new VorblaetterDto(), skipAnlagenSections: false);

    /// <summary>
    /// Stellt den Zustand aus einem gespeicherten Projekt wieder her.
    /// <c>null</c> (altes Projekt) lässt den frisch gebauten festen Kapitelsatz stehen.
    /// Muss NACH dem Wiederherstellen der Anlagen laufen (ANL.*-Zuordnung).
    /// </summary>
    public void ApplyDto(VorblaetterDto? dto)
    {
        if (dto?.Kapitel is not { Count: > 0 })
        {
            RebuildAnlagenSections();
            return;
        }

        ApplyDtoCore(dto, skipAnlagenSections: false);
    }

    private void ApplyDtoCore(VorblaetterDto dto, bool skipAnlagenSections)
    {
        ChangeLogService.Instance.BeginSuppress();
        try
        {
            // Eigene Kapitel aus früheren Ladevorgängen entfernen.
            for (int i = Chapters.Count - 1; i >= _fixedCount; i--)
                Chapters.RemoveAt(i);

            // Fixe Kapitel auf Katalog-Default zurücksetzen (eigene Felder entfernen,
            // Werte leeren) — ANL.*-Sektionen bleiben beim Vorlagen-Anwenden unberührt.
            foreach (var chapter in Chapters)
            {
                chapter.IsIncluded = true;
                foreach (var field in chapter.Fields.Where(f => f.IsCustom).ToList())
                    chapter.RemoveFieldInternal(field);
                foreach (var field in chapter.Fields)
                {
                    if (skipAnlagenSections && IsAnlagenSection(field.Key))
                        continue;
                    field.Text = "";
                    field.IsManual = false;
                    field.IsIncluded = true;
                }
            }

            // Anlagen-Sektionen aufbauen, damit ANL.*-Werte aus dem DTO zuordenbar sind.
            RebuildAnlagenSections();

            foreach (var kapitelDto in dto.Kapitel.OrderBy(k => k.SortOrder))
            {
                if (kapitelDto.IsFixed)
                {
                    var chapter = Chapters.FirstOrDefault(c => c.IsFixed && c.Key == kapitelDto.Key);
                    if (chapter == null) continue; // Kapitel existiert im Katalog nicht mehr

                    chapter.IsIncluded = kapitelDto.IsIncluded;
                    ApplyFields(chapter, kapitelDto, skipAnlagenSections);
                }
                else
                {
                    var chapter = VorblattChapterCatalog.CreateCustomChapter(
                        kapitelDto.Key,
                        string.IsNullOrWhiteSpace(kapitelDto.Title) ? "Kapitel" : kapitelDto.Title!);
                    chapter.IsIncluded = kapitelDto.IsIncluded;
                    ApplyFields(chapter, kapitelDto, skipAnlagenSections);
                    Chapters.Add(chapter);
                }
            }

            SelectedChapter = Chapters.FirstOrDefault();
            RefreshMoveCommands();
        }
        finally
        {
            ChangeLogService.Instance.EndSuppress();
        }
    }

    private static bool IsAnlagenSection(string key)
        => key.StartsWith(VorblattChapterCatalog.AnlagenFieldPrefix, StringComparison.Ordinal);

    private static void ApplyFields(VorblattKapitelVm chapter, VorblattKapitelDto dto, bool skipAnlagenSections)
    {
        foreach (var feldDto in dto.Felder)
        {
            if (feldDto.Key == null) continue;
            if (skipAnlagenSections && IsAnlagenSection(feldDto.Key)) continue;

            var field = chapter.Fields.FirstOrDefault(f => f.Key == feldDto.Key);
            if (field == null)
            {
                // Eigene Felder rekonstruieren; unbekannte fixe Keys (ältere/neuere Version) verwerfen.
                if (!feldDto.IsCustom) continue;
                field = new VorblattFieldVm(
                    feldDto.Key,
                    string.IsNullOrWhiteSpace(feldDto.Label) ? "Feld" : feldDto.Label!,
                    placeholder: "Freitext …",
                    isMultiline: feldDto.IsMultiline)
                { IsCustom = true };
                chapter.AddField(field);
            }
            else if (feldDto.IsCustom && !string.IsNullOrWhiteSpace(feldDto.Label))
            {
                field.Label = feldDto.Label!;
            }
            else if (IsAnlagenSection(feldDto.Key))
            {
                // Label kommt aus der Anlage (RebuildAnlagenSections) — nicht überschreiben.
            }

            field.Text = feldDto.Text ?? "";
            field.IsManual = feldDto.IsManual && field.HasAutoValue;
            field.IsIncluded = feldDto.IsIncluded;
        }

        // Feld-Reihenfolge wiederherstellen: persistierte Keys nach SortOrder,
        // neue Katalog-Felder behalten ihre relative Position am Ende der Sortierung.
        var orderByKey = dto.Felder
            .Where(f => f.Key != null)
            .GroupBy(f => f.Key!)
            .ToDictionary(g => g.Key, g => g.First().SortOrder);

        var sorted = chapter.Fields
            .Select((f, idx) => (Field: f, Order: orderByKey.TryGetValue(f.Key, out var o) ? o : 10_000 + idx))
            .OrderBy(t => t.Order)
            .Select(t => t.Field)
            .ToList();

        for (int i = 0; i < sorted.Count; i++)
        {
            int current = chapter.Fields.IndexOf(sorted[i]);
            if (current != i)
                chapter.Fields.Move(current, i);
        }

        chapter.RaiseCompletionChanged();
    }
}
