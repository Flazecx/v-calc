using Lueftungstool.Core.FloorPlan;

namespace Lueftungstool.Tests;

/// <summary>Polygon-Korrektur für das Vertex-Editing im Grundriss (Punkt 4).</summary>
public class PolygonEditingTests
{
    private static List<(double X, double Y)> Square() => new()
    {
        (0, 0), (10, 0), (10, 10), (0, 10)
    };

    [Fact]
    public void InsertVertex_AddsOnNearestEdge()
    {
        var poly = Square();

        // Punkt knapp unter der Unterkante (Kante 0: (0,0)→(10,0)).
        var result = PolygonEditing.InsertVertexOnNearestEdge(poly, (5, -1));

        Assert.Equal(5, result.Count);
        Assert.Equal((5.0, -1.0), result[1]); // zwischen Vertex 0 und 1 eingefügt
    }

    [Fact]
    public void RemoveVertex_RemovesAtIndex()
    {
        var poly = Square();

        var result = PolygonEditing.RemoveVertexAt(poly, 1);

        Assert.NotNull(result);
        Assert.Equal(3, result!.Count);
        Assert.DoesNotContain((10.0, 0.0), result);
    }

    [Fact]
    public void RemoveVertex_RefusesBelowThree()
    {
        var triangle = new List<(double X, double Y)> { (0, 0), (10, 0), (5, 10) };

        Assert.Null(PolygonEditing.RemoveVertexAt(triangle, 0));
    }

    [Fact]
    public void RemoveVertex_InvalidIndex_ReturnsNull()
    {
        Assert.Null(PolygonEditing.RemoveVertexAt(Square(), 9));
        Assert.Null(PolygonEditing.RemoveVertexAt(Square(), -1));
    }

    [Fact]
    public void SplitByChord_HalvesSquare()
    {
        var poly = Square();

        // Waagrechte Trennlinie auf y=5, von links nach rechts (über die Aussenkanten hinaus).
        var split = PolygonEditing.SplitByChord(poly, (-1, 5), (11, 5));

        Assert.NotNull(split);
        var (a, b) = split!.Value;

        var areaA = System.Math.Abs(PolygonMath.ComputeAreaM2(a));
        var areaB = System.Math.Abs(PolygonMath.ComputeAreaM2(b));
        var areaWhole = System.Math.Abs(PolygonMath.ComputeAreaM2(poly));

        Assert.Equal(areaWhole, areaA + areaB, 9);   // Summe bleibt erhalten
        Assert.Equal(areaA, areaB, 9);                // exakt halbiert
        Assert.True(a.Count >= 3 && b.Count >= 3);
    }

    [Fact]
    public void SplitByChord_LineMissesRoom_ReturnsNull()
    {
        var poly = Square();

        // Linie komplett unterhalb des Quadrats → kein Schnitt mit dem Rand.
        Assert.Null(PolygonEditing.SplitByChord(poly, (-1, -5), (11, -5)));
    }
}
