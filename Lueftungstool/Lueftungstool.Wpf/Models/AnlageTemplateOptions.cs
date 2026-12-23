namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Antworten des Anlagen-Schnellstart-Assistenten. Reine Eingabe-Daten ohne
/// WPF-Abhängigkeit; werden vom <see cref="Lueftungstool.Wpf.Services.AnlageTemplateBuilder"/>
/// in eine fertige Apparatekette übersetzt und von
/// <c>SchemaViewModel.ApplyAnlageTemplate</c> angewandt.
/// </summary>
public sealed class AnlageTemplateOptions
{
    /// <summary>Gewählter WRG-Typ; <c>null</c> = keine Wärmerückgewinnung.</summary>
    public WrgTyp? Wrg { get; set; }

    /// <summary>Lufterhitzer (Heizregister) in die Zuluftkette aufnehmen.</summary>
    public bool Heizen { get; set; }

    /// <summary>Luftkühler (Kühlregister) in die Zuluftkette aufnehmen.</summary>
    public bool Kuehlen { get; set; }

    /// <summary>Befeuchter in die Zuluftkette aufnehmen.</summary>
    public bool Befeuchten { get; set; }

    /// <summary>Umluft (Abgriff + Mischbox) vorsehen.</summary>
    public bool Umluft { get; set; }

    /// <summary>
    /// Frostschutz aktivieren. Wirksam nur, wenn WRG oder Heizregister vorhanden
    /// sind (sonst gibt es nichts zu schützen).
    /// </summary>
    public bool Frostschutz { get; set; } = true;

    /// <summary>
    /// Bestehende Apparatekette vor dem Anwenden ersetzen. Wenn <c>false</c>,
    /// wird die Vorlage an eine leere Anlage angewandt (der Aufrufer stellt das sicher).
    /// </summary>
    public bool ReplaceExisting { get; set; }
}
