using System.Collections.Generic;
using System.Linq;
using Lueftungstool.Wpf.Persistence;

namespace Lueftungstool.Wpf.Services.Schema;

/// <summary>
/// Laufzeit-Cache über <see cref="SchemaSymbolStore"/>: löst CustomSymbolIds von
/// Geräten in Symbol-Geometrie auf. Fehlt ein Symbol (z. B. Projekt von einem
/// anderen Rechner), liefert <see cref="TryGet"/> null und das Gerät fällt auf
/// das Typ-Standardsymbol zurück.
/// </summary>
public static class SchemaSymbolLibrary
{
    private static Dictionary<string, SchemaSymbolDto>? _byId;

    private static Dictionary<string, SchemaSymbolDto> Cache
        => _byId ??= SchemaSymbolStore.LoadAll()
            .Where(s => s.Symbol is not null)
            .GroupBy(s => s.Id)
            .ToDictionary(g => g.Key, g => g.First());

    public static HvacSymbolData? TryGet(string? id)
        => id is not null && Cache.TryGetValue(id, out var dto) ? dto.Symbol : null;

    public static IReadOnlyList<SchemaSymbolDto> All => Cache.Values.OrderBy(s => s.Name).ToList();

    /// <summary>Nach Import/Änderung aufrufen — der Cache wird beim nächsten Zugriff neu geladen.</summary>
    public static void Invalidate() => _byId = null;
}
