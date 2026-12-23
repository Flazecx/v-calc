using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Config;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Displays a card per Anlage with quick-navigation buttons and a live status summary.
/// Works on the full <see cref="AnlageContentVm"/> so that device count, IO count
/// and WRG status can be shown without an additional lookup.
/// </summary>
public partial class AnlagenDashboardViewModel : ObservableObject
{
    private readonly ObservableCollection<object> _topLevelTabs;
    private readonly Action<AnlageContentVm, int> _navigateToAnlage;

    /// <summary>
    /// Per-Anlage card ViewModels for dashboard display.
    /// Kept in sync with the application's <c>TopLevelTabs</c> collection.
    /// </summary>
    public ObservableCollection<AnlageContentVm> AnlageCards { get; } = new();

    public AnlagenDashboardViewModel(
        ObservableCollection<object> topLevelTabs,
        Action<AnlageContentVm, int> navigateToAnlage)
    {
        _topLevelTabs = topLevelTabs;
        _navigateToAnlage = navigateToAnlage;

        // Populate initial cards from whatever Anlage tabs already exist.
        foreach (var tab in topLevelTabs.OfType<AnlageContentVm>())
            AnlageCards.Add(tab);

        // Stay in sync as tabs are added or removed at runtime.
        topLevelTabs.CollectionChanged += OnTopLevelTabsChanged;
    }

    private void OnTopLevelTabsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        switch (e.Action)
        {
            case NotifyCollectionChangedAction.Add:
                if (e.NewItems != null)
                    foreach (var item in e.NewItems.OfType<AnlageContentVm>())
                        AnlageCards.Add(item);
                break;

            case NotifyCollectionChangedAction.Remove:
                if (e.OldItems != null)
                    foreach (var item in e.OldItems.OfType<AnlageContentVm>())
                        AnlageCards.Remove(item);
                break;

            case NotifyCollectionChangedAction.Reset:
                AnlageCards.Clear();
                foreach (var tab in _topLevelTabs.OfType<AnlageContentVm>())
                    AnlageCards.Add(tab);
                break;
        }
    }

    /// <summary>Navigates to the HX (T-x) sub-tab of the given Anlage.</summary>
    [RelayCommand]
    private void OpenAnlageHx(AnlageContentVm anlage)
        => _navigateToAnlage(anlage, NavigationIndex.Anlage_Hx);

    /// <summary>Navigates to the Schema sub-tab of the given Anlage.</summary>
    [RelayCommand]
    private void OpenAnlageSchema(AnlageContentVm anlage)
        => _navigateToAnlage(anlage, NavigationIndex.Anlage_Schema);

    /// <summary>Navigates to the Regeltechnik (Funktion &amp; Regelung) sub-tab of the given Anlage.</summary>
    [RelayCommand]
    private void OpenAnlageFunctionAndControl(AnlageContentVm anlage)
        => _navigateToAnlage(anlage, NavigationIndex.Anlage_Regeltechnik);

    /// <summary>Navigates to the Inbetriebnahme sub-tab of the given Anlage.</summary>
    [RelayCommand]
    private void OpenAnlageInbetriebnahme(AnlageContentVm anlage)
        => _navigateToAnlage(anlage, NavigationIndex.Anlage_Inbetriebnahme);
}

