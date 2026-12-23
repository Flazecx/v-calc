using System;
using System.Collections.Generic;

namespace Lueftungstool.Wpf.Persistence;

/// <summary>
/// DTO for persisting material import session metadata.
/// Stores session information for audit trail and potential re-import scenarios.
/// </summary>
public class MaterialImportSessionDto
{
    /// <summary>Session unique identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>Original source file name.</summary>
    public string SourceFileName { get; set; } = string.Empty;

    /// <summary>Timestamp when the import was performed.</summary>
    public DateTime ImportedAt { get; set; }

    /// <summary>Type of the source (e.g., "CAD Excel", "Manual Excel").</summary>
    public string SourceType { get; set; } = string.Empty;

    /// <summary>Name of the worksheet that was imported.</summary>
    public string? WorksheetName { get; set; }

    /// <summary>All column names from the header row.</summary>
    public List<string> ColumnNames { get; set; } = new();

    /// <summary>All imported data rows with their original values.</summary>
    public List<MaterialImportRowDto> Rows { get; set; } = new();

    /// <summary>Session-level validation messages.</summary>
    public List<ImportValidationMessageDto> ValidationMessages { get; set; } = new();

    /// <summary>Overall status of the import session.</summary>
    public string Status { get; set; } = "Completed";

    /// <summary>Optional Anlage identifier this import is associated with.</summary>
    public string? AnlageId { get; set; }
}

/// <summary>
/// DTO for persisting a single imported row.
/// </summary>
public class MaterialImportRowDto
{
    /// <summary>Row number in the source Excel file (1-based).</summary>
    public int RowNumber { get; set; }

    /// <summary>All column values keyed by their original column names.</summary>
    public Dictionary<string, string> ValuesByColumn { get; set; } = new();

    /// <summary>Optional raw text preview of the entire row.</summary>
    public string? RawTextPreview { get; set; }

    /// <summary>Validation messages specific to this row.</summary>
    public List<ImportValidationMessageDto> ValidationMessages { get; set; } = new();
}

/// <summary>
/// DTO for persisting import validation messages.
/// </summary>
public class ImportValidationMessageDto
{
    /// <summary>Severity level ("Info", "Warning", "Error").</summary>
    public string Severity { get; set; } = "Info";

    /// <summary>The validation message text.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Optional row number where the issue occurred (1-based).</summary>
    public int? RowNumber { get; set; }

    /// <summary>Optional column name where the issue occurred.</summary>
    public string? ColumnName { get; set; }

    /// <summary>Optional source context.</summary>
    public string? Source { get; set; }
}
