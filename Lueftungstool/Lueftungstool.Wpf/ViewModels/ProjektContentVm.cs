using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Config;
using Lueftungstool.Wpf.ViewModels.FloorPlan;
using Lueftungstool.Wpf.ViewModels.Navigation;
using Lueftungstool.Wpf.ViewModels.Pruefung;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel for the "Projekt" top-level tab.
/// Aggregates all project-wide (global) sub-ViewModels so that DataTemplates
/// can bind to them without needing RelativeSource up to the Window.
///
/// Sub-tab order:
///   0 – Dashboard  (also shows Anlagenaufteilung content below)
///   1 – Projektdaten  (formerly Anlageninfo)
///   2 – Grundriss  (floor plan viewer)
///   3 – Raumbuch
///   4 – Anlagenaufteilung  (formerly "Auslegung"; project-wide system sizing)
///   5 – Thermische Behaglichkeit
///   6 – WRG-Analyse
///   7 – Prüfbericht  (zentrale Projektprüfung)
/// </summary>
public partial class ProjektContentVm : ObservableObject
{
    /// <summary>Tab header label.</summary>
    public string Title => "Projekt";

    /// <summary>Project overview / KPI dashboard.</summary>
    public DashboardViewModel Dashboard { get; }

    /// <summary>General system information (height, location, floors).</summary>
    public AnlagenInfoViewModel AnlagenInfo { get; }

    /// <summary>Anlage quick-navigation cards (Anlagenaufteilung).</summary>
    public AnlagenDashboardViewModel AnlagenDashboard { get; }

    /// <summary>System sizing (Anlagenauslegung) – project-wide, shared across all Anlage tabs.</summary>
    public SystemSizingViewModel Anlagenauslegung { get; }

    /// <summary>Room book (Raumbuch) – project-wide.</summary>
    public RoomsViewModel Rooms { get; }

    /// <summary>Floor plan viewer (Grundriss) – project-wide.</summary>
    public GrundrissViewModel Grundriss { get; }

    /// <summary>Thermal comfort calculations – project-wide.</summary>
    public ThermalComfortViewModel ThermalComfort { get; }

    /// <summary>WRG scenario analysis – project-wide.</summary>
    public WrgAnalysisViewModel WrgAnalysis { get; }

    /// <summary>Zentrale Projektprüfung (Prüfbericht) – project-wide.</summary>
    public ProjektPruefungViewModel Pruefung { get; }

    /// <summary>Wirtschaftlichkeit / LCC – project-wide.</summary>
    public WirtschaftlichkeitViewModel Wirtschaftlichkeit { get; }

    /// <summary>Projektweite Vorblätter zur Ausschreibung (Submissions-Vorblatt).</summary>
    public Tender.VorblaetterViewModel Vorblaetter { get; }

    /// <summary>Currently active sub-tab index within the Projekt tab.</summary>
    [ObservableProperty] private int selectedSubTab;

    private static readonly string[] SubTabLabels =
        { "Dashboard", "Projektdaten", "Grundriss", "Raumbuch", "Anlagenaufteilung", "Thermische Behaglichkeit", "WRG-Analyse", "Prüfbericht", "Wirtschaftlichkeit", "Vorblätter" };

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

        // Prüfbericht UND Dashboard-Cockpit laufen on-demand über dieselbe Prüf-Engine:
        // beim Aktivieren aktualisieren (Befunde + Vollständigkeits-Checkliste).
        if (value == NavigationIndex.Projekt_Pruefbericht || value == NavigationIndex.Projekt_Dashboard)
            Pruefung.Refresh();

        // Thermische Behaglichkeit beim Öffnen frisch rechnen (günstig, rein lokale Eingaben).
        if (value == NavigationIndex.Projekt_ThermalComfort)
            ThermalComfort.Recalculate();

        // Wirtschaftlichkeit beim Öffnen frisch rechnen (nutzt aktuelle Energiekennzahlen).
        if (value == NavigationIndex.Projekt_Wirtschaftlichkeit)
            Wirtschaftlichkeit.Recalculate();

        // Vorblätter beim Öffnen synchronisieren (Anlagen-Sektionen, Auto-Werte —
        // deckt auch Umbenennungen von Anlagen ohne per-Anlage-Subscriptions ab).
        if (value == NavigationIndex.Projekt_Vorblaetter)
        {
            Vorblaetter.RebuildAnlagenSections();
            Vorblaetter.RefreshAutoValues();
        }

        // Highlight (IsSelected) IMMER an den aktiven Sub-Tab koppeln — auch bei
        // programmatischen Wechseln (Neues-Projekt-Flow, Top-Tab-Wechsel), die unter
        // dem _syncingSelection-Guard laufen. Sonst bleibt das Sidebar-Highlight stehen
        // und der bereits selektierte Tab lässt sich nicht mehr anklicken (Issue #420).
        var match = _allSidebarItems.FirstOrDefault(i => i.SubTabIndex == value);
        foreach (var item in _allSidebarItems)
            item.IsSelected = ReferenceEquals(item, match);

        if (_syncingSelection) return;
        _syncingSelection = true;
        try
        {
            if (match != null)
                SelectedSidebarItem = match;
        }
        finally { _syncingSelection = false; }
    }

    partial void OnSelectedSidebarItemChanged(SidebarItemVm? value)
    {
        if (value == null) return;
        // Highlight immer aktualisieren, auch unter Guard (siehe OnSelectedSubTabChanged).
        foreach (var item in _allSidebarItems)
            item.IsSelected = ReferenceEquals(item, value);

        if (_syncingSelection) return;
        _syncingSelection = true;
        try { SelectedSubTab = value.SubTabIndex; }
        finally { _syncingSelection = false; }
    }

    private void BuildSidebarGroups()
    {
        var dash   = new SidebarItemVm("Dashboard",       "", "Übersicht", 0);
        var proj   = new SidebarItemVm("Projektdaten",    "", "Projekt",  1);
        var grund  = new SidebarItemVm("Grundriss",       "", "Projekt", 2);
        var raum   = new SidebarItemVm("Raumbuch",        "", "Projekt", 3);
        var auft   = new SidebarItemVm("Anlagenaufteilung", "", "Projekt", 4);
        var therm  = new SidebarItemVm("Thermische Behaglichkeit", "", "Analyse", 5);
        var wrg    = new SidebarItemVm("WRG-Analyse",     "", "Analyse", 6);
        var pruef  = new SidebarItemVm("Prüfbericht",     "", "Analyse", NavigationIndex.Projekt_Pruefbericht);

        var wirt   = new SidebarItemVm("Wirtschaftlichkeit", "", "Analyse", NavigationIndex.Projekt_Wirtschaftlichkeit);

        var vorb   = new SidebarItemVm("Vorblätter", "", "Ausschreibung", NavigationIndex.Projekt_Vorblaetter);

        SidebarGroups.Clear();
        SidebarGroups.Add(new SidebarGroupVm("Übersicht", dash));
        SidebarGroups.Add(new SidebarGroupVm("Projekt", proj, grund, raum, auft));
        SidebarGroups.Add(new SidebarGroupVm("Analyse", therm, wrg, pruef, wirt));
        SidebarGroups.Add(new SidebarGroupVm("Ausschreibung", vorb));

        _allSidebarItems = new List<SidebarItemVm> { dash, proj, grund, raum, auft, therm, wrg, pruef, wirt, vorb };

        dash.IsSelected = true;
        SelectedSidebarItem = dash;
    }

    public ProjektContentVm(
        DashboardViewModel dashboard,
        AnlagenInfoViewModel anlagenInfo,
        AnlagenDashboardViewModel anlagenDashboard,
        SystemSizingViewModel anlagenauslegung,
        RoomsViewModel rooms,
        GrundrissViewModel grundriss,
        ThermalComfortViewModel thermalComfort,
        WrgAnalysisViewModel wrgAnalysis,
        ProjektPruefungViewModel pruefung,
        WirtschaftlichkeitViewModel wirtschaftlichkeit,
        Tender.VorblaetterViewModel vorblaetter)
    {
        Dashboard = dashboard;
        AnlagenInfo = anlagenInfo;
        AnlagenDashboard = anlagenDashboard;
        Anlagenauslegung = anlagenauslegung;
        Rooms = rooms;
        Grundriss = grundriss;
        ThermalComfort = thermalComfort;
        WrgAnalysis = wrgAnalysis;
        Pruefung = pruefung;
        Wirtschaftlichkeit = wirtschaftlichkeit;
        Vorblaetter = vorblaetter;

        BuildSidebarGroups();
    }
}
