using Lueftungstool.Wpf.Models.History;

namespace Lueftungstool.Wpf.Services.History;

/// <summary>
/// Verwaltet einen Undo/Redo-Stack für <see cref="IChange"/>-Objekte.
/// </summary>
public interface IHistoryService
{
    bool CanUndo { get; }
    bool CanRedo { get; }

    /// <summary>Was «Rückgängig» als Nächstes zurücknimmt; <c>null</c>, wenn es nichts gibt.</summary>
    string? UndoDescription { get; }

    /// <summary>Was «Wiederholen» als Nächstes wieder herstellt; <c>null</c>, wenn es nichts gibt.</summary>
    string? RedoDescription { get; }

    /// <summary>Führt die Änderung aus und legt sie auf den Undo-Stack.</summary>
    void Execute(IChange change);

    void Undo();
    void Redo();

    /// <summary>Verwirft alle Schritte – etwa, wenn ein anderes Projekt geladen wird.</summary>
    void Clear();

    event EventHandler? HistoryChanged;
}
