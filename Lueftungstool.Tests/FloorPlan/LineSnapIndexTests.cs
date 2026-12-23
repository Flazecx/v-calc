using Lueftungstool.Core.FloorPlan;
using System.Collections.Generic;
using Xunit;

namespace Lueftungstool.Tests.FloorPlan;

/// <summary>
/// Tests für den Linien-Snap beim manuellen Raum-Zeichnen: Endpunkte gewinnen gegen
/// Lotpunkte, ausserhalb der Toleranz wird nicht eingerastet, und das Gitter findet
/// auch Segmente, die mehrere Zellen überspannen.
/// </summary>
public class LineSnapIndexTests
{
    private static LineSnapIndex Index(params (double, double, double, double)[] segments)
        => new(segments);

    [Fact]
    public void TrySnap_NearEndpoint_SnapsToEndpoint()
    {
        var idx = Index((0, 0, 100, 0));

        Assert.True(idx.TrySnap(3, 4, tolerance: 8, out var snap));
        Assert.True(snap.IsEndpoint);
        Assert.Equal(0, snap.X, 6);
        Assert.Equal(0, snap.Y, 6);
    }

    [Fact]
    public void TrySnap_NearLineMiddle_SnapsToPerpendicularFoot()
    {
        var idx = Index((0, 0, 100, 0));

        Assert.True(idx.TrySnap(50, 5, tolerance: 8, out var snap));
        Assert.False(snap.IsEndpoint);
        Assert.Equal(50, snap.X, 6);
        Assert.Equal(0, snap.Y, 6);
    }

    [Fact]
    public void TrySnap_EndpointBeatsCloserLine()
    {
        // Punkt liegt 3 Einheiten über der Linie, aber 5 vom Endpunkt der zweiten Linie
        // entfernt → der Endpunkt gewinnt trotzdem (Wandecken haben Vorrang).
        var idx = Index((0, 0, 100, 0), (50, 5, 50, 100));

        Assert.True(idx.TrySnap(50, 3, tolerance: 8, out var snap));
        Assert.True(snap.IsEndpoint);
        Assert.Equal(50, snap.X, 6);
        Assert.Equal(5, snap.Y, 6);
    }

    [Fact]
    public void TrySnap_OutsideTolerance_ReturnsFalse()
    {
        var idx = Index((0, 0, 100, 0));

        Assert.False(idx.TrySnap(50, 20, tolerance: 8, out _));
    }

    [Fact]
    public void TrySnap_LongSegmentAcrossManyCells_IsFound()
    {
        // Segment deutlich länger als die Zellgrösse (32) → muss in jeder Zelle auffindbar sein.
        var idx = Index((0, 0, 1000, 0));

        Assert.True(idx.TrySnap(500, 4, tolerance: 8, out var snap));
        Assert.Equal(500, snap.X, 6);
        Assert.Equal(0, snap.Y, 6);
    }

    [Fact]
    public void TrySnap_EmptyIndex_ReturnsFalse()
    {
        var idx = new LineSnapIndex(new List<(double, double, double, double)>());

        Assert.False(idx.TrySnap(0, 0, tolerance: 8, out _));
    }

    [Fact]
    public void TrySnap_PicksNearestEndpointAmongMany()
    {
        var idx = Index((0, 0, 10, 0), (14, 0, 30, 0));

        Assert.True(idx.TrySnap(12.5, 0, tolerance: 8, out var snap));
        Assert.True(snap.IsEndpoint);
        Assert.Equal(14, snap.X, 6); // 1.5 zum rechten, 2.5 zum linken Endpunkt
    }

    [Fact]
    public void TrySnap_ZeroLengthSegment_EndpointStillSnaps()
    {
        var idx = Index((5, 5, 5, 5));

        Assert.True(idx.TrySnap(6, 6, tolerance: 8, out var snap));
        Assert.True(snap.IsEndpoint);
        Assert.Equal(5, snap.X, 6);
        Assert.Equal(5, snap.Y, 6);
    }
}
