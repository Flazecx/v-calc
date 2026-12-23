namespace Lueftungstool.Wpf.Services.Import.Models;

/// <summary>
/// Represents a warning or error message from import validation.
/// </summary>
public sealed record ImportValidationMessage
{
    /// <summary>
    /// Severity level of the message.
    /// </summary>
    public required ImportMessageSeverity Severity { get; init; }

    /// <summary>
    /// The validation message text.
    /// </summary>
    public required string Message { get; init; }

    /// <summary>
    /// Optional row number where the issue occurred (1-based).
    /// </summary>
    public int? RowNumber { get; init; }

    /// <summary>
    /// Optional column name where the issue occurred.
    /// </summary>
    public string? ColumnName { get; init; }

    /// <summary>
    /// Optional source context (e.g., "header detection", "data parsing").
    /// </summary>
    public string? Source { get; init; }
}

/// <summary>
/// Severity level for import validation messages.
/// </summary>
public enum ImportMessageSeverity
{
    /// <summary>
    /// Informational message.
    /// </summary>
    Info,

    /// <summary>
    /// Warning - non-critical issue that doesn't prevent import.
    /// </summary>
    Warning,

    /// <summary>
    /// Error - critical issue that may affect data integrity.
    /// </summary>
    Error
}
