using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Wpf.ViewModels;

// Bewusst KEIN Namespace-Segment "PressureLoss" (Schatten-Gefahr für Core-Typen).
namespace Lueftungstool.Tests;

/// <summary>
/// Die Rechnung einer Strecke steht genau einmal im Rechenkern
/// (<see cref="DuctPressureLoss.CalcSegment(double,double,double,double,double,double,double,double)"/>).
/// Druckverlust-Tabelle, Leitungsnetz und Schnell-Dimensionierung zeigen nur an, was sie liefert.
/// </summary>
public class StreckenrechnungTests
{
    private const double Rho = 1.2;        // kg/m³
    private const double Nu = 15e-6;       // m²/s

    // ── Die Rechnung selbst (von Hand nachgerechnet) ─────────────────────────

    [Fact]
    public void RoundDuct_HandCalculation()
    {
        // 1000 m³/h durch Ø 315 mm, 10 m lang, Σζ = 1.5, ε = 0.15 mm
        // A = π·0.315²/4 = 0.07793 m²;  w = 0.2778/0.07793 = 3.564 m/s
        // p_d = 0.6·3.564² = 7.62 Pa;   Re = 3.564·0.315/15e-6 ≈ 74 850
        double d = 0.315;
        double area = Math.PI * d * d / 4.0;

        var s = DuctPressureLoss.CalcSegment(1000, area, d, 10, 1.5, 0.15, Rho, Nu);

        Assert.InRange(s.VelocityMps, 3.55, 3.58);
        Assert.InRange(s.PdynPa, 7.55, 7.70);
        Assert.InRange(s.Re, 74000, 75500);
        Assert.InRange(s.Lambda, 0.019, 0.023);           // turbulent, leicht rau
        Assert.Equal(s.Lambda / d * s.PdynPa, s.R_PaPerM, 12);
        Assert.Equal(10 * s.R_PaPerM, s.DpReibungPa, 12);
        Assert.Equal(1.5 * s.PdynPa, s.DpEinzelPa, 12);
        Assert.Equal(s.DpReibungPa + s.DpEinzelPa, s.DpTotalPa, 12);
        Assert.InRange(s.DpTotalPa, 15.5, 17.5);          // rund 5 Pa Reibung + 11.4 Pa Einzelwiderstände
    }

    [Fact]
    public void RectangularDuct_UsesTheHydraulicDiameter()
    {
        // 400 × 300 mm: A = 0.12 m², d_h = 4·0.12/1.4 = 0.3429 m
        var s = DuctPressureLoss.CalcSegment(DuctItemType.Kanal, 0.4, 0.3, 0, 2000, 5, 0, 0.15, Rho, Nu);

        Assert.Equal(0.12, s.AreaM2, 12);
        Assert.Equal(4 * 0.12 / 1.4, s.DhM, 12);
        Assert.Equal(2000 / 3600.0 / 0.12, s.VelocityMps, 12);

        // dieselbe Strecke über Fläche und d_h
        var direkt = DuctPressureLoss.CalcSegment(2000, 0.12, 4 * 0.12 / 1.4, 5, 0, 0.15, Rho, Nu);
        Assert.Equal(direkt, s);
    }

    [Fact]
    public void RoundDuct_FromDimensions_EqualsAreaAndDiameter()
    {
        double d = 0.25;
        var ausMassen = DuctPressureLoss.CalcSegment(DuctItemType.Rohr, 0, 0, d, 800, 12, 0.6, 0.15, Rho, Nu);
        var direkt = DuctPressureLoss.CalcSegment(800, Math.PI * Math.Pow(d / 2.0, 2), d, 12, 0.6, 0.15, Rho, Nu);

        Assert.Equal(direkt, ausMassen);
    }

    [Fact]
    public void DoubleTheLength_DoublesTheFriction_NotTheFittings()
    {
        var kurz = DuctPressureLoss.CalcSegment(1000, 0.08, 0.3, 10, 2, 0.15, Rho, Nu);
        var lang = DuctPressureLoss.CalcSegment(1000, 0.08, 0.3, 20, 2, 0.15, Rho, Nu);

        Assert.Equal(2 * kurz.DpReibungPa, lang.DpReibungPa, 10);
        Assert.Equal(kurz.DpEinzelPa, lang.DpEinzelPa, 12);
    }

    [Fact]
    public void DoubleTheAirflow_QuadruplesTheFittingLoss()
    {
        var einfach = DuctPressureLoss.CalcSegment(1000, 0.08, 0.3, 0, 2, 0.15, Rho, Nu);
        var doppelt = DuctPressureLoss.CalcSegment(2000, 0.08, 0.3, 0, 2, 0.15, Rho, Nu);

        Assert.Equal(4 * einfach.DpEinzelPa, doppelt.DpEinzelPa, 9);
    }

    [Fact]
    public void NegativeLengthOrZeta_CountAsZero()
    {
        var s = DuctPressureLoss.CalcSegment(1000, 0.08, 0.3, -5, -2, 0.15, Rho, Nu);

        Assert.Equal(0.0, s.DpReibungPa);
        Assert.Equal(0.0, s.DpEinzelPa);
        Assert.True(s.R_PaPerM > 0);          // das Druckgefälle selbst bleibt
    }

    [Theory]
    [InlineData(0.0, 0.3)]      // kein Querschnitt
    [InlineData(0.08, 0.0)]     // kein hydraulischer Durchmesser
    public void MissingGeometry_GivesNoLoss_AndNoInvalidNumber(double area, double dh)
    {
        var s = DuctPressureLoss.CalcSegment(1000, area, dh, 10, 2, 0.15, Rho, Nu);

        Assert.Equal(0.0, s.R_PaPerM);
        Assert.Equal(0.0, s.DpReibungPa);
        Assert.False(double.IsNaN(s.DpTotalPa) || double.IsInfinity(s.DpTotalPa));
    }

    [Fact]
    public void NoAirflow_GivesNothing()
    {
        var s = DuctPressureLoss.CalcSegment(0, 0.08, 0.3, 10, 2, 0.15, Rho, Nu);

        Assert.Equal(0.0, s.VelocityMps);
        Assert.Equal(0.0, s.DpTotalPa);
    }

    // ── Alle drei Stellen zeigen dieselbe Rechnung ───────────────────────────

    [Theory]
    [InlineData(DuctItemType.Kanal, 0.5, 0.3, 0.0, 2400, 12.0, 1.8)]
    [InlineData(DuctItemType.Rohr, 0.0, 0.0, 0.25, 900, 7.5, 0.6)]
    public void PressureLossTable_ShowsExactlyTheCoreResult(
        DuctItemType typ, double b, double h, double d, double vdot, double laenge, double zeta)
    {
        var vm = new DuctLossViewModel();
        vm.SupplySegments.Clear();
        var zeile = new DuctSegmentViewModel
        {
            ItemType = typ, WidthM = b, HeightM = h, DiameterM = d,
            VdotM3h = vdot, LengthM = laenge, ZetaSum = zeta, RoughnessMm = 0.15,
        };
        vm.SupplySegments.Add(zeile);
        vm.RecalcAll();

        var s = DuctPressureLoss.CalcSegment(typ, b, h, d, vdot, laenge, zeta, 0.15,
            vm.AirDensityKgM3, vm.KinematicViscosityMm2s * 1e-6);

        Assert.Equal(s.AreaM2, zeile.AreaM2);
        Assert.Equal(s.DhM, zeile.DhM);
        Assert.Equal(s.VelocityMps, zeile.VelocityMps);
        Assert.Equal(s.PdynPa, zeile.PdynPa);
        Assert.Equal(s.Re, zeile.Re);
        Assert.Equal(s.Lambda, zeile.Lambda);
        Assert.Equal(s.R_PaPerM, zeile.DpPerMPaPerM);
        Assert.Equal(s.DpReibungPa, zeile.DpRPa);
        Assert.Equal(s.DpEinzelPa, zeile.DpEPa);
        Assert.Equal(s.DpTotalPa, zeile.DpTotalPa);
    }

    [Fact]
    public void QuickSizer_Check_ShowsExactlyTheCoreResult()
    {
        var vm = new QuickDuctSizerViewModel
        {
            Mode = DuctCalcMode.Pruefen,
            Shape = DuctShape.Circular,
            VdotM3h = 1200,
            DiameterMm = 315,
            RoughnessMm = 0.15,
            AirTempC = 20,
            AltitudeM = 400,
        };
        vm.Calculate();

        double d = 0.315;
        var rho = DuctPressureLoss.AirDensityKgPerM3(400, 20);
        var nu = DuctPressureLoss.KinematicViscosityMm2s(400, 20) * 1e-6;
        var s = DuctPressureLoss.CalcSegment(DuctItemType.Rohr, 0, 0, d, 1200, 0, 0, 0.15, rho, nu);

        Assert.Equal(s.VelocityMps, vm.ResultVelocityMps);
        Assert.Equal(s.Re, vm.ResultReynolds);
        Assert.Equal(s.R_PaPerM, vm.ResultDpPerM);
    }

    [Fact]
    public void QuickSizer_Sizing_UsesTheProposedCrossSection()
    {
        var vm = new QuickDuctSizerViewModel
        {
            Mode = DuctCalcMode.Dimensionieren,
            Shape = DuctShape.Circular,
            VdotM3h = 1200,
            TargetVelocityMps = 4.0,
        };
        vm.Calculate();

        var vorschlag = DuctSizing.Suggest(1200, 4.0, DuctItemType.Rohr)!;
        var rho = DuctPressureLoss.AirDensityKgPerM3(vm.AltitudeM, vm.AirTempC);
        var nu = DuctPressureLoss.KinematicViscosityMm2s(vm.AltitudeM, vm.AirTempC) * 1e-6;
        var s = DuctPressureLoss.CalcSegment(1200, vorschlag.ActualAreaM2, vorschlag.DiameterM, 0, 0, vm.RoughnessMm, rho, nu);

        Assert.Equal(vorschlag.ActualVelocityMps, vm.ResultVelocityMps);
        Assert.Equal(s.R_PaPerM, vm.ResultDpPerM);
        Assert.True(vm.ResultVelocityMps <= 4.0 + 1e-9);
    }
}
