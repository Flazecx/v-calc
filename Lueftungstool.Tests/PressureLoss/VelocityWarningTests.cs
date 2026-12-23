using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Geschwindigkeits-Plausibilität im Druckverlust-Tab: Ein manuell zu klein
/// gewählter Querschnitt (v über der Richtgeschwindigkeit aus den eigenen Vorgaben)
/// wird jetzt als Warnung markiert statt still akzeptiert.
/// </summary>
public class VelocityWarningTests
{
    private static DuctSegmentViewModel Kanal(double vdot, double widthM, double heightM) => new()
    {
        VdotM3h = vdot,
        ItemType = DuctItemType.Kanal,
        WidthM = widthM,
        HeightM = heightM,
        LengthM = 5,
    };

    [Fact]
    public void ZuKleinerQuerschnitt_SetztWarnung()
    {
        var vm = new DuctLossViewModel();
        vm.SupplySegments.Clear();
        // 3000 m³/h durch 200×200 mm → w ≈ 20.8 m/s, Richtwert (Startwert des Programms) 4.5 m/s.
        var seg = Kanal(3000, 0.2, 0.2);
        vm.SupplySegments.Add(seg);

        vm.RecalcAll();

        Assert.True(seg.HasVelocityWarnung);
        Assert.Contains("Richtwert", seg.VelocityWarnung);
        Assert.Contains("Querschnitt", seg.VelocityWarnung);
    }

    [Fact]
    public void AusreichenderQuerschnitt_KeineWarnung()
    {
        var vm = new DuctLossViewModel();
        vm.SupplySegments.Clear();
        // 3000 m³/h durch 800×600 mm → w ≈ 1.7 m/s — unauffällig.
        var seg = Kanal(3000, 0.8, 0.6);
        vm.SupplySegments.Add(seg);

        vm.RecalcAll();

        Assert.False(seg.HasVelocityWarnung);
        Assert.Null(seg.VelocityWarnung);
    }

    [Fact]
    public void GeraeteZeile_BleibtOhneWarnung()
    {
        var vm = new DuctLossViewModel();
        vm.SupplySegments.Clear();
        var seg = new DuctSegmentViewModel
        {
            ItemType = DuctItemType.Geraet,
            VdotM3h = 3000,
            DeviceDpPa = 150,
        };
        vm.SupplySegments.Add(seg);

        vm.RecalcAll();

        Assert.Null(seg.VelocityWarnung);
    }

    [Fact]
    public void WarnungVerschwindet_WennQuerschnittVergroessertWird()
    {
        var vm = new DuctLossViewModel();
        vm.SupplySegments.Clear();
        var seg = Kanal(3000, 0.2, 0.2);
        vm.SupplySegments.Add(seg);
        vm.RecalcAll();
        Assert.True(seg.HasVelocityWarnung);

        seg.WidthM = 0.8;
        seg.HeightM = 0.6;
        vm.RecalcAll();

        Assert.False(seg.HasVelocityWarnung);
    }
}
