using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Models;
using System.Collections.ObjectModel;

namespace Lueftungstool.Wpf.Utilities;

/// <summary>
/// Zentrale Utility-Klasse für Apparat-Typ Labels und Formatierungen.
/// Eliminiert Duplikate über das gesamte Projekt.
/// </summary>
public static class ApparatUtilities
{
    /// <summary>
    /// Gibt das Anzeigelabel für einen Apparat-Typ zurück.
    /// Verwendet einheitlich überall statt ApparatTypLabel/GetTypLabel/DefaultName.
    /// </summary>
    public static string GetLabel(ApparatTyp typ) => typ switch
    {
        ApparatTyp.Ventilator => "Ventilator",
        ApparatTyp.Lufterhitzer => "Lufterhitzer",
        ApparatTyp.Luftkuehler => "Luftkühler",
        ApparatTyp.Befeuchter => "Befeuchter",
        ApparatTyp.Filter => "Filter",
        ApparatTyp.Geraet => "Gerät",
        ApparatTyp.Mischbox => "Umluftklappe",
        ApparatTyp.UmluftAbgriff => "Umluft-Abgriff",
        ApparatTyp.Schalldaempfer => "Schalldämpfer",
        ApparatTyp.Tropfenabscheider => "Tropfenabscheider",
        ApparatTyp.Leerteil => "Leerteil",
        ApparatTyp.Wetterschutzgitter => "Wetterschutzgitter",
        ApparatTyp.Regenhut => "Regenhut",
        ApparatTyp.Einstellklappe => "Einstellklappe",
        ApparatTyp.Jalousieklappe => "Jalousieklappe",
        ApparatTyp.GliederklappeGleichlauf => "Gliederklappe gleichläufig",
        ApparatTyp.GliederklappeGegenlauf => "Gliederklappe gegenläufig",
        ApparatTyp.Brandschutzklappe => "Brandschutzklappe",
        _ => typ.ToString()
    };

    /// <summary>
    /// Bezeichnung einer Bauart der Wärmerückgewinnung. Einzige Quelle für Auswahlliste, Bericht,
    /// Änderungstext und Editoren – der Funktionsbeschrieb schreibt die Bauart gleich.
    /// </summary>
    public static string GetLabel(WrgTyp typ) => typ switch
    {
        WrgTyp.Plattentauscher => "Plattenwärmetauscher",
        WrgTyp.Rotationswaermetauscher => "Rotationswärmetauscher",
        WrgTyp.KVS => "Kreislaufverbundsystem (KVS)",
        _ => typ.ToString()
    };

    /// <summary>
    /// Bestimmt, ob ein Parameter saisonal verfügbar ist.
    /// Einzige kanonische Definition – alle anderen Klassen delegieren hierher.
    /// </summary>
    public static bool IsSeasonalParam(ApparatTyp typ, string key) => typ switch
    {
        ApparatTyp.Lufterhitzer => key == "t_out",
        ApparatTyp.Befeuchter => key is "hum_mode" or "rh_target_pct" or "dx_gPerKg" or "hvap_kJkg",
        ApparatTyp.Luftkuehler => key == "eps",
        _ => false
    };

    /// <summary>
    /// Hebt gespeicherte Apparate-Parameter älterer Stände auf den aktuellen Stand.
    /// Wird beim Laden von Projekten, Anlagenvorlagen und Bibliotheken auf jedes
    /// Parameter-Dictionary (Basis, Sommer, Winter) angewendet und ist idempotent.
    /// <para>
    /// Befeuchter: der frühere Standardwert 2257 kJ/kg (Verdampfungswärme) wird durch die
    /// Dampfenthalpie ersetzt. 2257 ist als Dampfenthalpie physikalisch nicht möglich und
    /// stammt deshalb immer aus dem alten Standard, nicht aus einer bewussten Eingabe.
    /// </para>
    /// </summary>
    /// <returns><c>true</c>, wenn ein Wert geändert wurde.</returns>
    public static bool MigrateLegacyParams(ApparatTyp typ, IDictionary<string, string>? dict)
    {
        if (dict is null || typ != ApparatTyp.Befeuchter) return false;
        if (!dict.TryGetValue("hvap_kJkg", out var raw)) return false;

        var value = Lueftungstool.Core.Parsing.Parse.DoubleOrDefault(raw, double.NaN);
        if (!double.IsFinite(value)) return false;
        if (Math.Abs(value - DeviceEngine.LegacySteamEnthalpyDefault_kJPerKg) > 0.5) return false;

        dict["hvap_kJkg"] = DeviceEngine.DefaultSteamEnthalpy_kJPerKg
            .ToString("0", System.Globalization.CultureInfo.InvariantCulture);
        return true;
    }

    /// <summary>
    /// Formatiert einen AirState als kurze Textdarstellung (T, rF%, x).
    /// </summary>
    public static string FormatStateShort(AirState s) =>
        $"T={s.T_C:0.0}°C rF={s.Rh_Percent:0}% x={s.X_gPerKg:0.0}";

    /// <summary>
    /// Formatiert einen AirState als Block mit mehreren Zeilen (T, rF, x, h).
    /// </summary>
    public static string FormatStateBlock(AirState s) =>
        $"T={s.T_C:0.0}°C  rF={s.Rh_Percent:0}%\n" +
        $"x={s.X_gPerKg:0.0} g/kg  h={s.H_kJPerKg:0.0}";

    /// <summary>
    /// Formatiert einen AirState als detaillierte Beschreibung.
    /// </summary>
    public static string FormatStateDetailed(AirState s) =>
        $"T={s.T_C:0.0}°C  rF={s.Rh_Percent:0}%\n" +
        $"x={s.X_gPerKg:0.0} g/kg  h={s.H_kJPerKg:0.0}";
}
