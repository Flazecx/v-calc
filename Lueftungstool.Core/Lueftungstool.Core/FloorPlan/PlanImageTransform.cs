using System;

namespace Lueftungstool.Core.FloorPlan;

/// <summary>
/// Affine Abbildung zwischen Plan-Rohkoordinaten (Y nach oben) und Bild-Pixeln (Y nach unten)
/// für die Vision-Raumerkennung: Der Grundriss wird in ein Bild bekannter Grösse gerendert,
/// das KI-Modell liefert Raum-Polygone in <b>Pixeln</b> zurück, die hiermit exakt in Plankoordinaten
/// (und damit Flächen) zurückgerechnet werden.
/// </summary>
public sealed class PlanImageTransform
{
    public double MinX { get; }
    public double MinY { get; }
    public double MaxY { get; }

    /// <summary>Pixel pro Plan-Einheit (Rohkoordinate).</summary>
    public double Scale { get; }

    /// <summary>Rand in Pixeln rund um den Plan.</summary>
    public double Pad { get; }

    public int PixelWidth { get; }
    public int PixelHeight { get; }

    public PlanImageTransform(
        double minX, double minY, double maxX, double maxY,
        double targetMaxPixels = 1600, double pad = 24)
    {
        MinX = minX;
        MinY = minY;
        MaxY = maxY;
        Pad = pad;

        var w = Math.Max(maxX - minX, 1e-6);
        var h = Math.Max(maxY - minY, 1e-6);

        var usable = Math.Max(targetMaxPixels - 2 * pad, 1.0);
        Scale = usable / Math.Max(w, h);

        PixelWidth = (int)Math.Ceiling(w * Scale + 2 * pad);
        PixelHeight = (int)Math.Ceiling(h * Scale + 2 * pad);
    }

    /// <summary>Plan-Rohkoordinate → Bild-Pixel (Y gespiegelt).</summary>
    public (double Px, double Py) ToPixel(double x, double y)
        => ((x - MinX) * Scale + Pad, (MaxY - y) * Scale + Pad);

    /// <summary>Bild-Pixel → Plan-Rohkoordinate (Umkehrung von <see cref="ToPixel"/>).</summary>
    public (double X, double Y) ToPlan(double px, double py)
        => ((px - Pad) / Scale + MinX, MaxY - (py - Pad) / Scale);
}
