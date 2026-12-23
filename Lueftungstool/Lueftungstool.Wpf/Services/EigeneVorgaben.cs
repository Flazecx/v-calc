using Lueftungstool.Core.DuctNetwork;
using Lueftungstool.Core.Energy;
using Lueftungstool.Core.Loads;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Die auf diesem Rechner geltenden eigenen Vorgaben des Anwenders. Liest sie aus dem
/// <see cref="VorgabenStore"/> und gibt sie an die Rechenbibliothek weiter
/// (Richtgeschwindigkeiten, Luftraten je Stufe). Grenzwerte der Behaglichkeit und Richtwerte
/// der Wärmerückgewinnung holen sich die ViewModels von hier, ebenso die Rechenwerte für
/// Formstücke und Leitungsnetz.
/// </summary>
public static class EigeneVorgaben
{
    /// <summary>Aktuell geltende Vorgaben.</summary>
    public static VorgabenDto Aktuell { get; private set; } = new();

    /// <summary>Liest die gespeicherten Vorgaben und setzt sie in Kraft (Programmstart).</summary>
    public static void Laden() => Anwenden(VorgabenStore.Load());

    /// <summary>Setzt Vorgaben in Kraft, ohne sie zu speichern.</summary>
    public static void Anwenden(VorgabenDto? vorgaben)
    {
        var v = vorgaben ?? new VorgabenDto();
        Aktuell = v;

        // Richtgeschwindigkeiten: null = Startwerte des Programms, leere Liste = kein Richtwert
        DuctVelocityGuide.Set(v.Richtgeschwindigkeiten?
            .Where(s => s.VMax_mps is > 0)
            .Select(s => new VelocityStep(
                s.BisVdot_m3h is > 0 ? s.BisVdot_m3h.Value : double.PositiveInfinity,
                s.VMax_mps!.Value)));

        var raten = new Dictionary<RoomAirQualityCategory, HygienicAirflowParameters.Parameters>();
        foreach (var r in v.Luftraten ?? new())
        {
            if (r.Stufe is < 1 or > 4) continue;
            raten[(RoomAirQualityCategory)r.Stufe] =
                new HygienicAirflowParameters.Parameters(r.JePerson_m3h ?? 0.0, r.JeFlaeche_m3hm2 ?? 0.0);
        }
        HygienicAirflowParameters.Set(raten);

        // Titel der BKP-Kapitel: null = Vorschlag des Programms, leere Liste = keine Titel
        Lueftungstool.Core.Domain.Tender.TenderBkpTitles.Set(
            v.BkpTitel?.Select(t => (t.Code ?? "", t.Titel ?? "")));
    }

    /// <summary>Ausgangszustand ohne eigene Vorgaben (für Tests).</summary>
    public static void Zuruecksetzen() => Anwenden(null);

    /// <summary>Eigene Grenzwerte der thermischen Behaglichkeit.</summary>
    public static ThermalComfortLimits Behaglichkeit
    {
        get
        {
            var b = Aktuell.Behaglichkeit ?? new();
            return new ThermalComfortLimits(
                PpdMax_Pct: b.PpdMax_Pct,
                PmvAbsMax: b.PmvBetragMax,
                DrMax_Pct: b.ZugluftMax_Pct,
                PdTempGradientMax_Pct: b.TemperaturgradientMax_Pct,
                PdFloorMax_Pct: b.FussbodenMax_Pct,
                PdRadiantMax_Pct: b.StrahlungsasymmetrieMax_Pct);
        }
    }

    /// <summary>
    /// Rechenvorgaben des Leitungsnetzes für den genannten Luftzustand: eigene Werte des
    /// Anwenders, wo er welche eingetragen hat, sonst die Startwerte des Programms.
    /// </summary>
    public static DuctCalcOptions LeitungsnetzOptionen(double altitudeM, double airTempC)
    {
        var l = Aktuell.Leitungsnetz ?? new();
        var start = new DuctCalcOptions();
        return start with
        {
            AltitudeM = altitudeM,
            AirTempC = airTempC,
            ZetaBogen90 = NichtNegativ(l.ZetaBogen90) ?? start.ZetaBogen90,
            ZetaTAbzweig = NichtNegativ(l.ZetaTAbzweig) ?? start.ZetaTAbzweig,
            ZetaTDurchgang = NichtNegativ(l.ZetaTDurchgang) ?? start.ZetaTDurchgang,
            AuslassDpPa = NichtNegativ(l.AuslassDp_Pa) ?? start.AuslassDpPa,
            MaxRPaPerM = l.RMax_PaProM is > 0 && double.IsFinite(l.RMax_PaProM.Value)
                ? l.RMax_PaProM.Value
                : start.MaxRPaPerM,
        };
    }

    /// <summary>
    /// Formstücke der ζ-Hilfe mit ihren Startwerten; für Bogen und T-Stück gelten die eigenen
    /// Werte des Anwenders – dieselben, mit denen das Leitungsnetz rechnet.
    /// </summary>
    public static IReadOnlyList<ZetaStartwerte.Formstueck> Formstuecke()
    {
        var o = LeitungsnetzOptionen(0, 20);
        return ZetaStartwerte.Alle
            .Select(f => f.Name switch
            {
                ZetaStartwerte.NameRohrBogen90 => f with { Zeta = o.ZetaBogen90 },
                ZetaStartwerte.NameTStueckAbzweig => f with { Zeta = o.ZetaTAbzweig },
                ZetaStartwerte.NameTStueckDurchgang => f with { Zeta = o.ZetaTDurchgang },
                _ => f,
            })
            .ToList();
    }

    private static double? NichtNegativ(double? wert)
        => wert is >= 0 && double.IsFinite(wert.Value) ? wert : null;

    /// <summary>
    /// Eigener Richtwert für die Rückwärmzahl der genannten WRG-Bauart in %;
    /// null = keiner hinterlegt.
    /// </summary>
    public static double? WrgRichtwert(string? wrgType)
    {
        var w = Aktuell.Wrg ?? new();
        var wert = EnergyCalc.IsRunAroundCoil(wrgType) ? w.Kreislaufverbund_Pct : w.UebrigeSysteme_Pct;
        return wert is > 0 ? wert : null;
    }
}
