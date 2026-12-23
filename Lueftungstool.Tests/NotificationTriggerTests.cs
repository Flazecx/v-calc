using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.ObjectModel;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests that user-relevant actions in the ViewModel layer fire global
/// notifications via <see cref="AppNotificationService"/> and that the
/// batch-suppression mechanism prevents notification floods during cascade
/// updates.
/// </summary>
public class NotificationTriggerTests
{
    /// <summary>
    /// Creates a fresh <see cref="AppNotificationService"/> and clears the
    /// singleton so that tests are isolated from one another.
    /// </summary>
    private static AppNotificationService FreshService()
    {
        var svc = AppNotificationService.Instance;
        svc.ClearHistory();
        svc.ActiveNotifications.Clear();
        return svc;
    }

    // ── Batch suppression ────────────────────────────────────────────────

    [Fact]
    public void BeginBatch_SuppressesShow_EndBatch_EmitsLastNotification()
    {
        var svc = new AppNotificationService();

        svc.BeginBatch();

        svc.Show(new AppNotification
        {
            Title = "First",
            Duration = TimeSpan.Zero,
        });
        svc.Show(new AppNotification
        {
            Title = "Second",
            Duration = TimeSpan.Zero,
        });

        // During batch: nothing is shown yet
        Assert.Empty(svc.History);
        Assert.Empty(svc.ActiveNotifications);

        svc.EndBatch();

        // After batch: only the last notification is shown
        Assert.Single(svc.History);
        Assert.Equal("Second", svc.History[0].Title);
    }

    [Fact]
    public void NestedBatch_OnlyOutermostEndBatchEmits()
    {
        var svc = new AppNotificationService();

        svc.BeginBatch();
        svc.BeginBatch();

        svc.Show(new AppNotification { Title = "Inner", Duration = TimeSpan.Zero });

        svc.EndBatch(); // inner
        Assert.Empty(svc.History); // still suppressed

        svc.EndBatch(); // outer
        Assert.Single(svc.History);
        Assert.Equal("Inner", svc.History[0].Title);
    }

    [Fact]
    public void EndBatch_WithoutBegin_DoesNotThrow()
    {
        var svc = new AppNotificationService();
        svc.EndBatch(); // should be a no-op
        Assert.Empty(svc.History);
    }

    [Fact]
    public void Batch_NoPendingNotification_EndBatchDoesNothing()
    {
        var svc = new AppNotificationService();
        svc.BeginBatch();
        svc.EndBatch();
        Assert.Empty(svc.History);
    }

    [Fact]
    public void ShowFromChangeImpact_RespectsBatch()
    {
        var svc = new AppNotificationService();
        var entries = new[]
        {
            new ChangeImpactEntry
            {
                KindSymbol = "+",
                Subject = "TestComp",
                Category = ChangeImpactCategory.Component,
                Severity = ChangeImpactSeverity.Info,
            },
        };

        svc.BeginBatch();
        svc.ShowFromChangeImpact("Batched Title", entries, source: "Test");
        Assert.Empty(svc.History);

        svc.EndBatch();
        Assert.Single(svc.History);
        Assert.Equal("Batched Title", svc.History[0].Title);
    }

    // ── PlantComponentsViewModel notifications ───────────────────────────

    [Fact]
    public void AddComponent_FiresNotification()
    {
        var svc = FreshService();
        var registry = new ObservableCollection<PlantComponentEntry>();
        var vm = new PlantComponentsViewModel(registry);

        vm.NewComponentName = "Testventil";
        vm.AddComponentCommand.Execute(null);

        Assert.Contains(svc.History, n => n.Title == "Komponente hinzugefügt");
        Assert.Contains(svc.History, n => n.Lines.Any(l => l.Contains("Testventil")));
    }

    [Fact]
    public void RemoveSelected_FiresNotification()
    {
        var svc = FreshService();
        var entry = new PlantComponentEntry
        {
            Name = "ManualPart",
            Source = PlantComponentSource.Manual,
        };
        var registry = new ObservableCollection<PlantComponentEntry> { entry };
        var vm = new PlantComponentsViewModel(registry)
        {
            SelectedComponent = entry,
        };

        vm.RemoveSelectedCommand.Execute(null);

        Assert.Contains(svc.History, n => n.Title == "Komponente entfernt");
        Assert.Contains(svc.History, n => n.Lines.Any(l => l.Contains("ManualPart")));
    }

    [Fact]
    public void DeactivateSelected_FiresNotification()
    {
        var svc = FreshService();
        var entry = new PlantComponentEntry
        {
            Name = "AutoComp",
            Source = PlantComponentSource.SchemaDerived,
            IsActive = true,
        };
        var registry = new ObservableCollection<PlantComponentEntry> { entry };
        var vm = new PlantComponentsViewModel(registry)
        {
            SelectedComponent = entry,
        };

        vm.DeactivateSelectedCommand.Execute(null);

        Assert.Contains(svc.History, n => n.Title == "Komponente deaktiviert");
    }

    [Fact]
    public void SuppressSelected_FiresNotification()
    {
        var svc = FreshService();
        var entry = new PlantComponentEntry
        {
            Name = "SuppressMe",
            Source = PlantComponentSource.SchemaDerived,
            IsSuppressed = false,
        };
        var registry = new ObservableCollection<PlantComponentEntry> { entry };
        var vm = new PlantComponentsViewModel(registry)
        {
            SelectedComponent = entry,
        };

        vm.SuppressSelectedCommand.Execute(null);

        Assert.Contains(svc.History, n => n.Title == "Komponente unterdrückt");
    }

    [Fact]
    public void ReEnableSelected_FiresNotification()
    {
        var svc = FreshService();
        var entry = new PlantComponentEntry
        {
            Name = "ReEnable",
            Source = PlantComponentSource.SchemaDerived,
            IsActive = false,
        };
        var registry = new ObservableCollection<PlantComponentEntry> { entry };
        var vm = new PlantComponentsViewModel(registry)
        {
            SelectedComponent = entry,
        };

        vm.ReEnableSelectedCommand.Execute(null);

        Assert.Contains(svc.History, n => n.Title == "Komponente reaktiviert");
    }

    // ── MaintenanceDocumentViewModel interval notification ────────────────

    [Fact]
    public void WartungsIntervall_ManualChange_FiresNotification()
    {
        var svc = FreshService();
        var vm = new MaintenanceDocumentViewModel();

        // Initial value is "Jährlich"; change to trigger notification
        vm.WartungsIntervall = "Halbjährlich";

        Assert.Contains(svc.History, n => n.Title == "Wartungsintervall geändert");
        Assert.Contains(svc.History, n => n.Lines.Any(l =>
            l.Contains("Jährlich") && l.Contains("Halbjährlich")));
    }

    [Fact]
    public void WartungsIntervall_SameValue_NoNotification()
    {
        var svc = FreshService();
        var vm = new MaintenanceDocumentViewModel();
        int countBefore = svc.History.Count;

        // Set to same value as current
        vm.WartungsIntervall = vm.WartungsIntervall;

        Assert.Equal(countBefore, svc.History.Count);
    }

    // ── Component notification source tag ────────────────────────────────

    [Fact]
    public void AddComponent_Notification_HasKomponentenSource()
    {
        var svc = FreshService();
        var registry = new ObservableCollection<PlantComponentEntry>();
        var vm = new PlantComponentsViewModel(registry);

        vm.NewComponentName = "SourceTest";
        vm.AddComponentCommand.Execute(null);

        var notif = svc.History.FirstOrDefault(n => n.Title == "Komponente hinzugefügt");
        Assert.NotNull(notif);
        Assert.Equal("Komponenten", notif.Source);
    }

    // ── Persistent snapshot: IO changes detected across cascade ───────────

    [Fact]
    public void ApplySnapshot_DetectsIoAddedBeforeTakeSnapshot()
    {
        // Simulates the timing issue where UpdateIoList() adds the CO₂ sensor
        // *before* RebuildPlantComponentRegistry() calls TakeSnapshot().
        // The persistent baseline from the previous cycle must still be used.
        var svc = FreshService();
        var schema = new SchemaViewModel();
        var fd = new FunctionalDescriptionViewModel();
        var registry = new ObservableCollection<PlantComponentEntry>();
        var vm = new FunctionAndControlViewModel(schema, fd, "Test", registry);

        // Cycle 1: initial TakeSnapshot + ApplySnapshot establishes baseline (empty IO).
        vm.TakeSnapshot();
        vm.ApplySnapshot();
        svc.ClearHistory();

        // Now simulate the cascade: IO list is updated BEFORE TakeSnapshot is called
        // (mirroring how UpdateIoList() runs before RebuildPlantComponentRegistry()).
        schema.IoList.Add(new IoEntry
        {
            Tag         = "B-CO2",
            Bezeichnung = "CO₂-Sensor",
            Richtung    = IoRichtung.Eingang,
            Signal      = IoSignalTyp.Analog,
        });

        // Cycle 2: TakeSnapshot uses the persisted baseline (no CO₂), not the
        // already-updated IoList.
        vm.TakeSnapshot();
        vm.ApplySnapshot();

        Assert.Single(svc.History);
        var toast = svc.History[0];
        Assert.Contains(toast.Lines, l => l.Contains("CO₂-Sensor"));
    }

    [Fact]
    public void ApplySnapshot_DetectsIoRemovedBeforeTakeSnapshot()
    {
        var svc = FreshService();
        var schema = new SchemaViewModel();
        var fd = new FunctionalDescriptionViewModel();
        var registry = new ObservableCollection<PlantComponentEntry>();
        var vm = new FunctionAndControlViewModel(schema, fd, "Test", registry);

        // Establish baseline with a CO₂ sensor present.
        schema.IoList.Add(new IoEntry
        {
            Tag         = "B-CO2",
            Bezeichnung = "CO₂-Sensor",
            Richtung    = IoRichtung.Eingang,
            Signal      = IoSignalTyp.Analog,
        });
        vm.TakeSnapshot();
        vm.ApplySnapshot();
        svc.ClearHistory();

        // Simulate removal before TakeSnapshot.
        schema.IoList.Clear();

        vm.TakeSnapshot();
        vm.ApplySnapshot();

        Assert.Single(svc.History);
        var toast = svc.History[0];
        Assert.Contains(toast.Lines, l => l.Contains("CO₂-Sensor"));
    }

    [Fact]
    public void ApplySnapshot_NoChange_NoNotification()
    {
        var svc = FreshService();
        var schema = new SchemaViewModel();
        var fd = new FunctionalDescriptionViewModel();
        var registry = new ObservableCollection<PlantComponentEntry>();
        var vm = new FunctionAndControlViewModel(schema, fd, "Test", registry);

        schema.IoList.Add(new IoEntry
        {
            Tag         = "B-CO2",
            Bezeichnung = "CO₂-Sensor",
            Richtung    = IoRichtung.Eingang,
            Signal      = IoSignalTyp.Analog,
        });
        vm.TakeSnapshot();
        vm.ApplySnapshot();
        svc.ClearHistory();

        // Same state — no changes.
        vm.TakeSnapshot();
        vm.ApplySnapshot();

        Assert.Empty(svc.History);
    }
}
