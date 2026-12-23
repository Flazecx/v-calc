namespace Lueftungstool.Core.Psychrometrics;

/// <summary>
/// Klassifiziert das Kondensationsrisiko an einer Oberfläche im Luftleitungspfad.
/// </summary>
public enum CondensationRiskLevel
{
    /// <summary>
    /// Kein Kondensationsrisiko – Oberflächentemperatur liegt sicher über dem Taupunkt.
    /// </summary>
    None,

    /// <summary>
    /// Mögliches Kondensationsrisiko – Oberflächentemperatur liegt nahe am Taupunkt (innerhalb der Toleranz).
    /// </summary>
    Possible,

    /// <summary>
    /// Kondensation erwartet – Oberflächentemperatur liegt unter dem Taupunkt.
    /// </summary>
    Expected
}
