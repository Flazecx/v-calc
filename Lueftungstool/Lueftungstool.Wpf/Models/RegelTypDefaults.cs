namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Sinnvolle Standard-Regelungsart pro Apparattyp. Wird beim Hinzufügen eines
/// Apparats vorbelegt (bewusst änderbar) und vom MSRL-Quick-Fix
/// „Standard-Regelung zuweisen" verwendet. Die Werte müssen exakt den
/// Optionen in <see cref="Lueftungstool.Wpf.ViewModels.RegeltechnikRowViewModel"/>
/// entsprechen, sonst greift die IO-Generierung nicht.
/// </summary>
public static class RegelTypDefaults
{
    public static string? For(ApparatTyp typ) => typ switch
    {
        ApparatTyp.Ventilator   => "Drehzahlregelung",
        ApparatTyp.Lufterhitzer => "Einfache Zulufttemperaturregelung",
        ApparatTyp.Luftkuehler  => "Einfache Zulufttemperaturregelung",
        ApparatTyp.Befeuchter   => "Zuluftfeuchtesteuerung",
        // Klappen-Antriebsart: Einstellklappen sind i. d. R. manuelle Abgleich-
        // klappen; Absperrklappen (Jalousie) fahren auf/zu; Gliederklappen
        // (Misch-/Regelklappen) stetig; BSK motorisch mit Federrücklauf.
        ApparatTyp.Einstellklappe          => "Antriebslos",
        ApparatTyp.Jalousieklappe          => "Auf/Zu",
        ApparatTyp.GliederklappeGleichlauf => "Stetig (0–10 V)",
        ApparatTyp.GliederklappeGegenlauf  => "Stetig (0–10 V)",
        ApparatTyp.Brandschutzklappe       => "Motorisch (Federrücklauf)",
        // Umluft-Mischung wird üblicherweise stetig gefahren.
        ApparatTyp.Mischbox                => "Stetig (0–10 V)",
        _ => null,
    };
}
