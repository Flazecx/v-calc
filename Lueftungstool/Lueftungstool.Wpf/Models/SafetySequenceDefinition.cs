namespace Lueftungstool.Wpf.Models;

public class SafetySequenceDefinition
{
    // Frostschutz
    public bool FrostschutzEnabled { get; set; } = true;
    public double FrostGrenzwert_C { get; set; } = 5.0;
    public FrostrategieTyp Froststrategie { get; set; } = FrostrategieTyp.VentilatorAus;
    public int FrostVerzoegerung_s { get; set; } = 30;

    // Brandfall
    public bool BrandfallEnabled { get; set; }
    public bool BrandfallKlappenSchliessen { get; set; } = true;
    public bool BrandfallVentilatorenStop { get; set; } = true;
    public int BrandfallVerzoegerung_s { get; set; } = 0;

    // Freigabe / Nachlauf
    public StartlogikTyp FreigabeLogik { get; set; } = StartlogikTyp.Zeitprogramm;
    public bool NachlaufEnabled { get; set; } = true;
    public int Nachlaufzeit_min { get; set; } = 15;
    public bool VorlaufEnabled { get; set; }
    public int Vorlaufzeit_min { get; set; } = 5;
}
