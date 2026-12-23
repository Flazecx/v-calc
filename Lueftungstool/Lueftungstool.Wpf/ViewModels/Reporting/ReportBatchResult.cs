namespace Lueftungstool.Wpf.ViewModels.Reporting;

/// <summary>
/// Represents the outcome of generating a PDF for a single Anlage as part of a batch operation.
/// </summary>
/// <param name="AnlageName">Display name of the Anlage.</param>
/// <param name="Success">Whether the PDF was generated without errors.</param>
/// <param name="OutputPath">The path of the generated PDF, or <c>null</c> on failure.</param>
/// <param name="ErrorMessage">The error message when <see cref="Success"/> is <c>false</c>, otherwise <c>null</c>.</param>
public sealed record ReportBatchResult(
    string AnlageName,
    bool Success,
    string? OutputPath,
    string? ErrorMessage);
