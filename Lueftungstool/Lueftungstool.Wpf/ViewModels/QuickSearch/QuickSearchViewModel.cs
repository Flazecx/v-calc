using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Config;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels.QuickSearch;

/// <summary>
/// Globale Schnellsuche / Befehlspalette (Ctrl+K): springt zu Tab, Anlage, Raum, Gerät oder
/// IO-Punkt. Reine Navigations-Logik — die Sprünge laufen über dieselben Callbacks wie der
/// Prüfbericht (im MainViewModel verdrahtet).
/// </summary>
public partial class QuickSearchViewModel : ObservableObject
{
    private readonly Func<IReadOnlyList<AnlageContentVm>> _anlagenProvider;
    private readonly RoomsViewModel _rooms;
    private readonly Action<AnlageContentVm, int> _navigateToAnlage;
    private readonly Action<int> _navigateToProjektSubTab;

    private readonly List<QuickSearchResult> _index = new();

    [ObservableProperty] private bool isOpen;
    [ObservableProperty] private string query = "";
    [ObservableProperty] private QuickSearchResult? selectedResult;

    /// <summary>Aktuell angezeigte Treffer (gefiltert nach <see cref="Query"/>).</summary>
    public ObservableCollection<QuickSearchResult> Results { get; } = new();

    private const int MaxResults = 30;

    public QuickSearchViewModel(
        Func<IReadOnlyList<AnlageContentVm>> anlagenProvider,
        RoomsViewModel rooms,
        Action<AnlageContentVm, int> navigateToAnlage,
        Action<int> navigateToProjektSubTab)
    {
        _anlagenProvider = anlagenProvider;
        _rooms = rooms;
        _navigateToAnlage = navigateToAnlage;
        _navigateToProjektSubTab = navigateToProjektSubTab;
    }

    private static readonly (string Label, int Index)[] ProjektTabs =
    {
        ("Dashboard",                 NavigationIndex.Projekt_Dashboard),
        ("Projektdaten",              NavigationIndex.Projekt_Projektdaten),
        ("Grundriss",                 NavigationIndex.Projekt_Grundriss),
        ("Raumbuch",                  NavigationIndex.Projekt_Raumbuch_Tab),
        ("Anlagenaufteilung",         NavigationIndex.Projekt_Anlagenaufteilung),
        ("Thermische Behaglichkeit",  NavigationIndex.Projekt_ThermalComfort),
        ("WRG-Analyse",               NavigationIndex.Projekt_WrgAnalysis),
        ("Prüfbericht",               NavigationIndex.Projekt_Pruefbericht),
    };

    /// <summary>Öffnet die Palette: Index neu aufbauen, Eingabe leeren, Standardliste zeigen.</summary>
    public void Open()
    {
        BuildIndex();
        Query = "";
        ApplyFilter();
        IsOpen = true;
    }

    public void Close() => IsOpen = false;

    /// <summary>Bewegt die Auswahl in der Trefferliste (Pfeil hoch/runter).</summary>
    public void MoveSelection(int delta)
    {
        if (Results.Count == 0) return;
        var i = SelectedResult is null ? -1 : Results.IndexOf(SelectedResult);
        i = Math.Clamp(i + delta, 0, Results.Count - 1);
        SelectedResult = Results[i];
    }

    /// <summary>Schließt die Palette und springt zum aktuell ausgewählten Treffer.</summary>
    public void ActivateSelected()
    {
        var result = SelectedResult;
        Close();
        result?.Activate();
    }

    partial void OnQueryChanged(string value) => ApplyFilter();

    private void ApplyFilter()
    {
        var q = (Query ?? string.Empty).Trim();

        IEnumerable<QuickSearchResult> matches = q.Length == 0
            ? _index.Where(e => e.Category == "Tab")
            : _index
                .Where(e => e.Title.Contains(q, StringComparison.CurrentCultureIgnoreCase))
                .Take(MaxResults);

        Results.Clear();
        foreach (var m in matches)
            Results.Add(m);

        SelectedResult = Results.FirstOrDefault();
    }

    private void BuildIndex()
    {
        _index.Clear();

        foreach (var (label, idx) in ProjektTabs)
        {
            var target = idx;
            _index.Add(new QuickSearchResult
            {
                Title = label,
                Category = "Tab",
                Activate = () => _navigateToProjektSubTab(target),
            });
        }

        foreach (var tab in _anlagenProvider())
        {
            var t = tab;

            _index.Add(new QuickSearchResult
            {
                Title = t.Anlage.Name,
                Category = "Anlage",
                Activate = () => _navigateToAnlage(t, NavigationIndex.Anlage_Schema),
            });

            foreach (var device in t.Anlage.Schema.Devices)
            {
                var name = string.IsNullOrWhiteSpace(device.Name) ? device.RefKey : device.Name;
                _index.Add(new QuickSearchResult
                {
                    Title = name,
                    Category = $"Gerät · {t.Anlage.Name}",
                    Activate = () => _navigateToAnlage(t, NavigationIndex.Anlage_Schema),
                });
            }

            foreach (var io in t.Anlage.Schema.IoPoints)
            {
                if (string.IsNullOrWhiteSpace(io.Name)) continue;
                _index.Add(new QuickSearchResult
                {
                    Title = io.Name,
                    Category = $"IO · {t.Anlage.Name}",
                    Activate = () => _navigateToAnlage(t, NavigationIndex.Anlage_Schema),
                });
            }
        }

        foreach (var room in _rooms.Rooms)
        {
            if (string.IsNullOrWhiteSpace(room.Name)) continue;
            _index.Add(new QuickSearchResult
            {
                Title = room.Name,
                Category = "Raum",
                Activate = () => _navigateToProjektSubTab(NavigationIndex.Projekt_Raumbuch_Tab),
            });
        }
    }
}
