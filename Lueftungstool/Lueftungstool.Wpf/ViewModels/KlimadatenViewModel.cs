using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Eigene Klimadaten des Anwenders (Menü «Daten → Klimadaten»). Das Programm bringt keine
/// Klimatabellen mit; die Stationen werden einmal eingetragen und bleiben auf diesem
/// Rechner gespeichert (<see cref="KlimadatenStore"/>).
/// </summary>
public partial class KlimadatenViewModel : ObservableObject
{
    public ObservableCollection<KlimaStation> Stationen { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StationEntfernenCommand))]
    private KlimaStation? selected;

    /// <summary>Es ist mindestens eine Station hinterlegt.</summary>
    public bool HatStationen => Stationen.Count > 0;

    public KlimadatenViewModel()
    {
        Stationen.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HatStationen));
        Laden();
    }

    /// <summary>Liest die gespeicherten Stationen neu ein (verwirft ungespeicherte Änderungen).</summary>
    public void Laden()
    {
        Stationen.Clear();
        foreach (var dto in KlimadatenStore.LoadAll())
            Stationen.Add(KlimaStation.FromDto(dto));
    }

    /// <summary>Speichert alle Stationen; Zeilen ohne jede Angabe werden weggelassen.</summary>
    public void Speichern()
        => KlimadatenStore.SaveAll(Stationen.Where(s => !s.IstLeer).Select(s => s.ToDto()));

    [RelayCommand]
    private void StationHinzufuegen()
    {
        var neu = new KlimaStation();
        Stationen.Add(neu);
        Selected = neu;
    }

    [RelayCommand(CanExecute = nameof(KannStationEntfernen))]
    private void StationEntfernen()
    {
        if (Selected is not { } s) return;

        var index = Stationen.IndexOf(s);
        Stationen.Remove(s);
        Selected = Stationen.Count == 0 ? null : Stationen[System.Math.Min(index, Stationen.Count - 1)];
    }

    private bool KannStationEntfernen() => Selected is not null;
}
