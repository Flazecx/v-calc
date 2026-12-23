using System.Globalization;

namespace Lueftungstool.Wpf.Utilities;

public static class SoundValueSanitizer
{
    // Plausible Engineering-Ranges (bei Bedarf später als Settings auslagern)
    public const double LwMin = 0.0;     // [dB]
    public const double LwMax = 160.0;   // [dB] (großzügig)
    public const double IlMin = 0.0;     // [dB] (keine Verstärkung zulassen)
    public const double IlMax = 80.0;    // [dB] (sehr hoch, aber noch realistisch als Obergrenze)

    public static bool TryParseDouble(string? s, out double d)
    {
        d = 0;
        if (string.IsNullOrWhiteSpace(s)) return false;

        s = s.Trim();

        // 1) invariant (Datei/JSON robust)
        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
            return true;

        // 2) current culture (Komma/Punkt tolerant)
        return double.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, out d);
    }

    public static double SanitizeBandValue(double value, bool isInsertionLoss)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
            return isInsertionLoss ? 0.0 : double.NegativeInfinity;

        if (isInsertionLoss)
            return Math.Clamp(value, IlMin, IlMax);

        return Math.Clamp(value, LwMin, LwMax);
    }

    // Für UI/Params: normalisieren + clampen, leere Eingabe bleibt leer
    public static string SanitizeBandString(string? input, bool isInsertionLoss)
    {
        if (string.IsNullOrWhiteSpace(input))
            return "";

        if (!TryParseDouble(input, out var d))
            return ""; // unparsebar -> als "leer" behandeln

        d = SanitizeBandValue(d, isInsertionLoss);

        // Einheitliche Speicherung (Invariant, damit Projekte zwischen PCs stabil bleiben)
        return d.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
