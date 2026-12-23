using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using System.Collections.ObjectModel;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel für das Änderungsprotokoll (Issue #432). Kapselt die
/// <see cref="ChangeLogService.Entries"/> und stellt Zähler + Leeren-Befehl bereit.
/// Analog zu <see cref="NotificationCenterViewModel"/>.
/// </summary>
public partial class ChangeLogViewModel : ObservableObject
{
    private readonly ChangeLogService _service;

    public ChangeLogViewModel() : this(ChangeLogService.Instance) { }

    public ChangeLogViewModel(ChangeLogService service)
    {
        _service = service;
        _service.Entries.CollectionChanged += (_, _) => RefreshCounters();
    }

    /// <summary>Protokolleinträge, neueste zuerst (max. 200).</summary>
    public ObservableCollection<ChangeLogEntry> Entries => _service.Entries;

    /// <summary>Anzahl der Protokolleinträge (für Badge/Anzeige).</summary>
    public int TotalCount => _service.Entries.Count;

    /// <summary>Ob überhaupt Einträge vorhanden sind.</summary>
    public bool HasEntries => _service.Entries.Count > 0;

    /// <summary>Ob das Protokoll leer ist (für Leer-Zustand-Hinweis).</summary>
    public bool IsEmpty => _service.Entries.Count == 0;

    [RelayCommand]
    private void Clear() => _service.Clear();

    private void RefreshCounters()
    {
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(HasEntries));
        OnPropertyChanged(nameof(IsEmpty));
    }
}
