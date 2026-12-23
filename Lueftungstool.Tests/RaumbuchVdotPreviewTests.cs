using System.Collections.ObjectModel;
using Lueftungstool.Core.FloorPlan;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.FloorPlan;

namespace Lueftungstool.Tests;

/// <summary>
/// Vorschau des Auslegungs-Volumenstroms im Raumbuch-Review (Punkt 3): V̇ läuft über
/// denselben Pfad wie ein real angelegter Raum und nimmt den höheren Fall –
/// max(Hygiene/Personen, Wärme, Feuchte).
/// </summary>
public class RaumbuchVdotPreviewTests
{
    private static ObservableCollection<NutzungsdatenRowViewModel> Library() => new()
    {
        // Reine Hygiene-Nutzung: keine thermische/feuchte Last.
        new NutzungsdatenRowViewModel
        {
            Nutzung = "Büro",
            VdotProPerson_m3h = "30", VdotProFlaeche_m3hm2 = "4",
            Lh_dB = "35", PhiInt_Wm2 = "0", GInt_ghm2 = "0",
            PhiP_Wp = "0", GP_ghp = "0", DeltaT_SupIda_K = "6"
        },
        // Hohe innere Wärmelast, kaum Hygiene-Bedarf → Wärmeabfuhr muss gewinnen.
        new NutzungsdatenRowViewModel
        {
            Nutzung = "Heizlast",
            VdotProPerson_m3h = "0", VdotProFlaeche_m3hm2 = "1",
            Lh_dB = "40", PhiInt_Wm2 = "80", GInt_ghm2 = "0",
            PhiP_Wp = "0", GP_ghp = "0", DeltaT_SupIda_K = "6"
        },
    };

    [Fact]
    public void EstimateDesignVdot_HygieneGoverns_ForOccupiedOffice()
    {
        var vm = new RoomsViewModel();
        vm.BindNutzungsdaten(Library());

        var (vdot, driver) = vm.EstimateDesignVdot("Büro", areaM2: 20, persons: 4);

        // hyg = max(20·4=80, 4·30=120) = 120; thermisch + feuchte = 0
        Assert.Equal("Hygiene", driver);
        Assert.Equal(120.0, vdot, 0);
    }

    [Fact]
    public void EstimateDesignVdot_HeatGoverns_WhenThermalLoadExceedsHygiene()
    {
        var vm = new RoomsViewModel();
        vm.BindNutzungsdaten(Library());

        var (vdot, driver) = vm.EstimateDesignVdot("Heizlast", areaM2: 20, persons: 0);

        // thermisch = (80·20)/(0.34·6) ≈ 784 >> hyg = 20 → Wärme gewinnt
        Assert.Equal("Wärme", driver);
        Assert.True(vdot > 200, $"erwartet > 200, war {vdot}");
    }

    [Fact]
    public void SetVdotEstimator_RecomputesWhenPersonsChange()
    {
        var vm = new RoomsViewModel();
        vm.BindNutzungsdaten(Library());

        var detected = new DetectedRoom("Büro 1", new List<(double X, double Y)>
        {
            (0, 0), (1000, 0), (1000, 1000), (0, 1000)
        }, 20);
        var mapping = new RoomMappingVm(new DetectedRoomVm(detected), "Büro") { Persons = 1 };
        mapping.SetVdotEstimator(vm.EstimateDesignVdot);

        var before = mapping.EstimatedVdot_m3h; // hyg = max(80, 1·30=30) = 80
        mapping.Persons = 10;                    // hyg = max(80, 10·30=300) = 300
        var after = mapping.EstimatedVdot_m3h;

        Assert.Equal(80.0, before, 0);
        Assert.Equal(300.0, after, 0);
    }
}
