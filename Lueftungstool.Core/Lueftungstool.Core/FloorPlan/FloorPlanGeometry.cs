using System.Collections.Generic;

namespace Lueftungstool.Core.FloorPlan;

public sealed record TextLabel2D(double X, double Y, string Content, double Height, string? Layer = null);

/// <summary>
/// Ein Raum mit Polygon und Fläche – heute ausschliesslich von der KI-Raumerkennung
/// (Vision) geliefert oder aus einem von Hand gezeichneten Polygon erzeugt.
/// </summary>
/// <param name="Confidence">Sicherheit der KI-Erkennung (0..1). 1.0 = ungewertet/manuell.</param>
public sealed record DetectedRoom(string Name, List<(double X, double Y)> Polygon, double AreaM2, double Confidence = 1.0);
