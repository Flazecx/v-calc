using Lueftungstool.Wpf.Models;
using System.Collections.Generic;
using System.Globalization;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Maps a <see cref="ControlConceptDefinition"/> to a list of suggested
/// <see cref="InbetriebnahmeMesspunkt"/> entries for the commissioning protocol
/// (Inbetriebnahme).
/// <para>
/// The suggestions cover four categories derived directly from the control concept:
/// <list type="bullet">
///   <item>Equipment measurements (fans, coils, WRG, humidifier)</item>
///   <item>Control-function measurements (pressure, CO₂, humidity setpoints)</item>
///   <item>Safety-interlock verification points (frost, fire/smoke, filter)</item>
///   <item>Operating-mode commissioning steps (Komfort, Reduziert, Nacht, …)</item>
/// </list>
/// </para>
/// </summary>
public static class ControlConceptToCommissioningSuggestions
{
    /// <summary>
    /// Derives the list of measurement points that are relevant for commissioning
    /// based on the given <paramref name="concept"/>.
    /// </summary>
    /// <param name="concept">The control-concept definition to evaluate.</param>
    /// <returns>
    /// An ordered, read-only list of <see cref="InbetriebnahmeMesspunkt"/> instances
    /// with pre-filled <c>Bezeichnung</c>, <c>MesspunktOrt</c>, <c>Einheit</c>,
    /// and – where derivable – <c>SollWert</c>.
    /// </returns>
    public static IReadOnlyList<InbetriebnahmeMesspunkt> SuggestMesspunkte(
        ControlConceptDefinition concept)
    {
        var points = new List<InbetriebnahmeMesspunkt>();
        int nr = 1;

        // ── Equipment measurements ────────────────────────────────────────

        if (concept.Functions.ZuluftventilatorEnabled)
            points.Add(Make(ref nr, "Zuluftvolumenstrom", "Zuluftventilator", "m³/h"));

        if (concept.Functions.AbluftventilatorEnabled)
            points.Add(Make(ref nr, "Abluftvolumenstrom", "Abluftventilator", "m³/h"));

        if (concept.Functions.WrgEnabled)
            points.Add(Make(ref nr, "WRG Wirkungsgrad", "Wärmerückgewinnung", "%"));

        if (concept.Functions.HeizregisterEnabled)
            points.Add(Make(ref nr,
                "Zulufttemperatur Heizen",
                "Lufterhitzer",
                "°C",
                // der Sollwert der Sequenz gilt; nur ohne Sequenz der Startwert
                Fmt(concept.HeaterSequence?.SollwertZuluft_C ?? concept.Setpoints.SollZulufttemperaturHeizen, "F1")));

        if (concept.Functions.KuehlregisterEnabled)
            points.Add(Make(ref nr,
                "Zulufttemperatur Kühlen",
                "Luftkühler",
                "°C",
                Fmt(concept.CoolerSequence?.SollwertZuluft_C ?? concept.Setpoints.SollZulufttemperaturKuehlen, "F1")));

        if (concept.Functions.BefeuchterEnabled)
            points.Add(Make(ref nr,
                "Zuluftfeuchte",
                "Befeuchter",
                "%",
                Fmt(concept.HumidifierSequence?.SollwertMin_Percent ?? concept.Setpoints.FeuchteSollwertMin, "F0")));

        // ── Control-function measurements ─────────────────────────────────

        // Ohne vorgegebenen Sollwert: Er hängt vom Ort des Fühlers ab und wird bei der
        // Inbetriebnahme festgelegt und eingetragen.
        if (concept.Functions.DruckregelungEnabled)
            points.Add(Make(ref nr,
                "Kanaldruck Sollwert",
                "Drucksensor",
                "Pa"));

        if (concept.Functions.Co2RegelungEnabled)
            points.Add(Make(ref nr,
                "CO₂-Grenzwert Warnung",
                "Raum / CO₂-Sensor",
                "ppm",
                Fmt(concept.Setpoints.Co2GrenzwertWarnung, "F0")));

        // ── Safety-interlock verification ─────────────────────────────────

        if (concept.Safety.FrostschutzEnabled)
            points.Add(Make(ref nr,
                "Frostschutzverriegelung",
                "Frostschutzfühler",
                "°C"));

        if (concept.Safety.FilteralarmEnabled)
            points.Add(Make(ref nr,
                "Filterdruckwächter Alarm",
                "Filtersektion",
                "Pa"));

        if (concept.Safety.BrandfallEnabled)
            points.Add(Make(ref nr,
                "Brandfallsteuerung Verriegelung",
                "BMS / Brandmeldeanlage",
                "–"));

        // ── Operating-mode commissioning steps ────────────────────────────

        if (concept.OperatingMode.Komfort)
            points.Add(Make(ref nr,
                "Betriebsart Komfort – Funktion",
                "MSR-Anlage",
                "–"));

        if (concept.OperatingMode.Reduziert)
            points.Add(Make(ref nr,
                "Betriebsart Reduziert – Funktion",
                "MSR-Anlage",
                "–"));

        if (concept.OperatingMode.Nacht)
            points.Add(Make(ref nr,
                "Betriebsart Nacht – Funktion",
                "MSR-Anlage",
                "–"));

        if (concept.OperatingMode.Brandfall)
            points.Add(Make(ref nr,
                "Betriebsart Brandfall – Funktion",
                "MSR-Anlage / BMA",
                "–"));

        return points.AsReadOnly();
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static InbetriebnahmeMesspunkt Make(
        ref int nr,
        string bezeichnung,
        string ort,
        string einheit,
        string sollWert = "")
        => new()
        {
            Nr            = nr++,
            Bezeichnung   = bezeichnung,
            MesspunktOrt  = ort,
            Einheit       = einheit,
            SollWert      = sollWert,
        };

    private static string Fmt(double value, string format)
        => value.ToString(format, CultureInfo.InvariantCulture);
}
