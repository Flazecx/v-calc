using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text;
using System.Windows;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel for the "Inbetriebnahme" (commissioning) tab.
/// Manages Soll/Ist measurement points and generates a printable protocol.
/// Measurement data is stored separately from the planning data and is project-related.
/// </summary>
public partial class InbetriebnahmeViewModel : ObservableObject
{
    // ── A. Projektangaben ─────────────────────────────────────────────────

    [ObservableProperty]
    private string pruefer = string.Empty;

    [ObservableProperty]
    private string datumMessung = string.Empty;

    [ObservableProperty]
    private string auftragNummer = string.Empty;

    // ── Shared anlage identification (set from AnlageContentVm.AnlageInfo) ──

    /// <summary>
    /// Per-Anlage identification fields. When set, non-empty values from this object
    /// take priority over the own fields during protocol generation.
    /// </summary>
    public AnlageInfoVm? AnlageInfo { get; set; }

    /// <summary>
    /// Project-wide identification fields. Provides ProjektName, Standort, etc.
    /// Set once at startup from the global <see cref="AnlagenInfoViewModel"/>.
    /// Subscribes to PropertyChanged so that CanGenerate stays in sync.
    /// </summary>
    public AnlagenInfoViewModel? ProjectInfo
    {
        get => _projectInfo;
        set
        {
            if (_projectInfo != null)
                _projectInfo.PropertyChanged -= OnProjectInfoPropertyChanged;
            _projectInfo = value;
            if (_projectInfo != null)
                _projectInfo.PropertyChanged += OnProjectInfoPropertyChanged;
            OnPropertyChanged(nameof(ProjectInfo));
            OnPropertyChanged(nameof(CanGenerate));
            GenerateProtokollCommand.NotifyCanExecuteChanged();
        }
    }
    private AnlagenInfoViewModel? _projectInfo;

    private void OnProjectInfoPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(CanGenerate));
        GenerateProtokollCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Per-Anlage control-concept definition.
    /// When set, the <see cref="SuggestMesspunkteFromControlConceptCommand"/> uses it to
    /// automatically generate relevant commissioning measurement points.
    /// Updated by <c>AnlageContentVm</c> whenever the schema's derived concept changes.
    /// </summary>
    public ControlConceptDefinition? ControlConcept
    {
        get => _controlConcept;
        set
        {
            _controlConcept = value;
            OnPropertyChanged(nameof(ControlConcept));
            OnPropertyChanged(nameof(CanSuggestFromControlConcept));
            SuggestMesspunkteFromControlConceptCommand.NotifyCanExecuteChanged();
        }
    }
    private ControlConceptDefinition? _controlConcept;

    /// <summary>
    /// Per-Anlage central component registry.
    /// Set by <c>AnlageContentVm</c> to the same <see cref="ObservableCollection{T}"/>
    /// instance shared across all document modules of this Anlage.
    /// The VM subscribes to <c>CollectionChanged</c> so that <see cref="CanSuggestFromRegistry"/>
    /// stays accurate when the registry is updated (e.g. after a schema change).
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
            OnPropertyChanged(nameof(PlantComponentRegistry));
            OnPropertyChanged(nameof(CanSuggestFromRegistry));
            SuggestMesspunkteFromRegistryCommand.NotifyCanExecuteChanged();
        }
    }
    private ObservableCollection<PlantComponentEntry>? _plantComponentRegistry;

    // True while a bulk registry rebuild is in progress.
    private bool _suppressRegistrySync;

    private void OnRegistryCollectionChanged(
        object? sender,
        System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (_suppressRegistrySync) return;
        OnPropertyChanged(nameof(CanSuggestFromRegistry));
        SuggestMesspunkteFromRegistryCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Suppresses intermediate CollectionChanged reactions during a bulk rebuild.
    /// Call <see cref="EndRegistryRebuild"/> after the rebuild completes.
    /// </summary>
    public void BeginRegistryRebuild() => _suppressRegistrySync = true;

    /// <summary>
    /// Ends a rebuild suppression scope and fires a single final update so that
    /// <see cref="CanSuggestFromRegistry"/> reflects the completed registry state.
    /// </summary>
    public void EndRegistryRebuild()
    {
        _suppressRegistrySync = false;
        OnPropertyChanged(nameof(CanSuggestFromRegistry));
        SuggestMesspunkteFromRegistryCommand.NotifyCanExecuteChanged();
    }

    // ── B. Messpunkte ─────────────────────────────────────────────────────

    public ObservableCollection<InbetriebnahmeMesspunkt> Messpunkte { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedMesspunkt))]
    private InbetriebnahmeMesspunkt? selectedMesspunkt;

    public bool HasSelectedMesspunkt => SelectedMesspunkt is not null;

    // ── C. Mängelliste ────────────────────────────────────────────────────

    [ObservableProperty]
    private string maengelListe = string.Empty;

    // ── D. Protokoll-Vorschau ─────────────────────────────────────────────

    [ObservableProperty]
    private string generatedProtokoll = string.Empty;

    // ── Validation ────────────────────────────────────────────────────────

    [ObservableProperty]
    private string validationMessage = string.Empty;

    // ── Dropdown sources ──────────────────────────────────────────────────

    public string[] EinheitItems { get; } =
    [
        "m³/h", "l/s", "Pa", "W", "kW", "°C", "%", "dB(A)", "rpm", "m/s", "V", "A", "Hz", "–"
    ];

    public MesspunktStatus[] StatusItems { get; } =
    [
        MesspunktStatus.Offen,
        MesspunktStatus.InOrdnung,
        MesspunktStatus.Abweichung,
        MesspunktStatus.Mangel
    ];

    // ── Computed ──────────────────────────────────────────────────────────

    public bool CanGenerate =>
        !string.IsNullOrWhiteSpace(ProjectInfo?.ProjektName)
        && Messpunkte.Count > 0;

    /// <summary>True when a control concept is available to derive measurement-point suggestions from.</summary>
    public bool CanSuggestFromControlConcept => _controlConcept is not null;

    /// <summary>
    /// True when the central component registry contains at least one entry that is
    /// flagged as relevant for the Inbetriebnahme module.
    /// </summary>
    public bool CanSuggestFromRegistry =>
        _plantComponentRegistry is not null &&
        _plantComponentRegistry.Any(e => e.RelevantForInbetriebnahme && e.IsActive && !e.IsSuppressed);

    public int AnzahlInOrdnung    => Messpunkte.Count(m => m.Status == MesspunktStatus.InOrdnung);
    public int AnzahlAbweichungen => Messpunkte.Count(m => m.Status == MesspunktStatus.Abweichung);
    public int AnzahlMaengel      => Messpunkte.Count(m => m.Status == MesspunktStatus.Mangel);

    // ── Constructor ───────────────────────────────────────────────────────

    public InbetriebnahmeViewModel()
    {
        DatumMessung = DateTime.Today.ToString("dd.MM.yyyy");
        Messpunkte.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(CanGenerate));
            GenerateProtokollCommand.NotifyCanExecuteChanged();
            RefreshSummary();
        };
    }

    // ── Commands ──────────────────────────────────────────────────────────

    /// <summary>Add a new empty measurement point row.</summary>
    [RelayCommand]
    private void AddMesspunkt()
    {
        var mp = new InbetriebnahmeMesspunkt
        {
            Nr = Messpunkte.Count + 1,
            Einheit = "m³/h"
        };
        mp.PropertyChanged += (_, _) => RefreshSummary();
        Messpunkte.Add(mp);
        SelectedMesspunkt = mp;
    }

    /// <summary>Remove the currently selected measurement point.</summary>
    [RelayCommand(CanExecute = nameof(HasSelectedMesspunkt))]
    private void RemoveMesspunkt()
    {
        if (SelectedMesspunkt is null) return;
        Messpunkte.Remove(SelectedMesspunkt);
        RenumberMesspunkte();
        SelectedMesspunkt = null;
    }

    /// <summary>
    /// Populates <see cref="Messpunkte"/> with suggested measurement points derived from
    /// <see cref="ControlConcept"/>.  Any existing entries are replaced so that the list
    /// always reflects the current control concept without duplicates.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanSuggestFromControlConcept))]
    private void SuggestMesspunkteFromControlConcept()
    {
        if (_controlConcept is null) return;

        var suggested = ControlConceptToCommissioningSuggestions.SuggestMesspunkte(_controlConcept);

        Messpunkte.Clear();
        foreach (var mp in suggested)
        {
            mp.PropertyChanged += (_, _) => RefreshSummary();
            Messpunkte.Add(mp);
        }
    }

    /// <summary>
    /// Populates <see cref="Messpunkte"/> with measurement points derived from the
    /// central component registry.  All existing entries are replaced.
    /// <para>
    /// Each registry entry flagged <see cref="PlantComponentEntry.RelevantForInbetriebnahme"/>
    /// produces one <see cref="InbetriebnahmeMesspunkt"/> with a pre-filled
    /// <c>Bezeichnung</c>, <c>MesspunktOrt</c> and a type-appropriate default
    /// <c>Einheit</c>.  The user can adjust any field afterwards.
    /// </para>
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanSuggestFromRegistry))]
    private void SuggestMesspunkteFromRegistry()
    {
        if (_plantComponentRegistry is null) return;

        var relevant = _plantComponentRegistry
            .Where(e => e.RelevantForInbetriebnahme && e.IsActive && !e.IsSuppressed)
            .ToList();

        Messpunkte.Clear();
        int nr = 1;
        foreach (var entry in relevant)
        {
            var mp = new InbetriebnahmeMesspunkt
            {
                Nr           = nr++,
                Bezeichnung  = entry.Name,
                MesspunktOrt = entry.Name,
                Einheit      = GuessEinheit(entry.Typ),
            };
            mp.PropertyChanged += (_, _) => RefreshSummary();
            Messpunkte.Add(mp);
        }
    }

    /// <summary>Generate (or refresh) the commissioning protocol text.</summary>
    [RelayCommand(CanExecute = nameof(CanGenerate))]
    private void GenerateProtokoll()
    {
        var effectiveProjektName = ProjectInfo?.ProjektName ?? string.Empty;

        if (string.IsNullOrWhiteSpace(effectiveProjektName))
        {
            ValidationMessage = "Projektname darf nicht leer sein.";
            return;
        }
        ValidationMessage = string.Empty;
        GeneratedProtokoll = BuildProtokollText();
    }

    /// <summary>Reset all inputs and clear the protocol.</summary>
    [RelayCommand]
    private void ResetForm()
    {
        Pruefer = string.Empty;
        DatumMessung = DateTime.Today.ToString("dd.MM.yyyy");
        AuftragNummer = string.Empty;
        MaengelListe = string.Empty;
        GeneratedProtokoll = string.Empty;
        ValidationMessage = string.Empty;
        Messpunkte.Clear();
    }

    /// <summary>Copy the generated protocol text to the clipboard.</summary>
    [RelayCommand]
    private void CopyProtokoll()
    {
        if (string.IsNullOrWhiteSpace(GeneratedProtokoll)) return;
        try { Clipboard.SetText(GeneratedProtokoll); }
        catch (Exception) { /* clipboard locked – ignore */ }
    }

    // ── Internals ─────────────────────────────────────────────────────────

    private void RefreshSummary()
    {
        OnPropertyChanged(nameof(AnzahlInOrdnung));
        OnPropertyChanged(nameof(AnzahlAbweichungen));
        OnPropertyChanged(nameof(AnzahlMaengel));
        OnPropertyChanged(nameof(CanGenerate));
        GenerateProtokollCommand.NotifyCanExecuteChanged();
    }

    private void RenumberMesspunkte()
    {
        for (int i = 0; i < Messpunkte.Count; i++)
            Messpunkte[i].Nr = i + 1;
    }

    /// <summary>
    /// Returns a sensible default measurement unit for a given component type.
    /// </summary>
    private static string GuessEinheit(PlantComponentType typ) => typ switch
    {
        PlantComponentType.Ventilator           => "m³/h",
        PlantComponentType.Lufterhitzer         => "°C",
        PlantComponentType.Luftkuehler          => "°C",
        PlantComponentType.Befeuchter           => "%",
        PlantComponentType.Filter               => "Pa",
        PlantComponentType.Waermerueckgewinnung => "%",
        PlantComponentType.Druckfuehler         => "Pa",
        PlantComponentType.Temperaturfuehler    => "°C",
        _                                       => "–",
    };

    private string BuildProtokollText()
    {
        // Resolve fields: ProjectInfo/AnlageInfo are the single source of truth.
        var effectiveProjektName     = ProjectInfo?.ProjektName         ?? string.Empty;
        var effectiveAnlagenNummer   = AnlageInfo?.AnlagenNummer        ?? string.Empty;
        var effectiveBezeichnung     = AnlageInfo?.AnlagenBezeichnung   ?? string.Empty;
        var effectiveStandort        = ProjectInfo?.AnlagenStandort     ?? string.Empty;

        var sb = new StringBuilder();

        sb.AppendLine("═══════════════════════════════════════════════════════════════");
        sb.AppendLine("  INBETRIEBNAHME- UND MESSPROTOKOLL");
        sb.AppendLine("═══════════════════════════════════════════════════════════════");
        sb.AppendLine();
        sb.AppendLine("A  PROJEKTANGABEN");
        sb.AppendLine("───────────────────────────────────────────────────────────────");
        AppendField(sb, "Projekt",             effectiveProjektName);
        AppendField(sb, "Anlagennummer",        effectiveAnlagenNummer);
        AppendField(sb, "Anlagenbezeichnung",   effectiveBezeichnung);
        AppendField(sb, "Standort",             effectiveStandort);
        AppendField(sb, "Auftrag-Nr.",          AuftragNummer);
        AppendField(sb, "Prüfer / Monteur",     Pruefer);
        AppendField(sb, "Datum der Messung",    DatumMessung);
        sb.AppendLine();

        sb.AppendLine("B  MESSWERTE – SOLL / IST VERGLEICH");
        sb.AppendLine("───────────────────────────────────────────────────────────────");

        if (Messpunkte.Count == 0)
        {
            sb.AppendLine("  (keine Messpunkte erfasst)");
        }
        else
        {
            // Header
            sb.AppendLine(
                $"  {"Nr",-4} {"Bezeichnung",-28} {"Ort",-18} {"Einheit",-8} {"Soll",-10} {"Ist",-10} {"Einreg.",-10} {"Status",-14} {"Bemerkung"}");
            sb.AppendLine(new string('─', 120));

            foreach (var mp in Messpunkte)
            {
                sb.AppendLine(
                    $"  {mp.Nr,-4} {Truncate(mp.Bezeichnung, 28),-28} {Truncate(mp.MesspunktOrt, 18),-18} " +
                    $"{mp.Einheit,-8} {mp.SollWert,-10} {mp.IstWert,-10} {mp.EinreguliertWert,-10} " +
                    $"{mp.AbweichungText,-14} {mp.Bemerkung}");
            }
        }

        sb.AppendLine();

        // Summary
        sb.AppendLine("C  ZUSAMMENFASSUNG");
        sb.AppendLine("───────────────────────────────────────────────────────────────");
        sb.AppendLine($"  Messpunkte gesamt:   {Messpunkte.Count}");
        sb.AppendLine($"  ✓ In Ordnung:        {AnzahlInOrdnung}");
        sb.AppendLine($"  ⚠ Abweichungen:      {AnzahlAbweichungen}");
        sb.AppendLine($"  ✗ Mängel:            {AnzahlMaengel}");
        sb.AppendLine();

        // Abweichungen detail
        var abweichungen = Messpunkte
            .Where(m => m.Status is MesspunktStatus.Abweichung or MesspunktStatus.Mangel)
            .ToList();

        if (abweichungen.Count > 0)
        {
            sb.AppendLine("D  ABWEICHUNGEN / MÄNGEL");
            sb.AppendLine("───────────────────────────────────────────────────────────────");
            foreach (var mp in abweichungen)
            {
                // Abweichung von Ist und – wo eingetragen – vom einregulierten Wert gegenüber Soll
                var istText = mp.AbweichungAlsText(mp.IstWert);
                var einregText = mp.AbweichungAlsText(mp.EinreguliertWert);
                sb.AppendLine($"  Nr. {mp.Nr}: {mp.Bezeichnung}");
                var zeile = $"    Soll: {mp.SollWert} {mp.Einheit}  |  Ist: {mp.IstWert} {mp.Einheit}"
                            + (istText.Length > 0 ? $" ({istText})" : string.Empty);
                if (!string.IsNullOrWhiteSpace(mp.EinreguliertWert))
                    zeile += $"  |  Einreguliert: {mp.EinreguliertWert} {mp.Einheit}"
                             + (einregText.Length > 0 ? $" ({einregText})" : string.Empty);
                sb.AppendLine(zeile);
                if (!string.IsNullOrWhiteSpace(mp.Bemerkung))
                    sb.AppendLine($"    Bemerkung: {mp.Bemerkung}");
                sb.AppendLine();
            }
        }

        // Mängelliste
        if (!string.IsNullOrWhiteSpace(MaengelListe))
        {
            sb.AppendLine("E  RESTPUNKTE / MÄNGELLISTE");
            sb.AppendLine("───────────────────────────────────────────────────────────────");
            foreach (var line in MaengelListe.Split('\n'))
                sb.AppendLine("  " + line.TrimEnd());
            sb.AppendLine();
        }

        sb.AppendLine("═══════════════════════════════════════════════════════════════");
        sb.AppendLine($"  Erstellt: {DateTime.Now:dd.MM.yyyy HH:mm}");
        sb.AppendLine("═══════════════════════════════════════════════════════════════");

        return sb.ToString();
    }

    private static void AppendField(StringBuilder sb, string label, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            sb.AppendLine($"  {label + ":",-22} {value}");
    }

    private static string Truncate(string s, int max) =>
        s.Length > max ? s[..(max - 1)] + "…" : s;
}
