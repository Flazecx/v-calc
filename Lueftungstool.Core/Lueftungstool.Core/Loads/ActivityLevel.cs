namespace Lueftungstool.Core.Loads;

/// <summary>
/// Grobe Einstufung der Tätigkeit im Raum. Nur noch ein Altfeld älterer Projektdateien:
/// Gerechnet wird mit der sensiblen Wärme und der Feuchteabgabe je Person, die am Raum
/// stehen (aus den Personendaten des Anwenders oder von Hand eingetragen).
/// </summary>
public enum ActivityLevel
{
    /// <summary>Sitzende Tätigkeit.</summary>
    Sitzend,

    /// <summary>Leichte Tätigkeit.</summary>
    LeichteTaetigkeit,

    /// <summary>Mittlere Tätigkeit.</summary>
    MittlereTaetigkeit,

    /// <summary>Schwere Tätigkeit.</summary>
    SchwereTaetigkeit
}
