namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Input data for a single thermal comfort calculation case (summer or winter).
/// </summary>
public sealed class ThermalComfortInput
{
    // --- Globale Behaglichkeit ---
    /// <summary>Lufttemperatur [°C]</summary>
    public double Ta { get; set; } = 22;
    /// <summary>Mittlere Strahlungstemperatur [°C]</summary>
    public double Tr { get; set; } = 22;
    /// <summary>Relative Luftgeschwindigkeit [m/s]</summary>
    public double Va { get; set; } = 0.1;
    /// <summary>Teildampfdruck [Pa]</summary>
    public double Pv { get; set; } = 1000;
    /// <summary>
    /// Metabolische Aktivität (gesamter Energieumsatz der Person) [W].
    /// Sitzende Tätigkeit ≈ 1.2 met ≈ 70 W/m² ≈ 126 W bei 1.8 m² Körperoberfläche.
    /// </summary>
    public double M { get; set; } = 126;
    /// <summary>Mechanische Arbeit [W]</summary>
    public double W { get; set; } = 0;
    /// <summary>Körperoberfläche [m²]</summary>
    public double A { get; set; } = 1.8;
    /// <summary>Wärmeübergangswiderstand der Bekleidung [m²K/W] (1 clo = 0.155 m²K/W)</summary>
    public double R { get; set; } = 0.1;

    // --- Lokale Unbehaglichkeit ---
    /// <summary>Oberflächentemperatur Haut [°C]</summary>
    public double ThetaP { get; set; } = 34;
    /// <summary>Lokale Lufttemperatur [°C]</summary>
    public double ThetaAL { get; set; } = 22;
    /// <summary>Lokale mittlere Luftgeschwindigkeit [m/s]</summary>
    public double VaL { get; set; } = 0.15;
    /// <summary>Turbulenzgrad [%]</summary>
    public double Tu { get; set; } = 40;
    /// <summary>Temperaturdifferenz Kopf/Knöchel [K]</summary>
    public double DeltaT { get; set; } = 2;
    /// <summary>Fussbodentemperatur [°C]</summary>
    public double ThetaF { get; set; } = 23;
    /// <summary>Strahlungsasymmetrie Decke/Boden [K]</summary>
    public double DeltaThetaR_Ceiling { get; set; } = 5;
    /// <summary>Strahlungsasymmetrie Wand/Raum [K]</summary>
    public double DeltaThetaR_Wall { get; set; } = 5;
    /// <summary>Deckenszenario: true = warme Decke, false = kalte Decke</summary>
    public bool IsWarmCeiling { get; set; } = false;
    /// <summary>Wandszenario: true = warme Wand, false = kalte Wand</summary>
    public bool IsWarmWall { get; set; } = false;
}
