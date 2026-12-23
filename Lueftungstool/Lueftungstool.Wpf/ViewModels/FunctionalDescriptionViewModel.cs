using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel des einheitlichen Funktionsbeschrieb-Dokuments.
/// <para>
/// Das Dokument selbst (Kapitel-Liste) lebt auf <see cref="SchemaViewModel.FunctionBlocks"/> —
/// dieses ViewModel hält die Detailfelder (<see cref="Options"/>), synchronisiert sie mit der
/// Komponenten-Registry und den Identifikationsdaten, und stellt die Dokument-Kommandos
/// bereit (Kopieren, eigenes Kapitel, KI-Ausformulierung ganzes Dokument / pro Kapitel).
/// </para>
/// </summary>
public partial class FunctionalDescriptionViewModel : ObservableObject
{
    // ── Options model (Detailfelder; in RegeltechnikView-Karten editiert) ──

    public FunctionalDescriptionOptions Options { get; } = new();

    /// <summary>Unterdrückt das Weiterleiten von Options-Änderungen während Batch-Updates.</summary>
    private bool _suppressOptionsForward;

    // ── Central component registry ──

    /// <summary>
    /// Per-Anlage central component registry.
    /// Set by <c>AnlageContentVm</c> to the same <see cref="ObservableCollection{T}"/>
    /// instance shared across all document modules.
    /// When set, <see cref="SyncOptionsFromRegistry"/> is called automatically
    /// so that the options flags reflect the registry without separate manual maintenance.
    /// The VM also subscribes to <c>CollectionChanged</c> so that subsequent updates
    /// to the registry (e.g. after a schema change) are automatically reflected.
    /// </summary>
    public ObservableCollection<PlantComponentEntry>? PlantComponentRegistry
    {
        get => _plantComponentRegistry;
        set
        {
            if (_plantComponentRegistry != null)
                _plantComponentRegistry.CollectionChanged -= OnRegistryCollectionChanged;
            _plantComponentRegistry = value;
            if (_plantComponentRegistry != null)
                _plantComponentRegistry.CollectionChanged += OnRegistryCollectionChanged;
            SyncOptionsFromRegistry();
        }
    }
    private ObservableCollection<PlantComponentEntry>? _plantComponentRegistry;

    private bool _suppressRegistrySync;

    private void OnRegistryCollectionChanged(
        object? sender,
        System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (!_suppressRegistrySync)
            SyncOptionsFromRegistry();
    }

    /// <summary>
    /// Suppresses automatic registry sync during a bulk rebuild so that
    /// intermediate Clear/Add events do not trigger repeated document rebuilds.
    /// Call <see cref="EndRegistryRebuild"/> after the rebuild completes.
    /// </summary>
    public void BeginRegistryRebuild() => _suppressRegistrySync = true;

    /// <summary>
    /// Ends a rebuild suppression scope and performs exactly one final sync.
    /// </summary>
    public void EndRegistryRebuild()
    {
        _suppressRegistrySync = false;
        SyncOptionsFromRegistry();
    }

    /// <summary>
    /// Reads all entries with <see cref="PlantComponentEntry.RelevantForFunktionsbeschrieb"/>
    /// from <see cref="PlantComponentRegistry"/> and sets the matching flags in
    /// <see cref="Options"/> so that the text generation reflects the central registry
    /// without requiring separate manual selection.
    /// </summary>
    private void SyncOptionsFromRegistry()
    {
        if (_plantComponentRegistry is null) return;

        var relevant = _plantComponentRegistry
            .Where(e => e.RelevantForFunktionsbeschrieb && e.IsActive && !e.IsSuppressed)
            .ToList();

        _suppressOptionsForward = true;
        try
        {
            // Reset all registry-driven component flags before re-applying from the registry.
            Options.ZuluftventilatorEnabled      = false;
            Options.AbluftventilatorEnabled      = false;
            Options.FilterZuluftEnabled          = false;
            Options.FilterAbluftEnabled          = false;
            Options.WaermerueckgewinnungEnabled  = false;
            Options.LufterhitzerEnabled          = false;
            Options.LuftkuehlerEnabled           = false;
            Options.BefeuchterEnabled            = false;
            Options.AussenluftklappeEnabled      = false;
            Options.VavRegelungEnabled           = false;
            Options.KvrEnabled                   = false;
            Options.Co2RegelungEnabled           = false;
            Options.BrandfallfunktionEnabled     = false;
            Options.FrostschutzEnabled           = false;

            foreach (var entry in relevant)
            {
                switch (entry.Typ)
                {
                    case PlantComponentType.Ventilator:
                        if (IsExtractSideName(entry.Name))
                            Options.AbluftventilatorEnabled = true;
                        else
                            Options.ZuluftventilatorEnabled = true;
                        break;
                    case PlantComponentType.Filter:
                        if (IsExtractSideName(entry.Name))
                            Options.FilterAbluftEnabled = true;
                        else
                            Options.FilterZuluftEnabled = true;
                        break;
                    case PlantComponentType.Waermerueckgewinnung:
                        Options.WaermerueckgewinnungEnabled = true;
                        break;
                    case PlantComponentType.Lufterhitzer:
                        Options.LufterhitzerEnabled = true;
                        break;
                    case PlantComponentType.Luftkuehler:
                        Options.LuftkuehlerEnabled = true;
                        break;
                    case PlantComponentType.Befeuchter:
                        Options.BefeuchterEnabled = true;
                        break;
                    case PlantComponentType.Aussenluftgitter:
                        Options.AussenluftklappeEnabled = true;
                        break;
                    case PlantComponentType.Volumenstromregler:
                        // "Volumenstromregler KVR" → KVR, everything else → VAV
                        if (entry.Name.Contains("KVR", StringComparison.OrdinalIgnoreCase))
                            Options.KvrEnabled = true;
                        else
                            Options.VavRegelungEnabled = true;
                        break;
                    case PlantComponentType.Co2Fuehler:
                        Options.Co2RegelungEnabled = true;
                        break;
                    case PlantComponentType.Brandschutzklappe:
                        Options.BrandfallfunktionEnabled = true;
                        break;
                    case PlantComponentType.Frostschutzthermostat:
                        Options.FrostschutzEnabled = true;
                        break;
                }
            }
        }
        finally
        {
            _suppressOptionsForward = false;
        }

        // Genau EIN Dokument-Rebuild pro Registry-Sync (statt einem pro Flag).
        Schema?.RebuildFunctionBlocks();
    }

    /// <summary>
    /// Abluft-Seite am Komponentennamen erkennen: auch Fortluft-Geräte gehören
    /// zur Abluft-Seite (vorher wurde z. B. ein „Fortluftventilator" fälschlich
    /// als Zuluftventilator klassifiziert).
    /// </summary>
    private static bool IsExtractSideName(string name)
        => name.Contains("Abluft", StringComparison.OrdinalIgnoreCase)
           || name.Contains("Fortluft", StringComparison.OrdinalIgnoreCase);

    // ── Shared anlage identification (set from AnlageContentVm.AnlageInfo) ──

    private AnlageInfoVm? _anlageInfo;

    /// <summary>
    /// Per-Anlage identification fields. When set, values from this object
    /// take priority over the matching Options fields during text generation.
    /// </summary>
    public AnlageInfoVm? AnlageInfo
    {
        get => _anlageInfo;
        set
        {
            if (_anlageInfo != null)
                _anlageInfo.PropertyChanged -= OnAnlageInfoPropertyChanged;
            _anlageInfo = value;
            if (_anlageInfo != null)
                _anlageInfo.PropertyChanged += OnAnlageInfoPropertyChanged;
            ApplyAnlageInfoToOptions();
        }
    }

    /// <summary>
    /// Project-wide identification fields. Provides ProjektName, Standort, etc.
    /// Set once at startup from the global <see cref="AnlagenInfoViewModel"/>.
    /// </summary>
    public AnlagenInfoViewModel? ProjectInfo { get; set; }

    private void OnAnlageInfoPropertyChanged(object? sender, PropertyChangedEventArgs e)
        => ApplyAnlageInfoToOptions();

    /// <summary>Overrides the shared identification fields in Options with AnlageInfo values.</summary>
    private void ApplyAnlageInfoToOptions()
    {
        if (_anlageInfo == null) return;

        _suppressOptionsForward = true;
        try
        {
            if (!string.IsNullOrWhiteSpace(ProjectInfo?.ProjektName))
                Options.Objekt = ProjectInfo.ProjektName;
            if (!string.IsNullOrWhiteSpace(_anlageInfo.AnlagenNummer))
                Options.Anlagennummer = _anlageInfo.AnlagenNummer;
            if (!string.IsNullOrWhiteSpace(_anlageInfo.AnlagenBezeichnung))
                Options.Anlagenbezeichnung = _anlageInfo.AnlagenBezeichnung;
            if (!string.IsNullOrWhiteSpace(ProjectInfo?.AnlagenStandort))
                Options.Standort = ProjectInfo.AnlagenStandort;
        }
        finally
        {
            _suppressOptionsForward = false;
        }

        Schema?.RebuildFunctionBlocks();
    }

    // ── Dropdown item sources ──

    public string[] WrgTypItems { get; } =
    [
        "Rotationswärmetauscher",
        "Plattenwärmetauscher",
        "Kreislaufverbund"
    ];

    public string[] KuehlartTypItems { get; } =
    [
        "Trocken",
        "Nass"
    ];

    // ── Constructor ──

    public FunctionalDescriptionViewModel()
    {
        // Jede Options-Änderung (Detailfelder, Anlagenzweck) aktualisiert das Dokument.
        Options.PropertyChanged += OnOptionsPropertyChanged;
    }

    private void OnOptionsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_suppressOptionsForward) return;
        // Der Zuluft-Sollwert steht auch im Sequenz-Editor: eine Eingabe hier gilt für beide Stellen.
        if (e.PropertyName is nameof(FunctionalDescriptionOptions.SollZulufttemperaturHeizfall)
                           or nameof(FunctionalDescriptionOptions.SollZulufttemperaturKuehlung))
            Schema?.UebernehmeSollwerteAusDetails();
        // Ebenso der Frost-Grenzwert der Register und die Schalter der Wärmerückgewinnung.
        else if (e.PropertyName is nameof(FunctionalDescriptionOptions.FrostschutzAusloesetemperatur))
            Schema?.UebernehmeFrostgrenzwertAusDetails();
        else if (e.PropertyName is nameof(FunctionalDescriptionOptions.WrgFeuchterueckgewinnung)
                                or nameof(FunctionalDescriptionOptions.WrgSpuelzone)
                                or nameof(FunctionalDescriptionOptions.WrgDrehzahlregelung))
            Schema?.UebernehmeWrgAngabenAusDetails();
        Schema?.RebuildFunctionBlocks();
    }

    // ── Schema-Referenz (Träger des Dokuments) ──

    /// <summary>Reference to the per-Anlage SchemaViewModel, set by AnlageContentVm.</summary>
    public SchemaViewModel? Schema { get; set; }

    // ── Dokument-Kommandos ──

    /// <summary>Kopiert das komplette Dokument (nummerierte Kapitel) in die Zwischenablage.</summary>
    [RelayCommand]
    private void CopyDocument()
    {
        var text = Schema?.BuildFunktionsbeschriebText();
        if (string.IsNullOrWhiteSpace(text))
            return;

        try
        {
            Clipboard.SetText(text);
        }
        catch (Exception)
        {
            // Clipboard may be locked by another process – ignore silently
        }
    }

    /// <summary>Fügt ein eigenes Kapitel ans Dokumentende an und öffnet es zur Bearbeitung.</summary>
    [RelayCommand]
    private void AddChapter()
    {
        if (Schema == null) return;
        var block = Schema.AddManualTextBlock("Neues Kapitel", string.Empty);
        var vm = Schema.FunctionBlocks.FirstOrDefault(b => b.SectionKey == block.SectionKey);
        if (vm != null)
            vm.IsEditing = true;
    }

    // ── AI Generation ──

    [ObservableProperty]
    private string aiUserNotes = string.Empty;

    [ObservableProperty]
    private bool isAiGenerating;

    [ObservableProperty]
    private string? aiStatusMessage;

    [ObservableProperty]
    private int? aiRemainingToday;

    private CancellationTokenSource? _aiCts;

    /// <summary>
    /// Lässt die KI das komplette Dokument ausformulieren. Die Antwort wird
    /// kapitelweise als Override übernommen — landet also im PDF und bleibt
    /// pro Kapitel auf den generierten Stand rücksetzbar.
    /// </summary>
    [RelayCommand]
    private async Task GenerateAiText()
    {
        if (Schema == null) return;

        IsAiGenerating = true;
        AiStatusMessage = null;
        _aiCts = new CancellationTokenSource();

        try
        {
            var chapters = Schema.BuildReportFunctionBlocks();

            var result = await AiDescriptionService.GenerateDocumentAsync(
                Schema,
                Options,
                chapters,
                string.IsNullOrWhiteSpace(AiUserNotes) ? null : AiUserNotes,
                _aiCts.Token);

            if (!result.Success)
            {
                AiStatusMessage = result.ErrorMessage ?? "Unbekannter Fehler";
                return;
            }

            AiRemainingToday = result.Remaining;

            int applied = 0;
            if (result.Chapters is { Count: > 0 })
            {
                foreach (var (sectionKey, text) in result.Chapters)
                {
                    var target = chapters.FirstOrDefault(c => c.SectionKey == sectionKey);
                    if (target == null || string.IsNullOrWhiteSpace(text))
                        continue;

                    if (target.Origin == FunctionTextBlockOrigin.ManuallyAdded)
                        Schema.UpdateManualTextBlock(sectionKey, target.Heading, text.Trim());
                    else
                        Schema.SetTextBlockOverride(new TextBlockOverride
                        {
                            SectionKey = sectionKey,
                            Content    = text.Trim(),
                        });
                    applied++;
                }
                Schema.RebuildFunctionBlocks();
            }

            if (applied > 0)
            {
                AiStatusMessage = result.Remaining.HasValue
                    ? $"KI-Text in {applied} Kapitel übernommen ({result.Remaining} verbleibend heute)"
                    : $"KI-Text in {applied} Kapitel übernommen";
            }
            else if (!string.IsNullOrWhiteSpace(result.Text))
            {
                // Antwort konnte keinem Kapitel zugeordnet werden — nichts verlieren:
                // als eigenes Kapitel ans Dokument anhängen.
                Schema.AddManualTextBlock("KI-Entwurf", result.Text.Trim());
                AiStatusMessage = "KI-Antwort ohne Kapitelstruktur — als eigenes Kapitel «KI-Entwurf» angehängt";
            }
            else
            {
                AiStatusMessage = "Leere KI-Antwort";
            }
        }
        catch (OperationCanceledException)
        {
            AiStatusMessage = "Abgebrochen";
        }
        finally
        {
            IsAiGenerating = false;
            _aiCts?.Dispose();
            _aiCts = null;
        }
    }

    /// <summary>Lässt die KI ein einzelnes Kapitel ausformulieren/verbessern.</summary>
    [RelayCommand]
    private async Task RefineChapter(FunctionBlockViewModel? chapter)
    {
        if (Schema == null || chapter == null || chapter.IsDeactivated) return;

        IsAiGenerating = true;
        AiStatusMessage = null;
        _aiCts = new CancellationTokenSource();

        try
        {
            var result = await AiDescriptionService.GenerateChapterAsync(
                Schema,
                Options,
                chapter.Heading,
                chapter.Content,
                string.IsNullOrWhiteSpace(AiUserNotes) ? null : AiUserNotes,
                _aiCts.Token);

            if (!result.Success || string.IsNullOrWhiteSpace(result.Text))
            {
                AiStatusMessage = result.ErrorMessage ?? "Leere KI-Antwort";
                return;
            }

            AiRemainingToday = result.Remaining;

            if (chapter.IsManual)
                Schema.UpdateManualTextBlock(chapter.SectionKey, chapter.Heading, result.Text.Trim());
            else
            {
                Schema.SetTextBlockOverride(new TextBlockOverride
                {
                    SectionKey = chapter.SectionKey,
                    Content    = result.Text.Trim(),
                });
                Schema.RebuildFunctionBlocks();
            }

            AiStatusMessage = result.Remaining.HasValue
                ? $"Kapitel «{chapter.Heading}» ausformuliert ({result.Remaining} verbleibend heute)"
                : $"Kapitel «{chapter.Heading}» ausformuliert";
        }
        catch (OperationCanceledException)
        {
            AiStatusMessage = "Abgebrochen";
        }
        finally
        {
            IsAiGenerating = false;
            _aiCts?.Dispose();
            _aiCts = null;
        }
    }

    [RelayCommand]
    private void CancelAiGeneration()
    {
        _aiCts?.Cancel();
    }

    // ── Fragen zum Projekt (Q&A mit Anlagen-Kontext) ──

    [ObservableProperty]
    private string projectQuestion = string.Empty;

    [ObservableProperty]
    private string projectAnswer = string.Empty;

    [ObservableProperty]
    private bool isProjectQaGenerating;

    [ObservableProperty]
    private string? projectQaStatusMessage;

    private CancellationTokenSource? _qaCts;

    /// <summary>
    /// Beantwortet eine freie Frage zur Anlage — die KI erhält Projektdaten und
    /// das aktuelle Dokument als Faktengrundlage. Eigener Zustand, damit eine
    /// laufende Dokument-Generierung nicht blockiert wird.
    /// </summary>
    [RelayCommand]
    private async Task AskProjectQuestion()
    {
        if (Schema == null || string.IsNullOrWhiteSpace(ProjectQuestion)) return;

        IsProjectQaGenerating = true;
        ProjectQaStatusMessage = null;
        _qaCts = new CancellationTokenSource();

        try
        {
            var result = await AiDescriptionService.AnswerProjectQuestionAsync(
                Schema,
                Options,
                Schema.BuildReportFunctionBlocks(),
                ProjectQuestion,
                _qaCts.Token);

            if (result.Success && !string.IsNullOrWhiteSpace(result.Text))
            {
                ProjectAnswer = result.Text;
                AiRemainingToday = result.Remaining;
                ProjectQaStatusMessage = result.Remaining.HasValue
                    ? $"Antwort erhalten ({result.Remaining} Anfragen verbleibend heute)"
                    : "Antwort erhalten";
            }
            else
            {
                ProjectQaStatusMessage = result.ErrorMessage ?? "Leere KI-Antwort";
            }
        }
        catch (OperationCanceledException)
        {
            ProjectQaStatusMessage = "Abgebrochen";
        }
        finally
        {
            IsProjectQaGenerating = false;
            _qaCts?.Dispose();
            _qaCts = null;
        }
    }

    [RelayCommand]
    private void CancelProjectQuestion()
    {
        _qaCts?.Cancel();
    }

    [RelayCommand]
    private void CopyProjectAnswer()
    {
        if (string.IsNullOrWhiteSpace(ProjectAnswer)) return;
        try
        {
            Clipboard.SetText(ProjectAnswer);
        }
        catch (Exception ex)
        {
            // CLIPBRD_E_CANT_OPEN: Zwischenablage kann von anderem Prozess belegt sein.
            Serilog.Log.Warning(ex, "Projekt-Antwort konnte nicht in die Zwischenablage kopiert werden");
        }
    }

    /// <summary>Übernimmt die letzte Antwort als eigenes Kapitel ins Dokument.</summary>
    [RelayCommand]
    private void AdoptProjectAnswerAsChapter()
    {
        if (Schema == null || string.IsNullOrWhiteSpace(ProjectAnswer)) return;

        var heading = string.IsNullOrWhiteSpace(ProjectQuestion)
            ? "Ergänzung aus Projekt-Frage"
            : ProjectQuestion.Trim().TrimEnd('?');
        if (heading.Length > 60)
            heading = heading[..60].TrimEnd() + "…";

        Schema.AddManualTextBlock(heading, ProjectAnswer.Trim());
        ProjectQaStatusMessage = "Antwort als eigenes Kapitel übernommen";
    }

    // ── Persistenz (Detailfelder + KI-Notizen; Legacy-Freitext-Migration) ──

    /// <summary>
    /// Persistierter Funktionsbeschrieb-Zustand für <see cref="Persistence.AnlageDto"/>.
    /// Der frühere Freitext wird nicht mehr geschrieben (Text/TextGeschuetzt bleiben leer) —
    /// das Dokument besteht aus generierten Kapiteln + Overrides + manuellen Kapiteln,
    /// die alle im SchemaDto liegen.
    /// </summary>
    public Persistence.FunktionsbeschriebFreitextDto ToFreitextDto() => new()
    {
        KiNotizen    = string.IsNullOrWhiteSpace(AiUserNotes) ? null : AiUserNotes,
        Anlagenzweck = string.IsNullOrWhiteSpace(Options.Anlagenzweck) ? null : Options.Anlagenzweck,

        WrgTypText                       = NullIfEmpty(Options.WrgTyp),
        WrgFeuchterueckgewinnung         = Options.WrgFeuchterueckgewinnung,
        WrgSpuelzone                     = Options.WrgSpuelzone,
        WrgDrehzahlregelung              = Options.WrgDrehzahlregelung,
        VavReferenzraum                  = Options.VavReferenzraum,
        VavBetriebsstufen                = NullIfEmpty(Options.VavBetriebsstufen),
        Heizmedium                       = NullIfEmpty(Options.Heizmedium),
        SollZulufttemperaturHeizfall     = NullIfEmpty(Options.SollZulufttemperaturHeizfall),
        KuehlartTyp                      = NullIfEmpty(Options.KuehlartTyp),
        Kuehlmedium                      = NullIfEmpty(Options.Kuehlmedium),
        SollZulufttemperaturKuehlung     = NullIfEmpty(Options.SollZulufttemperaturKuehlung),
        VavCo2Grenzwert                  = NullIfEmpty(Options.VavCo2Grenzwert),
        FrostschutzAusloesetemperatur    = NullIfEmpty(Options.FrostschutzAusloesetemperatur),
        FrostschutzVerriegelung          = Options.FrostschutzVerriegelung,
        FrostschutzWiederanlaufbedingung = NullIfEmpty(Options.FrostschutzWiederanlaufbedingung),
        BrandfallKlappenSchliessen       = Options.BrandfallKlappenSchliessen,
        BrandfallVentilatorenStoppen     = Options.BrandfallVentilatorenStoppen,
        BrandfallRueckmeldungUeberwachen = Options.BrandfallRueckmeldungUeberwachen,
    };

    private static string? NullIfEmpty(string value)
        => string.IsNullOrWhiteSpace(value) ? null : value;

    /// <summary>
    /// Stellt den persistierten Zustand wieder her (Detailfelder, Anlagenzweck,
    /// KI-Notizen). Ein geschützter Freitext aus Altprojekten wird einmalig als
    /// manuelles Kapitel «Übernommener Freitext» ins Dokument migriert.
    /// </summary>
    public void ApplyFreitextDto(Persistence.FunktionsbeschriebFreitextDto? dto)
    {
        if (dto == null) return;

        AiUserNotes = dto.KiNotizen ?? string.Empty;

        _suppressOptionsForward = true;
        try
        {
            if (!string.IsNullOrWhiteSpace(dto.Anlagenzweck))
                Options.Anlagenzweck = dto.Anlagenzweck;

            if (dto.WrgTypText != null)                       Options.WrgTyp = dto.WrgTypText;
            if (dto.WrgFeuchterueckgewinnung is { } wf)       Options.WrgFeuchterueckgewinnung = wf;
            if (dto.WrgSpuelzone is { } ws)                   Options.WrgSpuelzone = ws;
            if (dto.WrgDrehzahlregelung is { } wd)            Options.WrgDrehzahlregelung = wd;
            if (dto.VavReferenzraum is { } vr)                Options.VavReferenzraum = vr;
            if (dto.VavBetriebsstufen != null)                Options.VavBetriebsstufen = dto.VavBetriebsstufen;
            if (dto.Heizmedium != null)                       Options.Heizmedium = dto.Heizmedium;
            if (dto.SollZulufttemperaturHeizfall != null)     Options.SollZulufttemperaturHeizfall = dto.SollZulufttemperaturHeizfall;
            if (dto.KuehlartTyp != null)                      Options.KuehlartTyp = dto.KuehlartTyp;
            if (dto.Kuehlmedium != null)                      Options.Kuehlmedium = dto.Kuehlmedium;
            if (dto.SollZulufttemperaturKuehlung != null)     Options.SollZulufttemperaturKuehlung = dto.SollZulufttemperaturKuehlung;
            if (dto.VavCo2Grenzwert != null)                  Options.VavCo2Grenzwert = dto.VavCo2Grenzwert;
            if (dto.FrostschutzAusloesetemperatur != null)    Options.FrostschutzAusloesetemperatur = dto.FrostschutzAusloesetemperatur;
            if (dto.FrostschutzVerriegelung is { } fv)        Options.FrostschutzVerriegelung = fv;
            if (dto.FrostschutzWiederanlaufbedingung != null) Options.FrostschutzWiederanlaufbedingung = dto.FrostschutzWiederanlaufbedingung;
            if (dto.BrandfallKlappenSchliessen is { } bk)     Options.BrandfallKlappenSchliessen = bk;
            if (dto.BrandfallVentilatorenStoppen is { } bv)   Options.BrandfallVentilatorenStoppen = bv;
            if (dto.BrandfallRueckmeldungUeberwachen is { } br) Options.BrandfallRueckmeldungUeberwachen = br;
        }
        finally
        {
            _suppressOptionsForward = false;
        }

        // Detailkarten und Sequenz-Editoren zeigen dieselben Angaben: nach dem Laden abgleichen.
        Schema?.GleicheDetailkartenNachLadenAb();

        // Legacy-Migration: geschützter KI-/Handtext aus dem früheren Freitext-Tab
        // wird als manuelles Kapitel übernommen, damit nichts verloren geht.
        // Beim nächsten Speichern liegt er im SchemaDto (ManualTextBlocks) und die
        // Legacy-Felder werden nicht mehr geschrieben.
        if (dto.TextGeschuetzt && !string.IsNullOrWhiteSpace(dto.Text) && Schema != null)
        {
            bool alreadyMigrated = Schema.ManualTextBlocks
                .Any(b => string.Equals(b.Content, dto.Text, StringComparison.Ordinal));
            if (!alreadyMigrated)
                Schema.AddManualTextBlock("Übernommener Freitext", dto.Text);
        }

        Schema?.RebuildFunctionBlocks();
    }
}
