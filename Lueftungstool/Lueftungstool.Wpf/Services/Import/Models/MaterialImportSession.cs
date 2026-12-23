using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Import.Models;

/// <summary>
/// Represents a complete CAD material import session with all raw data and metadata.
/// This serves as the raw import layer before any normalization or mapping occurs.
/// </summary>
public sealed record MaterialImportSession
{
    /// <summary>
    /// Unique identifier for this import session.
    /// </summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>
    /// Original source file name.
    /// </summary>
    public required string SourceFileName { get; init; }

    /// <summary>
    /// Timestamp when the import was performed.
    /// </summary>
    public DateTime ImportedAt { get; init; } = DateTime.UtcNow;

    /// <summary>
    /// Type of the source (e.g., "CAD Excel", "Manual Excel").
    /// </summary>
    public required string SourceType { get; init; }

    /// <summary>
    /// Name of the worksheet that was imported.
    /// </summary>
    public string? WorksheetName { get; init; }

    /// <summary>
    /// All column names from the header row, preserving original order.
    /// </summary>
    public required IReadOnlyList<string> ColumnNames { get; init; }

    /// <summary>
    /// All imported data rows with their original values preserved.
    /// </summary>
    public required IReadOnlyList<MaterialImportRow> Rows { get; init; }

    /// <summary>
    /// Session-level validation messages (not specific to any row).
    /// </summary>
    public IReadOnlyList<ImportValidationMessage> ValidationMessages { get; init; } = [];

    /// <summary>
    /// Overall status of the import session.
    /// </summary>
    public ImportSessionStatus Status { get; init; } = ImportSessionStatus.Completed;

    /// <summary>
    /// Optional Anlage identifier this import is associated with.
    /// </summary>
    public string? AnlageId { get; init; }

    /// <summary>
    /// Total number of rows imported (excluding header).
    /// </summary>
    public int TotalRowCount => Rows.Count;

    /// <summary>
    /// Number of rows with errors.
    /// </summary>
    public int ErrorRowCount => Rows.Count(r => r.HasErrors);

    /// <summary>
    /// Number of rows with warnings (but no errors).
    /// </summary>
    public int WarningRowCount => Rows.Count(r => r.HasWarnings && !r.HasErrors);

    /// <summary>
    /// Number of rows without any validation issues.
    /// </summary>
    public int ValidRowCount => Rows.Count(r => !r.HasErrors && !r.HasWarnings);

    /// <summary>
    /// True if the import has any errors.
    /// </summary>
    public bool HasErrors => Status == ImportSessionStatus.Failed || ErrorRowCount > 0;

    /// <summary>
    /// True if the import has warnings but no errors.
    /// </summary>
    public bool HasWarnings => Status == ImportSessionStatus.CompletedWithWarnings || WarningRowCount > 0;
}
