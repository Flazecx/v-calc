using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for <see cref="AppNotificationService"/> focusing on:
/// <list type="bullet">
///   <item>One action produces exactly one notification (grouping).</item>
///   <item>Batch suppression groups cascading updates into a single toast.</item>
///   <item>Severity is correctly derived from <see cref="ChangeImpactEntry"/> entries.</item>
///   <item><see cref="ChangeImpactEntry"/> arrays are correctly mapped to <see cref="AppNotification"/>.</item>
/// </list>
/// </summary>
public class AppNotificationServiceTests
{
    private static AppNotificationService CreateService() => new();

    private static AppNotification MakeNotification(string title) => new()
    {
        Title = title,
        Lines = ["Detail"],
        Severity = AppNotificationSeverity.Info,
        Duration = TimeSpan.Zero,
    };

    // ── Grouping: one action → one notification ──────────────────────────

    [Fact]
    public void ShowFromChangeImpact_MultipleEntries_ProducesExactlyOneNotification()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "Comp1", Category = ChangeImpactCategory.Component, Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "+", Subject = "AI Sensor", Category = ChangeImpactCategory.Io, Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "−", Subject = "Comp2", Category = ChangeImpactCategory.Component, Severity = ChangeImpactSeverity.Notice },
            new ChangeImpactEntry { KindSymbol = "+", Subject = "DI Switch", Category = ChangeImpactCategory.Io, Severity = ChangeImpactSeverity.Info },
        };

        svc.ShowFromChangeImpact("Aktion ausgeführt", entries);

        Assert.Single(svc.History);
        Assert.Single(svc.ActiveNotifications);
    }

    [Fact]
    public void ShowFromChangeImpact_TwoSeparateCalls_ProducesTwoNotifications()
    {
        var svc = CreateService();
        var entries1 = new[] { new ChangeImpactEntry { KindSymbol = "+", Subject = "A", Severity = ChangeImpactSeverity.Info } };
        var entries2 = new[] { new ChangeImpactEntry { KindSymbol = "+", Subject = "B", Severity = ChangeImpactSeverity.Info } };

        svc.ShowFromChangeImpact("First", entries1);
        svc.ShowFromChangeImpact("Second", entries2);

        Assert.Equal(2, svc.History.Count);
        Assert.Equal(2, svc.ActiveNotifications.Count);
    }

    // ── Batch groups multiple ShowFromChangeImpact calls ─────────────────

    [Fact]
    public void Batch_MultipleShowFromChangeImpact_OnlyLastIsEmitted()
    {
        var svc = CreateService();
        var entries1 = new[] { new ChangeImpactEntry { KindSymbol = "+", Subject = "A", Severity = ChangeImpactSeverity.Info } };
        var entries2 = new[] { new ChangeImpactEntry { KindSymbol = "+", Subject = "B", Severity = ChangeImpactSeverity.Info } };

        svc.BeginBatch();
        svc.ShowFromChangeImpact("First", entries1);
        svc.ShowFromChangeImpact("Second", entries2);
        svc.EndBatch();

        Assert.Single(svc.History);
        Assert.Equal("Second", svc.History[0].Title);
    }

    [Fact]
    public void Batch_NoShowCalls_EndBatchDoesNotAddToHistory()
    {
        var svc = CreateService();

        svc.BeginBatch();
        svc.EndBatch();

        Assert.Empty(svc.History);
        Assert.Empty(svc.ActiveNotifications);
    }

    // ── Severity mapping ────────────────────────────────────────────────

    [Fact]
    public void ShowFromChangeImpact_AllInfoEntries_ResultsInInfoSeverity()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "X", Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "+", Subject = "Y", Severity = ChangeImpactSeverity.Info },
        };

        svc.ShowFromChangeImpact("Test", entries);

        Assert.Equal(AppNotificationSeverity.Info, svc.History[0].Severity);
    }

    [Fact]
    public void ShowFromChangeImpact_OneWarningEntry_EscalatesToWarning()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "A", Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "−", Subject = "B", Severity = ChangeImpactSeverity.Warning },
        };

        svc.ShowFromChangeImpact("Test", entries);

        Assert.Equal(AppNotificationSeverity.Warning, svc.History[0].Severity);
    }

    [Fact]
    public void ShowFromChangeImpact_NoticeWithoutWarning_ResultsInNotice()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "A", Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "−", Subject = "B", Severity = ChangeImpactSeverity.Notice },
        };

        svc.ShowFromChangeImpact("Test", entries);

        Assert.Equal(AppNotificationSeverity.Notice, svc.History[0].Severity);
    }

    [Fact]
    public void ShowFromChangeImpact_WarningTakesPrecedenceOverNotice()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "A", Severity = ChangeImpactSeverity.Notice },
            new ChangeImpactEntry { KindSymbol = "−", Subject = "B", Severity = ChangeImpactSeverity.Warning },
            new ChangeImpactEntry { KindSymbol = "+", Subject = "C", Severity = ChangeImpactSeverity.Info },
        };

        svc.ShowFromChangeImpact("Test", entries);

        Assert.Equal(AppNotificationSeverity.Warning, svc.History[0].Severity);
    }

    // ── Mapping: ChangeImpactEntry[] → AppNotification ──────────────────

    [Fact]
    public void ShowFromChangeImpact_TitleIsPassedThrough()
    {
        var svc = CreateService();
        var entries = new[] { new ChangeImpactEntry { KindSymbol = "+", Subject = "X", Severity = ChangeImpactSeverity.Info } };

        svc.ShowFromChangeImpact("Custom Title", entries);

        Assert.Equal("Custom Title", svc.History[0].Title);
    }

    [Fact]
    public void ShowFromChangeImpact_SourceIsPassedThrough()
    {
        var svc = CreateService();
        var entries = new[] { new ChangeImpactEntry { KindSymbol = "+", Subject = "X", Severity = ChangeImpactSeverity.Info } };

        svc.ShowFromChangeImpact("Title", entries, source: "MySource");

        Assert.Equal("MySource", svc.History[0].Source);
    }

    [Fact]
    public void ShowFromChangeImpact_SourceIsNull_WhenNotProvided()
    {
        var svc = CreateService();
        var entries = new[] { new ChangeImpactEntry { KindSymbol = "+", Subject = "X", Severity = ChangeImpactSeverity.Info } };

        svc.ShowFromChangeImpact("Title", entries);

        Assert.Null(svc.History[0].Source);
    }

    [Fact]
    public void ShowFromChangeImpact_EmptyList_DoesNotCreateNotification()
    {
        var svc = CreateService();

        svc.ShowFromChangeImpact("Title", Array.Empty<ChangeImpactEntry>());

        Assert.Empty(svc.History);
        Assert.Empty(svc.ActiveNotifications);
    }

    [Fact]
    public void ShowFromChangeImpact_LinesContainDisplayLabels()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "Ventilator", Category = ChangeImpactCategory.Component, Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "−", Subject = "Filter", Category = ChangeImpactCategory.Component, Severity = ChangeImpactSeverity.Notice },
        };

        svc.ShowFromChangeImpact("Update", entries);

        var toast = svc.History[0];
        Assert.Contains(toast.Lines, l => l.Contains("Ventilator"));
        Assert.Contains(toast.Lines, l => l.Contains("Filter"));
    }

    [Fact]
    public void ShowFromChangeImpact_TimestampIsSet()
    {
        var svc = CreateService();
        var before = DateTime.Now;
        var entries = new[] { new ChangeImpactEntry { KindSymbol = "+", Subject = "X", Severity = ChangeImpactSeverity.Info } };

        svc.ShowFromChangeImpact("Title", entries);

        var toast = svc.History[0];
        Assert.True(toast.Timestamp >= before);
        Assert.True(toast.Timestamp <= DateTime.Now);
    }
}
