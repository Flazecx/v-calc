using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Config;
using Lueftungstool.Wpf.Models.Pruefung;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Services.Pruefung;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels.Pruefung;

/// <summary>
/// ViewModel des Prüfbericht-Tabs (zentrale Projektprüfung).
/// Läuft on-demand: <see cref="Refresh"/> wird beim Aktivieren des Tabs
/// (ProjektContentVm.OnSelectedSubTabChanged) und per Button ausgelöst.
/// Einträge sind nach Quelle gruppiert (Projekt → Raumbuch → Anlagen in
/// Tab-Reihenfolge) und innerhalb nach Schweregrad absteigend sortiert.
/// </summary>
public partial class ProjektPruefungViewModel : ObservableObject
{
    private readonly Func<IReadOnlyList<AnlageContentVm>> _anlagenProvider;
    private readonly RoomsViewModel _rooms;
    private readonly AnlagenInfoViewModel _anlagenInfo;
    private readonly Action<AnlageContentVm, int> _navigateToAnlage;
    private readonly Action<int> _navigateToProjektSubTab;

    public ObservableCollection<PruefEintragVm> Eintraege { get; } = new();

    /// <summary>Kompakte Top-Befunde (Fehler + Warnungen) für das Dashboard-Cockpit.</summary>
    public ObservableCollection<PruefEintragVm> TopBefunde { get; } = new();

    /// <summary>Workflow-Vollständigkeits-Checkliste für das Dashboard-Cockpit.</summary>
    public ObservableCollection<ChecklistStepVm> Checklist { get; } = new();

    private readonly RevisionTracker _revision = new(() => AppNotificationService.Instance.Revision);

    /// <summary>True, wenn sich seit der letzten Prüfung etwas geändert hat (Anzeige „veraltet").</summary>
    public bool IsStale => _revision.IsStale;

    public bool HasNoTopBefunde => TopBefunde.Count == 0;

    /// <summary>Anzahl noch offener Checklisten-Schritte.</summary>
    public int OffeneSchritteCount => Checklist.Count(s => !s.IsDone);

    [ObservableProperty] private int fehlerCount;
    [ObservableProperty] private int warnungCount;
    [ObservableProperty] private int infoCount;

    /// <summary>True, sobald mindestens einmal geprüft wurde (steuert den Leerzustand).</summary>
    [ObservableProperty] private bool hatGeprueft;

    /// <summary>True, wenn geprüft wurde und keine Befunde vorliegen.</summary>
    public bool IstBefundfrei => HatGeprueft && Eintraege.Count == 0;

    public ProjektPruefungViewModel(
        Func<IReadOnlyList<AnlageContentVm>> anlagenProvider,
        RoomsViewModel rooms,
        AnlagenInfoViewModel anlagenInfo,
        Action<AnlageContentVm, int> navigateToAnlage,
        Action<int> navigateToProjektSubTab)
    {
        _anlagenProvider = anlagenProvider;
        _rooms = rooms;
        _anlagenInfo = anlagenInfo;
        _navigateToAnlage = navigateToAnlage;
        _navigateToProjektSubTab = navigateToProjektSubTab;

        // Globaler Änderungs-Funnel → „veraltet"-Anzeige neu bewerten.
        AppNotificationService.Instance.History.CollectionChanged +=
            (_, _) => OnPropertyChanged(nameof(IsStale));
    }

    [RelayCommand]
    public void Refresh()
    {
        var anlagen = _anlagenProvider();
        var daten = ProjektPruefDatenFactory.Build(anlagen, _rooms, _anlagenInfo);
        var befunde = ProjektPruefungService.Build(daten);

        // Quelle-Reihenfolge: Projekt → Raumbuch → Anlagen in Tab-Reihenfolge.
        var quelleOrder = new Dictionary<string, int> { ["Projekt"] = 0, ["Raumbuch"] = 1 };
        for (var i = 0; i < anlagen.Count; i++)
            quelleOrder[anlagen[i].Anlage.Name] = 2 + i;

        var sortiert = befunde
            .OrderBy(e => quelleOrder.TryGetValue(e.Quelle, out var o) ? o : int.MaxValue)
            .ThenByDescending(e => e.Severity)
            .ThenBy(e => e.Titel, StringComparer.CurrentCulture);

        Eintraege.Clear();
        foreach (var eintrag in sortiert)
            Eintraege.Add(new PruefEintragVm(eintrag, Navigate));

        FehlerCount = befunde.Count(e => e.Severity == PruefSeverity.Fehler);
        WarnungCount = befunde.Count(e => e.Severity == PruefSeverity.Warnung);
        InfoCount = befunde.Count(e => e.Severity == PruefSeverity.Info);
        HatGeprueft = true;

        // Dashboard-Cockpit: kompakte Top-Befunde (Fehler + Warnungen).
        TopBefunde.Clear();
        foreach (var e in Eintraege.Where(e => e.Severity is PruefSeverity.Fehler or PruefSeverity.Warnung))
            TopBefunde.Add(e);

        BuildChecklist(anlagen);

        _revision.MarkFresh();

        OnPropertyChanged(nameof(IstBefundfrei));
        OnPropertyChanged(nameof(HasNoTopBefunde));
        OnPropertyChanged(nameof(IsStale));
    }

    /// <summary>
    /// Baut die Workflow-Vollständigkeits-Checkliste fürs Dashboard-Cockpit; jeder Schritt
    /// navigiert per Klick zur Quelle (Projekt-Subtab bzw. Anlage-Schema).
    /// </summary>
    private void BuildChecklist(IReadOnlyList<AnlageContentVm> anlagen)
    {
        int firstWithoutDevices = -1;
        for (var i = 0; i < anlagen.Count; i++)
        {
            if (anlagen[i].Anlage.Schema.Devices.Count == 0) { firstWithoutDevices = i; break; }
        }

        var input = new VollstaendigkeitInput(
            HasSachbearbeiter: !string.IsNullOrWhiteSpace(_anlagenInfo.Sachbearbeiter),
            HasStandort: !string.IsNullOrWhiteSpace(_anlagenInfo.AnlagenStandort),
            RoomCount: _rooms.Rooms.Count,
            RoomsIncomplete: _rooms.Rooms.Count(r => string.IsNullOrWhiteSpace(r.Nutzung) || r.Area_m2 <= 0),
            AnlagenCount: anlagen.Count,
            FirstAnlageWithoutDevicesIndex: firstWithoutDevices,
            HasOpenErrors: FehlerCount > 0);

        Checklist.Clear();
        foreach (var step in ProjektVollstaendigkeitService.Build(input))
        {
            var captured = step;
            Action navigate = captured.AnlageIndex is int idx && idx >= 0 && idx < anlagen.Count
                ? () => _navigateToAnlage(anlagen[idx], captured.NavTarget)
                : () => _navigateToProjektSubTab(captured.NavTarget);
            Checklist.Add(new ChecklistStepVm(captured, navigate));
        }

        OnPropertyChanged(nameof(OffeneSchritteCount));
    }

    private void Navigate(ProjektPruefEintrag eintrag)
    {
        if (eintrag.AnlageId is null)
        {
            _navigateToProjektSubTab(ProjektSubTabFuerEintrag(eintrag));
            return;
        }

        // Stale-Schutz: Anlage zur Klickzeit auflösen; gelöschte Anlage → no-op.
        var ziel = _anlagenProvider().FirstOrDefault(a => a.Anlage.AnlageId == eintrag.AnlageId);
        if (ziel is not null)
            _navigateToAnlage(ziel, SubTabFuerKategorie(eintrag.Kategorie));
    }

    /// <summary>Navigationsziel je Kategorie (testbar).</summary>
    public static int SubTabFuerKategorie(PruefKategorie kategorie) => kategorie switch
    {
        PruefKategorie.Schall => NavigationIndex.Anlage_Schall,
        PruefKategorie.Msrl => NavigationIndex.Anlage_Regeltechnik,
        PruefKategorie.Luftbilanz => NavigationIndex.Projekt_Raumbuch_Tab,
        PruefKategorie.Datenqualitaet => NavigationIndex.Projekt_Raumbuch_Tab,
        PruefKategorie.Energie => NavigationIndex.Anlage_Druckverlust,
        // Kondensation / Umluft / VolumenstromFallback / WrgFrost → Schema
        _ => NavigationIndex.Anlage_Schema,
    };

    /// <summary>
    /// Navigationsziel für Projekt-Ebene-Einträge (AnlageId == null):
    /// Datenqualität „Projektdaten" → Projektdaten-Tab, sonst Raumbuch.
    /// </summary>
    internal static int ProjektSubTabFuerEintrag(ProjektPruefEintrag eintrag)
        => eintrag.Kategorie == PruefKategorie.Datenqualitaet && eintrag.Quelle == "Projekt"
            ? NavigationIndex.Projekt_Projektdaten
            : NavigationIndex.Projekt_Raumbuch_Tab;
}

/// <summary>Anzeige-Wrapper eines Prüf-Eintrags mit Navigations-Command.</summary>
public partial class PruefEintragVm : ObservableObject
{
    private readonly Action<ProjektPruefEintrag> _navigate;

    public ProjektPruefEintrag Eintrag { get; }

    public PruefEintragVm(ProjektPruefEintrag eintrag, Action<ProjektPruefEintrag> navigate)
    {
        Eintrag = eintrag;
        _navigate = navigate;
    }

    public PruefSeverity Severity => Eintrag.Severity;
    public string Quelle => Eintrag.Quelle;
    public string Titel => Eintrag.Titel;
    public string Meldung => Eintrag.Meldung;

    /// <summary>Segoe-MDL2-Glyph je Schweregrad (Fehler/Warnung/Info).</summary>
    public string SeverityGlyph => Eintrag.Severity switch
    {
        PruefSeverity.Fehler => "",  // ErrorBadge
        PruefSeverity.Warnung => "", // Warning
        _ => "",                      // Info
    };

    [RelayCommand]
    private void Navigate() => _navigate(Eintrag);
}
