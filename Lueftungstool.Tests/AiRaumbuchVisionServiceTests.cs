using System.Globalization;
using Lueftungstool.Core.FloorPlan;
using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Tests;

/// <summary>
/// Vision-Raumerkennung: Parsen der KI-Antwort (Pixel-Polygone) und Rückrechnung in
/// Plankoordinaten/Flächen über die <see cref="PlanImageTransform"/>.
/// </summary>
public class AiRaumbuchVisionServiceTests
{
    private static readonly PlanImageTransform T = new(0, 0, 10000, 8000);

    private static string PolygonJson(params (double X, double Y)[] planCorners)
    {
        var px = planCorners.Select(c =>
        {
            var (pxv, pyv) = T.ToPixel(c.X, c.Y);
            return $"[{pxv.ToString(CultureInfo.InvariantCulture)},{pyv.ToString(CultureInfo.InvariantCulture)}]";
        });
        return string.Join(",", px);
    }

    [Fact]
    public void ParseAndMap_MapsPixelPolygonBackToPlanArea()
    {
        // Raum 5 m × 4 m (5000 × 4000 mm) als Pixel-Polygon.
        var poly = PolygonJson((1000, 1000), (6000, 1000), (6000, 5000), (1000, 5000));
        var json = $"[{{\"name\":\"Büro\",\"nutzung\":\"Büro\",\"persons\":4,\"confidence\":0.9,\"polygon\":[{poly}]}}]";

        var rooms = AiRaumbuchVisionService.ParseAndMap(json, T, unitScaleToMm: 1.0);

        Assert.Single(rooms);
        Assert.Equal("Büro", rooms[0].Room.Name);
        Assert.Equal(4, rooms[0].Persons);
        Assert.Equal(0.9, rooms[0].Confidence);
        Assert.Equal(20.0, rooms[0].Room.AreaM2, 1); // 5 m × 4 m
    }

    [Fact]
    public void ParseAndMap_ToleratesMarkdownFence()
    {
        var poly = PolygonJson((0, 0), (5000, 0), (5000, 5000), (0, 5000));
        var json = $"```json\n[{{\"name\":\"WC\",\"polygon\":[{poly}]}}]\n```";

        var rooms = AiRaumbuchVisionService.ParseAndMap(json, T, 1.0);

        Assert.Single(rooms);
        Assert.Equal("WC", rooms[0].Room.Name);
    }

    [Fact]
    public void ParseAndMap_SkipsDegeneratePolygons()
    {
        var poly = PolygonJson((0, 0), (1000, 0)); // nur 2 Punkte
        var json = $"[{{\"name\":\"X\",\"polygon\":[{poly}]}}]";

        Assert.Empty(AiRaumbuchVisionService.ParseAndMap(json, T, 1.0));
    }

    [Fact]
    public void ParseAndMap_NoArray_ReturnsEmpty()
    {
        Assert.Empty(AiRaumbuchVisionService.ParseAndMap("Ich habe keine Räume gefunden.", T, 1.0));
        Assert.Empty(AiRaumbuchVisionService.ParseAndMap("", T, 1.0));
    }
}
