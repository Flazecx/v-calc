using Lueftungstool.Wpf.Models.History;

namespace Lueftungstool.Wpf.Services.History;

/// <summary>
/// Implementierung des Undo/Redo-Dienstes mit zwei Stacks.
/// </summary>
public sealed class HistoryService : IHistoryService
{
    private readonly Stack<IChange> _undoStack = new();
    private readonly Stack<IChange> _redoStack = new();

    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;

    public string? UndoDescription => _undoStack.TryPeek(out var schritt) ? schritt.Description : null;
    public string? RedoDescription => _redoStack.TryPeek(out var schritt) ? schritt.Description : null;

    public event EventHandler? HistoryChanged;

    public void Execute(IChange change)
    {
        change.Apply();
        _undoStack.Push(change);
        _redoStack.Clear();
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Undo()
    {
        if (!CanUndo) return;
        var change = _undoStack.Pop();
        change.Revert();
        _redoStack.Push(change);
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Redo()
    {
        if (!CanRedo) return;
        var change = _redoStack.Pop();
        change.Apply();
        _undoStack.Push(change);
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        if (!CanUndo && !CanRedo) return;
        _undoStack.Clear();
        _redoStack.Clear();
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }
}
