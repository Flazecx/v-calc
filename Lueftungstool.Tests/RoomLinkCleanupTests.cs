using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using System.Linq;

namespace Lueftungstool.Tests;

/// <summary>
/// Beim Löschen eines Raums im Raumbuch müssen dessen Schema-Raumanbindungen
/// (RoomLinks) in allen Anlagen mitentfernt werden. Vorher blieben verwaiste
/// Links mit toter RoomId stehen und schlugen via PlantComponentRegistry in
/// die Dokument-Module durch.
/// </summary>
public class RoomLinkCleanupTests
{
    [Fact]
    public void DeletingRoom_RemovesItsRoomLinks_FromAllAnlagen()
    {
        var rooms = new RoomsViewModel();
        var sizing = new SystemSizingViewModel(rooms);

        var room = new RoomRowViewModel { Name = "Büro 1" };
        var other = new RoomRowViewModel { Name = "Büro 2" };
        rooms.Rooms.Add(room);
        rooms.Rooms.Add(other);

        sizing.AddAnlageCommand.Execute(null); // zweite Anlage
        var a1 = sizing.Anlagen[0];
        var a2 = sizing.Anlagen[1];

        a1.Schema.AddRoomLink(room.RoomId, Medium.Zuluft, room.Name);
        a1.Schema.AddRoomLink(other.RoomId, Medium.Abluft, other.Name);
        a2.Schema.AddRoomLink(room.RoomId, Medium.Zuluft, room.Name);

        rooms.Rooms.Remove(room);

        Assert.DoesNotContain(a1.Schema.RoomLinks, l => l.RoomId == room.RoomId);
        Assert.DoesNotContain(a2.Schema.RoomLinks, l => l.RoomId == room.RoomId);

        // Links anderer Räume bleiben unangetastet.
        var remaining = Assert.Single(a1.Schema.RoomLinks);
        Assert.Equal(other.RoomId, remaining.RoomId);
    }

    [Fact]
    public void DeletingRoom_WithoutRoomLinks_DoesNotThrow()
    {
        var rooms = new RoomsViewModel();
        var sizing = new SystemSizingViewModel(rooms);

        var room = new RoomRowViewModel { Name = "Lager" };
        rooms.Rooms.Add(room);
        rooms.Rooms.Remove(room);

        Assert.Empty(sizing.Anlagen[0].Schema.RoomLinks);
    }
}
