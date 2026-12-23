using System.Collections.Generic;
using System.Linq;
using Lueftungstool.Wpf.ViewModels;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>
/// Sammel-Aktionen im Raumbuch: MoveRooms (Drag &amp; Drop in Bereiche/Geschosse)
/// und die Sicherheitsabfrage beim Sammel-Löschen (ConfirmBulkDelete).
/// </summary>
public class RoomsBulkActionsTests
{
    private static RoomsViewModel VmWithRooms(int count, out List<RoomRowViewModel> rooms)
    {
        var vm = new RoomsViewModel();
        vm.Rooms.Clear(); // Konstruktor legt einen Beispielraum an — für die Tests entfernen
        rooms = new List<RoomRowViewModel>();
        for (int i = 0; i < count; i++)
            rooms.Add(vm.QuickAddRoom($"Raum {i + 1}"));
        return vm;
    }

    // ── MoveRooms (Drag & Drop) ─────────────────────────────────────────────

    [Fact]
    public void MoveRooms_SetztGeschossUndBereichAufAllenRaeumen()
    {
        var vm = VmWithRooms(3, out var rooms);

        vm.MoveRooms(rooms.Take(2).ToList(), "1.OG", "Obergeschoss");

        Assert.Equal("1.OG", rooms[0].Geschoss);
        Assert.Equal("Obergeschoss", rooms[0].Bereich);
        Assert.Equal("1.OG", rooms[1].Geschoss);
        Assert.Equal("Obergeschoss", rooms[1].Bereich);
        // Nicht gezogener Raum bleibt unverändert.
        Assert.NotEqual("1.OG", rooms[2].Geschoss);
    }

    [Fact]
    public void MoveRooms_LeereListe_AendertNichts()
    {
        var vm = VmWithRooms(2, out var rooms);
        var geschossVorher = rooms[0].Geschoss;

        vm.MoveRooms(new List<RoomRowViewModel>(), "EG", "Erdgeschoss");

        Assert.Equal(geschossVorher, rooms[0].Geschoss);
        Assert.Equal(2, vm.Rooms.Count);
    }

    [Fact]
    public void MoveRooms_RegistriertNeuenBereichInBereichsliste()
    {
        var vm = VmWithRooms(1, out var rooms);

        vm.MoveRooms(rooms, "EG", "Zone Neu");

        Assert.Contains("Zone Neu", vm.Bereiche);
    }

    // ── RemoveSelected mit Sicherheitsabfrage ───────────────────────────────

    [Fact]
    public void RemoveSelected_RueckfrageAbgelehnt_LoeschtNichts()
    {
        var vm = VmWithRooms(3, out var rooms);
        vm.SelectedRooms.AddRange(rooms.Take(2));
        vm.ConfirmBulkDelete = _ => false;

        vm.RemoveSelectedCommand.Execute(null);

        Assert.Equal(3, vm.Rooms.Count);
    }

    [Fact]
    public void RemoveSelected_RueckfrageBestaetigt_LoeschtAlleMarkierten()
    {
        var vm = VmWithRooms(3, out var rooms);
        vm.SelectedRooms.AddRange(rooms.Take(2));
        int? gefragteAnzahl = null;
        vm.ConfirmBulkDelete = n => { gefragteAnzahl = n; return true; };

        vm.RemoveSelectedCommand.Execute(null);

        Assert.Equal(2, gefragteAnzahl);
        Assert.Single(vm.Rooms);
        Assert.Same(rooms[2], vm.Rooms[0]);
    }

    [Fact]
    public void RemoveSelected_EinzelnerRaum_LoeschtOhneRueckfrage()
    {
        var vm = VmWithRooms(2, out var rooms);
        vm.SelectedRooms.Add(rooms[0]);
        int aufrufe = 0;
        vm.ConfirmBulkDelete = _ => { aufrufe++; return false; };

        vm.RemoveSelectedCommand.Execute(null);

        Assert.Equal(0, aufrufe);       // bei 1 Raum keine Rückfrage
        Assert.Single(vm.Rooms);        // und trotzdem gelöscht
        Assert.Same(rooms[1], vm.Rooms[0]);
    }

    [Fact]
    public void RemoveSelected_OhneCallback_LoeschtWieBisher()
    {
        var vm = VmWithRooms(3, out var rooms);
        vm.SelectedRooms.AddRange(rooms);
        vm.ConfirmBulkDelete = null;

        vm.RemoveSelectedCommand.Execute(null);

        Assert.Empty(vm.Rooms);
    }

    // ── Auswahl-Modus (Kästchen, Apple-Stil) ────────────────────────────────

    [Fact]
    public void ExitSelectionMode_HaktAlleAbUndBeendetDenModus()
    {
        var vm = VmWithRooms(3, out var rooms);
        vm.EnterSelectionModeCommand.Execute(null);
        rooms[0].IsChecked = true;
        rooms[2].IsChecked = true;
        Assert.Equal(2, vm.CheckedCount);

        vm.ExitSelectionModeCommand.Execute(null);

        Assert.False(vm.IsSelectionMode);
        Assert.Equal(0, vm.CheckedCount);
        Assert.All(vm.Rooms, r => Assert.False(r.IsChecked));
    }

    [Fact]
    public void RemoveSelected_ImAuswahlModus_LoeschtDieAngehakten()
    {
        var vm = VmWithRooms(3, out var rooms);
        vm.EnterSelectionModeCommand.Execute(null);
        rooms[0].IsChecked = true;
        rooms[1].IsChecked = true;
        // Grid-Selektion zeigt woanders hin — im Auswahl-Modus zählen nur die Häkchen.
        vm.SelectedRooms.Add(rooms[2]);
        int? gefragteAnzahl = null;
        vm.ConfirmBulkDelete = n => { gefragteAnzahl = n; return true; };

        vm.RemoveSelectedCommand.Execute(null);

        Assert.Equal(2, gefragteAnzahl);
        Assert.Single(vm.Rooms);
        Assert.Same(rooms[2], vm.Rooms[0]);
    }

    [Fact]
    public void DuplicateSelectedRoom_ImAuswahlModus_DupliziertAlleAngehakten()
    {
        var vm = VmWithRooms(3, out var rooms);
        vm.EnterSelectionModeCommand.Execute(null);
        rooms[0].IsChecked = true;
        rooms[1].IsChecked = true;

        vm.DuplicateSelectedRoomCommand.Execute(null);

        Assert.Equal(5, vm.Rooms.Count);
        Assert.Equal(2, vm.Rooms.Count(r => r.Name.EndsWith("(Kopie)")));
        // Kopien starten ohne Häkchen — der Zähler bleibt bei 2.
        Assert.Equal(2, vm.CheckedCount);
    }

    [Fact]
    public void DuplicateSelectedRoom_OhneModus_DupliziertDenAusgewaehlten()
    {
        var vm = VmWithRooms(2, out var rooms);
        vm.SelectedRoom = rooms[0];

        vm.DuplicateSelectedRoomCommand.Execute(null);

        Assert.Equal(3, vm.Rooms.Count);
        Assert.Equal(rooms[0].Name + " (Kopie)", vm.SelectedRoom?.Name);
    }
}
