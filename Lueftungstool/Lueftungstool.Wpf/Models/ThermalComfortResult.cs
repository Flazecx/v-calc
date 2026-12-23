using System.Collections.Generic;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Result of a single thermal comfort calculation case.
/// </summary>
public sealed class ThermalComfortResult
{
    // --- PMV / PPD ---
    public double PMV { get; set; }
    public double PPD { get; set; }
    public string PmvText { get; set; } = "";
    /// <summary>Oberflächentemperatur der Bekleidung [°C], aus der Wärmebilanz berechnet.</summary>
    public double Tclo { get; set; }

    // --- Lokale Unbehaglichkeit ---
    public double DR { get; set; }
    public double PD_TempGradient { get; set; }
    public double PD_Floor { get; set; }
    public double PD_Ceiling { get; set; }
    public double PD_Wall { get; set; }

    // --- Vergleich mit den eigenen Grenzwerten des Anwenders ---
    public ComfortVerdict UrteilPmv { get; set; }
    public ComfortVerdict UrteilPpd { get; set; }
    public ComfortVerdict UrteilDR { get; set; }
    public ComfortVerdict UrteilTempGradient { get; set; }
    public ComfortVerdict UrteilFloor { get; set; }
    public ComfortVerdict UrteilCeiling { get; set; }
    public ComfortVerdict UrteilWall { get; set; }

    /// <summary>
    /// Gesamturteil: überschritten, sobald eine Kenngrösse ihren Grenzwert überschreitet;
    /// eingehalten, wenn alle hinterlegten Grenzwerte eingehalten sind; sonst kein Grenzwert.
    /// </summary>
    public ComfortVerdict UrteilGesamt { get; set; }

    /// <summary>Alle Kenngrössen mit ihrem Urteil, in der Reihenfolge der Anzeige.</summary>
    public IReadOnlyList<(string Name, ComfortVerdict Urteil)> Urteile => new[]
    {
        ("PMV", UrteilPmv),
        ("PPD", UrteilPpd),
        ("Zugluft", UrteilDR),
        ("Temperaturgradient", UrteilTempGradient),
        ("Fussboden", UrteilFloor),
        ("Asymmetrie Decke", UrteilCeiling),
        ("Asymmetrie Wand", UrteilWall),
    };

    public bool IsValid { get; set; } = true;
    public string? ErrorMessage { get; set; }
}
