using System;
using System.Globalization;
using System.Windows.Data;
using Lueftungstool.Wpf.Services.Schema;

namespace Lueftungstool.Wpf.Converters;

/// <summary>
/// Löst die CustomSymbolId eines Geräts in die importierte Symbol-Geometrie auf
/// (Bindung an HvacSymbolControl.Symbol). Null/unbekannt → null → das Control
/// zeichnet das Typ-Standardsymbol.
/// </summary>
public sealed class SymbolIdToDataConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => SchemaSymbolLibrary.TryGet(value as string);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
