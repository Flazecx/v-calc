namespace Lueftungstool.Wpf.Models.HxDiagram;

public sealed class HxLinkDto
{
    public string Label        { get; init; } = "";
    public double FromT_C      { get; init; }
    public double FromX_gPerKg { get; init; }
    public double ToT_C        { get; init; }
    public double ToX_gPerKg   { get; init; }

    /// <summary>
    /// Visueller Typ der Hilfslinie. Wird in hx-diagram.html (drawLinks) zur
    /// Stilauswahl verwendet. Mögliche Werte: "wrg", "cooler-adp", "umluft".
    /// </summary>
    public string Kind         { get; init; } = "wrg";

    /// <summary>
    /// Optionale Stroke-Farbe als Hex-String (z.B. "#E53935"). Wenn null, fällt
    /// die JS-Seite auf den Default für den jeweiligen <see cref="Kind"/> zurück.
    /// </summary>
    public string? Color       { get; init; }
}
