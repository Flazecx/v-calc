using Lueftungstool.Core.Loads;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using Psy = Lueftungstool.Core.Psychrometrics.Psychrometrics;

namespace Lueftungstool.Tests;

/// <summary>
/// Personenlasten eines Raums: gerechnet wird mit der sensiblen Wärme ΦP und der Feuchteabgabe gP
/// je Person, die am Raum stehen – im Raumbuch wie in der Personen-Überlagerung des h-x-Diagramms.
/// </summary>
public class RoomRowViewModelActivityTests
{
    [Fact]
    public void Personenlast_OhnePersonen_IstNull()
    {
        var room = new RoomRowViewModel { Persons = 0, PhiP_Wp = 70, GP_ghp = 80 };

        Assert.Equal(0.0, room.PhiPersTot_W);
        Assert.Equal(0.0, room.GPersTot_gh);
    }

    [Fact]
    public void Personenlast_FolgtDenWertenAmRaum()
    {
        var room = new RoomRowViewModel { Persons = 5, PhiP_Wp = 70, GP_ghp = 80 };

        Assert.Equal(350.0, room.PhiPersTot_W);   // 5 × 70 W
        Assert.Equal(400.0, room.GPersTot_gh);    // 5 × 80 g/h

        room.PhiP_Wp = 120;
        room.Persons = 10;

        Assert.Equal(1200.0, room.PhiPersTot_W);
        Assert.Equal(800.0, room.GPersTot_gh);
    }

    [Fact]
    public void Altfeld_Taetigkeit_AendertDiePersonenlastNicht()
    {
        // Das Feld älterer Projektdateien bleibt lesbar, rechnet aber nirgends mehr mit.
        var room = new RoomRowViewModel { Persons = 5, PhiP_Wp = 70, GP_ghp = 80 };

        room.ActivityLevel = ActivityLevel.SchwereTaetigkeit;

        Assert.Equal(350.0, room.PhiPersTot_W);
        Assert.Equal(400.0, room.GPersTot_gh);
    }

    // ── Personen-Überlagerung im h-x-Diagramm ───────────────────────────────────

    private const double HoeheM = 400;

    private static SchemaViewModel Anlage(double vZuluft, params RoomAssignmentViewModel[] raeume)
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));
        vm.Anlagenhoehe_m = HoeheM;
        vm.UseWinter = true;
        vm.SupplyVdot_m3h = vZuluft;
        vm.ExtractVdot_m3h = vZuluft;
        vm.WrgEnabled = false;
        // Milde Aussenluft, damit der Raumzustand nicht an die Sättigungsgrenze stösst
        vm.StartAussenluft = Psy.StateFromTRh(18, 40, HoeheM);
        vm.StartAbluft = Psy.StateFromTRh(22, 40, HoeheM);
        vm.AssignedRooms = raeume;
        vm.HxShowOccupantLoad = true;
        vm.Recalculate();
        return vm;
    }

    private static RoomAssignmentViewModel Raum(int personen, double phiP, double gP, bool zugeordnet = true)
        => new(new RoomRowViewModel { Persons = personen, PhiP_Wp = phiP, GP_ghp = gP }, zugeordnet);

    [Fact]
    public void Ueberlagerung_RechnetMitDenPersonenwertenDerRaeume()
    {
        var vm = Anlage(1000, Raum(10, phiP: 70, gP: 80), Raum(5, phiP: 100, gP: 120));

        var zuluft = Assert.NotNull(vm.HxOccupantSupplyState);
        var raum = Assert.NotNull(vm.HxOccupantRoomState);

        // Bilanz mit den Summen aus dem Raumbuch: 10·70 + 5·100 = 1200 W, 10·80 + 5·120 = 1400 g/h
        var erwartet = RoomStateCalculator.DeriveRoomStateFromMoisture(zuluft, 1000, 1200, 1400, HoeheM);
        Assert.Equal(erwartet.T_C, raum.T_C, 6);
        Assert.Equal(erwartet.X_gPerKg, raum.X_gPerKg, 6);

        var massenstrom_kgh = 1000 * new PlantAir(HoeheM).DensityKgM3;
        Assert.Equal(1400 / massenstrom_kgh, raum.X_gPerKg - zuluft.X_gPerKg, 3);
    }

    [Fact]
    public void Ueberlagerung_NichtZugeordneteRaeumeZaehlenNicht()
    {
        var mit = Anlage(1000, Raum(10, 70, 80), Raum(50, 100, 120, zugeordnet: false));
        var ohne = Anlage(1000, Raum(10, 70, 80));

        Assert.Equal(ohne.HxOccupantRoomState!.Value.T_C, mit.HxOccupantRoomState!.Value.T_C, 9);
        Assert.Equal(ohne.HxOccupantRoomState!.Value.X_gPerKg, mit.HxOccupantRoomState!.Value.X_gPerKg, 9);
    }

    [Fact]
    public void Ueberlagerung_OhnePersonenwerte_ZeigtNichts()
    {
        var vm = Anlage(1000, Raum(10, phiP: 0, gP: 0));

        Assert.Null(vm.HxOccupantRoomState);
    }

    [Fact]
    public void Ueberlagerung_RechnetMitDerZuluftmengeDerAnlage()
    {
        // Doppelte Zuluftmenge → halbe Erwärmung durch dieselben Personen
        var klein = Anlage(1000, Raum(10, 70, 80));
        var gross = Anlage(2000, Raum(10, 70, 80));

        var dtKlein = klein.HxOccupantRoomState!.Value.T_C - klein.HxOccupantSupplyState!.Value.T_C;
        var dtGross = gross.HxOccupantRoomState!.Value.T_C - gross.HxOccupantSupplyState!.Value.T_C;

        Assert.Equal(0.5, dtGross / dtKlein, 3);
    }
}
