using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using System.Collections.ObjectModel;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel for the global Notification Center flyout in <c>MainWindow</c>.
/// <para>
/// Exposes the <see cref="AppNotificationService.History"/> (last 15 entries,
/// newest first) and provides commands to toggle the flyout, mark all entries
/// as read, and clear the history.
/// </para>
/// </summary>
public partial class NotificationCenterViewModel : ObservableObject
{
    private readonly AppNotificationService _service;

    [ObservableProperty] private bool isFlyoutOpen;

    public NotificationCenterViewModel() : this(AppNotificationService.Instance) { }

    public NotificationCenterViewModel(AppNotificationService service)
    {
        _service = service;
    }

    /// <summary>Notification history (newest first, max 15 entries).</summary>
    public ObservableCollection<AppNotification> History => _service.History;

    /// <summary>Number of unread notifications (for badge display).</summary>
    public int UnreadCount => _service.UnreadCount;

    /// <summary>Whether there are any unread notifications.</summary>
    public bool HasUnread => _service.HasUnread;

    /// <summary>Whether the history contains any entries.</summary>
    public bool HasEntries => _service.History.Count > 0;

    /// <summary>Whether the history is empty (for empty-state message).</summary>
    public bool IsEmpty => _service.History.Count == 0;

    [RelayCommand]
    private void ToggleFlyout()
    {
        IsFlyoutOpen = !IsFlyoutOpen;
    }

    [RelayCommand]
    private void ClearHistory()
    {
        _service.ClearHistory();
        OnPropertyChanged(nameof(UnreadCount));
        OnPropertyChanged(nameof(HasUnread));
        OnPropertyChanged(nameof(HasEntries));
        OnPropertyChanged(nameof(IsEmpty));
    }

    partial void OnIsFlyoutOpenChanged(bool value)
    {
        if (value)
        {
            _service.MarkAllRead();
            OnPropertyChanged(nameof(UnreadCount));
            OnPropertyChanged(nameof(HasUnread));
        }
    }

    /// <summary>
    /// Called by the service (or externally) to refresh badge-related properties
    /// after a new notification is added.
    /// </summary>
    public void RefreshBadge()
    {
        OnPropertyChanged(nameof(UnreadCount));
        OnPropertyChanged(nameof(HasUnread));
        OnPropertyChanged(nameof(HasEntries));
        OnPropertyChanged(nameof(IsEmpty));
    }
}
