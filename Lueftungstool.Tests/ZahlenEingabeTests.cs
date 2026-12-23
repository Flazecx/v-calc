using System.Globalization;
using System.IO;
using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Tests;

/// <summary>
/// Zahlenfelder: Komma und Punkt bedeuten beide «Dezimaltrennzeichen». Ohne diese Regeln las
/// ein Feld «0,25» als 25 und ein deutsch eingestelltes Feld «15.1» als 151.
/// </summary>
public class ZahlenEingabeTests
{
    private static readonly CultureInfo Punkt = CultureInfo.GetCultureInfo("en-US");   // Dezimalpunkt
    private static readonly CultureInfo Komma = CultureInfo.GetCultureInfo("de-DE");   // Dezimalkomma

    [Theory]
    [InlineData(typeof(double), true)]
    [InlineData(typeof(double?), true)]
    [InlineData(typeof(float), true)]
    [InlineData(typeof(decimal), true)]
    [InlineData(typeof(int), false)]
    [InlineData(typeof(int?), false)]
    [InlineData(typeof(string), false)]
    [InlineData(typeof(bool), false)]
    public void OnlyDecimalTypes_AreTreatedAsNumberFields(Type typ, bool erwartet)
        => Assert.Equal(erwartet, ZahlenEingabe.IstKommazahl(typ));

    [Fact]
    public void MissingType_IsNoNumberField()
        => Assert.False(ZahlenEingabe.IstKommazahl(null));

    // ── Tippen ──────────────────────────────────────────────────────

    [Fact]
    public void TypedComma_BecomesTheDecimalPoint_InAFieldThatReadsPoints()
        => Assert.Equal(".", ZahlenEingabe.ErsatzFuerGetipptes(",", Punkt));

    [Fact]
    public void TypedPoint_BecomesTheDecimalComma_InAFieldThatReadsCommas()
        => Assert.Equal(",", ZahlenEingabe.ErsatzFuerGetipptes(".", Komma));

    [Theory]
    [InlineData(".", "en-US")]
    [InlineData(",", "de-DE")]
    [InlineData("5", "en-US")]
    [InlineData("-", "de-DE")]
    [InlineData("'", "en-US")]
    public void OtherKeys_AreLeftAlone(string getippt, string kultur)
        => Assert.Null(ZahlenEingabe.ErsatzFuerGetipptes(getippt, CultureInfo.GetCultureInfo(kultur)));

    // ── Einfügen ─────────────────────────────────────────────────────

    [Theory]
    [InlineData("0,25", "0.25")]
    [InlineData("0.25", "0.25")]
    [InlineData("-8,5", "-8.5")]
    [InlineData("125", "125")]
    [InlineData("1,200.5", "1,200.5")]        // beides vorhanden: nicht anfassen
    [InlineData("1.200.000", "1.200.000")]
    [InlineData("", "")]
    public void PastedText_GetsTheDecimalPoint(string eingefuegt, string erwartet)
        => Assert.Equal(erwartet, ZahlenEingabe.EingefuegtesAnpassen(eingefuegt, Punkt));

    [Theory]
    [InlineData("15.1", "15,1")]
    [InlineData("15,1", "15,1")]
    public void PastedText_GetsTheDecimalComma_InAFieldThatReadsCommas(string eingefuegt, string erwartet)
        => Assert.Equal(erwartet, ZahlenEingabe.EingefuegtesAnpassen(eingefuegt, Komma));

    // ── Verlassen des Feldes ───────────────────────────────────────────

    [Theory]
    [InlineData("0.25")]
    [InlineData("-8")]
    [InlineData(" 12.5 ")]
    [InlineData("1.5E-05")]
    public void TextTheFieldReadsUnambiguously_IsNotTouched(string text)
        => Assert.Null(ZahlenEingabe.Bereinigt(text, Punkt));

    [Theory]
    [InlineData("0,25", "0.25")]              // sonst als 25 gelesen
    [InlineData("1'200", "1200")]
    [InlineData("3000 m3/h", "3000")]
    [InlineData("−8,5", "-8.5")]              // typografisches Minus
    [InlineData("21 °C", "21")]
    public void AmbiguousText_IsRewritten_ForAFieldThatReadsPoints(string text, string erwartet)
        => Assert.Equal(erwartet, ZahlenEingabe.Bereinigt(text, Punkt));

    [Theory]
    [InlineData("15.1", "15,1")]              // sonst als 151 gelesen
    [InlineData("0.6", "0,6")]
    [InlineData("1'200,5", "1200,5")]
    public void AmbiguousText_IsRewritten_ForAFieldThatReadsCommas(string text, string erwartet)
        => Assert.Equal(erwartet, ZahlenEingabe.Bereinigt(text, Komma));

    [Theory]
    [InlineData("15,1")]
    [InlineData("-3")]
    public void TextACommaFieldReadsUnambiguously_IsNotTouched(string text)
        => Assert.Null(ZahlenEingabe.Bereinigt(text, Komma));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("ca. 20")]
    [InlineData("5-3")]
    public void WhatIsNoNumber_StaysAsItIs_SoTheFieldCanReportIt(string? text)
        => Assert.Null(ZahlenEingabe.Bereinigt(text, Punkt));

    [Theory]
    [InlineData("0,25", 0.25)]
    [InlineData("1'200", 1200.0)]
    [InlineData("12,5", 12.5)]
    public void RewrittenText_ReadsBackAsTheIntendedValue(string text, double erwartet)
    {
        var bereinigt = ZahlenEingabe.Bereinigt(text, Punkt)!;

        // So liest das Feld seinen Text (mit Tausendertrennung)
        var gelesen = double.Parse(bereinigt, NumberStyles.Float | NumberStyles.AllowThousands, Punkt);

        Assert.Equal(erwartet, gelesen, 12);
    }
}

/// <summary>
/// Wächter über die Oberflächen-Dateien: Ein Eingabefeld darf nicht gleichzeitig bei jedem
/// Tastendruck übernehmen und ein Zahlenformat tragen. Diese Kombination schreibt nach jedem
/// Zeichen den formatierten Wert zurück – der Dezimalpunkt verschwindet beim Tippen, aus
/// «62.5» wird 625.
/// </summary>
public class ZahlenfeldBindungTests
{
    private static string WpfOrdner()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Lueftungstool.slnx")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "Lueftungstool", "Lueftungstool.Wpf");
    }

    private static IEnumerable<string> OberflaechenDateien()
        => Directory.EnumerateFiles(WpfOrdner(), "*.xaml", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));

    [Fact]
    public void NoInputField_CombinesLiveUpdateWithANumberFormat()
    {
        // Text="{Binding …}" eines Eingabefeldes mit beidem in derselben Bindung
        var muster = new System.Text.RegularExpressions.Regex(
            "<TextBox\\b[^>]*?\\bText=\"\\{Binding (?<b>[^\"]*)\"",
            System.Text.RegularExpressions.RegexOptions.Singleline);

        var funde = new List<string>();
        foreach (var datei in OberflaechenDateien())
        {
            var inhalt = File.ReadAllText(datei);
            foreach (System.Text.RegularExpressions.Match m in muster.Matches(inhalt))
            {
                var bindung = m.Groups["b"].Value;
                if (bindung.Contains("UpdateSourceTrigger=PropertyChanged") && bindung.Contains("StringFormat"))
                    funde.Add($"{Path.GetFileName(datei)}: {bindung}");
            }
        }

        Assert.True(funde.Count == 0,
            "Eingabefelder mit Zahlenformat müssen den Wert beim Verlassen übernehmen (UpdateSourceTrigger=LostFocus):\n"
            + string.Join("\n", funde));
    }

    [Fact]
    public void Guard_FindsTheInputFields()
    {
        // Der Wächter oben ist nur etwas wert, wenn er die Dateien wirklich findet und liest.
        var dateien = OberflaechenDateien().ToList();

        Assert.True(dateien.Count > 20, $"nur {dateien.Count} Oberflächen-Dateien gefunden");
        Assert.Contains(dateien, d => File.ReadAllText(d).Contains("UpdateSourceTrigger=LostFocus, StringFormat"));
    }
}
