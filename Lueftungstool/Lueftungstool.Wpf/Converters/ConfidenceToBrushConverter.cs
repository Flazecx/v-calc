using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace Lueftungstool.Wpf.Converters;

/// <summary>
/// Färbt eine KI-Sicherheit (Confidence 0..1) ein: niedrig → Rot, mittel → Gelb, hoch → Grün.
/// <c>null</c> (lokaler Pfad ohne KI) → transparent. Zum Hervorheben prüfbedürftiger Räume
/// im Raumbuch-Review.
/// </summary>
public sealed class ConfidenceToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush Low = new(Color.FromRgb(0xD0, 0x4A, 0x3B));   // rot
    private static readonly SolidColorBrush Mid = new(Color.FromRgb(0xE0, 0xA0, 0x30));   // gelb
    private static readonly SolidColorBrush High = new(Color.FromRgb(0x3C, 0xA0, 0x5A));  // grün

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not double c)
            return Brushes.Transparent;

        return c switch
        {
            < 0.5 => Low,
            < 0.8 => Mid,
            _ => High,
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
