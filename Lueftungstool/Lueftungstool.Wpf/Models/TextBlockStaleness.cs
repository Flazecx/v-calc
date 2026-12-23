using System;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Reine Stale-Erkennung für Funktionsbeschrieb-Overrides: ein Override gilt als
/// veraltet, wenn eine Baseline gespeichert ist und der aktuell generierte Text
/// (Inhalt oder Überschrift) von dieser Baseline abweicht.
/// </summary>
public static class TextBlockStaleness
{
    public static bool IsStale(TextBlockOverride? ovr, FunctionTextBlock? generated)
    {
        if (ovr is null || generated is null || ovr.GeneratedContentBaseline is null)
            return false;

        return !string.Equals(ovr.GeneratedContentBaseline, generated.Content, StringComparison.Ordinal)
            || !string.Equals(ovr.GeneratedHeadingBaseline ?? string.Empty,
                              generated.Heading ?? string.Empty, StringComparison.Ordinal);
    }
}
