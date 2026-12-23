namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Describes the origin/provenance of a material position in the Materialauszug.
/// Every material position must have a defined source to ensure traceability
/// and enable proper merge logic for multiple material sources.
/// </summary>
public enum MaterialSourceType
{
    /// <summary>
    /// Material position derived from schema apparatus (devices in SchemaViewModel).
    /// Examples: Fans, filters, heat exchangers, etc.
    /// </summary>
    DerivedFromSchema,

    /// <summary>
    /// Material position proposed from pressure-loss calculation data.
    /// Examples: Duct segments, duct surfaces derived from DuctLoss segments.
    /// </summary>
    DerivedFromPressureLoss,

    /// <summary>
    /// Material position derived from the plant component registry.
    /// Examples: Components from PlantComponentRegistry (outlets, dampers, sensors).
    /// </summary>
    DerivedFromPlantRegistry,

    /// <summary>
    /// Material position imported from external CAD material list.
    /// Future use for Excel/CAD import functionality.
    /// </summary>
    ImportedFromCad,

    /// <summary>
    /// Material position imported from Excel file.
    /// Future use for manual Excel import functionality.
    /// </summary>
    ImportedFromExcel,

    /// <summary>
    /// Material position manually added by the user.
    /// Future use for manual material additions.
    /// </summary>
    Manual,
}
