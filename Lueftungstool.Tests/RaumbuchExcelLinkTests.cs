using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>
/// Raumbuch ↔ Excel-Round-Trip: Export/Read headless (ClosedXML braucht kein Excel)
/// und die RoomId-basierte Rücksync-Logik (Upsert).
/// </summary>
public class RaumbuchExcelLinkTests
{
    private static RoomsViewModel EmptyVm()
    {
        var vm = new RoomsViewModel();
        vm.Rooms.Clear(); // Konstruktor legt einen Beispielraum an
        return vm;
    }

    // ── Export/Read-Round-Trip ──────────────────────────────────────────────

    [Fact]
    public void ExportUndRead_LiefertRoomIdUndWerteZurueck()
    {
        var vm = EmptyVm();
        var r = vm.QuickAddRoom("Testraum");
        r.Nutzung = "Büro";
        r.Area_m2 = 42;
        r.Persons = 3;

        var path = Path.Combine(Path.GetTempPath(), $"vcalc-rt-{Guid.NewGuid():N}.xlsx");
        try
        {
            RaumbuchExcelLinkService.Export(path, vm.Rooms.ToList());
            var read = RaumbuchExcelLinkService.Read(path);

            var row = Assert.Single(read);
            Assert.Equal(r.RoomId, row.RoomId);
            Assert.Equal("Testraum", row.Bezeichnung);
            Assert.Equal("Büro", row.Nutzung);
            Assert.Equal(42, row.Flaeche_m2);
            Assert.Equal(3, row.Personen);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    // ── Upsert ──────────────────────────────────────────────────────────────

    [Fact]
    public void Upsert_BekannteRoomId_AktualisiertBestehendenRaum()
    {
        var vm = EmptyVm();
        var r = vm.QuickAddRoom("Raum 1");

        vm.UpsertRoomsFromExcel(new List<RaumbuchExcelRow>
        {
            new() { RoomId = r.RoomId, Bezeichnung = "Raum 1", Nutzung = r.Nutzung, Flaeche_m2 = 99 },
        });

        Assert.Single(vm.Rooms);
        Assert.Equal(99, r.Area_m2);
    }

    [Fact]
    public void Upsert_UnbekannteRoomId_LegtNeuenRaumAn()
    {
        var vm = EmptyVm();
        vm.QuickAddRoom("Bestehend");

        vm.UpsertRoomsFromExcel(new List<RaumbuchExcelRow>
        {
            new() { RoomId = "", Bezeichnung = "Neu aus Excel", Nutzung = "Büro", Flaeche_m2 = 10 },
        });

        Assert.Equal(2, vm.Rooms.Count);
        Assert.Contains(vm.Rooms, x => x.Name == "Neu aus Excel");
    }

    [Fact]
    public void Upsert_FehlendeZeile_LoeschtNichts()
    {
        var vm = EmptyVm();
        var r = vm.QuickAddRoom("Bleibt");

        // Leere Rückgabe (in Excel wäre die Zeile gelöscht) → Raum bleibt erhalten.
        vm.UpsertRoomsFromExcel(new List<RaumbuchExcelRow>());

        Assert.Contains(r, vm.Rooms);
    }

    [Fact]
    public void Upsert_NutzungUndWert_ExcelWertBleibtErhalten()
    {
        var vm = EmptyVm();
        var r = vm.QuickAddRoom("R");

        // Nutzung UND ein override-getriebener Wert kommen zusammen aus Excel:
        // Nutzung wird zuerst gesetzt (Reset der Overrides), danach der Excel-Wert
        // gepinnt — er darf nicht vom Katalog-Default überschrieben werden.
        vm.UpsertRoomsFromExcel(new List<RaumbuchExcelRow>
        {
            new() { RoomId = r.RoomId, Bezeichnung = "R", Nutzung = "Büro", VdotPerArea_m3h = 7.77 },
        });

        Assert.Equal(7.77, r.VdotPerArea_m3h, 3);
    }
}
