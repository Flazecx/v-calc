using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Lueftungstool.Wpf.Converters;

/// <summary>
/// Zeigt den Gruppennamen an; bei leerem Schlüssel den per ConverterParameter
/// übergebenen Platzhaltertext (z.B. "(ohne Geschoss)").
/// </summary>
public sealed class GroupNameConverter : IValueConverter
{
    public object Convert(object value, System.Type targetType, object parameter, CultureInfo culture)
    {
        var name = value as string;
        if (!string.IsNullOrWhiteSpace(name)) return name!;
        return parameter as string ?? "(ohne)";
    }

    public object ConvertBack(object value, System.Type targetType, object parameter, CultureInfo culture)
        => DependencyProperty.UnsetValue;
}
