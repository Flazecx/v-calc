using System.Globalization;
using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace Lueftungstool.Tests;

/// <summary>
/// Felder und Schaltflächen, die ohne Fehlermeldung leer erscheinen. Geprüft wird die Schreibweise
/// in allen Ansichten und Dialogen.
/// </summary>
public class LeereFelderTests
{
    /// <summary>Darunter bleibt mit dem Standardabstand (je 12 px) kein Platz für ein Zeichen.</summary>
    private const double KleinsteBreiteMitStandardabstand = 48;

    private static IEnumerable<(string Ort, XElement Element)> Elemente(string name)
    {
        var ordner = AppContext.BaseDirectory;
        while (ordner is not null && !File.Exists(Path.Combine(ordner, "Lueftungstool.slnx")))
            ordner = Path.GetDirectoryName(ordner);
        Assert.NotNull(ordner);

        var wurzel = Path.Combine(ordner, "Lueftungstool", "Lueftungstool.Wpf");
        return Directory.EnumerateFiles(wurzel, "*.xaml", SearchOption.AllDirectories)
            .Select(d => (Pfad: Path.GetRelativePath(wurzel, d), Datei: d))
            .Where(d => !d.Pfad.StartsWith("bin", StringComparison.OrdinalIgnoreCase)
                        && !d.Pfad.StartsWith("obj", StringComparison.OrdinalIgnoreCase))
            .SelectMany(d => XDocument.Load(d.Datei, LoadOptions.SetLineInfo).Descendants()
                .Where(e => e.Name.LocalName == name)
                .Select(e => ($"{d.Pfad}:{((IXmlLineInfo)e).LineNumber}", e)));
    }

    /// <summary>
    /// Die Standard-Schaltfläche hat links und rechts je 12 px Innenabstand. Wer sie auf Knopfgrösse
    /// verkleinert, muss den Abstand selbst setzen – sonst bleibt für das Zeichen kein Platz.
    /// </summary>
    [Fact]
    public void SchmaleSchaltflaechen_SetzenIhrenInnenabstandSelbst()
    {
        var schmal = Elemente("Button")
            .Where(k => double.TryParse(k.Element.Attribute("Width")?.Value, CultureInfo.InvariantCulture, out var b)
                        && b < KleinsteBreiteMitStandardabstand)
            .ToList();
        Assert.NotEmpty(schmal);

        // Ein eigener Stil bringt seinen Innenabstand mit.
        Assert.Empty(schmal
            .Where(k => k.Element.Attribute("Padding") is null
                        && k.Element.Attribute("Style") is null
                        && k.Element.Elements().All(e => e.Name.LocalName != "Button.Style"))
            .Select(k => k.Ort));
    }

    /// <summary>
    /// Setzt der Stil den Text, verwirft WPF den fest eingetragenen Inhalt (Run …) – das Feld bleibt
    /// leer, sobald die Bedingung des Stils nicht zutrifft.
    /// </summary>
    [Fact]
    public void Textfelder_MischenFestenInhaltNichtMitTextAusDemStil()
    {
        var textAusStil = Elemente("TextBlock")
            .Where(t => t.Element.Elements()
                .Where(e => e.Name.LocalName == "TextBlock.Style")
                .Descendants()
                .Any(e => e.Name.LocalName == "Setter" && e.Attribute("Property")?.Value == "Text"))
            .ToList();
        Assert.NotEmpty(textAusStil);

        Assert.Empty(textAusStil
            .Where(t => t.Element.Attribute("Text") is not null
                        || t.Element.Elements().Any(e => !e.Name.LocalName.Contains('.')))
            .Select(t => t.Ort));
    }
}
