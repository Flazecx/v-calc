using System;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Tracks whether a computed result is stale relative to a monotonic revision counter
/// (typically <see cref="Services.AppNotificationService.Revision"/>). A view-model calls
/// <see cref="MarkFresh"/> after (re)computing; <see cref="IsStale"/> then reports true once the
/// underlying revision has advanced again.
/// </summary>
public sealed class RevisionTracker
{
    private readonly Func<int> _current;
    private int _last = int.MinValue; // stale until the first MarkFresh()

    public RevisionTracker(Func<int> current) => _current = current;

    /// <summary>Records the current revision as the freshly-computed baseline.</summary>
    public void MarkFresh() => _last = _current();

    /// <summary>True when the revision has advanced since the last <see cref="MarkFresh"/>.</summary>
    public bool IsStale => _last != _current();
}
