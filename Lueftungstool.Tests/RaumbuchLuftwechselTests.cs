using System;
using System.IO;
using System.Linq;
using Lueftungstool.Core.Loads;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Models.Pruefung;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Services.Pruefung;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Reporting;
using static Lueftungstool.Wpf.Services.Pruefung.ProjektPruefungService;

namespace Lueftungstool.Tests;

/// <summary>
/// Raumbuch: Die Luftwechsel-Vorgabe rechnet mit, eine Kopie rechnet wie ihr Original, der Export
/// trägt die Werte, mit denen gerechnet wird, und der Bericht einer Anlage nennt ihre Räume.
/// </summary>
public class RaumbuchLuftwechselTests
{
    private static RoomRowViewModel Raum(double flaeche = 20, int personen = 0, double volumen = 60)
        => new()
        {
            Name = "Raum",
            SizingMethod = AirflowSizingMethod.Manuell,
            Area_m2 = flaeche,
            Persons = personen,
            RoomVolume_m3 = volumen,
            VdotPerPerson_m3h = 0,
            VdotPerArea_m3h = 0,
        };

    // ── Luftwechsel-Vorgabe ─────────────────────────────────────────────────────

    [Fact]
    public void Luftwechsel_OhneVorgabe_KeinBeitrag()
    {
        var r = Raum();

        Assert.Equal(0.0, r.Qv_e_Ach_m3h);
        Assert.Equal(0.0, r.Qv_m3h);
    }

    [Fact]
    public void Luftwechsel_Vorgabe_BestimmtDieLuftmenge()
    {
        // WC: 14 m³ Raumvolumen, 8-facher Luftwechsel → 112 m³/h, gerundet 120 m³/h
        var r = Raum(flaeche: 5, volumen: 14);
        r.Ach_1h = 8;

        Assert.Equal(112.0, r.Qv_e_Ach_m3h, 9);
        Assert.Equal(112.0, r.QvProv_m3h, 9);
        Assert.Equal(120.0, r.Qv_m3h, 9);
        Assert.Equal(120.0 / 14.0, r.Luftwechsel_1h, 9);
        Assert.Contains("V̇,Luftwechsel = 112", r.QvProv_TooltipText);
    }

    [Fact]
    public void Luftwechsel_GroessererAnsatzBleibtMassgebend()
    {
        // 10 Personen × 30 m³/h = 300 m³/h schlagen 2 1/h × 60 m³ = 120 m³/h
        var r = Raum(personen: 10);
        r.VdotPerPerson_m3h = 30;
        r.Ach_1h = 2;

        Assert.Equal(300.0, r.QvProv_m3h, 9);
        Assert.Equal(5.0, r.Luftwechsel_1h, 9);        // ergibt sich: 300 ÷ 60
    }

    [Fact]
    public void Luftwechsel_OhneRaumvolumen_WirktNichtUndWirdGemeldet()
    {
        var r = Raum(volumen: 0);
        r.Ach_1h = 4;

        Assert.Equal(0.0, r.Qv_e_Ach_m3h);
        Assert.Contains("ohne Raumvolumen", r.LuftwechselHinweisText);
    }

    [Fact]
    public void Luftwechsel_AenderungMeldetDieLuftmenge()
    {
        var r = Raum();
        var geaendert = new System.Collections.Generic.List<string?>();
        r.PropertyChanged += (_, e) => geaendert.Add(e.PropertyName);

        r.Ach_1h = 3;
        Assert.Contains(nameof(RoomRowViewModel.Qv_m3h), geaendert);

        geaendert.Clear();
        r.RoomVolume_m3 = 90;
        Assert.Contains(nameof(RoomRowViewModel.Qv_m3h), geaendert);
        Assert.Equal(270.0, r.Qv_m3h, 9);
    }

    [Fact]
    public void Luftwechsel_UeberstehtSpeichernUndOeffnen()
    {
        var r = Raum(flaeche: 5, volumen: 14);
        r.Ach_1h = 8;

        var kopie = new RoomRowViewModel();
        kopie.ApplyDto(r.ToDto());

        Assert.Equal(8.0, kopie.Ach_1h);
        Assert.Equal(r.Qv_m3h, kopie.Qv_m3h, 9);
    }

    // ── Duplizieren ─────────────────────────────────────────────────────────────

    [Fact]
    public void Duplizieren_KopieRechnetWieDasOriginal()
    {
        var vm = new RoomsViewModel();
        vm.Rooms.Clear();
        var original = vm.QuickAddRoom("Labor");
        original.SizingMethod = AirflowSizingMethod.Manuell;
        original.Area_m2 = 40;
        original.Persons = 6;
        original.RoomVolume_m3 = 120;
        original.Ach_1h = 6;
        original.VdotPerPerson_m3h = 36;
        original.VdotPerArea_m3h = 3;
        original.AirQualityCategory = RoomAirQualityCategory.Category1;
        original.VentilationEffectiveness = 0.8;
        original.OutdoorAirFraction = 0.7;
        original.PressureOffsetAirflow_m3h = -50;
        original.Notiz = "Unterdruck halten";
        original.DeltaX_gkg = 2.5;
        vm.SelectedRoom = original;

        vm.DuplicateSelectedRoomCommand.Execute(null);

        var kopie = vm.Rooms.Single(r => r.Name == "Labor (Kopie)");
        Assert.NotEqual(original.RoomId, kopie.RoomId);
        Assert.Equal(original.Qv_m3h, kopie.Qv_m3h, 9);
        Assert.Equal(original.Ach_1h, kopie.Ach_1h);
        Assert.Equal(original.AirQualityCategory, kopie.AirQualityCategory);
        Assert.Equal(original.VentilationEffectiveness, kopie.VentilationEffectiveness);
        Assert.Equal(original.OutdoorAirFraction, kopie.OutdoorAirFraction);
        Assert.Equal(original.PressureOffsetAirflow_m3h, kopie.PressureOffsetAirflow_m3h);
        Assert.Equal(original.DeltaX_gkg, kopie.DeltaX_gkg);
        Assert.Equal(original.Notiz, kopie.Notiz);
        Assert.Equal(original.OverrideVdotPerPerson, kopie.OverrideVdotPerPerson);
        Assert.Equal(original.PhiP_Wp, kopie.PhiP_Wp);
        Assert.Equal(original.OverridePhiP, kopie.OverridePhiP);
    }

    // ── Export ──────────────────────────────────────────────────────────────────

    [Fact]
    public void CsvExport_TraegtDieGerechnetenWerte()
    {
        var r = Raum(flaeche: 5, volumen: 14);
        r.Name = "WC";
        r.Ach_1h = 8;
        r.DeltaT_SupIda_K = 4;

        var pfad = Path.Combine(Path.GetTempPath(), $"vcalc-raumbuch-{Guid.NewGuid():N}.csv");
        try
        {
            new ExcelExportService().ExportRaumbuchCsv(pfad, new[] { r });
            var zeilen = File.ReadAllLines(pfad);

            var kopf = zeilen[0].TrimStart('\uFEFF').Split(';');
            var werte = zeilen[1].Split(';');
            Assert.Equal(kopf.Length, werte.Length);

            string Wert(string spalte) => werte[Array.IndexOf(kopf, spalte)];
            Assert.Equal("8", Wert("Luftwechsel-Vorgabe [1/h]"));
            Assert.Equal("4", Wert("ΔT [K]"));                      // die ΔT, mit der gerechnet wird
            Assert.Equal("120", Wert("V̇ gewählt [m³/h]"));
            Assert.Equal($"{120.0 / 14.0:0.##}", Wert("Luftwechsel [1/h]"));
        }
        finally
        {
            File.Delete(pfad);
        }
    }

    // ── Bericht: Raumbuch je Anlage ─────────────────────────────────────────────

    private static AnlageContentVm Anlage(RoomsViewModel rooms)
    {
        var anlage = new AnlageViewModel { Name = "Anlage 1" };
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var (fd, maint, ibn) = factory.CreateModules();
        return new AnlageContentVm(anlage, new SystemSizingViewModel(rooms), new TemperaturenViewModel(), fd, maint, ibn);
    }

    [Fact]
    public void Bericht_Raumbuch_NenntNurDieRaeumeDerAnlage()
    {
        var rooms = new RoomsViewModel();
        rooms.Rooms.Clear();
        var a = rooms.QuickAddRoom("Büro A");
        var b = rooms.QuickAddRoom("Büro B");
        var c = rooms.QuickAddRoom("Lager");
        var anlage = Anlage(rooms);
        anlage.Anlage.RoomAssignments.Add(new RoomAssignmentViewModel(a, isAssigned: true));
        anlage.Anlage.RoomAssignments.Add(new RoomAssignmentViewModel(b, isAssigned: true));
        anlage.Anlage.RoomAssignments.Add(new RoomAssignmentViewModel(c, isAssigned: false));

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), rooms);

        Assert.Equal(new[] { "Büro A", "Büro B" }, ctx.RoomBook.Rows.Select(r => r.Name));
        Assert.Equal(a.Qv_m3h + b.Qv_m3h, ctx.RoomBook.Total_qV_Rounded10_m3h, 9);
        Assert.Contains("2 von 3", ctx.RoomBook.Hinweis);
    }

    [Fact]
    public void Bericht_Raumbuch_OhneZuordnung_AlleRaeumeMitHinweis()
    {
        var rooms = new RoomsViewModel();
        rooms.Rooms.Clear();
        rooms.QuickAddRoom("Büro A");
        rooms.QuickAddRoom("Büro B");
        var anlage = Anlage(rooms);

        var ctx = ReportContextFactory.CreateForAnlage(anlage, new AnlagenInfoViewModel(), rooms);

        Assert.Equal(2, ctx.RoomBook.Rows.Count);
        Assert.Contains("keine Räume zugeordnet", ctx.RoomBook.Hinweis);
    }

    [Fact]
    public void Bericht_Raumbuch_NenntDenMassgebendenLuftwechsel()
    {
        var r = Raum(flaeche: 5, volumen: 14);
        r.Ach_1h = 8;

        Assert.Equal("Luftwechsel-Vorgabe massgebend: 8 1/h × 14 m³ = 112 m³/h", ReportContextFactory.RaumBemerkung(r));
        Assert.Equal("", ReportContextFactory.RaumBemerkung(Raum()));
    }

    // ── Projektprüfung ──────────────────────────────────────────────────────────

    private static ProjektPruefDaten Daten(params RaumPruefDaten[] raeume)
        => new(Array.Empty<AnlagenPruefDaten>(), raeume, 0, false, "", 0, false, "SB", "Ort");

    [Fact]
    public void Projektpruefung_LuftwechselOhneVolumen_Warnung()
    {
        var daten = Daten(new RaumPruefDaten("WC", "WC", 5, 1, RoomVolume_m3: 0, Ach_1h: 8));

        var eintrag = Assert.Single(ProjektPruefungService.Build(daten),
            e => e.Titel.StartsWith("Luftwechsel-Vorgabe ohne Raumvolumen"));
        Assert.Equal(PruefSeverity.Warnung, eintrag.Severity);
    }

    [Fact]
    public void Projektpruefung_VolumenPasstNichtZurFlaeche_Hinweis()
    {
        // 150 m² mit 60 m³ ergeben 0.4 m Raumhöhe
        var daten = Daten(
            new RaumPruefDaten("Halle", "Lager", 150, 1, RoomVolume_m3: 60),
            new RaumPruefDaten("Büro", "Büro", 20, 1, RoomVolume_m3: 56));

        var eintrag = Assert.Single(ProjektPruefungService.Build(daten),
            e => e.Titel.StartsWith("Raumvolumen passt nicht zur Fläche"));
        Assert.Contains("Halle", eintrag.Meldung);
        Assert.DoesNotContain("Büro", eintrag.Meldung);
    }
}

/// <summary>
/// Bemessung nach RLQ-Stufe: Spalten und Bericht zeigen die Raten und Anteile, mit denen gerechnet
/// wird – nicht die am Raum stehengebliebenen Handwerte. Alle Zahlen sind frei erfunden.
/// </summary>
[Collection(EigeneVorgabenCollection.Name)]
public class RaumbuchStufenAnzeigeTests : IDisposable
{
    public RaumbuchStufenAnzeigeTests()
        => HygienicAirflowParameters.Set(new System.Collections.Generic.Dictionary<RoomAirQualityCategory, HygienicAirflowParameters.Parameters>
        {
            [RoomAirQualityCategory.Category2] = new(q_p: 25, q_B: 1.5),
        });

    public void Dispose() => HygienicAirflowParameters.Reset();

    // ── Export ──────────────────────────────────────────────────────────────────

    private static System.Collections.Generic.Dictionary<string, string> CsvZeile(RoomRowViewModel r)
    {
        var pfad = Path.Combine(Path.GetTempPath(), $"vcalc-raumbuch-{Guid.NewGuid():N}.csv");
        try
        {
            new ExcelExportService().ExportRaumbuchCsv(pfad, new[] { r });
            var zeilen = File.ReadAllLines(pfad);
            var kopf = zeilen[0].TrimStart('\uFEFF').Split(';');
            var werte = zeilen[1].Split(';');
            Assert.Equal(kopf.Length, werte.Length);
            return kopf.Zip(werte, (k, w) => (k, w)).ToDictionary(p => p.k, p => p.w.Replace(',', '.'));
        }
        finally
        {
            File.Delete(pfad);
        }
    }

    [Fact]
    public void Export_NachStufe_TraegtDieRatenDerStufe()
    {
        var r = Raum(AirflowSizingMethod.Stufe);
        var zeile = CsvZeile(r);

        Assert.Equal("2", zeile["RLQ-Stufe"]);
        Assert.Equal("25", zeile["V̇/Person [m³/h]"]);            // Rate der Stufe, nicht der Handwert 36
        Assert.Equal("1.5", zeile["V̇/Fläche [m³/(h·m²)]"]);      // Rate der Stufe, nicht der Handwert 3
        Assert.Equal(r.Qv_m3h.ToString("0"), zeile["V̇ gewählt [m³/h]"]);
    }

    [Fact]
    public void Export_Manuell_TraegtDieHandwerteUndKeineStufe()
    {
        var r = Raum(AirflowSizingMethod.Manuell);
        var zeile = CsvZeile(r);

        Assert.Equal("", zeile["RLQ-Stufe"]);                     // bei «Manuell» gilt keine Stufe
        Assert.Equal("36", zeile["V̇/Person [m³/h]"]);
        Assert.Equal("3", zeile["V̇/Fläche [m³/(h·m²)]"]);
        Assert.Equal(r.Qv_m3h.ToString("0"), zeile["V̇ gewählt [m³/h]"]);
    }

    private static RoomRowViewModel Raum(AirflowSizingMethod methode)
        => new()
        {
            Name = "Büro",
            Area_m2 = 40,
            Persons = 4,
            AirQualityCategory = RoomAirQualityCategory.Category2,
            SizingMethod = methode,
            VdotPerPerson_m3h = 36,
            VdotPerArea_m3h = 3,
        };

    [Fact]
    public void NachStufe_SpaltenZeigenDieRatenDerStufe()
    {
        var r = Raum(AirflowSizingMethod.Stufe);

        Assert.Equal(1.5, r.RateJeFlaecheAnzeige);
        Assert.Equal(25, r.RateJePersonAnzeige);
        Assert.Equal(60, r.Qv_e_ANR_m3h, 9);       // 40 m² × 1.5
        Assert.Equal(100, r.Qv_e_P_P_m3h, 9);      // 4 × 25
        Assert.Equal(160, r.Qv_e_Hyg_m3h, 9);      // nach Stufe: Summe der beiden Anteile
        Assert.Contains("1.5", r.Qv_e_ANR_TooltipText.Replace(',', '.'));
    }

    [Fact]
    public void NachStufe_EingabeInDerGesperrtenSpalteAendertNichts()
    {
        var r = Raum(AirflowSizingMethod.Stufe);

        r.RateJeFlaecheAnzeige = 9;
        r.RateJePersonAnzeige = 99;

        Assert.Equal(3, r.VdotPerArea_m3h);        // der Handwert bleibt für «Manuell» erhalten
        Assert.Equal(36, r.VdotPerPerson_m3h);
        Assert.Equal(160, r.Qv_e_Hyg_m3h, 9);
    }

    [Fact]
    public void Manuell_SpaltenZeigenUndSchreibenDieHandwerte()
    {
        var r = Raum(AirflowSizingMethod.Manuell);

        Assert.Equal(3, r.RateJeFlaecheAnzeige);
        Assert.Equal(36, r.RateJePersonAnzeige);
        Assert.Equal(144, r.Qv_e_Hyg_m3h, 9);      // grösserer Wert: 4 × 36 gegen 40 × 3

        r.RateJeFlaecheAnzeige = 5;

        Assert.Equal(5, r.VdotPerArea_m3h);
        Assert.True(r.OverrideVdotPerArea);
        Assert.Equal(200, r.Qv_e_Hyg_m3h, 9);
    }

    [Fact]
    public void WechselDerMethode_MeldetDieSpalten()
    {
        var r = Raum(AirflowSizingMethod.Manuell);
        var geaendert = new System.Collections.Generic.List<string?>();
        r.PropertyChanged += (_, e) => geaendert.Add(e.PropertyName);

        r.SizingMethod = AirflowSizingMethod.Stufe;

        Assert.Contains(nameof(RoomRowViewModel.RateJeFlaecheAnzeige), geaendert);
        Assert.Contains(nameof(RoomRowViewModel.Qv_e_ANR_m3h), geaendert);
    }

    [Fact]
    public void NachStufe_LueftungseffektivitaetUndAussenluftanteil_VergroessernDieZuluft()
    {
        var r = Raum(AirflowSizingMethod.Stufe);          // Bedarf der Stufe: 160 m³/h

        r.VentilationEffectiveness = 0.8;
        Assert.Equal(200, r.Qv_e_Hyg_m3h, 9);             // 160 / 0.8

        r.AussenluftanteilProzent = 50;
        Assert.Equal(0.5, r.OutdoorAirFraction, 9);
        Assert.Equal(400, r.Qv_e_Hyg_m3h, 9);             // 200 / 0.5

        var text = r.HygieneKorrekturText.Replace(',', '.');
        Assert.Contains("Bedarf 160", text);
        Assert.Contains("÷ 0.8", text);
        Assert.Contains("÷ 0.5", text);
        Assert.Contains("400 m³/h Zuluft", text);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.5)]
    [InlineData(2.5)]
    [InlineData(double.NaN)]
    public void UnmoeglicheLueftungseffektivitaet_WirdNichtUebernommen(double eingabe)
    {
        var r = Raum(AirflowSizingMethod.Stufe);
        r.VentilationEffectiveness = 0.9;

        r.VentilationEffectiveness = eingabe;

        Assert.Equal(0.9, r.VentilationEffectiveness);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-10.0)]
    [InlineData(150.0)]
    [InlineData(double.NaN)]
    public void UnmoeglicherAussenluftanteil_WirdNichtUebernommen(double prozent)
    {
        var r = Raum(AirflowSizingMethod.Stufe);
        r.AussenluftanteilProzent = 60;

        r.AussenluftanteilProzent = prozent;

        Assert.Equal(60, r.AussenluftanteilProzent, 9);
    }

    [Fact]
    public void UnmoeglicheWerteAusEinerDatei_GeltenAlsEins()
    {
        var r = new RoomRowViewModel();
        r.ApplyDto(new Lueftungstool.Wpf.Persistence.RoomDto { Name = "R", VentilationEffectiveness = 0, OutdoorAirFraction = 7 });

        Assert.Equal(1.0, r.VentilationEffectiveness);
        Assert.Equal(1.0, r.OutdoorAirFraction);
    }

    [Fact]
    public void Manuell_KorrekturenWirkenNicht_UndDasStehtDa()
    {
        var r = Raum(AirflowSizingMethod.Manuell);

        r.VentilationEffectiveness = 0.5;

        Assert.Equal(144, r.Qv_e_Hyg_m3h, 9);
        Assert.Contains("nur bei Bemessung nach RLQ-Stufe", r.HygieneKorrekturText);
    }

    [Fact]
    public void Bericht_ManuellerRaum_OhneStufeUndMitSeinemHygienewert()
    {
        var rooms = new RoomsViewModel();
        rooms.Rooms.Clear();
        rooms.Rooms.Add(Raum(AirflowSizingMethod.Manuell));
        rooms.Rooms.Add(Raum(AirflowSizingMethod.Stufe));
        var anlage = new AnlageViewModel { Name = "Anlage 1" };
        var (fd, maint, ibn) = new AnlageModuleFactory(new AnlagenInfoViewModel()).CreateModules();
        var inhalt = new AnlageContentVm(anlage, new SystemSizingViewModel(rooms), new TemperaturenViewModel(), fd, maint, ibn);

        var ctx = ReportContextFactory.CreateForAnlage(inhalt, new AnlagenInfoViewModel(), rooms);

        var manuell = ctx.RoomBook.Rows[0];
        Assert.False(manuell.NachStufe);
        Assert.Equal(144, manuell.V_ZUL_hyg_m3h, 9);
        Assert.Equal(144, manuell.V_AUL_hyg_m3h, 9);

        var stufe = ctx.RoomBook.Rows[1];
        Assert.True(stufe.NachStufe);
        Assert.Equal(160, stufe.V_ZUL_hyg_m3h, 9);
        Assert.Equal(60, stufe.qV_e_ANR_m3h, 9);
        Assert.Equal(100, stufe.qV_e_P_m3h, 9);
    }
}

/// <summary>
/// Projektübersicht im Bericht: Bei mehreren Anlagen steht jede Anlage mit ihrem Volumenstrom da –
/// nicht nur die erste unter der Überschrift des Projekts.
/// </summary>
public class ProjektuebersichtVolumenstromTests
{
    private static ReportContext Kontext(double zul, double abl, bool hatZul = true, bool hatAbl = true)
    {
        var rooms = new RoomsViewModel();
        var anlage = new AnlageViewModel { Name = "Anlage" };
        var (fd, maint, ibn) = new AnlageModuleFactory(new AnlagenInfoViewModel()).CreateModules();
        var inhalt = new AnlageContentVm(anlage, new SystemSizingViewModel(rooms), new TemperaturenViewModel(), fd, maint, ibn);
        var ctx = ReportContextFactory.CreateForAnlage(inhalt, new AnlagenInfoViewModel(), rooms);
        return ctx with
        {
            Volumenstrom_m3h = zul, SupplyVdot_m3h = zul, ExtractVdot_m3h = abl,
            HasSupplyAir = hatZul, HasExhaustAir = hatAbl,
        };
    }

    [Fact]
    public void EineAnlage_GleicheLuftseiten_EinWert()
    {
        var zeilen = MigraDocReportComposer.ProjektVolumenstromZeilen(new[] { (Kontext(2400, 2400), "Anlage 1") });

        var zeile = Assert.Single(zeilen);
        Assert.Equal("2400 m³/h", zeile.Wert);
    }

    [Fact]
    public void EineAnlage_UngleicheLuftseiten_BeideWerte()
        => Assert.Equal("Zuluft 2400 m³/h · Abluft 2100 m³/h", MigraDocReportComposer.VolumenstromText(Kontext(2400, 2100)));

    [Fact]
    public void NurEineLuftseite_NenntNurDiese()
    {
        Assert.Equal("Zuluft 900 m³/h", MigraDocReportComposer.VolumenstromText(Kontext(900, 0, hatAbl: false)));
        Assert.Equal("Abluft 700 m³/h", MigraDocReportComposer.VolumenstromText(Kontext(700, 700, hatZul: false)));
    }

    [Fact]
    public void MehrereAnlagen_JedeAnlageUndDieSumme()
    {
        var zeilen = MigraDocReportComposer.ProjektVolumenstromZeilen(new[]
        {
            (Kontext(2400, 2100), "Büro"),
            (Kontext(900, 0, hatAbl: false), "Lager"),
            (Kontext(600, 600), "Küche"),
        });

        Assert.Equal(4, zeilen.Count);
        Assert.Equal(("Volumenstrom Büro", "Zuluft 2400 m³/h · Abluft 2100 m³/h"), zeilen[0]);
        Assert.Equal(("Volumenstrom Lager", "Zuluft 900 m³/h"), zeilen[1]);
        Assert.Equal(("Volumenstrom Küche", "600 m³/h"), zeilen[2]);
        Assert.Equal(("Summe der aufgeführten Anlagen", "Zuluft 3900 m³/h · Abluft 2700 m³/h"), zeilen[3]);
    }
}
