using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    /// <summary>
    /// Room connection symbols currently placed on this schema canvas.
    /// </summary>
    public ObservableCollection<RoomLinkViewModel> RoomLinks { get; } = new();

    /// <summary>
    /// Rooms assigned to this anlage – injected by AnlageViewModel so the schema toolbar
    /// can open the AddRoomLinkDialog with the correct room list.
    /// </summary>
    private IReadOnlyList<RoomAssignmentViewModel>? _assignedRooms;
    public IReadOnlyList<RoomAssignmentViewModel>? AssignedRooms
    {
        get => _assignedRooms;
        set
        {
            _assignedRooms = value;
            // Referenzraum-Auswahl (Schall-Tab) hängt davon ab.
            OnPropertyChanged(nameof(SoundReferenceRoomChoices));
            OnPropertyChanged(nameof(HasSoundReferenceRoomChoices));
        }
    }

    // ------------------------------------------------------------------
    // Snap helper
    // ------------------------------------------------------------------

    /// <summary>
    /// Returns the Y coordinate for a RoomLink symbol so that it sits on the
    /// correct track line for the given medium (Zuluft or Abluft).
    /// Uses the same <see cref="GetLimit"/> method as device snap logic.
    /// </summary>
    public double GetRoomLinkYLine(Medium medium) => GetLimit(medium).YLine;

    // ------------------------------------------------------------------
    // DTO helpers (called from Persistence partial)
    // ------------------------------------------------------------------

    internal List<RoomLinkDto> RoomLinksToDto() =>
        RoomLinks.Select(lnk => new RoomLinkDto
        {
            Id     = lnk.Id,
            RoomId = lnk.RoomId,
            Medium = lnk.Medium,
            X      = lnk.X,
        }).ToList();

    internal void ApplyRoomLinksFromDto(IEnumerable<RoomLinkDto>? dtos)
    {
        RoomLinks.Clear();
        if (dtos is null) return;

        foreach (var dto in dtos)
        {
            var vm = new RoomLinkViewModel(
                string.IsNullOrEmpty(dto.Id) ? Guid.NewGuid().ToString("N") : dto.Id)
            {
                RoomId = dto.RoomId ?? "",
                Medium = dto.Medium,
                X      = dto.X,
                Y      = GetRoomLinkYLine(dto.Medium),
            };
            RoomLinks.Add(vm);
        }
    }

    // ------------------------------------------------------------------
    // Add / Remove / Drag
    // ------------------------------------------------------------------

    /// <summary>
    /// Add a new room link to the schema canvas.
    /// Called from UI (e.g. drag from room list or toolbar button).
    /// </summary>
    public void AddRoomLink(string roomId, Medium medium, string displayName = "")
    {
        var link = new RoomLinkViewModel(Guid.NewGuid().ToString("N"))
        {
            RoomId      = roomId,
            Medium      = medium,
            X           = GetNextXFor(medium, 46),
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? "(Raum)" : displayName,
        };
        link.Y = GetRoomLinkYLine(medium);
        RoomLinks.Add(link);
    }

    public void RemoveRoomLink(RoomLinkViewModel link) => RoomLinks.Remove(link);

    /// <summary>Apply a horizontal drag delta to a room link, clamped to the medium's track limits.</summary>
    public void ApplyRoomLinkDrag(RoomLinkViewModel link, double dx)
    {
        const double width = 46.0;
        var lim = GetLimit(link.Medium);
        link.X = Math.Clamp(link.X + dx, lim.XMin, lim.XMax - width);
    }

    // ------------------------------------------------------------------
    // ProjectDto helpers (called from Persistence partial)
    // ------------------------------------------------------------------

    internal void SaveRoomLinksToDto(ProjectDto dto) =>
        dto.RoomLinks = RoomLinksToDto();

    internal void LoadRoomLinksFromDto(ProjectDto dto) =>
        ApplyRoomLinksFromDto(dto.RoomLinks);
}
