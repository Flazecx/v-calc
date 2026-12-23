using Lueftungstool.Core.Energy;

namespace Lueftungstool.Tests;

public class EnergyCalcTests
{
    // ── HeatingEnergySaved ────────────────────────────────────────────────────

    [Fact]
    public void HeatingEnergySaved_TypicalSystem_ReturnsPositive()
    {
        // 1000 m3/h, 75% WRG, Zürich 3400 HDD
        var result = EnergyCalc.HeatingEnergySaved_kWhPerA(1000, 75, 3400);
        Assert.True(result > 0);
        // Rough check: should be in a reasonable range (thousands of kWh)
        Assert.True(result > 1000, $"Expected > 1000, got {result:0}");
        Assert.True(result < 100000, $"Expected < 100000, got {result:0}");
    }

    [Fact]
    public void HeatingEnergySaved_ZeroEfficiency_ReturnsZero()
    {
        Assert.Equal(0, EnergyCalc.HeatingEnergySaved_kWhPerA(1000, 0, 3400));
    }

    [Fact]
    public void HeatingEnergySaved_ZeroFlow_ReturnsZero()
    {
        Assert.Equal(0, EnergyCalc.HeatingEnergySaved_kWhPerA(0, 75, 3400));
    }

    [Fact]
    public void HeatingEnergySaved_HigherEfficiency_SavesMore()
    {
        var low = EnergyCalc.HeatingEnergySaved_kWhPerA(1000, 50, 3400);
        var high = EnergyCalc.HeatingEnergySaved_kWhPerA(1000, 80, 3400);
        Assert.True(high > low);
    }

    [Fact]
    public void HeatingEnergySaved_ContinuousOperation_MatchesDegreeDayFormula()
    {
        // 5000 m³/h, εT 75 %, 3400 Kd, ρ 1.2, cp 1.006, Dauerbetrieb:
        // (5000/3600) · 1.2 · 1.006 · 3400 · 24 · 0.75 = 102 612 kWh/a
        var result = EnergyCalc.HeatingEnergySaved_kWhPerA(5000, 75, 3400);
        Assert.Equal(102612, result, 0);

        // Ohne Angabe gilt Dauerbetrieb.
        Assert.Equal(result, EnergyCalc.HeatingEnergySaved_kWhPerA(5000, 75, 3400, operatingHoursPerA: 8760), 6);
    }

    [Theory]
    [InlineData(2000)]
    [InlineData(4000)]
    [InlineData(6000)]
    public void HeatingEnergySaved_ScalesWithOperatingHours(double hours)
    {
        // Früher war die Einsparung unabhängig von den Betriebsstunden – eine Anlage mit
        // 2000 h/a wies dieselbe Einsparung aus wie eine im Dauerbetrieb.
        var continuous = EnergyCalc.HeatingEnergySaved_kWhPerA(5000, 75, 3400);
        var partial = EnergyCalc.HeatingEnergySaved_kWhPerA(5000, 75, 3400, operatingHoursPerA: hours);

        Assert.Equal(continuous * hours / 8760.0, partial, 6);
    }

    [Fact]
    public void HeatingEnergySaved_OperatingHoursOutOfRange_AreLimited()
    {
        var continuous = EnergyCalc.HeatingEnergySaved_kWhPerA(5000, 75, 3400);

        Assert.Equal(continuous, EnergyCalc.HeatingEnergySaved_kWhPerA(5000, 75, 3400, operatingHoursPerA: 9999), 6);
        Assert.Equal(0, EnergyCalc.HeatingEnergySaved_kWhPerA(5000, 75, 3400, operatingHoursPerA: 0));
    }

    // ── FanEnergy ─────────────────────────────────────────────────────────────

    [Fact]
    public void FanEnergy_TypicalSystem_ReturnsPositive()
    {
        // 1000 m3/h, 500 Pa total, 65% fan, 90% motor, 6000 h/a
        var result = EnergyCalc.FanEnergy_kWhPerA(1000, 500, 65, 90, 6000);
        Assert.True(result > 0);
    }

    [Fact]
    public void FanEnergy_HigherPressure_ConsumesMore()
    {
        var low = EnergyCalc.FanEnergy_kWhPerA(1000, 300, 65, 90, 6000);
        var high = EnergyCalc.FanEnergy_kWhPerA(1000, 800, 65, 90, 6000);
        Assert.True(high > low);
    }

    [Fact]
    public void FanEnergy_ZeroFlow_ReturnsZero()
    {
        Assert.Equal(0, EnergyCalc.FanEnergy_kWhPerA(0, 500, 65, 90, 6000));
    }

    // ── SFP ──────────────────────────────────────────────────────────────────

    [Fact]
    public void Sfp_TypicalValues_ReturnsReasonableRange()
    {
        // P_el = 500 W, V_dot = 1000 m3/h → SFP = 500 / (1000/3600) = 1800 W/(m3/s)
        var sfp = EnergyCalc.Sfp_WPerM3s(500, 1000);
        Assert.Equal(1800, sfp, 0);
    }

    // ── WRG-Richtwert ────────────────────────────────────────────────────────

    // Der Richtwert ist eine eigene Vorgabe des Anwenders; die Zahlen hier sind frei gewählt.

    [Fact]
    public void MeetsWrgTarget_AtOrAboveTheUsersGuideValue_ReturnsTrue()
    {
        Assert.True(EnergyCalc.MeetsWrgTarget(75, 60));
        Assert.True(EnergyCalc.MeetsWrgTarget(60, 60));
    }

    [Fact]
    public void MeetsWrgTarget_BelowTheUsersGuideValue_ReturnsFalse()
    {
        Assert.False(EnergyCalc.MeetsWrgTarget(59.9, 60));
        Assert.False(EnergyCalc.MeetsWrgTarget(50, 60));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(-5.0)]
    public void MeetsWrgTarget_WithoutGuideValue_IsNeverMet(double? target)
    {
        // Ohne eigenen Richtwert bewertet das Programm nichts – auch eine hohe Rückwärmzahl nicht.
        Assert.False(EnergyCalc.MeetsWrgTarget(95, target));
        Assert.Contains("Kein eigener Richtwert", EnergyCalc.GetWrgTargetRemark(95, target));
    }

    [Fact]
    public void IsRunAroundCoil_RecognisesTheSystemType()
    {
        Assert.True(EnergyCalc.IsRunAroundCoil("KVS"));
        Assert.True(EnergyCalc.IsRunAroundCoil("Kreislaufverbundsystem"));
        Assert.False(EnergyCalc.IsRunAroundCoil("Plattentauscher"));
        Assert.False(EnergyCalc.IsRunAroundCoil("Rotationswaermetauscher"));
        Assert.False(EnergyCalc.IsRunAroundCoil(null));
    }

    [Fact]
    public void GetWrgTargetRemark_NamesValuesButNoLawOrParagraph()
    {
        var met = EnergyCalc.GetWrgTargetRemark(75, 60);
        var missed = EnergyCalc.GetWrgTargetRemark(55, 60);
        var none = EnergyCalc.GetWrgTargetRemark(0, 60);

        Assert.Contains("75 % ≥ Richtwert 60 %", met);
        Assert.Contains("55 % < Richtwert 60 %", missed);
        Assert.Equal("Keine Wärmerückgewinnung.", none);

        foreach (var text in new[] { met, missed, none })
        {
            Assert.DoesNotContain("§", text);
        }
    }

    // ── BuildReport ──────────────────────────────────────────────────────────

    [Fact]
    public void BuildReport_TypicalSystem_AllFieldsPopulated()
    {
        var report = EnergyCalc.BuildReport(
            vdotM3h: 2000,
            dpTotalSupplyPa: 300,
            dpTotalExhaustPa: 250,
            epsT_percent: 75,
            wrgType: "Plattentauscher",
            heatingDegreeDays: 3400,
            etaFanPercent: 65,
            etaMotorPercent: 90,
            operatingHoursPerA: 6000,
            wrgTargetPercent: 60);

        Assert.True(report.HeatingEnergySaved_kWhPerA > 0);
        Assert.True(report.FanEnergy_kWhPerA > 0);
        Assert.True(report.SfpValue_WPerM3s > 0);
        Assert.True(report.WrgTargetMet);
        Assert.Equal(60, report.WrgTargetPercent);
        Assert.NotEmpty(report.WrgTargetRemark);
    }

    [Fact]
    public void BuildReport_WithoutGuideValue_ReportsTheEfficiencyButDoesNotJudgeIt()
    {
        var report = EnergyCalc.BuildReport(2000, 300, 250, 75, "Plattentauscher", 3400, 65, 90, 6000);

        Assert.Equal(75, report.WrgEfficiencyPercent);
        Assert.Null(report.WrgTargetPercent);
        Assert.False(report.WrgTargetMet);
        Assert.Contains("75 %", report.WrgTargetRemark);
        Assert.Contains("Kein eigener Richtwert", report.WrgTargetRemark);
    }

    [Fact]
    public void BuildReport_SfpPerFan_AndPlantValueAsSum()
    {
        // 600 Pa Zuluft, 500 Pa Abluft, η = 0.65 · 0.90:
        //   Zuluft 600/0.585 = 1026 W/(m³/s)
        //   Abluft 500/0.585 =  855 W/(m³/s)
        //   Anlage (gleiche Volumenströme): Summe der beiden Werte
        var report = EnergyCalc.BuildReport(5000, 600, 500, 75, "Plattentauscher", 3400, 65, 90, 6000);

        Assert.Equal(1025.6, report.SfpSupply_WPerM3s, 1);
        Assert.Equal(854.7, report.SfpExhaust_WPerM3s, 1);

        Assert.Equal(report.SfpSupply_WPerM3s + report.SfpExhaust_WPerM3s, report.SfpValue_WPerM3s, 6);
    }

    [Fact]
    public void BuildReport_HeatingEnergySaved_UsesOperatingHours()
    {
        var h2000 = EnergyCalc.BuildReport(5000, 600, 500, 75, "Plattentauscher", 3400, 65, 90, 2000);
        var h8760 = EnergyCalc.BuildReport(5000, 600, 500, 75, "Plattentauscher", 3400, 65, 90, 8760);

        Assert.Equal(102612, h8760.HeatingEnergySaved_kWhPerA, 0);
        Assert.Equal(h8760.HeatingEnergySaved_kWhPerA * 2000.0 / 8760.0, h2000.HeatingEnergySaved_kWhPerA, 6);

        // Ventilatorenergie: beide Ventilatoren, proportional zu den Betriebsstunden
        Assert.Equal(h8760.FanEnergy_kWhPerA * 2000.0 / 8760.0, h2000.FanEnergy_kWhPerA, 6);
    }

    [Fact]
    public void BuildReport_WithoutWrg_NoSavingAndNoTarget()
    {
        var report = EnergyCalc.BuildReport(5000, 600, 500, 0, "Plattentauscher", 3400, 65, 90, 6000);

        Assert.Equal(0, report.HeatingEnergySaved_kWhPerA);
        Assert.False(report.WrgTargetMet);
        Assert.Equal("Keine Wärmerückgewinnung.", report.WrgTargetRemark);
    }
}
