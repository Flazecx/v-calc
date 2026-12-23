namespace Lueftungstool.Wpf.Models;

public enum HumidifierMedium
{
    Dampf,
    Spray,
    Verdunstung
}

public class HumidifierSequenceDefinition
{
    public HumidifierMedium Medium { get; set; } = HumidifierMedium.Dampf;
    public double SollwertMin_Percent { get; set; } = 30.0;
    public double SollwertMax_Percent { get; set; } = 60.0;
    public bool FreigabeNachBetrieb { get; set; } = true;
    public double MaxZuluftfeuchte_Percent { get; set; } = 80.0;
    public bool TaupunktueberwachungEnabled { get; set; } = true;
    public bool HygieneSpuelzyklusEnabled { get; set; }
    public int HygieneIntervall_h { get; set; } = 24;
    public double MinAussentemperatur_C { get; set; } = 0.0;
}
