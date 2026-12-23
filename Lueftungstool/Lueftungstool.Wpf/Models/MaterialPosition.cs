using System;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Represents a single material position in the Materialauszug (bill of materials).
/// This is the core domain model for material positions, independent from pressure-loss
/// calculations or any specific data source.
/// </summary>
public sealed record MaterialPosition
{
    /// <summary>Stable unique identifier for this material position.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>
    /// Source/provenance of this material position.
    /// Indicates how this position was created (schema-derived, imported, manual, etc.).
    /// </summary>
    public required MaterialSourceType SourceType { get; init; }

    /// <summary>
    /// Optional reference to the source entity that generated this material position.
    /// Examples: SchemaDeviceId, DuctSegmentId, ComponentRegistryId, ImportRecordId.
    /// Format is source-dependent but should be unambiguous within that source domain.
    /// </summary>
    public string? SourceReference { get; init; }

    /// <summary>
    /// Material category (e.g., "Gerät", "Kanal", "Zubehör").
    /// Used for grouping in the material report.
    /// </summary>
    public required string Category { get; init; }

    /// <summary>
    /// Optional subcategory for finer classification within a category.
    /// Examples: "Zuluft", "Abluft", "Brandschutz".
    /// </summary>
    public string? SubCategory { get; init; }

    /// <summary>
    /// Material designation/description.
    /// Examples: "Ventilator (Zuluft)", "Lüftungskanal Blech Ø 250 mm".
    /// </summary>
    public required string Designation { get; init; }

    /// <summary>
    /// Quantity of this material position.
    /// </summary>
    public required double Quantity { get; init; }

    /// <summary>
    /// Unit of measurement (e.g., "Stk.", "m", "m²", "kg").
    /// </summary>
    public required string Unit { get; init; }

    /// <summary>
    /// Optional dimension text for size specification.
    /// Examples: "Ø 250 mm", "400×300 mm".
    /// </summary>
    public string? DimensionText { get; init; }

    /// <summary>
    /// Optional medium classification (e.g., "Zuluft", "Abluft", "Aussenluft").
    /// </summary>
    public string? Medium { get; init; }

    /// <summary>
    /// Optional manufacturer name.
    /// </summary>
    public string? Manufacturer { get; init; }

    /// <summary>
    /// Optional type code or model number.
    /// </summary>
    public string? TypeCode { get; init; }

    /// <summary>
    /// Optional article/part number.
    /// </summary>
    public string? ArticleNumber { get; init; }

    /// <summary>
    /// Optional remarks or additional notes.
    /// </summary>
    public string? Remarks { get; init; }

    /// <summary>
    /// Optional Anlage identifier this material position belongs to.
    /// Used for multi-plant projects.
    /// </summary>
    public string? AnlageId { get; init; }

    /// <summary>
    /// Optional room identifier if this material position is associated with a specific room.
    /// </summary>
    public string? RoomId { get; init; }

    /// <summary>
    /// Indicates whether this position was imported from an external source.
    /// Shorthand for checking if SourceType is ImportedFromCad or ImportedFromExcel.
    /// </summary>
    public bool IsImported => SourceType is MaterialSourceType.ImportedFromCad
                                             or MaterialSourceType.ImportedFromExcel;

    /// <summary>
    /// Indicates whether this position was manually added by the user.
    /// </summary>
    public bool IsManual => SourceType == MaterialSourceType.Manual;

    /// <summary>
    /// Indicates whether this position was automatically derived from project data.
    /// Shorthand for checking if SourceType is any of the auto-derived sources.
    /// </summary>
    public bool IsAutoDerived => SourceType is MaterialSourceType.DerivedFromSchema
                                                 or MaterialSourceType.DerivedFromPressureLoss
                                                 or MaterialSourceType.DerivedFromPlantRegistry;
}
