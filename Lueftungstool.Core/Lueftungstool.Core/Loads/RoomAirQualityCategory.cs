namespace Lueftungstool.Core.Loads;

/// <summary>
/// Raumluft-Stufe eines Raums. Die Stufen sind eine eigene Einteilung des Anwenders von
/// 1 (höchster Anspruch) bis 4 (einfachster Anspruch); welche Luftraten zu einer Stufe
/// gehören, legt der Anwender fest (<see cref="HygienicAirflowParameters"/>).
/// </summary>
public enum RoomAirQualityCategory
{
    /// <summary>Stufe 1 – höchster Anspruch</summary>
    Category1 = 1,

    /// <summary>Stufe 2 (Vorgabe für neue Räume)</summary>
    Category2 = 2,

    /// <summary>Stufe 3</summary>
    Category3 = 3,

    /// <summary>Stufe 4 – einfachster Anspruch</summary>
    Category4 = 4
}
