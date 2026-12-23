namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Defines a component template for manual material entry.
/// Each template specifies the category, subcategory, and expected fields for a specific component type.
/// </summary>
public sealed record MaterialComponentTemplate
{
    /// <summary>Template type identifier.</summary>
    public required MaterialComponentTemplateType Type { get; init; }

    /// <summary>Display name for this template (German).</summary>
    public required string DisplayName { get; init; }

    /// <summary>Material category for positions created from this template.</summary>
    public required string Category { get; init; }

    /// <summary>Optional subcategory for positions created from this template.</summary>
    public string? SubCategory { get; init; }

    /// <summary>Default unit for quantity input (e.g., "Stk.", "m").</summary>
    public required string DefaultUnit { get; init; }

    /// <summary>
    /// Indicates whether this template should show dimension/size fields.
    /// Examples: nominal diameter, rectangular dimensions.
    /// </summary>
    public bool HasDimensionFields { get; init; }

    /// <summary>
    /// Indicates whether this template should show medium/air type fields.
    /// Examples: supply air, extract air, outdoor air.
    /// </summary>
    public bool HasMediumField { get; init; }

    /// <summary>
    /// Indicates whether this template should show location/room fields.
    /// </summary>
    public bool HasLocationField { get; init; }

    /// <summary>
    /// Indicates whether this template should show volume flow fields.
    /// </summary>
    public bool HasVolumeFlowField { get; init; }

    /// <summary>
    /// Indicates whether this template should show pressure drop fields.
    /// </summary>
    public bool HasPressureDropField { get; init; }

    /// <summary>
    /// Indicates whether this template should show sound/acoustic fields.
    /// </summary>
    public bool HasSoundField { get; init; }

    /// <summary>
    /// Indicates whether this template should show fire rating fields.
    /// Free text, no preset values.
    /// </summary>
    public bool HasFireRatingField { get; init; }

    /// <summary>
    /// Indicates whether this template should show actuation type fields.
    /// Examples: electric, pneumatic, spring return.
    /// </summary>
    public bool HasActuationTypeField { get; init; }

    /// <summary>
    /// Indicates whether this template should show installation context fields.
    /// Examples: wall mounting, ceiling mounting, duct mounting.
    /// </summary>
    public bool HasInstallationContextField { get; init; }
}
