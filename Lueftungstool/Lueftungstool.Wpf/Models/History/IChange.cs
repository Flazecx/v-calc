namespace Lueftungstool.Wpf.Models.History;

/// <summary>
/// Repräsentiert eine anwendbare und umkehrbare Änderung (Command/Memento-Pattern).
/// </summary>
public interface IChange
{
    /// <summary>Kurzbeschreibung der Änderung (z.B. für Undo-Tooltip).</summary>
    string Description { get; }

    /// <summary>Führt die Änderung aus (oder erneut aus).</summary>
    void Apply();

    /// <summary>Macht die Änderung rückgängig.</summary>
    void Revert();
}
