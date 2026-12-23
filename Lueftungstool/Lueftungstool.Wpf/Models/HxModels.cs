using System.Collections.Generic;
using Lueftungstool.Core.Psychrometrics;

namespace Lueftungstool.Wpf.Models;

public sealed class HxPoint
{
    public bool IsCooler { get; set; } = false;
    public double? AdpT_C { get; set; }
    public double? AdpX_gPerKg { get; set; }

    public Medium Medium { get; init; }
    public string Label { get; init; } = "";
    public AirState State { get; init; }
    public int? DeviceId { get; init; }
    public string Details { get; init; } = "";
    // Optional: Kühler-Hilfsdaten (ADP-Punkt auf Sättigungslinie)
    public double T_C => State.T_C;
    public double X_gPerKg => State.X_gPerKg;
}

public sealed class HxSeries
{
    public Medium Medium { get; }
    public IReadOnlyList<HxPoint> Points { get; }

    public HxSeries(Medium medium, IReadOnlyList<HxPoint> points)
    {
        Medium = medium;
        Points = points;
    }
}
public sealed record HxPathPoint(double T_C, double X_gPerKg);

public sealed class HxLink
{
    public string Label { get; init; } = "WRG";
    public double FromT_C { get; init; }
    public double FromX_gPerKg { get; init; }
    public double ToT_C { get; init; }
    public double ToX_gPerKg { get; init; }

    /// <summary>
    /// Visueller Typ der Hilfslinie. Wird im Web-Diagramm zur Stilauswahl verwendet.
    /// "wrg"        – klassische WRG-Verbindungslinie (dezent gestrichelt, neutrale Farbe)
    /// "cooler-adp" – Luftkühler: Out-Punkt → ADP (Sättigung), Mediumsfarbe, gestrichelt
    /// "umluft"     – Mischbox: Abgriff → Mischpunkt, orange, gestrichelt
    /// </summary>
    public string Kind { get; init; } = "wrg";

    /// <summary>
    /// Optionale Stroke-Farbe (Hex, z.B. "#E53935"). Wenn null, übernimmt das Web-Diagramm
    /// den Default für den jeweiligen <see cref="Kind"/>.
    /// </summary>
    public string? Color { get; init; }
}

/// <summary>
/// Hex-Farben für die HX-Hilfslinien. Müssen mit MEDIUM_COLOR in hx-diagram.html
/// (Web-Variante) übereinstimmen, damit ADP-Striche dieselbe Farbe wie die
/// Serienlinie des entsprechenden Mediums haben.
/// </summary>
internal static class HxLinkColors
{
    public const string Aussenluft = "#43A047";
    public const string Abluft     = "#FDD835";
    public const string Zuluft     = "#E53935";
    public const string Fortluft   = "#795548";
    public const string Umluft     = "#F57C00"; // orange (wie klassisch DrawUmluftLinkLines)

    public static string ForMedium(Medium m) => m switch
    {
        Medium.Aussenluft => Aussenluft,
        Medium.Abluft     => Abluft,
        Medium.Zuluft     => Zuluft,
        Medium.Fortluft   => Fortluft,
        _ => "#777777"
    };
}
