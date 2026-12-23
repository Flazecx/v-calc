using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Wpf.Models.History;

/// <summary>
/// Kapselt eine Drag-Bearbeitung eines Hx-Punktes (ein Gerät, eine oder mehrere Parameteränderungen).
/// Speichert das Ziel-ViewModel, die alten und neuen Parameterwerte und kann Apply/Revert ausführen.
/// </summary>
public sealed class HxPointChange : IChange
{
    private readonly DeviceViewModel _device;

    // Each entry: (target dictionary, param key, previous value, new value)
    private readonly IReadOnlyList<(IDictionary<string, string> Dict, string Key, string? PreviousValue, string? NewValue)> _paramChanges;

    private readonly Action _afterChange;

    public string Description { get; }

    public HxPointChange(
        DeviceViewModel device,
        IReadOnlyList<(IDictionary<string, string> Dict, string Key, string? PreviousValue, string? NewValue)> paramChanges,
        Action afterChange)
    {
        _device = device;
        _paramChanges = paramChanges;
        _afterChange = afterChange;
        Description = $"Punkt im h-x-Diagramm verschoben ({device.Name})";
    }

    public void Apply()
    {
        foreach (var (dict, key, _, newValue) in _paramChanges)
        {
            if (newValue is null) dict.Remove(key);
            else dict[key] = newValue;
        }
        _device.NotifyParamsChanged();
        _afterChange();
    }

    public void Revert()
    {
        foreach (var (dict, key, previousValue, _) in _paramChanges)
        {
            if (previousValue is null) dict.Remove(key);
            else dict[key] = previousValue;
        }
        _device.NotifyParamsChanged();
        _afterChange();
    }
}
