namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Classifies the visual severity / urgency of an <see cref="AppNotification"/>.
/// Used by the global Toast-host in <c>MainWindow</c> to select the appropriate
/// accent colour for the notification banner.
/// </summary>
public enum AppNotificationSeverity
{
    /// <summary>Neutral, informational message — blue/grey accent.</summary>
    Info,

    /// <summary>The user should take note of this change — amber accent.</summary>
    Notice,

    /// <summary>A change that may require review or action — orange/red accent.</summary>
    Warning,
}
