using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using Psy = Lueftungstool.Core.Psychrometrics.Psychrometrics;

namespace Lueftungstool.Tests;

/// <summary>
/// Wärmebilanz der WRG bei ungleichen Luftmengen: Die Rückwärmzahl gilt für die Zuluftseite,
/// die Fortluftseite folgt aus der Bilanz – was die Zuluft aufnimmt, gibt die Abluft ab.
/// Bei gleichen Luftmengen ändert sich nichts.
/// </summary>
public class WrgBilanzTests
{
    private const double HoeheM = 400;

    private static AirState Aul => Psy.StateFromTRh(-8, 80, HoeheM);

    // Trockene Abluft, damit keine Sättigungsbegrenzung in die Bilanz hineinspielt
    private static AirState Abl => Psy.StateFromTRh(22, 10, HoeheM);

    // ── Verhältnis der Luftmengen ────────────────────────────────────────────

    [Theory]
    [InlineData(5000, 4000, 0.0, 1.25)]
    [InlineData(4000, 5000, 0.0, 0.8)]
    [InlineData(5000, 5000, 0.0, 1.0)]
    [InlineData(5000, 5000, 0.5, 1.0)]            // Umluft bei gleichen Luftmengen: bleibt ausgeglichen
    [InlineData(5000, 4000, 0.5, 2500.0 / 1500)]  // 2500 Aussenluft, 1500 Fortluft
    [InlineData(5000, 6000, 1.0, 0.0)]            // reiner Umluftbetrieb: keine Aussenluft
    public void MassFlowRatio_IsOutdoorAirOverExhaustAirThroughTheExchanger(
        double zul, double abl, double umluft, double erwartet)
    {
        Assert.Equal(erwartet, WrgEngine.MassFlowRatio(zul, abl, umluft), 9);
    }

    [Theory]
    [InlineData(0, 4000)]
    [InlineData(5000, 0)]
    [InlineData(double.NaN, 4000)]
    public void MassFlowRatio_UnknownAirFlows_CountAsBalanced(double zul, double abl)
    {
        Assert.Equal(1.0, WrgEngine.MassFlowRatio(zul, abl), 12);
    }

    [Fact]
    public void MassFlowRatio_MoreRecirculationThanExtractAir_LeavesNoExhaustAir()
    {
        // 50 % von 5000 = 2500 m³/h Umluft, aber nur 2000 m³/h Abluft
        Assert.True(double.IsPositiveInfinity(WrgEngine.MassFlowRatio(5000, 2000, 0.5)));
    }

    // ── Erreichbare Übertragung ──────────────────────────────────────────────

    [Theory]
    [InlineData(75, 1.0, 75)]
    [InlineData(75, 1.25, 75)]        // 75 % ≤ 1/1.25 = 80 %
    [InlineData(75, 0.8, 75)]
    [InlineData(75, 5.0 / 3, 60)]     // 1/1.667 = 60 %
    [InlineData(75, double.PositiveInfinity, 0)]
    [InlineData(75, double.NaN, 75)]
    [InlineData(120, 1.0, 100)]
    public void EffectiveEps_IsLimitedByWhatTheExhaustAirCanGive(double eps, double verhaeltnis, double erwartet)
    {
        Assert.Equal(erwartet, WrgEngine.EffectiveEps_Percent(eps, verhaeltnis), 9);
    }

    [Theory]
    [InlineData(75, 1.0, 75)]
    [InlineData(75, 1.25, 93.75)]
    [InlineData(75, 0.8, 60)]
    [InlineData(75, 5.0 / 3, 100)]    // begrenzt: Abluft kühlt bis auf Aussenlufttemperatur
    [InlineData(75, double.PositiveInfinity, 0)]
    public void ExhaustSideEps_FollowsFromTheBalance(double eps, double verhaeltnis, double erwartet)
    {
        Assert.Equal(erwartet, WrgEngine.ExhaustSideEps_Percent(eps, verhaeltnis), 9);
    }

    // ── Temperaturen ─────────────────────────────────────────────────────────

    [Fact]
    public void ApplySensible_EqualAirFlows_GiveExactlyTheSameAsBefore()
    {
        var ohne = WrgEngine.ApplySensible(Aul, Abl, 75, HoeheM);
        var mit = WrgEngine.ApplySensible(Aul, Abl, 75, HoeheM, 1.0);

        Assert.Equal(ohne, mit);
        Assert.Equal(14.5, ohne.zul.T_C, 9);
        Assert.Equal(-0.5, ohne.fol.T_C, 9);
    }

    [Fact]
    public void ApplySensible_MoreSupplyThanExhaustAir_CoolsTheExhaustAirFurther()
    {
        // Handrechnung: 5000 / 4000 m³/h, 75 %, −8 °C aussen, 22 °C Abluft
        //   Zuluft:   −8 + 0.75 · 30        = 14.5 °C
        //   Fortluft: 22 − 0.75 · 1.25 · 30 = −6.125 °C
        var (zul, fol) = WrgEngine.ApplySensible(Aul, Abl, 75, HoeheM, WrgEngine.MassFlowRatio(5000, 4000));

        Assert.Equal(14.5, zul.T_C, 9);
        Assert.Equal(-6.125, fol.T_C, 9);
    }

    [Fact]
    public void ApplySensible_MoreExhaustThanSupplyAir_CoolsTheExhaustAirLess()
    {
        // Fortluft: 22 − 0.75 · 0.8 · 30 = 4.0 °C
        var (zul, fol) = WrgEngine.ApplySensible(Aul, Abl, 75, HoeheM, WrgEngine.MassFlowRatio(4000, 5000));

        Assert.Equal(14.5, zul.T_C, 9);
        Assert.Equal(4.0, fol.T_C, 9);
    }

    [Theory]
    [InlineData(5000, 4000)]
    [InlineData(4000, 5000)]
    [InlineData(5000, 3000)]
    [InlineData(6000, 2500)]
    [InlineData(3500, 3500)]
    public void ApplySensible_HeatTakenUpBySupplyAir_EqualsHeatGivenOffByExhaustAir(double zulM3h, double ablM3h)
    {
        var (zul, fol) = WrgEngine.ApplySensible(Aul, Abl, 75, HoeheM, WrgEngine.MassFlowRatio(zulM3h, ablM3h));

        var aufgenommen = zulM3h * (zul.T_C - Aul.T_C);
        var abgegeben = ablM3h * (Abl.T_C - fol.T_C);

        Assert.Equal(aufgenommen, abgegeben, 6);
    }

    [Fact]
    public void ApplySensible_ExhaustAirNeverGetsColderThanTheOutdoorAir()
    {
        // 5000 / 3000 m³/h: 75 % würde die Fortluft auf 22 − 0.75 · 1.667 · 30 = −15.5 °C bringen,
        // kälter als die Aussenluft. Erreichbar sind 3000 / 5000 = 60 %.
        var (zul, fol) = WrgEngine.ApplySensible(Aul, Abl, 75, HoeheM, WrgEngine.MassFlowRatio(5000, 3000));

        Assert.Equal(-8.0, fol.T_C, 9);
        Assert.Equal(-8.0 + 0.60 * 30, zul.T_C, 9);
    }

    [Fact]
    public void ApplySensible_NoExhaustAirThroughTheExchanger_TransfersNothing()
    {
        var (zul, fol) = WrgEngine.ApplySensible(Aul, Abl, 75, HoeheM, double.PositiveInfinity);

        Assert.Equal(Aul.T_C, zul.T_C, 9);
        Assert.Equal(Abl.T_C, fol.T_C, 9);
    }

    // ── Feuchte ──────────────────────────────────────────────────────────────

    [Fact]
    public void ApplyEnthalpyRotor_MoistureTakenUp_EqualsMoistureGivenOff()
    {
        // Milder Fall ohne Kondensation
        var aul = Psy.StateFromTRh(5, 50, HoeheM);
        var abl = Psy.StateFromTRh(22, 40, HoeheM);
        var r = WrgEngine.MassFlowRatio(5000, 4000);

        var (zul, fol) = WrgEngine.ApplyEnthalpyRotor(aul, abl, 75, 60, HoeheM, r);

        Assert.True(fol.Rh_Percent < 100.0);
        Assert.Equal(aul.X_gPerKg + 0.60 * (abl.X_gPerKg - aul.X_gPerKg), zul.X_gPerKg, 9);
        Assert.Equal(5000 * (zul.X_gPerKg - aul.X_gPerKg), 4000 * (abl.X_gPerKg - fol.X_gPerKg), 6);
    }

    [Fact]
    public void ApplyEnthalpy_EqualAirFlows_GiveExactlyTheSameAsBefore()
    {
        var aul = Psy.StateFromTRh(5, 50, HoeheM);
        var abl = Psy.StateFromTRh(22, 40, HoeheM);

        Assert.Equal(
            WrgEngine.ApplyEnthalpyRotor(aul, abl, 75, 60, HoeheM),
            WrgEngine.ApplyEnthalpyRotor(aul, abl, 75, 60, HoeheM, 1.0));
        Assert.Equal(
            WrgEngine.ApplyEnthalpyPlate(aul, abl, 75, 60, HoeheM),
            WrgEngine.ApplyEnthalpyPlate(aul, abl, 75, 60, HoeheM, 1.0));
    }

    // ── Frostschutz ──────────────────────────────────────────────────────────

    [Fact]
    public void FrostBypass_EqualAirFlows_GiveExactlyTheSameAsBefore()
    {
        Assert.Equal(
            WrgEngine.CalcFrostBypassPct(Aul, Abl, 75, 3.0),
            WrgEngine.CalcFrostBypassPct(Aul, Abl, 75, 3.0, 1.0));
    }

    [Fact]
    public void FrostBypass_MoreSupplyThanExhaustAir_OpensFurther_AndHoldsTheLimit()
    {
        // Grenze 3 °C: nötig ist eine Abkühlung der Fortluft um (22 − 3) / 30 = 63.33 %.
        //   gleich:      75 %    vorhanden → Bypass 1 − 63.33 / 75    = 15.56 %
        //   5000 / 4000: 93.75 % vorhanden → Bypass 1 − 63.33 / 93.75 = 32.44 %
        var r = WrgEngine.MassFlowRatio(5000, 4000);

        var gleich = WrgEngine.CalcFrostBypassPct(Aul, Abl, 75, 3.0);
        var ungleich = WrgEngine.CalcFrostBypassPct(Aul, Abl, 75, 3.0, r);

        Assert.Equal(100 * (1 - (19.0 / 30) / 0.75), gleich, 6);
        Assert.Equal(100 * (1 - (19.0 / 30) / 0.9375), ungleich, 6);
        Assert.True(ungleich > gleich);

        // Mit diesem Bypass liegt die gemischte Fortluft genau auf der Grenze
        var (_, folHx) = WrgEngine.ApplySensible(Aul, Abl, 75, HoeheM, r);
        var b = ungleich / 100.0;
        Assert.Equal(3.0, b * Abl.T_C + (1 - b) * folHx.T_C, 6);
    }

    // ── Anlage ───────────────────────────────────────────────────────────────

    private static SchemaViewModel NewPlant(double zulM3h, double ablM3h, string epsT = "75")
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));
        vm.Anlagenhoehe_m = HoeheM;
        vm.UseWinter = true;
        vm.SupplyVdot_m3h = zulM3h;
        vm.ExtractVdot_m3h = ablM3h;
        vm.WrgEnabled = true;
        vm.SelectedWrgTyp = WrgTyp.Plattentauscher;
        vm.WrgEpsT_text = epsT;
        vm.FrostschutzEnabled = false;
        vm.StartAussenluft = Aul;
        vm.StartAbluft = Abl;
        return vm;
    }

    private static DeviceViewModel Device(
        SchemaViewModel vm, int id, Medium medium, ApparatTyp typ, double x,
        string? linkId = null, string? umluftPct = null)
    {
        var dev = new DeviceViewModel(id, medium, $"{typ} {id}", x, 0)
        {
            Typ = typ,
            Width = 40,
            Height = 40,
            IncludePressure = false,
            ActiveSummer = true,
            ActiveWinter = true,
        };
        // Vor dem Einfügen setzen: Änderungen an einem eingefügten Apparat stossen die
        // verzögerte Neuberechnung der Oberfläche an, die es im Test nicht gibt.
        if (linkId != null) dev.LinkId = linkId;
        if (umluftPct != null) dev.Params["uml_pct"] = umluftPct;
        vm.Devices.Add(dev);
        return dev;
    }

    [Fact]
    public void Plant_EqualAirFlows_ShowsNoHint_AndCalculatesAsBefore()
    {
        var vm = NewPlant(5000, 5000);
        var inZuluft = Device(vm, 1, Medium.Zuluft, ApparatTyp.Filter, 600);
        var inFortluft = Device(vm, 2, Medium.Fortluft, ApparatTyp.Filter, 600);

        vm.Recalculate();

        Assert.Equal(14.5, inZuluft.InletState!.Value.T_C, 6);
        Assert.Equal(-0.5, inFortluft.InletState!.Value.T_C, 6);
        Assert.Equal("", vm.WrgBilanzText);
        Assert.False(vm.WrgEpsBegrenzt);
        Assert.Equal(75.0, vm.WrgEpsT_Eff, 6);
    }

    [Fact]
    public void Plant_UnequalAirFlows_ExhaustSideFollowsTheBalance_AndTheHintNamesTheAirFlows()
    {
        var vm = NewPlant(5000, 4000);
        var inZuluft = Device(vm, 1, Medium.Zuluft, ApparatTyp.Filter, 600);
        var inFortluft = Device(vm, 2, Medium.Fortluft, ApparatTyp.Filter, 600);

        vm.Recalculate();

        Assert.Equal(14.5, inZuluft.InletState!.Value.T_C, 6);
        Assert.Equal(-6.125, inFortluft.InletState!.Value.T_C, 6);

        Assert.False(vm.WrgEpsBegrenzt);
        Assert.Contains("5000 m³/h Aussenluft", vm.WrgBilanzText);
        Assert.Contains("4000 m³/h Fortluft", vm.WrgBilanzText);
        Assert.Contains("93.8 %", vm.WrgBilanzText);
    }

    [Fact]
    public void Plant_UnreachableRecoveryRate_IsLimited_AndReported()
    {
        var vm = NewPlant(5000, 3000);
        var inZuluft = Device(vm, 1, Medium.Zuluft, ApparatTyp.Filter, 600);
        var inFortluft = Device(vm, 2, Medium.Fortluft, ApparatTyp.Filter, 600);

        vm.Recalculate();

        Assert.Equal(10.0, inZuluft.InletState!.Value.T_C, 6);     // −8 + 0.60 · 30
        Assert.Equal(-8.0, inFortluft.InletState!.Value.T_C, 6);   // nicht kälter als die Aussenluft
        Assert.True(vm.WrgEpsBegrenzt);
        Assert.Equal(60.0, vm.WrgEpsT_Eff, 6);
        Assert.Contains("nicht erreichbar", vm.WrgBilanzText);
        Assert.Contains("60 %", vm.WrgBilanzText);
    }

    [Fact]
    public void Plant_Recirculation_BypassesTheExchanger()
    {
        // 5000 / 4000 m³/h mit 50 % Umluft: durch den Übertrager strömen 2500 m³/h Aussenluft
        // und 1500 m³/h Fortluft. 75 % sind damit nicht erreichbar, sondern 1500 / 2500 = 60 %.
        var vm = NewPlant(5000, 4000);
        Device(vm, 1, Medium.Abluft, ApparatTyp.UmluftAbgriff, 300, linkId: "U1");
        var mischbox = Device(vm, 2, Medium.Zuluft, ApparatTyp.Mischbox, 600, linkId: "U1", umluftPct: "50");
        var inFortluft = Device(vm, 3, Medium.Fortluft, ApparatTyp.Filter, 600);

        vm.Recalculate();

        Assert.Equal(-8.0 + 0.60 * 30, mischbox.InletState!.Value.T_C, 6);
        Assert.Equal(-8.0, inFortluft.InletState!.Value.T_C, 6);
        Assert.True(vm.WrgEpsBegrenzt);
        Assert.Contains("2500 m³/h Aussenluft", vm.WrgBilanzText);
        Assert.Contains("1500 m³/h Fortluft", vm.WrgBilanzText);
    }

    [Fact]
    public void Plant_RecirculationWithEqualAirFlows_StaysBalanced()
    {
        var vm = NewPlant(5000, 5000);
        Device(vm, 1, Medium.Abluft, ApparatTyp.UmluftAbgriff, 300, linkId: "U1");
        var mischbox = Device(vm, 2, Medium.Zuluft, ApparatTyp.Mischbox, 600, linkId: "U1", umluftPct: "50");
        var inFortluft = Device(vm, 3, Medium.Fortluft, ApparatTyp.Filter, 600);

        vm.Recalculate();

        Assert.Equal(14.5, mischbox.InletState!.Value.T_C, 6);
        Assert.Equal(-0.5, inFortluft.InletState!.Value.T_C, 6);
        Assert.Equal("", vm.WrgBilanzText);
    }

    [Fact]
    public void Plant_FrostProtection_UsesTheColderExhaustAirOfTheBalance()
    {
        // Grenze 3 °C. Mit der Bilanz liegt die Fortluft bei −6.1 °C, der Bypass hält sie auf 3 °C.
        var vm = NewPlant(5000, 4000);
        vm.FrostschutzEnabled = true;
        vm.FrostLimit_C_text = "3.0";
        var inZuluft = Device(vm, 1, Medium.Zuluft, ApparatTyp.Filter, 600);
        var inFortluft = Device(vm, 2, Medium.Fortluft, ApparatTyp.Filter, 600);

        vm.Recalculate();

        Assert.True(vm.WrgFrostActive);
        Assert.Equal(100 * (1 - (19.0 / 30) / 0.9375), vm.WrgBypassPct, 4);
        Assert.Equal(3.0, inFortluft.InletState!.Value.T_C, 3);

        // Das Schema sagt, was der Frostschutz bewirkt: 75 % · (1 − 0.324) = 50.7 %,
        // Zuluft −8 + 0.507 · 30 = 7.2 °C statt −8 + 0.75 · 30 = 14.5 °C.
        Assert.Contains("32 % der Aussenluft", vm.WrgFrostText);
        Assert.Contains("nicht unter 3 °C (ohne Bypass -6.1 °C)", vm.WrgFrostText);
        Assert.Contains("50.7 % statt 75 %", vm.WrgFrostText);
        Assert.Contains("7.2 °C statt 14.5 °C", vm.WrgFrostText);

        vm.FrostschutzEnabled = false;
        vm.Recalculate();
        Assert.Equal("", vm.WrgFrostText);

        // Beide Seiten mit demselben Bypass: die Bilanz bleibt erhalten
        var aufgenommen = 5000 * (inZuluft.InletState!.Value.T_C - Aul.T_C);
        var abgegeben = 4000 * (Abl.T_C - inFortluft.InletState!.Value.T_C);
        Assert.Equal(aufgenommen, abgegeben, 1);
    }

    [Fact]
    public void Plant_WithoutRecovery_ShowsNoHint()
    {
        var vm = NewPlant(5000, 4000);
        vm.WrgEnabled = false;

        vm.Recalculate();

        Assert.Equal("", vm.WrgBilanzText);
        Assert.False(vm.WrgEpsBegrenzt);
    }

    [Fact]
    public void Plant_FrostVerdict_DependsOnlyOnTheInputs()
    {
        // Fortluft nach der WRG −6.1 °C. Erst mit Grenze 3 °C gerechnet (Frostschutz greift), dann
        // mit Grenze −6.5 °C: Die Fortluft liegt darüber, also kein Frostschutz – genau wie bei
        // einer Anlage, die nur mit −6.5 °C gerechnet wurde. Das Urteil hängt nicht vom Weg ab.
        var vm = NewPlant(5000, 4000);
        vm.FrostschutzEnabled = true;
        vm.FrostLimit_C_text = "3.0";
        vm.Recalculate();
        Assert.True(vm.WrgFrostActive);

        vm.FrostLimit_C_text = "-6.5";
        vm.Recalculate();

        var frisch = NewPlant(5000, 4000);
        frisch.FrostschutzEnabled = true;
        frisch.FrostLimit_C_text = "-6.5";
        frisch.Recalculate();

        Assert.False(frisch.WrgFrostActive);
        Assert.False(vm.WrgFrostActive);
        Assert.Equal(frisch.WrgStatusText, vm.WrgStatusText);
        Assert.Equal(0.0, vm.WrgBypassPct, 6);
    }

    // ── Leeres Feld für die Rückwärmzahl ───────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    public void Plant_NoRecoveryRateEntered_CalculatesWithoutRecovery_AndSaysSo(string eingabe)
    {
        // Früher rechnete das Schema bei leerem Feld still mit 75 %, die energetische Bewertung
        // derselben Anlage mit 0 %. Jetzt gilt überall: keine Eingabe = keine Wärmerückgewinnung.
        var vm = NewPlant(5000, 5000, epsT: eingabe);
        var inZuluft = Device(vm, 1, Medium.Zuluft, ApparatTyp.Filter, 600);
        var inFortluft = Device(vm, 2, Medium.Fortluft, ApparatTyp.Filter, 600);

        vm.Recalculate();

        Assert.Equal(-8.0, inZuluft.InletState!.Value.T_C, 6);      // Aussenluft unverändert
        Assert.Equal(22.0, inFortluft.InletState!.Value.T_C, 6);    // Abluft unverändert
        Assert.Equal(0.0, vm.WrgEpsT_Eff, 9);
        Assert.Contains("keine Rückwärmzahl", vm.WrgBilanzText);
        Assert.True(vm.WrgEpsBegrenzt);
        Assert.True(vm.WrgEpsT_Fehlt);
    }

    [Theory]
    [InlineData("", 0.0)]
    [InlineData("75", 75.0)]
    [InlineData("75 %", 75.0)]
    [InlineData("62,5", 62.5)]
    [InlineData("140", 100.0)]      // begrenzt auf den möglichen Bereich
    [InlineData("-5", 0.0)]
    public void Plant_SchemaAndEnergyEvaluation_UseTheSameRecoveryRate(string eingabe, double erwartet)
    {
        var vm = NewPlant(5000, 5000, epsT: eingabe);

        vm.Recalculate();

        Assert.Equal(erwartet, vm.WrgEpsT_Eingabe_Percent, 9);
        Assert.Equal(erwartet, vm.WrgEpsT_Eff, 6);
        // dieselbe Zahl als Übergabewert der energetischen Bewertung
        Assert.Equal(erwartet, vm.EnergyReport.Rueckwaermzahl.Quellwert, 6);
    }

    [Fact]
    public void Plant_ZeroEntered_IsAValue_NotAMissingEntry()
    {
        var vm = NewPlant(5000, 5000, epsT: "0");

        vm.Recalculate();

        Assert.False(vm.WrgEpsT_Fehlt);
        Assert.Equal("", vm.WrgBilanzText);
        Assert.False(vm.WrgEpsBegrenzt);
    }
}
