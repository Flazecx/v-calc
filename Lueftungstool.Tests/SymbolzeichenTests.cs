using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Media;

namespace Lueftungstool.Tests;

/// <summary>
/// Die Symbole der Oberfläche sind Zeichen der Symbolschrift von Windows. Fehlt ein Zeichen in der
/// Schrift, erscheint ein leeres Kästchen – ohne Fehlermeldung und ohne Warnung beim Bauen.
/// </summary>
public class SymbolzeichenTests
{
    private static IEnumerable<(string Pfad, string Text)> Quellen()
    {
        var ordner = AppContext.BaseDirectory;
        while (ordner is not null && !File.Exists(Path.Combine(ordner, "Lueftungstool.slnx")))
            ordner = Path.GetDirectoryName(ordner);
        Assert.NotNull(ordner);

        var wurzel = Path.Combine(ordner, "Lueftungstool", "Lueftungstool.Wpf");
        return Directory.EnumerateFiles(wurzel, "*.*", SearchOption.AllDirectories)
            .Where(d => d.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase)
                        || d.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .Select(d => (Pfad: Path.GetRelativePath(wurzel, d), Datei: d))
            .Where(d => !d.Pfad.StartsWith("bin", StringComparison.OrdinalIgnoreCase)
                        && !d.Pfad.StartsWith("obj", StringComparison.OrdinalIgnoreCase))
            .Select(d => (d.Pfad, File.ReadAllText(d.Datei)));
    }

    /// <summary>Alle Symbolzeichen (Bereich E000–F8FF), als Zeichen oder in Umschreibung.</summary>
    private static IEnumerable<int> Symbolzeichen(string text)
        => Regex.Matches(text, @"(?:&#x|\\u)([EeFf][0-9A-Fa-f]{3})(?![0-9A-Fa-f])")
            .Select(t => int.Parse(t.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture))
            .Concat(text.Select(z => (int)z))
            .Where(z => z is >= 0xE000 and <= 0xF8FF);

    [Fact]
    public void AlleSymbolzeichen_SindInDerSymbolschriftVorhanden()
    {
        // Ohne die Schrift (kein Windows-Desktop) gibt es nichts zu vergleichen.
        if (!new Typeface("Segoe MDL2 Assets").TryGetGlyphTypeface(out var schrift)
            || !schrift.FamilyNames.Values.Contains("Segoe MDL2 Assets"))
            return;

        var fehlend = Quellen()
            .SelectMany(q => Symbolzeichen(q.Text).Distinct()
                .Where(z => !schrift.CharacterToGlyphMap.ContainsKey(z))
                .Select(z => $"{z:X4} in {q.Pfad}"))
            .ToList();

        Assert.True(fehlend.Count == 0, "Zeichen fehlt in der Symbolschrift: " + string.Join(", ", fehlend));
    }

    [Fact]
    public void Seitenleiste_HatZuJedemEintragEinSymbol()
    {
        var eintraege = Quellen()
            .SelectMany(q => Regex.Matches(q.Text, @"new SidebarItemVm\(""([^""]*)"",\s*""([^""]*)"""))
            .Select(t => (Name: t.Groups[1].Value, Symbol: t.Groups[2].Value))
            .ToList();

        Assert.True(eintraege.Count > 20, $"Nur {eintraege.Count} Einträge gefunden – hat sich die Schreibweise geändert?");
        Assert.Empty(eintraege.Where(e => e.Symbol.Length == 0).Select(e => e.Name));
    }
}
