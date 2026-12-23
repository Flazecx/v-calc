using System.Collections.Generic;
using System.Globalization;

namespace Lueftungstool.Wpf.Services.Rooms;

/// <summary>Ein aus Zwischenablage/CSV eingelesener Raum-Datensatz (rohe, optionale Werte).</summary>
public sealed record ParsedRoom(
    string Name,
    string? Nutzung,
    double? Area_m2,
    int? Persons,
    double? Volume_m3 = null);

/// <summary>
/// Parst eingefügten/importierten Text (Excel-Zwischenablage = Tab, CSV = Semikolon/Komma) in
/// <see cref="ParsedRoom"/>-Datensätze. Spaltenreihenfolge entspricht dem „Kopieren"-Format des
/// Raumbuchs: Name, Nutzung, Fläche, Personen, [Volumen]. Reine Funktion, WPF-frei.
/// </summary>
public static class RoomImportParser
{
    public static IReadOnlyList<ParsedRoom> Parse(string? text)
    {
        var result = new List<ParsedRoom>();
        if (string.IsNullOrWhiteSpace(text)) return result;

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var first = true;

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();
            if (string.IsNullOrWhiteSpace(line)) continue;

            var sep = DetectSeparator(line);
            var cells = line.Split(sep);

            if (first)
            {
                first = false;
                var c0 = Cell(cells, 0).Trim().ToLowerInvariant();
                if (c0 is "raum" or "name" or "bezeichnung")
                    continue; // Kopfzeile überspringen
            }

            var name = Cell(cells, 0).Trim();
            if (string.IsNullOrWhiteSpace(name)) continue;

            result.Add(new ParsedRoom(
                Name: name,
                Nutzung: NullIfEmpty(Cell(cells, 1)),
                Area_m2: ParseDouble(Cell(cells, 2)),
                Persons: ParseInt(Cell(cells, 3)),
                Volume_m3: ParseDouble(Cell(cells, 4))));
        }

        return result;
    }

    private static char DetectSeparator(string line)
    {
        if (line.Contains('\t')) return '\t';
        if (line.Contains(';')) return ';';
        return ',';
    }

    private static string Cell(string[] cells, int i) => i < cells.Length ? cells[i] : "";

    private static string? NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static double? ParseDouble(string s)
    {
        s = (s ?? "").Trim().Replace(',', '.');
        if (s.Length == 0) return null;
        return double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    private static int? ParseInt(string s)
    {
        s = (s ?? "").Trim();
        if (s.Length == 0) return null;
        return int.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : null;
    }
}
