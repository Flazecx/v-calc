using System.Collections.Generic;
using System.Linq;
using Lueftungstool.Core.Loads;

namespace Lueftungstool.Wpf.Persistence;

/// <summary>
/// Eingebauter Standard-Nutzungs-Katalog mit branchenüblichen Default-Auslegungswerten.
///
/// Wichtig: Diese Werte stammen aus <b>keiner</b> Norm und aus keinem Herstellerkatalog,
/// sondern sind frei gewählte, plausible Startwerte. Der Nutzer
/// kann sie in den Stammdaten jederzeit anpassen.
///
/// Die Personenwerte (ΦP, gP) sind nicht eingetippt, sondern gerechnet: aus der Wärmebilanz des
/// Menschen (<see cref="PersonHeatBalance"/>) für eine je Nutzung frei gewählte Aktivitätsstufe und
/// dieselben Raumbedingungen wie die Startwerte der Personendaten (<see cref="DefaultPersonendaten"/>).
/// Nutzungen ohne ständigen Aufenthalt führen keine Personenwerte (Aktivität 0).
///
/// Zweck: Damit das KI-gestützte Raumbuch (<see cref="Services.AiRaumbuchVisionService"/>)
/// eine konsistente Auswahlmenge an Nutzungen hat und ein neu zugewiesener Raum sofort
/// sinnvolle Auslegungswerte (V̇, Lasten, LH) erhält. Die Kategorienamen decken sich mit
/// <c>Lueftungstool.Core.FloorPlan.NutzungGuesser</c>.
/// </summary>
public static class DefaultNutzungsKatalog
{
    /// <summary>Baut das Standard-Set für die Nutzungsdaten-Library.</summary>
    public static NutzungsdatenSetDto Build() => new()
    {
        Name = "Standard",
        Rows = new()
        {
            // Nutzung,            V̇/Pers, V̇/Fläche, LH,  Φint, gint, Aktivität [met], ΔT
            Row("Büro",            "30", "4",  "35", "5",  "0", 1.2, "6"),
            Row("Sitzungszimmer",  "30", "5",  "35", "8",  "0", 1.2, "6"),
            Row("Schulungsraum",   "25", "6",  "34", "8",  "0", 1.2, "6"),
            Row("Aufenthaltsraum", "25", "4",  "35", "6",  "0", 1.2, "6"),
            Row("Empfang",         "25", "4",  "38", "5",  "0", 1.2, "6"),
            Row("Küche",           "60", "10", "40", "20", "0", 2.0, "8"),
            Row("WC/Sanitär",      "0",  "10", "40", "0",  "0", 0.0, "6"),
            Row("Garderobe",       "0",  "5",  "40", "0",  "0", 0.0, "6"),
            Row("Verkehrsfläche",  "0",  "2",  "40", "0",  "0", 0.0, "6"),
            Row("Archiv/Lager",    "0",  "1",  "45", "0",  "0", 0.0, "6"),
            Row("Serverraum",      "0",  "0",  "50", "0",  "0", 0.0, "6"),
            Row("Labor",           "50", "10", "40", "10", "0", 1.5, "6"),
            Row("Druckerraum",     "0",  "5",  "40", "5",  "0", 0.0, "6"),
            Row("Treppenhaus",     "0",  "1",  "45", "0",  "0", 0.0, "6"),
            Row("Aufzug",          "0",  "0",  "45", "0",  "0", 0.0, "6"),
            Row("Putzraum",        "0",  "5",  "45", "0",  "0", 0.0, "6"),
        }
    };

    /// <summary>Reine Kategorienamen (für die KI-Auswahlmenge).</summary>
    public static IReadOnlyList<string> CategoryNames { get; } =
        Build().Rows.Select(r => r.Nutzung).ToList();

    private static NutzungsdatenRowDto Row(
        string nutzung, string vPerson, string vFlaeche, string lh,
        string phiInt, string gInt, double met, string deltaT)
    {
        var person = PersonHeatBalance.Calculate(met,
            DefaultPersonendaten.RaumTemp_C, DefaultPersonendaten.RaumFeuchte_Pct, DefaultPersonendaten.Koerperoberflaeche_m2);

        // Gleiche Rundung wie bei den Personendaten: sensibel als Rest, damit die Bilanz aufgeht
        double phiP = System.Math.Round(person.Metabolisch_W) - System.Math.Round(person.Latent_W);
        double gP = System.Math.Round(person.Feuchte_gh);

        return new()
        {
            Nutzung = nutzung,
            VdotProPerson_m3h = vPerson,
            VdotProFlaeche_m3hm2 = vFlaeche,
            Lh_dB = lh,
            PhiInt_Wm2 = phiInt,
            GInt_ghm2 = gInt,
            PhiP_Wp = phiP.ToString("0", System.Globalization.CultureInfo.InvariantCulture),
            GP_ghp = gP.ToString("0", System.Globalization.CultureInfo.InvariantCulture),
            DeltaT_SupIda_K = deltaT,
        };
    }
}
