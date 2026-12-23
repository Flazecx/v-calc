using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Lueftungstool.Wpf.Converters;

/// <summary>
/// Converts an enum value to <see cref="bool"/> for use with RadioButton bindings.
/// ConverterParameter should be the enum value to match.
/// </summary>
public sealed class EnumToBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is null ? DependencyProperty.UnsetValue : (object)value.Equals(parameter);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true ? parameter : Binding.DoNothing;
}
