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

    /// <summary>Früher las der Import die Volumenspalte und liess sie dann fallen.</summary>
    [Fact]
    public void ImportRooms_UebernimmtDasVolumen_OhneAngabeBleibtDerStartwert()
    {
        var vm = new RoomsViewModel();
        vm.ImportRooms(RoomImportParser.Parse(
            "Raum\tNutzung\tFläche [m²]\tPersonen\tVolumen [m³]\tV̇ gewählt [m³/h]\n" +
            "A\tBüro\t20\t2\t54.5\t120\n" +
            "B\tBüro\t20\t2\n" +
            "C\tBüro\t20\t2\t0\n"));

        Assert.Equal(54.5, vm.Rooms.Single(r => r.Name == "A").RoomVolume_m3);
        var startwert = new RoomRowViewModel().RoomVolume_m3;
        Assert.Equal(startwert, vm.Rooms.Single(r => r.Name == "B").RoomVolume_m3);
        Assert.Equal(startwert, vm.Rooms.Single(r => r.Name == "C").RoomVolume_m3);
    }

    /// <summary>Volumen = Fläche × lichte Höhe; nur für Räume mit Fläche in einem Geschoss mit Höhe.</summary>
    [Fact]
    public void VolumenAusLichterHoehe_NurWoFlaecheUndHoeheBekanntSind()
    {
        var vm = new RoomsViewModel();
        vm.Rooms.Clear();
        vm.Rooms.Add(new RoomRowViewModel { Name = "a", Geschoss = "EG", Area_m2 = 20 });
        vm.Rooms.Add(new RoomRowViewModel { Name = "b", Geschoss = "eg ", Area_m2 = 10, RoomVolume_m3 = 28 }); // stimmt schon
        vm.Rooms.Add(new RoomRowViewModel { Name = "c", Geschoss = "OG", Area_m2 = 20 });                     // ohne Höhe
        vm.Rooms.Add(new RoomRowViewModel { Name = "d", Geschoss = "EG", Area_m2 = 0 });
        vm.Rooms.Add(new RoomRowViewModel { Name = "e", Area_m2 = 20 });
        Assert.Empty(vm.VolumenAusLichterHoehe());

        vm.BindGeschosse([
            new GeschossHoeheRowViewModel { Geschoss = "EG", LichteHoehe_m = "2,80" },
            new GeschossHoeheRowViewModel { Geschoss = "OG", LichteHoehe_m = "" },
        ]);

        var (raum, volumen) = Assert.Single(vm.VolumenAusLichterHoehe());
        Assert.Equal("a", raum.Name);
        Assert.Equal(56, volumen, 6);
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
