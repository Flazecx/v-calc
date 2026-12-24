using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel for the "Wartungsdokument" tab.
/// Collects project data and selected devices, then delegates document generation
/// to <see cref="MaintenanceDocumentBuilder"/>.
/// </summary>
public partial class MaintenanceDocumentViewModel : ObservableObject
{
    // ── A. Anlagenangaben ─────────────────────────────────────────────────

    // ── Shared anlage identification (set from AnlageContentVm.AnlageInfo) ──

    /// <summary>
    /// Per-Anlage identification fields. When set, non-empty values from this object
    /// take priority over the own fields during document generation.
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
            GenerateDocumentCommand.NotifyCanExecuteChanged();
        }
    }
    private AnlagenInfoViewModel? _projectInfo;

    private void OnProjectInfoPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(CanGenerate));
        GenerateDocumentCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Per-Anlage control-concept definition.
    /// When set, the <see cref="SuggestDevicesFromControlConceptCommand"/> uses it to
    /// automatically pre-select the maintenance-relevant devices.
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
            SuggestDevicesFromControlConceptCommand.NotifyCanExecuteChanged();
        }
    }
    private ControlConceptDefinition? _controlConcept;

    /// <summary>
    /// Per-Anlage central component registry.
    /// Set by <c>AnlageContentVm</c> to the same <see cref="ObservableCollection{T}"/>
    /// instance shared across all document modules of this Anlage.
    /// When set, <see cref="SyncDevicesFromRegistry"/> is called automatically so that
    /// <see cref="AvailableDevices"/> reflects the registry entries flagged
    /// <see cref="PlantComponentEntry.RelevantForWartungsdokument"/> instead of the
    /// static <c>PopulateStandardDevices</c> list.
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
            SyncDevicesFromRegistry(initialAttach: true);
        }
    }
    private ObservableCollection<PlantComponentEntry>? _plantComponentRegistry;

    // True while a bulk registry rebuild is in progress.
    // Intermediate CollectionChanged events are skipped; EndRegistryRebuild() triggers
    // exactly one final sync once the registry is in its completed state.
    private bool _suppressRegistrySync;

    private void OnRegistryCollectionChanged(
        object? sender,
        System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (!_suppressRegistrySync)
            SyncDevicesFromRegistry();
    }

    /// <summary>
    /// Suppresses automatic registry synchronisation during a bulk rebuild operation.
    /// Call <see cref="EndRegistryRebuild"/> after the rebuild completes to perform
    /// exactly one final sync against the completed registry state.
    /// </summary>
    public void BeginRegistryRebuild() => _suppressRegistrySync = true;

    /// <summary>
    /// Ends a rebuild suppression scope and performs exactly one final sync so that
    /// <see cref="AvailableDevices"/> and the change-impact diff are computed from
    /// the pre-rebuild state versus the fully completed registry – not against any
    /// intermediate state produced by individual Clear/Add mutations.
    /// </summary>
    /// <param name="trigger">
    /// Optional trigger describing the user action that caused the rebuild.
    /// Forwarded to the change-impact panel and global notification.
    /// </param>
    public void EndRegistryRebuild(ChangeTrigger? trigger = null)
    {
        _suppressRegistrySync = false;
        SyncDevicesFromRegistry(trigger);
    }

    [ObservableProperty]
    private string wartungsIntervall = "Jährlich";

    /// <summary>
    /// <c>true</c> when the user has manually overridden the automatically suggested
    /// maintenance interval; <c>false</c> when the auto-suggestion is in effect.
    /// When set back to <c>false</c> the effective interval is automatically restored
    /// to the current auto-suggestion.
    /// </summary>
    [ObservableProperty]
    private bool wartungsIntervallIsManual = false;

    /// <summary>
    /// The automatically suggested document-level maintenance interval, derived from
    /// the shortest (most frequent) interval among active registry components.
    /// Defaults to "Jährlich" when no registry is available.
    /// </summary>
    public string WartungsIntervallSuggested => ComputeSuggestedDocumentInterval();

    [ObservableProperty]
    private string verantwortlicheStelle = string.Empty;

    [ObservableProperty]
    private string datumRevisionsstand = string.Empty;

    // ── B. Apparate-Auswahl ───────────────────────────────────────────────

    /// <summary>All available devices for selection (pre-populated with standard types).</summary>
    public ObservableCollection<MaintenanceDeviceSelection> AvailableDevices { get; } = new();

    /// <summary>Currently focused / selected device (for detail panel).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedDevice))]
    [NotifyCanExecuteChangedFor(nameof(RemoveCustomDeviceCommand))]
    private MaintenanceDeviceSelection? selectedDevice;

    /// <summary>True when a device is highlighted in the list (for detail panel visibility).</summary>
    public bool HasSelectedDevice => SelectedDevice is not null;

    // ── D. Vorschau ───────────────────────────────────────────────────────

    [ObservableProperty]
    private string generatedText = string.Empty;

    // ── Validation feedback ───────────────────────────────────────────────

    [ObservableProperty]
    private string validationMessage = string.Empty;

    // ── Constants ─────────────────────────────────────────────────────────

    /// <summary>
    /// Maintenance interval options ordered from shortest (most demanding) to
    /// longest, used both as the dropdown source and to derive the automatic
    /// document-level interval suggestion.
    /// </summary>
    private static readonly string[] WartungsIntervallPriority =
        ["Monatlich", "Quartalsweise", "Halbjährlich", "Jährlich"];

    // ── Dropdown sources ──────────────────────────────────────────────────

    /// <summary>
    /// Ordered list of selectable maintenance intervals exposed to the ComboBox.
    /// The order is shortest (most demanding) to longest.
    /// </summary>
    public string[] WartungsIntervallItems => WartungsIntervallPriority;

    // ── Change-impact panel ───────────────────────────────────────────────

    /// <summary>
    /// Panel that shows which maintenance-relevant components were added or removed
    /// as a consequence of the last registry rebuild.
    /// Updated automatically whenever <see cref="PlantComponentRegistry"/> changes.
    /// </summary>
    public ChangeImpactPanelViewModel ChangeImpactPanel { get; } = new();

    // ── Computed state ────────────────────────────────────────────────────

    /// <summary>True when the minimum required data is present to generate a document.</summary>
    public bool CanGenerate =>
        !string.IsNullOrWhiteSpace(ProjectInfo?.ProjektName) &&
        AvailableDevices.Any(d => d.IsSelected);

    /// <summary>True when a control concept is available to derive device suggestions from.</summary>
    public bool CanSuggestFromControlConcept => _controlConcept is not null;

    // ── Constructor ───────────────────────────────────────────────────────

    private readonly AppNotificationService _notifications;

    public MaintenanceDocumentViewModel() : this(null) { }

    public MaintenanceDocumentViewModel(AppNotificationService? notifications)
    {
        _notifications = notifications ?? AppNotificationService.Instance;

        // Pre-populate with representative standard devices
        PopulateStandardDevices();

        // Keep CanGenerate / command state in sync when any device selection changes
        foreach (var device in AvailableDevices)
            device.PropertyChanged += OnDevicePropertyChanged;

        AvailableDevices.CollectionChanged += (_, _) => OnPropertyChanged(nameof(CanGenerate));

        // Default date
        DatumRevisionsstand = DateTime.Today.ToString("dd.MM.yyyy");
    }

    // ── Projektdatei ────────────────────────────────────────────────

    private static string Tagesdatum() => DateTime.Today.ToString("dd.MM.yyyy");

    private bool _laedt;

    /// <summary>
    /// Kopfangaben für die Projektdatei. Das Datum wird nur gespeichert, wenn es vom Tagesdatum
    /// abweicht – sonst gilt beim nächsten Öffnen wieder das dannzumalige Tagesdatum.
    /// </summary>
    public Persistence.WartungsdokumentDto ToDto() => new()
    {
        WartungsIntervall = WartungsIntervallIsManual ? WartungsIntervall : null,
        WartungsIntervallIsManual = WartungsIntervallIsManual,
        VerantwortlicheStelle = string.IsNullOrWhiteSpace(VerantwortlicheStelle) ? null : VerantwortlicheStelle,
        DatumRevisionsstand = DatumRevisionsstand == Tagesdatum() ? null : DatumRevisionsstand,
        Apparate = AvailableDevices.Select(d => d.EigeneAngaben()).OfType<Persistence.WartungsApparatDto>().ToList()
            is { Count: > 0 } angaben ? angaben : null,
    };

    /// <summary>
    /// Übernimmt die Kopfangaben einer Projektdatei. Ohne Angabe (null, ältere Datei oder neues
    /// Projekt) gelten die Startwerte: vorgeschlagenes Intervall, keine Stelle, Tagesdatum.
    /// </summary>
    public void ApplyDto(Persistence.WartungsdokumentDto? dto)
    {
        _laedt = true;
        try
        {
            var eigenesIntervall = dto is { WartungsIntervallIsManual: true }
                                   && WartungsIntervallItems.Contains(dto.WartungsIntervall);
            WartungsIntervallIsManual = eigenesIntervall;
            WartungsIntervall = eigenesIntervall ? dto!.WartungsIntervall! : ComputeSuggestedDocumentInterval();
            VerantwortlicheStelle = dto?.VerantwortlicheStelle ?? string.Empty;
            DatumRevisionsstand = string.IsNullOrWhiteSpace(dto?.DatumRevisionsstand) ? Tagesdatum() : dto!.DatumRevisionsstand!;

            VergissApparate();
            foreach (var vonHand in AvailableDevices.Where(d => d.VonHand).ToList())
                EntferneApparat(vonHand);

            foreach (var angaben in dto?.Apparate ?? [])
            {
                if (string.IsNullOrEmpty(angaben.Schluessel))
                    FuegeApparatAn(angaben);
                else
                    _angaben[angaben.Schluessel] = angaben;
            }
            foreach (var apparat in AvailableDevices.Where(d => !d.VonHand))
                if (_angaben.TryGetValue(apparat.Schluessel, out var angaben))
                    apparat.Uebernehme(angaben);
        }
        finally
        {
            _laedt = false;
        }
    }

    // ── Commands ──────────────────────────────────────────────────────────

    /// <summary>Generate (or refresh) the maintenance document text.</summary>
    [RelayCommand(CanExecute = nameof(CanGenerate))]
    private void GenerateDocument()
    {
        var selected = AvailableDevices.Where(d => d.IsSelected).ToList();

        // Resolve fields: ProjectInfo/AnlageInfo are the single source of truth.
        var effectiveProjektName     = ProjectInfo?.ProjektName         ?? string.Empty;
        var effectiveAnlagenNummer   = AnlageInfo?.AnlagenNummer        ?? string.Empty;
        var effectiveBezeichnung     = AnlageInfo?.AnlagenBezeichnung   ?? string.Empty;
        var effectiveStandort        = ProjectInfo?.AnlagenStandort     ?? string.Empty;
        var effectiveGebaeudeBereich = AnlageInfo?.GebaeudeBereich      ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(effectiveProjektName) && selected.Count > 0)
        {
            var result = MaintenanceDocumentBuilder.Build(
                effectiveProjektName, effectiveAnlagenNummer, effectiveBezeichnung,
                effectiveStandort, effectiveGebaeudeBereich, WartungsIntervall,
                VerantwortlicheStelle, DatumRevisionsstand,
                selected);

            GeneratedText = result.FullText;
            ValidationMessage = string.Empty;
        }
        else
        {
            ValidationMessage = BuildValidationMessage(selected.Count);
        }
    }

    /// <summary>Reset all inputs and the generated text.</summary>
    [RelayCommand]
    private void ResetForm()
    {
        WartungsIntervallIsManual = false;
        WartungsIntervall = ComputeSuggestedDocumentInterval();
        VerantwortlicheStelle = string.Empty;
        DatumRevisionsstand = DateTime.Today.ToString("dd.MM.yyyy");
        GeneratedText = string.Empty;
        ValidationMessage = string.Empty;

        foreach (var d in AvailableDevices)
            d.IsSelected = false;
    }

    /// <summary>
    /// Resets the document-level maintenance interval back to the automatically
    /// suggested value and clears the manual override flag.
    /// </summary>
    [RelayCommand]
    private void ResetWartungsIntervallToAuto()
    {
        WartungsIntervallIsManual = false;
        WartungsIntervall = ComputeSuggestedDocumentInterval();
    }

    /// <summary>Copy the generated text to the clipboard.</summary>
    [RelayCommand]
    private void CopyText()
    {
        if (string.IsNullOrWhiteSpace(GeneratedText))
            return;
        try
        {
            Clipboard.SetText(GeneratedText);
        }
        catch (Exception)
        {
            // Clipboard may be locked by another process – ignore silently
        }
    }

    /// <summary>Select all devices at once.</summary>
    [RelayCommand]
    private void SelectAllDevices()
    {
        foreach (var d in AvailableDevices)
            d.IsSelected = true;
    }

    /// <summary>Deselect all devices.</summary>
    [RelayCommand]
    private void DeselectAllDevices()
    {
        foreach (var d in AvailableDevices)
            d.IsSelected = false;
    }

    /// <summary>
    /// Pre-selects devices in <see cref="AvailableDevices"/> based on the active
    /// functions and safety configuration of <see cref="ControlConcept"/>.
    /// Devices whose <c>Name</c> appears in the suggestion set are selected;
    /// all other devices are deselected.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanSuggestFromControlConcept))]
    private void SuggestDevicesFromControlConcept()
    {
        if (_controlConcept is null) return;

        var suggested = ControlConceptToMaintenanceSuggestions.SuggestDeviceNames(_controlConcept);

        foreach (var device in AvailableDevices)
            device.IsSelected = suggested.Contains(device.Name);
    }

    /// <summary>Add a new custom device entry to the list.</summary>
    [RelayCommand]
    private void AddCustomDevice()
    {
        SelectedDevice = FuegeApparatAn(new() { Bezeichnung = "Neuer Apparat", Gewaehlt = true });
    }

    /// <summary>Entfernt einen von Hand angefügten Apparat. Apparate der Anlage wählt man ab.</summary>
    [RelayCommand(CanExecute = nameof(CanRemoveCustomDevice))]
    private void RemoveCustomDevice()
    {
        if (SelectedDevice is { VonHand: true } apparat)
            EntferneApparat(apparat);
    }

    private bool CanRemoveCustomDevice() => SelectedDevice is { VonHand: true };

    private MaintenanceDeviceSelection FuegeApparatAn(Persistence.WartungsApparatDto angaben)
    {
        var apparat = new MaintenanceDeviceSelection { Typ = ApparatTyp.Geraet, Name = "Neuer Apparat" };
        apparat.Uebernehme(angaben);
        apparat.PropertyChanged += OnDevicePropertyChanged;
        AvailableDevices.Add(apparat);
        return apparat;
    }

    private void EntferneApparat(MaintenanceDeviceSelection apparat)
    {
        apparat.PropertyChanged -= OnDevicePropertyChanged;
        if (SelectedDevice == apparat) SelectedDevice = null;
        AvailableDevices.Remove(apparat);
        GenerateDocumentCommand.NotifyCanExecuteChanged();
    }

    // ── Angaben zu den Apparaten der Anlage ──

    // Je Schlüssel, was der Anwender eingetragen hat. Die Liste entsteht bei jeder Änderung am
    // Schema neu; ohne diesen Speicher gingen Auswahl und Zusatzangaben dabei verloren.
    private readonly Dictionary<string, Persistence.WartungsApparatDto> _angaben = new(StringComparer.Ordinal);

    /// <summary>
    /// Verwirft die Angaben zu den Apparaten der Anlage – wenn die ganze Kette ersetzt wird und
    /// die Apparatenummern neu vergeben werden. Von Hand angefügte Apparate bleiben.
    /// </summary>
    internal void VergissApparate()
    {
        _angaben.Clear();
        foreach (var apparat in AvailableDevices.Where(d => !d.VonHand))
            apparat.MerkeVorgabe();
    }

    /// <summary>
    /// Bauart der Wärmerückgewinnung; <c>null</c> ohne Wärmerückgewinnung. Sie ist kein Apparat des
    /// Schemas und steht nicht im Bauteilverzeichnis, gehört aber gewartet.
    /// </summary>
    public string? WrgBauart
    {
        get => _wrgBauart;
        set
        {
            if (_wrgBauart == value) return;
            _wrgBauart = value;
            if (!_suppressRegistrySync)
                SyncDevicesFromRegistry(initialAttach: true);
        }
    }
    private string? _wrgBauart;

    private const string WrgSchluessel = "WRG";
    private const string VorgabePraefix = "Vorgabe: ";

    private static string SchluesselVon(PlantComponentEntry e) => e.SchemaApparatId is { } nummer
        ? $"{e.Typ} {nummer}"
        : $"{e.Source}: {e.Name}";

    // ── Internals ─────────────────────────────────────────────────────────

    private void OnDevicePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MaintenanceDeviceSelection.IsSelected))
        {
            OnPropertyChanged(nameof(CanGenerate));
            GenerateDocumentCommand.NotifyCanExecuteChanged();
        }
    }

    private static string BuildValidationMessage(int selectedCount)
    {
        var msgs = new List<string>();
        msgs.Add("Das Dokument kann nicht generiert werden:");
        msgs.Add("  • Projektname darf nicht leer sein.");
        if (selectedCount == 0)
            msgs.Add("  • Mindestens ein Apparat muss ausgewählt sein.");
        return string.Join(Environment.NewLine, msgs);
    }

    /// <summary>
    /// When the user disables the manual override, restore the effective interval
    /// to the current auto-suggestion.
    /// </summary>
    partial void OnWartungsIntervallIsManualChanged(bool value)
    {
        if (!value)
            WartungsIntervall = ComputeSuggestedDocumentInterval();
    }

    /// <summary>
    /// Fires a global notification when the maintenance interval is changed
    /// by the user (manual override or reset to auto).
    /// </summary>
    partial void OnWartungsIntervallChanged(string? oldValue, string newValue)
    {
        // Suppress during initial construction / batch operations and
        // avoid notifying when the value hasn't actually changed.
        if (!_laedt && oldValue is not null && oldValue != newValue)
        {
            _notifications.Show(new AppNotification
            {
                Title    = "Wartungsintervall geändert",
                Lines    = [$"~ {oldValue} → {newValue}"],
                Severity = AppNotificationSeverity.Info,
                Source   = "Wartungsdokument",
            });

            ChangeLogService.Instance.Record("Wartungsintervall", oldValue, newValue, tab: "Wartungsdokument");
        }
    }

    /// <summary>
    /// Derives a document-level maintenance interval suggestion from the active
    /// registry components: the shortest (most frequent) interval among all
    /// active, non-suppressed, Wartungsdokument-relevant entries.
    /// Falls back to "Jährlich" when no relevant component provides a suggestion.
    /// </summary>
    private string ComputeSuggestedDocumentInterval()
    {
        if (_plantComponentRegistry is { Count: > 0 })
        {
            var intervals = _plantComponentRegistry
                .Where(e => e.IsActive && !e.IsSuppressed &&
                            e.RelevantForWartungsdokument &&
                            e.SuggestedMaintenanceInterval != null)
                .Select(e => e.SuggestedMaintenanceInterval!)
                .ToHashSet();

            // Return the shortest (most demanding) interval present.
            foreach (var candidate in WartungsIntervallPriority)
            {
                if (intervals.Contains(candidate))
                    return candidate;
            }
        }

        return "Jährlich";
    }

    /// <summary>
    /// Synchronises <see cref="AvailableDevices"/> with the entries from
    /// <see cref="PlantComponentRegistry"/> that are flagged
    /// <see cref="PlantComponentEntry.RelevantForWartungsdokument"/>.
    /// <para>
    /// This replaces the static <c>PopulateStandardDevices</c> list so that the
    /// Wartungsdokument module reads from the central registry instead of maintaining
    /// a parallel data source.  If the registry is <c>null</c> or empty the method
    /// does nothing – the devices added by <c>PopulateStandardDevices</c> remain as
    /// a fallback.
    /// </para>
    /// <para>
    /// Change-impact entries are computed from the diff between the old and new
    /// set of maintenance-relevant components and pushed to <see cref="ChangeImpactPanel"/>.
    /// </para>
    /// </summary>
    /// <param name="trigger">
    /// Optional trigger describing the user action that caused the registry sync.
    /// Forwarded to the change-impact panel and global notification.
    /// </param>
    private void SyncDevicesFromRegistry(ChangeTrigger? trigger = null, bool initialAttach = false)
    {
        if (_plantComponentRegistry is null)
            return;

        // Attaching an (still) empty registry keeps the static standard device
        // list as fallback. A registry that becomes empty later must still sync,
        // otherwise removing the last entry would leave stale devices behind.
        if (initialAttach && _plantComponentRegistry.Count == 0)
            return;

        var relevant = _plantComponentRegistry
            .Where(e => e.RelevantForWartungsdokument && e.IsActive && !e.IsSuppressed)
            .ToList();

        // Die eingebaute Vorgabeliste gehört zu keiner Anlage: Weicht sie dem Bauteilverzeichnis,
        // ist das keine Änderung, die zu melden wäre.
        var warVorgabeliste = AvailableDevices.Any(d => d.Schluessel.StartsWith(VorgabePraefix, StringComparison.Ordinal));

        // Capture before-state for the change-impact diff.
        var beforeEntries = AvailableDevices
            .Where(d => !d.VonHand && d.Schluessel != WrgSchluessel)
            .Select(d => new PlantComponentEntry { Name = d.Name })
            .ToList();

        // Angaben des Anwenders sichern, bevor die Liste neu entsteht
        foreach (var device in AvailableDevices.Where(d => !d.VonHand))
        {
            if (device.EigeneAngaben() is { } angaben)
                _angaben[device.Schluessel] = angaben;
            else
                _angaben.Remove(device.Schluessel);
        }
        var vonHand = AvailableDevices.Where(d => d.VonHand).ToList();
        var gewaehlt = SelectedDevice;

        // Unsubscribe event handlers from the current entries before clearing.
        foreach (var device in AvailableDevices)
            device.PropertyChanged -= OnDevicePropertyChanged;

        AvailableDevices.Clear();

        var apparate = new List<MaintenanceDeviceSelection>();
        if (WrgBauart is not null)
            apparate.Add(new MaintenanceDeviceSelection
            {
                Schluessel = WrgSchluessel,
                Typ = ApparatTyp.Geraet,
                Name = "Wärmerückgewinnung",
                Bezeichnung = "Wärmerückgewinnung",
                WrgTypBezeichnung = WrgBauart,
                IsSelected = true,
            });

        // Gleiche Namen ohne Apparatenummer (z.B. zwei Auslässe) werden durchgezählt
        var vergeben = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in relevant)
        {
            var schluessel = SchluesselVon(entry);
            for (var i = 2; !vergeben.Add(schluessel); i++)
                schluessel = $"{SchluesselVon(entry)} #{i}";
            apparate.Add(MapEntryToDeviceSelection(entry, schluessel));
        }

        foreach (var device in apparate)
        {
            device.MerkeVorgabe();
            if (_angaben.TryGetValue(device.Schluessel, out var angaben))
                device.Uebernehme(angaben);
        }

        foreach (var device in apparate.Concat(vonHand))
        {
            device.PropertyChanged += OnDevicePropertyChanged;
            AvailableDevices.Add(device);
        }

        SelectedDevice = gewaehlt is null ? null
            : gewaehlt.VonHand ? gewaehlt
            : AvailableDevices.FirstOrDefault(d => d.Schluessel == gewaehlt.Schluessel);
        GenerateDocumentCommand.NotifyCanExecuteChanged();

        // Refresh the auto-suggested interval when the registry changes.
        OnPropertyChanged(nameof(WartungsIntervallSuggested));
        if (!WartungsIntervallIsManual)
            WartungsIntervall = ComputeSuggestedDocumentInterval();

        // Compute and publish maintenance change-impact entries.
        var impacts = PlantComponentDiffService.DiffComponents(beforeEntries, relevant);
        if (impacts.Count > 0 && !warVorgabeliste)
        {
            ChangeImpactPanel.SetEntries(impacts);

            // Fire a global toast so the user sees the effect immediately,
            // regardless of which tab is currently visible.
            _notifications.ShowFromChangeImpact(
                "Wartungsdokument aktualisiert",
                impacts,
                source: "Wartungsdokument");
        }
    }

    /// <summary>
    /// Maps a <see cref="PlantComponentEntry"/> to a <see cref="MaintenanceDeviceSelection"/>.
    /// The resulting device is pre-selected so it appears in the generated document
    /// by default; the user can deselect individual entries as needed.
    /// <para>
    /// <see cref="PlantComponentType.Brandschutzklappe"/> and
    /// <see cref="PlantComponentType.Regelklappe"/> are mapped to
    /// <see cref="ApparatTyp.Mischbox"/> because the existing <c>ApparatTyp</c> enum does not
    /// have dedicated values for fire-protection dampers or control dampers; the
    /// <c>Mischbox</c> bucket is the established fallback used by
    /// <c>PopulateStandardDevices</c> for both of these component types.
    /// </para>
    /// </summary>
    private static MaintenanceDeviceSelection MapEntryToDeviceSelection(PlantComponentEntry entry, string schluessel)
    {
        var apparatTyp = entry.Typ switch
        {
            PlantComponentType.Ventilator           => ApparatTyp.Ventilator,
            PlantComponentType.Filter               => ApparatTyp.Filter,
            PlantComponentType.Waermerueckgewinnung => ApparatTyp.Geraet,
            PlantComponentType.Lufterhitzer         => ApparatTyp.Lufterhitzer,
            PlantComponentType.Luftkuehler          => ApparatTyp.Luftkuehler,
            PlantComponentType.Befeuchter           => ApparatTyp.Befeuchter,
            PlantComponentType.Tropfenabscheider    => ApparatTyp.Tropfenabscheider,
            PlantComponentType.Schalldaempfer       => ApparatTyp.Schalldaempfer,
            PlantComponentType.Regenhut             => ApparatTyp.Regenhut,
            PlantComponentType.Brandschutzklappe    => ApparatTyp.Mischbox,
            PlantComponentType.Regelklappe          => ApparatTyp.Mischbox,
            _                                       => ApparatTyp.Geraet,
        };

        return new MaintenanceDeviceSelection
        {
            Schluessel         = schluessel,
            Typ                = apparatTyp,
            Name               = entry.Name,
            Bezeichnung        = entry.Bezeichnung,
            Medium             = entry.Luftstrang ?? string.Empty,
            IsSelected         = true,
            BrandschutzRelevant = entry.Typ == PlantComponentType.Brandschutzklappe,
        };
    }

    private void PopulateStandardDevices()
    {
        Add(ApparatTyp.Ventilator,        "Zuluftventilator",       "ZUL");
        Add(ApparatTyp.Ventilator,        "Abluftventilator",       "ABL");
        Add(ApparatTyp.Filter,            "Zuluftfilter",           "ZUL");
        Add(ApparatTyp.Filter,            "Abluftfilter",           "ABL");
        Add(ApparatTyp.Schalldaempfer,    "Schalldämpfer ZUL",      "ZUL");
        Add(ApparatTyp.Schalldaempfer,    "Schalldämpfer ABL",      "ABL");
        Add(ApparatTyp.Geraet,            "Wärmerückgewinnung",     "ZUL/ABL");
        Add(ApparatTyp.Lufterhitzer,      "Lufterhitzer",           "ZUL");
        Add(ApparatTyp.Luftkuehler,       "Luftkühler",             "ZUL");
        Add(ApparatTyp.Befeuchter,        "Befeuchter",             "ZUL");
        Add(ApparatTyp.Tropfenabscheider, "Tropfenabscheider",      "ZUL");
        Add(ApparatTyp.Mischbox,          "Brandschutzklappe",      "ZUL",  brandschutz: true);
        Add(ApparatTyp.Mischbox,          "Regelklappe",            "ZUL");
    }

    private void Add(
        ApparatTyp typ,
        string name,
        string medium,
        bool brandschutz = false)
    {
        var apparat = new MaintenanceDeviceSelection
        {
            Schluessel = VorgabePraefix + name,
            Typ = typ,
            Name = name,
            Medium = medium,
            BrandschutzRelevant = brandschutz
        };
        apparat.MerkeVorgabe();
        AvailableDevices.Add(apparat);
    }
}
