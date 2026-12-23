using System.IO;
using System.Text.Json;
using Lueftungstool.Core.Loads;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Eigene Vorgaben des Anwenders: Richtgeschwindigkeiten, Luftraten je Raumluft-Stufe,
/// Grenzwerte der Behaglichkeit und Richtwert der Wärmerückgewinnung. Das Programm bringt
/// dafür keine Tabellen aus Regelwerken mit; der Anwender trägt seine Werte einmal ein,
/// sie bleiben im Benutzerprofil gespeichert. Alle Zahlen in diesen Tests sind frei erfunden.
/// </summary>
[Collection(EigeneVorgabenCollection.Name)]
public class VorgabenTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"vcalc-test-vorgaben-{Guid.NewGuid():N}.json");

    public VorgabenTests()
    {
        VorgabenStore.OverrideFilePath = _file;
        EigeneVorgaben.Zuruecksetzen();
    }

    public void Dispose()
    {
        EigeneVorgaben.Zuruecksetzen();
        VorgabenStore.OverrideFilePath = null;
        if (File.Exists(_file)) File.Delete(_file);
    }

    private static VorgabenDto MitStufen(params (double? bis, double? v)[] stufen) => new()
    {
        Richtgeschwindigkeiten = stufen
            .Select(s => new RichtgeschwindigkeitDto { BisVdot_m3h = s.bis, VMax_mps = s.v })
            .ToList(),
    };

    // ── Ablage ───────────────────────────────────────────────────────────────

    [Fact]
    public void Store_WithoutFile_IsTheStartState()
    {
        var dto = VorgabenStore.Load();

        Assert.Null(dto.Richtgeschwindigkeiten);     // null = Startwerte des Programms
        Assert.Empty(dto.Luftraten);
        Assert.Null(dto.Behaglichkeit.PpdMax_Pct);
        Assert.Null(dto.Wrg.UebrigeSysteme_Pct);
    }

    [Fact]
    public void Store_DamagedFile_IsTheStartState()
    {
        File.WriteAllText(_file, "{ das ist kein JSON");

        var dto = VorgabenStore.Load();

        Assert.Null(dto.Richtgeschwindigkeiten);
        Assert.Empty(dto.Luftraten);
    }

    [Fact]
    public void Store_FileWithMissingSections_StillLoads()
    {
        File.WriteAllText(_file, """{ "FileType": "Vorgaben", "Luftraten": null, "Behaglichkeit": null, "Wrg": null }""");

        var dto = VorgabenStore.Load();

        Assert.NotNull(dto.Luftraten);
        Assert.NotNull(dto.Behaglichkeit);
        Assert.NotNull(dto.Wrg);
    }

    [Fact]
    public void Store_SaveAndLoad_KeepsEveryValue()
    {
        var dto = MitStufen((800, 2.2), (null, 4.1));
        dto.Luftraten.Add(new LuftrateDto { Stufe = 2, JePerson_m3h = 22, JeFlaeche_m3hm2 = 1.5 });
        dto.Behaglichkeit.PpdMax_Pct = 12;
        dto.Behaglichkeit.PmvBetragMax = 0.6;
        dto.Behaglichkeit.ZugluftMax_Pct = 18;
        dto.Behaglichkeit.TemperaturgradientMax_Pct = 4;
        dto.Behaglichkeit.FussbodenMax_Pct = 9;
        dto.Behaglichkeit.StrahlungsasymmetrieMax_Pct = 6;
        dto.Wrg.Kreislaufverbund_Pct = 55;
        dto.Wrg.UebrigeSysteme_Pct = 60;

        VorgabenStore.Save(dto);
        var gelesen = VorgabenStore.Load();

        Assert.Equal(2, gelesen.Richtgeschwindigkeiten!.Count);
        Assert.Equal(800, gelesen.Richtgeschwindigkeiten[0].BisVdot_m3h);
        Assert.Equal(2.2, gelesen.Richtgeschwindigkeiten[0].VMax_mps);
        Assert.Null(gelesen.Richtgeschwindigkeiten[1].BisVdot_m3h);
        Assert.Equal(4.1, gelesen.Richtgeschwindigkeiten[1].VMax_mps);

        var rate = Assert.Single(gelesen.Luftraten);
        Assert.Equal(2, rate.Stufe);
        Assert.Equal(22, rate.JePerson_m3h);
        Assert.Equal(1.5, rate.JeFlaeche_m3hm2);

        Assert.Equal(12, gelesen.Behaglichkeit.PpdMax_Pct);
        Assert.Equal(0.6, gelesen.Behaglichkeit.PmvBetragMax);
        Assert.Equal(18, gelesen.Behaglichkeit.ZugluftMax_Pct);
        Assert.Equal(4, gelesen.Behaglichkeit.TemperaturgradientMax_Pct);
        Assert.Equal(9, gelesen.Behaglichkeit.FussbodenMax_Pct);
        Assert.Equal(6, gelesen.Behaglichkeit.StrahlungsasymmetrieMax_Pct);
        Assert.Equal(55, gelesen.Wrg.Kreislaufverbund_Pct);
        Assert.Equal(60, gelesen.Wrg.UebrigeSysteme_Pct);
    }

    [Fact]
    public void Store_EmptyVelocityList_IsKeptAsDeliberatelyEmpty()
    {
        VorgabenStore.Save(new VorgabenDto { Richtgeschwindigkeiten = new() });

        var gelesen = VorgabenStore.Load();

        Assert.NotNull(gelesen.Richtgeschwindigkeiten);   // leer ist nicht dasselbe wie «nie angepasst»
        Assert.Empty(gelesen.Richtgeschwindigkeiten!);
    }

    // ── Richtgeschwindigkeit ─────────────────────────────────────────────────

    [Fact]
    public void Velocity_WithoutOwnValues_UsesTheStartValues()
    {
        EigeneVorgaben.Anwenden(new VorgabenDto());

        Assert.Equal(DuctVelocityGuide.Startwerte, DuctVelocityGuide.Current);
        Assert.True(DuctPressureLoss.VelocityMaxMps(1000) > 0);
    }

    [Fact]
    public void Velocity_StartValues_RiseWithTheAirflow()
    {
        var start = DuctVelocityGuide.Startwerte;

        Assert.True(start.Count >= 3);
        for (var i = 1; i < start.Count; i++)
        {
            Assert.True(start[i].BisVdotM3h > start[i - 1].BisVdotM3h);
            Assert.True(start[i].VMaxMps >= start[i - 1].VMaxMps);
        }
        Assert.True(double.IsPositiveInfinity(start[^1].BisVdotM3h));   // letzte Stufe gilt für alles darüber
    }

    [Theory]
    [InlineData(100, 2.2)]
    [InlineData(800, 2.2)]      // die Grenze gehört zur unteren Stufe
    [InlineData(801, 3.3)]
    [InlineData(3000, 3.3)]
    [InlineData(3001, 4.1)]     // über der letzten Grenze: die Stufe ohne Grenze
    [InlineData(50000, 4.1)]
    public void Velocity_OwnSteps_AreUsed(double vdot, double erwartet)
    {
        EigeneVorgaben.Anwenden(MitStufen((800, 2.2), (3000, 3.3), (null, 4.1)));

        Assert.Equal(erwartet, DuctPressureLoss.VelocityMaxMps(vdot), 6);
    }

    [Fact]
    public void Velocity_StepsInAnyOrder_AreSortedByAirflow()
    {
        EigeneVorgaben.Anwenden(MitStufen((null, 4.1), (3000, 3.3), (800, 2.2)));

        Assert.Equal(2.2, DuctPressureLoss.VelocityMaxMps(500), 6);
        Assert.Equal(3.3, DuctPressureLoss.VelocityMaxMps(2000), 6);
        Assert.Equal(4.1, DuctPressureLoss.VelocityMaxMps(9000), 6);
    }

    [Fact]
    public void Velocity_WithoutOpenEndedStep_TheLastStepAppliesAbove()
    {
        EigeneVorgaben.Anwenden(MitStufen((800, 2.2), (3000, 3.3)));

        Assert.Equal(3.3, DuctPressureLoss.VelocityMaxMps(9000), 6);
    }

    [Fact]
    public void Velocity_RowsWithoutVelocity_AreIgnored()
    {
        EigeneVorgaben.Anwenden(MitStufen((800, null), (3000, 0), (5000, -2), (null, 4.1)));

        Assert.Equal(4.1, DuctPressureLoss.VelocityMaxMps(100), 6);
        Assert.Single(DuctVelocityGuide.Current);
    }

    [Fact]
    public void Velocity_EmptyList_MeansNoGuideValue()
    {
        EigeneVorgaben.Anwenden(new VorgabenDto { Richtgeschwindigkeiten = new() });

        Assert.Empty(DuctVelocityGuide.Current);
        Assert.Equal(0.0, DuctPressureLoss.VelocityMaxMps(1000));
    }

    [Fact]
    public void Velocity_NoGuideValue_NoWarningAndNoAutoSizing()
    {
        EigeneVorgaben.Anwenden(new VorgabenDto { Richtgeschwindigkeiten = new() });

        var vm = new DuctLossViewModel();
        vm.SupplySegments.Clear();
        // 3000 m³/h durch 200×200 mm → rund 21 m/s: ohne Richtwert gibt es trotzdem kein Urteil
        var seg = new DuctSegmentViewModel
        {
            VdotM3h = 3000, ItemType = DuctItemType.Kanal, WidthM = 0.2, HeightM = 0.2, LengthM = 5,
        };
        vm.SupplySegments.Add(seg);
        vm.RichtwerteNeuLesen();

        Assert.Null(seg.VelocityWarnung);
        Assert.False(vm.AutoSizeAllSupplyCommand.CanExecute(null));
        Assert.False(vm.AutoSizeSegmentCommand.CanExecute(seg));
    }

    [Fact]
    public void Velocity_OwnStep_DrivesWarningAndAutoSizing()
    {
        EigeneVorgaben.Anwenden(MitStufen((null, 2.0)));

        var vm = new DuctLossViewModel();
        vm.SupplySegments.Clear();
        // 1800 m³/h durch 500×400 mm → 2.5 m/s: über dem eigenen Richtwert von 2.0 m/s
        var seg = new DuctSegmentViewModel
        {
            VdotM3h = 1800, ItemType = DuctItemType.Kanal, WidthM = 0.5, HeightM = 0.4, LengthM = 5,
        };
        vm.SupplySegments.Add(seg);
        vm.RichtwerteNeuLesen();

        Assert.Contains("2.0 m/s", seg.VelocityWarnung);
        Assert.True(vm.AutoSizeAllSupplyCommand.CanExecute(null));

        vm.AutoSizeAllSupplyCommand.Execute(null);

        // Nach dem Dimensionieren liegt die Geschwindigkeit nicht mehr über dem Richtwert
        Assert.True(seg.VelocityMps <= 2.0 + 1e-9);
        Assert.Null(seg.VelocityWarnung);
    }

    [Fact]
    public void Velocity_ChangedGuideValue_IsAnnouncedToTheDuctNetwork()
    {
        var vm = new DuctLossViewModel();
        var gemeldet = 0;
        vm.RichtwerteGeaendert += (_, _) => gemeldet++;

        vm.RichtwerteNeuLesen();

        Assert.Equal(1, gemeldet);
    }

    // ── Luftraten je Stufe ───────────────────────────────────────────────────

    private static RoomRowViewModel RaumNachStufe(RoomAirQualityCategory stufe = RoomAirQualityCategory.Category2) => new()
    {
        Name = "Büro",
        Persons = 4,
        Area_m2 = 30,
        SizingMethod = AirflowSizingMethod.Stufe,
        AirQualityCategory = stufe,
    };

    [Fact]
    public void AirRates_WithoutOwnRates_RoomGetsNoAirflowAndSaysWhy()
    {
        var raum = RaumNachStufe();

        Assert.Equal(0.0, raum.V_AUL_hyg_0_m3h);
        Assert.Equal(0.0, raum.Qv_e_Hyg_m3h);
        Assert.Contains("Stufe 2", raum.LuftratenWarningText);
        Assert.Contains("Eigene Vorgaben", raum.LuftratenWarningText);
    }

    [Fact]
    public void AirRates_OwnRates_GiveTheRoomItsAirflow()
    {
        var dto = new VorgabenDto();
        dto.Luftraten.Add(new LuftrateDto { Stufe = 2, JePerson_m3h = 22, JeFlaeche_m3hm2 = 1.5 });
        EigeneVorgaben.Anwenden(dto);

        var raum = RaumNachStufe();

        // 4 Personen · 22 + 30 m² · 1.5 = 133 m³/h
        Assert.Equal(133.0, raum.V_AUL_hyg_0_m3h, 6);
        Assert.Equal("", raum.LuftratenWarningText);
    }

    [Fact]
    public void AirRates_OtherStageWithoutRates_StillWarns()
    {
        var dto = new VorgabenDto();
        dto.Luftraten.Add(new LuftrateDto { Stufe = 2, JePerson_m3h = 22, JeFlaeche_m3hm2 = 1.5 });
        EigeneVorgaben.Anwenden(dto);

        var raum = RaumNachStufe(RoomAirQualityCategory.Category4);

        Assert.Equal(0.0, raum.V_AUL_hyg_0_m3h);
        Assert.Contains("Stufe 4", raum.LuftratenWarningText);
    }

    [Fact]
    public void AirRates_ManualRoom_NeverWarns()
    {
        var raum = RaumNachStufe();
        raum.SizingMethod = AirflowSizingMethod.Manuell;

        Assert.Equal("", raum.LuftratenWarningText);
    }

    [Fact]
    public void AirRates_ChangedLater_RoomFollowsAfterRefresh()
    {
        var raum = RaumNachStufe();
        var gemeldet = new List<string?>();
        raum.PropertyChanged += (_, e) => gemeldet.Add(e.PropertyName);

        var dto = new VorgabenDto();
        dto.Luftraten.Add(new LuftrateDto { Stufe = 2, JePerson_m3h = 22, JeFlaeche_m3hm2 = 1.5 });
        EigeneVorgaben.Anwenden(dto);
        raum.RefreshLuftraten();

        Assert.Equal(133.0, raum.V_AUL_hyg_0_m3h, 6);
        Assert.Contains(nameof(RoomRowViewModel.LuftratenWarningText), gemeldet);
        Assert.Contains(nameof(RoomRowViewModel.Qv_m3h), gemeldet);
    }

    [Fact]
    public void AirRates_StageOutsideOneToFour_IsIgnored()
    {
        var dto = new VorgabenDto();
        dto.Luftraten.Add(new LuftrateDto { Stufe = 7, JePerson_m3h = 22, JeFlaeche_m3hm2 = 1.5 });
        dto.Luftraten.Add(new LuftrateDto { Stufe = 0, JePerson_m3h = 22, JeFlaeche_m3hm2 = 1.5 });

        EigeneVorgaben.Anwenden(dto);

        foreach (var stufe in Enum.GetValues<RoomAirQualityCategory>())
            Assert.False(HygienicAirflowParameters.IsDefined(stufe));
    }

    [Fact]
    public void AirRates_Missing_ShowUpInTheProjectCheck()
    {
        // Ein Projekt, dessen Räume nach Stufe bemessen, darf auf einem Rechner ohne hinterlegte
        // Luftraten nicht stillschweigend mit kleineren Luftmengen rechnen: die Projektprüfung meldet es.
        var rooms = new RoomsViewModel();
        rooms.Rooms.Clear();
        rooms.Rooms.Add(RaumNachStufe());
        var manuell = RaumNachStufe();
        manuell.Name = "Lager";
        manuell.SizingMethod = AirflowSizingMethod.Manuell;
        rooms.Rooms.Add(manuell);

        var daten = Lueftungstool.Wpf.Services.Pruefung.ProjektPruefDatenFactory.Build(
            Array.Empty<AnlageContentVm>(), rooms, new AnlagenInfoViewModel());
        var befunde = Lueftungstool.Wpf.Services.Pruefung.ProjektPruefungService.Build(daten);

        var befund = Assert.Single(befunde, b => b.Titel == "Luftraten für RLQ-Stufe fehlen");
        Assert.Contains("Büro", befund.Meldung);
        Assert.DoesNotContain("Lager", befund.Meldung);

        // Mit hinterlegten Luftraten verschwindet der Befund
        var dto = new VorgabenDto();
        dto.Luftraten.Add(new LuftrateDto { Stufe = 2, JePerson_m3h = 22, JeFlaeche_m3hm2 = 1.5 });
        EigeneVorgaben.Anwenden(dto);

        daten = Lueftungstool.Wpf.Services.Pruefung.ProjektPruefDatenFactory.Build(
            Array.Empty<AnlageContentVm>(), rooms, new AnlagenInfoViewModel());
        Assert.DoesNotContain(Lueftungstool.Wpf.Services.Pruefung.ProjektPruefungService.Build(daten),
            b => b.Titel == "Luftraten für RLQ-Stufe fehlen");
    }

    // ── Behaglichkeit und Wärmerückgewinnung ─────────────────────────────────

    [Fact]
    public void Comfort_WithoutOwnLimits_ThereAreNone()
    {
        Assert.False(EigeneVorgaben.Behaglichkeit.HatGrenzwerte);
    }

    [Fact]
    public void Comfort_OwnLimits_ReachTheCalculation()
    {
        var dto = new VorgabenDto();
        dto.Behaglichkeit.PpdMax_Pct = 12;
        dto.Behaglichkeit.PmvBetragMax = 0.6;
        dto.Behaglichkeit.ZugluftMax_Pct = 18;
        dto.Behaglichkeit.TemperaturgradientMax_Pct = 4;
        dto.Behaglichkeit.FussbodenMax_Pct = 9;
        dto.Behaglichkeit.StrahlungsasymmetrieMax_Pct = 6;
        EigeneVorgaben.Anwenden(dto);

        var g = EigeneVorgaben.Behaglichkeit;

        Assert.Equal(new ThermalComfortLimits(12, 0.6, 18, 4, 9, 6), g);

        // Das ViewModel des Reiters liest ohne weitere Angabe genau diese Grenzwerte
        var vm = new ThermalComfortViewModel();
        Assert.Contains("PPD ≤ 12 %", vm.GrenzwerteText);
        Assert.Contains("|PMV| ≤ 0.6", vm.GrenzwerteText);
    }

    [Fact]
    public void Wrg_WithoutOwnGuideValue_ThereIsNone()
    {
        Assert.Null(EigeneVorgaben.WrgRichtwert("Plattentauscher"));
        Assert.Null(EigeneVorgaben.WrgRichtwert("KVS"));
    }

    [Fact]
    public void Wrg_OwnGuideValue_DependsOnTheSystemType()
    {
        var dto = new VorgabenDto();
        dto.Wrg.Kreislaufverbund_Pct = 55;
        dto.Wrg.UebrigeSysteme_Pct = 60;
        EigeneVorgaben.Anwenden(dto);

        Assert.Equal(55, EigeneVorgaben.WrgRichtwert("KVS"));
        Assert.Equal(55, EigeneVorgaben.WrgRichtwert("Kreislaufverbundsystem"));
        Assert.Equal(60, EigeneVorgaben.WrgRichtwert("Plattentauscher"));
        Assert.Equal(60, EigeneVorgaben.WrgRichtwert(null));
    }

    [Fact]
    public void Wrg_ZeroOrNegative_CountsAsNoGuideValue()
    {
        var dto = new VorgabenDto();
        dto.Wrg.Kreislaufverbund_Pct = 0;
        dto.Wrg.UebrigeSysteme_Pct = -10;
        EigeneVorgaben.Anwenden(dto);

        Assert.Null(EigeneVorgaben.WrgRichtwert("KVS"));
        Assert.Null(EigeneVorgaben.WrgRichtwert("Plattentauscher"));
    }

    // ── Dialog-ViewModel ─────────────────────────────────────────────────────

    [Fact]
    public void Dialog_FirstOpen_ShowsTheStartValuesAndEmptyFields()
    {
        var vm = new VorgabenViewModel();

        Assert.Equal(DuctVelocityGuide.Startwerte.Count, vm.Richtgeschwindigkeiten.Count);
        Assert.Equal("", vm.Richtgeschwindigkeiten[^1].BisVdot);          // letzte Stufe: «darüber»
        Assert.Equal(4, vm.Luftraten.Count);
        Assert.All(vm.Luftraten, z => { Assert.Equal("", z.JePerson); Assert.Equal("", z.JeFlaeche); });
        Assert.Equal(new[] { "Stufe 1", "Stufe 2", "Stufe 3", "Stufe 4" }, vm.Luftraten.Select(z => z.Bezeichnung));
        Assert.Equal("", vm.PpdMax);
        Assert.Equal("", vm.PmvBetragMax);
        Assert.Equal("", vm.WrgUebrigeSysteme);
    }

    [Fact]
    public void Dialog_UnchangedStartValues_AreNotStoredAsOwnValues()
    {
        var vm = new VorgabenViewModel();

        Assert.Null(vm.ToDto().Richtgeschwindigkeiten);
    }

    [Fact]
    public void Dialog_ChangedStep_IsStoredAsOwnValue()
    {
        var vm = new VorgabenViewModel();
        vm.Richtgeschwindigkeiten[0].VMax = "2,1";      // Komma wie Punkt

        var stufen = vm.ToDto().Richtgeschwindigkeiten;

        Assert.NotNull(stufen);
        Assert.Equal(2.1, stufen![0].VMax_mps);
    }

    [Fact]
    public void Dialog_AddAndRemoveStep()
    {
        var vm = new VorgabenViewModel();
        var vorher = vm.Richtgeschwindigkeiten.Count;

        Assert.False(vm.StufeEntfernenCommand.CanExecute(null));    // nichts ausgewählt

        vm.StufeHinzufuegenCommand.Execute(null);

        Assert.Equal(vorher + 1, vm.Richtgeschwindigkeiten.Count);
        Assert.Same(vm.Richtgeschwindigkeiten[^1], vm.SelectedStufe);
        Assert.True(vm.StufeEntfernenCommand.CanExecute(null));

        vm.StufeEntfernenCommand.Execute(null);

        Assert.Equal(vorher, vm.Richtgeschwindigkeiten.Count);
    }

    [Fact]
    public void Dialog_EmptyRows_AreNotStored()
    {
        var vm = new VorgabenViewModel();
        vm.StufeHinzufuegenCommand.Execute(null);     // bleibt leer

        Assert.Null(vm.ToDto().Richtgeschwindigkeiten);   // weiterhin die unveränderten Startwerte
    }

    [Fact]
    public void Dialog_AllStepsRemoved_MeansNoGuideValue()
    {
        var vm = new VorgabenViewModel();
        while (vm.Richtgeschwindigkeiten.Count > 0)
        {
            vm.SelectedStufe = vm.Richtgeschwindigkeiten[0];
            vm.StufeEntfernenCommand.Execute(null);
        }

        var stufen = vm.ToDto().Richtgeschwindigkeiten;

        Assert.NotNull(stufen);
        Assert.Empty(stufen!);
    }

    [Fact]
    public void Dialog_RestoreStartValues()
    {
        var vm = new VorgabenViewModel();
        vm.Richtgeschwindigkeiten.Clear();

        vm.StartwerteWiederherstellenCommand.Execute(null);

        Assert.Equal(DuctVelocityGuide.Startwerte.Count, vm.Richtgeschwindigkeiten.Count);
        Assert.Null(vm.ToDto().Richtgeschwindigkeiten);
    }

    [Fact]
    public void Dialog_Save_WritesTheFileAndAppliesAtOnce()
    {
        var vm = new VorgabenViewModel();
        vm.Richtgeschwindigkeiten.Clear();
        vm.Richtgeschwindigkeiten.Add(new RichtgeschwindigkeitRow { BisVdot = "", VMax = "3,7" });
        vm.Luftraten[1].JePerson = "22";
        vm.Luftraten[1].JeFlaeche = "1,5";
        vm.PpdMax = "12";
        vm.WrgUebrigeSysteme = "60";

        vm.Speichern();

        // in Kraft
        Assert.Equal(3.7, DuctPressureLoss.VelocityMaxMps(4000), 6);
        Assert.Equal(22, HygienicAirflowParameters.GetPersonRate(RoomAirQualityCategory.Category2));
        Assert.Equal(1.5, HygienicAirflowParameters.GetAreaRate(RoomAirQualityCategory.Category2));
        Assert.Equal(12, EigeneVorgaben.Behaglichkeit.PpdMax_Pct);
        Assert.Equal(60, EigeneVorgaben.WrgRichtwert("Plattentauscher"));

        // gespeichert: ein neu geöffneter Dialog zeigt dieselben Werte
        Assert.True(File.Exists(_file));
        var neu = new VorgabenViewModel();
        var stufe = Assert.Single(neu.Richtgeschwindigkeiten);
        Assert.Equal("3.7", stufe.VMax);
        Assert.Equal("22", neu.Luftraten[1].JePerson);
        Assert.Equal("1.5", neu.Luftraten[1].JeFlaeche);
        Assert.Equal("", neu.Luftraten[0].JePerson);
        Assert.Equal("12", neu.PpdMax);
        Assert.Equal("60", neu.WrgUebrigeSysteme);
    }

    [Fact]
    public void Dialog_StagesWithoutAnyRate_AreNotStored()
    {
        var vm = new VorgabenViewModel();
        vm.Luftraten[2].JeFlaeche = "0,8";

        var raten = vm.ToDto().Luftraten;

        var rate = Assert.Single(raten);
        Assert.Equal(3, rate.Stufe);
        Assert.Null(rate.JePerson_m3h);
        Assert.Equal(0.8, rate.JeFlaeche_m3hm2);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-5")]
    public void Dialog_EmptyInvalidOrNonPositiveInput_MeansNoValue(string eingabe)
    {
        var vm = new VorgabenViewModel { PpdMax = eingabe, WrgKreislaufverbund = eingabe };
        vm.Luftraten[0].JePerson = eingabe;

        var dto = vm.ToDto();

        Assert.Null(dto.Behaglichkeit.PpdMax_Pct);
        Assert.Null(dto.Wrg.Kreislaufverbund_Pct);
        Assert.Empty(dto.Luftraten);
    }

    [Fact]
    public void Startup_LoadsTheStoredValues()
    {
        var dto = MitStufen((null, 3.7));
        dto.Luftraten.Add(new LuftrateDto { Stufe = 1, JePerson_m3h = 28 });
        VorgabenStore.Save(dto);

        EigeneVorgaben.Laden();

        Assert.Equal(3.7, DuctPressureLoss.VelocityMaxMps(100), 6);
        Assert.Equal(28, HygienicAirflowParameters.GetPersonRate(RoomAirQualityCategory.Category1));
    }

    // ── Dialog: Bindungen ────────────────────────────────────────────────────

    [Fact]
    public void DialogView_BindsOnlyToExistingProperties()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Lueftungstool.slnx")))
            dir = dir.Parent;
        Assert.NotNull(dir);

        var xaml = File.ReadAllText(Path.Combine(
            dir!.FullName, "Lueftungstool", "Lueftungstool.Wpf", "Dialogs", "VorgabenDialog.xaml"));

        var pfade = System.Text.RegularExpressions.Regex
            .Matches(xaml, @"\{Binding\s+(?:Path=)?([A-Za-z_][A-Za-z_0-9]*)")
            .Select(m => m.Groups[1].Value)
            .Distinct()
            .ToList();

        Assert.NotEmpty(pfade);

        // Jeder Pfad gehört zum Dialog-ViewModel oder zu einer seiner Zeilen
        var typen = new[]
        {
            typeof(VorgabenViewModel), typeof(RichtgeschwindigkeitRow), typeof(LuftrateRow), typeof(BkpTitelRow),
        };
        var fehlend = pfade.Where(p => typen.All(t => t.GetProperty(p) == null)).ToList();

        Assert.True(fehlend.Count == 0, "Bindungen ohne Eigenschaft: " + string.Join(", ", fehlend));
    }
}

/// <summary>
/// Die Bemessungsmethode «nach Stufe» steht in Projektdateien unter dem bisherigen Schlüssel;
/// bestehende Projekte und ältere Programmversionen lesen sie damit weiterhin.
/// </summary>
public class AirflowSizingMethodFileFormatTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    [Theory]
    [InlineData("\"ida\"", AirflowSizingMethod.Stufe)]
    [InlineData("\"Ida\"", AirflowSizingMethod.Stufe)]
    [InlineData("\"stufe\"", AirflowSizingMethod.Stufe)]
    [InlineData("\"manuell\"", AirflowSizingMethod.Manuell)]
    [InlineData("\"Manuell\"", AirflowSizingMethod.Manuell)]
    [InlineData("1", AirflowSizingMethod.Stufe)]
    [InlineData("0", AirflowSizingMethod.Manuell)]
    [InlineData("\"unbekannt\"", AirflowSizingMethod.Manuell)]
    public void Room_ReadsTheMethodFromOlderFiles(string wert, AirflowSizingMethod erwartet)
    {
        var raum = JsonSerializer.Deserialize<RoomDto>($$"""{ "sizingMethod": {{wert}} }""", Options);

        Assert.Equal(erwartet, raum!.SizingMethod);
    }

    [Theory]
    [InlineData(AirflowSizingMethod.Stufe, "\"sizingMethod\":\"ida\"")]
    [InlineData(AirflowSizingMethod.Manuell, "\"sizingMethod\":\"manuell\"")]
    public void Room_WritesTheMethodUnderTheEstablishedKey(AirflowSizingMethod methode, string erwartet)
    {
        var json = JsonSerializer.Serialize(new RoomDto { SizingMethod = methode }, Options);

        Assert.Contains(erwartet, json);
    }

    [Fact]
    public void Project_KeepsTheMethodAcrossSaveAndLoad()
    {
        var file = Path.Combine(Path.GetTempPath(), $"vcalc-test-methode-{Guid.NewGuid():N}.vcalc");
        try
        {
            var dto = new ProjectDto();
            dto.Rooms.Add(new RoomDto { RoomId = "a", Name = "Nach Stufe", SizingMethod = AirflowSizingMethod.Stufe });
            dto.Rooms.Add(new RoomDto { RoomId = "b", Name = "Manuell", SizingMethod = AirflowSizingMethod.Manuell });

            ProjectSerializer.Save(file, dto);
            var gelesen = ProjectSerializer.Load(file);

            Assert.Equal(AirflowSizingMethod.Stufe, gelesen.Rooms.Single(r => r.RoomId == "a").SizingMethod);
            Assert.Equal(AirflowSizingMethod.Manuell, gelesen.Rooms.Single(r => r.RoomId == "b").SizingMethod);
            Assert.Contains("\"sizingMethod\": \"ida\"", File.ReadAllText(file));
        }
        finally
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }
}
