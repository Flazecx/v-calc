using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Lueftungstool.Wpf.Converters;

/// <summary>
/// Converts a <see cref="bool"/> to <see cref="Visibility"/>.
/// true → Visible, false → Collapsed.
/// Pass ConverterParameter "Inverse" to invert the logic.
/// </summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not bool b) return DependencyProperty.UnsetValue;
        if (parameter is string s && s.Equals("Inverse", StringComparison.OrdinalIgnoreCase))
            b = !b;
        return b ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility v ? v == Visibility.Visible : DependencyProperty.UnsetValue;
}
