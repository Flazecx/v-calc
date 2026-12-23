namespace Lueftungstool.Core.Acoustics;

/// <summary>
/// Reihenfolge der Schallkette eines Strangs.
///
/// Schall breitet sich vom Gerät (Ventilator) weg aus: in der Zu- und Fortluft mit der
/// Luft, in der Aussen- und Abluft gegen die Luft. Die Vorgabe ordnet die Apparate
/// deshalb nach ihrem Abstand zum Gerät und nicht nach der Luftrichtung.
///
/// Über die Vorgabe kann eine eigene Reihenfolge gelegt werden. Sie ist von der
/// Zeichnung unabhängig: Verschieben im Schema ändert die Schallrechnung dann nicht mehr.
/// </summary>
public static class SoundChainOrder
{
    /// <summary>Ein Kettenglied mit seinem Abstand zum Gerät (Einheit beliebig, nur der Vergleich zählt).</summary>
    public readonly record struct Item(int Id, double DistanceFromUnit);

    /// <summary>
    /// Vorgabe-Reihenfolge: das dem Gerät nächste Glied zuerst. Bei gleichem Abstand
    /// entscheidet die kleinere Id, damit die Reihenfolge stabil bleibt.
    /// </summary>
    public static List<int> ByDistanceFromUnit(IEnumerable<Item> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        return items
            .OrderBy(i => i.DistanceFromUnit)
            .ThenBy(i => i.Id)
            .Select(i => i.Id)
            .ToList();
    }

    /// <summary>
    /// Führt eine gespeicherte eigene Reihenfolge mit der aktuellen Vorgabe zusammen.
    /// <list type="bullet">
    /// <item>Glieder, die es nicht mehr gibt, fallen weg.</item>
    /// <item>Neue Glieder werden hinter ihren Vorgänger aus der Vorgabe gesetzt
    /// (ohne Vorgänger an den Anfang).</item>
    /// <item>Ohne eigene Reihenfolge gilt die Vorgabe unverändert.</item>
    /// </list>
    /// </summary>
    public static List<int> Merge(IReadOnlyList<int> defaultOrder, IReadOnlyList<int>? customOrder)
    {
        ArgumentNullException.ThrowIfNull(defaultOrder);

        if (customOrder is null || customOrder.Count == 0)
            return defaultOrder.Distinct().ToList();

        var known = new HashSet<int>(defaultOrder);
        var placed = new HashSet<int>();
        var result = new List<int>(defaultOrder.Count);

        foreach (var id in customOrder)
        {
            if (known.Contains(id) && placed.Add(id))
                result.Add(id);
        }

        int previous = 0;
        bool hasPrevious = false;

        foreach (var id in defaultOrder)
        {
            if (placed.Add(id))
            {
                var insertAt = hasPrevious ? result.IndexOf(previous) + 1 : 0;
                result.Insert(insertAt, id);
            }

            previous = id;
            hasPrevious = true;
        }

        return result;
    }

    /// <summary>
    /// Verschiebt ein Glied um <paramref name="delta"/> Stellen (−1 = näher zum Gerät,
    /// +1 = weiter weg). Gibt <c>null</c> zurück, wenn das Glied fehlt oder am Rand steht.
    /// </summary>
    public static List<int>? Move(IReadOnlyList<int> order, int id, int delta)
    {
        ArgumentNullException.ThrowIfNull(order);

        var from = -1;
        for (int i = 0; i < order.Count; i++)
        {
            if (order[i] == id)
            {
                from = i;
                break;
            }
        }

        if (from < 0 || delta == 0) return null;

        var to = from + delta;
        if (to < 0 || to >= order.Count) return null;

        var moved = order.ToList();
        moved.RemoveAt(from);
        moved.Insert(to, id);
        return moved;
    }
}
