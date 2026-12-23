using Lueftungstool.Wpf.ViewModels;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>
/// Issue #427: Die pro Raum ermittelte sensible/latente Personen-Wärme (ΦP/gP × Personenzahl)
/// wird konsistent im Raumbuch (Grid + Detail) angezeigt. Verifiziert die abgeleiteten Totale.
/// </summary>
public class RoomPersonLoadTotalsTests
{
    [Fact]
    public void PhiPersTot_W_EqualsPhiP_TimesPersons()
    {
        var room = new RoomRowViewModel { PhiP_Wp = 120, Persons = 4 };
        Assert.Equal(480.0, room.PhiPersTot_W);
    }

    [Fact]
    public void GPersTot_gh_EqualsGP_TimesPersons()
    {
        var room = new RoomRowViewModel { GP_ghp = 80, Persons = 4 };
        Assert.Equal(320.0, room.GPersTot_gh);
    }

    [Fact]
    public void PersonTotals_AreZero_WithoutPersons()
    {
        var room = new RoomRowViewModel { PhiP_Wp = 150, GP_ghp = 90, Persons = 0 };
        Assert.Equal(0.0, room.PhiPersTot_W);
        Assert.Equal(0.0, room.GPersTot_gh);
    }

    [Fact]
    public void PersonTotals_Recalculate_WhenPersonsChange()
    {
        var room = new RoomRowViewModel { PhiP_Wp = 100, GP_ghp = 50, Persons = 1 };
        Assert.Equal(100.0, room.PhiPersTot_W);
        Assert.Equal(50.0, room.GPersTot_gh);

        room.Persons = 3;

        Assert.Equal(300.0, room.PhiPersTot_W);
        Assert.Equal(150.0, room.GPersTot_gh);
    }

    [Fact]
    public void PersonTotals_Recalculate_WhenPhiPChanges()
    {
        var room = new RoomRowViewModel { PhiP_Wp = 100, Persons = 2 };
        Assert.Equal(200.0, room.PhiPersTot_W);

        room.PhiP_Wp = 175;

        Assert.Equal(350.0, room.PhiPersTot_W);
    }

    [Fact]
    public void GPersTotTooltip_ShowsGramsPerHour_AndWattEquivalent()
    {
        var room = new RoomRowViewModel { GP_ghp = 72, Persons = 2 }; // 144 g/h ≈ 100 W
        Assert.Equal("144 g/h ≈ 100 W", room.GPersTot_Tooltip);
    }
}
