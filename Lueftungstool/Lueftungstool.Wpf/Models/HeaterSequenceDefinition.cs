namespace Lueftungstool.Wpf.Models;

public enum HeaterMedium
{
    Wasser,
    Elektrisch,
    Dampf
}

public class HeaterSequenceDefinition
{
    public HeaterMedium Medium { get; set; } = HeaterMedium.Wasser;
    public double SollwertZuluft_C { get; set; } = 20.0;
    public bool KaskadenregelungEnabled { get; set; }
    public bool WrgVorrangEnabled { get; set; } = true;
    public bool FreigabeNachAussentemperatur { get; set; } = true;
    public double FreigabeGrenzwert_C { get; set; } = 16.0;
    public bool FrostschutzEnabled { get; set; } = true;
    public FrostrategieTyp Froststrategie { get; set; } = FrostrategieTyp.VentilatorAus;
    public double FrostGrenzwert_C { get; set; } = 5.0;
    public double VorlauftemperaturMax_C { get; set; } = 80.0;
}
