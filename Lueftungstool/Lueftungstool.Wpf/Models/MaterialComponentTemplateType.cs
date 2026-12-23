namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Defines the available component template types for manual material entry.
/// Each template type provides a specific set of input fields appropriate for that component.
/// </summary>
public enum MaterialComponentTemplateType
{
    /// <summary>Air outlet / supply air diffuser (Luftauslass).</summary>
    AirOutlet,

    /// <summary>Control damper / volume control damper (Regelklappe).</summary>
    Damper,

    /// <summary>Weather grille / outdoor air grille (Aussengitter).</summary>
    WeatherGrille,

    /// <summary>Silencer / sound attenuator (Schalldämpfer).</summary>
    Silencer,

    /// <summary>Fire damper (Brandschutzklappe).</summary>
    FireDamper,

    /// <summary>Flexible connector / flexible duct (Flexibler Verbinder).</summary>
    FlexibleConnector,

    /// <summary>Filter (Filter).</summary>
    Filter,

    /// <summary>Other / miscellaneous component (Sonstiges).</summary>
    Other
}
