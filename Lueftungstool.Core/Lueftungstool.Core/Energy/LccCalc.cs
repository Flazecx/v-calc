using System.Collections.Generic;

namespace Lueftungstool.Core.Energy;

/// <summary>
/// Ergebnis der Wirtschaftlichkeits-/Lebenszykluskosten-Berechnung (alle Beträge in CHF).
/// </summary>
/// <param name="VentilatorStromkostenChfPerA">Jährliche Stromkosten der Ventilatoren.</param>
/// <param name="WrgEinsparungChfPerA">Jährliche Heizkosten-Einsparung durch die WRG.</param>
/// <param name="NettonutzenChfPerA">
/// Jährlicher Nettonutzen der WRG: Heizkosten-Einsparung abzüglich der Stromkosten, die ihr
/// Druckverlust an den Ventilatoren verursacht. Kann negativ sein.
/// </param>
/// <param name="AmortisationJahre">
/// Amortisationszeit der WRG-Mehrinvestition aus dem Nettonutzen; null ohne Mehrinvestition
/// oder wenn die WRG nichts einspart.
/// </param>
/// <param name="LccSummeChf">
/// Netto-Lebenszykluskosten über den Betrachtungszeitraum:
/// (Stromkosten − WRG-Einsparung) × Jahre + WRG-Mehrinvestition. Niedriger = wirtschaftlicher.
/// </param>
public sealed record LccResult(
    double VentilatorStromkostenChfPerA,
    double WrgEinsparungChfPerA,
    double NettonutzenChfPerA,
    double? AmortisationJahre,
    double LccSummeChf,
    // Stromkosten für den Druckverlust der WRG (in den Ventilator-Stromkosten enthalten)
    double WrgStromkostenChfPerA = 0);

/// <summary>
/// Reine Wirtschaftlichkeits-/LCC-Berechnung auf Basis der Energiekennzahlen (<see cref="EnergyReport"/>)
/// und nutzerseitiger Preise/Parameter. Keine eingebetteten Norm-/Preisdaten — alle Preise sind Eingaben.
/// </summary>
public static class LccCalc
{
    /// <summary>Berechnet die Wirtschaftlichkeitskennzahlen für eine Anlage.</summary>
    public static LccResult Compute(
        double fanEnergyKWhPerA,
        double heatingEnergySavedKWhPerA,
        double strompreisChfPerKwh,
        double waermepreisChfPerKwh,
        double wrgMehrinvestitionChf,
        int betrachtungszeitraumJahre,
        double wrgFanEnergyKWhPerA = 0)
    {
        var fan = Max0(fanEnergyKWhPerA);
        var saved = Max0(heatingEnergySavedKWhPerA);
        var strom = Max0(strompreisChfPerKwh);
        var waerme = Max0(waermepreisChfPerKwh);
        var invest = Max0(wrgMehrinvestitionChf);
        var jahre = betrachtungszeitraumJahre < 0 ? 0 : betrachtungszeitraumJahre;

        var stromkosten = fan * strom;
        var einsparung = saved * waerme;

        // Die WRG spart Heizkosten und kostet Ventilatorstrom für ihren Druckverlust
        // (höchstens der ganze Ventilatorstrom).
        var stromWrg = System.Math.Min(Max0(wrgFanEnergyKWhPerA), fan) * strom;
        var netto = einsparung - stromWrg;

        double? amortisation = invest > 0 && netto > 0
            ? invest / netto
            : null;

        var lccSumme = (stromkosten - einsparung) * jahre + invest;

        return new LccResult(
            VentilatorStromkostenChfPerA: stromkosten,
            WrgEinsparungChfPerA: einsparung,
            NettonutzenChfPerA: netto,
            AmortisationJahre: amortisation,
            LccSummeChf: lccSumme,
            WrgStromkostenChfPerA: stromWrg);
    }

    /// <summary>
    /// Summiert mehrere Anlagen-Ergebnisse zu einer Projekt-Gesamtbewertung (additive Beträge).
    /// Die Gesamt-Amortisation ist bei mehreren Anlagen mehrdeutig und bleibt null (das ViewModel
    /// kann sie bei Bedarf aus Gesamt-Mehrinvestition / Gesamt-Einsparung berechnen).
    /// </summary>
    public static LccResult Sum(IEnumerable<LccResult> results)
    {
        double strom = 0, einsparung = 0, netto = 0, lcc = 0, stromWrg = 0;
        foreach (var r in results)
        {
            strom += r.VentilatorStromkostenChfPerA;
            einsparung += r.WrgEinsparungChfPerA;
            netto += r.NettonutzenChfPerA;
            lcc += r.LccSummeChf;
            stromWrg += r.WrgStromkostenChfPerA;
        }

        return new LccResult(strom, einsparung, netto, null, lcc, stromWrg);
    }

    private static double Max0(double v) => v > 0 ? v : 0;
}
