namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Defines the normalized type/category of an imported CAD row.
/// Used for classification during CAD material import normalization.
/// </summary>
public enum CadRowCategory
{
    /// <summary>
    /// Round duct segment.
    /// Typically circular ventilation ducts.
    /// </summary>
    DuctRound,

    /// <summary>
    /// Rectangular duct segment.
    /// Typically rectangular ventilation ducts.
    /// </summary>
    DuctRectangular,

    /// <summary>
    /// Round duct fitting.
    /// Examples: elbows, bends, reducers for round ducts.
    /// </summary>
    FittingRound,

    /// <summary>
    /// Rectangular duct fitting.
    /// Examples: elbows, bends, transitions for rectangular ducts.
    /// </summary>
    FittingRectangular,

    /// <summary>
    /// Silencer/sound attenuator.
    /// Acoustic damping components.
    /// </summary>
    Silencer,

    /// <summary>
    /// Flexible connector or textile duct.
    /// Flexible ducting, fabric ducts, compensators.
    /// </summary>
    FlexibleConnector,

    /// <summary>
    /// Air grille or diffuser.
    /// Supply/exhaust grilles, diffusers, air outlets.
    /// </summary>
    Grille,

    /// <summary>
    /// Damper or control valve.
    /// Fire dampers, volume control dampers, backdraft dampers.
    /// </summary>
    Damper,

    /// <summary>
    /// Device or major component.
    /// Fans, filters, heat exchangers, air handling units.
    /// </summary>
    DeviceComponent,

    /// <summary>
    /// Accessory or other component.
    /// Supports, brackets, insulation, sealing, or other items.
    /// </summary>
    Accessory,

    /// <summary>
    /// Weather louvre or exterior grille.
    /// External air intake/exhaust protection.
    /// </summary>
    WeatherLouvre,

    /// <summary>
    /// Unknown or unclassifiable row type.
    /// Used when the row cannot be reliably classified.
    /// </summary>
    Unknown
}
