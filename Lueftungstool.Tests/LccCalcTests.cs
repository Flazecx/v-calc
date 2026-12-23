using Lueftungstool.Core.Energy;

namespace Lueftungstool.Tests;

/// <summary>Tests für die Wirtschaftlichkeits-/Lebenszykluskosten-Berechnung.</summary>
public class LccCalcTests
{
    [Fact]
    public void Compute_BasicCostsAndSavings()
    {
        // 5000 kWh/a Ventilator × 0.25 = 1250 CHF/a; 8000 kWh/a WRG × 0.12 = 960 CHF/a.
        var r = LccCalc.Compute(
            fanEnergyKWhPerA: 5000,
            heatingEnergySavedKWhPerA: 8000,
            strompreisChfPerKwh: 0.25,
            waermepreisChfPerKwh: 0.12,
            wrgMehrinvestitionChf: 0,
            betrachtungszeitraumJahre: 15);

        Assert.Equal(1250, r.VentilatorStromkostenChfPerA, 3);
        Assert.Equal(960, r.WrgEinsparungChfPerA, 3);
        Assert.Equal(960, r.NettonutzenChfPerA, 3);
        Assert.Null(r.AmortisationJahre); // keine Mehrinvestition
        // LCC = (1250 - 960) * 15 + 0 = 4350
        Assert.Equal(4350, r.LccSummeChf, 3);
    }

    [Fact]
    public void Compute_Amortisation_FromInvestmentAndSavings()
    {
        // Mehrinvest 4800 / Einsparung 960/a = 5 a
        var r = LccCalc.Compute(0, 8000, 0.25, 0.12, wrgMehrinvestitionChf: 4800, betrachtungszeitraumJahre: 10);

        Assert.NotNull(r.AmortisationJahre);
        Assert.Equal(5.0, r.AmortisationJahre!.Value, 3);
        // LCC = (0 - 960) * 10 + 4800 = -4800
        Assert.Equal(-4800, r.LccSummeChf, 3);
    }

    [Fact]
    public void Compute_NoSavings_NoAmortisation()
    {
        var r = LccCalc.Compute(5000, 0, 0.25, 0.12, wrgMehrinvestitionChf: 4800, betrachtungszeitraumJahre: 15);
        Assert.Null(r.AmortisationJahre);
    }

    [Fact]
    public void Compute_NegativeInputs_ClampedToZero()
    {
        var r = LccCalc.Compute(-100, -100, -1, -1, -1, -5);
        Assert.Equal(0, r.VentilatorStromkostenChfPerA, 3);
        Assert.Equal(0, r.WrgEinsparungChfPerA, 3);
        Assert.Equal(0, r.LccSummeChf, 3);
    }

    [Fact]
    public void Sum_AggregatesAdditiveFigures()
    {
        var a = LccCalc.Compute(5000, 8000, 0.25, 0.12, 0, 15); // Strom 1250, Einsp 960, LCC 4350
        var b = LccCalc.Compute(3000, 4000, 0.25, 0.12, 0, 15); // Strom 750,  Einsp 480, LCC 4050

        var sum = LccCalc.Sum(new[] { a, b });

        Assert.Equal(2000, sum.VentilatorStromkostenChfPerA, 3);
        Assert.Equal(1440, sum.WrgEinsparungChfPerA, 3);
        Assert.Equal(8400, sum.LccSummeChf, 3);
    }
}
