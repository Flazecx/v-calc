using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lueftungstool.Tests;

/// <summary>
/// Thermische Behaglichkeit: PMV/PPD mit iterativ berechneter Oberflächentemperatur der
/// Bekleidung. Früher war diese Temperatur eine freie Eingabe; sie passte dann nicht zu
/// Aktivität, Bekleidung und Raumklima, und der PMV lag um mehrere Stufen daneben.
/// </summary>
public class ThermalComfortCalculatorTests
{
    private static ThermalComfortInput Input(
        double ta, double tr, double va, double pv, double m, double w, double a, double r)
        => new() { Ta = ta, Tr = tr, Va = va, Pv = pv, M = m, W = w, A = a, R = r };

    private static ThermalComfortInput Office(double ta = 23, double tr = 23, double va = 0.1,
        double pv = 1400, double m = 126, double r = 0.11)
        => Input(ta, tr, va, pv, m, 0, 1.8, r);

    // ── Oberflächentemperatur der Bekleidung ─────────────────────────────────

    public static IEnumerable<object[]> BalanceCases => new[]
    {
        //            ta    tr    va    M−W [W/m²]  Icl
        new object[] { 26.0, 26.0, 0.15,  70.0, 0.078 },
        new object[] { 20.0, 20.0, 0.10,  70.0, 0.155 },
        new object[] { 18.0, 16.0, 0.30, 116.0, 0.155 },
        new object[] { 30.0, 32.0, 0.50,  93.0, 0.047 },
        new object[] { 12.0, 10.0, 0.20, 169.0, 0.233 },
        new object[] { 36.0, 36.0, 0.20,  58.0, 0.047 },   // Luft wärmer als die Bekleidung
        new object[] { 22.0, 30.0, 0.00,  70.0, 0.100 },   // ruhende Luft, warme Flächen
        new object[] { 24.0, 18.0, 1.00,  70.0, 0.310 },
    };

    [Theory]
    [MemberData(nameof(BalanceCases))]
    public void ClothingSurfaceTemperature_SatisfiesHeatBalance(
        double ta, double tr, double va, double mw, double icl)
    {
        var tcl = ThermalComfortCalculator.ClothingSurfaceTemperature(ta, tr, va, mw, icl);

        // Bilanz: Wärmeleitung durch die Bekleidung = Strahlung + Konvektion an ihrer Oberfläche
        var fcl = ThermalComfortCalculator.ClothingAreaFactor(icl);
        var hc = ThermalComfortCalculator.ConvectiveCoefficient(tcl, ta, va);
        var radiation = 3.96e-8 * fcl * (Math.Pow(tcl + 273.15, 4) - Math.Pow(tr + 273.15, 4));
        var convection = fcl * hc * (tcl - ta);
        var tSkin = 35.7 - 0.028 * mw;

        Assert.Equal(tSkin - tcl, icl * (radiation + convection), 6);
    }

    [Theory]
    [MemberData(nameof(BalanceCases))]
    public void ClothingSurfaceTemperature_LiesBetweenSurroundingsAndSkin(
        double ta, double tr, double va, double mw, double icl)
    {
        var tcl = ThermalComfortCalculator.ClothingSurfaceTemperature(ta, tr, va, mw, icl);
        var tSkin = 35.7 - 0.028 * mw;

        Assert.InRange(tcl, Math.Min(tSkin, Math.Min(ta, tr)), Math.Max(tSkin, Math.Max(ta, tr)));
    }

    [Fact]
    public void ClothingSurfaceTemperature_WithoutClothing_IsSkinTemperature()
    {
        var tcl = ThermalComfortCalculator.ClothingSurfaceTemperature(28, 28, 0.1, 58.15, 0);
        Assert.Equal(35.7 - 0.028 * 58.15, tcl, 9);
    }

    [Fact]
    public void ClothingSurfaceTemperature_MoreClothing_IsCloserToTheRoom()
    {
        // Mehr Bekleidung dämmt stärker: die Oberfläche wird kälter (Raum kühler als die Haut).
        var light = ThermalComfortCalculator.ClothingSurfaceTemperature(20, 20, 0.1, 70, 0.05);
        var medium = ThermalComfortCalculator.ClothingSurfaceTemperature(20, 20, 0.1, 70, 0.155);
        var heavy = ThermalComfortCalculator.ClothingSurfaceTemperature(20, 20, 0.1, 70, 0.31);

        Assert.True(light > medium && medium > heavy, $"{light:F2} / {medium:F2} / {heavy:F2}");
        Assert.True(heavy > 20);
    }

    [Fact]
    public void ConvectiveCoefficient_IsTheLargerOfFreeAndForcedConvection()
    {
        // Ruhende Luft: freie Konvektion 2.38·|Δt|^0.25
        Assert.Equal(2.38 * Math.Pow(8, 0.25), ThermalComfortCalculator.ConvectiveCoefficient(30, 22, 0), 9);
        // gilt auch, wenn die Luft wärmer ist als die Bekleidung
        Assert.Equal(2.38 * Math.Pow(8, 0.25), ThermalComfortCalculator.ConvectiveCoefficient(22, 30, 0), 9);
        // Bewegte Luft: erzwungene Konvektion 12.1·√v
        Assert.Equal(12.1 * Math.Sqrt(0.5), ThermalComfortCalculator.ConvectiveCoefficient(30, 22, 0.5), 9);
    }

    // ── PMV / PPD ────────────────────────────────────────────────────────────

    /// <summary>
    /// Vergleichswerte aus einer unabhängigen Kontrollrechnung (anderes Lösungsverfahren:
    /// sukzessive Substitution statt Bisektion).
    /// </summary>
    [Theory]
    //          ta    tr    va    pv     M      W    A    Icl      tcl      PMV
    [InlineData(26.0, 26.0, 0.15, 1200, 126.0,  0.0, 1.8, 0.078,  30.363,  0.160)]  // Standard Sommer
    [InlineData(20.0, 20.0, 0.10,  600, 126.0,  0.0, 1.8, 0.155,  25.694, -0.455)]  // Standard Winter
    [InlineData(26.0, 26.0, 0.15, 1200, 126.0,  0.0, 1.8, 0.050,  31.227, -0.205)]
    [InlineData(20.0, 20.0, 0.10,  600, 126.0,  0.0, 1.8, 0.100,  27.247, -1.137)]
    [InlineData(26.0, 26.0, 0.15, 1200,  80.0,  0.0, 1.8, 0.050,  31.708, -2.444)]  // unter 1 met
    [InlineData(18.0, 16.0, 0.30,  900, 209.0,  0.0, 1.8, 0.155,  22.518,  0.099)]
    [InlineData(30.0, 32.0, 0.50, 2000, 167.0,  0.0, 1.8, 0.0465, 32.157,  1.623)]
    [InlineData(12.0, 10.0, 0.20,  700, 314.0, 10.0, 1.8, 0.2325, 16.762,  0.823)]
    [InlineData(28.0, 28.0, 0.10, 1500, 104.67, 0.0, 1.8, 0.0,    34.072, -0.561)]  // ohne Bekleidung
    [InlineData(36.0, 36.0, 0.20, 2500, 104.67, 0.0, 1.8, 0.0465, 34.711,  3.928)]  // Luft wärmer als Bekleidung
    public void Calculate_MatchesIndependentReference(
        double ta, double tr, double va, double pv, double m, double w, double a, double icl,
        double expectedTcl, double expectedPmv)
    {
        var res = ThermalComfortCalculator.Calculate(Input(ta, tr, va, pv, m, w, a, icl));

        Assert.True(res.IsValid, res.ErrorMessage);
        Assert.InRange(res.Tclo, expectedTcl - 0.05, expectedTcl + 0.05);
        Assert.InRange(res.PMV, expectedPmv - 0.01, expectedPmv + 0.01);
    }

    [Fact]
    public void Calculate_Ppd_FollowsFromPmv()
    {
        var res = ThermalComfortCalculator.Calculate(Office());

        var expected = 100 - 95 * Math.Exp(-0.03353 * Math.Pow(res.PMV, 4) - 0.2179 * Math.Pow(res.PMV, 2));
        Assert.Equal(expected, res.PPD, 1);
        Assert.True(res.PPD >= 5.0);
    }

    [Fact]
    public void Calculate_Pmv_RisesWithAirAndRadiantTemperature()
    {
        double previous = double.NegativeInfinity;
        for (var t = 16.0; t <= 30.0; t += 1.0)
        {
            var pmv = ThermalComfortCalculator.Calculate(Office(ta: t, tr: t)).PMV;
            Assert.True(pmv > previous, $"PMV muss mit der Raumtemperatur steigen (t={t} °C).");
            previous = pmv;
        }

        // Wärmere Umschliessungsflächen bei gleicher Lufttemperatur wirken ebenfalls wärmer.
        Assert.True(ThermalComfortCalculator.Calculate(Office(ta: 22, tr: 26)).PMV
                  > ThermalComfortCalculator.Calculate(Office(ta: 22, tr: 22)).PMV);
    }

    [Fact]
    public void Calculate_Pmv_RisesWithClothingAndActivity()
    {
        Assert.True(ThermalComfortCalculator.Calculate(Office(ta: 20, tr: 20, r: 0.155)).PMV
                  > ThermalComfortCalculator.Calculate(Office(ta: 20, tr: 20, r: 0.078)).PMV);

        Assert.True(ThermalComfortCalculator.Calculate(Office(ta: 20, tr: 20, m: 167)).PMV
                  > ThermalComfortCalculator.Calculate(Office(ta: 20, tr: 20, m: 126)).PMV);
    }

    [Fact]
    public void Calculate_HigherAirVelocity_FeelsCooler()
    {
        var calm = ThermalComfortCalculator.Calculate(Office(ta: 24, tr: 24, va: 0.10)).PMV;
        var draughty = ThermalComfortCalculator.Calculate(Office(ta: 24, tr: 24, va: 0.50)).PMV;

        Assert.True(draughty < calm, $"{draughty} ≥ {calm}");
    }

    [Fact]
    public void Calculate_ClothingTemperatureIsAResult_NotAnInput()
    {
        // Gleiche Person, anderes Raumklima: die Bekleidungsoberfläche stellt sich neu ein.
        var cool = ThermalComfortCalculator.Calculate(Office(ta: 18, tr: 18));
        var warm = ThermalComfortCalculator.Calculate(Office(ta: 28, tr: 28));

        Assert.True(warm.Tclo > cool.Tclo + 3, $"{cool.Tclo} / {warm.Tclo}");
        Assert.InRange(cool.Tclo, 18, 35.7);
        Assert.InRange(warm.Tclo, 28, 35.7);
    }

    [Fact]
    public void Calculate_BelowOneMet_SweatTermIsNotAHeatGain()
    {
        // Unter 58.15 W/m² darf der Verdunstungsterm nicht negativ werden. Mit negativem
        // Term läge der PMV hier bei etwa −1.9 statt −2.4.
        var res = ThermalComfortCalculator.Calculate(Input(26, 26, 0.15, 1200, 80, 0, 1.8, 0.05));
        Assert.InRange(res.PMV, -2.46, -2.43);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.8)]
    [InlineData(double.NaN)]
    public void Calculate_InvalidBodyArea_ReportsError(double area)
    {
        var res = ThermalComfortCalculator.Calculate(Input(22, 22, 0.1, 1400, 126, 0, area, 0.1));

        Assert.False(res.IsValid);
        Assert.False(string.IsNullOrWhiteSpace(res.ErrorMessage));
    }

    [Fact]
    public void Calculate_NonNumericInput_ReportsError()
    {
        var res = ThermalComfortCalculator.Calculate(Input(double.NaN, 22, 0.1, 1400, 126, 0, 1.8, 0.1));
        Assert.False(res.IsValid);
    }

    // ── ViewModel / Ansicht ──────────────────────────────────────────────────

    [Fact]
    public void ViewModel_Defaults_DescribeAPlausibleStandardCase()
    {
        var vm = new ThermalComfortViewModel();

        Assert.Equal("", vm.ErrorText);

        var pmvSommer = double.Parse(vm.Pmv_Sommer, CultureInfo.InvariantCulture);
        var pmvWinter = double.Parse(vm.Pmv_Winter, CultureInfo.InvariantCulture);

        // Sitzende Tätigkeit, Sommer 26 °C / 0.5 clo, Winter 20 °C / 1.0 clo: beide Fälle
        // liegen im Bereich «neutral». Mit der früheren Vorgabe (80 W ≙ 0.76 met und frei
        // eingegebener Bekleidungstemperatur) waren es +1.27 und −2.84.
        Assert.InRange(pmvSommer, -0.5, 0.5);
        Assert.InRange(pmvWinter, -0.5, 0.5);
        Assert.Equal("neutral", vm.PmvText_Sommer);
        Assert.Equal("neutral", vm.PmvText_Winter);

        Assert.EndsWith("°C", vm.Tclo_Sommer);
        Assert.EndsWith("°C", vm.Tclo_Winter);
    }

    [Fact]
    public void ViewModel_ChangedInput_RecalculatesClothingTemperature()
    {
        var vm = new ThermalComfortViewModel();
        var before = vm.Tclo_Winter;

        vm.TA_Winter = "16";
        vm.TR_Winter = "16";
        vm.Recalculate();

        Assert.NotEqual(before, vm.Tclo_Winter);
        Assert.Equal("etwas kühl", vm.PmvText_Winter);
    }

    [Fact]
    public void View_BindsOnlyToExistingViewModelProperties()
    {
        // Bindungspfade sind gross-/kleinschreibungsabhängig. PMV, PPD und DR waren in der
        // Ansicht als «PMV_…», «PPD_…», «DR_…» gebunden, im ViewModel heissen sie «Pmv_…»,
        // «Ppd_…», «Dr_…» – die Felder blieben deshalb leer.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Lueftungstool.slnx")))
            dir = dir.Parent;
        Assert.NotNull(dir);

        var xaml = File.ReadAllText(Path.Combine(
            dir!.FullName, "Lueftungstool", "Lueftungstool.Wpf", "Views", "ThermalComfortView.xaml"));

        var paths = Regex.Matches(xaml, @"\{Binding\s+(?:Path=)?([A-Za-z_][A-Za-z_0-9]*)")
            .Select(m => m.Groups[1].Value)
            .Distinct()
            .ToList();

        Assert.NotEmpty(paths);

        var missing = paths
            .Where(p => typeof(ThermalComfortViewModel).GetProperty(p) == null)
            .ToList();

        Assert.True(missing.Count == 0, "Bindungen ohne Eigenschaft im ViewModel: " + string.Join(", ", missing));
    }

    // ── Bewertung: nur gegen eigene Grenzwerte des Anwenders ─────────────────

    [Fact]
    public void Calculate_WithoutOwnLimits_JudgesNothing()
    {
        var res = ThermalComfortCalculator.Calculate(Office());

        Assert.True(res.IsValid);
        Assert.All(res.Urteile, u => Assert.Equal(ComfortVerdict.KeinGrenzwert, u.Urteil));
        Assert.Equal(ComfortVerdict.KeinGrenzwert, res.UrteilGesamt);
    }

    [Fact]
    public void Calculate_OwnLimits_AreUpperBounds()
    {
        var res = ThermalComfortCalculator.Calculate(Office());

        // Grenzwerte knapp über und knapp unter dem berechneten Wert
        var knappDrueber = ThermalComfortCalculator.Calculate(Office(),
            new ThermalComfortLimits(PpdMax_Pct: res.PPD + 0.5, PmvAbsMax: Math.Abs(res.PMV) + 0.05));
        var knappDrunter = ThermalComfortCalculator.Calculate(Office(ta: 28, tr: 28),
            new ThermalComfortLimits(PpdMax_Pct: 5.5, PmvAbsMax: 0.05));

        Assert.Equal(ComfortVerdict.Eingehalten, knappDrueber.UrteilPpd);
        Assert.Equal(ComfortVerdict.Eingehalten, knappDrueber.UrteilPmv);
        Assert.Equal(ComfortVerdict.Eingehalten, knappDrueber.UrteilGesamt);

        Assert.Equal(ComfortVerdict.Ueberschritten, knappDrunter.UrteilPpd);
        Assert.Equal(ComfortVerdict.Ueberschritten, knappDrunter.UrteilPmv);
        Assert.Equal(ComfortVerdict.Ueberschritten, knappDrunter.UrteilGesamt);
    }

    [Fact]
    public void Calculate_LimitExactlyReached_CountsAsMet()
    {
        Assert.Equal(ComfortVerdict.Eingehalten, ThermalComfortLimits.Beurteile(10.0, 10.0));
        Assert.Equal(ComfortVerdict.Ueberschritten, ThermalComfortLimits.Beurteile(10.01, 10.0));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(-3.0)]
    public void Calculate_MissingOrNonPositiveLimit_IsNoLimit(double? grenze)
    {
        Assert.Equal(ComfortVerdict.KeinGrenzwert, ThermalComfortLimits.Beurteile(99.0, grenze));
    }

    [Fact]
    public void Calculate_PmvLimit_AppliesToColdAndWarmAlike()
    {
        var g = new ThermalComfortLimits(PmvAbsMax: 0.3);

        var kalt = ThermalComfortCalculator.Calculate(Office(ta: 17, tr: 17), g);
        var warm = ThermalComfortCalculator.Calculate(Office(ta: 29, tr: 29), g);

        Assert.True(kalt.PMV < -0.3);
        Assert.True(warm.PMV > 0.3);
        Assert.Equal(ComfortVerdict.Ueberschritten, kalt.UrteilPmv);
        Assert.Equal(ComfortVerdict.Ueberschritten, warm.UrteilPmv);
    }

    [Fact]
    public void Calculate_OnlySomeLimits_OthersStayUnjudged()
    {
        var res = ThermalComfortCalculator.Calculate(Office(), new ThermalComfortLimits(PpdMax_Pct: 99));

        Assert.Equal(ComfortVerdict.Eingehalten, res.UrteilPpd);
        Assert.Equal(ComfortVerdict.KeinGrenzwert, res.UrteilPmv);
        Assert.Equal(ComfortVerdict.KeinGrenzwert, res.UrteilDR);
        Assert.Equal(ComfortVerdict.Eingehalten, res.UrteilGesamt);   // alle hinterlegten eingehalten
    }

    [Fact]
    public void Calculate_OneExceededLimit_DecidesTheOverallVerdict()
    {
        var res = ThermalComfortCalculator.Calculate(Office(),
            new ThermalComfortLimits(PpdMax_Pct: 99, PdFloorMax_Pct: 0.001));

        Assert.Equal(ComfortVerdict.Eingehalten, res.UrteilPpd);
        Assert.Equal(ComfortVerdict.Ueberschritten, res.UrteilFloor);
        Assert.Equal(ComfortVerdict.Ueberschritten, res.UrteilGesamt);
    }

    [Fact]
    public void Calculate_RadiantLimit_AppliesToCeilingAndWall()
    {
        var res = ThermalComfortCalculator.Calculate(Office(), new ThermalComfortLimits(PdRadiantMax_Pct: 99));

        Assert.Equal(ComfortVerdict.Eingehalten, res.UrteilCeiling);
        Assert.Equal(ComfortVerdict.Eingehalten, res.UrteilWall);
    }

    [Fact]
    public void ViewModel_WithoutOwnLimits_ShowsValuesAndSaysThatNothingIsJudged()
    {
        var vm = new ThermalComfortViewModel(() => ThermalComfortLimits.Keine);

        Assert.Contains("Keine eigenen Grenzwerte", vm.GrenzwerteText);
        Assert.Contains("Eigene Vorgaben", vm.GrenzwerteText);
        Assert.Equal("–", vm.UrteilPmv_Sommer);
        Assert.Equal("–", vm.UrteilPpd_Winter);
        Assert.Equal("–", vm.UrteilGesamt_Sommer);
        Assert.Contains("nicht bewertet", vm.SummaryTextSommer);
        Assert.NotEqual("—", vm.Ppd_Sommer);     // gerechnet wird trotzdem
    }

    [Fact]
    public void ViewModel_OwnLimitsMet_SaysSoAndNamesTheLimits()
    {
        var vm = new ThermalComfortViewModel(() => new ThermalComfortLimits(PpdMax_Pct: 99, PmvAbsMax: 2.9));

        Assert.Contains("PPD ≤ 99 %", vm.GrenzwerteText);
        Assert.Contains("|PMV| ≤ 2.9", vm.GrenzwerteText);
        Assert.Equal("✓ eingehalten", vm.UrteilPpd_Sommer);
        Assert.Equal("✓ eingehalten", vm.UrteilPmv_Winter);
        Assert.Equal("–", vm.UrteilDR_Sommer);
        Assert.StartsWith("✓ Eigene Grenzwerte eingehalten", vm.SummaryTextSommer);
        Assert.Contains("5 Kenngrösse(n) ohne Grenzwert", vm.SummaryTextSommer);
    }

    [Fact]
    public void ViewModel_OwnLimitExceeded_NamesTheQuantity()
    {
        var vm = new ThermalComfortViewModel(() => new ThermalComfortLimits(PpdMax_Pct: 0.5));

        Assert.Equal("✗ überschritten", vm.UrteilPpd_Sommer);
        Assert.Equal("✗ überschritten", vm.UrteilGesamt_Winter);
        Assert.StartsWith("✗ Eigene Grenzwerte überschritten: PPD", vm.SummaryTextWinter);
    }

    [Fact]
    public void ViewModel_LimitsChangedLater_AreReadAgainWithEveryCalculation()
    {
        var grenzen = ThermalComfortLimits.Keine;
        var vm = new ThermalComfortViewModel(() => grenzen);
        Assert.Equal("–", vm.UrteilPpd_Sommer);

        grenzen = new ThermalComfortLimits(PpdMax_Pct: 99);
        vm.Recalculate();

        Assert.Equal("✓ eingehalten", vm.UrteilPpd_Sommer);
    }

    // ── Zugluftrate ─────────────────────────────────────────────────────────

    [Theory]
    [InlineData(34, 20, 0.10, 40)]
    [InlineData(34, 20, 0.20, 40)]
    [InlineData(34, 18, 1.00, 60)]     // Näherung ergäbe mehrere hundert Prozent
    [InlineData(34, 10, 3.00, 80)]
    [InlineData(34, 36, 0.30, 40)]     // Luft wärmer als die Haut: keine Zugluft
    public void DraughtRate_IsAShareOfPeople_BetweenZeroAndHundred(double haut, double luft, double v, double tu)
    {
        var dr = ThermalComfortCalculator.CalcDR(
            new ThermalComfortInput { ThetaP = haut, ThetaAL = luft, VaL = v, Tu = tu });

        Assert.InRange(dr, 0.0, 100.0);
    }

    [Fact]
    public void DraughtRate_InTheUsualRange_IsNotChangedByTheUpperBound()
    {
        // (34 − 20) · (0.2 − 0.05)^0.62 · (0.37 · 0.2 · 40 + 3.14)
        var erwartet = 14.0 * Math.Pow(0.15, 0.62) * (0.37 * 0.2 * 40 + 3.14);

        var dr = ThermalComfortCalculator.CalcDR(
            new ThermalComfortInput { ThetaP = 34, ThetaAL = 20, VaL = 0.2, Tu = 40 });

        Assert.Equal(Math.Round(erwartet, 1), dr, 9);
        Assert.InRange(dr, 20.0, 40.0);
    }

    [Fact]
    public void DraughtRate_VeryHighVelocity_IsCappedAtHundred()
    {
        var dr = ThermalComfortCalculator.CalcDR(
            new ThermalComfortInput { ThetaP = 34, ThetaAL = 18, VaL = 1.0, Tu = 60 });

        Assert.Equal(100.0, dr, 9);
    }
}
