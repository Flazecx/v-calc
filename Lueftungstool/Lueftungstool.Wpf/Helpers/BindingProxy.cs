using System.Windows;

namespace Lueftungstool.Wpf.Helpers;

/// <summary>
/// Erlaubt Bindings auf Objekte, die NICHT im Visual-/Logical-Tree liegen (klassisch:
/// <c>DataGridColumn.Visibility</c>). In den Resources platziert, trägt der Proxy den DataContext
/// über den Freezable-Inheritance-Context und stellt ihn via <see cref="Data"/> als feste
/// Binding-Source bereit (<c>Source={StaticResource ...}</c>), unabhängig vom DataContext-Vererbungspfad.
/// </summary>
public sealed class BindingProxy : Freezable
{
    protected override Freezable CreateInstanceCore() => new BindingProxy();

    public object? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public static readonly DependencyProperty DataProperty =
        DependencyProperty.Register(nameof(Data), typeof(object), typeof(BindingProxy),
            new UIPropertyMetadata(null));
}
