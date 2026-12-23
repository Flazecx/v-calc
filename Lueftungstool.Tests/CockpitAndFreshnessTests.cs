using Lueftungstool.Wpf.Config;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Services.Pruefung;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests für das Dashboard-Cockpit (Vollständigkeits-Checkliste) und die einheitliche
/// Aktualität (Revisions-Zähler + RevisionTracker).
/// </summary>
public class CockpitAndFreshnessTests
{
    // ── Vollständigkeits-Checkliste ──────────────────────────────────────────

    [Fact]
    public void Checklist_EmptyProject_OnlyErrorFreeStepIsDone()
    {
        var input = new VollstaendigkeitInput(
            HasSachbearbeiter: false, HasStandort: false,
            RoomCount: 0, RoomsIncomplete: 0,
            AnlagenCount: 0, FirstAnlageWithoutDevicesIndex: -1,
            HasOpenErrors: false);

        var steps = ProjektVollstaendigkeitService.Build(input);

        Assert.Equal(6, steps.Count);
        Assert.False(steps[0].IsDone); // Projektdaten
        Assert.False(steps[1].IsDone); // Räume angelegt
        Assert.False(steps[2].IsDone); // Räume vollständig
        Assert.False(steps[3].IsDone); // Anlagen angelegt
        Assert.False(steps[4].IsDone); // Geräte
        Assert.True(steps[5].IsDone);  // keine offenen Fehler (es gibt keine)
    }

    [Fact]
    public void Checklist_CompleteProject_AllStepsDone()
    {
        var input = new VollstaendigkeitInput(
            HasSachbearbeiter: true, HasStandort: true,
            RoomCount: 3, RoomsIncomplete: 0,
            AnlagenCount: 2, FirstAnlageWithoutDevicesIndex: -1,
            HasOpenErrors: false);

        var steps = ProjektVollstaendigkeitService.Build(input);

        Assert.All(steps, s => Assert.True(s.IsDone));
    }

    [Fact]
    public void Checklist_NavTargets_AreCorrect()
    {
        var input = new VollstaendigkeitInput(
            HasSachbearbeiter: true, HasStandort: true,
            RoomCount: 1, RoomsIncomplete: 0,
            AnlagenCount: 2, FirstAnlageWithoutDevicesIndex: 1, // 2. Anlage ohne Geräte
            HasOpenErrors: true);

        var steps = ProjektVollstaendigkeitService.Build(input);

        Assert.Equal(NavigationIndex.Projekt_Projektdaten, steps[0].NavTarget);
        Assert.Equal(NavigationIndex.Projekt_Raumbuch_Tab, steps[1].NavTarget);
        Assert.Equal(NavigationIndex.Projekt_Anlagenaufteilung, steps[3].NavTarget);

        var geraete = steps[4];
        Assert.False(geraete.IsDone);
        Assert.Equal(1, geraete.AnlageIndex);
        Assert.Equal(NavigationIndex.Anlage_Schema, geraete.NavTarget);

        var fehlerStep = steps[5];
        Assert.False(fehlerStep.IsDone); // HasOpenErrors == true
        Assert.Equal(NavigationIndex.Projekt_Pruefbericht, fehlerStep.NavTarget);
    }

    [Fact]
    public void Checklist_IncompleteRooms_MarksRoomsStepOpen()
    {
        var input = new VollstaendigkeitInput(
            HasSachbearbeiter: true, HasStandort: true,
            RoomCount: 4, RoomsIncomplete: 2,
            AnlagenCount: 1, FirstAnlageWithoutDevicesIndex: -1,
            HasOpenErrors: false);

        var steps = ProjektVollstaendigkeitService.Build(input);

        Assert.True(steps[1].IsDone);   // Räume angelegt
        Assert.False(steps[2].IsDone);  // aber nicht vollständig
        Assert.NotNull(steps[2].Hint);
    }

    // ── RevisionTracker ──────────────────────────────────────────────────────

    [Fact]
    public void RevisionTracker_IsStale_TracksRevisionChanges()
    {
        int rev = 0;
        var tracker = new RevisionTracker(() => rev);

        Assert.True(tracker.IsStale); // vor der ersten Berechnung

        tracker.MarkFresh();
        Assert.False(tracker.IsStale);

        rev++;
        Assert.True(tracker.IsStale);

        tracker.MarkFresh();
        Assert.False(tracker.IsStale);
    }

    // ── AppNotificationService.Revision ──────────────────────────────────────

    [Fact]
    public void AppNotificationService_Revision_IncrementsPerRecordedNotification()
    {
        var svc = new AppNotificationService();
        Assert.Equal(0, svc.Revision);

        svc.Show(new AppNotification { Title = "A", Lines = new[] { "x" } });
        Assert.Equal(1, svc.Revision);

        svc.Show(new AppNotification { Title = "B", Lines = new[] { "y" } });
        Assert.Equal(2, svc.Revision);
    }

    [Fact]
    public void AppNotificationService_Revision_NotBumpedWhileSuppressed()
    {
        var svc = new AppNotificationService();
        svc.BeginSuppress();
        svc.Show(new AppNotification { Title = "A", Lines = new[] { "x" } });
        svc.EndSuppress();

        Assert.Equal(0, svc.Revision);
    }
}
