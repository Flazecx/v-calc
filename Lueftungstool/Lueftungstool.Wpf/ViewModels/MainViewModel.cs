using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Config;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Infrastructure;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Views;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using System.Text.Json;
using System.IO;
using Lueftungstool.Wpf.Dialogs;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels.FloorPlan;
using Lueftungstool.Wpf.ViewModels.QuickSearch;
using Lueftungstool.Wpf.ViewModels.Reporting;
using Serilog;

using WindowHelper = Lueftungstool.Wpf.Utilities.WindowHelper;

namespace Lueftungstool.Wpf.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private bool _suppressRecalc;

    private readonly IDialogService _dialogService;
    private readonly IProjectService _projectService;
    private readonly IAutosaveService _autosaveService;
    private readonly ProjectLockService _projectLock;
    private readonly AnlageModuleFactory _anlageModuleFactory;

    private string? _currentProjectPathWert;

    /// <summary>Pfad der Projektdatei; leer, solange das Projekt nicht gespeichert ist.</summary>
    private string? _currentProjectPath
    {
        get => _currentProjectPathWert;
        set
        {
            _currentProjectPathWert = value;
            // Die Dateidialoge schlagen die Standardverzeichnisse nur vor, solange es keinen Ort gibt.
            StartOrdner.ProjektPfad = value;
        }
    }

    // Schema proxies the currently selected anlage's SchemaViewModel
    private SchemaViewModel _currentSchema = null!;
    public SchemaViewModel Schema => _currentSchema;

    // Event handler references for schema re-wiring when anlage changes
    private PropertyChangedEventHandler? _schemaInputHandler;
    private PropertyChangedEventHandler? _schemaUseWinterHandler;
    private AnlageViewModel? _hookedAnlage;

    private static readonly HashSet<string> SchemaInputProps = new()
    {
        nameof(SchemaViewModel.WrgEnabled),
        nameof(SchemaViewModel.SelectedWrgTyp),
        nameof(SchemaViewModel.WrgEpsT_text),
        nameof(SchemaViewModel.WrgEpsX_text),
        nameof(SchemaViewModel.FrostschutzEnabled),
        nameof(SchemaViewModel.FrostLimit_C_text),
    };

    [RelayCommand]
    private void Exit()
    {
        if (!SchliessenErlaubt()) return;
        Application.Current.Shutdown();
    }

    // ── Ungespeicherte Änderungen ──────────────────────────────
    private readonly ProjektAenderungsWaechter _aenderungen = new();

    // Die Rückfrage ist beantwortet und das Programm wird beendet: nicht ein zweites Mal fragen,
    // wenn danach das Hauptfenster schliesst.
    private bool _beendenBestaetigt;

    /// <summary>
    /// Vor dem Beenden und vor dem Schliessen des Hauptfensters: fragt nach, wenn das Projekt
    /// ungespeicherte Änderungen enthält.
    /// </summary>
    /// <returns>False, wenn der Anwender beim Projekt bleiben will.</returns>
    public bool SchliessenErlaubt()
    {
        if (_beendenBestaetigt) return true;
        if (!UngespeicherteAenderungenKlaeren()) return false;
        _beendenBestaetigt = true;
        return true;
    }

    /// <summary>
    /// Das Beenden kam nach beantworteter Rückfrage doch nicht zustande; beim nächsten Versuch
    /// wird wieder gefragt.
    /// </summary>
    public void SchliessenWiderrufen() => _beendenBestaetigt = false;

    /// <summary>
    /// Windows meldet ab oder fährt herunter: Ungespeicherte Änderungen werden ohne Rückfrage
    /// gesichert. Gelingt es, fragt auch das schliessende Fenster nicht mehr.
    /// </summary>
    /// <returns><c>true</c>, wenn eine Sicherung liegt, die das Beenden überdauern muss.</returns>
    public bool SichereVorSitzungsende()
    {
        try
        {
            if (_beendenBestaetigt || !_aenderungen.HatAenderungen(AktuellesAbbild()))
                return false;

            if (!_autosaveService.SichereJetzt(ProjectSerializer.ToJson(BuildProjectDto())))
                return false;

            _beendenBestaetigt = true;
            Log.Information("Sitzungsende: ungespeicherte Änderungen gesichert");
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Sitzungsende: ungespeicherte Änderungen konnten nicht gesichert werden");
            return false;
        }
    }

    private string AktuellesAbbild() => ProjectSerializer.Fingerabdruck(BuildProjectDto());

    /// <summary>Der jetzige Projektstand gilt als gespeichert (nach Laden, neuem Projekt, Start).</summary>
    private void MerkeGespeichertenStand()
    {
        try
        {
            _aenderungen.MerkeGespeichert(AktuellesAbbild());
        }
        catch (Exception ex)
        {
            // Ohne Vergleichsstand wird beim Schliessen gefragt – lieber einmal zu viel.
            Log.Warning(ex, "Projektstand für den Änderungsvergleich konnte nicht bestimmt werden");
            _aenderungen.MerkeUngespeichert();
        }
    }

    /// <summary>
    /// Bevor das Projekt ersetzt oder das Programm beendet wird: Bei ungespeicherten Änderungen
    /// wählt der Anwender «Speichern», «Nicht speichern» oder «Abbrechen».
    /// </summary>
    /// <returns>True, wenn fortgefahren werden darf.</returns>
    private bool UngespeicherteAenderungenKlaeren()
        => _aenderungen.DarfFortfahren(
            AktuellesAbbild,
            () => _dialogService.ShowSaveChangesPrompt(
                "Das Projekt enthält Änderungen, die noch nicht gespeichert sind.\n\n" +
                "Sollen sie gespeichert werden? «Nicht speichern» verwirft die Änderungen.",
                "Ungespeicherte Änderungen"),
            SpeichereProjektSofort);

    // ── Hilfe ────────────────────────────────────────────────────────────────
    private const string HelpUrl = "https://v-calc.ch";
    private const string SupportUrl = "https://github.com/Flazecx/v-calc/issues";

    /// <summary>Öffnet die Seite, auf der man Fehler meldet und Fragen stellt.</summary>
    [RelayCommand]
    private void OpenSupport()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = SupportUrl,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Support-Seite konnte nicht geöffnet werden");
            _dialogService.ShowInfo($"Fehler melden und Fragen stellen:\n{SupportUrl}", "Support");
        }
    }

    [RelayCommand]
    private void OpenOnlineHelp()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = HelpUrl,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Online-Hilfe konnte nicht geöffnet werden");
            _dialogService.ShowWarning($"Die Hilfeseite konnte nicht geöffnet werden.\n{HelpUrl}", "Hilfe");
        }
    }

    [RelayCommand]
    private void ShowAbout()
    {
        var version = GetType().Assembly.GetName().Version;
        _dialogService.ShowInfo(
            $"v-calc — Lüftungsberechnungsprogramm\n" +
            $"Version {version?.Major}.{version?.Minor}.{version?.Build}\n\n" +
            $"Web: {HelpUrl}\n\n" +
            "Freie Software unter der GNU General Public License, Version 3 oder später.\n" +
            "Ohne jede Gewährleistung; Berechnungsergebnisse sind fachlich zu prüfen.",
            "Über v-calc");
    }

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => Schema.UndoCommand.Execute(null);
    private bool CanUndo() => AnlageImBlick && Schema.UndoCommand.CanExecute(null);

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => Schema.RedoCommand.Execute(null);
    private bool CanRedo() => AnlageImBlick && Schema.RedoCommand.CanExecute(null);

    // Der Verlauf gehört zur Anlage. Im Projektbereich nähme «Rückgängig» sonst etwas zurück,
    // das man gerade nicht sieht.
    private bool AnlageImBlick => SelectedTopLevelTab is AnlageContentVm;

    private const string UmkehrbareSchritte =
        "Umkehrbar sind das Löschen eines Apparats im Schema und das Verschieben eines Punkts im h-x-Diagramm.";

    /// <summary>Hinweis der Schaltfläche «Rückgängig»: nennt den Schritt, den sie zurücknimmt.</summary>
    public string UndoHinweis => AnlageImBlick && Schema.UndoBeschreibung is { } schritt
        ? $"Rückgängig (Ctrl+Z): {schritt}"
        : $"Rückgängig (Ctrl+Z)\n{UmkehrbareSchritte}";

    /// <summary>Hinweis der Schaltfläche «Wiederholen»: nennt den Schritt, den sie wieder herstellt.</summary>
    public string RedoHinweis => AnlageImBlick && Schema.RedoBeschreibung is { } schritt
        ? $"Wiederholen (Ctrl+Y): {schritt}"
        : $"Wiederholen (Ctrl+Y)\n{UmkehrbareSchritte}";

    private void VerlaufHatSichGeaendert(object? sender, EventArgs e)
    {
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(UndoHinweis));
        OnPropertyChanged(nameof(RedoHinweis));
    }
    public AnlagenInfoViewModel AnlagenInfo { get; } = new();
    public TemperaturenViewModel Temperaturen { get; } = new();

    /// <summary>Display name of the currently active anlage for schema-related tabs.</summary>
    public string CurrentAnlageName => Anlagenauslegung.SelectedAnlage?.Name ?? "—";
    private readonly Debouncer _debouncer;

    public RoomsViewModel Rooms { get; } = new();
    public SystemSizingViewModel Anlagenauslegung { get; }
    public ApparateBibliothekViewModel ApparateBibliothek { get; } = new();
    public ObservableCollection<NutzungsdatenRowViewModel> Nutzungsdaten { get; } = new();
    public ObservableCollection<ProjectRegistryItem> RecentProjects { get; } = new();

    [ObservableProperty] private ProjectRegistryItem? selectedRecentProject;

    /// <summary>Mitgelieferte Beispielprojekte (Dashboard-Karte).</summary>
    public IReadOnlyList<SampleProject> SampleProjects { get; } = SampleProjectLocator.FindSamples();

    public bool HasSampleProjects => SampleProjects.Count > 0;

    [RelayCommand]
    private void OpenSampleProject(SampleProject? sample)
    {
        if (sample is null) return;
        try
        {
            // Arbeitskopie in Dokumente\v-calc\Beispiele — Original bleibt unberührt.
            var copy = SampleProjectLocator.PrepareWorkingCopy(sample);
            LoadProjectFromPath(copy);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Beispielprojekt konnte nicht geöffnet werden: {Sample}", sample.Path);
            _dialogService.ShowError($"Beispielprojekt konnte nicht geöffnet werden:\n{ex.Message}", "Beispielprojekt");
        }
    }

    public DashboardViewModel Dashboard { get; } = new();

    /// <summary>Globale Schnellsuche / Befehlspalette (Ctrl+K). Im Konstruktor verdrahtet.</summary>
    public QuickSearchViewModel QuickSearch { get; }
    /// <summary>ViewModel for the "Thermische Behaglichkeit" tab.</summary>
    public ThermalComfortViewModel ThermalComfort { get; } = new();
    /// <summary>ViewModel for the "WRG-Analyse" tab.</summary>
    public WrgAnalysisViewModel WrgAnalysis { get; } = new();

    /// <summary>
    /// Global toast-notification service shared by all Anlage modules.
    /// Bound to the toast-host overlay in <c>MainWindow.xaml</c>.
    /// </summary>
    public AppNotificationService Notifications { get; }

    /// <summary>
    /// ViewModel for the global Notification Center flyout.
    /// </summary>
    public NotificationCenterViewModel NotificationCenter { get; }

    /// <summary>
    /// ViewModel für das projektbezogene Änderungsprotokoll (Issue #432),
    /// gebunden an das Icon neben der Glocke.
    /// </summary>
    public ChangeLogViewModel ChangeLog { get; } = new(ChangeLogService.Instance);

    /// <summary>
    /// Zero-based index of the currently selected outer (main-area) tab.
    /// 0 = Projekt, 1..N = Anlage tabs (kept for backward compatibility;
    /// prefer <see cref="SelectedTopLevelTab"/> for new code).
    /// </summary>
    [ObservableProperty] private int selectedMainTab;

    // ── Status bar properties ────────────────────────────────────────────────
    /// <summary>True while a background recalculation is running (shows spinner in status bar).</summary>
    [ObservableProperty] private bool isCalculating;

    /// <summary>Human-readable last-saved timestamp shown in the status bar.</summary>
    [ObservableProperty] private string? lastSavedText;

    // ── Breadcrumb ────────────────────────────────────────────────────────────
    private PropertyChangedEventHandler? _breadcrumbSubTabHandler;

    /// <summary>
    /// Navigation breadcrumb shown below the main tab bar.
    /// Format: "Projekt  ›  Dashboard"  or  "Anlage 1  ›  Schema"
    /// </summary>
    public string BreadcrumbPath
    {
        get
        {
            string topTitle = SelectedTopLevelTab switch
            {
                ProjektContentVm p  => $"Projekt  ›  {p.SubTabName}",
                AnlageContentVm  a  => $"{a.Title}  ›  {a.SubTabName}",
                _                   => "Projekt"
            };
            return topTitle;
        }
    }

    // ── Legacy sub-tab properties (kept for backward compatibility) ───────────
    [ObservableProperty] private int selectedSubTabRaeume;
    [ObservableProperty] private int selectedSubTabAuslegung;
    [ObservableProperty] private int selectedSubTabSchema;
    [ObservableProperty] private int selectedSubTabNachweise;
    [ObservableProperty] private int selectedSubTabDokumente;

    // ── New top-level navigation (Projekt + per-Anlage tabs) ──────────────────

    /// <summary>
    /// The "Projekt" top-level tab item (always the first tab).
    /// Contains Dashboard, Raumbuch, Thermische Behaglichkeit, and Anlageninfo.
    /// </summary>
    public ProjektContentVm ProjektTab { get; private set; } = null!;

    /// <summary>
    /// Flat collection of all top-level tab items:
    ///   [0] = <see cref="ProjektContentVm"/> (always first)
    ///   [1..N] = <see cref="AnlageContentVm"/> – one per ventilation system.
    /// Bind the outer <c>TabControl.ItemsSource</c> to this property.
    /// </summary>
    public ObservableCollection<object> TopLevelTabs { get; } = new();

    /// <summary>
    /// The currently selected top-level tab item
    /// (<see cref="ProjektContentVm"/> or <see cref="AnlageContentVm"/>).
    /// Bind the outer <c>TabControl.SelectedItem</c> to this property.
    /// When set to an <see cref="AnlageContentVm"/>, the corresponding
    /// <see cref="SystemSizingViewModel.SelectedAnlage"/> is updated automatically.
    /// </summary>
    [ObservableProperty] private object? selectedTopLevelTab;

    partial void OnSelectedTopLevelTabChanged(object? value)
    {
        if (value is AnlageContentVm anlagTab)
        {
            Anlagenauslegung.SelectedAnlage = anlagTab.Anlage;
        }
        VerlaufHatSichGeaendert(this, EventArgs.Empty);

        // Re-wire breadcrumb sub-tab listener
        if (_breadcrumbSubTabHandler != null)
        {
            // Detach from previous tab (we don't track which, so detach from all known types)
            foreach (var tab in TopLevelTabs)
            {
                if (tab is ProjektContentVm p) p.PropertyChanged -= _breadcrumbSubTabHandler;
                if (tab is AnlageContentVm  a) a.PropertyChanged -= _breadcrumbSubTabHandler;
            }
        }
        _breadcrumbSubTabHandler = (_, e) =>
        {
            if (e.PropertyName == nameof(ProjektContentVm.SubTabName) ||
                e.PropertyName == nameof(AnlageContentVm.SubTabName))
                OnPropertyChanged(nameof(BreadcrumbPath));
        };
        if (value is ProjektContentVm proj) proj.PropertyChanged += _breadcrumbSubTabHandler;
        if (value is AnlageContentVm  anlg) anlg.PropertyChanged += _breadcrumbSubTabHandler;

        OnPropertyChanged(nameof(BreadcrumbPath));
    }

    /// <summary>Provides the Anlagen list and quick-navigation commands for the start view.</summary>
    public AnlagenDashboardViewModel AnlagenDashboard { get; private set; } = null!;

    [ObservableProperty] private NutzungsdatenRowViewModel? selectedNutzungsdatensatz;

    public MainViewModel(
        IDialogService dialogService,
        IProjectService projectService,
        IAutosaveService autosaveService,
        AppNotificationService notifications,
        ProjectLockService? projectLock = null)
    {
        _dialogService = dialogService;
        _projectService = projectService;
        _autosaveService = autosaveService;
        _projectLock = projectLock ?? new ProjectLockService();
        Notifications = notifications;
        _debouncer = new Debouncer(TimeSpan.FromMilliseconds(150), Application.Current.Dispatcher);
        Anlagenauslegung = new SystemSizingViewModel(Rooms);
        _anlageModuleFactory = new AnlageModuleFactory(AnlagenInfo, Notifications);

        // ── PLZ → Klimastation-Callback ──────────────────────────────────────
        AnlagenInfo.OnKlimaStationResolved = ApplyKlimaStation;

        // ── Notification Center ──────────────────────────────────────────────
        NotificationCenter = new NotificationCenterViewModel(Notifications);
        Notifications.History.CollectionChanged += (_, _) => NotificationCenter.RefreshBadge();

        // ── Änderungsprotokoll (Issue #432): Benutzer + Tab automatisch stempeln ──
        // Der Benutzername kommt aus den Einstellungen (Fallback: Bearbeiter → Windows-Konto),
        // der Tab aus der aktuellen Navigation (BreadcrumbPath, z. B. "Projekt › Projektdaten").
        ChangeLogService.Instance.CurrentUserProvider = () => App.CurrentSettings.EffectiveBenutzerName;
        ChangeLogService.Instance.CurrentTabProvider  = () => BreadcrumbPath;

        // ── Build AnlagenDashboard — operates on AnlageContentVm directly ─────
        AnlagenDashboard = new AnlagenDashboardViewModel(
            TopLevelTabs,
            (anlageTab, subTab) =>
            {
                SelectedTopLevelTab = anlageTab;
                anlageTab.SelectedSubTab = subTab;
            });

        // ── Build the Projekt top-level tab ───────────────────────────────────
        var grundriss = new GrundrissViewModel(Rooms);

        // Prüfbericht (zentrale Projektprüfung): on-demand, navigiert per Klick
        // zur Quelle des Befunds (Anlage-Subtab bzw. Projekt-Subtab).
        var pruefung = new Pruefung.ProjektPruefungViewModel(
            () => TopLevelTabs.OfType<AnlageContentVm>().ToList(),
            Rooms,
            AnlagenInfo,
            NavigateToAnlageTab,
            NavigateToProjektSubTab);

        // Dashboard-Cockpit nutzt dieselbe Prüf-Engine (klickbare Befunde + Checkliste).
        Dashboard.Pruefung = pruefung;

        // Schnellsuche (Ctrl+K): springt über dieselben Navigations-Callbacks wie der Prüfbericht.
        QuickSearch = new QuickSearchViewModel(
            () => TopLevelTabs.OfType<AnlageContentVm>().ToList(),
            Rooms,
            NavigateToAnlageTab,
            NavigateToProjektSubTab);

        // Wirtschaftlichkeit/LCC: zieht die Energiekennzahlen aller Anlagen (wie Prüfbericht).
        var wirtschaftlichkeit = new WirtschaftlichkeitViewModel(
            () => TopLevelTabs.OfType<AnlageContentVm>().ToList());

        // Projektweite Vorblätter zur Ausschreibung (Submissions-Vorblatt).
        var vorblaetter = new Tender.VorblaetterViewModel(
            AnlagenInfo,
            () => TopLevelTabs.OfType<AnlageContentVm>().ToList());
        vorblaetter.ConfirmationInvoker = (message, title) =>
            MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning)
                == MessageBoxResult.Yes;
        vorblaetter.MessageInvoker = (message, title) =>
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
        vorblaetter.TemplateSaveDialogInvoker = defaultName =>
            Views.Tender.VorblattVorlageDialog.ShowSaveDialog(defaultName);
        vorblaetter.TemplateApplyDialogInvoker = vorlagen =>
            Views.Tender.VorblattVorlageDialog.ShowApplyDialog(
                vorlagen,
                id => vorblaetter.TemplateStore.DeleteAsync(id));

        ProjektTab = new ProjektContentVm(
            Dashboard,
            AnlagenInfo,
            AnlagenDashboard,
            Anlagenauslegung,
            Rooms,
            grundriss,
            ThermalComfort,
            WrgAnalysis,
            pruefung,
            wirtschaftlichkeit,
            vorblaetter);

        // Suppress notifications during initial setup – the user does not need
        // to see diffs that stem from constructing the default project state.
        Notifications.BeginSuppress();

        // ── Build the flat TopLevelTabs collection ────────────────────────────
        TopLevelTabs.Add(ProjektTab);
        foreach (var anlage in Anlagenauslegung.Anlagen)
            TopLevelTabs.Add(CreateAnlageTab(anlage));

        // Keep TopLevelTabs in sync when Anlagen are added or removed.
        Anlagenauslegung.Anlagen.CollectionChanged += (_, e) =>
        {
            switch (e.Action)
            {
                case System.Collections.Specialized.NotifyCollectionChangedAction.Add:
                    if (e.NewItems != null)
                        foreach (AnlageViewModel a in e.NewItems)
                            TopLevelTabs.Add(CreateAnlageTab(a));
                    break;

                case System.Collections.Specialized.NotifyCollectionChangedAction.Remove:
                    if (e.OldItems != null)
                        foreach (AnlageViewModel a in e.OldItems)
                        {
                            var tab = TopLevelTabs.OfType<AnlageContentVm>()
                                .FirstOrDefault(t => t.Anlage == a);
                            if (tab != null)
                            {
                                tab.Dispose();
                                TopLevelTabs.Remove(tab);
                            }
                        }
                    break;

                case System.Collections.Specialized.NotifyCollectionChangedAction.Reset:
                    // Anlagen.Clear() was called – dispose all existing Anlage tabs and rebuild.
                    foreach (var t in TopLevelTabs.OfType<AnlageContentVm>().ToList())
                        t.Dispose();
                    for (int i = TopLevelTabs.Count - 1; i >= 1; i--)
                        TopLevelTabs.RemoveAt(i);
                    foreach (var a in Anlagenauslegung.Anlagen)
                        TopLevelTabs.Add(CreateAnlageTab(a));
                    // After rebuild, reset selection to Projekt tab.
                    SelectedTopLevelTab = ProjektTab;
                    break;
            }

            // Vorblätter: Anlagen-Sektionen + Kostenzusammenstellung dem neuen Bestand angleichen.
            ProjektTab.Vorblaetter.RebuildAnlagenSections();
        };

        // Start on the Projekt tab.
        SelectedTopLevelTab = ProjektTab;

        // Initialize current schema from the default anlage
        _currentSchema = Anlagenauslegung.SelectedAnlage?.Schema ?? new SchemaViewModel();
        HookSchemaEvents(_currentSchema);
        HookAnlageVdot(Anlagenauslegung.SelectedAnlage);
        _hookedAnlage = Anlagenauslegung.SelectedAnlage;

        // Switch schema when a different anlage is selected
        Anlagenauslegung.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SystemSizingViewModel.SelectedAnlage))
                SwitchToAnlageSchema();
        };

        // Nur bei Änderungen an INPUT-Feldern neu rechnen

        HookInputs(AnlagenInfo, nameof(AnlagenInfo.AnlagenHoehe_m), nameof(AnlagenInfo.Volumenstrom_m3h));


        HookInputs(Temperaturen.AulSommer, "TC", "RhPercent");
        HookInputs(Temperaturen.AblSommer, "TC", "RhPercent");
        HookInputs(Temperaturen.AulWinter, "TC", "RhPercent");
        HookInputs(Temperaturen.AblWinter, "TC", "RhPercent");

        // Stammdaten (Nutzungsarten): default Bibliothek (frei editierbar)
        if (Nutzungsdaten.Count == 0)
        {
            Nutzungsdaten.Add(new NutzungsdatenRowViewModel
            {
                Nutzung = "Büro",
                VdotProFlaeche_m3hm2 = "6",
                VdotProPerson_m3h = "30",
            });

            Nutzungsdaten.Add(new NutzungsdatenRowViewModel
            {
                Nutzung = "Küche",
                VdotProFlaeche_m3hm2 = "10",
                VdotProPerson_m3h = "60",
            });
        }

        // Raumbuch an Stammdaten-Library anbinden
        Rooms.BindNutzungsdaten(Nutzungsdaten);

        // Geschoss-Dropdown im Raumbuch strikt an die Projektdaten-Geschosse koppeln (Bug #425)
        Rooms.BindGeschosse(AnlagenInfo.Geschosse);

        // Initial
        RunRecalc();
        Notifications.EndSuppress();
        ReloadRecentProjects();
        _saveNutzungsdatenTimer.Tick += (_, __) =>
        {
            _saveNutzungsdatenTimer.Stop();
            SaveNutzungsdatenToStore();
        };

        LoadNutzungsdatenFromStore();
        NutzungsdatenSets.CollectionChanged += (_, __) =>
    RemoveSelectedNutzungsdatenSetCommand.NotifyCanExecuteChanged();

        LoadPersonendatenFromStore();
        PersonendatenSets.CollectionChanged += (_, __) =>
            RemoveSelectedPersonendatenSetCommand.NotifyCanExecuteChanged();

        // Issue #424: Raumbuch an die Personendaten-Bibliothek anbinden (Aktivität → ΦP/gP + Notiz).
        // Die Personendaten-Collection-Instanz ist stabil (Set-Wechsel leert/befüllt sie nur),
        // daher genügt ein einmaliges Bind hier beim Start.
        Rooms.BindPersonendaten(Personendaten);

        // Autosave starten
        _autosaveService.Start(() =>
        {
            try
            {
                var dto = BuildProjectDto();
                // Im Format der Projektdatei – nur so lässt sich die Sicherung wieder öffnen.
                return ProjectSerializer.ToJson(dto);
            }
            catch { return string.Empty; }
        });

        // Recovery prüfen
        var sicherungUebernommen = false;
        if (_autosaveService.HasRecovery())
        {
            var result = _dialogService.ShowConfirmation(
                "Es wurde eine nicht gespeicherte Sitzung gefunden. Wiederherstellen?",
                "Autosave-Recovery");
            if (result)
            {
                sicherungUebernommen = true;
                var recoveryPath = _autosaveService.GetRecoveryPath();
                if (recoveryPath != null)
                    LoadProjectFromPath(recoveryPath, wiederherstellung: true);
                // Nach der Wiederherstellung den Pfad nicht setzen – der Anwender speichert
                // ausdrücklich. Die Sicherung bleibt liegen, bis das geschehen ist.
                _currentProjectPath = null;
                _projectLock.Release(); // Lock galt der Recovery-Datei, nicht einem Projekt
            }
            else
            {
                _autosaveService.ClearRecovery();
            }
        }

        // Vorblätter: Die Sektion der ersten Anlage schon jetzt anlegen. Sie entstünde sonst erst
        // beim ersten Besuch des Tabs, und das Projekt gälte danach ohne Eingabe als geändert.
        ProjektTab.Vorblaetter.RebuildAnlagenSections();

        // Ausgangsstand für die Rückfrage bei ungespeicherten Änderungen: Das leere Projekt des
        // Programmstarts gilt als gespeichert, eine wiederhergestellte Sicherung nicht.
        if (!sicherungUebernommen)
            MerkeGespeichertenStand();
    }
    private void ReloadRecentProjects()
    {
        RecentProjects.Clear();
        foreach (var it in ProjectRegistry.Load())
            RecentProjects.Add(it);
    }
    private void LoadNutzungsdatenFromStore()
    {
        NutzungsdatenSets.Clear();
        var sets = Persistence.NutzungsdatenStore.LoadAll();

        if (sets.Count == 0)
        {
            // Eingebauter Standard-Katalog (mit Auslegungswerten) – nur bei leerer Library.
            // Vorhandene Nutzerdaten werden nie überschrieben.
            sets.Add(Persistence.DefaultNutzungsKatalog.Build());
            Persistence.NutzungsdatenStore.SaveAll(sets);
        }

        foreach (var s in sets) NutzungsdatenSets.Add(s);

        SelectedNutzungsdatenSet = NutzungsdatenSets.FirstOrDefault();
        ApplySelectedNutzungsdatenSetToUi();
    }
    partial void OnSelectedNutzungsdatenSetChanging(
    Persistence.NutzungsdatenSetDto? oldValue,
    Persistence.NutzungsdatenSetDto? newValue)
    {
        // Vor dem Satzwechsel: pending edits nicht verlieren
        if (oldValue is null) return;

        _saveNutzungsdatenTimer.Stop(); // kein Tick während wir umschalten
        SaveNutzungsdatenToStore();     // schreibt UI -> oldValue.Rows + persistiert
    }

    partial void OnSelectedNutzungsdatenSetChanged(Persistence.NutzungsdatenSetDto? value)
    {
        ApplySelectedNutzungsdatenSetToUi();
    }

    private void ApplySelectedNutzungsdatenSetToUi()
    {
        _saveNutzungsdatenTimer.Stop();

        // alte Row-Handler sauber abmelden
        foreach (var r in Nutzungsdaten)
            r.PropertyChanged -= OnNutzungsdatenRowChanged;

        Nutzungsdaten.Clear();
        SelectedNutzungsdatensatz = null;

        var set = SelectedNutzungsdatenSet;
        if (set == null) return;

        foreach (var r in set.Rows)
        {
            var vm = new NutzungsdatenRowViewModel
            {
                Nutzung = r.Nutzung,
                VdotProPerson_m3h = r.VdotProPerson_m3h ?? "",
                VdotProFlaeche_m3hm2 = r.VdotProFlaeche_m3hm2 ?? "",
                TSoll_C = r.TSoll_C ?? "",
                RhSoll_pct = r.RhSoll_pct ?? "",

                Lh_dB = r.Lh_dB ?? "",
                PhiInt_Wm2 = r.PhiInt_Wm2 ?? "",
                GInt_ghm2 = r.GInt_ghm2 ?? "",
                PhiP_Wp = r.PhiP_Wp ?? "",
                GP_ghp = r.GP_ghp ?? "",
                DeltaT_SupIda_K = r.DeltaT_SupIda_K ?? "",

                Bemerkung = r.Bemerkung ?? "",

            };

            vm.PropertyChanged += OnNutzungsdatenRowChanged;
            Nutzungsdaten.Add(vm);
        }

        // Rooms immer auf aktuelle Library binden
        Rooms.BindNutzungsdaten(Nutzungsdaten);
    }
    private void OnNutzungsdatenRowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        ScheduleSaveNutzungsdaten();
    }

    private void SaveNutzungsdatenToStore()
    {
        var set = SelectedNutzungsdatenSet;
        if (set == null) return;

        set.Rows = Nutzungsdaten
        .Select(x => new Persistence.NutzungsdatenRowDto
        {
            Nutzung = (x.Nutzung ?? "").Trim(),
            VdotProPerson_m3h = x.VdotProPerson_m3h,
            VdotProFlaeche_m3hm2 = x.VdotProFlaeche_m3hm2,
            TSoll_C = x.TSoll_C,
            RhSoll_pct = x.RhSoll_pct,

            Lh_dB = x.Lh_dB,
            PhiInt_Wm2 = x.PhiInt_Wm2,
            GInt_ghm2 = x.GInt_ghm2,
            PhiP_Wp = x.PhiP_Wp,
            GP_ghp = x.GP_ghp,
            DeltaT_SupIda_K = x.DeltaT_SupIda_K,

            Bemerkung = x.Bemerkung,

        })

            .Where(r => !string.IsNullOrWhiteSpace(r.Nutzung))
            .ToList();


        Persistence.NutzungsdatenStore.SaveAll(NutzungsdatenSets.ToList());
    }

    private void ScheduleSaveNutzungsdaten()
    {
        _saveNutzungsdatenTimer.Stop();
        _saveNutzungsdatenTimer.Start();
    }
    [RelayCommand]
    private void ExportSelectedNutzungsdatenSet()
    {
        var set = SelectedNutzungsdatenSet;
        if (set == null) return;

        // Vor Export sicherstellen, dass UI->Set.Rows aktuell ist
        SaveNutzungsdatenToStore();

        var dlg = new SaveFileDialog
        {
            Title = "Nutzungsdaten-Satz exportieren",
            Filter = "Nutzungsdaten JSON (*.nutz.json)|*.nutz.json|JSON (*.json)|*.json|Alle Dateien (*.*)|*.*",
            DefaultExt = ".nutz.json",
            FileName = $"{SanitizeFileName(set.Name)}.nutz.json"
        };
        StartOrdner.FuerExport(dlg);

        if (dlg.ShowDialog() != true) return;

        try
        {
            var json = JsonSerializer.Serialize(set, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(dlg.FileName, json);
        }
        catch (Exception ex)
        {
            _dialogService.ShowError($"Export fehlgeschlagen:\n{ex.Message}", "Export");
        }
    }

    [RelayCommand]
    private void ImportNutzungsdatenSet()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Nutzungsdaten importieren",
            Filter = "Nutzungsdaten JSON (*.nutz.json;*.json)|*.nutz.json;*.json|Alle Dateien (*.*)|*.*",
            Multiselect = false
        };

        if (dlg.ShowDialog() != true) return;

        try
        {
            var json = File.ReadAllText(dlg.FileName);

            // Prüfen ob es eine Projektdatei ist
            using (var doc = JsonDocument.Parse(json))
            {
                var root = doc.RootElement;
                bool isProjectFile =
                    (root.TryGetProperty("fileType", out var ft) && ft.GetString() == "Project") ||
                    (root.TryGetProperty("version", out _) && root.TryGetProperty("devices", out _));
                if (isProjectFile)
                {
                    _dialogService.ShowWarning("Diese Datei ist eine Projektdatei und kann nicht als Nutzungsdaten importiert werden.\nVerwenden Sie 'Projekt öffnen' um ein Projekt zu laden.", "Import");
                    return;
                }
            }

            // 1) Versuch: Einzel-Set
            var single = TryDeserializeSingleSet(json);
            if (single != null)
            {
                ImportOneSet(single);
                return;
            }

            // 2) Versuch: Liste von Sets
            var list = TryDeserializeSetList(json);
            if (list != null && list.Count > 0)
            {
                foreach (var s in list)
                    ImportOneSet(s);

                return;
            }

            _dialogService.ShowWarning("Dateiformat nicht erkannt. Erwartet: ein Set oder eine Liste von Sets.", "Import");
        }
        catch (Exception ex)
        {
            _dialogService.ShowError($"Import fehlgeschlagen:\n{ex.Message}", "Import");
        }
    }
    private void ImportOneSet(Persistence.NutzungsdatenSetDto set)
    {
        // Minimal-Validierung
        set.Name = (set.Name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(set.Name))
            set.Name = "Import";

        set.Rows ??= new();

        // Name eindeutig machen
        set.Name = MakeUniqueSetName(set.Name);

        // Set in Collection aufnehmen
        NutzungsdatenSets.Add(set);

        // Persistieren
        Persistence.NutzungsdatenStore.SaveAll(NutzungsdatenSets.ToList());

        // Auswählen -> UI aktualisiert
        SelectedNutzungsdatenSet = set;
    }
    private bool HasSelectedNutzungsdatenSet() => SelectedNutzungsdatenSet != null;

    private bool CanRemoveSelectedNutzungsdatenSet() =>
        SelectedNutzungsdatenSet != null && NutzungsdatenSets.Count > 1;

    [RelayCommand]
    private void AddNutzungsdatenSet()
    {
        _saveNutzungsdatenTimer.Stop();

        var baseName = "Neuer Satz";
        var name = MakeUniqueSetName(baseName);

        var set = new Persistence.NutzungsdatenSetDto
        {
            Name = name,
            Rows = new()
        };

        NutzungsdatenSets.Add(set);
        SelectedNutzungsdatenSet = set;

        // Optional: direkt 1 leere Zeile
        var row = new NutzungsdatenRowViewModel { Nutzung = "" };
        row.PropertyChanged += OnNutzungsdatenRowChanged;
        Nutzungsdaten.Add(row);
        SelectedNutzungsdatensatz = row;

        SaveNutzungsdatenToStore();
    }

    [RelayCommand(CanExecute = nameof(CanRemoveSelectedNutzungsdatenSet))]
    private void RemoveSelectedNutzungsdatenSet()
    {
        _saveNutzungsdatenTimer.Stop();

        var set = SelectedNutzungsdatenSet;
        if (set == null) return;

        if (!_dialogService.ShowConfirmation($"Satz \"{set.Name}\" wirklich löschen?", "Nutzungsdaten")) return;

        NutzungsdatenSets.Remove(set);

        // Fallback Auswahl
        SelectedNutzungsdatenSet = NutzungsdatenSets.FirstOrDefault();

        SaveNutzungsdatenToStore();
    }

    [RelayCommand(CanExecute = nameof(HasSelectedNutzungsdatenSet))]
    private void RenameSelectedNutzungsdatenSet()
    {
        _saveNutzungsdatenTimer.Stop();

        var set = SelectedNutzungsdatenSet;
        if (set == null) return;

        var dlg = new RenameDialog("Satz umbenennen", set.Name ?? "Satz")
        {
            Owner = WindowHelper.FindMainWindow()
        };

        if (dlg.ShowDialog() != true) return;

        var newName = (dlg.NewName ?? "").Trim();
        if (string.IsNullOrWhiteSpace(newName)) return;

        newName = MakeUniqueSetName(newName);

        // DTO hat kein PropertyChanged -> ComboBox refreshen durch Remove/Insert
        var idx = NutzungsdatenSets.IndexOf(set);
        NutzungsdatenSets.Remove(set);
        set.Name = newName;
        NutzungsdatenSets.Insert(idx < 0 ? 0 : idx, set);

        SelectedNutzungsdatenSet = set;

        SaveNutzungsdatenToStore();
    }

    [RelayCommand(CanExecute = nameof(HasSelectedNutzungsdatenSet))]
    private void DuplicateSelectedNutzungsdatenSet()
    {
        _saveNutzungsdatenTimer.Stop();

        var src = SelectedNutzungsdatenSet;
        if (src == null) return;

        // sicherstellen: UI -> src.Rows ist aktuell
        SaveNutzungsdatenToStore();

        var baseName = $"{src.Name} (Kopie)";
        var name = MakeUniqueSetName(baseName);

        // Vollständige Kopie: Der neue Satz wird sofort gewählt und gilt damit für die Räume.
        // Fehlten Lasten, ΔT oder Schallanforderung, rechnete das Raumbuch stillschweigend ohne sie.
        var clone = src.CloneAs(name);

        NutzungsdatenSets.Add(clone);
        SelectedNutzungsdatenSet = clone;

        SaveNutzungsdatenToStore();
    }

    private string MakeUniqueSetName(string baseName)
    {
        var name = baseName.Trim();
        if (string.IsNullOrWhiteSpace(name)) name = "Set";

        var existing = new HashSet<string>(
            NutzungsdatenSets.Select(s => (s.Name ?? "").Trim()),
            StringComparer.OrdinalIgnoreCase
        );

        if (!existing.Contains(name)) return name;

        int i = 2;
        while (existing.Contains($"{name} ({i})")) i++;
        return $"{name} ({i})";
    }

    private static Persistence.NutzungsdatenSetDto? TryDeserializeSingleSet(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<Persistence.NutzungsdatenSetDto>(json);
        }
        catch
        {
            return null;
        }
    }

    private static List<Persistence.NutzungsdatenSetDto>? TryDeserializeSetList(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<Persistence.NutzungsdatenSetDto>>(json);
        }
        catch
        {
            return null;
        }
    }

    private static string SanitizeFileName(string? name)
    {
        var n = string.IsNullOrWhiteSpace(name) ? "Nutzungsdaten" : name.Trim();
        foreach (var c in Path.GetInvalidFileNameChars())
            n = n.Replace(c, '_');
        return n;
    }


    /// <summary>Factory method: creates an <see cref="AnlageContentVm"/> for the given <paramref name="anlage"/>.</summary>
    private AnlageContentVm CreateAnlageTab(AnlageViewModel anlage)
    {
        var (functionalDescription, maintenanceDocument, inbetriebnahme) =
            _anlageModuleFactory.CreateModules();

        var anlageInfo = new AnlageInfoVm();
        return new AnlageContentVm(
            anlage,
            Anlagenauslegung,
            Temperaturen,
            functionalDescription,
            maintenanceDocument,
            inbetriebnahme,
            anlageInfo,
            roomId => Rooms.Rooms.FirstOrDefault(r => r.RoomId == roomId),
            Notifications,
            new ViewModels.Leitungsnetz.LeitungsnetzViewModel(ProjektTab.Grundriss, Rooms),
            new ViewModels.Elektro.SchaltschrankViewModel(anlage));
    }

    private void HookSchemaEvents(SchemaViewModel schema)
    {
        _schemaInputHandler = (_, e) =>
        {
            if (_suppressRecalc) return;
            if (string.IsNullOrEmpty(e.PropertyName)) return;
            if (!SchemaInputProps.Contains(e.PropertyName)) return;
            _debouncer.Run(Schema.Recalculate);
        };
        _schemaUseWinterHandler = (_, e) =>
        {
            if (_suppressRecalc) return;
            if (e.PropertyName == nameof(SchemaViewModel.UseWinter))
                RunRecalc();
        };
        schema.PropertyChanged += _schemaInputHandler;
        schema.PropertyChanged += _schemaUseWinterHandler;
        schema.UndoCommand.CanExecuteChanged += VerlaufHatSichGeaendert;
        schema.RedoCommand.CanExecuteChanged += VerlaufHatSichGeaendert;
        VerlaufHatSichGeaendert(schema, EventArgs.Empty);
    }

    private void UnhookSchemaEvents(SchemaViewModel schema)
    {
        if (_schemaInputHandler != null) schema.PropertyChanged -= _schemaInputHandler;
        if (_schemaUseWinterHandler != null) schema.PropertyChanged -= _schemaUseWinterHandler;
        schema.UndoCommand.CanExecuteChanged -= VerlaufHatSichGeaendert;
        schema.RedoCommand.CanExecuteChanged -= VerlaufHatSichGeaendert;
    }

    /// <summary>
    /// Restores Inbetriebnahme data from a persisted DTO into the given ViewModel.
    /// </summary>
    private static void RestoreInbetriebnahme(InbetriebnahmeViewModel vm, Persistence.InbetriebnahmeDto ibDto)
    {
        vm.Pruefer       = ibDto.Pruefer       ?? string.Empty;
        vm.DatumMessung  = ibDto.DatumMessung  ?? DateTime.Today.ToString("dd.MM.yyyy");
        vm.AuftragNummer = ibDto.AuftragNummer ?? string.Empty;
        vm.MaengelListe  = ibDto.MaengelListe  ?? string.Empty;
        vm.Messpunkte.Clear();
        foreach (var mDto in ibDto.Messpunkte)
        {
            var status = Enum.TryParse<Models.MesspunktStatus>(mDto.Status, out var s)
                ? s : Models.MesspunktStatus.Offen;
            vm.Messpunkte.Add(new Models.InbetriebnahmeMesspunkt
            {
                Nr               = mDto.Nr,
                Bezeichnung      = mDto.Bezeichnung      ?? string.Empty,
                MesspunktOrt     = mDto.MesspunktOrt     ?? string.Empty,
                Einheit          = mDto.Einheit          ?? "m³/h",
                SollWert         = mDto.SollWert         ?? string.Empty,
                IstWert          = mDto.IstWert          ?? string.Empty,
                EinreguliertWert = mDto.EinreguliertWert ?? string.Empty,
                Status           = status,
                Bemerkung        = mDto.Bemerkung        ?? string.Empty
            });
        }
    }

    private void HookAnlageVdot(AnlageViewModel? anlage)
    {
        if (anlage != null)
            anlage.PropertyChanged += OnAnlageVdotChanged;
    }

    private void UnhookAnlageVdot(AnlageViewModel? anlage)
    {
        if (anlage != null)
            anlage.PropertyChanged -= OnAnlageVdotChanged;
    }

    private void OnAnlageVdotChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_suppressRecalc) return;
        if (e.PropertyName == nameof(AnlageViewModel.DesignVdot_m3h))
            _debouncer.Run(RunRecalc);
    }

    private void SwitchToAnlageSchema()
    {
        UnhookSchemaEvents(_currentSchema);
        UnhookAnlageVdot(_hookedAnlage);

        _currentSchema = Anlagenauslegung.SelectedAnlage?.Schema ?? new SchemaViewModel();
        _hookedAnlage = Anlagenauslegung.SelectedAnlage;

        HookSchemaEvents(_currentSchema);
        HookAnlageVdot(_hookedAnlage);

        OnPropertyChanged(nameof(Schema));
        OnPropertyChanged(nameof(CurrentAnlageName));

        if (!_suppressRecalc)
            RunRecalc();
    }

    private void HookInputs(INotifyPropertyChanged npc, params string[] inputProps)
    {
        npc.PropertyChanged += (_, e) =>
        {
            if (_suppressRecalc) return;

            if (e.PropertyName is null) return;
            if (!inputProps.Contains(e.PropertyName)) return;

            _debouncer.Run(RunRecalc);
        };
    }
    private void RunRecalc()
    {
        // 1) Anlagenhöhe übernehmen (pG hängt davon ab)
        var hoehe = AnlagenInfo.Hoehe_m_Parsed;
        Temperaturen.Anlagenhoehe_m = hoehe;
        Rooms.Anlagenhoehe_m = hoehe;   // Raumbuch rechnet mit derselben Luftdichte wie die Anlage
        WrgAnalysis.ProjektHoehe_m = Parse.DoubleOrNull(AnlagenInfo.AnlagenHoehe_m);   // nur Hinweis und Übernahme auf Knopfdruck

        // 2) Temperaturen-Tab neu rechnen (x/h/Td etc.)
        Temperaturen.Recalculate();

        // 3+4) Schema-Startwerte setzen und rechnen (gewählte Anlage)
        AnlagenRecalcService.PushInputsAndRecalc(
            Schema, Anlagenauslegung.SelectedAnlage, Temperaturen,
            hoehe, AnlagenInfo.Volumenstrom_m3h_Parsed);

        // 5) Dashboard aktualisieren
        UpdateDashboard();
    }

    /// <summary>
    /// Rechnet ALLE Anlagen des Projekts durch, nicht nur die gewählte.
    /// <para>
    /// Der normale Recalc-Pfad ist lazy: nur die gewählte Anlage wird gerechnet, andere
    /// behalten veraltete Ergebnisse, bis ihr Tab besucht wird (nach dem Projektladen
    /// wären ihre Startzustände sogar leer). Vor jedem PDF-Export aufrufen, damit der
    /// Bericht keine veralteten Werte druckt.
    /// </para>
    /// </summary>
    public void RecalcAllAnlagen()
    {
        var hoehe = AnlagenInfo.Hoehe_m_Parsed;
        Temperaturen.Anlagenhoehe_m = hoehe;
        Rooms.Anlagenhoehe_m = hoehe;   // Raumbuch rechnet mit derselben Luftdichte wie die Anlage
        WrgAnalysis.ProjektHoehe_m = Parse.DoubleOrNull(AnlagenInfo.AnlagenHoehe_m);   // nur Hinweis und Übernahme auf Knopfdruck
        Temperaturen.Recalculate();

        foreach (var anlage in Anlagenauslegung.Anlagen)
            AnlagenRecalcService.PushInputsAndRecalc(
                anlage.Schema, anlage, Temperaturen,
                hoehe, AnlagenInfo.Volumenstrom_m3h_Parsed);

        UpdateDashboard();
    }

    // ── Navigation (genutzt von Prüfbericht-Befunden und Schnellsuche) ──────────

    /// <summary>Springt zum angegebenen Sub-Tab einer Anlage.</summary>
    private void NavigateToAnlageTab(AnlageContentVm anlageTab, int subTab)
    {
        SelectedTopLevelTab = anlageTab;
        anlageTab.SelectedSubTab = subTab;
    }

    /// <summary>Springt zum angegebenen Sub-Tab im Projekt-Tab.</summary>
    private void NavigateToProjektSubTab(int subTab)
    {
        SelectedTopLevelTab = ProjektTab;

        // Beim Wechsel von einem Anlage-Tab wird das Projekt-Template (mit der inneren
        // TabControl im DataTemplate) neu realisiert; die TabControl initialisiert dabei
        // SelectedIndex=0 und schreibt via TwoWay 0 (Dashboard) zurück — nach unserem Set.
        // Den Sub-Tab-Set daher deferred (nach Layout/Realisierung) nachziehen, damit das
        // gewünschte Ziel-Tab zuverlässig gewinnt und Highlight/Inhalt konsistent bleiben.
        Application.Current?.Dispatcher.BeginInvoke(
            (Action)(() => ProjektTab.SelectedSubTab = subTab),
            DispatcherPriority.Background);
    }

    /// <summary>Öffnet die Schnellsuche / Befehlspalette (Ctrl+K).</summary>
    [RelayCommand]
    private void OpenQuickSearch() => QuickSearch.Open();

    private void UpdateDashboard()
    {
        Dashboard.Update(
            Rooms.Rooms,
            _currentProjectPath,
            AnlagenInfo.Sachbearbeiter,
            AnlagenInfo.AnlagenStandort,
            AnlagenInfo.KlimaStation,
            TopLevelTabs.OfType<AnlageContentVm>().ToList());
    }

    [RelayCommand]
    private void NewProject() => NeuesProjektAnlegen();

    /// <summary>Ersetzt das Projekt durch ein leeres – nach Rückfrage bei ungespeicherten Änderungen.</summary>
    /// <returns>False, wenn der Anwender beim bisherigen Projekt bleiben will.</returns>
    private bool NeuesProjektAnlegen()
    {
        if (!UngespeicherteAenderungenKlaeren()) return false;

        Notifications.BeginSuppress();
        ChangeLogService.Instance.BeginSuppress();
        _suppressRecalc = true;
        try
        {
            // Anlageninfo reset
            AnlagenInfo.AnlagenHoehe_m = null;
            AnlagenInfo.Volumenstrom_m3h = null;
            AnlagenInfo.AnlagenStandort = null;
            AnlagenInfo.SuppressPlzLookup = true;
            AnlagenInfo.Plz = null;
            AnlagenInfo.SuppressPlzLookup = false;
            AnlagenInfo.PlzHint = null;
            AnlagenInfo.KlimaStation = null;
            AnlagenInfo.Sachbearbeiter = null;
            AnlagenInfo.ProjektName = null;
            AnlagenInfo.Geschosse.Clear();
            AnlagenInfo.Revisionen.Clear();
            ChangeLogService.Instance.Clear();

            // Temperaturen reset
            Temperaturen.AulSommer.TC = null;
            Temperaturen.AulSommer.RhPercent = null;
            Temperaturen.AblSommer.TC = null;
            Temperaturen.AblSommer.RhPercent = null;
            Temperaturen.AulWinter.TC = null;
            Temperaturen.AulWinter.RhPercent = null;
            Temperaturen.AblWinter.TC = null;
            Temperaturen.AblWinter.RhPercent = null;

            // Wirtschaftlichkeit: Preise, Zeitraum und Mehrinvestition des vorherigen Projekts gelten
            // nicht für das neue – wie beim Öffnen einer Datei ohne diese Angaben.
            ProjektTab.Wirtschaftlichkeit.SetzeStartwerte();

            // Behaglichkeit und WRG-Vergleich: ebenfalls Eingaben des Projekts
            ThermalComfort.SetzeStartwerte();
            WrgAnalysis.ApplyDto(null);

            // Grundriss reset
            ProjektTab.Grundriss.RemoveFloorPlanCommand.Execute(null);

            // Raumbuch reset (before Anlagen, so room assignments are correct)
            Rooms.Rooms.Clear();
            Rooms.SelectedRoom = null;
            Rooms.Rooms.Add(new RoomRowViewModel { Name = "Raum 1", Nutzung = "Büro", Area_m2 = 25, Persons = 2 });
            Rooms.BindNutzungsdaten(Nutzungsdaten);

            // Anlagen reset — creates fresh Anlage with fresh Schema, rebuilds tabs
            Anlagenauslegung.ApplyAnlagenDtos(new[] { new Persistence.AnlageDto { Name = "Anlage 1" } });

            // Vorblätter reset (Texte/Struktur auf Katalog-Default, Anlagen-Sektionen neu)
            ProjektTab.Vorblaetter.Reset();

            _currentProjectPath = null;
            _projectLock.Release();
            LastSavedText = null;
            _autosaveService.ClearRecovery();
        }
        finally
        {
            _suppressRecalc = false;
        }

        RunRecalc();
        Notifications.EndSuppress();
        ChangeLogService.Instance.EndSuppress();

        // Navigate to Dashboard
        SelectedTopLevelTab = ProjektTab;
        ProjektTab.SelectedSubTab = NavigationIndex.Projekt_Dashboard;

        // Das leere Projekt ist der neue Ausgangsstand.
        MerkeGespeichertenStand();
        return true;
    }

    [RelayCommand]
    private async Task SaveProject()
    {
        await SaveProjectAsync();
    }

    /// <returns>True, wenn das Projekt gespeichert ist.</returns>
    private async Task<bool> SaveProjectAsync()
    {
        if (string.IsNullOrWhiteSpace(_currentProjectPath))
            return await SaveProjectAsAsync();

        try
        {
            var dto = BuildProjectDto();

            await _projectService.SaveAsync(_currentProjectPath, dto);
            NachDemSpeichern(dto);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Projekt speichern fehlgeschlagen: {Path}", _currentProjectPath);
            _dialogService.ShowError($"Speichern fehlgeschlagen:\n{ex.Message}", "Fehler");
            return false;
        }
    }

    /// <summary>
    /// Speichert und wartet auf das Ergebnis – für die Rückfrage vor «Neu», «Öffnen» und dem
    /// Beenden: Erst wenn die Datei geschrieben ist, darf das Projekt ersetzt werden.
    /// </summary>
    /// <returns>True, wenn das Projekt gespeichert ist; false bei Abbruch oder Fehler.</returns>
    private bool SpeichereProjektSofort()
    {
        if (string.IsNullOrWhiteSpace(_currentProjectPath) && !WaehleSpeicherort())
            return false;

        try
        {
            var dto = BuildProjectDto();

            _projectService.Save(_currentProjectPath!, dto);
            NachDemSpeichern(dto);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Projekt speichern fehlgeschlagen: {Path}", _currentProjectPath);
            _dialogService.ShowError($"Speichern fehlgeschlagen:\n{ex.Message}", "Fehler");
            return false;
        }
    }

    private void NachDemSpeichern(ProjectDto gespeichert)
    {
        ProjectRegistry.TouchSaved(_currentProjectPath!);
        ReloadRecentProjects();
        _autosaveService.ClearRecovery();
        LastSavedText = $"Gespeichert: {DateTime.Now:HH:mm}";

        // Gespeichert ist, was in der Datei steht – Eingaben während des Schreibens zählen
        // bereits als neue Änderung.
        _aenderungen.MerkeGespeichert(ProjectSerializer.Fingerabdruck(gespeichert));
        Log.Information("Projekt gespeichert: {Path}", _currentProjectPath);
    }

    [RelayCommand]
    private async Task SaveProjectAs()
    {
        await SaveProjectAsAsync();
    }

    private async Task<bool> SaveProjectAsAsync()
    {
        if (!WaehleSpeicherort()) return false;
        return await SaveProjectAsync();
    }

    /// <summary>Fragt nach der Zieldatei und übernimmt sie als Projektpfad.</summary>
    /// <returns>False, wenn der Anwender abbricht.</returns>
    private bool WaehleSpeicherort()
    {
        var dlg = new SaveFileDialog
        {
            Filter = "v-calc Projekt (*.vcalc)|*.vcalc|Lüftungstool Projekt (*.json)|*.json|Alle Dateien (*.*)|*.*",
            DefaultExt = ".vcalc"
        };
        StartOrdner.FuerProjekt(dlg);

        if (dlg.ShowDialog() != true) return false;

        // Lock auf den neuen Pfad übernehmen (gibt den alten frei).
        if (!_projectLock.TryAcquire(dlg.FileName, out var holder))
        {
            var von = string.IsNullOrWhiteSpace(holder) ? "" : $"\nGeöffnet von: {holder}";
            var trotzdem = _dialogService.ShowConfirmation(
                "Die Zieldatei ist in einer anderen Instanz geöffnet." + von +
                "\n\nTrotzdem speichern? Die andere Instanz kann die Änderungen überschreiben.",
                "Projekt bereits geöffnet");
            if (!trotzdem) return false;
        }

        _currentProjectPath = dlg.FileName;
        return true;
    }

    [RelayCommand] 
    private void LoadProject()
    {
        // Zuerst klären, was mit dem bisherigen Projekt geschieht – nicht erst nach der Dateiwahl.
        if (!UngespeicherteAenderungenKlaeren()) return;

        var dlg = new OpenFileDialog
        {
            Filter = "v-calc Projekt (*.vcalc;*.json)|*.vcalc;*.json|Alle Dateien (*.*)|*.*",
            DefaultExt = ".vcalc"
        };
        StartOrdner.FuerProjekt(dlg);

        if (dlg.ShowDialog() != true) return;
        LoadProjectFromPath(dlg.FileName, aenderungenGeklaert: true);
    }

    /// <summary>
    /// Öffnet ein Projekt von einem Dateipfad (z.B. .vcalc-Doppelklick / Kommandozeile).
    /// </summary>
    public void OpenProjectFile(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) || !System.IO.File.Exists(fileName))
        {
            _dialogService.ShowWarning($"Die Datei wurde nicht gefunden:\n{fileName}", "Projekt öffnen");
            return;
        }
        LoadProjectFromPath(fileName);
    }

    /// <summary>
    /// Übernimmt die im Startfenster („Neues Projekt") erfassten Projektdaten.
    /// Die App startet ohnehin mit leerem Projekt — hier werden nur die Felder
    /// gesetzt und zu den Projektdaten navigiert, damit der Anwender dort
    /// nahtlos weitererfassen kann. PLZ löst den Klimastation-Lookup aus.
    /// </summary>
    public void ApplyNewProjectData(Models.NewProjectData data)
    {
        AnlagenInfo.ProjektName = data.ProjektName;
        if (!string.IsNullOrWhiteSpace(data.Standort))
            AnlagenInfo.AnlagenStandort = data.Standort;
        if (!string.IsNullOrWhiteSpace(data.Plz))
            AnlagenInfo.Plz = data.Plz;
        if (!string.IsNullOrWhiteSpace(data.Sachbearbeiter))
            AnlagenInfo.Sachbearbeiter = data.Sachbearbeiter;

        // Auf Projektdaten navigieren. Deferred (siehe NavigateToProjektSubTab), damit die
        // Auswahl den Realisierungs-Reset der inneren TabControl übersteht — auch wenn das
        // neue Projekt aus einem Anlage-Tab heraus angelegt wird (Issue #420).
        NavigateToProjektSubTab(Config.NavigationIndex.Projekt_Projektdaten);
    }

    private void LoadProjectFromPath(string fileName, bool wiederherstellung = false, bool aenderungenGeklaert = false)
    {
        try
        {
            // Prüfen ob es eine Nutzungsdaten-Datei ist
            if (_projectService.IsNutzungsdatenFile(fileName))
            {
                _dialogService.ShowWarning("Diese Datei ist eine Nutzungsdaten-Datei und kein Projekt.\nVerwenden Sie den Nutzungsdaten-Dialog um Nutzungsdaten zu importieren.", "Fehler");
                return;
            }

            // Ungespeicherte Änderungen des bisherigen Projekts klären, bevor es ersetzt wird.
            // Eine Sicherung wird nur beim Programmstart wiederhergestellt – über dem leeren Projekt.
            if (!wiederherstellung && !aenderungenGeklaert && !UngespeicherteAenderungenKlaeren())
                return;

            // Exklusiv-Lock: verhindert stillen Datenverlust, wenn das Projekt
            // bereits in einer anderen Instanz geöffnet ist (last-write-wins).
            if (!_projectLock.TryAcquire(fileName, out var holder))
            {
                var von = string.IsNullOrWhiteSpace(holder) ? "" : $"\nGeöffnet von: {holder}";
                var trotzdem = _dialogService.ShowConfirmation(
                    "Dieses Projekt ist bereits in einer anderen Instanz geöffnet." + von +
                    "\n\nWenn Sie fortfahren, können sich Änderungen der beiden Instanzen " +
                    "gegenseitig überschreiben.\n\nTrotzdem öffnen?",
                    "Projekt bereits geöffnet");
                if (!trotzdem) return;
            }
            else
            {
                // Beispiel aus einer früheren Version, in dem nie gearbeitet wurde: neue Fassung öffnen.
                SampleProjectLocator.AktualisiereArbeitskopie(fileName);
            }

            var dto = _projectService.Load(fileName);

            // Suppress notifications during project load – initial-state diffs
            // are not meaningful to the user.
            Notifications.BeginSuppress();
            ChangeLogService.Instance.BeginSuppress();
            _suppressRecalc = true;
            try
            {
                // 1) Anlageninfo / Temperaturen / Frostschutz etc.
#pragma warning disable CS0618 // Anlagenhoehe_m is obsolete; kept as fallback for old project files that lack AnlagenHoehe_m_text
                AnlagenInfo.AnlagenHoehe_m = dto.AnlagenHoehe_m_text ?? dto.Anlagenhoehe_m.ToString();
#pragma warning restore CS0618
                AnlagenInfo.Volumenstrom_m3h = dto.Volumenstrom_m3h_text;
                AnlagenInfo.AnlagenStandort = dto.AnlagenStandort;
                AnlagenInfo.SuppressPlzLookup = true;
                AnlagenInfo.Plz = dto.Plz;
                AnlagenInfo.SuppressPlzLookup = false;
                AnlagenInfo.KlimaStation = dto.KlimaStation;
                AnlagenInfo.Sachbearbeiter = dto.Sachbearbeiter;
                AnlagenInfo.ProjektName = dto.ProjektName;

                var w = ProjektTab.Wirtschaftlichkeit;
                w.StrompreisChfPerKwh = dto.LccStrompreisChfPerKwh ?? WirtschaftlichkeitViewModel.StartStrompreisChfPerKwh;
                w.WaermepreisChfPerKwh = dto.LccWaermepreisChfPerKwh ?? WirtschaftlichkeitViewModel.StartWaermepreisChfPerKwh;
                w.BetrachtungszeitraumJahre = dto.LccBetrachtungszeitraumJahre ?? WirtschaftlichkeitViewModel.StartBetrachtungszeitraumJahre;
                w.WrgMehrinvestitionChf = dto.LccWrgMehrinvestitionChf ?? 0;

                // Behaglichkeit und WRG-Vergleich; Dateien ohne diese Angaben beginnen mit den Startwerten
                ThermalComfort.EingabenAusDatei(dto.BehaglichkeitEingaben);
                WrgAnalysis.ApplyDto(dto.WrgVergleich);

                AnlagenInfo.Geschosse.Clear();
                if (dto.Geschosse != null)
                {
                    foreach (var g in dto.Geschosse)
                    {
                        AnlagenInfo.Geschosse.Add(new GeschossHoeheRowViewModel
                        {
                            Geschoss = g.Geschoss,
                            LichteHoehe_m = g.LichteHoehe_m_text
                        });
                    }
                }

                AnlagenInfo.Revisionen.Clear();
                if (dto.Revisionen != null)
                {
                    foreach (var r in dto.Revisionen)
                    {
                        AnlagenInfo.Revisionen.Add(new RevisionRowViewModel
                        {
                            Index = r.Index,
                            Datum = r.Datum,
                            Bearbeiter = r.Bearbeiter,
                            Aenderung = r.Aenderung
                        });
                    }
                }

                // Änderungsprotokoll (Issue #432) aus dem Projekt wiederherstellen.
                ChangeLogService.Instance.Clear();
                if (dto.ChangeLog != null)
                {
                    foreach (var c in dto.ChangeLog)
                    {
                        ChangeLogService.Instance.AddLoaded(new Models.ChangeLogEntry
                        {
                            User = c.User ?? string.Empty,
                            Timestamp = c.Timestamp,
                            Tab = c.Tab ?? string.Empty,
                            Subject = c.Subject ?? string.Empty,
                            OldValue = c.OldValue ?? string.Empty,
                            NewValue = c.NewValue ?? string.Empty,
                        });
                    }
                }

                Temperaturen.AulSommer.TC = dto.AulSommer?.TC;
                Temperaturen.AulSommer.RhPercent = dto.AulSommer?.RhPercent;
                Temperaturen.AblSommer.TC = dto.AblSommer?.TC;
                Temperaturen.AblSommer.RhPercent = dto.AblSommer?.RhPercent;
                Temperaturen.AulWinter.TC = dto.AulWinter?.TC;
                Temperaturen.AulWinter.RhPercent = dto.AulWinter?.RhPercent;
                Temperaturen.AblWinter.TC = dto.AblWinter?.TC;
                Temperaturen.AblWinter.RhPercent = dto.AblWinter?.RhPercent;

                // 3) Raumbuch laden
                Rooms.Rooms.Clear();
                Rooms.SelectedRoom = null;

                // Nutzungsliste anbinden, solange das Raumbuch leer ist: Die Räume kommen danach
                // mit den Werten der Datei und werden nicht aus der Bibliothek überschrieben.
                Rooms.BindNutzungsdaten(Nutzungsdaten);

                if (dto.Rooms != null && dto.Rooms.Count > 0)
                {
                    // Räume aus älteren Dateien, die ihre Personenwerte noch nicht mitbringen
                    var ohnePersonenwerte = new List<RoomRowViewModel>();
                    foreach (var rr in dto.Rooms)
                    {
                        var vm = new RoomRowViewModel();
                        vm.ApplyDto(rr);

                        Rooms.Rooms.Add(vm);
                        if (!RoomRowViewModel.HatHeutigeWerte(rr))
                            ohnePersonenwerte.Add(vm);
                    }

                    // After all rooms are loaded, set transfer air fields (requires all RoomIds to exist)
                    foreach (var rr in dto.Rooms)
                    {
                        var vm = Rooms.Rooms.FirstOrDefault(r => r.RoomId == rr.RoomId);
                        if (vm != null)
                        {
                            vm.TransferAirflow_m3h = rr.TransferAirflow_m3h;
                            vm.TransferTargetRoomId = rr.TransferTargetRoomId;
                        }
                    }
                    Rooms.RecalculateTransferAir();

                    // Öffnen ändert keine Ergebnisse: Die Datei bringt ΦP/gP jedes Raums mit, und diese
                    // Werte gelten – auch wenn die Personendaten auf diesem Rechner inzwischen anders
                    // lauten. Nur Räume aus älteren Dateien, die diese Werte noch nicht tragen, holen
                    // sie aus den Personendaten (die geladene Notiz bleibt erhalten).
                    Rooms.ReapplyPersonendatenToRooms(ohnePersonenwerte);
                }
                else
                {
                    // Fallback
                    Rooms.Rooms.Add(new RoomRowViewModel { Name = "Raum 1", Nutzung = "Büro", Area_m2 = 25, Persons = 2 });
                }

                // Verwaltete Bereiche/Zonen laden (+ Migration alter Projekte ohne gespeicherte Liste)
                Rooms.LoadBereiche(dto.Bereiche);

                // 4) Anlagenauslegung laden (includes per-anlage schema via ApplyAnlagenDtos)
                if (dto.Anlagen != null && dto.Anlagen.Count > 0)
                    Anlagenauslegung.ApplyAnlagenDtos(dto.Anlagen);

                // 4b) Restore per-Anlage identification info
                if (dto.Anlagen != null)
                {
                    var anlageTabs = TopLevelTabs.OfType<AnlageContentVm>().ToList();
                    for (int i = 0; i < dto.Anlagen.Count && i < anlageTabs.Count; i++)
                    {
                        if (dto.Anlagen[i].AnlageInfo is { } aiDto)
                        {
                            var vm = anlageTabs[i].AnlageInfo;
                            vm.AnlagenNummer      = aiDto.AnlagenNummer      ?? string.Empty;
                            vm.AnlagenBezeichnung = aiDto.AnlagenBezeichnung ?? string.Empty;
                            vm.GebaeudeBereich    = aiDto.GebaeudeBereich    ?? string.Empty;
                        }

                        // Restore per-Anlage central component registry.
                        // If no registry was persisted (old project file), RestorePlantComponentRegistry
                        // rebuilds it automatically from schema + control concept (migration path).
                        anlageTabs[i].RestorePlantComponentRegistry(dto.Anlagen[i].PlantComponentRegistry);

                        // Restore per-Anlage manual material positions.
                        anlageTabs[i].RestoreManualMaterialPositions(dto.Anlagen[i].ManualMaterialPositions);

                        // Restore per-Anlage imported material positions.
                        anlageTabs[i].RestoreImportedMaterialPositions(dto.Anlagen[i].ImportedMaterialPositions);

                        // Restore per-Anlage assigned tender positions.
                        anlageTabs[i].RestoreTenderPositions(dto.Anlagen[i].TenderPositions);

                        // Restore per-Anlage "KI/Freitext"-Funktionsbeschrieb.
                        // Muss NACH RestorePlantComponentRegistry laufen (der Registry-Sync
                        // regeneriert den Standardtext; der geschützte KI-/Handtext wird
                        // hier zuletzt darübergelegt).
                        anlageTabs[i].FunctionalDescription.ApplyFreitextDto(
                            dto.Anlagen[i].FunktionsbeschriebFreitext);

                        // Restore per-Anlage Leitungsnetz.
                        anlageTabs[i].Leitungsnetz.ApplyDto(dto.Anlagen[i].Leitungsnetz);

                        // Restore per-Anlage Schaltschrank-Board.
                        anlageTabs[i].Schaltschrank.ApplyDto(dto.Anlagen[i].Schaltschrank);

                        // Kopfangaben des Wartungsdokuments (ältere Dateien: Startwerte).
                        anlageTabs[i].MaintenanceDocument.ApplyDto(dto.Anlagen[i].Wartungsdokument);

                        // Restore per-Anlage Inbetriebnahme / Messprotokoll data.
                        // For backward compat: old project files stored this at project level
                        // (dto.Inbetriebnahme); migrate that value into the first Anlage if needed.
                        var ibDto = dto.Anlagen[i].Inbetriebnahme
                                    ?? (i == 0 ? dto.Inbetriebnahme : null);
                        if (ibDto != null)
                            RestoreInbetriebnahme(anlageTabs[i].Inbetriebnahme, ibDto);
                    }

                    // Restore material import sessions for audit trail and traceability.
                    // Sessions are restored into the appropriate Anlage's ImportSessionService.
                    if (dto.MaterialImportSessions != null && dto.MaterialImportSessions.Count > 0)
                    {
                        foreach (var sessionDto in dto.MaterialImportSessions)
                        {
                            var session = Services.Import.MaterialImportSessionMapper.FromDto(sessionDto);

                            // Find the Anlage this session belongs to (if specified)
                            // Match by stable AnlageId first; fall back to Name for legacy sessions.
                            var targetAnlage = anlageTabs.FirstOrDefault(a => a.AnlageId == sessionDto.AnlageId)
                                ?? anlageTabs.FirstOrDefault(a => a.Anlage.Name == sessionDto.AnlageId);

                            // If no specific Anlage is found, restore to the first Anlage (backward compat)
                            if (targetAnlage == null && anlageTabs.Count > 0)
                            {
                                targetAnlage = anlageTabs[0];
                            }

                            // Restore the session into the ImportSessionService
                            targetAnlage?.MaterialWorkspace.ImportSessionService.RestoreSession(session);
                        }
                    }
                }

                // Projektweite Vorblätter zur Ausschreibung wiederherstellen.
                // Muss NACH dem Anlagen-Restore laufen, damit die ANL.*-Sektionen
                // (Anlage-/Funktionsbeschrieb) den Anlagen zugeordnet werden können.
                ProjektTab.Vorblaetter.ApplyDto(dto.Vorblaetter);

                // Floor plan (Grundriss) restore
                if (dto.FloorPlan != null)
                {
                    var fpDto = dto.FloorPlan;
                    var plan = new Services.Schema.ImportedFloorPlan(
                        fpDto.Lines.Select(l => new Services.Schema.FloorPlanLine(l.X1, l.Y1, l.X2, l.Y2, l.Layer)).ToList(),
                        fpDto.Texts.Select(t => new Services.Schema.FloorPlanText(t.X, t.Y, t.Content, t.Height, t.Layer)).ToList(),
                        fpDto.OriginalWidthMm,
                        fpDto.OriginalHeightMm);

                    var roomData = fpDto.Rooms.Select(r => (
                        RoomId: r.RoomId,
                        Name: r.Name,
                        Nutzung: (string?)r.Nutzung,
                        AreaM2: r.AreaM2,
                        Polygon: r.Polygon.Select(p => (p.X, p.Y)).ToList()
                    )).ToList();

                    ProjektTab.Grundriss.RestoreFromData(
                        plan, roomData,
                        fpDto.UnitScaleToMm > 0 ? fpDto.UnitScaleToMm : 1.0);
                }

                // 5) Backward compat: old project files store schema at ProjectDto level (no AnlageDto.Schema).
                //    Apply the global schema to the currently selected anlage.
                bool hasPerAnlageSchema = dto.Anlagen != null
                    && dto.Anlagen.Count > 0
                    && dto.Anlagen.Any(a => a.Schema != null);
                if (!hasPerAnlageSchema)
                    Schema.ApplyProjectDto(dto, recalc: false);

                // Remove auto-rows from any previous schema state
                Schema.DuctLoss.RemoveAutoRows();
            }
            finally
            {
                _suppressRecalc = false;
            }

            _currentProjectPath = fileName;

            // Alle Anlagen rechnen, nicht nur die gewählte: Übersicht, Wirtschaftlichkeit und
            // Projektprüfung summieren über alle Anlagen und zeigten sonst bis zum ersten Besuch
            // jedes Anlagen-Tabs Nullen für die übrigen.
            RecalcAllAnlagen();
            Schema.RebuildUmluftLinks();
            Schema.DevicesView?.Refresh();
            Notifications.EndSuppress();
            ChangeLogService.Instance.EndSuppress();

            // Navigate to the Dashboard (Projekt start view) on project open.
            SelectedMainTab = 0;
            SelectedTopLevelTab = ProjektTab;
            ProjektTab.SelectedSubTab = NavigationIndex.Projekt_Dashboard;

            // Registry: opened
            // Eine wiederhergestellte Sicherung ist kein Projekt des Anwenders: weder in die Liste
            // der zuletzt geöffneten Projekte aufnehmen noch die Sicherung löschen – sie ist bis
            // zum Speichern der einzige Stand der Arbeit.
            if (!wiederherstellung)
            {
                ProjectRegistry.TouchOpened(fileName);
                ReloadRecentProjects();
                _autosaveService.ClearRecovery();
            }

            // Ausgangsstand für die Rückfrage: Der geladene Stand gilt als gespeichert. Eine
            // wiederhergestellte Sicherung liegt in keiner Datei des Anwenders.
            if (wiederherstellung)
                _aenderungen.MerkeUngespeichert();
            else
                MerkeGespeichertenStand();

            Log.Information("Projekt geladen: {Path}", fileName);
        }
        catch (Exception ex)
        {
            Notifications.EndSuppress();
            ChangeLogService.Instance.EndSuppress();
            Log.Error(ex, "Projekt laden fehlgeschlagen: {Path}", fileName);
            _dialogService.ShowError($"Laden fehlgeschlagen:\n{ex.Message}", "Fehler");
        }
    }

    [RelayCommand] 
    private void OpenNutzungsdaten()
    {
        var dlg = new NutzungsdatenDialog
        {
            Owner = WindowHelper.FindMainWindow(),
            DataContext = this
        };
        dlg.ShowDialog();
    }

    [RelayCommand]
    private void OpenApparateBibliothek()
    {
        var dlg = new ApparateBibliothekDialog
        {
            Owner = WindowHelper.FindMainWindow(),
            DataContext = ApparateBibliothek
        };
        dlg.ShowDialog();
    }

    [RelayCommand]
    private void OpenKlimadaten()
    {
        var dlg = new KlimadatenDialog(this)
        {
            Owner = WindowHelper.FindMainWindow()
        };
        dlg.ShowDialog();
    }

    [RelayCommand]
    private void OpenVorgaben()
    {
        var dlg = new VorgabenDialog
        {
            Owner = WindowHelper.FindMainWindow()
        };
        dlg.ShowDialog();

        if (dlg.Gespeichert)
            EigeneVorgabenUebernehmen();
    }

    /// <summary>
    /// Rechnet das geöffnete Projekt mit den eigenen Vorgaben neu, nachdem sie geändert
    /// wurden: Luftmengen der Räume, Richtgeschwindigkeiten, Leitungsnetz, Energie und Behaglichkeit.
    /// </summary>
    public void EigeneVorgabenUebernehmen()
    {
        foreach (var raum in Rooms.Rooms)
            raum.RefreshLuftraten();

        foreach (var anlage in Anlagenauslegung.Anlagen)
            anlage.Schema.DuctLoss.RichtwerteNeuLesen();

        ThermalComfort.Recalculate();
        RecalcAllAnlagen();

        // Formstück-Beiwerte, Auslass-Druckverlust und R-Grenze wirken im Leitungsnetz
        foreach (var tab in TopLevelTabs.OfType<AnlageContentVm>())
            tab.Leitungsnetz.RunAnalyze();

        // Der WRG-Richtwert wirkt nur in der energetischen Bewertung
        foreach (var anlage in Anlagenauslegung.Anlagen)
            anlage.Schema.EnergyReport.Recalc();
    }

    [RelayCommand]
    private void OpenReportBuilder()
    {
        var vm = new ReportBuilderViewModel(this);

        var dlg = new ReportBuilderDialog
        {
            Owner = WindowHelper.FindMainWindow(),
            DataContext = vm
        };

        dlg.ShowDialog();
    }

    [RelayCommand]
    private void AddNutzungsdatensatz()
    {
        var row = new NutzungsdatenRowViewModel { Nutzung = "" };

        row.PropertyChanged += OnNutzungsdatenRowChanged;

        Nutzungsdaten.Add(row);
        SelectedNutzungsdatensatz = row; // optional, aber praktisch

        ScheduleSaveNutzungsdaten();
    }


    [RelayCommand]
    private void RemoveSelectedNutzungsdatensatz()
    {
        if (SelectedNutzungsdatensatz is null) return;

        // leak-frei abmelden
        SelectedNutzungsdatensatz.PropertyChanged -= OnNutzungsdatenRowChanged;

        Nutzungsdaten.Remove(SelectedNutzungsdatensatz);
        SelectedNutzungsdatensatz = null;

        ScheduleSaveNutzungsdaten();
    }

    public ObservableCollection<Persistence.NutzungsdatenSetDto> NutzungsdatenSets { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveSelectedNutzungsdatenSetCommand))]
    [NotifyCanExecuteChangedFor(nameof(RenameSelectedNutzungsdatenSetCommand))]
    [NotifyCanExecuteChangedFor(nameof(DuplicateSelectedNutzungsdatenSetCommand))]
    private Persistence.NutzungsdatenSetDto? selectedNutzungsdatenSet;


    private readonly DispatcherTimer _saveNutzungsdatenTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };


    /// <summary>
    /// Der vollständige Stand des Projekts – für das Speichern und für die automatische
    /// Sicherung. Beide schreiben dasselbe: Eine Sicherung, der Räume oder Anlagen fehlen,
    /// stellt nichts wieder her.
    /// </summary>
    private ProjectDto BuildProjectDto()
    {
        // Die Angaben der obersten Ebene (Stand vor der Anlagenliste, für ältere Dateien) stammen
        // immer von der ersten Anlage, nicht von der gerade gewählten: Der Inhalt der Datei darf
        // nicht davon abhängen, welcher Tab offen ist – sonst gälte das Projekt nach einem blossen
        // Tab-Wechsel als geändert.
        var ersteAnlage = TopLevelTabs.OfType<AnlageContentVm>().FirstOrDefault()?.Anlage.Schema ?? Schema;
        var dto = ersteAnlage.ToProjectDto();

        dto.AnlagenHoehe_m_text = AnlagenInfo.AnlagenHoehe_m;
        dto.Volumenstrom_m3h_text = AnlagenInfo.Volumenstrom_m3h;

        dto.AnlagenStandort = AnlagenInfo.AnlagenStandort;
        dto.Plz = AnlagenInfo.Plz;
        dto.KlimaStation = AnlagenInfo.KlimaStation;
        dto.Sachbearbeiter = AnlagenInfo.Sachbearbeiter;
        dto.ProjektName = AnlagenInfo.ProjektName;

        var w = ProjektTab.Wirtschaftlichkeit;
        dto.LccStrompreisChfPerKwh = w.StrompreisChfPerKwh;
        dto.LccWaermepreisChfPerKwh = w.WaermepreisChfPerKwh;
        dto.LccBetrachtungszeitraumJahre = w.BetrachtungszeitraumJahre;
        dto.LccWrgMehrinvestitionChf = w.WrgMehrinvestitionChf;

        dto.BehaglichkeitEingaben = ThermalComfort.EingabenFuerDatei();
        dto.WrgVergleich = WrgAnalysis.ToDto();

        dto.Geschosse = AnlagenInfo.Geschosse
            .Where(r => !string.IsNullOrWhiteSpace(r.Geschoss) || !string.IsNullOrWhiteSpace(r.LichteHoehe_m))
            .Select(r => new GeschossHoeheDto
            {
                Geschoss = r.Geschoss?.Trim(),
                LichteHoehe_m_text = r.LichteHoehe_m?.Trim()
            })
            .ToList();

        dto.Revisionen = AnlagenInfo.Revisionen
            .Where(r => !string.IsNullOrWhiteSpace(r.Index)
                     || !string.IsNullOrWhiteSpace(r.Datum)
                     || !string.IsNullOrWhiteSpace(r.Aenderung))
            .Select(r => new RevisionEntryDto
            {
                Index = r.Index?.Trim(),
                Datum = r.Datum?.Trim(),
                Bearbeiter = r.Bearbeiter?.Trim(),
                Aenderung = r.Aenderung?.Trim()
            })
            .ToList();

        // Änderungsprotokoll (Issue #432) — bereits neueste-zuerst und auf 200 begrenzt.
        // In BuildProjectDto (nicht nur SaveProjectAsync), damit auch der Autosave es sichert.
        dto.ChangeLog = ChangeLogService.Instance.Entries
            .Select(c => new ChangeLogEntryDto
            {
                User = c.User,
                Timestamp = c.Timestamp,
                Tab = c.Tab,
                Subject = c.Subject,
                OldValue = c.OldValue,
                NewValue = c.NewValue,
            })
            .ToList();

        dto.AulSommer.TC = Temperaturen.AulSommer.TC;
        dto.AulSommer.RhPercent = Temperaturen.AulSommer.RhPercent;
        dto.AblSommer.TC = Temperaturen.AblSommer.TC;
        dto.AblSommer.RhPercent = Temperaturen.AblSommer.RhPercent;
        dto.AulWinter.TC = Temperaturen.AulWinter.TC;
        dto.AulWinter.RhPercent = Temperaturen.AulWinter.RhPercent;
        dto.AblWinter.TC = Temperaturen.AblWinter.TC;
        dto.AblWinter.RhPercent = Temperaturen.AblWinter.RhPercent;


        // Nutzungsdaten (Stammdaten-Library)
        dto.Nutzungsdaten = Nutzungsdaten
            .Where(r => !string.IsNullOrWhiteSpace(r.Nutzung))
            .Select(r => new NutzungsdatenDto
            {
                Nutzung = r.Nutzung?.Trim(),
                VdotProPerson_m3h = r.VdotProPerson_m3h,
                VdotProFlaeche_m3hm2 = r.VdotProFlaeche_m3hm2,
                TSoll_C = r.TSoll_C,
                RhSoll_pct = r.RhSoll_pct,
                Lh_dB = r.Lh_dB,
                PhiInt_Wm2 = r.PhiInt_Wm2,
                GInt_ghm2 = r.GInt_ghm2,
                PhiP_Wp = r.PhiP_Wp,
                GP_ghp = r.GP_ghp,
                DeltaT_SupIda_K = r.DeltaT_SupIda_K,

                Bemerkung = r.Bemerkung
            })
            .ToList();

        // Raumbuch
        // Leere Zeilen (weder Bezeichnung noch Nutzung, Nummer, Fläche oder Personen) werden
        // nicht gespeichert; jede Zeile mit Inhalt bleibt erhalten.
        dto.Rooms = Rooms.Rooms
            .Where(r => !string.IsNullOrWhiteSpace(r.Name) || !string.IsNullOrWhiteSpace(r.Nutzung)
                     || !string.IsNullOrWhiteSpace(r.Raumnummer) || r.Area_m2 > 0 || r.Persons > 0)
            .Select(r => r.ToDto())
            .ToList();

        // Verwaltete Bereiche/Zonen des Raumbuchs
        dto.Bereiche = Rooms.Bereiche.ToList();

        // Floor plan (Grundriss)
        var grundriss = ProjektTab.Grundriss;
        if (grundriss.FloorPlanData != null)
        {
            var fp = grundriss.FloorPlanData;
            dto.FloorPlan = new Persistence.FloorPlanDataDto
            {
                OriginalWidthMm = fp.OriginalWidthMm,
                OriginalHeightMm = fp.OriginalHeightMm,
                UnitScaleToMm = grundriss.UnitScaleToMm,
                Lines = fp.Lines.Select(l => new Persistence.FloorPlanLineDto
                {
                    X1 = l.X1, Y1 = l.Y1, X2 = l.X2, Y2 = l.Y2, Layer = l.Layer
                }).ToList(),
                Texts = fp.Texts.Select(t => new Persistence.FloorPlanTextDto
                {
                    X = t.X, Y = t.Y, Content = t.Content, Height = t.Height, Layer = t.Layer
                }).ToList(),
                Rooms = grundriss.Rooms.Select(r => new Persistence.FloorPlanRoomDto
                {
                    RoomId = r.RoomId,
                    Name = r.Name,
                    Nutzung = r.Nutzung,
                    AreaM2 = r.AreaM2,
                    Polygon = r.RawPolygon.Select(p => new Persistence.FloorPlanPointDto { X = p.X, Y = p.Y }).ToList()
                }).ToList()
            };
        }

        // Anlagenauslegung
        dto.Anlagen = Anlagenauslegung.ToAnlagenDtos();

        // Projektweite Vorblätter zur Ausschreibung.
        dto.Vorblaetter = ProjektTab.Vorblaetter.ToDto();

        // Save per-Anlage identification info
        var anlageTabs = TopLevelTabs.OfType<AnlageContentVm>().ToList();
        for (int i = 0; i < dto.Anlagen.Count && i < anlageTabs.Count; i++)
        {
            var info = anlageTabs[i].AnlageInfo;
            dto.Anlagen[i].AnlageInfo = new Persistence.AnlageInfoDto
            {
                AnlagenNummer      = info.AnlagenNummer,
                AnlagenBezeichnung = info.AnlagenBezeichnung,
                GebaeudeBereich    = info.GebaeudeBereich,
            };

            // Save per-Anlage central component registry.
            dto.Anlagen[i].PlantComponentRegistry = anlageTabs[i].RegistryToDto();

            // Save per-Anlage manual material positions.
            dto.Anlagen[i].ManualMaterialPositions = anlageTabs[i].ManualMaterialPositionsToDto();

            // Save per-Anlage imported material positions.
            dto.Anlagen[i].ImportedMaterialPositions = anlageTabs[i].ImportedMaterialPositionsToDto();

            // Save per-Anlage assigned tender positions (snapshots).
            dto.Anlagen[i].TenderPositions = anlageTabs[i].TenderPositionsToDto();

            // Save per-Anlage "KI/Freitext"-Funktionsbeschrieb state.
            dto.Anlagen[i].FunktionsbeschriebFreitext = anlageTabs[i].FunctionalDescription.ToFreitextDto();

            // Save per-Anlage Leitungsnetz (1-Strich auf dem Grundriss).
            dto.Anlagen[i].Leitungsnetz = anlageTabs[i].Leitungsnetz.ToDto();

            // Save per-Anlage Schaltschrank-Board (nur Stammdaten + Korrektur-Offsets;
            // Knoten und Kanten werden beim Laden neu abgeleitet).
            dto.Anlagen[i].Schaltschrank = anlageTabs[i].Schaltschrank.ToDto();

            // Kopfangaben des Wartungsdokuments.
            dto.Anlagen[i].Wartungsdokument = anlageTabs[i].MaintenanceDocument.ToDto();

            // Save per-Anlage Inbetriebnahme / Messprotokoll data.
            var ib = anlageTabs[i].Inbetriebnahme;
            dto.Anlagen[i].Inbetriebnahme = new Persistence.InbetriebnahmeDto
            {
                Pruefer       = ib.Pruefer,
                DatumMessung  = ib.DatumMessung,
                AuftragNummer = ib.AuftragNummer,
                MaengelListe  = ib.MaengelListe,
                Messpunkte    = ib.Messpunkte
                    .Select(m => new Persistence.MesspunktDto
                    {
                        Nr               = m.Nr,
                        Bezeichnung      = m.Bezeichnung,
                        MesspunktOrt     = m.MesspunktOrt,
                        Einheit          = m.Einheit,
                        SollWert         = m.SollWert,
                        IstWert          = m.IstWert,
                        EinreguliertWert = m.EinreguliertWert,
                        Status           = m.Status.ToString(),
                        Bemerkung        = m.Bemerkung
                    })
                    .ToList()
            };
        }

        // Collect all material import sessions from all Anlage tabs for audit trail
        var allSessions = new List<MaterialImportSessionDto>();
        foreach (var anlageTab in anlageTabs)
        {
            var sessions = anlageTab.MaterialWorkspace.ImportSessionService.GetAllSessions();
            foreach (var session in sessions)
            {
                allSessions.Add(Services.Import.MaterialImportSessionMapper.ToDto(session));
            }
        }
        dto.MaterialImportSessions = allSessions;

        return dto;
    }

    /// <summary>
    /// „Datei → Projekte…" / Dashboard „Alle…": öffnet das Projektwahl-Fenster
    /// (dasselbe wie beim App-Start) im Projektwechsel-Modus und wendet die
    /// Auswahl direkt an. Ersetzt den früheren ProjectsDialog.
    /// </summary>
    [RelayCommand]
    private void OpenProjects()
    {
        var win = new Dialogs.StartProjectWindow(projectSwitchMode: true)
        {
            Owner = WindowHelper.FindMainWindow()
        };

        if (win.ShowDialog() != true || win.Choice is null) return;

        switch (win.Choice.Action)
        {
            case Models.StartProjectAction.OpenPath when win.Choice.Path is not null:
                OpenProjectFile(win.Choice.Path);
                break;

            case Models.StartProjectAction.OpenSample when win.Choice.Path is not null:
                var sample = SampleProjects.FirstOrDefault(s => s.Path == win.Choice.Path);
                if (sample is not null) OpenSampleProject(sample);
                break;

            case Models.StartProjectAction.NewProject when win.Choice.NewProjectData is not null:
                if (NeuesProjektAnlegen())
                    ApplyNewProjectData(win.Choice.NewProjectData);
                break;
        }

        ReloadRecentProjects();
    }

    [RelayCommand]
    private void OpenSelectedRecentProject()
    {
        if (SelectedRecentProject is null) return;
        if (!System.IO.File.Exists(SelectedRecentProject.Path))
        {
            _dialogService.ShowWarning("Datei existiert nicht mehr:\n" + SelectedRecentProject.Path, "Projekt");
            return;
        }

        LoadProjectFromPath(SelectedRecentProject.Path);
    }

    [RelayCommand]
    private async Task Recalc()
    {
        IsCalculating = true;
        try
        {
            await Task.Run(RunRecalc);
        }
        finally
        {
            IsCalculating = false;
        }
    }

    [RelayCommand]
    private void OpenSettings()
    {
        var dlg = new SettingsDialog
        {
            Owner = WindowHelper.FindMainWindow()
        };
        dlg.ShowDialog();
    }

    [RelayCommand]
    private void ExportExcel()
    {
        var dlg = new SaveFileDialog
        {
            Filter = "Excel-Datei (*.xlsx)|*.xlsx|CSV-Datei (*.csv)|*.csv|Alle Dateien (*.*)|*.*",
            DefaultExt = ".xlsx",
            Title = "Raumbuch exportieren"
        };
        StartOrdner.FuerExport(dlg);

        if (dlg.ShowDialog() != true) return;

        try
        {
            var exportService = new ExcelExportService();
            var rooms = Rooms.Rooms.ToList();

            if (dlg.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                exportService.ExportRaumbuchCsv(dlg.FileName, rooms);
            else
                exportService.ExportRaumbuchExcel(dlg.FileName, rooms);
        }
        catch (Exception ex)
        {
            _dialogService.ShowError($"Export fehlgeschlagen:\n{ex.Message}", "Fehler");
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = dlg.FileName,
                UseShellExecute = true
            });
        }
        catch
        {
            // Datei öffnen ist optional; Export war erfolgreich
        }
    }

    /// <summary>
    /// Materialauszug einer Anlage für den Excel-/CSV-Export: die aus Schema, Druckverlusttabelle
    /// und Leitungsnetz abgeleiteten Mengen und dazu die manuellen und importierten Positionen.
    /// Jede Zeile nennt ihre Quelle. (Der PDF-Bericht führt nur die manuellen und importierten
    /// Positionen.)
    /// </summary>
    internal static IReadOnlyList<Services.MaterialauszugSnapshot> MaterialauszugFuerExport(AnlageContentVm anlage)
    {
        var additionalProviders = new List<Services.Material.IMaterialPositionProvider>();

        if (anlage.ManualMaterialPositions.Count > 0)
        {
            additionalProviders.Add(new Services.Material.ManualMaterialProvider(anlage.ManualMaterialPositions));
        }

        if (anlage.ImportedMaterialPositions.Count > 0)
        {
            additionalProviders.Add(new Services.Material.ImportedMaterialProviderFromCollection(anlage.ImportedMaterialPositions));
        }

        // Kanal-Aufmass aus dem Leitungsnetz-Tab (Längen je Dimension, Bögen, T-Stücke, Auslässe) –
        // zuerst neu rechnen, damit das Aufmass zur aktuellen Zeichnung gehört.
        anlage.Leitungsnetz.RunAnalyze();
        additionalProviders.Add(new Services.Material.LeitungsnetzMaterialProvider(anlage.Leitungsnetz));

        return Services.MaterialauszugService.BuildForAnlage(
            anlage.Title,
            anlage.Schema,
            additionalProviders);
    }

    [RelayCommand]
    private void ExportMaterialauszug()
    {
        var dlg = new SaveFileDialog
        {
            Filter = "Excel-Datei (*.xlsx)|*.xlsx|CSV-Datei (*.csv)|*.csv|Alle Dateien (*.*)|*.*",
            DefaultExt = ".xlsx",
            Title = "Materialauszug exportieren"
        };
        StartOrdner.FuerExport(dlg);

        if (dlg.ShowDialog() != true) return;

        // Aus einer Anlage heraus: diese Anlage. Aus dem Projekt heraus: alle Anlagen, je ein Blatt.
        var anlagen = SelectedTopLevelTab is AnlageContentVm gewaehlt
            ? new List<AnlageContentVm> { gewaehlt }
            : TopLevelTabs.OfType<AnlageContentVm>().ToList();

        if (anlagen.Count == 0)
        {
            _dialogService.ShowError("Keine Anlage vorhanden.", "Fehler");
            return;
        }

        try
        {
            var exportService = new ExcelExportService();
            var snapshots = anlagen.SelectMany(MaterialauszugFuerExport).ToList();

            if (dlg.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                exportService.ExportMaterialauszugCsv(dlg.FileName, snapshots);
            else
                exportService.ExportMaterialauszugExcel(dlg.FileName, snapshots);
        }
        catch (Exception ex)
        {
            _dialogService.ShowError($"Export fehlgeschlagen:\n{ex.Message}", "Fehler");
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = dlg.FileName,
                UseShellExecute = true
            });
        }
        catch
        {
            // Datei öffnen ist optional; Export war erfolgreich
        }
    }

    // ── PLZ → Klimastation automatisch anwenden ──────────────────────────
    private void ApplyKlimaStation(Models.KlimaStation s)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;

        if (s.TempSommer_Wert is double tS)    Temperaturen.AulSommer.TC        = tS.ToString("0.0", inv);
        if (s.FeuchteSommer_Wert is double rS) Temperaturen.AulSommer.RhPercent = rS.ToString("0.#", inv);
        if (s.TempWinter_Wert is double tW)    Temperaturen.AulWinter.TC        = tW.ToString("0.0", inv);
        if (s.FeuchteWinter_Wert is double rW) Temperaturen.AulWinter.RhPercent = rW.ToString("0.#", inv);

        if (s.HoeheM_Wert is double hoehe) AnlagenInfo.AnlagenHoehe_m = hoehe.ToString("0.#", inv);
        AnlagenInfo.KlimaStation = s.Anzeigename;

        // Heizgradtage gelten für den Standort und damit für alle Anlagen des Projekts
        if (s.Heizgradtage_Wert is double hgt && hgt > 0)
        {
            foreach (var anlage in Anlagenauslegung.Anlagen)
                anlage.Schema.EnergyReport.Heizgradtage = hgt;
        }

        if (RecalcCommand.CanExecute(null))
            RecalcCommand.Execute(null);
    }

}
