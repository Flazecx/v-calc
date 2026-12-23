using Lueftungstool.Wpf.Models.History;
using Lueftungstool.Wpf.Services.History;

namespace Lueftungstool.Tests.History;

public class HistoryServiceTests
{
    /// <summary>Simple tracking IChange implementation for tests.</summary>
    private sealed class TrackingChange : IChange
    {
        public string Description => "Test change";
        public int ApplyCount { get; private set; }
        public int RevertCount { get; private set; }

        public void Apply() => ApplyCount++;
        public void Revert() => RevertCount++;
    }

    [Fact]
    public void Execute_CallsApplyOnChange()
    {
        var svc = new HistoryService();
        var change = new TrackingChange();

        svc.Execute(change);

        Assert.Equal(1, change.ApplyCount);
    }

    [Fact]
    public void Execute_PushesToUndoStack()
    {
        var svc = new HistoryService();

        Assert.False(svc.CanUndo);

        svc.Execute(new TrackingChange());

        Assert.True(svc.CanUndo);
    }

    [Fact]
    public void Execute_ClearsRedoStack()
    {
        var svc = new HistoryService();
        var first = new TrackingChange();
        svc.Execute(first);
        svc.Undo();             // pushes first to redo
        Assert.True(svc.CanRedo);

        svc.Execute(new TrackingChange()); // should clear redo

        Assert.False(svc.CanRedo);
    }

    [Fact]
    public void Undo_CallsRevertAndMovesToRedoStack()
    {
        var svc = new HistoryService();
        var change = new TrackingChange();
        svc.Execute(change);

        svc.Undo();

        Assert.Equal(1, change.RevertCount);
        Assert.False(svc.CanUndo);
        Assert.True(svc.CanRedo);
    }

    [Fact]
    public void Redo_CallsApplyAgainAndMovesToUndoStack()
    {
        var svc = new HistoryService();
        var change = new TrackingChange();
        svc.Execute(change);
        svc.Undo();

        svc.Redo();

        Assert.Equal(2, change.ApplyCount); // Execute + Redo
        Assert.True(svc.CanUndo);
        Assert.False(svc.CanRedo);
    }

    [Fact]
    public void Undo_WhenStackEmpty_DoesNothing()
    {
        var svc = new HistoryService();
        // Should not throw
        svc.Undo();
        Assert.False(svc.CanUndo);
    }

    [Fact]
    public void Redo_WhenStackEmpty_DoesNothing()
    {
        var svc = new HistoryService();
        // Should not throw
        svc.Redo();
        Assert.False(svc.CanRedo);
    }

    [Fact]
    public void Execute_RaisesHistoryChanged()
    {
        var svc = new HistoryService();
        var raised = false;
        svc.HistoryChanged += (_, _) => raised = true;

        svc.Execute(new TrackingChange());

        Assert.True(raised);
    }

    [Fact]
    public void Undo_RaisesHistoryChanged()
    {
        var svc = new HistoryService();
        svc.Execute(new TrackingChange());
        var raised = false;
        svc.HistoryChanged += (_, _) => raised = true;

        svc.Undo();

        Assert.True(raised);
    }
}
