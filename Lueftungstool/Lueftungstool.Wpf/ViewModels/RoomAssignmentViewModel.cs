using CommunityToolkit.Mvvm.ComponentModel;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Wraps a RoomRowViewModel with an IsAssigned flag for use in Anlagenauslegung.
/// </summary>
public partial class RoomAssignmentViewModel : ObservableObject
{
    [ObservableProperty] private bool isAssigned;

    /// <summary>
    /// False when this room is already assigned to a different Anlage
    /// (hides it from the current Anlage's list).
    /// </summary>
    private bool _isAvailable = true;
    public bool IsAvailable
    {
        get => _isAvailable;
        set => SetProperty(ref _isAvailable, value);
    }

    public RoomRowViewModel Room { get; }

    public string DisplayName => string.IsNullOrWhiteSpace(Room.Name) ? "(Raum)" : Room.Name;
    public double VdotRequired_m3h => Room.VdotRequired_m3h;

    public RoomAssignmentViewModel(RoomRowViewModel room, bool isAssigned = false)
    {
        Room = room;
        IsAssigned = isAssigned;
        Room.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(RoomRowViewModel.Name))
                OnPropertyChanged(nameof(DisplayName));
            if (e.PropertyName == nameof(RoomRowViewModel.VdotRequired_m3h))
                OnPropertyChanged(nameof(VdotRequired_m3h));
        };
    }
}
