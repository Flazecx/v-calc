using System.Globalization;
using System.Windows.Data;
using Lueftungstool.Core.Loads;

namespace Lueftungstool.Wpf.Converters;

/// <summary>
/// Converts <see cref="RoomAirQualityCategory"/> enum values to display names ("Stufe 1" … "Stufe 4").
/// </summary>
public sealed class RoomAirQualityCategoryConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is RoomAirQualityCategory cat
            ? $"Stufe {(int)cat}"
            : value;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string s)
        {
            // «Stufe n»; die frühere Schreibweise «Kat. n» wird weiter verstanden
            var zahl = s.StartsWith("Stufe ") ? s.AsSpan(6) : s.StartsWith("Kat. ") ? s.AsSpan(5) : default;
            if (int.TryParse(zahl, out var i) && i is >= 1 and <= 4)
                return (RoomAirQualityCategory)i;
        }

        return Binding.DoNothing;
    }
}
