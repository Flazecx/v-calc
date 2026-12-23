using Lueftungstool.Core.FloorPlan;
using Xunit;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Tests.FloorPlan;
public class PolygonMathTests
{
    [Fact]
    public void ComputeAreaM2_Rectangle_CorrectArea()
    {
        var points = new List<(double, double)>
        {
            (0, 0), (5000, 0), (5000, 4000), (0, 4000)
        };

        var area = PolygonMath.ComputeAreaM2(points);
        Assert.Equal(20.0, area, 1);
    }

    [Fact]
    public void ComputeAreaM2_Triangle_CorrectArea()
    {
        var points = new List<(double, double)>
        {
            (0, 0), (6000, 0), (3000, 4000)
        };

        var area = PolygonMath.ComputeAreaM2(points);
        Assert.Equal(12.0, area, 1);
    }

    [Fact]
    public void ComputeAreaM2_TooFewPoints_ReturnsZero()
    {
        var area = PolygonMath.ComputeAreaM2(new List<(double, double)> { (0, 0), (1, 1) });
        Assert.Equal(0, area);
    }

    [Fact]
    public void PointInPolygon_InsideRectangle_ReturnsTrue()
    {
        var polygon = new List<(double, double)>
        {
            (0, 0), (10, 0), (10, 10), (0, 10)
        };

        Assert.True(PolygonMath.PointInPolygon((5, 5), polygon));
    }

    [Fact]
    public void PointInPolygon_OutsideRectangle_ReturnsFalse()
    {
        var polygon = new List<(double, double)>
        {
            (0, 0), (10, 0), (10, 10), (0, 10)
        };

        Assert.False(PolygonMath.PointInPolygon((15, 5), polygon));
    }

    [Fact]
    public void ComputeCentroid_Rectangle_ReturnsCenter()
    {
        var points = new List<(double, double)>
        {
            (0, 0), (10, 0), (10, 10), (0, 10)
        };

        var (cx, cy) = PolygonMath.ComputeCentroid(points);
        Assert.Equal(5, cx, 1);
        Assert.Equal(5, cy, 1);
    }

    [Fact]
    public void AreCollinear_StraightLine_ReturnsTrue()
    {
        Assert.True(PolygonMath.AreCollinear(0, 0, 5, 0, 10, 0, 3.0));
    }

    [Fact]
    public void AreCollinear_RightAngle_ReturnsFalse()
    {
        Assert.False(PolygonMath.AreCollinear(0, 0, 5, 0, 5, 5, 3.0));
    }
}

public class NutzungGuesserTests
{
    [Theory]
    [InlineData("Büro 101", "Büro")]
    [InlineData("BUERO A", "Büro")]
    [InlineData("Office 3", "Büro")]
    [InlineData("Sitzungszimmer", "Sitzungszimmer")]
    [InlineData("Konferenzraum A", "Sitzungszimmer")]
    [InlineData("WC Herren", "WC/Sanitär")]
    [InlineData("Toilette", "WC/Sanitär")]
    [InlineData("Teeküche", "Küche")]
    [InlineData("Serverraum", "Serverraum")]
    [InlineData("Gang Nord", "Verkehrsfläche")]
    [InlineData("Korridor", "Verkehrsfläche")]
    [InlineData("Lager 2", "Archiv/Lager")]
    public void GuessNutzung_MatchesExpected(string input, string expected)
    {
        Assert.Equal(expected, NutzungGuesser.GuessNutzung(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("Raum ohne Bezeichnung")]
    public void GuessNutzung_NoMatch_ReturnsNull(string input)
    {
        Assert.Null(NutzungGuesser.GuessNutzung(input));
    }

    [Theory]
    [InlineData("Büro", 24.0, 2)]
    [InlineData("Sitzungszimmer", 30.0, 10)]
    [InlineData(null, 30.0, 2)]
    public void EstimatePersons_ReturnsReasonableCount(string? nutzung, double area, int expected)
    {
        Assert.Equal(expected, NutzungGuesser.EstimatePersons(nutzung, area));
    }
}
