namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Defines the demand signal that drives fan sequence selection.
/// </summary>
public enum FanSequenceInputType
{
    /// <summary>CO₂ concentration [ppm].</summary>
    CO2,

    /// <summary>Duct / static pressure [Pa].</summary>
    Druck,

    /// <summary>Presence / occupancy signal.</summary>
    Praesenz,

    /// <summary>Time-schedule program.</summary>
    Zeitprogramm,

    /// <summary>Manual operator command.</summary>
    Hand,
}
