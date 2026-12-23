using System.Collections.Generic;

namespace Lueftungstool.Wpf.Services.Import.Models;

/// <summary>
/// Represents a single raw imported row from a material Excel file.
/// All original column values are preserved for later mapping/normalization.
/// </summary>
public sealed record MaterialImportRow
{
    /// <summary>
    /// Row number in the source Excel file (1-based, including header).
    /// </summary>
    public required int RowNumber { get; init; }

    /// <summary>
    /// All column values keyed by their original column names.
    /// Preserves all data exactly as it appears in the Excel file.
    /// Empty cells are stored as empty strings.
    /// </summary>
    public required IReadOnlyDictionary<string, string> ValuesByColumn { get; init; }

    /// <summary>
    /// Optional raw text preview of the entire row for debugging.
    /// </summary>
    public string? RawTextPreview { get; init; }

    /// <summary>
    /// Validation messages specific to this row.
    /// </summary>
    public IReadOnlyList<ImportValidationMessage> ValidationMessages { get; init; } = [];

    /// <summary>
    /// True if this row has any error-level validation messages.
    /// </summary>
    public bool HasErrors => ValidationMessages.Any(m => m.Severity == ImportMessageSeverity.Error);

    /// <summary>
    /// True if this row has any warning-level validation messages.
    /// </summary>
    public bool HasWarnings => ValidationMessages.Any(m => m.Severity == ImportMessageSeverity.Warning);
}
