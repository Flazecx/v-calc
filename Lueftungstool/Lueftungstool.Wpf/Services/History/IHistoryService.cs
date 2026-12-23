using Lueftungstool.Wpf.Models.History;

namespace Lueftungstool.Wpf.Services.History;

/// <summary>
/// Verwaltet einen Undo/Redo-Stack für <see cref="IChange"/>-Objekte.
/// </summary>
public interface IHistoryService
{
    bool CanUndo { get; }
    bool CanRedo { get; }

    /// <summary>Führt die Änderung aus und legt sie auf den Undo-Stack.</summary>
    void Execute(IChange change);

    void Undo();
    void Redo();

    event EventHandler? HistoryChanged;
}
