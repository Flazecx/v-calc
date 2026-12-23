using Lueftungstool.Core.Acoustics;

namespace Lueftungstool.Wpf.Helpers;

/// <summary>
/// Zentrale Formatierungshilfsmethoden für Schallwerte.
/// </summary>
public static class SoundFormatting
{
    public static string FormatDbA(double v)
        => double.IsNegativeInfinity(v) || double.IsNaN(v) || double.IsInfinity(v)
            ? "—"
            : $"{v:0.0} dB(A)";

    public static string FormatBand(SoundRowKind kind, double v)
    {
        if (kind == SoundRowKind.Source || kind == SoundRowKind.Eigen)
        {
            // Lw / Lw,Eig: -INF => kein Pegel
            return double.IsNegativeInfinity(v) || double.IsNaN(v) || double.IsInfinity(v)
                ? "—"
                : $"{v:0.0}";
        }
        else
        {
            // IL: 0 ist gültig (kein Dämpfungseffekt)
            if (double.IsNaN(v) || double.IsInfinity(v)) return "—";
            return $"{v:0.0}";
        }
    }

    public static string FormatDelta(double v)
        => double.IsNegativeInfinity(v) || double.IsNaN(v) || double.IsInfinity(v)
            ? "—"
            : (v >= 0 ? $"+{v:0.0} dB" : $"{v:0.0} dB");

    public static string FormatValue(double v)
        => double.IsNegativeInfinity(v) || double.IsNaN(v) || double.IsInfinity(v)
            ? "—"
            : $"{v:0.0}";
}
