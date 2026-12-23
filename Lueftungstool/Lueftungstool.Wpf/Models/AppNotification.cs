namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Represents a single global toast notification shown by
/// <c>AppNotificationService</c> in the main-window overlay.
/// <para>
/// Each notification contains a title, an optional list of concise detail lines
/// (one per relevant side-effect), a severity indicator, and a display duration
/// after which the toast is automatically dismissed.
/// </para>
/// </summary>
public class AppNotification
{
    /// <summary>
    /// Short title summarising what caused the notification,
    /// e.g. "Funktion &amp; Regelung aktualisiert".
    /// </summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>
    /// Zero or more concise detail lines shown beneath the title,
    /// e.g. ["+ Temperaturfühler", "+ Heizventil", "+ 2 IO-Punkte"].
    /// </summary>
    public IReadOnlyList<string> Lines { get; init; } = [];

    /// <summary>Visual severity that drives the accent colour of the toast.</summary>
    public AppNotificationSeverity Severity { get; init; } = AppNotificationSeverity.Info;

    /// <summary>When the notification was created.</summary>
    public DateTime Timestamp { get; init; } = DateTime.Now;

    /// <summary>
    /// How long the toast stays visible before being automatically dismissed.
    /// Defaults to 5 seconds.
    /// </summary>
    public TimeSpan Duration { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Optional human-readable source tag, e.g. "Funktion &amp; Regelung" or "Wartungsdokument".
    /// Shown in the toast footer when non-null.
    /// </summary>
    public string? Source { get; init; }
}
