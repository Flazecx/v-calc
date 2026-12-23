using System.Collections.Generic;
using System.Windows;

namespace Lueftungstool.Wpf.Services.Schema;

public interface ISymbolPrimitive
{
}

public readonly record struct SymbolLine(Point Start, Point End) : ISymbolPrimitive;

public readonly record struct SymbolArc(
    Point Center,
    double RadiusX,
    double RadiusY,
    double StartAngleDeg,
    double SweepAngleDeg) : ISymbolPrimitive;

public sealed record SymbolPolyline(IReadOnlyList<Point> Points, bool Closed = false) : ISymbolPrimitive;

/// <summary>
/// Ausrichtung des MTEXT-Einfügepunkts (entspricht DXF AttachmentPoint, Gruppencode 71).
/// Zeile = Top/Middle/Bottom, Spalte = Left/Center/Right.
/// </summary>
public enum SymbolTextAnchor
{
    TopLeft, TopCenter, TopRight,
    MiddleLeft, MiddleCenter, MiddleRight,
    BottomLeft, BottomCenter, BottomRight
}

/// <summary>
/// Beschriftung innerhalb eines Symbols (z. B. „M" im Motor, Fühler-Buchstaben).
/// <paramref name="Position"/> ist der MTEXT-Einfügepunkt im ViewBox-Raum,
/// <paramref name="Anchor"/> sagt, welche Ecke/Kante des Textfelds dort sitzt.
/// <paramref name="Height"/> ist die Texthöhe (Versalhöhe) in ViewBox-Einheiten.
/// Stammt aus DXF-MTEXT.
/// </summary>
public readonly record struct SymbolText(
    Point Position,
    string Text,
    double Height,
    SymbolTextAnchor Anchor = SymbolTextAnchor.MiddleCenter);