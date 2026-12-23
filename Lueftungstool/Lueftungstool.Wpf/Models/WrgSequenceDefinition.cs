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
    public double FreigabeGrenzwert_C { get; set; } = 5.0;
    public bool FrostschutzIntegration { get; set; } = true;
    public double MinAussentemperaturFrost_C { get; set; } = -5.0;
}
