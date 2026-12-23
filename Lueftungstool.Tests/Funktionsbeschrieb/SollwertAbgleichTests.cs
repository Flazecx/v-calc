using System;
using System.Collections.Generic;
using System.Linq;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Models.Pruefung;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Services.Pruefung;
using Lueftungstool.Wpf.ViewModels;
using static Lueftungstool.Wpf.Services.Pruefung.ProjektPruefungService;

namespace Lueftungstool.Tests.Funktionsbeschrieb;

/// <summary>
/// Der Sollwert der Zulufttemperatur lässt sich in der Detailkarte des Apparats und im
/// Sequenz-Editor eintragen. Eine Eingabe an einer Stelle gilt für beide, und der Text des
/// Funktionsbeschriebs nennt den Sollwert der Sequenz – nicht einen festen Wert daneben.
/// </summary>
public class SollwertAbgleichTests
{
    private static AnlageContentVm AnlageMitErhitzer()
    {
        var anlage = new AnlageViewModel { Name = "Anlage 1" };
        var rooms = new RoomsViewModel();
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var (fd, maint, ibn) = factory.CreateModules();
        var tab = new AnlageContentVm(
            anlage, new SystemSizingViewModel(rooms), new TemperaturenViewModel(), fd, maint, ibn);

        MitErhitzer(tab.Schema);
        return tab;
    }

    private static void MitErhitzer(SchemaViewModel schema)
    {
        if (!schema.Devices.Any(d => d.Typ == ApparatTyp.Lufterhitzer))
            schema.Devices.Add(new DeviceViewModel(901, Medium.Zuluft, "Lufterhitzer", 600, 0)
            {
                Typ = ApparatTyp.Lufterhitzer, Width = 40, Height = 40,
            });
        schema.RebuildDerivedControlConcept();
        Assert.NotNull(schema.DerivedControlConcept.HeaterSequence);
    }

    private static string Regeltext(SchemaViewModel schema)
        => schema.GenerateFunktionsbeschriebBlocks().Single(b => b.SectionKey == "Heating").Content;

    [Fact]
    public void Detailkarte_Eingabe_GiltAuchFuerDieSequenz()
    {
        var tab = AnlageMitErhitzer();

        tab.FunctionalDescription.Options.SollZulufttemperaturHeizfall = "22,5";

        Assert.Equal(22.5, tab.Schema.HeaterSeqSollwert, 9);
        Assert.Equal(22.5, tab.Schema.DerivedControlConcept.HeaterSequence!.SollwertZuluft_C, 9);
        Assert.Equal("", tab.Schema.SollwertKonfliktText);
    }

    [Fact]
    public void Sequenz_Eingabe_StehtAuchInDerDetailkarte()
    {
        var tab = AnlageMitErhitzer();

        tab.Schema.HeaterSeqSollwert = 19;

        Assert.Equal("19", tab.FunctionalDescription.Options.SollZulufttemperaturHeizfall);
        Assert.Equal("", tab.Schema.SollwertKonfliktText);
    }

    [Fact]
    public void Regeltext_NenntDenSollwertDerSequenz_NichtDenFestenStartwert()
    {
        var tab = AnlageMitErhitzer();

        tab.Schema.HeaterSeqSollwert = 23;

        var text = Regeltext(tab.Schema);
        Assert.Contains($"Sollwert Zulufttemperatur Heizfall: {23.0:F1} °C", text);
        Assert.DoesNotContain($"{20.0:F1} °C", text);
    }

    [Fact]
    public void UnlesbareEingabe_AendertDieSequenzNicht()
    {
        var tab = AnlageMitErhitzer();
        var vorher = tab.Schema.HeaterSeqSollwert;

        tab.FunctionalDescription.Options.SollZulufttemperaturHeizfall = "nach Absprache";
        tab.FunctionalDescription.Options.SollZulufttemperaturHeizfall = "";

        Assert.Equal(vorher, tab.Schema.HeaterSeqSollwert, 9);
    }

    [Fact]
    public void NeueSequenz_BeginntMitDemWertDerDetailkarte()
    {
        // Der Sollwert steht schon in der Detailkarte, die Sequenz entsteht erst mit dem Erhitzer
        var schema = new SchemaViewModel
        {
            FunktionsbeschriebDetails = new FunctionalDescriptionOptions { SollZulufttemperaturHeizfall = "21" },
        };

        MitErhitzer(schema);

        Assert.Equal(21, schema.DerivedControlConcept.HeaterSequence!.SollwertZuluft_C, 9);
        Assert.Contains($"{21.0:F1} °C", Regeltext(schema));
    }

    [Fact]
    public void Widerspruch_AusAelttererProjektdatei_WirdBenannt()
    {
        // Gespeicherte Sequenz mit 20 °C, Detailkarte mit 22 °C – beide ohne Abgleich geladen
        var schema = new SchemaViewModel
        {
            FunktionsbeschriebDetails = new FunctionalDescriptionOptions { SollZulufttemperaturHeizfall = "22" },
        };
        if (!schema.Devices.Any(d => d.Typ == ApparatTyp.Lufterhitzer))
            schema.Devices.Add(new DeviceViewModel(901, Medium.Zuluft, "Lufterhitzer", 600, 0)
            {
                Typ = ApparatTyp.Lufterhitzer, Width = 40, Height = 40,
            });
        schema.RestoreControlConceptUserValues(new ControlConceptDefinition
        {
            HeaterSequence = new HeaterSequenceDefinition { SollwertZuluft_C = 20 },
        });

        Assert.Equal(20, schema.DerivedControlConcept.HeaterSequence!.SollwertZuluft_C, 9);
        Assert.Contains("Heizfall: Detailkarte 22 °C, Sequenz Lufterhitzer 20 °C", schema.SollwertKonfliktText);
    }

    [Fact]
    public void Projektpruefung_MeldetDenWiderspruch()
    {
        var anlage = new AnlagenPruefDaten(
            "A1", "Anlage 1", Array.Empty<KondensatEintrag>(), "", 0, double.NegativeInfinity,
            Array.Empty<MsrlEmpfehlung>(), "", false, "", false, "",
            SollwertKonflikt: "Heizfall: Detailkarte 22 °C, Sequenz Lufterhitzer 20 °C");
        var daten = new ProjektPruefDaten(
            new[] { anlage }, Array.Empty<RaumPruefDaten>(), 0, false, "", 0, false, "SB", "Ort");

        var eintrag = Assert.Single(ProjektPruefungService.Build(daten),
            e => e.Titel == "Sollwert widersprüchlich");

        Assert.Equal(PruefSeverity.Warnung, eintrag.Severity);
        Assert.Contains("Detailkarte 22 °C", eintrag.Meldung);
    }

    // ── Auslegungsdaten: Gesamtdruck und externer Anteil ────────────────────────

    [Fact]
    public void Auslegungsdaten_NennenGesamtdruckUndExternenAnteil()
    {
        var block = FunktionsbeschriebChapterBuilder.BuildAuslegung(
            supplyVdot_m3h: 3400, extractVdot_m3h: 3200, totalVdot_m3h: 0,
            wrgEnabled: true, wrgEpsT: "75",
            supplyPressure_Pa: 450, extractPressure_Pa: 380,
            o: null, supplyNetwork_Pa: 180, extractNetwork_Pa: 150);

        Assert.NotNull(block);
        Assert.Contains("Gesamtdruckverlust Zuluft: 450 Pa (davon extern, Leitungsnetz: 180 Pa)", block!.Content);
        Assert.Contains("Gesamtdruckverlust Abluft: 380 Pa (davon extern, Leitungsnetz: 150 Pa)", block.Content);
        Assert.Contains("WRG Rückwärmzahl: 75 %", block.Content);
        // Der Gesamtdruck ist nicht der externe Druckverlust
        Assert.DoesNotContain("Externer Druckverlust", block.Content);
    }

    [Fact]
    public void Auslegungsdaten_OhneAufteilung_NennenNurDenGesamtdruck()
    {
        var block = FunktionsbeschriebChapterBuilder.BuildAuslegung(
            3400, 3200, 0, wrgEnabled: false, wrgEpsT: null, 450, 380, null);

        Assert.Contains("Gesamtdruckverlust Zuluft: 450 Pa", block!.Content);
        Assert.DoesNotContain("davon extern", block.Content);
    }
}
