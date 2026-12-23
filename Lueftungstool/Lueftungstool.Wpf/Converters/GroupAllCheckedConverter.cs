using System;
using System.Collections;
using System.Globalization;
using System.Windows.Data;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Wpf.Converters;

/// <summary>
/// Zustand des Gruppen-Dots im Raumbuch-Auswahl-Modus:
/// values[0] = CheckedCount (dient nur als Aktualisierungs-Trigger),
/// values[1] = die Räume der Gruppe (CollectionViewGroup.Items).
/// True, wenn alle Räume der Gruppe angehakt sind (leer/unbekannt = false).
/// </summary>
public sealed class GroupAllCheckedConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        var items = values.Length > 1 ? values[1] as IEnumerable : null;
        if (items is null) return false;

        bool any = false;
        foreach (var item in items)
        {
            if (item is not RoomRowViewModel room || !room.IsChecked)
                return false;
            any = true;
        }
        return any;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
