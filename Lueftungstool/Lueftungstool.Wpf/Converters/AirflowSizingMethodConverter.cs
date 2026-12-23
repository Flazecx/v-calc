using System.Globalization;
using System.Windows.Data;
using Lueftungstool.Core.Loads;

namespace Lueftungstool.Wpf.Converters;

public sealed class AirflowSizingMethodConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is AirflowSizingMethod m
            ? m switch
            {
                AirflowSizingMethod.Stufe => "Nach RLQ-Stufe",
                AirflowSizingMethod.Manuell => "Manuell",
                _ => value
            }
            : value;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string s)
        {
            if (s.StartsWith("Nach RLQ")) return AirflowSizingMethod.Stufe;
            if (s == "Manuell") return AirflowSizingMethod.Manuell;
        }
        return Binding.DoNothing;
    }
}
