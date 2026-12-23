using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the notification history management in <see cref="AppNotificationService"/>:
/// <list type="bullet">
///   <item>History is capped at exactly <see cref="AppNotificationService.MaxHistoryCount"/> (15) entries.</item>
///   <item>Oldest entries are discarded when the limit is exceeded.</item>
///   <item>Newest entries always appear at position 0.</item>
///   <item>Boundary conditions around the limit are handled correctly.</item>
/// </list>
/// </summary>
public class NotificationCenterHistoryTests
{
    private static AppNotificationService CreateService() => new();

    private static AppNotification MakeNotification(string title) => new()
    {
        Title = title,
        Lines = ["Detail"],
        Severity = AppNotificationSeverity.Info,
        Duration = TimeSpan.Zero,
    };

    // ── MaxHistoryCount constant ─────────────────────────────────────────

    [Fact]
    public void MaxHistoryCount_IsExactly15()
    {
        Assert.Equal(15, AppNotificationService.MaxHistoryCount);
    }

    // ── History limit enforcement ────────────────────────────────────────

    [Fact]
    public void History_AtExactLimit_ContainsAllEntries()
    {
        var svc = CreateService();

        for (int i = 0; i < AppNotificationService.MaxHistoryCount; i++)
            svc.Show(MakeNotification($"N{i}"));

        Assert.Equal(AppNotificationService.MaxHistoryCount, svc.History.Count);
    }

    [Fact]
    public void History_ExceedLimitByOne_TrimsToMax()
    {
        var svc = CreateService();
        var total = AppNotificationService.MaxHistoryCount + 1;

        for (int i = 0; i < total; i++)
            svc.Show(MakeNotification($"N{i}"));

        Assert.Equal(AppNotificationService.MaxHistoryCount, svc.History.Count);
    }

    [Fact]
    public void History_LargeOverflow_StillCappedAtMax()
    {
        var svc = CreateService();

        for (int i = 0; i < 50; i++)
            svc.Show(MakeNotification($"N{i}"));

        Assert.Equal(AppNotificationService.MaxHistoryCount, svc.History.Count);
    }

    // ── Oldest entries discarded ─────────────────────────────────────────

    [Fact]
    public void History_OldestEntryDiscarded_WhenLimitExceeded()
    {
        var svc = CreateService();
        var total = AppNotificationService.MaxHistoryCount + 5;

        for (int i = 0; i < total; i++)
            svc.Show(MakeNotification($"N{i}"));

        // The first 5 entries (N0–N4) should be gone
        for (int i = 0; i < 5; i++)
            Assert.DoesNotContain(svc.History, n => n.Title == $"N{i}");
    }

    [Fact]
    public void History_OldestSurvivingEntry_IsCorrect()
    {
        var svc = CreateService();
        var total = AppNotificationService.MaxHistoryCount + 3;

        for (int i = 0; i < total; i++)
            svc.Show(MakeNotification($"N{i}"));

        // Oldest surviving entry is at the bottom of the list
        Assert.Equal("N3", svc.History[^1].Title);
    }

    // ── Newest entries first ─────────────────────────────────────────────

    [Fact]
    public void History_NewestEntry_IsAlwaysFirst()
    {
        var svc = CreateService();

        for (int i = 0; i < 20; i++)
            svc.Show(MakeNotification($"N{i}"));

        Assert.Equal("N19", svc.History[0].Title);
    }

    [Fact]
    public void History_OrderIsNewestToOldest()
    {
        var svc = CreateService();

        for (int i = 0; i < 10; i++)
            svc.Show(MakeNotification($"N{i}"));

        for (int i = 0; i < svc.History.Count - 1; i++)
        {
            // Each title has a higher index (newer) than the next one
            var current = int.Parse(svc.History[i].Title[1..]);
            var next = int.Parse(svc.History[i + 1].Title[1..]);
            Assert.True(current > next, $"Expected {svc.History[i].Title} > {svc.History[i + 1].Title}");
        }
    }

    [Fact]
    public void History_AfterOverflow_OrderStillNewestFirst()
    {
        var svc = CreateService();

        for (int i = 0; i < 25; i++)
            svc.Show(MakeNotification($"N{i}"));

        // Verify full ordering after overflow
        Assert.Equal("N24", svc.History[0].Title);
        Assert.Equal("N10", svc.History[^1].Title);

        for (int i = 0; i < svc.History.Count - 1; i++)
        {
            var current = int.Parse(svc.History[i].Title[1..]);
            var next = int.Parse(svc.History[i + 1].Title[1..]);
            Assert.True(current > next);
        }
    }

    // ── Unread count tracks correctly with overflow ──────────────────────

    [Fact]
    public void UnreadCount_NeverExceedsMaxHistoryCount()
    {
        var svc = CreateService();

        for (int i = 0; i < 30; i++)
            svc.Show(MakeNotification($"N{i}"));

        Assert.True(svc.UnreadCount <= AppNotificationService.MaxHistoryCount);
    }

    [Fact]
    public void UnreadCount_AfterMarkRead_ThenNewEntry_IsOne()
    {
        var svc = CreateService();
        svc.Show(MakeNotification("A"));
        svc.Show(MakeNotification("B"));
        svc.MarkAllRead();

        svc.Show(MakeNotification("C"));

        Assert.Equal(1, svc.UnreadCount);
    }

    // ── ClearHistory after overflow ──────────────────────────────────────

    [Fact]
    public void ClearHistory_AfterOverflow_RemovesEverything()
    {
        var svc = CreateService();

        for (int i = 0; i < 20; i++)
            svc.Show(MakeNotification($"N{i}"));

        svc.ClearHistory();

        Assert.Empty(svc.History);
        Assert.Equal(0, svc.UnreadCount);
        Assert.False(svc.HasUnread);
    }

    [Fact]
    public void History_AfterClearAndRefill_RestartsCleanly()
    {
        var svc = CreateService();

        for (int i = 0; i < 20; i++)
            svc.Show(MakeNotification($"Old{i}"));

        svc.ClearHistory();

        for (int i = 0; i < 5; i++)
            svc.Show(MakeNotification($"New{i}"));

        Assert.Equal(5, svc.History.Count);
        Assert.Equal("New4", svc.History[0].Title);
        Assert.Equal("New0", svc.History[^1].Title);
    }
}
