using System.Globalization;
using System.Text;

namespace Lueftungstool.Core.Parsing;

public static class Parse
{
    /// <summary>
    /// Liest eine Zahl aus einer Eingabe des Anwenders; <c>null</c>, wenn die Eingabe keine Zahl ist.
    /// <para>
    /// Angenommen werden: Dezimalpunkt oder Dezimalkomma, Vorzeichen (auch das typografische
    /// Minus «−» und der Halbgeviertstrich «–»), Tausendertrennung mit Apostroph oder Leerzeichen
    /// («1'200», «1 200»), Zehnerpotenz («1.5e-5») und eine angehängte Einheit («21 °C», «75 %»,
    /// «3000 m3/h»).
    /// </para>
    /// <para>
    /// Abgewiesen wird alles, was nicht eindeutig eine Zahl ist: Text vor der Zahl («ca. 20»),
    /// zwei Trennzeichen («1.200,5»), Bereiche («5-3») und Werte ausserhalb des Zahlenbereichs.
    /// Die Ziffern einer Einheit werden nie an die Zahl gehängt, und ein Vorzeichen geht nie
    /// verloren – eine falsch gelesene Zahl ist schlimmer als eine abgewiesene.
    /// </para>
    /// </summary>
    public static double? DoubleOrNull(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;

        var s = input.Trim();
        if (s is "–" or "-" or "−" or "None" or "none" or "null" or "Null") return null;

        // Vereinheitlichen: Minuszeichen, Dezimalkomma; Tausendertrennung entfernen
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s)
        {
            switch (ch)
            {
                case '−':            // U+2212 Minuszeichen
                case '–':            // U+2013 Halbgeviertstrich
                case '‐':            // U+2010 Bindestrich
                case '‑':            // U+2011 geschützter Bindestrich
                    sb.Append('-');
                    break;
                case ',':
                    sb.Append('.');
                    break;
                case '\'':
                case '’':            // U+2019 typografischer Apostroph
                case ' ':
                case '\u00A0':       // geschütztes Leerzeichen
                case '\u2009':       // schmales Leerzeichen
                case '\u202F':       // schmales geschütztes Leerzeichen
                case '\t':
                    break;
                default:
                    sb.Append(ch);
                    break;
            }
        }

        var text = sb.ToString();

        // Zahl am Anfang: Vorzeichen, Ziffern mit höchstens einem Punkt, wahlweise Zehnerpotenz
        var i = 0;
        if (i < text.Length && text[i] is '+' or '-') i++;

        var ziffern = 0;
        var punkt = false;
        for (; i < text.Length; i++)
        {
            var ch = text[i];
            if (ch is >= '0' and <= '9') { ziffern++; continue; }
            if (ch == '.' && !punkt) { punkt = true; continue; }
            break;
        }
        if (ziffern == 0) return null;

        if (i + 1 < text.Length && text[i] is 'e' or 'E')
        {
            var j = i + 1;
            if (j < text.Length && text[j] is '+' or '-') j++;
            var start = j;
            while (j < text.Length && text[j] is >= '0' and <= '9') j++;
            if (j > start) i = j;            // nur mit Ziffern ist es eine Zehnerpotenz, sonst Einheit
        }

        // Was folgt, darf nur eine Einheit sein – keine zweite Zahl, kein zweites Trennzeichen,
        // kein Bruch und kein Bereich
        if (i < text.Length)
        {
            var ch = text[i];
            var einheit = char.IsLetter(ch) || ch is '%' or '°' or '‰'
                          || (ch == '/' && !(i + 1 < text.Length && text[i + 1] is >= '0' and <= '9'));
            if (!einheit) return null;
        }

        return double.TryParse(text.AsSpan(0, i), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
               && double.IsFinite(v)
            ? v
            : null;
    }

    public static double DoubleOrDefault(string? input, double fallback)
        => DoubleOrNull(input) ?? fallback;

    public static double PercentOrDefault(string? input, double fallback)
    {
        var v = DoubleOrNull(input);
        if (v is null) return Math.Clamp(fallback, 0.0, 100.0);
        return Math.Clamp(v.Value, 0.0, 100.0);
    }

    public static double NonNegativeOrDefault(string? input, double fallback)
    {
        var v = DoubleOrNull(input);
        if (v is null) return Math.Max(0.0, fallback);
        return Math.Max(0.0, v.Value);
    }

    public static double? PercentOrNull(string? input)
    {
        var v = DoubleOrNull(input);
        return v is null ? null : Clamp(v.Value, 0.0, 100.0);
    }

    public static double? NonNegativeOrNull(string? input)
    {
        var v = DoubleOrNull(input);
        return v is null ? null : Math.Max(0.0, v.Value);
    }


    public static double Clamp(double v, double min, double max) => Math.Max(min, Math.Min(max, v));
}
