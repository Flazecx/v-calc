using Lueftungstool.Core.Parsing;

namespace Lueftungstool.Tests;

/// <summary>
/// Der Zahlen-Leser für Eingaben des Anwenders. Grundsatz: lieber eine Eingabe abweisen als
/// eine falsche Zahl rechnen – ein verlorenes Vorzeichen oder angehängte Ziffern einer Einheit
/// fallen im Ergebnis nicht mehr auf.
/// </summary>
public class ParseTests
{
    [Theory]
    [InlineData("20", 20.0)]
    [InlineData("  20  ", 20.0)]
    [InlineData("12.5", 12.5)]
    [InlineData("12,5", 12.5)]                // Dezimalkomma
    [InlineData(".5", 0.5)]
    [InlineData("12.", 12.0)]
    [InlineData("+5", 5.0)]
    [InlineData("-8", -8.0)]
    [InlineData("- 8", -8.0)]
    [InlineData("0", 0.0)]
    [InlineData("1.5e-5", 1.5e-5)]
    [InlineData("1,5E3", 1500.0)]
    public void PlainNumbers_AreRead(string eingabe, double erwartet)
        => Assert.Equal(erwartet, Parse.DoubleOrNull(eingabe)!.Value, 12);

    [Theory]
    [InlineData("−8", -8.0)]                  // U+2212 Minuszeichen (z. B. aus einem PDF kopiert)
    [InlineData("–8", -8.0)]                  // U+2013 Halbgeviertstrich
    [InlineData("‑8", -8.0)]                  // U+2011 geschützter Bindestrich
    [InlineData("−8,5 °C", -8.5)]
    public void TypographicMinus_KeepsTheSign(string eingabe, double erwartet)
        => Assert.Equal(erwartet, Parse.DoubleOrNull(eingabe)!.Value, 12);

    [Theory]
    [InlineData("1'200", 1200.0)]
    [InlineData("1’200", 1200.0)]             // typografischer Apostroph
    [InlineData("1 200", 1200.0)]
    [InlineData("12\u00A0500", 12500.0)]      // geschütztes Leerzeichen
    [InlineData("1'200.5", 1200.5)]
    [InlineData("2 000,5", 2000.5)]
    public void ThousandsSeparators_AreAccepted(string eingabe, double erwartet)
        => Assert.Equal(erwartet, Parse.DoubleOrNull(eingabe)!.Value, 12);

    [Theory]
    [InlineData("21 °C", 21.0)]
    [InlineData("21°C", 21.0)]
    [InlineData("75 %", 75.0)]
    [InlineData("75%", 75.0)]
    [InlineData("3000 m3/h", 3000.0)]         // früher 30003
    [InlineData("30 m3/h", 30.0)]             // früher 303
    [InlineData("1'200 m³/h", 1200.0)]
    [InlineData("450 Pa", 450.0)]
    [InlineData("0.6 /h", 0.6)]
    [InlineData("35 dB(A)", 35.0)]
    [InlineData("5 e", 5.0)]                  // «e» ohne Ziffern ist eine Einheit, keine Zehnerpotenz
    public void TrailingUnit_IsIgnored_AndItsDigitsNeverJoinTheNumber(string eingabe, double erwartet)
        => Assert.Equal(erwartet, Parse.DoubleOrNull(eingabe)!.Value, 12);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("–")]
    [InlineData("-")]
    [InlineData("−")]
    [InlineData("None")]
    [InlineData("null")]
    [InlineData("abc")]
    [InlineData(".")]
    [InlineData("e5")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    public void NoNumber_GivesNull(string? eingabe)
        => Assert.Null(Parse.DoubleOrNull(eingabe));

    [Theory]
    [InlineData("ca. 20")]                    // früher 0.2
    [InlineData("≈ 20")]
    [InlineData("> 5")]
    [InlineData("1.200,5")]                   // zwei Trennzeichen: nicht eindeutig
    [InlineData("1,200.5")]
    [InlineData("5-3")]                       // Bereich
    [InlineData("20 - 25")]
    [InlineData("1/2")]                       // Bruch
    [InlineData("5:3")]
    [InlineData("--5")]
    [InlineData("5 + 3")]
    [InlineData("1e400")]                     // ausserhalb des Zahlenbereichs (früher unendlich)
    [InlineData("-1e400")]
    public void AmbiguousInput_IsRejected_RatherThanGuessed(string eingabe)
        => Assert.Null(Parse.DoubleOrNull(eingabe));

    [Fact]
    public void DoubleOrDefault_FallsBack_WhenTheInputIsNoNumber()
    {
        Assert.Equal(7.0, Parse.DoubleOrDefault("ca. 20", 7.0));
        Assert.Equal(-8.0, Parse.DoubleOrDefault("−8", 7.0));
    }

    [Theory]
    [InlineData("75", 75.0)]
    [InlineData("120", 100.0)]
    [InlineData("-5", 0.0)]
    [InlineData("−5", 0.0)]                   // negatives Vorzeichen erkannt, dann begrenzt
    [InlineData("", 40.0)]
    [InlineData("abc", 40.0)]
    public void PercentOrDefault_ClampsToThePercentRange(string eingabe, double erwartet)
        => Assert.Equal(erwartet, Parse.PercentOrDefault(eingabe, 40.0));

    [Theory]
    [InlineData("150", 150.0)]
    [InlineData("-20", 0.0)]
    [InlineData("−20", 0.0)]                  // früher +20
    [InlineData("", 5.0)]
    public void NonNegativeOrDefault_NeverTurnsANegativeInputPositive(string eingabe, double erwartet)
        => Assert.Equal(erwartet, Parse.NonNegativeOrDefault(eingabe, 5.0));

    [Fact]
    public void NullVariants_ReturnNull_ForMissingInput()
    {
        Assert.Null(Parse.PercentOrNull(""));
        Assert.Null(Parse.NonNegativeOrNull("abc"));
        Assert.Equal(100.0, Parse.PercentOrNull("250"));
        Assert.Equal(0.0, Parse.NonNegativeOrNull("−3"));
    }
}
