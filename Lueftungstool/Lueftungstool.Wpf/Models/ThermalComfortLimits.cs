namespace Lueftungstool.Wpf.Models;

/// <summary>Ergebnis des Vergleichs einer Kenngrösse mit dem eigenen Grenzwert.</summary>
public enum ComfortVerdict
{
    /// <summary>Für die Kenngrösse ist kein Grenzwert hinterlegt; sie wird nur berechnet.</summary>
    KeinGrenzwert,
    Eingehalten,
    Ueberschritten
}

/// <summary>
/// Eigene Grenzwerte des Anwenders für die thermische Behaglichkeit. Jeder Wert ist eine
/// Obergrenze; null oder 0 heisst «kein Grenzwert». Das Programm bringt keine Grenzwerte mit.
/// </summary>
/// <param name="PpdMax_Pct">Höchster Anteil Unzufriedener (PPD) in %.</param>
/// <param name="PmvAbsMax">Höchster Betrag des PMV.</param>
/// <param name="DrMax_Pct">Höchstes Zugluftrisiko (DR) in %.</param>
/// <param name="PdTempGradientMax_Pct">Höchster Anteil Unzufriedener durch den Temperaturgradienten in %.</param>
/// <param name="PdFloorMax_Pct">Höchster Anteil Unzufriedener durch die Fussbodentemperatur in %.</param>
/// <param name="PdRadiantMax_Pct">Höchster Anteil Unzufriedener durch Strahlungsasymmetrie (Decke, Wand) in %.</param>
public sealed record ThermalComfortLimits(
    double? PpdMax_Pct = null,
    double? PmvAbsMax = null,
    double? DrMax_Pct = null,
    double? PdTempGradientMax_Pct = null,
    double? PdFloorMax_Pct = null,
    double? PdRadiantMax_Pct = null)
{
    /// <summary>Kein einziger Grenzwert hinterlegt.</summary>
    public static ThermalComfortLimits Keine { get; } = new();

    /// <summary>Mindestens ein Grenzwert ist hinterlegt.</summary>
    public bool HatGrenzwerte
        => PpdMax_Pct > 0 || PmvAbsMax > 0 || DrMax_Pct > 0
        || PdTempGradientMax_Pct > 0 || PdFloorMax_Pct > 0 || PdRadiantMax_Pct > 0;

    /// <summary>Vergleicht einen Wert mit seiner Obergrenze; ohne Grenze gibt es kein Urteil.</summary>
    public static ComfortVerdict Beurteile(double wert, double? grenze)
        => grenze is not > 0 ? ComfortVerdict.KeinGrenzwert
         : wert <= grenze.Value ? ComfortVerdict.Eingehalten
         : ComfortVerdict.Ueberschritten;
}
