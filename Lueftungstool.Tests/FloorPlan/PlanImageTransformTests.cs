using Lueftungstool.Core.FloorPlan;

namespace Lueftungstool.Tests.FloorPlan;

/// <summary>Plan↔Pixel-Transformation für die Vision-Raumerkennung.</summary>
public class PlanImageTransformTests
{
    [Fact]
    public void RoundTrip_PixelFromPlanFromPixel_IsIdentity()
    {
        var t = new PlanImageTransform(1000, 2000, 11000, 8000);

        foreach (var (x, y) in new[] { (1000.0, 2000.0), (11000.0, 8000.0), (6000.0, 5000.0) })
        {
            var (px, py) = t.ToPixel(x, y);
            var (bx, by) = t.ToPlan(px, py);
            Assert.Equal(x, bx, 6);
            Assert.Equal(y, by, 6);
        }
    }

    [Fact]
    public void YAxisIsFlipped_TopOfPlanMapsToSmallPixelY()
    {
        var t = new PlanImageTransform(0, 0, 100, 100);

        var top = t.ToPixel(0, 100);    // Plan-Oben
        var bottom = t.ToPixel(0, 0);   // Plan-Unten

        Assert.True(top.Py < bottom.Py, "Plan-Oben muss kleineren Pixel-Y haben (Y gespiegelt)");
    }

    [Fact]
    public void ImageSize_RespectsTargetAndAspect()
    {
        var t = new PlanImageTransform(0, 0, 2000, 1000, targetMaxPixels: 1600, pad: 24);

        // Längere Seite (X) füllt den nutzbaren Bereich; Bild bleibt im Zielrahmen.
        Assert.True(t.PixelWidth <= 1600);
        Assert.True(t.PixelHeight < t.PixelWidth);
        Assert.True(t.PixelWidth > 1000);
    }
}
