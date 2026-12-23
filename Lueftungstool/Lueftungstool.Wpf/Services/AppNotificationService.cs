using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Models;
using System.Collections.ObjectModel;
using System.Windows.Threading;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Global service that manages short-lived toast notifications shown in the
/// main-window overlay.
/// <para>
/// Notifications are created via <see cref="Show"/> or the convenience method
/// <see cref="ShowFromChangeImpact"/>.  Each notification is automatically
/// removed after its <see cref="AppNotification.Duration"/> elapses.
/// </para>
/// <para>
/// The service exposes <see cref="ActiveNotifications"/> as an
/// <see cref="ObservableCollection{T}"/> so that the XAML toast-host can bind
/// to it directly and react to additions and removals without polling.
/// </para>
/// <para>
/// Additionally, every notification shown is recorded in <see cref="History"/>
/// (newest first, capped at <see cref="MaxHistoryCount"/> entries) so that the
/// Notification Center flyout can display a persistent list of recent changes.
/// </para>
/// </summary>
public class AppNotificationService : ObservableObject
{
    /// <summary>Maximum number of entries kept in the notification history.</summary>
    public const int MaxHistoryCount = 15;

    /// <summary>
    /// Application-wide singleton instance.
    /// Use this in ViewModels that do not receive the service via constructor injection.
    /// </summary>
    public static readonly AppNotificationService Instance = new();

    /// <summary>
    /// The currently visible notifications.  Bind the toast-host
    /// <c>ItemsControl.ItemsSource</c> to this property.
    /// </summary>
    public ObservableCollection<AppNotification> ActiveNotifications { get; } = new();

    /// <summary>
    /// Persistent history of the most recent notifications (newest first).
    /// Capped at <see cref="MaxHistoryCount"/> entries.
    /// </summary>
    public ObservableCollection<AppNotification> History { get; } = new();

    /// <summary>
    /// Monotonic counter that increases once for every recorded change notification.
    /// Serves as a cheap global "something changed" signal so on-demand views can detect
    /// when their last computed result is stale (see <see cref="ViewModels.RevisionTracker"/>).
    /// Not bumped while notifications are suppressed (project load/reset) — by design.
    /// </summary>
    public int Revision { get; private set; }

    private int _unreadCount;

    /// <summary>
    /// Number of history entries that have not yet been seen by the user.
    /// </summary>
    public int UnreadCount
    {
        get => _unreadCount;
        private set => SetProperty(ref _unreadCount, value);
    }

    /// <summary>
    /// Whether there are any unread notifications.
    /// </summary>
    public bool HasUnread => UnreadCount > 0;

    // ── Full suppression ──────────────────────────────────────────────────

    private int _suppressDepth;

    /// <summary>
    /// Begins a full suppression scope.  While active, all <see cref="Show"/>
    /// calls are silently discarded — no toasts and no history entries.
    /// <para>Use this during application startup and project load/reset to
    /// prevent initial-state diffs from flooding the notification center.</para>
    /// <para>Scopes nest: only when the outermost scope ends are notifications
    /// re-enabled.</para>
    /// </summary>
    public void BeginSuppress() => _suppressDepth++;

    /// <summary>
    /// Ends a full suppression scope.  Notifications resume once the
    /// outermost scope closes.
    /// </summary>
    public void EndSuppress()
    {
        if (_suppressDepth > 0) _suppressDepth--;
    }

    // ── Batch suppression ─────────────────────────────────────────────────

    private int _batchDepth;
    private AppNotification? _pendingBatchNotification;

    /// <summary>
    /// Begins a batch scope.  While at least one batch is active,
    /// <see cref="Show"/> calls are deferred: only the <em>last</em>
    /// notification submitted before <see cref="EndBatch"/> is actually
    /// displayed.  This prevents notification floods during cascade updates
    /// (e.g. a registry rebuild that triggers multiple CollectionChanged events).
    /// <para>Batch scopes nest: only when the outermost scope ends is the
    /// pending notification shown.</para>
    /// </summary>
    public void BeginBatch()
    {
        _batchDepth++;
    }

    /// <summary>
    /// Ends the current batch scope.  When the outermost scope closes and a
    /// pending notification exists, it is shown as a single toast.
    /// </summary>
    public void EndBatch()
    {
        if (_batchDepth <= 0) return;
        _batchDepth--;

        if (_batchDepth == 0 && _pendingBatchNotification is { } pending)
        {
            _pendingBatchNotification = null;
            DisplayNotification(pending);
        }
    }

    // ── Public API ────────────────────────────────────────────────────────

    /// <summary>
    /// Displays a toast notification and schedules its automatic removal after
    /// <see cref="AppNotification.Duration"/>.
    /// The notification is also added to <see cref="History"/>.
    /// <para>
    /// When a batch is active (see <see cref="BeginBatch"/>), the notification
    /// is deferred instead of shown immediately.  Only the last deferred
    /// notification is emitted when the outermost batch closes.
    /// </para>
    /// </summary>
    /// <param name="notification">The notification to display.</param>
    public void Show(AppNotification notification)
    {
        if (_suppressDepth > 0)
            return;

        if (_batchDepth > 0)
        {
            _pendingBatchNotification = notification;
            return;
        }

        DisplayNotification(notification);
    }

    /// <summary>
    /// Resets the <see cref="UnreadCount"/> to zero.
    /// Called when the user opens the Notification Center flyout.
    /// </summary>
    public void MarkAllRead()
    {
        UnreadCount = 0;
        OnPropertyChanged(nameof(HasUnread));
    }

    /// <summary>
    /// Removes all entries from the notification history and resets the unread count.
    /// </summary>
    public void ClearHistory()
    {
        History.Clear();
        UnreadCount = 0;
        OnPropertyChanged(nameof(HasUnread));
    }

    /// <summary>
    /// Convenience method: builds an <see cref="AppNotification"/> from a list of
    /// <see cref="ChangeImpactEntry"/> objects and displays it as a toast.
    /// Does nothing when <paramref name="entries"/> is empty.
    /// </summary>
    /// <param name="title">Short title describing the triggering action.</param>
    /// <param name="entries">Change-impact entries produced by the most recent diff.</param>
    /// <param name="source">Optional human-readable source tag shown in the footer.</param>
    public void ShowFromChangeImpact(
        string title,
        IEnumerable<ChangeImpactEntry> entries,
        string? source = null)
    {
        var list = entries.ToList();
        if (list.Count == 0)
            return;

        var lines  = BuildLines(list);
        var severity = list.Any(e => e.Severity == ChangeImpactSeverity.Warning)
            ? AppNotificationSeverity.Warning
            : list.Any(e => e.Severity == ChangeImpactSeverity.Notice)
                ? AppNotificationSeverity.Notice
                : AppNotificationSeverity.Info;

        Show(new AppNotification
        {
            Title    = title,
            Lines    = lines,
            Severity = severity,
            Source   = source,
        });
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    /// <summary>
    /// Unconditionally displays a notification: adds it to
    /// <see cref="ActiveNotifications"/> and <see cref="History"/>, then
    /// schedules auto-dismiss via a one-shot <see cref="DispatcherTimer"/>.
    /// <para>
    /// Both <see cref="Show"/> and <see cref="EndBatch"/> delegate to this
    /// method so that the actual display logic lives in a single place.
    /// </para>
    /// </summary>
    private void DisplayNotification(AppNotification notification)
    {
        ActiveNotifications.Add(notification);
        AddToHistory(notification);

        var timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = notification.Duration
        };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            ActiveNotifications.Remove(notification);
        };
        timer.Start();
    }

    /// <summary>
    /// Inserts a notification at the top of <see cref="History"/> and trims
    /// the collection to <see cref="MaxHistoryCount"/> entries.
    /// </summary>
    private void AddToHistory(AppNotification notification)
    {
        Revision++;
        History.Insert(0, notification);

        while (History.Count > MaxHistoryCount)
            History.RemoveAt(History.Count - 1);

        UnreadCount = Math.Min(UnreadCount + 1, MaxHistoryCount);
        OnPropertyChanged(nameof(HasUnread));
    }

    /// <summary>
    /// Summarises a list of <see cref="ChangeImpactEntry"/> into at most
    /// <c>maxLines</c> display lines.  IO entries are prioritised: at most
    /// <c>maxIoLines</c> concrete IO changes are shown; surplus IO entries
    /// are collapsed into a single "+ N weitere IO-Punkte" footer line.
    /// Non-IO entries are emitted first, then IO entries with their own cap.
    /// Any surplus non-IO entries get a general "… und N weitere" footer.
    /// </summary>
    private static IReadOnlyList<string> BuildLines(List<ChangeImpactEntry> entries)
    {
        const int maxLines   = 5;
        const int maxIoLines = 3;

        var nonIo = entries.Where(e => e.Category != ChangeImpactCategory.Io).ToList();
        var io    = entries.Where(e => e.Category == ChangeImpactCategory.Io).ToList();

        var lines = new List<string>();

        // Non-IO entries first.
        var nonIoShown = Math.Min(nonIo.Count, maxLines);
        foreach (var e in nonIo.Take(nonIoShown))
            lines.Add(e.DisplayLabel);

        // IO entries with their own cap.
        var remaining = Math.Max(maxLines - lines.Count, 0);
        var ioLimit   = Math.Min(remaining, maxIoLines);

        foreach (var e in io.Take(ioLimit))
            lines.Add(e.DisplayLabel);

        // Summarize surplus IO entries.
        var ioExtra = io.Count - ioLimit;
        if (ioExtra > 0)
            lines.Add($"+ {ioExtra} weitere IO-Punkte");

        // Summarize surplus non-IO entries.
        var nonIoExtra = nonIo.Count - nonIoShown;
        if (nonIoExtra > 0)
            lines.Add($"… und {nonIoExtra} weitere");

        return lines;
    }
}
