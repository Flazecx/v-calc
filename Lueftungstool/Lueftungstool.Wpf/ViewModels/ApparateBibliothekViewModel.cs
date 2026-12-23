using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel for the "Apparate-Bibliothek" sub-tab within the Projekt &gt; Daten area.
/// Exposes all component library entries (built-in + custom) grouped by type.
/// </summary>
public partial class ApparateBibliothekViewModel : ObservableObject
{
    /// <summary>All library entries, flat list.</summary>
    public ObservableCollection<ComponentLibraryEntry> Entries { get; } = new();

    /// <summary>Entries grouped by component type for display.</summary>
    public ObservableCollection<ApparateGruppe> Gruppen { get; } = new();

    [ObservableProperty] private ComponentLibraryEntry? selectedEntry;

    private readonly ComponentLibraryService _library;

    public ApparateBibliothekViewModel() : this(ComponentLibraryService.Instance) { }

    public ApparateBibliothekViewModel(ComponentLibraryService library)
    {
        _library = library;
        Reload();
    }

    /// <summary>Reloads entries from the service (built-in + custom).</summary>
    public void Reload()
    {
        var all = _library.GetAllEntries();

        Entries.Clear();
        foreach (var e in all)
            Entries.Add(e);

        Gruppen.Clear();
        foreach (var grp in all.GroupBy(e => e.ComponentType).OrderBy(g => g.Key.ToString()))
        {
            var gruppe = new ApparateGruppe(grp.Key);
            foreach (var e in grp)
                gruppe.Eintraege.Add(e);
            Gruppen.Add(gruppe);
        }
    }
}

/// <summary>
/// Represents a group of library entries for a single component type.
/// </summary>
public sealed class ApparateGruppe
{
    public ApparatTyp Typ { get; }
    public string Bezeichnung => Typ.ToString();
    public ObservableCollection<ComponentLibraryEntry> Eintraege { get; } = new();

    public ApparateGruppe(ApparatTyp typ)
    {
        Typ = typ;
    }
}
