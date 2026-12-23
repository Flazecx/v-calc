using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lueftungstool.Core.Loads;

namespace Lueftungstool.Wpf.Persistence;

/// <summary>
/// Startwerte der Personendaten für den ersten Programmstart.
///
/// Die Werte stammen aus <b>keiner</b> Tabelle, sondern werden hier gerechnet: aus der
/// Wärmebilanz des Menschen (<see cref="PersonHeatBalance"/>) für frei gewählte
/// Aktivitätsstufen und frei gewählte Raumbedingungen. Sie sind ein Ausgangspunkt; der
/// Anwender ersetzt sie unter «Daten → Personendaten…» durch seine eigenen Werte.
/// </summary>
public static class DefaultPersonendaten
{
    /// <summary>Raumlufttemperatur der Startwerte [°C] – eigene Annahme.</summary>
    public const double RaumTemp_C = 24.0;

    /// <summary>Relative Raumluftfeuchte der Startwerte [%] – eigene Annahme.</summary>
    public const double RaumFeuchte_Pct = 50.0;

    /// <summary>Körperoberfläche der Startwerte [m²] – eigene Annahme.</summary>
    public const double Koerperoberflaeche_m2 = 1.8;

    /// <summary>Aktivitätsstufen der Startwerte: Bezeichnung, Aktivität [met], Bekleidung [clo] – eigene Wahl.</summary>
    public static readonly IReadOnlyList<(string Aktivitaet, double Met, double Clo)> Stufen = new[]
    {
        ("Sitzend, ruhig",     1.0, 1.0),
        ("Leichte Büroarbeit", 1.2, 1.0),
        ("Stehend, leicht",    1.5, 0.7),
        ("Mittlere Arbeit",    2.0, 0.5),
    };

    /// <summary>Baut den Satz «Standard».</summary>
    public static PersonendatenSetDto Build() => new()
    {
        Name = "Standard",
        Rows = Stufen.Select(s => Row(s.Aktivitaet, s.Met, s.Clo)).ToList(),
    };

    private static PersonendatenRowDto Row(string aktivitaet, double met, double clo)
    {
        var p = PersonHeatBalance.Calculate(met, RaumTemp_C, RaumFeuchte_Pct, Koerperoberflaeche_m2);

        // Auf ganze Zahlen runden; die sensible Abgabe als Rest, damit die Zeile in sich aufgeht
        double metabolisch = System.Math.Round(p.Metabolisch_W);
        double latent = System.Math.Round(p.Latent_W);

        return new PersonendatenRowDto
        {
            Aktivitaet = aktivitaet,
            WaermelastSens_W = Zahl(metabolisch - latent),
            Feuchtelast_gh = Zahl(System.Math.Round(p.Feuchte_gh)),
            Metabolisch_W = Zahl(metabolisch),
            CloWert = clo.ToString("0.0", CultureInfo.InvariantCulture),
            Bemerkung = string.Format(CultureInfo.InvariantCulture,
                "Startwert, gerechnet aus der Wärmebilanz: {0:0.0} met, {1:0} °C, {2:0} % r. F.",
                met, RaumTemp_C, RaumFeuchte_Pct),
        };
    }

    private static string Zahl(double v) => v.ToString("0", CultureInfo.InvariantCulture);
}
