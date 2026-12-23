namespace Lueftungstool.Wpf.Models;

public enum CoolerMedium
{
    Wasser,
    DX
}

public class CoolerSequenceDefinition
{
    public CoolerMedium Medium { get; set; } = CoolerMedium.Wasser;
    public double SollwertZuluft_C { get; set; } = 18.0;
    public bool KaskadenregelungEnabled { get; set; }
    public bool FreeCoolingVorrangEnabled { get; set; } = true;
    public double UmschaltpunktAussen_C { get; set; } = 22.0;
    public double MinZulufttemperatur_C { get; set; } = 14.0;
    public bool TaupunktbegrenzungEnabled { get; set; } = true;
    public double TaupunktGrenzwert_C { get; set; } = 12.0;
    public double VorlauftemperaturMin_C { get; set; } = 6.0;
}
