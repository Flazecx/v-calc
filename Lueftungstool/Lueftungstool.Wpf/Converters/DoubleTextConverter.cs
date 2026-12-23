using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Lueftungstool.Wpf.Converters;

public sealed class DoubleTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double d)
            return d.ToString("0.###", culture);

        return "1.0";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var s = (value as string)?.Trim();

        // Leerer String: nichts zurückschreiben (alter Wert bleibt)
        if (string.IsNullOrEmpty(s))
            return Binding.DoNothing;

        // 1) Versuch: aktuelles Culture
        if (double.TryParse(s, NumberStyles.Float, culture, out var d))
            return d;

        // 2) Versuch: Komma -> Punkt (Invariant)
        var sInv = s.Replace(',', '.');
        if (double.TryParse(sInv, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
            return d;

        // 3) Versuch: Punkt -> Komma (de-CH)
        var sDe = s.Replace('.', ',');
        var deCH = CultureInfo.GetCultureInfo("de-CH");
        if (double.TryParse(sDe, NumberStyles.Float, deCH, out d))
            return d;

        return DependencyProperty.UnsetValue;
    }

}
