using Lueftungstool.Core.PressureLoss;

namespace Lueftungstool.Tests;

public class DuctSizingTests
{
    // ── SuggestCircular ──────────────────────────────────────────────────────

    [Fact]
    public void SuggestCircular_StandardFlow_ReturnsNearestUpDiameter()
    {
        // 500 m3/h at 4 m/s → A_req = 0.0347 m2 → D_req = 210 mm → next standard = 224 mm
        var result = DuctSizing.SuggestCircular(500, 4.0);

        Assert.NotNull(result);
        Assert.Equal(DuctShape.Circular, result!.Shape);
        Assert.Equal(0.224, result.DiameterM, 3);
        Assert.True(result.ActualVelocityMps > 0);
        Assert.True(result.ActualVelocityMps <= 4.0); // should not exceed target (larger duct)
    }

    [Fact]
    public void SuggestCircular_SmallFlow_ReturnsSmallestStandard()
    {
        // 10 m3/h at 3 m/s → A_req tiny → should get 80 mm
        var result = DuctSizing.SuggestCircular(10, 3.0);

        Assert.NotNull(result);
        Assert.Equal(0.080, result!.DiameterM, 3);
    }

    [Fact]
    public void SuggestCircular_VeryLargeFlow_ReturnsLargestAvailable()
    {
        // 100000 m3/h at 5 m/s → exceeds all standard sizes
        var result = DuctSizing.SuggestCircular(100000, 5.0);

        Assert.NotNull(result);
        Assert.Equal(DuctSizing.StandardDiametersMm[^1] / 1000.0, result!.DiameterM, 3);
    }

    [Fact]
    public void SuggestCircular_ZeroFlow_ReturnsNull()
    {
        Assert.Null(DuctSizing.SuggestCircular(0, 4.0));
    }

    [Fact]
    public void SuggestCircular_ZeroVelocity_ReturnsNull()
    {
        Assert.Null(DuctSizing.SuggestCircular(500, 0));
    }

    // ── SuggestRectangular ───────────────────────────────────────────────────

    [Fact]
    public void SuggestRectangular_StandardFlow_ReturnsValidDimensions()
    {
        // 1000 m3/h at 4 m/s → A_req = 0.0694 m2
        var result = DuctSizing.SuggestRectangular(1000, 4.0);

        Assert.NotNull(result);
        Assert.Equal(DuctShape.Rectangular, result!.Shape);
        Assert.True(result.WidthM >= result.HeightM, "Width should be >= height");
        Assert.True(result.ActualAreaM2 >= 0.0694, "Area must meet requirement");
        Assert.True(result.ActualVelocityMps <= 4.0, "Velocity should not exceed target");
    }

    [Fact]
    public void SuggestRectangular_RespectsAspectRatio()
    {
        var result = DuctSizing.SuggestRectangular(2000, 4.0, maxAspectRatio: 2.0);

        Assert.NotNull(result);
        var ratio = result!.WidthM / result.HeightM;
        Assert.True(ratio <= 2.0 + 0.001, $"Aspect ratio {ratio} exceeds max 2.0");
    }

    [Fact]
    public void SuggestRectangular_UsesStandardSizes()
    {
        var result = DuctSizing.SuggestRectangular(500, 3.0);

        Assert.NotNull(result);
        // Width and height should be from standard table
        var wMm = (int)(result!.WidthM * 1000 + 0.5);
        var hMm = (int)(result.HeightM * 1000 + 0.5);
        Assert.Contains(wMm, DuctSizing.StandardSizesMm);
        Assert.Contains(hMm, DuctSizing.StandardSizesMm);
    }

    [Fact]
    public void SuggestRectangular_ZeroFlow_ReturnsNull()
    {
        Assert.Null(DuctSizing.SuggestRectangular(0, 4.0));
    }

    // ── Suggest (dispatch) ───────────────────────────────────────────────────

    [Fact]
    public void Suggest_KanalType_ReturnsRectangular()
    {
        var result = DuctSizing.Suggest(1000, 4.0, DuctItemType.Kanal);
        Assert.NotNull(result);
        Assert.Equal(DuctShape.Rectangular, result!.Shape);
    }

    [Fact]
    public void Suggest_RohrType_ReturnsCircular()
    {
        var result = DuctSizing.Suggest(1000, 4.0, DuctItemType.Rohr);
        Assert.NotNull(result);
        Assert.Equal(DuctShape.Circular, result!.Shape);
    }

    [Fact]
    public void Suggest_GeraetType_ReturnsNull()
    {
        Assert.Null(DuctSizing.Suggest(1000, 4.0, DuctItemType.Geraet));
    }

    // ── Standard sizes sanity ────────────────────────────────────────────────

    [Fact]
    public void StandardDiameters_AreSortedAscending()
    {
        for (int i = 1; i < DuctSizing.StandardDiametersMm.Length; i++)
            Assert.True(DuctSizing.StandardDiametersMm[i] > DuctSizing.StandardDiametersMm[i - 1]);
    }

    [Fact]
    public void StandardSizes_AreSortedAscending()
    {
        for (int i = 1; i < DuctSizing.StandardSizesMm.Length; i++)
            Assert.True(DuctSizing.StandardSizesMm[i] > DuctSizing.StandardSizesMm[i - 1]);
    }
}
