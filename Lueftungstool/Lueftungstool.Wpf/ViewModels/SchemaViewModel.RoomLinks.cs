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
            AktualisiereRaumnamen();
        }
    }

    /// <summary>
    /// Schreibt die Raumnamen aus dem Raumbuch an die Raumanschlüsse – nach dem Laden und wenn ein
    /// Raum umbenannt wird. Gespeichert ist nur die Raum-ID; ohne diesen Schritt hiess nach dem
    /// Öffnen jeder Anschluss «(Raum)».
    /// </summary>
    internal void AktualisiereRaumnamen()
    {
        var geaendert = false;
        foreach (var link in RoomLinks)
        {
            var name = AssignedRooms?.FirstOrDefault(r => r.Room.RoomId == link.RoomId)?.DisplayName;
            if (name is null || name == link.DisplayName) continue;

            link.DisplayName = name;
            geaendert = true;
        }

        if (geaendert)
            RecalcHydraulicBalance(); // die Tabelle im Bericht nennt die Räume beim Namen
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
                // Ältere Stände: dieselbe Umrechnung wie bei den Apparaten
                X      = dto.Medium is Medium.Zuluft or Medium.Abluft && _umrechnungAlterLagen is { } neu
                             ? neu(dto.X) : dto.X,
                Y      = GetRoomLinkYLine(dto.Medium),
            };
            RoomLinks.Add(vm);
        }

        AktualisiereRaumnamen();
    }

    // ------------------------------------------------------------------
    // Add / Remove / Drag
    // ------------------------------------------------------------------

    /// <summary>
    /// Setzt einen Raumanschluss an den Luftweg: an das Ende, das zum Raum zeigt, oder – wenn dort
    /// schon etwas steht – auf den nächsten freien Platz Richtung Gerät.
    /// </summary>
    public void AddRoomLink(string roomId, Medium medium, string displayName = "")
    {
        var link = new RoomLinkViewModel(Guid.NewGuid().ToString("N"))
        {
            RoomId      = roomId,
            Medium      = medium,
            X           = PlatzFuerRaumanschluss(medium),
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? "(Raum)" : displayName,
        };
        link.Y = GetRoomLinkYLine(medium);
        RoomLinks.Add(link);
        RecalcHydraulicBalance();
    }

    public void RemoveRoomLink(RoomLinkViewModel link)
    {
        if (RoomLinks.Remove(link))
            RecalcHydraulicBalance();
    }

    /// <summary>
    /// Freier Platz für eine Marke, vom Raumende des Luftwegs her gesucht. Ist die Spur voll,
    /// liegt sie am Raumende auf dem, was dort steht – der Anwender kann sie verschieben.
    /// </summary>
    private double PlatzFuerRaumanschluss(Medium medium)
    {
        var gap = Config.SchemaLayout.DeviceGap;
        var lim = GetLimit(medium);
        double min = lim.XMin;
        double max = lim.XMax - RoomLinkWidth;
        bool raumRechts = !IsUnitRightOf(medium);
        double raumEnde = raumRechts ? max : min;

        var belegt = Devices.Where(d => d.Medium == medium)
            .Select(d => (Links: d.X, Rechts: d.X + d.Width))
            .Concat(RoomLinks.Where(l => l.Medium == medium)
                .Select(l => (Links: l.X, Rechts: l.X + RoomLinkWidth)))
            .ToList();

        // In Frage kommen das Raumende und die Plätze gleich neben dem, was schon steht
        var plaetze = belegt
            .Select(b => raumRechts ? b.Links - gap - RoomLinkWidth : b.Rechts + gap)
            .Prepend(raumEnde)
            .Where(x => x >= min && x <= max)
            .Where(x => belegt.All(b => x + RoomLinkWidth <= b.Links || x >= b.Rechts))
            .OrderBy(x => Math.Abs(x - raumEnde))
            .ToList();

        return plaetze.Count > 0 ? plaetze[0] : raumEnde;
    }

    /// <summary>
    /// Zieht die Marken auf ihre Spur nach, wenn sich deren Lage ändert – etwa, weil Zu- und Abluft
    /// beim Wechsel der Wärmerückgewinnung die Höhe tauschen.
    /// </summary>
    private void SnapRoomLinksToTracks()
    {
        foreach (var link in RoomLinks)
        {
            var lim = GetLimit(link.Medium);
            link.Y = lim.YLine;
            link.X = Math.Clamp(link.X, lim.XMin, lim.XMax - RoomLinkWidth);
        }
    }

    /// <summary>Apply a horizontal drag delta to a room link, clamped to the medium's track limits.</summary>
    public void ApplyRoomLinkDrag(RoomLinkViewModel link, double dx)
    {
        var lim = GetLimit(link.Medium);
        link.X = Math.Clamp(link.X + dx, lim.XMin, lim.XMax - RoomLinkWidth);
    }

    // ------------------------------------------------------------------
    // ProjectDto helpers (called from Persistence partial)
    // ------------------------------------------------------------------

    internal void SaveRoomLinksToDto(ProjectDto dto) =>
        dto.RoomLinks = RoomLinksToDto();

    internal void LoadRoomLinksFromDto(ProjectDto dto) =>
        ApplyRoomLinksFromDto(dto.RoomLinks);
}
