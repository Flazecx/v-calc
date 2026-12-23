using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Ein Eintrag im Verwaltungs-Dialog. <see cref="Original"/> ist der Name beim Öffnen
/// (null = neu angelegt); <see cref="Name"/> ist der aktuelle, ggf. umbenannte Name.
/// </summary>
public partial class BereichEditItem : ObservableObject
{
    public string? Original { get; }

    [ObservableProperty] private string name;

    public BereichEditItem(string? original, string name)
    {
        Original = original;
        this.name = name;
    }
}

/// <summary>
/// ViewModel des Dialogs „Bereiche verwalten…": Bereiche/Zonen anlegen, umbenennen, löschen.
/// Arbeitet auf einer Kopie; das Ergebnis (Endliste, Umbenennungen, Löschungen) wird erst bei
/// „OK" über <see cref="RoomsViewModel.ApplyBereichManagement"/> auf die Räume angewandt.
/// </summary>
public partial class BereichVerwaltenViewModel : ObservableObject
{
    public ObservableCollection<BereichEditItem> Items { get; } = new();

    /// <summary>Beim Öffnen vorhandene Bereiche – Basis für die Löscherkennung.</summary>
    private readonly List<string> _ursprung = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand))]
    private BereichEditItem? selectedItem;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    private string newName = "";

    public BereichVerwaltenViewModel(IEnumerable<string> existing)
    {
        foreach (var b in existing
                     .Where(s => !string.IsNullOrWhiteSpace(s))
                     .Select(s => s.Trim())
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
        {
            Items.Add(new BereichEditItem(b, b));
            _ursprung.Add(b);
        }
    }

    private bool CanAdd() => !string.IsNullOrWhiteSpace(NewName);

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void Add()
    {
        var n = NewName.Trim();
        if (n.Length == 0) return;

        var vorhanden = Items.FirstOrDefault(i =>
            string.Equals(i.Name?.Trim(), n, StringComparison.OrdinalIgnoreCase));
        if (vorhanden != null)
        {
            // schon vorhanden – nur auswählen statt doppelt anlegen
            SelectedItem = vorhanden;
            NewName = "";
            return;
        }

        var item = new BereichEditItem(null, n);
        Items.Add(item);
        SelectedItem = item;
        NewName = "";
    }

    private bool CanRemove() => SelectedItem != null;

    [RelayCommand(CanExecute = nameof(CanRemove))]
    private void Remove()
    {
        if (SelectedItem == null) return;
        var idx = Items.IndexOf(SelectedItem);
        Items.Remove(SelectedItem);
        SelectedItem = Items.Count == 0 ? null : Items[Math.Min(idx, Items.Count - 1)];
    }

    /// <summary>
    /// Prüft die aktuelle Liste auf leere Namen und Duplikate (Groß-/Kleinschreibung-unabhängig).
    /// </summary>
    public bool Validate(out string? error)
    {
        var namen = Items.Select(i => i.Name?.Trim() ?? "").ToList();

        if (namen.Any(string.IsNullOrEmpty))
        {
            error = "Ein Bereichsname darf nicht leer sein.";
            return false;
        }

        var dup = namen
            .GroupBy(s => s, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(g => g.Count() > 1);
        if (dup != null)
        {
            error = $"Der Bereich '{dup.Key}' kommt mehrfach vor.";
            return false;
        }

        error = null;
        return true;
    }

    /// <summary>Endgültige Bereichsliste (getrimmt).</summary>
    public IReadOnlyList<string> FinalList =>
        Items.Select(i => i.Name.Trim()).ToList();

    /// <summary>Umbenennungen: alter Name → neuer Name (nur tatsächlich geänderte Bestands-Bereiche).</summary>
    public IReadOnlyDictionary<string, string> Renames
    {
        get
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var i in Items)
            {
                if (i.Original == null) continue;
                var neu = i.Name.Trim();
                if (!string.Equals(i.Original, neu, StringComparison.Ordinal))
                    map[i.Original] = neu;
            }
            return map;
        }
    }

    /// <summary>Entfernte Bereiche: vorhandene Originale, die in der Endliste nicht mehr existieren.</summary>
    public IReadOnlyCollection<string> Removed
    {
        get
        {
            var verbleibendeOriginale = new HashSet<string>(
                Items.Where(i => i.Original != null).Select(i => i.Original!),
                StringComparer.OrdinalIgnoreCase);

            // Originale, die beim Öffnen existierten, jetzt aber weg sind.
            return _ursprung
                .Where(o => !verbleibendeOriginale.Contains(o))
                .ToList();
        }
    }
}
