using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Lueftungstool.Core.FloorPlan;

namespace Lueftungstool.Wpf.Services.Schema;

/// <summary>
/// Rendert die Grundriss-Geometrie (Linien + Texte) als PNG für die Vision-Raumerkennung.
/// Die Pixel-Abbildung kommt aus <see cref="PlanImageTransform"/>, damit vom KI-Modell gelieferte
/// Pixel-Polygone exakt zurück in Plankoordinaten gerechnet werden können.
/// </summary>
public static class FloorPlanImageRenderer
{
    public static byte[] RenderToPng(
        IReadOnlyList<FloorPlanLine> lines,
        IReadOnlyList<FloorPlanText> texts,
        PlanImageTransform t)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, t.PixelWidth, t.PixelHeight));

            var pen = new Pen(Brushes.Black, 1.4);
            pen.Freeze();

            foreach (var l in lines)
            {
                var (x1, y1) = t.ToPixel(l.X1, l.Y1);
                var (x2, y2) = t.ToPixel(l.X2, l.Y2);
                dc.DrawLine(pen, new Point(x1, y1), new Point(x2, y2));
            }

            // Texte mitzeichnen, damit das KI-Modell Raumnamen lesen kann.
            var typeface = new Typeface("Segoe UI");
            foreach (var tx in texts)
            {
                if (string.IsNullOrWhiteSpace(tx.Content)) continue;
                var (px, py) = t.ToPixel(tx.X, tx.Y);
                var ft = new FormattedText(
                    tx.Content, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    typeface, 11, Brushes.Black, 1.0);
                dc.DrawText(ft, new Point(px, py - ft.Height / 2));
            }
        }

        var rtb = new RenderTargetBitmap(
            Math.Max(t.PixelWidth, 1), Math.Max(t.PixelHeight, 1), 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using var ms = new MemoryStream();
        encoder.Save(ms);
        return ms.ToArray();
    }
}
