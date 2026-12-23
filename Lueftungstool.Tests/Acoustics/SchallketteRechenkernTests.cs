using System.Globalization;
using System.Linq;
using Lueftungstool.Core.Acoustics;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.Helpers;

namespace Lueftungstool.Tests.Acoustics;

/// <summary>
/// Die Schallkette wird genau einmal gerechnet, im Rechenkern (<see cref="SoundChain.Run"/>).
/// Schall-Tab, Strang-Übersicht und Bericht zeigen diese eine Rechnung.
/// </summary>
public class SchallketteRechenkernTests
{
    private static double[] Flat(double db) => Enumerable.Repeat(db, SoundMath.OctaveHz.Length).ToArray();

    private static SoundComponent Source(double lw, int count = 1) => new(null, Flat(lw), null, count);
    private static SoundComponent Damper(double il) => new(Flat(il), null, null);

    // ── Die Kette ────────────────────────────────────────────────────────────

    [Fact]
    public void EmptyChain_HasNoLevel()
    {
        var r = SoundChain.Run(Array.Empty<SoundComponent>());

        Assert.Empty(r.Steps);
        Assert.All(r.EndSpec, v => Assert.True(double.IsNegativeInfinity(v)));
        Assert.True(double.IsNegativeInfinity(r.EndLA_dBA));
    }

    [Fact]
    public void SourceThenDamper_HandCalculation()
    {
        // 70 dB in jedem Band. Summe der A-bewerteten Bänder: 10·log10(Σ 10^(A_i/10)) = 6.99 dB
        // → 76.99 dB(A). Ein Dämpfer mit 10 dB in jedem Band nimmt genau 10 dB weg.
        var r = SoundChain.Run(new[] { Source(70), Damper(10) });

        Assert.Equal(2, r.Steps.Count);
        Assert.InRange(r.Steps[0].LA_Out_dBA, 76.9, 77.1);
        Assert.All(r.EndSpec, v => Assert.Equal(60.0, v, 9));
        Assert.Equal(r.Steps[0].LA_Out_dBA - 10.0, r.EndLA_dBA, 9);
        Assert.Equal(r.Steps[1].LA_Out_dBA, r.EndLA_dBA);
    }

    [Fact]
    public void EachComponent_StartsWhereThePreviousEnded()
    {
        var r = SoundChain.Run(new[] { Source(70), Damper(10), Source(55) });

        Assert.True(double.IsNegativeInfinity(r.Steps[0].LA_In_dBA));
        Assert.Equal(r.Steps[0].SpecOut, r.Steps[1].SpecIn);
        Assert.Equal(r.Steps[1].SpecOut, r.Steps[2].SpecIn);
        Assert.Equal(r.Steps[2].SpecOut, r.EndSpec);
    }

    [Fact]
    public void DamperBeforeTheSource_DoesNothing()
    {
        // Die Reihenfolge ist Physik: ein Dämpfer vor der Quelle dämpft nur, was vor ihm war.
        var davor = SoundChain.Run(new[] { Damper(10), Source(70) });
        var danach = SoundChain.Run(new[] { Source(70), Damper(10) });

        Assert.Equal(danach.EndLA_dBA + 10.0, davor.EndLA_dBA, 9);
    }

    [Fact]
    public void Component_IntermediateLevels_InsertionLossThenSourceThenEigen()
    {
        // Ankommend 70 dB; Dämpfung 10 dB → 60; Quelle 60 dB dazu → +3.01 dB;
        // Eigengeräusch 50 dB dazu → 10·log10(10^6.301 + 10^5) − 63.01 = +0.21 dB
        var c = new SoundComponent(Flat(10), Flat(60), Flat(50), 1);
        var s = SoundChain.ApplyComponent(Flat(70), c);

        Assert.Equal(s.LA_In_dBA - 10.0, s.LA_AfterIl_dBA, 9);
        Assert.Equal(3.0103, s.LA_AfterSource_dBA - s.LA_AfterIl_dBA, 3);
        Assert.Equal(0.2119, s.LA_Out_dBA - s.LA_AfterSource_dBA, 3);
        Assert.All(s.SpecAfterIl, v => Assert.Equal(60.0, v, 9));
    }

    [Fact]
    public void Count_FourEqualSources_AddSixDecibel()
    {
        var eine = SoundChain.Run(new[] { Source(60) });
        var vier = SoundChain.Run(new[] { Source(60, 4) });

        Assert.Equal(10.0 * Math.Log10(4), vier.EndLA_dBA - eine.EndLA_dBA, 9);
        Assert.All(vier.Steps[0].SrcApplied, v => Assert.Equal(60.0 + 10.0 * Math.Log10(4), v, 9));
    }

    [Fact]
    public void Count_DoesNotMultiplyTheInsertionLoss()
    {
        var c = new SoundComponent(Flat(10), null, null, 4);
        var s = SoundChain.ApplyComponent(Flat(70), c);

        Assert.All(s.SpecOut, v => Assert.Equal(60.0, v, 9));
    }

    [Fact]
    public void ComponentWithoutContribution_LeavesTheSpectrumAlone()
    {
        var s = SoundChain.ApplyComponent(Flat(55), new SoundComponent(null, null, null));

        Assert.Equal(s.SpecIn, s.SpecOut);
        Assert.All(s.IlApplied, v => Assert.Equal(0.0, v));
        Assert.All(s.SrcApplied, v => Assert.True(double.IsNegativeInfinity(v)));
        Assert.All(s.EigApplied, v => Assert.True(double.IsNegativeInfinity(v)));
    }

    [Fact]
    public void Calculation_DoesNotChangeTheInputs()
    {
        var eingang = Flat(70);
        var il = Flat(10);
        var lw = Flat(60);

        var s = SoundChain.ApplyComponent(eingang, new SoundComponent(il, lw, null, 3));

        Assert.Equal(Flat(70), eingang);
        Assert.Equal(Flat(10), il);
        Assert.Equal(Flat(60), lw);
        Assert.NotSame(eingang, s.SpecIn);
    }

    [Fact]
    public void ApplyDevice_IsTheSameCalculation()
    {
        var c = new SoundComponent(Flat(8), Flat(62), Flat(48), 2);

        Assert.Equal(
            SoundChain.ApplyComponent(Flat(70), c).SpecOut,
            SoundChain.ApplyDevice(Flat(70), c.InsertionLoss, c.SourceLw, c.EigenLw, c.Count));
    }

    // ── Vergleich mit dem Grenzwert des Anwenders ────────────────────────────

    [Theory]
    [InlineData(30.0, 0.0, SoundLimitStatus.None)]                         // kein Grenzwert eingetragen
    [InlineData(double.NegativeInfinity, 35.0, SoundLimitStatus.None)]     // kein Pegel
    [InlineData(31.9, 35.0, SoundLimitStatus.Ok)]
    [InlineData(32.0, 35.0, SoundLimitStatus.Ok)]                          // genau die Reserve
    [InlineData(32.1, 35.0, SoundLimitStatus.Tight)]
    [InlineData(35.0, 35.0, SoundLimitStatus.Tight)]                       // genau der Grenzwert
    [InlineData(35.1, 35.0, SoundLimitStatus.Exceeded)]
    public void Limit_IsComparedWithAReserve(double pegel, double grenzwert, SoundLimitStatus erwartet)
        => Assert.Equal(erwartet, SoundLimit.Evaluate(pegel, grenzwert));

    // ── Referenzraum ─────────────────────────────────────────────────────────

    [Fact]
    public void ReferenceRoom_IsTheSumOfItsSteps()
    {
        var lw = Flat(65);
        var raum = RoomAcoustics.ReferenceRoom(lw, 60, 0.15, 2, 0.16, 2.0, 2.0);

        var a = RoomAcoustics.AbsorptionFromVolume(60, 0.15);
        var lp = RoomAcoustics.SoundPressureFromPower(lw, 2, 0.16, 2.0, 2.0, a);

        Assert.Equal(a, raum.AbsorptionArea_m2);
        Assert.Equal(lp, raum.LpOctave);
        Assert.Equal(SoundMath.AWeightedTotal(lp), raum.Lp_A_dBA);
    }

    // ── Tab, Übersicht und Bericht zeigen dieselbe Rechnung ──────────────────

    private static void SetBands(DeviceViewModel dev, string prefix, double value)
    {
        foreach (var hz in SoundMath.OctaveHz)
            dev.Params[$"{prefix}{hz}"] = value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Zuluftstrang: Gerät 78 dB, danach ein Dämpfer mit 12 dB und 40 dB Eigengeräusch.</summary>
    private static SchemaViewModel SystemWithSourceAndDamper()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";

        var geraet = vm.GlobalSoundDevices.Single(d => d.Medium == Medium.Zuluft);
        SetBands(geraet, "lw_", 78);
        geraet.NotifyParamsChanged();

        vm.InsertSoundPresetCommand.Execute(
            SoundComponentPresets.All.First(p => p.Kind == SchallBeitragTyp.Daempfung));
        var daempfer = vm.ManualSoundDevices.Single();
        daempfer.SoundHasEigen = true;
        SetBands(daempfer, "il_", 12);
        SetBands(daempfer, "lwe_", 40);
        daempfer.NotifyParamsChanged();

        return vm;
    }

    [Fact]
    public void Tab_Overview_AndReport_ShowTheSameEndLevel()
    {
        var vm = SystemWithSourceAndDamper();

        // von Hand: 78 dB je Band, 12 dB gedämpft → 66 dB, dazu 40 dB Eigengeräusch
        var erwartet = SoundChain.Run(new[]
        {
            new SoundComponent(null, Flat(78), null),
            new SoundComponent(Flat(12), null, Flat(40)),
        });

        var bericht = vm.BuildSoundReportSnapshot().Media.Single(m => m.MediumCode == "ZUL");

        Assert.Equal(erwartet.EndLA_dBA, vm.SoundResultLA);
        Assert.Equal(erwartet.EndLA_dBA, bericht.LA_End_dBA);
        Assert.Equal(erwartet.EndLA_dBA.ToString("0.0"), vm.SoundLaZulText);
        Assert.InRange(vm.SoundResultLA, 72.9, 73.1);      // 78 + 6.99 − 12 = 72.99, Eigengeräusch +0.01
    }

    [Fact]
    public void Overview_AndLimitVerdict_FollowAValueChange()
    {
        // Eine reine Wertänderung baut die Zeilen nicht neu auf. Übersicht und Bewertung
        // müssen trotzdem nachgeführt werden, sonst zeigen sie den Stand vor der Eingabe.
        var vm = SystemWithSourceAndDamper();
        var imRaum = vm.RefRoomLpA;                     // der Grenzwert gilt für den Schalldruck im Raum
        vm.SoundGrenzwert = imRaum + 2;                 // weniger als 3 dB Reserve
        Assert.Equal("Knapp", vm.SoundGrenzwertStatus);

        var gemeldet = new List<string?>();
        vm.PropertyChanged += (_, e) => gemeldet.Add(e.PropertyName);

        var geraet = vm.GlobalSoundDevices.Single(d => d.Medium == Medium.Zuluft);
        SetBands(geraet, "lw_", 88);                    // 10 dB lauter, gleiche Zeilen
        geraet.NotifyParamsChanged();

        Assert.Equal(vm.SoundResultLA.ToString("0.0"), vm.SoundLaZulText);
        Assert.InRange(vm.SoundResultLA, 82.9, 83.1);
        Assert.Equal(imRaum + 10.0, vm.RefRoomLpA, 1);  // im Raum ebenfalls 10 dB lauter
        Assert.Equal("Überschritten", vm.SoundGrenzwertStatus);
        Assert.Contains(nameof(SchemaViewModel.SoundLaZulText), gemeldet);
        Assert.Contains(nameof(SchemaViewModel.SoundGrenzwertStatus), gemeldet);
        Assert.Contains(nameof(SchemaViewModel.SoundGrenzwertStatusColor), gemeldet);
    }

    [Fact]
    public void Tab_AndReport_ShowTheSameStepLevels()
    {
        var vm = SystemWithSourceAndDamper();
        var bericht = vm.BuildSoundReportSnapshot().Media.Single(m => m.MediumCode == "ZUL");

        Assert.Equal(vm.SoundSteps.Count, bericht.Steps.Count);
        for (int i = 0; i < vm.SoundSteps.Count; i++)
        {
            Assert.Equal(vm.SoundSteps[i].LA_In_dBA, bericht.Steps[i].LA_In_dBA);
            Assert.Equal(vm.SoundSteps[i].LA_Out_dBA, bericht.Steps[i].LA_Out_dBA);
        }
    }

    [Fact]
    public void Tab_DamperRows_ShowTheIntermediateLevelsOfTheCore()
    {
        var vm = SystemWithSourceAndDamper();

        var daempfung = vm.SoundRows.Single(r => r.Kind == SoundRowKind.Damper);
        var eigen = vm.SoundRows.Single(r => r.Kind == SoundRowKind.Eigen);
        var calc = daempfung.Step.Calc;

        Assert.Same(daempfung.Step, eigen.Step);
        Assert.Equal(SoundFormatting.FormatDbA(calc.LA_In_dBA), daempfung.LA_In_Text);
        Assert.Equal(SoundFormatting.FormatDbA(calc.LA_AfterIl_dBA), daempfung.LA_Out_Text);
        Assert.Equal(SoundFormatting.FormatDbA(calc.LA_AfterSource_dBA), eigen.LA_In_Text);
        Assert.Equal(SoundFormatting.FormatDbA(calc.LA_Out_dBA), eigen.LA_Out_Text);
        Assert.Equal(12.0, calc.LA_In_dBA - calc.LA_AfterIl_dBA, 9);
    }

    [Fact]
    public void Report_BandRows_ShowTheInputForOnePiece_NotTimesTheCount()
    {
        var vm = SystemWithSourceAndDamper();
        var geraet = vm.GlobalSoundDevices.Single(d => d.Medium == Medium.Zuluft);
        geraet.SoundCount = 2;

        var bericht = vm.BuildSoundReportSnapshot().Media.Single(m => m.MediumCode == "ZUL");
        var quelle = bericht.Bands.First(b => b.Kind == SoundRowKind.Source);

        Assert.Equal(2, quelle.Count);
        Assert.All(quelle.Values, v => Assert.Equal(78.0, v));
        // gerechnet wird mit zwei Stück: +3.01 dB auf der Quelle
        Assert.Equal(78.0 + 6.99 + 3.01, bericht.Steps[0].LA_Out_dBA, 1);
    }

    [Fact]
    public void ReferenceRoom_TabAndReport_ShowTheSameLevelAndVerdict()
    {
        var vm = SystemWithSourceAndDamper();
        vm.SoundGrenzwert = 60;

        var raum = vm.BuildSoundReportSnapshot().Room!;

        Assert.Equal(vm.RefRoomLpA, raum.Lp_A_dBA);
        Assert.Equal(vm.RefRoomStatus, raum.Status);
        Assert.NotEqual("", raum.Status);
    }

    [Theory]
    [InlineData(7.0, "OK", "Success")]             // Reserve zum Schalldruck im Raum [dB]
    [InlineData(3.5, "OK", "Success")]
    [InlineData(1.0, "Knapp", "Warn")]
    [InlineData(0.5, "Knapp", "Warn")]
    [InlineData(-3.0, "Überschritten", "Error")]
    public void Limit_TextAndColour_FollowTheCoreVerdict(double reserve, string text, string farbe)
    {
        var vm = SystemWithSourceAndDamper();
        vm.SoundGrenzwert = vm.RefRoomLpA + reserve;

        Assert.Equal(text, vm.SoundGrenzwertStatus);
        Assert.Equal(farbe, vm.SoundGrenzwertStatusColor);
    }

    [Fact]
    public void Limit_WithoutAValue_GivesNoVerdict()
    {
        var vm = SystemWithSourceAndDamper();
        vm.SoundGrenzwert = 0;

        Assert.Equal("", vm.SoundGrenzwertStatus);
        Assert.Equal("Neutral", vm.SoundGrenzwertStatusColor);
    }

    // ── Der Grenzwert gilt für den Schalldruck im Raum ──────────────────────

    [Fact]
    public void Limit_IsComparedWithTheSoundPressureInTheRoom_NotWithTheSoundPowerOfTheStrand()
    {
        // Schallleistung am Strangende 73 dB(A); im Raum kommt deutlich weniger an. Ein
        // Grenzwert dazwischen ist eingehalten – früher meldete die Kopfzeile «Überschritten»,
        // weil sie die Schallleistung dagegenhielt.
        var vm = SystemWithSourceAndDamper();
        Assert.True(vm.RefRoomLpA < vm.SoundResultLA - 5);

        vm.SoundGrenzwert = vm.RefRoomLpA + 4;

        Assert.True(vm.SoundResultLA > vm.SoundGrenzwert);
        Assert.Equal("OK", vm.SoundGrenzwertStatus);
        Assert.Equal(vm.RefRoomStatus, vm.SoundGrenzwertStatus);
        Assert.Equal(vm.RefRoomStatusColor, vm.SoundGrenzwertStatusColor);
    }

    [Theory]
    [InlineData("AUL")]
    [InlineData("ZUL")]
    [InlineData("ABL")]
    [InlineData("FOL")]
    public void RoomLevel_DoesNotDependOnTheStrandShownInTheTable(string angezeigt)
    {
        // Früher galt der Referenzraum für den Strang, der gerade angezeigt wurde: Nach dem
        // Öffnen eines Projekts war das die Aussenluft – ein Strang, der gar nicht im Raum mündet.
        var vm = SystemWithSourceAndDamper();
        var imRaum = vm.RefRoomLpA;
        vm.SoundGrenzwert = imRaum + 1;

        vm.SelectedSoundMedium = angezeigt;

        Assert.Equal(imRaum, vm.RefRoomLpA, 9);
        Assert.Equal("Knapp", vm.RefRoomStatus);
        Assert.Equal(imRaum, vm.BuildSoundReportSnapshot().Room!.Lp_A_dBA, 9);
    }

    [Fact]
    public void RoomLevel_AddsSupplyAndExtractStrand()
    {
        var vm = SystemWithSourceAndDamper();
        var nurZuluft = vm.RefRoomLpA;
        Assert.Equal(nurZuluft, vm.RefRoomLpA_Zul, 9);
        Assert.True(double.IsNegativeInfinity(vm.RefRoomLpA_Abl));

        // Abluftstrang gleich laut wie der Zuluftstrang: zusammen 3 dB mehr
        var abluft = vm.GlobalSoundDevices.Single(d => d.Medium == Medium.Abluft);
        SetBands(abluft, "lw_", 66);                    // 78 − 12 wie am Ende der Zuluft
        abluft.NotifyParamsChanged();

        Assert.Equal(nurZuluft, vm.RefRoomLpA_Zul, 9);
        Assert.Equal(nurZuluft, vm.RefRoomLpA_Abl, 1);
        Assert.Equal(nurZuluft + 3.0, vm.RefRoomLpA, 1);

        var bericht = vm.BuildSoundReportSnapshot().Room!;
        Assert.Equal("Zuluft + Abluft", bericht.StrangCode);
        Assert.Equal(vm.RefRoomLpA, bericht.Lp_A_dBA, 9);
        Assert.Equal(vm.RefRoomLpA_Zul, bericht.LpA_Zul_dBA, 9);
        Assert.Equal(vm.RefRoomLpA_Abl, bericht.LpA_Abl_dBA, 9);
    }

    [Fact]
    public void RoomLevel_OutdoorAndExhaustAirStrands_DoNotCount()
    {
        // Aussenluft und Fortluft münden im Freien, nicht im Raum
        var vm = SystemWithSourceAndDamper();
        var vorher = vm.RefRoomLpA;

        foreach (var medium in new[] { Medium.Aussenluft, Medium.Fortluft })
        {
            var geraet = vm.GlobalSoundDevices.Single(d => d.Medium == medium);
            SetBands(geraet, "lw_", 95);
            geraet.NotifyParamsChanged();
        }

        Assert.Equal(vorher, vm.RefRoomLpA, 9);
    }

    [Fact]
    public void RoomLevel_ExtractOnlyPlant_UsesTheExtractStrand()
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.NurAbluft));
        var abluft = vm.GlobalSoundDevices.Single(d => d.Medium == Medium.Abluft);
        SetBands(abluft, "lw_", 70);
        abluft.NotifyParamsChanged();

        Assert.False(double.IsNegativeInfinity(vm.RefRoomLpA));
        Assert.Equal(vm.RefRoomLpA_Abl, vm.RefRoomLpA, 9);
        Assert.Equal("Abluft", vm.BuildSoundReportSnapshot().Room!.StrangCode);
        Assert.DoesNotContain("Zuluft", vm.RefRoomStrangText);
    }

    [Theory]
    [InlineData("Volumen")]
    [InlineData("Abstand")]
    [InlineData("Durchmesser")]
    [InlineData("Absorption")]
    [InlineData("AbsorptionZuGross")]
    public void RoomLevel_MissingInput_IsNotCalculatedWithAHiddenSubstitute(string feld)
    {
        // Früher rechnete das Programm bei einer Eingabe 0 still mit einem Ersatzwert weiter
        // (z. B. Absorptionsgrad 0.05) und zeigte ein Ergebnis, das zur Eingabe nicht passte.
        var vm = SystemWithSourceAndDamper();
        vm.SoundGrenzwert = 20;
        Assert.Equal("", vm.RefRoomHinweis);

        switch (feld)
        {
            case "Volumen": vm.RefRoomVolume_m3 = 0; break;
            case "Abstand": vm.RefRoomDistance_m = 0; break;
            case "Durchmesser": vm.RefRoomOutletDiameter_mm = -1; break;
            case "Absorption": vm.RefRoomMeanAlpha = 0; break;
            default: vm.RefRoomMeanAlpha = 1.4; break;
        }

        Assert.True(double.IsNegativeInfinity(vm.RefRoomLpA));
        Assert.Equal("—", vm.RefRoomLpAText);
        Assert.Equal("", vm.RefRoomStatus);                // ohne Pegel keine Bewertung
        Assert.NotEqual("", vm.RefRoomHinweis);
        Assert.Null(vm.BuildSoundReportSnapshot().Room);
    }

    // ── Zusatzzeile aus- und wieder einschalten ─────────────────────────────

    [Fact]
    public void DamperRow_SwitchedOffAndOnAgain_StaysADamper()
    {
        // Früher wurde aus dem Dämpfer beim Wiedereinschalten eine Quelle: Die Dämpfung
        // fiel weg, der Pegel stieg um 12 dB, und nichts wies darauf hin.
        var vm = SystemWithSourceAndDamper();
        var daempfer = vm.ManualSoundDevices.Single();
        var mitDaempfer = vm.SoundResultLA;

        daempfer.IncludeSound = false;
        Assert.InRange(vm.SoundResultLA, mitDaempfer + 11.5, mitDaempfer + 12.5);   // ohne Dämpfer

        daempfer.IncludeSound = true;

        Assert.True(daempfer.SoundIsDamper);
        Assert.False(daempfer.SoundIsSource);
        Assert.Equal(SchallBeitragTyp.Daempfung, daempfer.SoundMode);
        Assert.Equal(mitDaempfer, vm.SoundResultLA, 9);
    }

    [Fact]
    public void SourceRow_SwitchedOffAndOnAgain_StaysASource()
    {
        var vm = SystemWithSourceAndDamper();
        var geraet = vm.GlobalSoundDevices.Single(d => d.Medium == Medium.Zuluft);
        var vorher = vm.SoundResultLA;

        geraet.IncludeSound = false;
        geraet.IncludeSound = true;

        Assert.True(geraet.SoundIsSource);
        Assert.False(geraet.SoundIsDamper);
        Assert.Equal(vorher, vm.SoundResultLA, 9);
    }

    [Fact]
    public void PlantUnitWithoutARole_BecomesASource_WhenSoundIsSwitchedOn()
    {
        var dev = new DeviceViewModel(7, Medium.Zuluft, "Gerät", 0, 0) { Typ = ApparatTyp.Geraet };
        dev.IncludeSound = false;
        dev.SoundIsSource = false;
        dev.SoundIsDamper = false;

        dev.IncludeSound = true;

        Assert.True(dev.SoundIsSource);
        Assert.False(dev.SoundIsDamper);
    }

    // ── Aufteilung der Schallleistung an Verzweigungen ──────────────────────

    [Theory]
    [InlineData(2, 3.0)]
    [InlineData(4, 6.0)]
    [InlineData(10, 10.0)]
    public void BranchPreset_TakesTenLogN_InEveryBand(int zweige, double erwartet)
    {
        var vorlage = SoundComponentPresets.All.Single(p => p.Name.StartsWith($"Aufteilung auf {zweige} "));

        Assert.Equal(SchallBeitragTyp.Daempfung, vorlage.Kind);
        Assert.Equal(SoundMath.OctaveHz.Length, vorlage.Octaves.Length);
        Assert.All(vorlage.Octaves, v => Assert.Equal(erwartet, v, 1));
        Assert.All(vorlage.Octaves, v => Assert.Equal(10.0 * Math.Log10(zweige), v, 1));
    }

    [Fact]
    public void BranchPreset_LowersTheRoomLevelByTheSplit()
    {
        // Ein Strang, der vier gleiche Räume versorgt: in jeden gelangt ein Viertel der Leistung
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        var geraet = vm.GlobalSoundDevices.Single(d => d.Medium == Medium.Zuluft);
        SetBands(geraet, "lw_", 70);
        geraet.NotifyParamsChanged();
        var ganzerStrang = vm.RefRoomLpA;

        vm.InsertSoundPresetCommand.Execute(
            SoundComponentPresets.All.Single(p => p.Name.StartsWith("Aufteilung auf 4 ")));

        Assert.Equal(ganzerStrang - 6.0, vm.RefRoomLpA, 1);
    }
}
