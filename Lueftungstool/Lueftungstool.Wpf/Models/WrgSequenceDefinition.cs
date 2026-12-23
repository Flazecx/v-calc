namespace Lueftungstool.Wpf.Models;

public enum WrgPrioritaet
{
    VorHeizregister,
    NachHeizregister,
    Parallel
}

public class WrgSequenceDefinition
{
    public WrgTypConfig WrgTyp { get; set; } = WrgTypConfig.Rotationswaermetauscher;
    public bool FeuchterueckgewinnungEnabled { get; set; }
    public bool SpuelzoneEnabled { get; set; }
    public bool DrehzahlregelungEnabled { get; set; } = true;
    public WrgPrioritaet Prioritaet { get; set; } = WrgPrioritaet.VorHeizregister;
    public bool BypassEnabled { get; set; } = true;
    public double BypassUmschaltpunkt_C { get; set; } = 18.0;
    public bool FreigabeNachAussentemperatur { get; set; } = true;
    // Startwert wie der Umschaltpunkt des Bypasses: Bis dorthin läuft die Wärmerückgewinnung,
    // darüber öffnet der Bypass. Ein tieferer Wert sperrte sie in einem Bereich, in dem der
    // Bypass noch geschlossen ist.
    public double FreigabeGrenzwert_C { get; set; } = 18.0;
}
