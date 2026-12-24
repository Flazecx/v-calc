using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.Domain.Tender;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Persistence.Tender;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Services.Tender;
using Lueftungstool.Wpf.ViewModels.Navigation;
using Lueftungstool.Wpf.ViewModels.Tender;
using Lueftungstool.Wpf.Views.Tender;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel for a single Anlage top-level tab.
/// Owns the full per-Anlage domain context:
/// <see cref="Schema"/>, <see cref="ControlConcept"/>, <see cref="PlantComponentRegistry"/>,
/// <see cref="FunctionalDescription"/>, <see cref="MaintenanceDocument"/>,
/// <see cref="Inbetriebnahme"/>, and <see cref="FunctionAndControl"/>.
/// Project-level data (<see cref="Anlagenauslegung"/>, <see cref="Temperaturen"/>)
/// is injected as a shared read-only reference; all document-module state is exclusive
/// to this instance and is never shared across Anlagen.
/// </summary>
public partial class AnlageContentVm : ObservableObject, IDisposable
{
    /// <summary>The underlying Anlage data model.</summary>
    public AnlageViewModel Anlage { get; }

    /// <summary>Per-Anlage schema (Schema, HX, Druckverlust, Schall, Regeltechnik).</summary>
    public SchemaViewModel Schema => Anlage.Schema;

    /// <summary>Stable non-editable technical identity for this Anlage. Mirrors <see cref="AnlageViewModel.AnlageId"/>.</summary>
    public string AnlageId => Anlage.AnlageId;

    /// <summary>Tab header label – mirrors the Anlage's name.</summary>
    public string Title => Anlage.Name;

    /// <summary>System sizing ViewModel (shared; the selected Anlage is set on tab switch).</summary>
    public SystemSizingViewModel Anlagenauslegung { get; }

    /// <summary>Global outside / return air temperature and humidity inputs.</summary>
    public TemperaturenViewModel Temperaturen { get; }

    /// <summary>Functional description document (per-Anlage; owns its own state).</summary>
    public FunctionalDescriptionViewModel FunctionalDescription { get; }

    /// <summary>Maintenance document (per-Anlage; owns its own state).</summary>
    public MaintenanceDocumentViewModel MaintenanceDocument { get; }

    /// <summary>Commissioning / measurement protocol (per-Anlage; owns its own state).</summary>
    public InbetriebnahmeViewModel Inbetriebnahme { get; }

    /// <summary>Per-Anlage identification fields (AnlagenNummer, AnlagenBezeichnung, GebaeudeBereich).</summary>
    public AnlageInfoVm AnlageInfo { get; }

    /// <summary>
    /// Per-Anlage control-concept definition for "Funktion &amp; Regelung".
    /// <para>
    /// The value is automatically derived from <see cref="Schema"/> by
    /// <see cref="Lueftungstool.Wpf.Services.SchemaToControlConceptMapper"/>.
    /// It updates whenever devices, WRG settings, or Regeltechnik flags change,
    /// so there is no manual parallel maintenance path.
    /// </para>
    /// </summary>
    public ControlConceptDefinition ControlConcept => Schema.DerivedControlConcept;

    /// <summary>
    /// Unified "Funktion &amp; Regelung" module ViewModel.
    /// Provides a single entry-point for the combined Regeltechnik + Funktionsbeschrieb
    /// module, ensuring both sub-tabs share the same per-Anlage data sources.
    /// </summary>
    public FunctionAndControlViewModel FunctionAndControl { get; }

    /// <summary>
    /// Material workspace for managing imported and manual material positions.
    /// Provides access to CAD import, review workflow, and manual material entry.
    /// </summary>
    public MaterialWorkspaceViewModel MaterialWorkspace { get; }

    /// <summary>
    /// Tender workspace for the Ausschreibung module.
    /// Provides catalog search, manual position assignment, and management of the
    /// per-Anlage assigned tender positions.
    /// </summary>
    public TenderWorkspaceViewModel TenderWorkspace { get; }

    /// <summary>
    /// 1-Strich-Leitungsnetz dieser Anlage (Leitungsnetz-Tab): Auslässe auf dem
    /// Grundriss, ZUL/ABL getrennt. Ohne injizierte Instanz (Tests) entsteht ein
    /// leeres Netz ohne Grundriss-Anbindung.
    /// </summary>
    public Leitungsnetz.LeitungsnetzViewModel Leitungsnetz { get; }

    /// <summary>
    /// Schaltschrank-Board dieser Anlage (Schaltschrank-Tab): Anschlussübersicht
    /// Schrank ↔ Geräte, abgeleitet aus der I/O-Liste. Ohne injizierte Instanz
    /// (Tests) entsteht ein leeres Board ohne Schema-Anbindung.
    /// </summary>
    public Elektro.SchaltschrankViewModel Schaltschrank { get; }

    /// <summary>
    /// Per-Anlage central component registry.
    /// <para>
    /// This collection is the single source of truth for all document-relevant
    /// components of this Anlage. It can hold entries derived from multiple sources
    /// (schema devices, control concept, manual additions) and is shared by all
    /// document modules (Funktionsbeschrieb, Wartungsdokument, Inbetriebnahme) so
    /// that each module works from the same Datenbasis without maintaining its own
    /// parallel component list.
    /// </para>
    /// </summary>
    public ObservableCollection<PlantComponentEntry> PlantComponentRegistry { get; } = new();

    /// <summary>
    /// Per-Anlage manual material positions.
    /// <para>
    /// This collection holds material positions that were manually added by the user
    /// through the component template system. These positions are included in the
    /// Materialauszug alongside auto-derived positions from schema, pressure loss,
    /// and plant registry sources.
    /// </para>
    /// </summary>
    public ObservableCollection<MaterialPosition> ManualMaterialPositions { get; } = new();

    /// <summary>
    /// Per-Anlage imported material positions with review state.
    /// <para>
    /// This collection holds material positions that were imported from CAD Excel files
    /// and have been normalized. Positions go through a review workflow and only those
    /// with ReviewDecision.Accepted are included in the final Materialauszug.
    /// Provenance and review state are preserved for traceability.
    /// </para>
    /// </summary>
    public ObservableCollection<ImportedMaterialPosition> ImportedMaterialPositions { get; } = new();

    /// <summary>
    /// Per-Anlage manually assigned tender positions (snapshots).
    /// <para>
    /// Each entry is an independent copy of the catalog position at the time of assignment.
    /// These positions are stored inside the project file and are not linked to the
    /// global tender catalog. Loading them does not require the catalog to be present.
    /// </para>
    /// </summary>
    public ObservableCollection<AssignedTenderPosition> TenderPositions { get; } = new();

    /// <summary>Currently active sub-tab index within this Anlage tab.</summary>
    [ObservableProperty] private int selectedSubTab;

    // Reihenfolge muss mit dem inneren TabControl in MainWindow.xaml und den
    // NavigationIndex.Anlage_*-Konstanten übereinstimmen (Test: NavigationIndexAnlageTests).
    // Neue Tabs IMMER am Ende anhängen (kein Index-Shift; Sidebar-Gruppierung ist frei).
    internal static readonly string[] SubTabLabels =
    {
        "Anlageninfo", "Temperaturen", "Schema", "HX (T-x)",
        "Druckverlust", "Schall", "Funktion & Regelung",
        "Wartungsdokument", "Inbetriebnahme", "Material", "Ausschreibungstexte",
        "Leitungsnetz", "Schaltschrank"
    };

    /// <summary>Human-readable name of the currently selected sub-tab, used by the breadcrumb bar.</summary>
    public string SubTabName =>
        SelectedSubTab >= 0 && SelectedSubTab < SubTabLabels.Length
            ? SubTabLabels[SelectedSubTab]
            : string.Empty;

    // ── Sidebar Navigation ──

    public ObservableCollection<SidebarGroupVm> SidebarGroups { get; } = new();

    [ObservableProperty] private SidebarItemVm? selectedSidebarItem;

    [ObservableProperty] private bool isSidebarExpanded = true;

    private bool _syncingSelection;

    private List<SidebarItemVm> _allSidebarItems = new();

    partial void OnSelectedSubTabChanged(int value)
    {
        OnPropertyChanged(nameof(SubTabName));
        if (_syncingSelection) return;
        _syncingSelection = true;
        try
        {
            var match = _allSidebarItems.FirstOrDefault(i => i.SubTabIndex == value);
            if (match != null)
                SelectedSidebarItem = match;
        }
        finally { _syncingSelection = false; }
    }

    partial void OnSelectedSidebarItemChanged(SidebarItemVm? value)
    {
        if (value == null) return;
        // Markierung immer nachführen, auch wenn der Wechsel von SelectedSubTab ausgeht
        // (Schnellzugriff in der Anlageninfo, Befehlspalette): sonst bleibt sie am alten Eintrag.
        foreach (var item in _allSidebarItems)
            item.IsSelected = ReferenceEquals(item, value);
        if (_syncingSelection) return;
        _syncingSelection = true;
        try { SelectedSubTab = value.SubTabIndex; }
        finally { _syncingSelection = false; }
    }

    private void BuildSidebarGroups()
    {
        var info   = new SidebarItemVm("Anlageninfo",  "", "Grundlagen", 0);
        var temp   = new SidebarItemVm("Temperaturen", "", "Grundlagen", 1);
        var schema = new SidebarItemVm("Schema",       "", "Berechnung", 2);
        var hx     = new SidebarItemVm("HX (T-x)",    "", "Berechnung", 3);
        var druck  = new SidebarItemVm("Druckverlust", "\uEC4A", "Berechnung", 4);
        var schall = new SidebarItemVm("Schall",       "", "Berechnung", 5);
        var fr     = new SidebarItemVm("Funktion & Regelung", "", "Dokumentation", 6);
        var wart   = new SidebarItemVm("Wartungsdokument", "", "Dokumentation", 7);
        var ibn    = new SidebarItemVm("Inbetriebnahme", "", "Dokumentation", 8);
        var mat    = new SidebarItemVm("Materialauszug",     "", "Ausschreibung", 9);
        var auss   = new SidebarItemVm("Ausschreibungstexte", "", "Ausschreibung", 10);

        // Tab-Index 11 (am Ende angehängt → kein Index-Shift), Sidebar fachlich bei "Berechnung".
        var netz = new SidebarItemVm("Leitungsnetz", "", "Berechnung", 11);

        // Tab-Index 12 (am Ende angehaengt), Sidebar bei "Dokumentation" neben
        // "Funktion & Regelung" — das Board leitet sich aus derselben MSRL-Datenbasis
        // ab.
        var schrank = new SidebarItemVm("Schaltschrank", "\uE9E9", "Dokumentation", 12);

        SidebarGroups.Clear();
        SidebarGroups.Add(new SidebarGroupVm("Grundlagen", info, temp));
        SidebarGroups.Add(new SidebarGroupVm("Berechnung", schema, hx, druck, netz, schall));
        SidebarGroups.Add(new SidebarGroupVm("Dokumentation", fr, schrank, wart, ibn));
        SidebarGroups.Add(new SidebarGroupVm("Ausschreibung", auss, mat));

        _allSidebarItems = new List<SidebarItemVm> { info, temp, schema, hx, druck, netz, schall, fr, schrank, wart, ibn, mat, auss };

        info.IsSelected = true;
        SelectedSidebarItem = info;
    }

    /// <summary>Navigates to a specific sub-tab by index. Used by AnlageInfoView quick-nav buttons.</summary>
    [RelayCommand]
    private void SetSubTab(string? indexStr)
    {
        if (int.TryParse(indexStr, out var idx) && idx >= 0 && idx < SubTabLabels.Length)
            SelectedSubTab = idx;
    }

    private bool _disposed;

    /// <summary>
    /// Number of schema devices in this Anlage.
    /// Updates reactively when devices are added or removed.
    /// </summary>
    public int DeviceCount => Schema.Devices.Count;

    /// <summary>
    /// Total IO point count (DI + DO + AI + AO) derived from the schema's IO list.
    /// </summary>
    public int IoTotalCount => Schema.IoTotalCount;

    /// <summary>True when WRG is configured and active in this Anlage's schema.</summary>
    public bool WrgActive => Schema.WrgEnabled;

    /// <summary>
    /// Short status summary for dashboard and overview display.
    /// Example: "3 Geräte · WRG · 12 IO"
    /// </summary>
    public string StatusSummary
    {
        get
        {
            var parts = new System.Collections.Generic.List<string>();
            int dev = Schema.Devices.Count;
            if (dev > 0) parts.Add($"{dev} {(dev == 1 ? "Gerät" : "Geräte")}");
            if (Schema.WrgEnabled) parts.Add("WRG");
            int io = Schema.IoTotalCount;
            if (io > 0) parts.Add($"{io} IO");
            return parts.Count > 0 ? string.Join(" · ", parts) : "Leer";
        }
    }

    // ── Dashboard-Technische Kennzahlen ──

    /// <summary>Design volume flow for this Anlage [m³/h].</summary>
    public double DesignVdot_m3h => Anlage.DesignVdot_m3h;

    /// <summary>Supply side total pressure loss [Pa].</summary>
    public double SupplyPressureLoss_Pa => Schema.DuctLoss.TotalSupplyPa;

    /// <summary>Exhaust side total pressure loss [Pa].</summary>
    public double ExhaustPressureLoss_Pa => Schema.DuctLoss.TotalExhaustPa;

    /// <summary>Rückwärmzahl in %, mit der die energetische Bewertung der Anlage rechnet.</summary>
    public double WrgEfficiency_Pct => Schema.EnergyReport.WrgEfficiencyUsed;

    /// <summary>Annual heating energy saved [kWh/a].</summary>
    public double HeatingEnergySaved_kWh => Schema.EnergyReport.HeatingEnergySaved;

    /// <summary>Annual fan energy [kWh/a].</summary>
    public double FanEnergy_kWh => Schema.EnergyReport.FanEnergy;

    /// <summary>
    /// Compact technical KPI line for the dashboard card.
    /// Example: "1'200 m³/h · 340 Pa · WRG 72%"
    /// </summary>
    public string TechnicalSummary
    {
        get
        {
            var parts = new System.Collections.Generic.List<string>();
            double vdot = Anlage.DesignVdot_m3h;
            if (vdot > 0) parts.Add($"{vdot:N0} m³/h");
            double maxPa = System.Math.Max(Schema.DuctLoss.TotalSupplyPa, Schema.DuctLoss.TotalExhaustPa);
            if (maxPa > 0) parts.Add($"{maxPa:N0} Pa");
            if (Schema.WrgEnabled)
                parts.Add($"WRG {Schema.EnergyReport.WrgEfficiencyUsed:N0}%");
            return parts.Count > 0 ? string.Join(" · ", parts) : "–";
        }
    }

    /// <summary>Number of data-quality warnings for this Anlage (rooms without usage/area/persons).</summary>
    public int AnlageWarningCount
    {
        get
        {
            int count = 0;
            var rooms = Anlage.RoomAssignments.Where(ra => ra.IsAssigned).Select(ra => ra.Room);
            foreach (var r in rooms)
            {
                if (string.IsNullOrWhiteSpace(r.Nutzung)) count++;
                if (r.Area_m2 <= 0) count++;
                if (r.Persons <= 0) count++;
            }
            return count;
        }
    }

    /// <summary>
    /// Optional room lookup used by <see cref="RebuildPlantComponentRegistry"/> to
    /// resolve a room identifier to the corresponding <see cref="RoomRowViewModel"/>.
    /// Injected at construction time from the project-level room book.
    /// </summary>
    private readonly Func<string, RoomRowViewModel?> _roomLookup;

    /// <summary>
    /// Pending trigger set by event handlers that call <see cref="RebuildPlantComponentRegistry"/>
    /// directly (room link changes).  Consumed and cleared by the rebuild method.
    /// </summary>
    private ChangeTrigger? _pendingTrigger;

    private readonly AppNotificationService _notifications;

    public AnlageContentVm(
        AnlageViewModel anlage,
        SystemSizingViewModel anlagenauslegung,
        TemperaturenViewModel temperaturen,
        FunctionalDescriptionViewModel functionalDescription,
        MaintenanceDocumentViewModel maintenanceDocument,
        InbetriebnahmeViewModel inbetriebnahme,
        AnlageInfoVm? anlageInfo = null,
        Func<string, RoomRowViewModel?>? roomLookup = null,
        AppNotificationService? notifications = null,
        Leitungsnetz.LeitungsnetzViewModel? leitungsnetz = null,
        Elektro.SchaltschrankViewModel? schaltschrank = null)
    {
        Leitungsnetz = leitungsnetz ?? new Leitungsnetz.LeitungsnetzViewModel(null, null);
        Schaltschrank = schaltschrank ?? new Elektro.SchaltschrankViewModel(anlage);
        Anlage = anlage;
        Anlagenauslegung = anlagenauslegung;
        Temperaturen = temperaturen;
        FunctionalDescription = functionalDescription;
        FunctionalDescription.Schema = anlage.Schema;
        MaintenanceDocument = maintenanceDocument;
        Inbetriebnahme = inbetriebnahme;
        AnlageInfo = anlageInfo ?? new AnlageInfoVm();
        FunctionalDescription.AnlageInfo = AnlageInfo;

        // Einheitliches Funktionsbeschrieb-Dokument: das Schema braucht die
        // Detailfelder und die Komponenten-Registry für die Zusatz-Kapitel
        // (Anlagenzweck, Aufbau, Auslegungsdaten).
        anlage.Schema.FunktionsbeschriebDetails = functionalDescription.Options;
        anlage.Schema.FunktionsbeschriebRegistry = PlantComponentRegistry;
        _roomLookup = roomLookup ?? (_ => null);
        _notifications = notifications ?? AppNotificationService.Instance;

        // Leitungsnetz und Druckverlust-Tab derselben Anlage: gleicher Luftzustand, und das
        // Leitungsnetz kennt die Tabelle als Ziel für «Ergebnis übernehmen» (nur auf Knopfdruck).
        var schemaForNetz = anlage.Schema;
        // Formstück-Beiwerte, Auslass-Druckverlust und R-Grenze kommen aus den eigenen Vorgaben.
        Leitungsnetz.CalcOptionsProvider = () => EigeneVorgaben.LeitungsnetzOptionen(
            schemaForNetz.Anlagenhoehe_m, schemaForNetz.DuctLoss.AirTempC);
        Leitungsnetz.Druckverlust = schemaForNetz.DuctLoss;

        // Build the unified Funktion & Regelung module from the shared data sources.
        FunctionAndControl = new FunctionAndControlViewModel(
            schema: anlage.Schema,
            functionalDescription: functionalDescription,
            anlageName: anlage.Name,
            plantComponentRegistry: PlantComponentRegistry,
            notifications: _notifications);

        // Build the Material workspace for this Anlage.
        MaterialWorkspace = new MaterialWorkspaceViewModel(this);

        // Build the Tender workspace for this Anlage.
        TenderWorkspace = new TenderWorkspaceViewModel(this, new TenderCatalogStore());

        // Wire up dialog delegates so the Tender catalog commands open real dialogs.
        TenderWorkspace.EditDialogInvoker = pos =>
        {
            var vm = new TenderCatalogPositionEditViewModel();
            vm.LoadFrom(pos);

            // Provide existing position numbers for the non-blocking duplicate warning.
            // Exclude the current position being edited (matched by Id) so editing an
            // existing position does not warn about itself.
            vm.ExistingPositionNumbers = TenderWorkspace.CatalogResults
                .Where(p => p.Id != pos.Id)
                .Select(p => p.PositionNumber)
                .ToList();

            var dialog = new TenderCatalogPositionEditDialog(vm)
            {
                Owner = Application.Current?.MainWindow
            };
            if (dialog.ShowDialog() == true)
            {
                vm.ApplyTo(pos);
                return true;
            }
            return false;
        };

        TenderWorkspace.ConfirmationInvoker = (message, title) =>
            MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning)
                == MessageBoxResult.Yes;

        // Populate the central component registry before wiring it to the document
        // modules so that each module's initial sync sees a fully built registry.
        RebuildPlantComponentRegistry();

        // Connect ControlConcept to Wartungsdokument and Inbetriebnahme so that
        // both modules can offer suggestions derived from the same fachlichen Datenbasis.
        // Set PlantComponentRegistry after it has been populated so the initial sync
        // in each document module sees the complete registry.
        var concept = anlage.Schema.DerivedControlConcept;
        maintenanceDocument.ControlConcept = concept;
        MeldeWrgDemWartungsdokument();
        maintenanceDocument.PlantComponentRegistry = PlantComponentRegistry;
        inbetriebnahme.ControlConcept = concept;
        inbetriebnahme.PlantComponentRegistry = PlantComponentRegistry;
        functionalDescription.PlantComponentRegistry = PlantComponentRegistry;

        // Forward Name changes so the tab header updates reactively.
        anlage.PropertyChanged += OnAnlagePropertyChanged;

        // Single event from the Regeltechnik rebuild coordinator — replaces
        // the former PropertyChanged(DerivedControlConcept) snooping.
        anlage.Schema.RegeltechnikRebuilt += OnRegeltechnikRebuilt;

        // Keep status properties current for any remaining schema changes
        // (WRG, IO counts) that don't go through the Regeltechnik coordinator.
        anlage.Schema.PropertyChanged += OnSchemaPropertyChanged;

        // Keep DeviceCount / StatusSummary current when devices are added or removed.
        anlage.Schema.Devices.CollectionChanged += OnDevicesCollectionChanged;

        // Energiewerte der Übersicht folgen der Neuberechnung der Anlage
        anlage.Schema.EnergyReport.PropertyChanged += OnEnergyReportPropertyChanged;

        // Rebuild the registry when room links are added / removed on the schema.
        anlage.Schema.RoomLinks.CollectionChanged += OnRoomLinksCollectionChanged;

        // Subscribe to any room links already present (e.g. after project load).
        foreach (var link in anlage.Schema.RoomLinks)
            SubscribeToRoomLink(link);

        BuildSidebarGroups();
    }

    private void OnAnlagePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AnlageViewModel.Name))
            OnPropertyChanged(nameof(Title));
    }

    private void OnRegeltechnikRebuilt(object? sender, ChangeTrigger? trigger)
    {
        // Push the updated control concept to downstream document modules.
        var concept = Anlage.Schema.DerivedControlConcept;
        MaintenanceDocument.ControlConcept = concept;
        Inbetriebnahme.ControlConcept = concept;

        // Re-populate the central component registry.
        RebuildPlantComponentRegistry();
        RefreshStatusProperties();
    }

    private void OnSchemaPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Refresh status for schema changes not covered by RegeltechnikRebuilt.
        switch (e.PropertyName)
        {
            case nameof(SchemaViewModel.WrgEnabled):
            case nameof(SchemaViewModel.IoTotalCount):
                MeldeWrgDemWartungsdokument();
                RefreshStatusProperties();
                break;
            case nameof(SchemaViewModel.SelectedWrgTyp):
                MeldeWrgDemWartungsdokument();
                break;
        }
    }

    /// <summary>
    /// Die energetische Bewertung rechnet bei jeder Neuberechnung der Anlage und bei jeder
    /// Änderung im Druckverlust-Tab mit; die Kennzahlen der Übersicht ziehen hier nach.
    /// </summary>
    private void OnEnergyReportPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(EnergyReportViewModel.FanEnergy):
                OnPropertyChanged(nameof(FanEnergy_kWh));
                OnPropertyChanged(nameof(SupplyPressureLoss_Pa));
                OnPropertyChanged(nameof(ExhaustPressureLoss_Pa));
                OnPropertyChanged(nameof(TechnicalSummary));
                break;
            case nameof(EnergyReportViewModel.HeatingEnergySaved):
                OnPropertyChanged(nameof(HeatingEnergySaved_kWh));
                break;
            case nameof(EnergyReportViewModel.WrgEfficiency):
            case nameof(EnergyReportViewModel.WrgEfficiencyUsed):
                OnPropertyChanged(nameof(WrgEfficiency_Pct));
                OnPropertyChanged(nameof(TechnicalSummary));
                break;
        }
    }

    // Die Wärmerückgewinnung ist im Schema kein Apparat und fehlt darum im Bauteilverzeichnis.
    private void MeldeWrgDemWartungsdokument()
        => MaintenanceDocument.WrgBauart = Anlage.Schema.WrgAvailable && Anlage.Schema.WrgEnabled
            ? Utilities.ApparatUtilities.GetLabel(Anlage.Schema.SelectedWrgTyp)
            : null;

    private void OnDevicesCollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        // Eine ersetzte Kette vergibt die Apparatenummern neu – alte Angaben gälten falschen Apparaten.
        if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset)
            MaintenanceDocument.VergissApparate();

        RefreshStatusProperties();
    }

    private void RefreshStatusProperties()
    {
        OnPropertyChanged(nameof(DeviceCount));
        OnPropertyChanged(nameof(IoTotalCount));
        OnPropertyChanged(nameof(WrgActive));
        OnPropertyChanged(nameof(StatusSummary));
        OnPropertyChanged(nameof(DesignVdot_m3h));
        OnPropertyChanged(nameof(SupplyPressureLoss_Pa));
        OnPropertyChanged(nameof(ExhaustPressureLoss_Pa));
        OnPropertyChanged(nameof(WrgEfficiency_Pct));
        OnPropertyChanged(nameof(HeatingEnergySaved_kWh));
        OnPropertyChanged(nameof(FanEnergy_kWh));
        OnPropertyChanged(nameof(TechnicalSummary));
        OnPropertyChanged(nameof(AnlageWarningCount));
    }

    private void OnRoomLinksCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
            foreach (RoomLinkViewModel link in e.NewItems)
                SubscribeToRoomLink(link);
        if (e.OldItems != null)
            foreach (RoomLinkViewModel link in e.OldItems)
                UnsubscribeFromRoomLink(link);

        _pendingTrigger = new ChangeTrigger("Raumverbindung geändert", ChangeTriggerKind.RoomLinkChange);
        RebuildPlantComponentRegistry();
    }

    private void OnRoomLinkPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RoomLinkViewModel.RoomId) or nameof(RoomLinkViewModel.Medium))
        {
            _pendingTrigger = new ChangeTrigger("Raumzuordnung geändert", ChangeTriggerKind.RoomLinkChange);
            RebuildPlantComponentRegistry();
        }
    }

    private void SubscribeToRoomLink(RoomLinkViewModel link) =>
        link.PropertyChanged += OnRoomLinkPropertyChanged;

    private void UnsubscribeFromRoomLink(RoomLinkViewModel link) =>
        link.PropertyChanged -= OnRoomLinkPropertyChanged;

    /// <summary>
    /// Rebuilds <see cref="PlantComponentRegistry"/> from the current schema
    /// devices, the derived control concept, and the room-book data linked via
    /// the schema room connections, preserving any manually added entries.
    /// <para>
    /// Captures a before/after snapshot of the registry and IO list so that
    /// <see cref="FunctionAndControl"/>'s <see cref="FunctionAndControlViewModel.ChangeImpactPanel"/>
    /// is updated with the resulting diff.
    /// </para>
    /// </summary>
    private void RebuildPlantComponentRegistry()
    {
        // Determine the trigger: prefer the schema's trigger (Regeltechnik / device change),
        // fall back to a locally set pending trigger (room link change).
        var trigger = Anlage.Schema.ConsumeLastChangeTrigger() ?? _pendingTrigger;
        _pendingTrigger = null;

        // Suppress intermediate CollectionChanged reactions in dependent modules.
        // PlantComponentRegistryBuilder.Rebuild() does Clear() + N×Add(), which
        // would otherwise fire SyncDevicesFromRegistry() on every step, computing
        // spurious diffs against partial/empty intermediate states (e.g. showing
        // "Brandschutzklappe hinzugefügt" right after the Clear before the entry
        // was actually re-added).  With suppression active each module performs
        // exactly one final sync once the registry is in its completed state.
        _notifications.BeginBatch();
        MaintenanceDocument.BeginRegistryRebuild();
        Inbetriebnahme.BeginRegistryRebuild();
        FunctionalDescription.BeginRegistryRebuild();
        try
        { 
            FunctionAndControl.TakeSnapshot();

            PlantComponentRegistryBuilder.Rebuild(
                PlantComponentRegistry,
                Anlage.Schema.Devices,
                Anlage.Schema.DerivedControlConcept,
                Anlage.Schema.RoomLinks,
                _roomLookup);

            FunctionAndControl.ApplySnapshot(trigger);
        }
        finally
        {
            // Final syncs fire here (may queue notifications via AppNotificationService).
            // EndBatch() is called last so only the single final notification is shown.
            FunctionalDescription.EndRegistryRebuild();
            Inbetriebnahme.EndRegistryRebuild();
            MaintenanceDocument.EndRegistryRebuild(trigger);
            _notifications.EndBatch();
        }
    }

    /// <summary>
    /// Serialises the current <see cref="ManualMaterialPositions"/> to a list of
    /// <see cref="MaterialPositionDto"/> suitable for persistence.
    /// </summary>
    public List<MaterialPositionDto> ManualMaterialPositionsToDto()
        => ManualMaterialPositions
            .Select(p => new MaterialPositionDto
            {
                Id = p.Id,
                SourceType = p.SourceType,
                SourceReference = p.SourceReference,
                Category = p.Category,
                SubCategory = p.SubCategory,
                Designation = p.Designation,
                Quantity = p.Quantity,
                Unit = p.Unit,
                DimensionText = p.DimensionText,
                Medium = p.Medium,
                Manufacturer = p.Manufacturer,
                TypeCode = p.TypeCode,
                ArticleNumber = p.ArticleNumber,
                Remarks = p.Remarks,
                AnlageId = p.AnlageId,
                RoomId = p.RoomId
            })
            .ToList();

    /// <summary>
    /// Restores <see cref="ManualMaterialPositions"/> from persisted DTOs.
    /// </summary>
    public void RestoreManualMaterialPositions(IReadOnlyList<MaterialPositionDto>? dtos)
    {
        ManualMaterialPositions.Clear();

        if (dtos == null || dtos.Count == 0)
            return;

        foreach (var dto in dtos)
        {
            var position = new MaterialPosition
            {
                Id = dto.Id,
                SourceType = dto.SourceType,
                SourceReference = dto.SourceReference,
                Category = dto.Category,
                SubCategory = dto.SubCategory,
                Designation = dto.Designation,
                Quantity = dto.Quantity,
                Unit = dto.Unit,
                DimensionText = dto.DimensionText,
                Medium = dto.Medium,
                Manufacturer = dto.Manufacturer,
                TypeCode = dto.TypeCode,
                ArticleNumber = dto.ArticleNumber,
                Remarks = dto.Remarks,
                AnlageId = dto.AnlageId,
                RoomId = dto.RoomId
            };

            ManualMaterialPositions.Add(position);
        }
    }

    /// <summary>
    /// Serialises the current <see cref="ImportedMaterialPositions"/> to a list of
    /// <see cref="ImportedMaterialPositionDto"/> suitable for persistence.
    /// </summary>
    public List<ImportedMaterialPositionDto> ImportedMaterialPositionsToDto()
        => ImportedMaterialPositions
            .Select(imp => new ImportedMaterialPositionDto
            {
                ImportSessionId = imp.ImportSessionId,
                SourceRowNumber = imp.SourceRowNumber,
                CadCategory = imp.CadCategory.ToString(),
                MappingStatus = imp.MappingStatus.ToString(),
                MappingNotes = imp.MappingNotes,
                ReviewDecision = imp.ReviewDecision.ToString(),
                ReviewedAt = imp.ReviewedAt,
                ReviewNotes = imp.ReviewNotes,
                Position = new MaterialPositionDto
                {
                    Id = imp.Position.Id,
                    SourceType = imp.Position.SourceType,
                    SourceReference = imp.Position.SourceReference,
                    Category = imp.Position.Category,
                    SubCategory = imp.Position.SubCategory,
                    Designation = imp.Position.Designation,
                    Quantity = imp.Position.Quantity,
                    Unit = imp.Position.Unit,
                    DimensionText = imp.Position.DimensionText,
                    Medium = imp.Position.Medium,
                    Manufacturer = imp.Position.Manufacturer,
                    TypeCode = imp.Position.TypeCode,
                    ArticleNumber = imp.Position.ArticleNumber,
                    Remarks = imp.Position.Remarks,
                    AnlageId = imp.Position.AnlageId,
                    RoomId = imp.Position.RoomId
                }
            })
            .ToList();

    /// <summary>
    /// Restores <see cref="ImportedMaterialPositions"/> from persisted DTOs.
    /// </summary>
    public void RestoreImportedMaterialPositions(IReadOnlyList<ImportedMaterialPositionDto>? dtos)
    {
        ImportedMaterialPositions.Clear();

        if (dtos == null || dtos.Count == 0)
            return;

        foreach (var dto in dtos)
        {
            var position = new MaterialPosition
            {
                Id = dto.Position.Id,
                SourceType = dto.Position.SourceType,
                SourceReference = dto.Position.SourceReference,
                Category = dto.Position.Category,
                SubCategory = dto.Position.SubCategory,
                Designation = dto.Position.Designation,
                Quantity = dto.Position.Quantity,
                Unit = dto.Position.Unit,
                DimensionText = dto.Position.DimensionText,
                Medium = dto.Position.Medium,
                Manufacturer = dto.Position.Manufacturer,
                TypeCode = dto.Position.TypeCode,
                ArticleNumber = dto.Position.ArticleNumber,
                Remarks = dto.Position.Remarks,
                AnlageId = dto.Position.AnlageId,
                RoomId = dto.Position.RoomId
            };

            var importedPosition = new ImportedMaterialPosition
            {
                Position = position,
                ImportSessionId = dto.ImportSessionId,
                SourceRowNumber = dto.SourceRowNumber,
                CadCategory = Enum.Parse<CadRowCategory>(dto.CadCategory),
                MappingStatus = Enum.Parse<MaterialMappingStatus>(dto.MappingStatus),
                MappingNotes = dto.MappingNotes,
                ReviewDecision = Enum.Parse<MaterialReviewDecision>(dto.ReviewDecision),
                ReviewedAt = dto.ReviewedAt,
                ReviewNotes = dto.ReviewNotes
            };

            ImportedMaterialPositions.Add(importedPosition);
        }
    }

    /// <summary>
    /// Serialises the current <see cref="TenderPositions"/> to a list of
    /// <see cref="Persistence.Tender.AssignedTenderPositionDto"/> suitable for persistence.
    /// </summary>
    public List<Persistence.Tender.AssignedTenderPositionDto> TenderPositionsToDto()
        => TenderPositions
            .Select(TenderPositionMapper.ToDto)
            .ToList();

    /// <summary>
    /// Restores <see cref="TenderPositions"/> from persisted DTOs.
    /// If <paramref name="dtos"/> is <c>null</c> or empty (old project file), the collection
    /// is left empty — backward compatibility is guaranteed.
    /// Positions are sorted by <c>SortOrder</c>, then <c>BkpCode</c>, then <c>PositionNumber</c>,
    /// then <c>Title</c> for stable ordering.
    /// </summary>
    public void RestoreTenderPositions(IReadOnlyList<Persistence.Tender.AssignedTenderPositionDto>? dtos)
    {
        TenderPositions.Clear();

        if (dtos == null || dtos.Count == 0)
            return;

        var ordered = dtos
            .Select(TenderPositionMapper.FromDto)
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.BkpCode)
            .ThenBy(p => p.PositionNumber)
            .ThenBy(p => p.Title);

        foreach (var position in ordered)
            TenderPositions.Add(position);
    }

    /// <summary>
    /// Adds a tender position to this Anlage's collection.
    /// Operates only on the local collection; does not access the global catalog.
    /// </summary>
    public void AddTenderPosition(AssignedTenderPosition position)
        => TenderPositions.Add(position);

    /// <summary>
    /// Removes the tender position with the given <paramref name="assignedId"/> from this
    /// Anlage's collection. Returns <c>true</c> if a position was removed.
    /// </summary>
    public bool RemoveTenderPosition(Guid assignedId)
    {
        var existing = TenderPositions.FirstOrDefault(p => p.AssignedId == assignedId);
        if (existing == null)
            return false;
        TenderPositions.Remove(existing);
        return true;
    }

    /// <summary>
    /// Removes all tender positions from this Anlage's collection.
    /// </summary>
    public void ClearTenderPositions()
        => TenderPositions.Clear();

    /// <summary>
    /// Serialises the current <see cref="PlantComponentRegistry"/> to a list of
    /// <see cref="PlantComponentEntryDto"/> suitable for persistence.
    /// </summary>
    public List<PlantComponentEntryDto> RegistryToDto()
        => PlantComponentRegistry
            .Select(e => new PlantComponentEntryDto
            {
                Id                           = e.Id,
                Name                         = e.Name,
                Bezeichnung                  = e.Bezeichnung,
                Typ                          = e.Typ,
                Source                       = e.Source,
                SchemaDeviceId               = e.SchemaDeviceId,
                SchemaApparatId              = e.SchemaApparatId,
                Luftstrang                   = e.Luftstrang,
                RoomId                       = e.RoomId,
                RelevantForFunktionsbeschrieb = e.RelevantForFunktionsbeschrieb,
                RelevantForWartungsdokument  = e.RelevantForWartungsdokument,
                RelevantForInbetriebnahme    = e.RelevantForInbetriebnahme,
                IsAutoSuggested              = e.IsAutoSuggested,
                Herkunft                     = e.Herkunft,
                DokumentBezeichnung          = e.DokumentBezeichnung,
                IsActive                     = e.IsActive,
                IsSuppressed                 = e.IsSuppressed,
                MaintenanceIntervalSource    = e.MaintenanceIntervalSource,
                EffectiveMaintenanceInterval = e.EffectiveMaintenanceInterval,
            })
            .ToList();

    /// <summary>
    /// Restores <see cref="PlantComponentRegistry"/> from persisted DTOs.
    /// <para>
    /// When <paramref name="dtos"/> is <c>null</c> or empty (i.e. an older project
    /// file that does not yet contain registry data), the registry is rebuilt
    /// automatically from the current schema devices and control concept so that
    /// older projects continue to open cleanly (migration path).
    /// </para>
    /// </summary>
    /// <param name="dtos">
    /// The list of <see cref="PlantComponentEntryDto"/> loaded from
    /// <see cref="AnlageDto.PlantComponentRegistry"/>, or <c>null</c> if the
    /// project pre-dates this feature.
    /// </param>
    public void RestorePlantComponentRegistry(IReadOnlyList<PlantComponentEntryDto>? dtos)
    {
        if (dtos == null || dtos.Count == 0)
        {
            // Migration path: no persisted registry – rebuild from schema + control concept.
            RebuildPlantComponentRegistry();
            return;
        }

        PlantComponentRegistry.Clear();
        foreach (var d in dtos)
        {
            var entry = new PlantComponentEntry
            {
                Id                           = d.Id,
                Name                         = d.Name,
                Bezeichnung                  = d.Bezeichnung,
                Typ                          = d.Typ,
                Source                       = d.Source,
                SchemaDeviceId               = d.SchemaDeviceId,
                SchemaApparatId              = d.SchemaApparatId,
                Luftstrang                   = d.Luftstrang,
                RoomId                       = d.RoomId,
                RelevantForFunktionsbeschrieb = d.RelevantForFunktionsbeschrieb,
                RelevantForWartungsdokument  = d.RelevantForWartungsdokument,
                RelevantForInbetriebnahme    = d.RelevantForInbetriebnahme,
                IsAutoSuggested              = d.IsAutoSuggested,
                Herkunft                     = d.Herkunft,
                DokumentBezeichnung          = d.DokumentBezeichnung,
                IsActive                     = d.IsActive,
                IsSuppressed                 = d.IsSuppressed,
            };

            // After object initialisation Typ has already triggered OnTypChanged, which
            // computed SuggestedMaintenanceInterval and set EffectiveMaintenanceInterval
            // to the auto suggestion.  Re-apply a manual override when one was persisted
            // so the user's explicit choice takes precedence over the re-computed value.
            if (d.MaintenanceIntervalSource == MaintenanceIntervalSource.Manual
                && d.EffectiveMaintenanceInterval != null)
            {
                entry.SetManualMaintenanceInterval(d.EffectiveMaintenanceInterval);
            }

            PlantComponentRegistry.Add(entry);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Anlage.PropertyChanged -= OnAnlagePropertyChanged;
        Anlage.Schema.RegeltechnikRebuilt -= OnRegeltechnikRebuilt;
        Anlage.Schema.PropertyChanged -= OnSchemaPropertyChanged;
        Anlage.Schema.Devices.CollectionChanged -= OnDevicesCollectionChanged;
        Anlage.Schema.EnergyReport.PropertyChanged -= OnEnergyReportPropertyChanged;
        Anlage.Schema.RoomLinks.CollectionChanged -= OnRoomLinksCollectionChanged;
        foreach (var link in Anlage.Schema.RoomLinks)
            UnsubscribeFromRoomLink(link);
    }
}
