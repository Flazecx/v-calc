using System.Linq;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests.PressureLoss;

/// <summary>
/// Kinematische Viskosität im Druckverlust-Tab: Mit «Auto» folgt sie Temperatur und Höhe der
/// Anlage. Die Einstellung übersteht Speichern und Öffnen, ein eigener Wert bleibt erhalten,
/// und ohne brauchbaren Wert gilt die Automatik.
/// </summary>
public class ViskositaetAutomatikTests
{
    private static double Auto(double hoeheM, double tempC)
        => DuctPressureLoss.KinematicViscosityMm2s(hoeheM, tempC);

    private static SchemaViewModel Geladen(SchemaViewModel quelle, double hoeheM)
    {
        var neu = new SchemaViewModel();
        neu.ApplySchemaDto(quelle.ToSchemaDto());
        neu.Anlagenhoehe_m = hoeheM;      // die Höhe kommt nach dem Öffnen aus der Anlageninfo
        neu.DuctLoss.RecalcAll();
        return neu;
    }

    [Fact]
    public void Automatic_FollowsTemperatureAndAltitude()
    {
        var hoehe = 0.0;
        var duct = new DuctLossViewModel { GetAltitudeM = () => hoehe };
        duct.RecalcAll();
        Assert.True(duct.AutoViscosity);
        Assert.Equal(Auto(0, 20), duct.KinematicViscosityMm2s, 3);

        duct.AirTempC = 40;
        Assert.Equal(Auto(0, 40), duct.KinematicViscosityMm2s, 3);

        hoehe = 1500;
        duct.RecalcAll();
        Assert.Equal(Auto(1500, 40), duct.KinematicViscosityMm2s, 3);
        Assert.True(duct.AutoViscosity);
    }

    [Fact]
    public void AValueEnteredByHand_SwitchesTheAutomaticOff_AndStays()
    {
        var duct = new DuctLossViewModel();
        duct.RecalcAll();

        duct.KinematicViscosityMm2s = 17.5;

        Assert.False(duct.AutoViscosity);
        duct.AirTempC = 40;
        Assert.Equal(17.5, duct.KinematicViscosityMm2s, 6);
    }

    [Fact]
    public void SaveAndLoad_KeepTheAutomaticOn()
    {
        var vm = new SchemaViewModel { Anlagenhoehe_m = 800 };
        vm.DuctLoss.RecalcAll();
        Assert.True(vm.DuctLoss.AutoViscosity);

        var neu = Geladen(vm, 800);

        Assert.True(neu.DuctLoss.AutoViscosity);
        Assert.Equal(Auto(800, 20), neu.DuctLoss.KinematicViscosityMm2s, 3);

        // Sie folgt danach weiter der Anlage
        neu.Anlagenhoehe_m = 1800;
        neu.DuctLoss.RecalcAll();
        Assert.Equal(Auto(1800, 20), neu.DuctLoss.KinematicViscosityMm2s, 3);
    }

    [Fact]
    public void SaveAndLoad_KeepAnOwnValue()
    {
        var vm = new SchemaViewModel { Anlagenhoehe_m = 800 };
        vm.DuctLoss.KinematicViscosityMm2s = 17.5;

        var neu = Geladen(vm, 800);

        Assert.False(neu.DuctLoss.AutoViscosity);
        Assert.Equal(17.5, neu.DuctLoss.KinematicViscosityMm2s, 6);

        neu.Anlagenhoehe_m = 1800;
        neu.DuctLoss.RecalcAll();
        Assert.Equal(17.5, neu.DuctLoss.KinematicViscosityMm2s, 6);
    }

    [Fact]
    public void TheSettingIsWrittenToTheProjectFile()
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ToSchemaDto().DuctLoss!.AutoViscosity);

        vm.DuctLoss.KinematicViscosityMm2s = 17.5;
        Assert.False(vm.ToSchemaDto().DuctLoss!.AutoViscosity);
    }

    // ── Ältere Projektdateien kennen die Einstellung nicht ───────────────────

    private static DuctLossViewModel AusAlterDatei(double gespeichertNu, double hoeheM)
    {
        var hoehe = 0.0;                                   // beim Laden ist die Höhe noch nicht bekannt
        var duct = new DuctLossViewModel { GetAltitudeM = () => hoehe };
        duct.LadeViskositaet(gespeichertNu, auto: null);
        duct.RecalcAll();

        hoehe = hoeheM;                                    // danach gibt die Anlage sie hinein
        duct.RecalcAll();
        return duct;
    }

    [Fact]
    public void OldFile_WithTheCalculatedValue_GetsTheAutomaticBack()
    {
        var gespeichert = System.Math.Round(Auto(800, 20), 3);

        var duct = AusAlterDatei(gespeichert, 800);

        Assert.True(duct.AutoViscosity);
        duct.AirTempC = 35;
        Assert.Equal(Auto(800, 35), duct.KinematicViscosityMm2s, 3);
    }

    [Fact]
    public void OldFile_WithAnOwnValue_KeepsIt()
    {
        var duct = AusAlterDatei(17.5, 800);

        Assert.False(duct.AutoViscosity);
        Assert.Equal(17.5, duct.KinematicViscosityMm2s, 6);
    }

    [Fact]
    public void OldFile_AnOwnValueEnteredAfterwards_IsNotTakenForTheAutomatic()
    {
        var hoehe = 0.0;
        var duct = new DuctLossViewModel { GetAltitudeM = () => hoehe };
        duct.LadeViskositaet(17.5, auto: null);
        duct.RecalcAll();

        // Der Anwender tippt zufällig genau den Wert, der bei 800 m gerechnet würde
        duct.KinematicViscosityMm2s = System.Math.Round(Auto(800, 20), 3);
        hoehe = 800;
        duct.RecalcAll();

        Assert.False(duct.AutoViscosity);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-3.0)]
    [InlineData(double.NaN)]
    public void WithoutAUsableValue_TheAutomaticApplies(double unbrauchbar)
    {
        var duct = new DuctLossViewModel();
        var zeile = duct.SupplySegments[0];
        zeile.VdotM3h = 2000; zeile.WidthM = 0.4; zeile.HeightM = 0.3; zeile.LengthM = 20;

        duct.LadeViskositaet(unbrauchbar, auto: false);
        duct.RecalcAll();

        Assert.True(duct.AutoViscosity);
        Assert.Equal(Auto(0, 20), duct.KinematicViscosityMm2s, 3);
        Assert.True(zeile.DpRPa > 0);      // die Strecke hat Reibung
    }
}
