using System;
using System.Globalization;
using System.Linq;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// WRG-Vergleich, Rechenkern: Die Bedarfsdeckung rechnet gegen die Zieltemperatur der Zuluft,
/// Kondensat und Vereisung werden ausgewiesen, die Zusammenfassung nennt das Szenario mit der
/// grössten Deckung. Alle Zahlen sind von Hand nachgerechnet.
/// </summary>
public class WrgVergleichBedarfTests
{
    private static WrgScenarioInput Szenario(
        string name, double epsT, double epsX = 0.0,
        double tAul = 0.0, double rhAul = 50.0, double tAbl = 22.0, double rhAbl = 40.0)
        => new(
            ScenarioName: name,
            OutdoorAir: Psychrometrics.StateFrom_TRh(tAul, rhAul, 0.0),
            ExhaustAir: Psychrometrics.StateFrom_TRh(tAbl, rhAbl, 0.0),
            SensibleEfficiency_Percent: epsT,
            LatentEfficiency_Percent: epsX,
            Height_m: 0.0);

    // ── Heizfall ────────────────────────────────────────────────────────────────

    [Fact]
    public void Heizfall_DeckungIstAnteilAmTemperaturhubZumZiel()
    {
        // 0 °C → 15.4 °C bei εT 70 %; Bedarf 20 K, gedeckt 15.4 K, Rest 4.6 K
        var r = WrgAnalyzer.AnalyzeScenario(Szenario("70", 70), targetRoomTemperature_C: 20.0);

        Assert.Equal(15.4, r.SupplyAir.T_C, 9);
        Assert.Equal(20.0, r.DemandWithoutWrg_K, 9);
        Assert.Equal(15.4, r.HeatingReduction_Indicator, 9);
        Assert.Equal(0.0, r.CoolingReduction_Indicator, 9);
        Assert.Equal(77.0, r.DemandCoverage_Percent!.Value, 9);
        Assert.Equal(4.6, r.RemainingToTarget_K, 9);
    }

    [Fact]
    public void Heizfall_ZieltemperaturGehtInDieDeckungEin()
    {
        var bei20 = WrgAnalyzer.AnalyzeScenario(Szenario("70", 70), targetRoomTemperature_C: 20.0);
        var bei26 = WrgAnalyzer.AnalyzeScenario(Szenario("70", 70), targetRoomTemperature_C: 26.0);

        Assert.Equal(77.0, bei20.DemandCoverage_Percent!.Value, 9);
        Assert.Equal(15.4 / 26.0 * 100.0, bei26.DemandCoverage_Percent!.Value, 9);   // 59.2 %
        Assert.Equal(10.6, bei26.RemainingToTarget_K, 9);
    }

    [Fact]
    public void Heizfall_UeberDemZiel_ZaehltNurBisZumZiel()
    {
        // Übergangszeit: 15 °C → 22.2 °C, Ziel 20 °C. Der Bedarf ist nur 5 K.
        var r = WrgAnalyzer.AnalyzeScenario(Szenario("80", 80, tAul: 15, tAbl: 24), targetRoomTemperature_C: 20.0);

        Assert.Equal(22.2, r.SupplyAir.T_C, 9);
        Assert.Equal(7.2, r.TemperatureLift_K, 9);
        Assert.Equal(5.0, r.HeatingReduction_Indicator, 9);
        Assert.Equal(100.0, r.DemandCoverage_Percent!.Value, 9);
        Assert.Equal(-2.2, r.RemainingToTarget_K, 9);          // Zuluft 2.2 K über dem Ziel
    }

    [Fact]
    public void Heizfall_KaeltereAbluft_ErhoehtDenBedarf()
    {
        // 18 °C aussen, Abluft 16 °C: Die WRG kühlt die Zuluft um 1.4 K ab.
        var r = WrgAnalyzer.AnalyzeScenario(Szenario("70", 70, tAul: 18, tAbl: 16), targetRoomTemperature_C: 20.0);

        Assert.Equal(-1.4, r.HeatingReduction_Indicator, 9);
        Assert.Equal(-70.0, r.DemandCoverage_Percent!.Value, 9);   // −1.4 K von 2 K Bedarf
    }

    // ── Kühlfall ────────────────────────────────────────────────────────────────

    [Fact]
    public void Kuehlfall_VorkuehlungDecktEinenTeilDerAbkuehlung()
    {
        // 32 °C aussen, Abluft 26 °C, Ziel 20 °C: Zuluft 27.2 °C
        var r = WrgAnalyzer.AnalyzeScenario(
            Szenario("80", 80, tAul: 32, rhAul: 40, tAbl: 26, rhAbl: 50), targetRoomTemperature_C: 20.0);

        Assert.Equal(27.2, r.SupplyAir.T_C, 9);
        Assert.Equal(-12.0, r.DemandWithoutWrg_K, 9);
        Assert.Equal(0.0, r.HeatingReduction_Indicator, 9);
        Assert.Equal(4.8, r.CoolingReduction_Indicator, 9);
        Assert.Equal(40.0, r.DemandCoverage_Percent!.Value, 9);
        Assert.Equal(-7.2, r.RemainingToTarget_K, 9);
    }

    [Fact]
    public void Kuehlfall_WaermereAbluft_WirktDemBedarfEntgegen()
    {
        // 22 °C aussen, Abluft 26 °C, Ziel 20 °C: Die WRG erwärmt die Zuluft auf 25.2 °C.
        var r = WrgAnalyzer.AnalyzeScenario(Szenario("80", 80, tAul: 22, tAbl: 26), targetRoomTemperature_C: 20.0);

        Assert.Equal(0.0, r.HeatingReduction_Indicator, 9);
        Assert.Equal(-3.2, r.CoolingReduction_Indicator, 9);
        Assert.Equal(-160.0, r.DemandCoverage_Percent!.Value, 9);
    }

    [Fact]
    public void AussenluftAufZieltemperatur_KeinBedarf()
    {
        var r = WrgAnalyzer.AnalyzeScenario(Szenario("80", 80, tAul: 20, tAbl: 24), targetRoomTemperature_C: 20.0);

        Assert.Null(r.DemandCoverage_Percent);
        Assert.Equal(0.0, r.HeatingReduction_Indicator, 9);
        Assert.Equal(0.0, r.CoolingReduction_Indicator, 9);
    }

    // ── Kondensat und Vereisung ─────────────────────────────────────────────────

    [Fact]
    public void Fortluft_UnterTaupunkt_KondensatWirdAusgewiesen()
    {
        // Abluft 22 °C / 40 % (x ≈ 6.54 g/kg), Fortluft 4.4 °C: Sättigung ≈ 5.18 g/kg
        var r = WrgAnalyzer.AnalyzeScenario(Szenario("80", 80));

        Assert.Equal(4.4, r.ExhaustOutlet.T_C, 9);
        Assert.InRange(r.ExhaustCondensate_gPerKg, 1.30, 1.44);
        Assert.Equal(0.0, r.SupplyCondensate_gPerKg);
        Assert.Contains("Fortluftseite", r.Note);
        Assert.DoesNotContain("Vereisung", r.Note);
    }

    [Fact]
    public void Fortluft_UnterNullMitKondensat_VereisungWirdGenannt()
    {
        // −10 °C aussen, εT 80 %: Fortluft 22 − 0.8·32 = −3.6 °C
        var r = WrgAnalyzer.AnalyzeScenario(Szenario("80", 80, tAul: -10, rhAul: 80));

        Assert.Equal(-3.6, r.ExhaustOutlet.T_C, 9);
        Assert.True(r.ExhaustCondensate_gPerKg > 0.0);
        Assert.Contains("Vereisung", r.Note);
        Assert.Contains("-3.6 °C", r.Note);
    }

    [Fact]
    public void Zuluft_UeberSaettigung_KondensatWirdAusgewiesen()
    {
        // Wenig Wärme, viel Feuchte: Zuluft 2.2 °C, übertragen würden 4.2 g/kg, Sättigung ≈ 4.43 g/kg
        var r = WrgAnalyzer.AnalyzeScenario(Szenario("10/90", 10, 90));

        Assert.Equal(2.2, r.SupplyAir.T_C, 9);
        Assert.InRange(r.SupplyAir.Rh_Percent, 99.9, 100.0);
        Assert.InRange(r.SupplyCondensate_gPerKg, 1.55, 1.75);
        Assert.Contains("Zuluftseite gesättigt", r.Note);
    }

    [Fact]
    public void OhneKondensat_KeinHinweis()
    {
        // Abluft 22 °C / 30 % (Taupunkt rund 3.6 °C), Fortluft 16 °C
        var r = WrgAnalyzer.AnalyzeScenario(Szenario("50", 50, tAul: 10, tAbl: 22, rhAbl: 30));

        Assert.Equal(0.0, r.ExhaustCondensate_gPerKg);
        Assert.Equal(0.0, r.SupplyCondensate_gPerKg);
        Assert.Null(r.Note);
    }

    // ── Zusammenfassung ─────────────────────────────────────────────────────────

    private static WrgComparisonResult Vergleich(double ziel, params WrgScenarioInput[] szenarien)
        => WrgAnalyzer.CompareScenarios(new WrgComparisonRequest(szenarien, ziel));

    [Fact]
    public void Zusammenfassung_Heizfall_NenntDeckungUndRest()
    {
        var v = Vergleich(20, Szenario("Sensibel 70%", 70), Szenario("Sensibel 80%", 80));

        Assert.True(v.Beneficial);
        Assert.Contains("Heizfall", v.Summary);
        Assert.Contains("«Sensibel 80%» deckt 88 % des Temperaturhubs von 20.0 K", v.Summary);
        Assert.Contains("es bleiben 2.4 K nachzuheizen", v.Summary);
        Assert.DoesNotContain("erheblich", v.Summary);
    }

    [Fact]
    public void Zusammenfassung_GleicheDeckung_FeuchterueckgewinnEntscheidet()
    {
        var v = Vergleich(20, Szenario("Sensibel 80%", 80), Szenario("Enthalpie 80%/60%", 80, 60));

        Assert.Contains("«Enthalpie 80%/60%»", v.Summary);
    }

    [Fact]
    public void Zusammenfassung_OhneWirkung_BehauptetKeineEinsparung()
    {
        var v = Vergleich(20, Szenario("Null", 0));

        Assert.False(v.Beneficial);
        Assert.Contains("Kein Szenario erwärmt die Zuluft", v.Summary);
    }

    [Fact]
    public void Zusammenfassung_HeizfallMitKaeltererAbluft_EmpfiehltBypass()
    {
        var v = Vergleich(20, Szenario("70", 70, tAul: 18, tAbl: 16));

        Assert.False(v.Beneficial);
        Assert.Contains("kühlt die Zuluft ab", v.Summary);
        Assert.Contains("Bypass", v.Summary);
    }

    [Fact]
    public void Zusammenfassung_Ueberschuss_NenntDieBegrenzung()
    {
        var v = Vergleich(20, Szenario("80", 80, tAul: 15, tAbl: 24));

        Assert.True(v.Beneficial);
        Assert.Contains("deckt den Temperaturhub von 5.0 K ganz", v.Summary);
        Assert.Contains("2.2 K über dem Ziel", v.Summary);
    }

    [Fact]
    public void Zusammenfassung_Kuehlfall_WaehltDieGroessteVorkuehlung()
    {
        var v = Vergleich(20,
            Szenario("Sensibel 70%", 70, tAul: 32, rhAul: 40, tAbl: 26, rhAbl: 50),
            Szenario("Sensibel 80%", 80, tAul: 32, rhAul: 40, tAbl: 26, rhAbl: 50));

        Assert.True(v.Beneficial);
        Assert.Contains("Kühlfall", v.Summary);
        Assert.Contains("«Sensibel 80%» deckt 40 % der Abkühlung von 12.0 K", v.Summary);
        Assert.Contains("es bleiben 7.2 K nachzukühlen", v.Summary);
    }

    [Fact]
    public void Zusammenfassung_KuehlfallMitWaermererAbluft_EmpfiehltBypass()
    {
        var v = Vergleich(20, Szenario("80", 80, tAul: 22, tAbl: 26));

        Assert.False(v.Beneficial);
        Assert.Contains("erwärmt die Zuluft", v.Summary);
        Assert.Contains("Bypass", v.Summary);
    }

    [Fact]
    public void Zusammenfassung_KeinBedarf_SagtEs()
    {
        var v = Vergleich(20, Szenario("80", 80, tAul: 20, tAbl: 24));

        Assert.False(v.Beneficial);
        Assert.Contains("Kein Heiz- und kein Kühlbedarf", v.Summary);
        Assert.Contains("Bypass", v.Summary);
    }

    [Fact]
    public void Zusammenfassung_SchreibtZahlenMitDezimalpunkt_AuchBeiDeutscherSprache()
    {
        var vorher = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            var v = Vergleich(20, Szenario("Sensibel 80%", 80));

            Assert.Contains("0.0 °C", v.Summary);
            Assert.Contains("2.4 K", v.Summary);
            Assert.DoesNotContain("2,4", v.Summary);
        }
        finally
        {
            CultureInfo.CurrentCulture = vorher;
        }
    }
}

/// <summary>
/// WRG-Vergleich, Register: Ergebnis von Anfang an, Eingaben werden geprüft statt stillschweigend
/// begrenzt, und ein Szenario mit unbrauchbarer Eingabe sagt, warum es nicht gerechnet wird.
/// </summary>
public class WrgVergleichViewModelTests
{
    [Fact]
    public void Start_ZeigtDasErgebnisDerStartwerte()
    {
        var vm = new WrgAnalysisViewModel();

        Assert.Equal(2, vm.Results.Count);                    // zwei der drei Start-Szenarien sind angehakt
        Assert.Equal("0.0", vm.BaselineSupplyTemp);

        var s70 = vm.Results[0];
        Assert.Equal("15.4", s70.SupplyTemp_C);
        Assert.Equal("6.6", s70.ExhaustTemp_C);
        Assert.Equal("77 %", s70.Coverage);
        Assert.Equal("4.6", s70.RemainingToTarget_K);

        var s80 = vm.Results[1];
        Assert.Equal("88 %", s80.Coverage);
        Assert.Equal("2.4", s80.RemainingToTarget_K);
        Assert.Contains("Kondensat", s80.Hinweis);

        Assert.Contains("«Sensibel 80%» deckt 88 %", vm.SummaryText);
    }

    [Fact]
    public void Zieltemperatur_AendertDieDeckung()
    {
        var vm = new WrgAnalysisViewModel();

        vm.TargetRoomTemp_C = "26";

        Assert.Equal("59 %", vm.Results[0].Coverage);         // 15.4 K von 26 K
        Assert.Equal("10.6", vm.Results[0].RemainingToTarget_K);
    }

    [Fact]
    public void KeinBedarf_DeckungIstEinStrich()
    {
        var vm = new WrgAnalysisViewModel { OutdoorTemp_C = "20" };

        Assert.All(vm.Results, r => Assert.Equal("–", r.Coverage));
        Assert.Contains("Kein Heiz- und kein Kühlbedarf", vm.SummaryText);
    }

    [Theory]
    [InlineData("120", "0", "εT muss zwischen 0 und 100 % liegen")]
    [InlineData("-10", "0", "εT muss zwischen 0 und 100 % liegen")]
    [InlineData("", "0", "εT fehlt oder ist nicht lesbar")]
    [InlineData("ca. 80", "0", "εT fehlt oder ist nicht lesbar")]
    [InlineData("80", "130", "εx muss zwischen 0 und 100 % liegen")]
    [InlineData("80", "viel", "εx ist nicht lesbar")]
    public void Szenario_MitUnbrauchbaremWirkungsgrad_WirdNichtGerechnetUndSagtWarum(
        string epsT, string epsX, string hinweis)
    {
        var vm = new WrgAnalysisViewModel();
        var s = vm.Scenarios[0];

        s.SensibleEfficiency = epsT;
        s.LatentEfficiency = epsX;

        Assert.Equal(hinweis, s.Hinweis);
        Assert.Single(vm.Results);                            // nur noch «Sensibel 80%»
        Assert.Equal("Sensibel 80%", vm.Results[0].ScenarioName);
        Assert.Contains("Ein Szenario ist nicht gerechnet", vm.SummaryText);
    }

    [Fact]
    public void Szenario_LeeresFeldEpsX_ZaehltAlsKeineFeuchteuebertragung()
    {
        var vm = new WrgAnalysisViewModel();
        var s = vm.Scenarios[0];

        s.LatentEfficiency = "";

        Assert.Equal("", s.Hinweis);
        Assert.Equal(2, vm.Results.Count);
        Assert.Equal("0.00", vm.Results[0].MoistureGain_gPerKg);
    }

    [Fact]
    public void Szenario_NichtAngehakt_BekommtKeinenHinweis()
    {
        var vm = new WrgAnalysisViewModel();
        var s = vm.Scenarios[2];                              // «Enthalpie 80%/60%», nicht angehakt

        s.SensibleEfficiency = "500";

        Assert.Equal("", s.Hinweis);
        Assert.Equal(2, vm.Results.Count);
    }

    [Fact]
    public void Szenario_HinweisVerschwindetMitDerKorrektur()
    {
        var vm = new WrgAnalysisViewModel();
        var s = vm.Scenarios[0];

        s.SensibleEfficiency = "120";
        Assert.NotEqual("", s.Hinweis);

        s.SensibleEfficiency = "72";

        Assert.Equal("", s.Hinweis);
        Assert.Equal(2, vm.Results.Count);
    }

    [Fact]
    public void AlleSzenarienUnbrauchbar_MeldungNenntDenGrund()
    {
        var vm = new WrgAnalysisViewModel();
        vm.Scenarios[0].SensibleEfficiency = "";
        vm.Scenarios[1].SensibleEfficiency = "";

        Assert.Empty(vm.Results);
        Assert.Contains("Kein Szenario mit brauchbaren Wirkungsgraden", vm.SummaryText);
    }

    [Fact]
    public void KeinSzenarioAngehakt_MeldungSagtEs()
    {
        var vm = new WrgAnalysisViewModel();
        foreach (var s in vm.Scenarios) s.IsEnabled = false;

        Assert.Empty(vm.Results);
        Assert.Equal("Kein Szenario angehakt.", vm.SummaryText);
    }

    [Theory]
    [InlineData(nameof(WrgAnalysisViewModel.OutdoorTemp_C), "", "Temperatur der Aussenluft")]
    [InlineData(nameof(WrgAnalysisViewModel.OutdoorRh_Percent), "150", "Feuchte der Aussenluft")]
    [InlineData(nameof(WrgAnalysisViewModel.ExhaustTemp_C), "220", "Temperatur der Abluft")]
    [InlineData(nameof(WrgAnalysisViewModel.ExhaustRh_Percent), "-5", "Feuchte der Abluft")]
    [InlineData(nameof(WrgAnalysisViewModel.Altitude_m), "", "Höhe")]
    [InlineData(nameof(WrgAnalysisViewModel.Altitude_m), "50000", "Höhe")]
    [InlineData(nameof(WrgAnalysisViewModel.TargetRoomTemp_C), "warm", "Zieltemperatur der Zuluft")]
    public void Eingabe_Unbrauchbar_MeldungNenntDasFeld(string feld, string wert, string erwartet)
    {
        var vm = new WrgAnalysisViewModel();

        typeof(WrgAnalysisViewModel).GetProperty(feld)!.SetValue(vm, wert);

        Assert.Empty(vm.Results);
        Assert.Equal("—", vm.BaselineSupplyTemp);
        Assert.Contains(erwartet, vm.SummaryText);
    }

    [Fact]
    public void Eingabe_Korrigiert_RechnetWieder()
    {
        var vm = new WrgAnalysisViewModel { Altitude_m = "" };
        Assert.Empty(vm.Results);

        vm.Altitude_m = "450";

        Assert.Equal(2, vm.Results.Count);
    }

    [Fact]
    public void Dezimalkomma_WirdGelesen()
    {
        var vm = new WrgAnalysisViewModel { OutdoorTemp_C = "-2,5" };

        Assert.Equal("-2.5", vm.BaselineSupplyTemp);
    }

    // ── Höhe des Projekts ───────────────────────────────────────────────────────

    [Fact]
    public void Projekthoehe_WeichtAb_HinweisUndUebernahme()
    {
        var vm = new WrgAnalysisViewModel();
        Assert.False(vm.HoeheWeichtAb);                       // ohne Angabe des Projekts kein Hinweis
        Assert.Equal("", vm.HoehenHinweis);

        vm.ProjektHoehe_m = 1500;

        Assert.True(vm.HoeheWeichtAb);
        Assert.Contains("1500 m", vm.HoehenHinweis);
        Assert.Equal("0", vm.Altitude_m);                     // der Vergleich rechnet weiter mit seiner Höhe

        var xVorher = vm.BaselineSupplyX;
        vm.ProjektHoeheUebernehmenCommand.Execute(null);

        Assert.Equal("1500", vm.Altitude_m);
        Assert.False(vm.HoeheWeichtAb);
        Assert.Equal("", vm.HoehenHinweis);
        Assert.NotEqual(xVorher, vm.BaselineSupplyX);         // tieferer Luftdruck → mehr Feuchte je kg
    }

    [Fact]
    public void Projekthoehe_Gleich_KeinHinweis()
    {
        var vm = new WrgAnalysisViewModel { Altitude_m = "450" };

        vm.ProjektHoehe_m = 450;

        Assert.False(vm.HoeheWeichtAb);
    }

    [Fact]
    public void Projekthoehe_HinweisFolgtDerEingabe()
    {
        var vm = new WrgAnalysisViewModel { ProjektHoehe_m = 450 };
        var gemeldet = false;
        vm.PropertyChanged += (_, e) => gemeldet |= e.PropertyName == nameof(WrgAnalysisViewModel.HoeheWeichtAb);

        vm.Altitude_m = "450";

        Assert.True(gemeldet);
        Assert.False(vm.HoeheWeichtAb);
    }
}
