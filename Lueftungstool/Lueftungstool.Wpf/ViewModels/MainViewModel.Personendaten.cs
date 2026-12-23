using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Dialogs;
using Lueftungstool.Wpf.Utilities;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Partial class containing all Personendaten (person activity database) logic.
/// The database is standalone and not yet integrated into calculations.
/// </summary>
public partial class MainViewModel
{
    // ── Collections ──────────────────────────────────────────────────────────

    public ObservableCollection<PersonendatenRowViewModel> Personendaten { get; } = new();

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    private PersonendatenRowViewModel? selectedPersonendatensatz;

    public ObservableCollection<Persistence.PersonendatenSetDto> PersonendatenSets { get; } = new();

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyCanExecuteChangedFor(nameof(RemoveSelectedPersonendatenSetCommand))]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyCanExecuteChangedFor(nameof(RenameSelectedPersonendatenSetCommand))]
    private Persistence.PersonendatenSetDto? selectedPersonendatenSet;

    // ── Initialization (called from constructor) ─────────────────────────────

    internal void LoadPersonendatenFromStore()
    {
        PersonendatenSets.Clear();
        var sets = Persistence.PersonendatenStore.LoadAll();

        if (sets.Count == 0)
        {
            // Startwerte: aus der Wärmebilanz gerechnet, keine Tabellenwerte (siehe DefaultPersonendaten)
            sets.Add(Persistence.DefaultPersonendaten.Build());
            Persistence.PersonendatenStore.SaveAll(sets);
        }

        foreach (var s in sets) PersonendatenSets.Add(s);

        SelectedPersonendatenSet = PersonendatenSets.FirstOrDefault();
        ApplySelectedPersonendatenSetToUi();
    }

    partial void OnSelectedPersonendatenSetChanging(
        Persistence.PersonendatenSetDto? oldValue,
        Persistence.PersonendatenSetDto? newValue)
    {
        if (oldValue is null) return;
        SavePersonendatenToStore();
    }

    partial void OnSelectedPersonendatenSetChanged(Persistence.PersonendatenSetDto? value)
    {
        ApplySelectedPersonendatenSetToUi();
    }

    private void ApplySelectedPersonendatenSetToUi()
    {
        foreach (var r in Personendaten)
            r.PropertyChanged -= OnPersonendatenRowChanged;

        Personendaten.Clear();
        SelectedPersonendatensatz = null;

        var set = SelectedPersonendatenSet;
        if (set == null) return;

        foreach (var r in set.Rows)
        {
            var vm = new PersonendatenRowViewModel
            {
                Aktivitaet      = r.Aktivitaet,
                WaermelastSens_W = r.WaermelastSens_W ?? "",
                Feuchtelast_gh  = r.Feuchtelast_gh ?? "",
                Metabolisch_W   = r.Metabolisch_W ?? "",
                CloWert         = r.CloWert ?? "",
                Bemerkung       = r.Bemerkung ?? "",
            };
            vm.PropertyChanged += OnPersonendatenRowChanged;
            Personendaten.Add(vm);
        }
    }

    private void OnPersonendatenRowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        SavePersonendatenToStore();
    }

    private void SavePersonendatenToStore()
    {
        var set = SelectedPersonendatenSet;
        if (set == null) return;

        set.Rows = Personendaten
            .Select(x => new Persistence.PersonendatenRowDto
            {
                Aktivitaet      = (x.Aktivitaet ?? "").Trim(),
                WaermelastSens_W = x.WaermelastSens_W,
                Feuchtelast_gh  = x.Feuchtelast_gh,
                Metabolisch_W   = x.Metabolisch_W,
                CloWert         = x.CloWert,
                Bemerkung       = x.Bemerkung,
            })
            .Where(r => !string.IsNullOrWhiteSpace(r.Aktivitaet))
            .ToList();

        Persistence.PersonendatenStore.SaveAll(PersonendatenSets.ToList());
    }

    // ── Commands ─────────────────────────────────────────────────────────────

    [RelayCommand]
    private void OpenPersonendaten()
    {
        var dlg = new PersonendatenDialog
        {
            Owner = WindowHelper.FindMainWindow(),
            DataContext = this
        };
        dlg.ShowDialog();
    }

    [RelayCommand]
    private void AddPersonendatensatz()
    {
        var row = new PersonendatenRowViewModel { Aktivitaet = "" };
        row.PropertyChanged += OnPersonendatenRowChanged;
        Personendaten.Add(row);
        SelectedPersonendatensatz = row;
        SavePersonendatenToStore();
    }

    [RelayCommand]
    private void RemoveSelectedPersonendatensatz()
    {
        if (SelectedPersonendatensatz is null) return;
        SelectedPersonendatensatz.PropertyChanged -= OnPersonendatenRowChanged;
        Personendaten.Remove(SelectedPersonendatensatz);
        SelectedPersonendatensatz = null;
        SavePersonendatenToStore();
    }

    [RelayCommand]
    private void AddPersonendatenSet()
    {
        var name = MakeUniquePersonendatenSetName("Neuer Satz");
        var set = new Persistence.PersonendatenSetDto { Name = name, Rows = new() };
        PersonendatenSets.Add(set);
        SelectedPersonendatenSet = set;

        var row = new PersonendatenRowViewModel { Aktivitaet = "" };
        row.PropertyChanged += OnPersonendatenRowChanged;
        Personendaten.Add(row);
        SelectedPersonendatensatz = row;

        SavePersonendatenToStore();
    }

    private bool CanRemoveSelectedPersonendatenSet() =>
        SelectedPersonendatenSet != null && PersonendatenSets.Count > 1;

    [RelayCommand(CanExecute = nameof(CanRemoveSelectedPersonendatenSet))]
    private void RemoveSelectedPersonendatenSet()
    {
        var set = SelectedPersonendatenSet;
        if (set == null) return;
        if (!_dialogService.ShowConfirmation($"Satz \"{set.Name}\" wirklich löschen?", "Personendaten")) return;

        PersonendatenSets.Remove(set);
        SelectedPersonendatenSet = PersonendatenSets.FirstOrDefault();
        SavePersonendatenToStore();
    }

    private bool HasSelectedPersonendatenSet() => SelectedPersonendatenSet != null;

    [RelayCommand(CanExecute = nameof(HasSelectedPersonendatenSet))]
    private void RenameSelectedPersonendatenSet()
    {
        var set = SelectedPersonendatenSet;
        if (set == null) return;

        var dlg = new Lueftungstool.Wpf.Views.RenameDialog("Satz umbenennen", set.Name ?? "Satz")
        {
            Owner = Application.Current?.MainWindow
        };
        if (dlg.ShowDialog() != true) return;

        var newName = (dlg.NewName ?? "").Trim();
        if (string.IsNullOrWhiteSpace(newName)) return;

        newName = MakeUniquePersonendatenSetName(newName);
        var idx = PersonendatenSets.IndexOf(set);
        PersonendatenSets.Remove(set);
        set.Name = newName;
        PersonendatenSets.Insert(idx < 0 ? 0 : idx, set);
        SelectedPersonendatenSet = set;

        SavePersonendatenToStore();
    }

    private string MakeUniquePersonendatenSetName(string baseName)
    {
        var name = baseName.Trim();
        if (string.IsNullOrWhiteSpace(name)) name = "Set";

        var existing = new System.Collections.Generic.HashSet<string>(
            PersonendatenSets.Select(s => (s.Name ?? "").Trim()),
            System.StringComparer.OrdinalIgnoreCase);

        if (!existing.Contains(name)) return name;

        int i = 2;
        while (existing.Contains($"{name} ({i})")) i++;
        return $"{name} ({i})";
    }
}
