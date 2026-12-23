using Lueftungstool.Core.Acoustics;

namespace Lueftungstool.Tests.Acoustics;

/// <summary>
/// Reihenfolge der Schallkette: Vorgabe nach Abstand zum Gerät, Zusammenführen mit
/// einer eigenen Reihenfolge und Verschieben einzelner Glieder.
/// </summary>
public class SoundChainOrderTests
{
    [Fact]
    public void ByDistanceFromUnit_NearestFirst()
    {
        var order = SoundChainOrder.ByDistanceFromUnit(new[]
        {
            new SoundChainOrder.Item(1, 300),
            new SoundChainOrder.Item(2, 50),
            new SoundChainOrder.Item(3, 120),
        });

        Assert.Equal(new[] { 2, 3, 1 }, order);
    }

    [Fact]
    public void ByDistanceFromUnit_SameDistance_IsStableById()
    {
        var order = SoundChainOrder.ByDistanceFromUnit(new[]
        {
            new SoundChainOrder.Item(7, 100),
            new SoundChainOrder.Item(3, 100),
        });

        Assert.Equal(new[] { 3, 7 }, order);
    }

    [Fact]
    public void Merge_WithoutCustomOrder_ReturnsDefault()
    {
        var def = new[] { 1, 2, 3 };

        Assert.Equal(def, SoundChainOrder.Merge(def, null));
        Assert.Equal(def, SoundChainOrder.Merge(def, Array.Empty<int>()));
    }

    [Fact]
    public void Merge_KeepsCustomOrder()
    {
        var merged = SoundChainOrder.Merge(new[] { 1, 2, 3 }, new[] { 3, 1, 2 });

        Assert.Equal(new[] { 3, 1, 2 }, merged);
    }

    [Fact]
    public void Merge_DropsMembersThatNoLongerExist()
    {
        var merged = SoundChainOrder.Merge(new[] { 1, 3 }, new[] { 3, 2, 1 });

        Assert.Equal(new[] { 3, 1 }, merged);
    }

    [Fact]
    public void Merge_NewMember_GoesBehindItsDefaultPredecessor()
    {
        // Vorgabe 1,2,3,4 – eigene Reihenfolge kennt 4 noch nicht.
        var merged = SoundChainOrder.Merge(new[] { 1, 2, 3, 4 }, new[] { 3, 1, 2 });

        Assert.Equal(new[] { 3, 4, 1, 2 }, merged);
    }

    [Fact]
    public void Merge_NewMemberWithoutPredecessor_GoesFirst()
    {
        var merged = SoundChainOrder.Merge(new[] { 9, 1, 2 }, new[] { 2, 1 });

        Assert.Equal(new[] { 9, 2, 1 }, merged);
    }

    [Fact]
    public void Merge_SeveralNewMembers_KeepTheirDefaultSequence()
    {
        var merged = SoundChainOrder.Merge(new[] { 1, 5, 6, 2 }, new[] { 2, 1 });

        Assert.Equal(new[] { 2, 1, 5, 6 }, merged);
    }

    [Fact]
    public void Merge_IgnoresDuplicatesInCustomOrder()
    {
        var merged = SoundChainOrder.Merge(new[] { 1, 2 }, new[] { 2, 2, 1, 2 });

        Assert.Equal(new[] { 2, 1 }, merged);
    }

    [Fact]
    public void Move_ShiftsByOnePosition()
    {
        var order = new[] { 1, 2, 3 };

        Assert.Equal(new[] { 2, 1, 3 }, SoundChainOrder.Move(order, 2, -1));
        Assert.Equal(new[] { 1, 3, 2 }, SoundChainOrder.Move(order, 2, +1));
    }

    [Fact]
    public void Move_AtTheEdgeOrUnknown_ReturnsNull()
    {
        var order = new[] { 1, 2, 3 };

        Assert.Null(SoundChainOrder.Move(order, 1, -1));
        Assert.Null(SoundChainOrder.Move(order, 3, +1));
        Assert.Null(SoundChainOrder.Move(order, 99, +1));
        Assert.Null(SoundChainOrder.Move(order, 2, 0));
    }

    [Fact]
    public void Move_DoesNotChangeTheInput()
    {
        var order = new[] { 1, 2, 3 };

        SoundChainOrder.Move(order, 3, -1);

        Assert.Equal(new[] { 1, 2, 3 }, order);
    }
}
