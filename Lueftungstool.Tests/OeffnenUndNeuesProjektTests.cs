using System.Collections.ObjectModel;
using System.Linq;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Leitungsnetz;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>
/// Öffnen einer Projektdatei ändert keine Ergebnisse, und ein neues Projekt beginnt ohne die
/// Annahmen des vorherigen. Alle Zahlen sind frei erfunden.
/// </summary>
public class OeffnenUndNeuesProjektTests
{
    private static ObservableCollection<PersonendatenRowViewModel> Personendaten() => new()
    {
        new PersonendatenRowViewModel { Aktivitaet = "Büro", WaermelastSens_W = "120", Feuchtelast_gh = "80" },
    };

    private static RoomRowViewModel AusDatei(RoomDto dto)
    {
        var raum = new RoomRowViewModel();
        raum.ApplyDto(dto);
        return raum;
    }

    [Fact]
    public void Oeffnen_RaumMitGespeichertenPersonenwerten_BehaeltSie()
    {
        // Die Datei wurde mit anderen Personendaten gerechnet als auf diesem Rechner hinterlegt sind.
        var original = new RoomRowViewModel { Name = "Büro", Area_m2 = 30, Persons = 3, PersonenAktivitaet = "Büro" };
        original.ApplyPersonenAktivitaet(95, 60, null, applyPhiP: true, applyGP: true, applyNotiz: false);
        var dto = original.ToDto();
        Assert.True(RoomRowViewModel.HatHeutigeWerte(dto));

        var rooms = new RoomsViewModel();
        rooms.Rooms.Clear();
        rooms.BindPersonendaten(Personendaten());
        var geladen = AusDatei(dto);
        rooms.Rooms.Add(geladen);

        // So ruft das Öffnen den Abgleich auf: nur für Räume ohne gespeicherte Werte.
        rooms.ReapplyPersonendatenToRooms(System.Array.Empty<RoomRowViewModel>());

        Assert.Equal(95, geladen.PhiP_Wp);
        Assert.Equal(60, geladen.GP_ghp);
    }

    [Fact]
    public void Oeffnen_RaumAusAeltererDatei_HoltDieWerteAusDenPersonendaten()
    {
        var dto = new RoomDto { Name = "Büro", Area_m2 = 30, Persons = 3, PersonenAktivitaet = "Büro" };
        Assert.False(RoomRowViewModel.HatHeutigeWerte(dto));

        var rooms = new RoomsViewModel();
        rooms.Rooms.Clear();
        rooms.BindPersonendaten(Personendaten());
        var geladen = AusDatei(dto);
        var anderer = new RoomRowViewModel { Name = "Lager", PersonenAktivitaet = "Büro" };
        anderer.ApplyPersonenAktivitaet(95, 60, null, applyPhiP: true, applyGP: true, applyNotiz: false);
        rooms.Rooms.Add(geladen);
        rooms.Rooms.Add(anderer);

        rooms.ReapplyPersonendatenToRooms(new[] { geladen });

        Assert.Equal(120, geladen.PhiP_Wp);
        Assert.Equal(80, geladen.GP_ghp);
        Assert.Equal(95, anderer.PhiP_Wp);      // nicht genannt → unverändert
    }

    [Fact]
    public void NeuesProjekt_WirtschaftlichkeitBeginntMitStartwerten()
    {
        var vm = new WirtschaftlichkeitViewModel(() => System.Array.Empty<AnlageContentVm>())
        {
            StrompreisChfPerKwh = 0.41,
            WaermepreisChfPerKwh = 0.19,
            BetrachtungszeitraumJahre = 25,
            WrgMehrinvestitionChf = 48000,
        };

        vm.SetzeStartwerte();

        Assert.Equal(WirtschaftlichkeitViewModel.StartStrompreisChfPerKwh, vm.StrompreisChfPerKwh);
        Assert.Equal(WirtschaftlichkeitViewModel.StartWaermepreisChfPerKwh, vm.WaermepreisChfPerKwh);
        Assert.Equal(WirtschaftlichkeitViewModel.StartBetrachtungszeitraumJahre, vm.BetrachtungszeitraumJahre);
        Assert.Equal(0, vm.WrgMehrinvestitionChf);
    }
}

/// <summary>
/// Die Reiter «Thermische Behaglichkeit» und «WRG-Vergleich» gehören zum Projekt: Ihre Eingaben
/// stehen in der Projektdatei und beginnen in einem neuen Projekt mit den Startwerten.
/// </summary>
public class WerkzeugEingabenSpeichernTests
{
    private static ProjectDto DurchDieDatei(ProjectDto dto) => ProjectSerializer.FromJson(ProjectSerializer.ToJson(dto));

    [Fact]
    public void Behaglichkeit_JedesEingabefeldGibtEs()
    {
        Assert.Equal(36, ThermalComfortViewModel.Eingabefelder.Length);          // 18 je Fall
        Assert.Equal(36, ThermalComfortViewModel.Eingabefelder.Distinct().Count());
        foreach (var name in ThermalComfortViewModel.Eingabefelder)
        {
            var feld = typeof(ThermalComfortViewModel).GetProperty(name);
            Assert.True(feld is { CanRead: true, CanWrite: true }, name);
        }
    }

    [Fact]
    public void Behaglichkeit_EingabenUeberstehenSpeichernUndOeffnen()
    {
        var vm = new ThermalComfortViewModel
        {
            TA_Sommer = "27.5",
            VA_Sommer = "0.22",
            IsWarmCeiling_Sommer = true,
            TA_Winter = "21.5",
            R_Winter = "0.14",
            IsWarmWall_Winter = true,
        };
        vm.Recalculate();
        var pmvSommer = vm.Pmv_Sommer;

        var datei = DurchDieDatei(new ProjectDto { BehaglichkeitEingaben = vm.EingabenFuerDatei() });
        var geladen = new ThermalComfortViewModel();
        geladen.EingabenAusDatei(datei.BehaglichkeitEingaben);

        foreach (var name in ThermalComfortViewModel.Eingabefelder)
        {
            var feld = typeof(ThermalComfortViewModel).GetProperty(name)!;
            Assert.Equal(feld.GetValue(vm), feld.GetValue(geladen));
        }
        Assert.Equal(pmvSommer, geladen.Pmv_Sommer);      // nach dem Öffnen ist auch gerechnet
    }

    [Fact]
    public void Behaglichkeit_NeuesProjektUndAeltereDatei_BeginnenMitStartwerten()
    {
        var start = new ThermalComfortViewModel();
        var vm = new ThermalComfortViewModel { TA_Sommer = "31", IsWarmWall_Sommer = true };

        vm.SetzeStartwerte();

        Assert.Equal(start.TA_Sommer, vm.TA_Sommer);
        Assert.False(vm.IsWarmWall_Sommer);

        // Ältere Datei: kennt nur einen Teil der Felder → der Rest erhält den Startwert
        vm.TR_Winter = "17";
        vm.EingabenAusDatei(new System.Collections.Generic.Dictionary<string, string> { ["TA_Winter"] = "19" });

        Assert.Equal("19", vm.TA_Winter);
        Assert.Equal(start.TR_Winter, vm.TR_Winter);
    }

    [Fact]
    public void WrgVergleich_EingabenUeberstehenSpeichernUndOeffnen()
    {
        var vm = new WrgAnalysisViewModel
        {
            OutdoorTemp_C = "-9",
            ExhaustRh_Percent = "35",
            Altitude_m = "560",
        };
        vm.Scenarios.Clear();
        vm.Scenarios.Add(new WrgScenarioInputVm { Name = "Eigene Platte", SensibleEfficiency = "78", LatentEfficiency = "0", IsEnabled = true });
        vm.Scenarios.Add(new WrgScenarioInputVm { Name = "Eigenes Rad", SensibleEfficiency = "76", LatentEfficiency = "55", IsEnabled = false });

        var datei = DurchDieDatei(new ProjectDto { WrgVergleich = vm.ToDto() });
        var geladen = new WrgAnalysisViewModel();
        geladen.ApplyDto(datei.WrgVergleich);

        Assert.Equal("-9", geladen.OutdoorTemp_C);
        Assert.Equal("35", geladen.ExhaustRh_Percent);
        Assert.Equal("560", geladen.Altitude_m);
        Assert.Equal(2, geladen.Scenarios.Count);
        Assert.Equal("Eigenes Rad", geladen.Scenarios[1].Name);
        Assert.Equal("55", geladen.Scenarios[1].LatentEfficiency);
        Assert.False(geladen.Scenarios[1].IsEnabled);
        Assert.Single(geladen.Results);                    // gerechnet: nur das aktive Szenario
        Assert.Equal("Eigene Platte", geladen.Results[0].ScenarioName);
    }

    [Fact]
    public void WrgVergleich_GeladeneSzenarienRechnenBeiAenderungNeu()
    {
        var vm = new WrgAnalysisViewModel();
        vm.ApplyDto(new WrgVergleichDto
        {
            OutdoorTemp_C = "0", OutdoorRh_Percent = "50", ExhaustTemp_C = "22", ExhaustRh_Percent = "40",
            Altitude_m = "0", TargetRoomTemp_C = "20",
            Szenarien = { new WrgSzenarioDto { Name = "A", SensibleEfficiency = "50", LatentEfficiency = "0", IsEnabled = true } },
        });
        var vorher = vm.Results[0].SupplyTemp_C;

        vm.Scenarios[0].SensibleEfficiency = "80";

        Assert.NotEqual(vorher, vm.Results[0].SupplyTemp_C);
    }

    [Fact]
    public void WrgVergleich_NeuesProjektUndDateiOhneSzenarien_BeginnenMitStartwerten()
    {
        var start = new WrgAnalysisViewModel();
        var vm = new WrgAnalysisViewModel { OutdoorTemp_C = "-15", TargetRoomTemp_C = "24" };
        vm.Scenarios.Clear();
        vm.Scenarios.Add(new WrgScenarioInputVm { Name = "X" });

        vm.ApplyDto(null);

        Assert.Equal(start.OutdoorTemp_C, vm.OutdoorTemp_C);
        Assert.Equal(start.TargetRoomTemp_C, vm.TargetRoomTemp_C);
        Assert.Equal(start.Scenarios.Select(s => s.Name), vm.Scenarios.Select(s => s.Name));

        vm.ApplyDto(new WrgVergleichDto { OutdoorTemp_C = "-3" });

        Assert.Equal("-3", vm.OutdoorTemp_C);
        Assert.Equal(start.Scenarios.Count, vm.Scenarios.Count);
    }

    [Fact]
    public void AeltereDatei_OhneDieseAngaben_LaesstSichOeffnen()
    {
        var datei = ProjectSerializer.FromJson(ProjectSerializer.ToJson(new ProjectDto()));

        Assert.Null(datei.BehaglichkeitEingaben);
        Assert.Null(datei.WrgVergleich);
    }
}

/// <summary>
/// Weitere Eingaben, die zum Projekt gehören und in der Datei stehen müssen:
/// Kopfangaben des Wartungsdokuments und die Montagehöhe des Leitungsnetzes.
/// </summary>
public class WeitereEingabenSpeichernTests
{
    private static AnlageDto DurchDieDatei(AnlageDto anlage)
    {
        var dto = new ProjectDto();
        dto.Anlagen.Add(anlage);
        return ProjectSerializer.FromJson(ProjectSerializer.ToJson(dto)).Anlagen[0];
    }

    [Fact]
    public void Wartungsdokument_KopfangabenUeberstehenSpeichernUndOeffnen()
    {
        var vm = new MaintenanceDocumentViewModel();
        var anderesIntervall = vm.WartungsIntervallItems.First(i => i != vm.WartungsIntervall);
        vm.WartungsIntervallIsManual = true;
        vm.WartungsIntervall = anderesIntervall;
        vm.VerantwortlicheStelle = "Haustechnik Nord";
        vm.DatumRevisionsstand = "03.02.2020";

        var datei = DurchDieDatei(new AnlageDto { Name = "A", Wartungsdokument = vm.ToDto() });
        var geladen = new MaintenanceDocumentViewModel();
        geladen.ApplyDto(datei.Wartungsdokument);

        Assert.True(geladen.WartungsIntervallIsManual);
        Assert.Equal(anderesIntervall, geladen.WartungsIntervall);
        Assert.Equal("Haustechnik Nord", geladen.VerantwortlicheStelle);
        Assert.Equal("03.02.2020", geladen.DatumRevisionsstand);
    }

    [Fact]
    public void Wartungsdokument_OhneEigeneAngaben_GeltenVorschlagUndTagesdatum()
    {
        var vm = new MaintenanceDocumentViewModel();
        var heute = vm.DatumRevisionsstand;

        var dto = vm.ToDto();

        Assert.Null(dto.DatumRevisionsstand);      // Tagesdatum wird nicht festgeschrieben
        Assert.Null(dto.WartungsIntervall);        // Vorschlag wird nicht festgeschrieben
        Assert.False(dto.WartungsIntervallIsManual);

        var geladen = new MaintenanceDocumentViewModel { VerantwortlicheStelle = "alt", DatumRevisionsstand = "01.01.2000" };
        geladen.ApplyDto(DurchDieDatei(new AnlageDto { Name = "A", Wartungsdokument = dto }).Wartungsdokument);

        Assert.Equal(heute, geladen.DatumRevisionsstand);
        Assert.Equal("", geladen.VerantwortlicheStelle);
        Assert.False(geladen.WartungsIntervallIsManual);
        Assert.Equal(geladen.WartungsIntervallSuggested, geladen.WartungsIntervall);
    }

    [Fact]
    public void Wartungsdokument_AeltereDateiUndUnbekanntesIntervall_Startwerte()
    {
        var vm = new MaintenanceDocumentViewModel();

        vm.ApplyDto(null);
        Assert.False(vm.WartungsIntervallIsManual);

        vm.ApplyDto(new WartungsdokumentDto { WartungsIntervallIsManual = true, WartungsIntervall = "gibt es nicht" });

        Assert.False(vm.WartungsIntervallIsManual);
        Assert.Equal(vm.WartungsIntervallSuggested, vm.WartungsIntervall);
    }

    [Fact]
    public void Leitungsnetz_MontagehoeheUebersteht_SpeichernUndOeffnen()
    {
        var vm = new LeitungsnetzViewModel(null, null) { MontagehoeheM = 3.45 };

        var datei = DurchDieDatei(new AnlageDto { Name = "A", Leitungsnetz = vm.ToDto() });
        var geladen = new LeitungsnetzViewModel(null, null);
        geladen.ApplyDto(datei.Leitungsnetz);

        Assert.Equal(3.45, geladen.MontagehoeheM, 9);
    }

    [Fact]
    public void Leitungsnetz_AeltereDateiUndNeuesProjekt_Startwert()
    {
        var vm = new LeitungsnetzViewModel(null, null) { MontagehoeheM = 4.1 };

        vm.ApplyDto(new LeitungsnetzDto());        // ältere Datei: ohne Angabe
        Assert.Equal(LeitungsnetzViewModel.StartMontagehoeheM, vm.MontagehoeheM);

        vm.MontagehoeheM = 4.1;
        vm.ApplyDto(null);                         // neues Projekt
        Assert.Equal(LeitungsnetzViewModel.StartMontagehoeheM, vm.MontagehoeheM);
    }
}

/// <summary>Druckverlust-Zeilen aus älteren Projektdateien: frühere Materialbezeichnung.</summary>
public class MaterialbezeichnungUmstellungTests
{
    [Fact]
    public void ZeileMitFruehererBezeichnung_TraegtDieHeutige_BeiGleicherRauigkeit()
    {
        var zeile = new DuctSegmentViewModel { Material = "Spirorohr", RoughnessMm = 0.10 };

        Assert.Equal("Wickelfalzrohr", zeile.Material);

        zeile.RoughnessMm = 0.33;
        zeile.ApplyMaterialDefaultRoughness();
        Assert.Equal(0.10, zeile.RoughnessMm, 6);
    }

    [Fact]
    public void AuswahllisteDerMaterialien_KenntDieHeutigeBezeichnung()
    {
        var zeile = new DuctSegmentViewModel { Material = "Wickelfalzrohr" };

        Assert.Equal("Wickelfalzrohr", zeile.Material);
        Assert.Contains(Lueftungstool.Core.PressureLoss.DuctPressureLoss.Materials, m => m.Name == zeile.Material);
    }
}
