namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Repräsentiert eine ausführbare und rückgängig machbare Aktion.
/// </summary>
public interface IUndoableCommand
{
    /// <summary>Beschreibung der Aktion (für UI-Tooltip z.B. "Rückgängig: Raum umbenennen")</summary>
    string Description { get; }

    /// <summary>Führt die Aktion aus.</summary>
    void Execute();

    /// <summary>Macht die Aktion rückgängig.</summary>
    void Undo();
}
