using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Wpf.Commands;

/// <summary>
/// Generischer Command für Property-Änderungen (z.B. Raum umbenennen, Fläche ändern).
/// </summary>
public class ChangePropertyCommand<T> : IUndoableCommand
{
    private readonly Action<T> _setter;
    private readonly T _oldValue;
    private readonly T _newValue;

    public string Description { get; }

    public ChangePropertyCommand(string description, Action<T> setter, T oldValue, T newValue)
    {
        Description = description;
        _setter = setter;
        _oldValue = oldValue;
        _newValue = newValue;
    }

    public void Execute() => _setter(_newValue);
    public void Undo() => _setter(_oldValue);
}
