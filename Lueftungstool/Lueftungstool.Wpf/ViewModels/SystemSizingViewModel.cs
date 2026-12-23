using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SystemSizingViewModel : ObservableObject
{
    private readonly RoomsViewModel _rooms;

    public ObservableCollection<AnlageViewModel> Anlagen { get; } = new();

    [ObservableProperty] private AnlageViewModel? selectedAnlage;

    public SystemSizingViewModel(RoomsViewModel rooms)
    {
        _rooms = rooms;
        _rooms.Rooms.CollectionChanged += Rooms_CollectionChanged;

        // Default: one system
        var defaultAnlage = new AnlageViewModel { Name = "Anlage 1" };
        Anlagen.Add(defaultAnlage);
        SelectedAnlage = defaultAnlage;

        // Add existing rooms to all anlagen
        foreach (var room in _rooms.Rooms)
            AddRoomToAllAnlagen(room);
    }

    void Rooms_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
            foreach (RoomRowViewModel room in e.NewItems)
                AddRoomToAllAnlagen(room);

        if (e.OldItems != null)
            foreach (RoomRowViewModel room in e.OldItems)
                RemoveRoomFromAllAnlagen(room);
    }

    private void AddRoomToAllAnlagen(RoomRowViewModel room)
    {
        foreach (var anlage in Anlagen)
        {
            if (!anlage.RoomAssignments.Any(ra => ra.Room == room))
            {
                var ra = new RoomAssignmentViewModel(room);
                ra.PropertyChanged += RoomAssignment_IsAssignedChanged;
                anlage.RoomAssignments.Add(ra);
            }
        }
        RefreshRoomAvailability();
    }

    private void RemoveRoomFromAllAnlagen(RoomRowViewModel room)
    {
        foreach (var anlage in Anlagen)
        {
            var existing = anlage.RoomAssignments.FirstOrDefault(ra => ra.Room == room);
            if (existing != null)
            {
                existing.PropertyChanged -= RoomAssignment_IsAssignedChanged;
                anlage.RoomAssignments.Remove(existing);
            }

            // Schema-Raumanbindungen des gelöschten Raums mitentfernen — sonst bleiben
            // verwaiste RoomLinks stehen, die auf eine nicht mehr existierende RoomId zeigen
            // (und via PlantComponentRegistry in die Dokument-Module durchschlagen).
            var orphaned = anlage.Schema.RoomLinks
                .Where(l => l.RoomId == room.RoomId)
                .ToList();
            foreach (var link in orphaned)
                anlage.Schema.RemoveRoomLink(link);
        }
        RefreshRoomAvailability();
    }

    [RelayCommand]
    private void AddAnlage()
    {
        var newAnlage = new AnlageViewModel { Name = $"Anlage {Anlagen.Count + 1}" };
        // Heizgradtage gelten für den Standort: die neue Anlage beginnt mit dem Wert des Projekts,
        // nicht mit dem Startwert.
        if ((SelectedAnlage ?? Anlagen.FirstOrDefault()) is { } vorhandene)
            newAnlage.Schema.EnergyReport.Heizgradtage = vorhandene.Schema.EnergyReport.Heizgradtage;
        foreach (var room in _rooms.Rooms)
        {
            var ra = new RoomAssignmentViewModel(room);
            ra.PropertyChanged += RoomAssignment_IsAssignedChanged;
            newAnlage.RoomAssignments.Add(ra);
        }
        Anlagen.Add(newAnlage);
        SelectedAnlage = newAnlage;
        RefreshRoomAvailability();
    }

    /// <summary>Rückfrage vor dem Entfernen einer Anlage (Text, Titel). Null = keine Rückfrage
    /// (z.B. in Tests); wird von SystemSizingView verdrahtet.</summary>
    public Func<string, string, bool>? Rueckfrage { get; set; }

    [RelayCommand]
    private void RemoveSelectedAnlage()
    {
        if (SelectedAnlage is null) return;
        if (Rueckfrage is { } frage
            && !frage($"«{SelectedAnlage.Name}» entfernen? Schema, Druckverlust, Schall und alle weiteren Angaben dieser "
                    + "Anlage gehen verloren; die Räume im Raumbuch bleiben. Das lässt sich nicht rückgängig machen.",
                "Anlage entfernen"))
            return;

        var idx = Anlagen.IndexOf(SelectedAnlage);
        var heizgradtage = SelectedAnlage.Schema.EnergyReport.Heizgradtage;
        foreach (var ra in SelectedAnlage.RoomAssignments)
            ra.PropertyChanged -= RoomAssignment_IsAssignedChanged;
        Anlagen.Remove(SelectedAnlage);
        if (Anlagen.Count == 0)
        {
            var fallback = new AnlageViewModel { Name = "Anlage 1" };
            fallback.Schema.EnergyReport.Heizgradtage = heizgradtage;   // Standort bleibt derselbe
            foreach (var room in _rooms.Rooms)
            {
                var ra = new RoomAssignmentViewModel(room);
                ra.PropertyChanged += RoomAssignment_IsAssignedChanged;
                fallback.RoomAssignments.Add(ra);
            }
            Anlagen.Add(fallback);
        }
        SelectedAnlage = Anlagen[Math.Max(0, Math.Min(idx, Anlagen.Count - 1))];
        RefreshRoomAvailability();
    }

    /// <summary>
    /// Restores Anlagen from persisted DTOs. Called after rooms are loaded.
    /// </summary>
    public void ApplyAnlagenDtos(IEnumerable<Persistence.AnlageDto> dtos)
    {
        // Unsubscribe from existing Anlagen
        foreach (var anlage in Anlagen)
            foreach (var ra in anlage.RoomAssignments)
                ra.PropertyChanged -= RoomAssignment_IsAssignedChanged;

        Anlagen.Clear();

        foreach (var dto in dtos)
        {
            var anlage = new AnlageViewModel
            {
                Name = dto.Name ?? "Anlage",
                Gleichzeitigkeit = dto.Gleichzeitigkeit,
                GleichzeitigkeitText = dto.Gleichzeitigkeit.ToString("0.###", System.Globalization.CultureInfo.CurrentCulture),
                AnlageId = !string.IsNullOrEmpty(dto.AnlageId) ? dto.AnlageId : System.Guid.NewGuid().ToString("D")
            };

            var assignedIds = new HashSet<string>(dto.AssignedRoomIds ?? new());

            foreach (var room in _rooms.Rooms)
            {
                var assigned = assignedIds.Contains(room.RoomId);
                var ra = new RoomAssignmentViewModel(room, assigned);
                ra.PropertyChanged += RoomAssignment_IsAssignedChanged;
                anlage.RoomAssignments.Add(ra);
            }

            if (dto.Schema != null)
                anlage.Schema.ApplySchemaDto(dto.Schema);

            Anlagen.Add(anlage);
        }

        if (Anlagen.Count == 0)
        {
            var fallback = new AnlageViewModel { Name = "Anlage 1" };
            foreach (var room in _rooms.Rooms)
            {
                var ra = new RoomAssignmentViewModel(room);
                ra.PropertyChanged += RoomAssignment_IsAssignedChanged;
                fallback.RoomAssignments.Add(ra);
            }
            Anlagen.Add(fallback);
        }

        SelectedAnlage = Anlagen[0];
        RefreshRoomAvailability();
    }

    private void RoomAssignment_IsAssignedChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RoomAssignmentViewModel.IsAssigned))
            RefreshRoomAvailability();
    }

    /// <summary>
    /// Recalculates IsAvailable for every RoomAssignment across all Anlagen.
    /// A room is available if it is assigned to this Anlage or not assigned to any other.
    /// </summary>
    private void RefreshRoomAvailability()
    {
        var assignedRooms = new Dictionary<RoomRowViewModel, AnlageViewModel>();
        foreach (var anlage in Anlagen)
            foreach (var ra in anlage.RoomAssignments)
                if (ra.IsAssigned)
                    assignedRooms[ra.Room] = anlage;

        foreach (var anlage in Anlagen)
            foreach (var ra in anlage.RoomAssignments)
            {
                if (assignedRooms.TryGetValue(ra.Room, out var owner))
                    ra.IsAvailable = owner == anlage;
                else
                    ra.IsAvailable = true;
            }
    }

    /// <summary>
    /// Converts current Anlagen to DTOs for persistence.
    /// </summary>
    public List<Persistence.AnlageDto> ToAnlagenDtos()
    {
        return Anlagen.Select(a => new Persistence.AnlageDto
        {
            AnlageId = a.AnlageId,
            Name = a.Name,
            Gleichzeitigkeit = a.Gleichzeitigkeit,
            AssignedRoomIds = a.RoomAssignments
                .Where(ra => ra.IsAssigned)
                .Select(ra => ra.Room.RoomId)
                .ToList(),
            Schema = a.Schema.ToSchemaDto(),
        }).ToList();
    }
}
