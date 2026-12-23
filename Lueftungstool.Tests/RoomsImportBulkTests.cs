using Lueftungstool.Wpf.Services.Rooms;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>Tests für Raum-Import (ImportRooms) und Sammelbearbeitung (ApplyBulkEdit).</summary>
public class RoomsImportBulkTests
{
    [Fact]
    public void ImportRooms_AddsRoomsWithParsedValues()
    {
        var vm = new RoomsViewModel();
        int before = vm.Rooms.Count;

        vm.ImportRooms(new[]
        {
            new ParsedRoom("A", "Büro", 20, 2),
            new ParsedRoom("B", null, null, null),
        });

        Assert.Equal(before + 2, vm.Rooms.Count);
        var a = vm.Rooms.Single(r => r.Name == "A");
        Assert.Equal("Büro", a.Nutzung);
        Assert.Equal(20, a.Area_m2);
        Assert.Equal(2, a.Persons);
    }

    [Fact]
    public void ApplyBulkEdit_SetsOnlyNonNullFields()
    {
        var vm = new RoomsViewModel();
        var r1 = new RoomRowViewModel { Name = "x", Geschoss = "EG", Bereich = "A", Nutzung = "Büro" };
        var r2 = new RoomRowViewModel { Name = "y", Geschoss = "EG", Bereich = "A", Nutzung = "Büro" };

        vm.ApplyBulkEdit(new[] { r1, r2 }, nutzung: "Lager", geschoss: null, bereich: "B");

        Assert.Equal("Lager", r1.Nutzung);
        Assert.Equal("Lager", r2.Nutzung);
        Assert.Equal("EG", r1.Geschoss);   // geschoss=null → unverändert
        Assert.Equal("B", r1.Bereich);
        Assert.Equal("B", r2.Bereich);
    }
}
