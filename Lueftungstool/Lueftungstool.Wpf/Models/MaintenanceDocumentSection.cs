namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Represents a single section within a maintenance document (e.g. "Filter", "Ventilator").
/// </summary>
public sealed class MaintenanceDocumentSection
{
    /// <summary>Title / heading of this section.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Ordered list of maintenance items / bullet points for this section.</summary>
    public IReadOnlyList<string> Items { get; init; } = Array.Empty<string>();
}
