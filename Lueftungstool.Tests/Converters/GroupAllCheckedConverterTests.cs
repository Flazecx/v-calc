using System.Collections.Generic;
using System.Globalization;
using Lueftungstool.Wpf.Converters;
using Lueftungstool.Wpf.ViewModels;
using Xunit;

namespace Lueftungstool.Tests.Converters;

/// <summary>Zustand des Gruppen-Dots im Raumbuch-Auswahl-Modus (alle angehakt = true).</summary>
public class GroupAllCheckedConverterTests
{
    private static object Convert(object? items)
        => new GroupAllCheckedConverter().Convert(new[] { (object)0, items! }, typeof(bool?), null!, CultureInfo.InvariantCulture);

    private static RoomRowViewModel Room(bool isChecked) => new() { IsChecked = isChecked };

    [Fact]
    public void AlleAngehakt_LiefertTrue()
    {
        var rooms = new List<RoomRowViewModel> { Room(true), Room(true), Room(true) };
        Assert.Equal(true, Convert(rooms));
    }

    [Fact]
    public void TeilweiseAngehakt_LiefertFalse()
    {
        var rooms = new List<RoomRowViewModel> { Room(true), Room(false) };
        Assert.Equal(false, Convert(rooms));
    }

    [Fact]
    public void KeineAngehakt_LiefertFalse()
    {
        var rooms = new List<RoomRowViewModel> { Room(false), Room(false) };
        Assert.Equal(false, Convert(rooms));
    }

    [Fact]
    public void LeereGruppe_LiefertFalse()
    {
        Assert.Equal(false, Convert(new List<RoomRowViewModel>()));
    }

    [Fact]
    public void FehlendeListe_LiefertFalse()
    {
        Assert.Equal(false, Convert(null));
    }
}
