using Lueftungstool.Core.FloorPlan;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.FloorPlan;

namespace Lueftungstool.Tests;

public class AiRaumbuchMappingTests
{
    private static RoomMappingVm MakeMapping(string name, double area, string? nutzung)
    {
        var detected = new DetectedRoom(name, new List<(double X, double Y)>
        {
            (0, 0), (1000, 0), (1000, 1000), (0, 1000)
        }, area);
        return new RoomMappingVm(new DetectedRoomVm(detected), nutzung);
    }

    [Fact]
    public void BatchCreate_UsesExplicitPersons_FromAi()
    {
        var vm = new RoomsViewModel();
        var mapping = MakeMapping("Sitzungszimmer", 30, "Sitzungszimmer");
        mapping.Persons = 12; // KI-Wert

        var created = vm.BatchCreateFromFloorPlan(new[] { mapping });

        Assert.Single(created);
        Assert.Equal(12, created[0].Persons);
    }

    [Fact]
    public void BatchCreate_ExplicitZeroPersons_StaysEmpty()
    {
        var vm = new RoomsViewModel();
        var mapping = MakeMapping("Lager", 40, "Archiv/Lager");
        mapping.Persons = 0; // KI: nicht bestimmbar → bewusst leer

        var created = vm.BatchCreateFromFloorPlan(new[] { mapping });

        Assert.Equal(0, created[0].Persons);
    }

    [Fact]
    public void BatchCreate_NullPersons_FallsBackToEstimate()
    {
        var vm = new RoomsViewModel();
        var mapping = MakeMapping("Büro 1", 24, "Büro"); // Persons bleibt null

        var created = vm.BatchCreateFromFloorPlan(new[] { mapping });

        var expected = NutzungGuesser.EstimatePersons("Büro", 24);
        Assert.Equal(expected, created[0].Persons);
        Assert.True(created[0].Persons > 0);
    }

    [Fact]
    public void BatchCreate_AppliesGeschossAndVolumeFromHeight()
    {
        var vm = new RoomsViewModel();
        var mapping = MakeMapping("Büro 1", 20, "Büro");

        var created = vm.BatchCreateFromFloorPlan(new[] { mapping }, geschoss: "1.OG", storeyHeightM: 2.5);

        Assert.Equal("1.OG", created[0].Geschoss);
        Assert.Equal(50.0, created[0].RoomVolume_m3, 1); // 20 m² × 2.5 m
    }

    [Fact]
    public void DefaultNutzungsKatalog_HasStandardCategoriesWithValues()
    {
        var set = DefaultNutzungsKatalog.Build();

        Assert.Equal("Standard", set.Name);
        Assert.True(set.Rows.Count >= 16);
        Assert.All(set.Rows, r => Assert.False(string.IsNullOrWhiteSpace(r.Nutzung)));
        Assert.Contains(set.Rows, r => r.Nutzung == "Büro");
        Assert.Contains(set.Rows, r => r.Nutzung == "Sitzungszimmer");

        // Büro hat sinnvolle Auslegungswerte hinterlegt.
        var buero = set.Rows.First(r => r.Nutzung == "Büro");
        Assert.False(string.IsNullOrWhiteSpace(buero.VdotProPerson_m3h));
        Assert.False(string.IsNullOrWhiteSpace(buero.VdotProFlaeche_m3hm2));

        Assert.Equal(set.Rows.Count, DefaultNutzungsKatalog.CategoryNames.Count);
    }
}
