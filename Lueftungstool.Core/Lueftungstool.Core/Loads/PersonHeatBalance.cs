namespace Lueftungstool.Core.Loads;

/// <summary>
/// Wärme- und Feuchteabgabe einer Person, gerechnet aus der Wärmebilanz des Menschen im
/// thermisch ausgeglichenen (behaglichen) Zustand. Dieselben Bilanzglieder verwendet auch
/// die Behaglichkeitsrechnung des Programms.
///
/// Ansatz je Quadratmeter Körperoberfläche, ohne äussere Arbeit:
///   Stoffwechsel            M     = Aktivität [met] · 58.15 W/m²
///   Diffusion durch die Haut E_d  = 3.05e-3 · (5733 − 6.99·M − p_D)
///   Schweissverdunstung      E_s  = 0.42 · (M − 58.15), nie negativ
///   Atmung, feucht           E_a  = 1.7e-5 · M · (5867 − p_D)
///   latent  = E_d + E_s + E_a
///   sensibel = M − latent  (Konvektion, Strahlung und trockene Atmung zusammen)
/// p_D ist der Dampfteildruck der Raumluft in Pa.
///
/// Gültigkeit: Der Ansatz setzt voraus, dass die Person behaglich ist, die Bekleidung also zum
/// Raum passt. Bei schwerer Arbeit in warmen Räumen schwitzt der Mensch stärker; dann ist die
/// wirkliche Feuchteabgabe höher und die sensible Abgabe tiefer als hier gerechnet.
/// </summary>
public static class PersonHeatBalance
{
    /// <summary>Stoffwechsel bei 1 met [W/m²] – Definition der Einheit.</summary>
    public const double MetWPerM2 = 58.15;

    /// <summary>Hauttemperatur für die Verdampfungswärme [°C] – dieselbe wie im Atmungsglied der Bilanz.</summary>
    private const double SkinTempC = 34.0;

    /// <summary>Abgabe einer Person.</summary>
    /// <param name="Metabolisch_W">gesamte Wärmeabgabe = Stoffwechsel [W]</param>
    /// <param name="Sensibel_W">fühlbare Wärme [W]</param>
    /// <param name="Latent_W">im Wasserdampf gebundene Wärme [W]</param>
    /// <param name="Feuchte_gh">Wasserdampfabgabe [g/h]</param>
    public readonly record struct Result(double Metabolisch_W, double Sensibel_W, double Latent_W, double Feuchte_gh);

    /// <summary>
    /// Rechnet die Abgabe einer Person.
    /// </summary>
    /// <param name="met">Aktivität [met]</param>
    /// <param name="airTempC">Raumlufttemperatur [°C]</param>
    /// <param name="relHumidityPercent">relative Raumluftfeuchte [%]</param>
    /// <param name="bodyAreaM2">Körperoberfläche [m²]</param>
    public static Result Calculate(double met, double airTempC, double relHumidityPercent, double bodyAreaM2 = 1.8)
    {
        if (!(met > 0) || !(bodyAreaM2 > 0) || double.IsNaN(airTempC) || double.IsNaN(relHumidityPercent))
            return new Result(0, 0, 0, 0);

        double m = met * MetWPerM2;
        double rh = Math.Clamp(relHumidityPercent, 0.0, 100.0);
        double pD = Psychrometrics.Psychrometrics.VapourPartialPressure_hPa(rh, airTempC) * 100.0;

        double diffusion = Math.Max(0.0, 3.05e-3 * (5733.0 - 6.99 * m - pD));
        double schweiss = Math.Max(0.0, 0.42 * (m - MetWPerM2));
        double atmung = Math.Max(0.0, 1.7e-5 * m * (5867.0 - pD));

        // Mehr als den Stoffwechsel kann der Körper im Gleichgewicht nicht abgeben
        double latent = Math.Min(m, diffusion + schweiss + atmung);
        double sensibel = m - latent;

        // Verdampfungswärme bei Hauttemperatur, gleiche Bezugsbasis wie die Luftenthalpie des Programms:
        // Dampf (2501 + 1.86·t) minus flüssiges Wasser (4.19·t), in kJ/kg = J/g
        double r_JPerG = 2501.0 + 1.86 * SkinTempC - 4.19 * SkinTempC;

        double latent_W = latent * bodyAreaM2;
        return new Result(
            Metabolisch_W: m * bodyAreaM2,
            Sensibel_W: sensibel * bodyAreaM2,
            Latent_W: latent_W,
            Feuchte_gh: latent_W * 3600.0 / r_JPerG);
    }
}
