using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Lueftungstool.Wpf.Converters;

/// <summary>
/// Converts an int value to <see cref="Visibility"/>: &gt; 0 → Visible, else Collapsed.
/// </summary>
public sealed class IntToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is int i && i > 0 ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
