namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Holds the complete result of a generated maintenance document.
/// </summary>
public sealed class MaintenanceDocumentResult
{
    /// <summary>The full formatted document text ready for display or export.</summary>
    public string FullText { get; init; } = string.Empty;

    /// <summary>Structured sections for programmatic access (e.g. PDF / Word export).</summary>
    public IReadOnlyList<MaintenanceDocumentSection> Sections { get; init; } =
        Array.Empty<MaintenanceDocumentSection>();
}
