using Lueftungstool.Wpf.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Regeltechnik;

/// <summary>Leichtgewichtige Apparate-Angabe für die Regelkreis-Ableitung (WPF-frei).</summary>
public sealed record ApparatInfo(int DeviceId, ApparatTyp Typ, string Name);

/// <summary>
/// Leitet aus den vorhandenen Sequenz-Definitionen (<see cref="ControlConceptDefinition"/>) und der
/// Apparateliste die Regelkreise ab: Messgröße → Regler → Stellgrösse(n), inkl. Sequenz/Split-Range,
/// Kaskade und überlagerten Begrenzern. Reine Funktion, testbar.
/// </summary>
public static class RegelkreisBuilder
{
    public static IReadOnlyList<Regelkreis> Build(
        ControlConceptDefinition cc,
        IReadOnlyList<ApparatInfo> apparate)
    {
        var result = new List<Regelkreis>();

        var heater = apparate.FirstOrDefault(a => a.Typ == ApparatTyp.Lufterhitzer);
        var cooler = apparate.FirstOrDefault(a => a.Typ == ApparatTyp.Luftkuehler);
        var humidifier = apparate.FirstOrDefault(a => a.Typ == ApparatTyp.Befeuchter);
        var fans = apparate.Where(a => a.Typ == ApparatTyp.Ventilator).ToList();

        // ── Zulufttemperatur-Kreis (Sequenz/Split-Range über Kühler/WRG/Erhitzer) ──
        if (cc.HeaterSequence != null || cc.CoolerSequence != null || cc.WrgSequence != null)
            result.Add(BuildZulufttemperatur(cc, heater, cooler));

        // ── Feuchte-Kreis ──
        if (cc.HumidifierSequence != null && humidifier != null)
            result.Add(BuildFeuchte(cc.HumidifierSequence, humidifier));

        // ── Volumenstrom-/Lüftungskreis: bei variabler Führung (Bedarf/CO₂) ODER
        //    Druckregelung am Ventilator — ein druckgeregelter Ventilator ist ein
        //    Regelkreis (Druckfühler → FU) und muss im Overlay erscheinen. ──
        if (fans.Count > 0 && (cc.FanSequence != null || cc.Functions.DruckregelungEnabled))
            result.Add(BuildVolumenstrom(fans, cc.Functions.DruckregelungEnabled));

        // ── Überlagerte Begrenzer ──
        if ((cc.HeaterSequence?.FrostschutzEnabled ?? false)
            || (cc.SafetySequence?.FrostschutzEnabled ?? false)
            || (cc.WrgSequence?.FrostschutzIntegration ?? false))
        {
            result.Add(BuildFrostBegrenzer(cc, heater));
        }

        if ((cc.CoolerSequence?.TaupunktbegrenzungEnabled ?? false) && cooler != null)
            result.Add(BuildTaupunktBegrenzer(cc.CoolerSequence!, cooler));

        if ((cc.HumidifierSequence?.TaupunktueberwachungEnabled ?? false) && humidifier != null)
            result.Add(BuildMaxFeuchteBegrenzer(cc.HumidifierSequence!, humidifier));

        return result;
    }

    private static Regelkreis BuildZulufttemperatur(
        ControlConceptDefinition cc, ApparatInfo? heater, ApparatInfo? cooler)
    {
        var stell = new List<Stellglied>();

        // Kühlen liegt am unteren Reglerausgang (0..35 %).
        if (cc.CoolerSequence != null && cooler != null)
            stell.Add(new Stellglied { DeviceId = cooler.DeviceId, Label = "Kühler", SplitVon = 0, SplitBis = 35 });

        // Wärmequellen (WRG, Erhitzer) im oberen Bereich (50..100 %), Reihenfolge nach Priorität.
        bool wrgNachHeizer = cc.WrgSequence?.Prioritaet == WrgPrioritaet.NachHeizregister;
        var waerme = new List<(string Label, int? Dev, int Rank)>();
        if (cc.WrgSequence != null) waerme.Add(("WRG", null, wrgNachHeizer ? 30 : 20));
        if (cc.HeaterSequence != null && heater != null) waerme.Add(("Heizregister", heater.DeviceId, wrgNachHeizer ? 20 : 30));
        waerme = waerme.OrderBy(w => w.Rank).ToList();

        const double heatStart = 50;
        double span = (100 - heatStart) / Math.Max(1, waerme.Count);
        for (int i = 0; i < waerme.Count; i++)
        {
            stell.Add(new Stellglied
            {
                DeviceId = waerme[i].Dev,
                Label = waerme[i].Label,
                SplitVon = Math.Round(heatStart + i * span),
                SplitBis = Math.Round(heatStart + (i + 1) * span),
            });
        }

        // Reihenfolge entlang des Reglerausgangs vergeben.
        var ordered = stell.OrderBy(s => s.SplitVon).ToList();
        for (int i = 0; i < ordered.Count; i++)
            ordered[i] = new Stellglied
            {
                DeviceId = ordered[i].DeviceId, Label = ordered[i].Label,
                Reihenfolge = i + 1, SplitVon = ordered[i].SplitVon, SplitBis = ordered[i].SplitBis,
            };

        bool kaskade = (cc.HeaterSequence?.KaskadenregelungEnabled ?? false)
                       || (cc.CoolerSequence?.KaskadenregelungEnabled ?? false);

        var art = kaskade ? ReglerArt.Kaskade
                 : ordered.Count > 1 ? ReglerArt.Sequenz
                 : ReglerArt.Einzel;

        // Messgröße sitzt nach dem letzten temperaturbeeinflussenden Apparat.
        var downstreamDev = ordered.LastOrDefault(s => s.DeviceId != null)?.DeviceId ?? heater?.DeviceId ?? cooler?.DeviceId;

        double sollwert = cc.HeaterSequence?.SollwertZuluft_C ?? cc.CoolerSequence?.SollwertZuluft_C ?? 20.0;

        return new Regelkreis
        {
            Key = "Zulufttemperatur",
            Label = "Zulufttemperatur" + (kaskade ? " (Kaskade Raum→Zuluft)" : ""),
            Regelgroesse = Regelgroesse.Zulufttemperatur,
            ReglerArt = art,
            ReglerKuerzel = "TC",
            Messgroesse = new RegelkreisEndpoint
            {
                DeviceId = downstreamDev, Label = "Zulufttemperatur",
                Rolle = EndpointRolle.Messgroesse, SensorSubtype = SensorSubtype.Temperature,
            },
            KaskadeFuehrung = kaskade
                ? new RegelkreisEndpoint { Label = "Raumtemperatur", Rolle = EndpointRolle.Fuehrung, SensorSubtype = SensorSubtype.Temperature }
                : null,
            Stellglieder = ordered,
            DefaultSollwert = sollwert,
            SollwertEinheit = "°C",
        };
    }

    private static Regelkreis BuildFeuchte(HumidifierSequenceDefinition seq, ApparatInfo humidifier)
        => new()
        {
            Key = "Feuchte",
            Label = "Zuluftfeuchte",
            Regelgroesse = Regelgroesse.Feuchte,
            ReglerArt = ReglerArt.Einzel,
            ReglerKuerzel = "MC",
            Messgroesse = new RegelkreisEndpoint
            {
                DeviceId = humidifier.DeviceId, Label = "Zuluftfeuchte",
                Rolle = EndpointRolle.Messgroesse, SensorSubtype = SensorSubtype.Humidity,
            },
            Stellglieder = new[]
            {
                new Stellglied { DeviceId = humidifier.DeviceId, Label = "Befeuchter", Reihenfolge = 1, SplitVon = 0, SplitBis = 100 },
            },
            DefaultSollwert = Math.Round((seq.SollwertMin_Percent + seq.SollwertMax_Percent) / 2.0),
            SollwertEinheit = "%",
        };

    private static Regelkreis BuildVolumenstrom(IReadOnlyList<ApparatInfo> fans, bool druckgefuehrt)
    {
        var stell = fans.Select((f, i) => new Stellglied
        {
            DeviceId = f.DeviceId, Label = f.Name, Reihenfolge = i + 1, SplitVon = 0, SplitBis = 100,
        }).ToList();

        return new Regelkreis
        {
            Key = "Volumenstrom",
            Label = druckgefuehrt ? "Druckregelung Ventilator" : "Volumenstrom / Lüftung",
            Regelgroesse = Regelgroesse.Volumenstrom,
            ReglerArt = stell.Count > 1 ? ReglerArt.Sequenz : ReglerArt.Einzel,
            ReglerKuerzel = druckgefuehrt ? "PC" : "FC",
            Messgroesse = new RegelkreisEndpoint
            {
                Label = druckgefuehrt ? "Kanaldruckfühler" : "Führungsgrösse Lüftung",
                Rolle = EndpointRolle.Messgroesse,
            },
            Stellglieder = stell,
            SollwertEinheit = druckgefuehrt ? "Pa" : "m³/h",
        };
    }

    private static Regelkreis BuildFrostBegrenzer(ControlConceptDefinition cc, ApparatInfo? heater)
    {
        var stell = heater != null
            ? new[] { new Stellglied { DeviceId = heater.DeviceId, Label = "Heizventil (auf)", Reihenfolge = 1, SplitVon = 0, SplitBis = 100 } }
            : Array.Empty<Stellglied>();

        double grenz = cc.HeaterSequence?.FrostGrenzwert_C ?? cc.SafetySequence?.FrostGrenzwert_C ?? 5.0;

        return new Regelkreis
        {
            Key = "Frostschutz",
            Label = "Frostschutz (überlagert)",
            Regelgroesse = Regelgroesse.Frostschutz,
            ReglerArt = ReglerArt.Begrenzer,
            ReglerKuerzel = "TS",
            IstBegrenzer = true,
            Vorrang = 100,
            Messgroesse = new RegelkreisEndpoint
            {
                Label = "Frostschutz (Register/Fortluft)", Rolle = EndpointRolle.Messgroesse, SensorSubtype = SensorSubtype.Frost,
            },
            Stellglieder = stell,
            DefaultSollwert = grenz,
            SollwertEinheit = "°C",
        };
    }

    private static Regelkreis BuildTaupunktBegrenzer(CoolerSequenceDefinition seq, ApparatInfo cooler)
        => new()
        {
            Key = "Taupunkt",
            Label = "Taupunktbegrenzung (überlagert)",
            Regelgroesse = Regelgroesse.Taupunkt,
            ReglerArt = ReglerArt.Begrenzer,
            ReglerKuerzel = "TS",
            IstBegrenzer = true,
            Vorrang = 90,
            Messgroesse = new RegelkreisEndpoint
            {
                DeviceId = cooler.DeviceId, Label = "Taupunkt Zuluft",
                Rolle = EndpointRolle.Messgroesse, SensorSubtype = SensorSubtype.Temperature,
            },
            Stellglieder = new[]
            {
                new Stellglied { DeviceId = cooler.DeviceId, Label = "Kühlventil (begrenzen)", Reihenfolge = 1, SplitVon = 0, SplitBis = 100 },
            },
            DefaultSollwert = seq.TaupunktGrenzwert_C,
            SollwertEinheit = "°C",
        };

    private static Regelkreis BuildMaxFeuchteBegrenzer(HumidifierSequenceDefinition seq, ApparatInfo humidifier)
        => new()
        {
            Key = "MaxZuluftfeuchte",
            Label = "Max. Zuluftfeuchte (überlagert)",
            Regelgroesse = Regelgroesse.MaxZuluftfeuchte,
            ReglerArt = ReglerArt.Begrenzer,
            ReglerKuerzel = "MS",
            IstBegrenzer = true,
            Vorrang = 80,
            Messgroesse = new RegelkreisEndpoint
            {
                DeviceId = humidifier.DeviceId, Label = "Zuluftfeuchte max",
                Rolle = EndpointRolle.Messgroesse, SensorSubtype = SensorSubtype.Humidity,
            },
            Stellglieder = new[]
            {
                new Stellglied { DeviceId = humidifier.DeviceId, Label = "Befeuchter (begrenzen)", Reihenfolge = 1, SplitVon = 0, SplitBis = 100 },
            },
            DefaultSollwert = seq.MaxZuluftfeuchte_Percent,
            SollwertEinheit = "%",
        };
}
