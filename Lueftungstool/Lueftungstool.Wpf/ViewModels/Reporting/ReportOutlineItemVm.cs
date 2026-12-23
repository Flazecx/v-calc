using System.Windows;

namespace Lueftungstool.Wpf.ViewModels.Reporting;

/// <summary>
/// Ein Eintrag der "Dokumentstruktur"-Vorschau im Ausgabe-Dialog —
/// direkte Projektion eines <see cref="ReportOutlineEntry"/> mit vorberechneten
/// Anzeige-Eigenschaften (kein Converter nötig).
/// </summary>
public sealed class ReportOutlineItemVm
{
    public ReportOutlineItemVm(ReportOutlineEntry entry)
    {
        DisplayText = $"{entry.Number} {entry.Title}";
        FontWeight = entry.Level == 0 ? FontWeights.SemiBold : FontWeights.Normal;
        Margin = new Thickness(entry.Level * 14, 1, 0, 1);
    }

    public string DisplayText { get; }

    public FontWeight FontWeight { get; }

    public Thickness Margin { get; }
}
