using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the Notification Center history feature:
/// <list type="bullet">
///   <item>History is capped at 15 entries.</item>
///   <item>Newest entries appear first.</item>
///   <item>Unread count tracks new entries and resets on mark-read.</item>
///   <item>Clear removes all history.</item>
/// </list>
/// </summary>
public class NotificationCenterTests
{
    private static AppNotificationService CreateService() => new();

    private static AppNotification MakeNotification(string title) => new()
    {
        Title = title,
        Lines = ["Detail line"],
        Severity = AppNotificationSeverity.Info,
        // Use zero duration so no DispatcherTimer fires (no Dispatcher in test).
        Duration = TimeSpan.Zero,
    };

    // ── History basics ───────────────────────────────────────────────────

    [Fact]
    public void Show_AddsToHistory()
    {
        var svc = CreateService();
        svc.Show(MakeNotification("A"));

        Assert.Single(svc.History);
        Assert.Equal("A", svc.History[0].Title);
    }

    [Fact]
    public void History_NewestFirst()
    {
        var svc = CreateService();
        svc.Show(MakeNotification("First"));
        svc.Show(MakeNotification("Second"));

        Assert.Equal("Second", svc.History[0].Title);
        Assert.Equal("First", svc.History[1].Title);
    }

    [Fact]
    public void History_CappedAtMaxCount()
    {
        var svc = CreateService();

        for (int i = 0; i < 20; i++)
            svc.Show(MakeNotification($"N{i}"));

        Assert.Equal(AppNotificationService.MaxHistoryCount, svc.History.Count);
        // Newest entry should be the last one added
        Assert.Equal("N19", svc.History[0].Title);
        // Oldest surviving entry
        Assert.Equal("N5", svc.History[^1].Title);
    }

    // ── Unread tracking ──────────────────────────────────────────────────

    [Fact]
    public void UnreadCount_IncrementsOnShow()
    {
        var svc = CreateService();
        Assert.Equal(0, svc.UnreadCount);

        svc.Show(MakeNotification("A"));
        Assert.Equal(1, svc.UnreadCount);
        Assert.True(svc.HasUnread);

        svc.Show(MakeNotification("B"));
        Assert.Equal(2, svc.UnreadCount);
    }

    [Fact]
    public void MarkAllRead_ResetsUnreadCount()
    {
        var svc = CreateService();
        svc.Show(MakeNotification("A"));
        svc.Show(MakeNotification("B"));

        svc.MarkAllRead();
        Assert.Equal(0, svc.UnreadCount);
        Assert.False(svc.HasUnread);
    }

    [Fact]
    public void UnreadCount_CappedAtMaxHistoryCount()
    {
        var svc = CreateService();

        for (int i = 0; i < 20; i++)
            svc.Show(MakeNotification($"N{i}"));

        Assert.Equal(AppNotificationService.MaxHistoryCount, svc.UnreadCount);
    }

    // ── ClearHistory ─────────────────────────────────────────────────────

    [Fact]
    public void ClearHistory_RemovesAllEntries()
    {
        var svc = CreateService();
        svc.Show(MakeNotification("A"));
        svc.Show(MakeNotification("B"));

        svc.ClearHistory();

        Assert.Empty(svc.History);
        Assert.Equal(0, svc.UnreadCount);
        Assert.False(svc.HasUnread);
    }

    // ── ViewModel ────────────────────────────────────────────────────────

    [Fact]
    public void ViewModel_ExposesHistory()
    {
        var svc = CreateService();
        var vm = new NotificationCenterViewModel(svc);

        svc.Show(MakeNotification("A"));

        Assert.Single(vm.History);
        Assert.Equal("A", vm.History[0].Title);
    }

    [Fact]
    public void ViewModel_RefreshBadge_UpdatesProperties()
    {
        var svc = CreateService();
        var vm = new NotificationCenterViewModel(svc);

        svc.Show(MakeNotification("A"));
        vm.RefreshBadge();

        Assert.True(vm.HasUnread);
        Assert.Equal(1, vm.UnreadCount);
        Assert.True(vm.HasEntries);
        Assert.False(vm.IsEmpty);
    }

    [Fact]
    public void ViewModel_ClearHistory_ResetsState()
    {
        var svc = CreateService();
        var vm = new NotificationCenterViewModel(svc);
        svc.Show(MakeNotification("A"));
        vm.RefreshBadge();

        vm.ClearHistoryCommand.Execute(null);

        Assert.Empty(vm.History);
        Assert.False(vm.HasEntries);
        Assert.True(vm.IsEmpty);
        Assert.Equal(0, vm.UnreadCount);
    }

    // ── ShowFromChangeImpact (ChangeImpactEntry[] → AppNotification) ─────

    [Fact]
    public void ShowFromChangeImpact_EmptyEntries_DoesNothing()
    {
        var svc = CreateService();

        svc.ShowFromChangeImpact("Title", Array.Empty<ChangeImpactEntry>());

        Assert.Empty(svc.History);
        Assert.Empty(svc.ActiveNotifications);
    }

    [Fact]
    public void ShowFromChangeImpact_CreatesToastWithTitleAndLines()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "Zuluftventilator", Category = ChangeImpactCategory.Component, Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "+", Subject = "AI.ZUL.TEMP",      Category = ChangeImpactCategory.Io,        Severity = ChangeImpactSeverity.Info },
        };

        svc.ShowFromChangeImpact("Lufterhitzer hinzugefügt", entries);

        Assert.Single(svc.History);
        var toast = svc.History[0];
        Assert.Equal("Lufterhitzer hinzugefügt", toast.Title);
        Assert.Equal(2, toast.Lines.Count);
        Assert.Contains(toast.Lines, l => l.Contains("Zuluftventilator"));
        Assert.Contains(toast.Lines, l => l.Contains("AI.ZUL.TEMP"));
    }

    [Fact]
    public void ShowFromChangeImpact_SeverityDerivedFromEntries_Warning()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "A", Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "−", Subject = "B", Severity = ChangeImpactSeverity.Warning },
        };

        svc.ShowFromChangeImpact("Mixed", entries);

        Assert.Equal(AppNotificationSeverity.Warning, svc.History[0].Severity);
    }

    [Fact]
    public void ShowFromChangeImpact_SeverityDerivedFromEntries_Notice()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "A", Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "−", Subject = "B", Severity = ChangeImpactSeverity.Notice },
        };

        svc.ShowFromChangeImpact("Mixed", entries);

        Assert.Equal(AppNotificationSeverity.Notice, svc.History[0].Severity);
    }

    [Fact]
    public void ShowFromChangeImpact_SeverityDerivedFromEntries_InfoOnly()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "A", Severity = ChangeImpactSeverity.Info },
        };

        svc.ShowFromChangeImpact("Info", entries);

        Assert.Equal(AppNotificationSeverity.Info, svc.History[0].Severity);
    }

    [Fact]
    public void ShowFromChangeImpact_SourceTagPassedThrough()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "X", Severity = ChangeImpactSeverity.Info },
        };

        svc.ShowFromChangeImpact("Title", entries, source: "Funktion & Regelung");

        Assert.Equal("Funktion & Regelung", svc.History[0].Source);
    }

    [Fact]
    public void ShowFromChangeImpact_ManyEntries_CompactsWithFooter()
    {
        var svc = CreateService();
        var entries = Enumerable.Range(1, 8)
            .Select(i => new ChangeImpactEntry
            {
                KindSymbol = "+",
                Subject = $"Item{i}",
                Severity = ChangeImpactSeverity.Info,
            })
            .ToArray();

        svc.ShowFromChangeImpact("Bulk", entries);

        var toast = svc.History[0];
        // Max 5 detail lines + 1 footer = 6 lines total
        Assert.True(toast.Lines.Count <= 6, $"Expected at most 6 lines but got {toast.Lines.Count}");
        Assert.Contains(toast.Lines, l => l.Contains("weitere"));
    }

    [Fact]
    public void ShowFromChangeImpact_ExactlyMaxLines_NoFooter()
    {
        var svc = CreateService();
        var entries = Enumerable.Range(1, 5)
            .Select(i => new ChangeImpactEntry
            {
                KindSymbol = "+",
                Subject = $"Item{i}",
                Severity = ChangeImpactSeverity.Info,
            })
            .ToArray();

        svc.ShowFromChangeImpact("Exact", entries);

        var toast = svc.History[0];
        Assert.Equal(5, toast.Lines.Count);
        Assert.DoesNotContain(toast.Lines, l => l.Contains("weitere"));
    }

    [Fact]
    public void ShowFromChangeImpact_OneAction_OneSingleToast()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "Comp1", Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "+", Subject = "IO1",   Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "−", Subject = "Comp2", Severity = ChangeImpactSeverity.Notice },
        };

        svc.ShowFromChangeImpact("Aktion", entries);

        // One user action = one toast, not three separate toasts
        Assert.Single(svc.History);
        Assert.Single(svc.ActiveNotifications);
    }

    // ── IO summarization in BuildLines ──────────────────────────────────

    [Fact]
    public void ShowFromChangeImpact_ManyIoEntries_SummarizesWithIoFooter()
    {
        var svc = CreateService();
        var entries = Enumerable.Range(1, 6)
            .Select(i => new ChangeImpactEntry
            {
                KindSymbol = "+",
                Subject    = $"AI Sensor{i}",
                Category   = ChangeImpactCategory.Io,
                Severity   = ChangeImpactSeverity.Info,
            })
            .ToArray();

        svc.ShowFromChangeImpact("IO-Test", entries);

        var toast = svc.History[0];
        // Max 3 IO lines shown + 1 IO summary = 4 lines total
        Assert.Equal(4, toast.Lines.Count);
        Assert.Contains(toast.Lines, l => l.Contains("3 weitere IO-Punkte"));
    }

    [Fact]
    public void ShowFromChangeImpact_MixedComponentsAndIo_ShowsBothWithIoSummary()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "Ventilator",  Category = ChangeImpactCategory.Component, Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "+", Subject = "AI Sensor1",  Category = ChangeImpactCategory.Io,        Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "+", Subject = "DI Schalter", Category = ChangeImpactCategory.Io,        Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "+", Subject = "AO Ventil",   Category = ChangeImpactCategory.Io,        Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "+", Subject = "DO Freigabe", Category = ChangeImpactCategory.Io,        Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "+", Subject = "AI Sensor2",  Category = ChangeImpactCategory.Io,        Severity = ChangeImpactSeverity.Info },
        };

        svc.ShowFromChangeImpact("Mixed", entries);

        var toast = svc.History[0];
        Assert.Contains(toast.Lines, l => l.Contains("Ventilator"));
        Assert.Contains(toast.Lines, l => l.Contains("2 weitere IO-Punkte"));
    }

    [Fact]
    public void ShowFromChangeImpact_FewIoEntries_NoSummary()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "AI Sensor1",  Category = ChangeImpactCategory.Io, Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "+", Subject = "DI Schalter", Category = ChangeImpactCategory.Io, Severity = ChangeImpactSeverity.Info },
        };

        svc.ShowFromChangeImpact("Few IO", entries);

        var toast = svc.History[0];
        Assert.Equal(2, toast.Lines.Count);
        Assert.DoesNotContain(toast.Lines, l => l.Contains("weitere"));
    }
}
