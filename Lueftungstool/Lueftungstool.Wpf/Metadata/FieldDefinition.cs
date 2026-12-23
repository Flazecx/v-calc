namespace Lueftungstool.Wpf.Metadata;

/// <summary>
/// Authoritative metadata for a single application field.
/// Each instance is immutable and registered in <see cref="FieldCatalog"/>.
/// </summary>
/// <param name="Id">Unique field identifier.</param>
/// <param name="DisplayLabel">Human-readable label used in the UI.</param>
/// <param name="Scope">Whether the field belongs to the project or a single Anlage.</param>
/// <param name="SourceType">How the field value originates (manual input, derived, or legacy).</param>
/// <param name="Visibility">Where the field is surfaced (report, UI, or both).</param>
/// <param name="IsEditable">
/// <c>true</c> when users may edit this field directly; <c>false</c> for derived/read-only fields.
/// </param>
/// <param name="Unit">Optional unit string (e.g. "m", "m³/h"). <c>null</c> when dimensionless.</param>
/// <param name="ReportLabel">
/// Optional override label for report output. When <c>null</c>, <see cref="DisplayLabel"/> is used.
/// </param>
/// <param name="OwnerNotes">
/// Optional free-text notes describing ownership, the authoritative ViewModel property,
/// or any constraints. Intended for developers, not end-users.
/// </param>
public sealed record FieldDefinition(
    FieldId Id,
    string DisplayLabel,
    FieldScope Scope,
    FieldSourceType SourceType,
    FieldVisibility Visibility,
    bool IsEditable,
    string? Unit = null,
    string? ReportLabel = null,
    string? OwnerNotes = null)
{
    /// <summary>
    /// Returns <see cref="ReportLabel"/> when explicitly set; otherwise falls back to
    /// <see cref="DisplayLabel"/>. Use this property for report table headers and PDF output.
    /// </summary>
    public string EffectiveReportLabel => ReportLabel ?? DisplayLabel;
}
