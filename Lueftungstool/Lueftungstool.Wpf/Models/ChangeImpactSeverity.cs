namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Indicates the severity / urgency of a <see cref="ChangeImpactEntry"/>.
/// </summary>
public enum ChangeImpactSeverity
{
    /// <summary>Informational message — no immediate action required.</summary>
    Info,

    /// <summary>The user should take note of this change.</summary>
    Notice,

    /// <summary>The change may require review or user action.</summary>
    Warning,
}
