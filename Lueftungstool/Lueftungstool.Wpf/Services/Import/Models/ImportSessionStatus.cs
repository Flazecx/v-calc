namespace Lueftungstool.Wpf.Services.Import.Models;

/// <summary>
/// Status of a material import session.
/// </summary>
public enum ImportSessionStatus
{
    /// <summary>
    /// Import is in progress.
    /// </summary>
    InProgress,

    /// <summary>
    /// Import completed successfully with no errors.
    /// </summary>
    Completed,

    /// <summary>
    /// Import completed but with warnings (non-critical issues).
    /// </summary>
    CompletedWithWarnings,

    /// <summary>
    /// Import failed with critical errors.
    /// </summary>
    Failed
}
