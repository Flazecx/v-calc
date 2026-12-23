namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Describes the origin of the effective maintenance interval stored on a
/// <see cref="PlantComponentEntry"/>.
/// </summary>
public enum MaintenanceIntervalSource
{
    /// <summary>
    /// The effective interval was derived automatically from the component type
    /// by <see cref="Lueftungstool.Wpf.Services.MaintenanceIntervalSuggestionService"/>.
    /// </summary>
    Auto,

    /// <summary>
    /// The effective interval was set explicitly by the user and overrides the
    /// automatic suggestion.
    /// </summary>
    Manual,
}
